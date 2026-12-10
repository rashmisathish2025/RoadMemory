using System;
using System.Collections.Generic;
using RoadMemory.Data;
using RoadMemory.Network;
using RoadMemory.Vehicles;
using UnityEngine;

namespace RoadMemory.Dashboard
{
    [Serializable]
    public class RouteHazardAlert
    {
        public string hazardId;
        public string hazardType;
        public string severity;
        public float riskScore;
        public float confidence;
        public string roadSegmentId;
        public string status;
        public float distanceAlongRouteM;
        public string source;
        public Vector3 worldPosition;
    }

    /// <summary>
    /// Continuously monitors hazards along a vehicle's planned campus route,
    /// performs physical left/right road-clearance checks and smooth steering around
    /// physical hazards, triggers FastAPI risk-aware rerouting, and updates driving states.
    /// </summary>
    [RequireComponent(typeof(CarDriver))]
    public class VehicleRouteAdvisor : MonoBehaviour
    {
        [Header("Route Monitoring & Rerouting Thresholds")]
        public float monitoringRangeM = 180f;
        public float slowDownDistanceM = 55f;
        public float rerouteMinConfidence = 0.70f;
        public float rerouteMinRiskReduction = 0.15f;
        public float rerouteMaxExtraDistanceRatio = 1.65f;

        [Header("Physical Obstacle Avoidance")]
        public float physicalDetectRangeM = 34f;
        public float speedBreakerDetectRangeM = 20f;
        public float safetyMarginM = 0.85f;

        [Header("Live Alert State (Read-Only)")]
        public string responseStatus = "NORMAL DRIVING";
        public string routeSummary = "--";

        public readonly List<RouteHazardAlert> UpcomingAlerts = new List<RouteHazardAlert>();
        public RouteHazardAlert PrimaryAlert => UpcomingAlerts.Count > 0 ? UpcomingAlerts[0] : null;

        private enum AvoidancePhase { None, Approaching, Passing, MergingBack }

        private CarDriver _driver;
        private VehicleTelemetryTracker _tracker;
        private float _monitorTimer;
        private float _avoidTimer;
        private bool _evaluatingReroute;
        private string _lastEvaluatedHazardKey = "";
        private string _avoidingHazardId;
        private int _committedSide; // -1 = left, +1 = right, 0 = none
        private float _chosenAvoidTotalOffset;
        private AvoidancePhase _avoidPhase = AvoidancePhase.None;
        private readonly Dictionary<string, string> _knownAlertStatuses = new Dictionary<string, string>();
        private readonly HashSet<string> _loggedStops = new HashSet<string>();

        private void Awake()
        {
            _driver = GetComponent<CarDriver>();
            _tracker = GetComponent<VehicleTelemetryTracker>();
        }

        private void Update()
        {
            _avoidTimer += Time.deltaTime;
            if (_avoidTimer >= 0.12f)
            {
                _avoidTimer = 0f;
                UpdatePhysicalHazardAvoidance();
            }

            _monitorTimer += Time.deltaTime;
            if (_monitorTimer >= 0.75f)
            {
                _monitorTimer = 0f;
                EvaluateRouteHazards();
            }
        }

        private static SpeedBreakerMarker[] _cachedSpeedBreakers;
        private static RoadHazardData[] _cachedHazards;
        private static readonly Dictionary<int, Bounds> _cachedHazardBounds = new Dictionary<int, Bounds>();
        private static float _lastSceneCacheTime = -10f;

        private static void EnsureSceneCache()
        {
            if (_cachedSpeedBreakers == null || _cachedHazards == null || Time.time - _lastSceneCacheTime > 2.0f)
            {
                _cachedSpeedBreakers = FindObjectsByType<SpeedBreakerMarker>(FindObjectsSortMode.None);
                _cachedHazards = FindObjectsByType<RoadHazardData>(FindObjectsSortMode.None);
                _lastSceneCacheTime = Time.time;
            }
        }

        /// <summary>
        /// Physical left/right road-clearance avoidance around real scene hazards on the current road leg.
        /// Runs every 0.12s independently of whether FastAPI is online or offline.
        /// </summary>
        private void UpdatePhysicalHazardAvoidance()
        {
            if (_driver == null || !_driver.enabled || _driver.CurrentEdge == null) return;
            RoadEdge edge = _driver.CurrentEdge;
            if (edge.points == null || edge.points.Count < 2) return;

            int idx = Mathf.Clamp(_driver.CurrentTargetIndex, 1, edge.points.Count - 1);
            Vector3 a = edge.points[idx - 1];
            Vector3 b = edge.points[idx];
            Vector3 legDir = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float legLen = legDir.magnitude;
            if (legLen < 0.1f) return;
            legDir /= legLen;
            Vector3 roadRight = Vector3.Cross(Vector3.up, legDir);

            float vehAlong = Vector3.Dot(new Vector3(transform.position.x - a.x, 0f, transform.position.z - a.z), legDir);
            float vehLat = Vector3.Dot(new Vector3(transform.position.x - a.x, 0f, transform.position.z - a.z), roadRight);
            float baseLane = (_driver.driveOnLeft ? -1f : 1f) * _driver.laneOffset;
            float halfRoadW = edge.roadWidthM * 0.5f;
            float halfVehW = _driver.vehicleWidth * 0.5f;
            float halfVehL = _driver.vehicleLength * 0.5f;

            EnsureSceneCache();

            // Check for physical Speed Breakers ahead (slow down smoothly & cross, never detour!)
            bool crossingSpeedBreaker = false;
            var speedBreakers = _cachedSpeedBreakers;
            foreach (var sb in speedBreakers)
            {
                if (sb == null || !sb.gameObject.activeInHierarchy) continue;
                Vector3 rel = new Vector3(sb.transform.position.x - a.x, 0f, sb.transform.position.z - a.z);
                float sbAlong = Vector3.Dot(rel, legDir);
                float sbLat = Vector3.Dot(rel, roadRight);
                if (Mathf.Abs(sbLat) > halfRoadW + 1.5f) continue;
                float distToSb = sbAlong - vehAlong;
                if (distToSb >= -(halfVehL + 1.2f) && distToSb <= speedBreakerDetectRangeM)
                {
                    crossingSpeedBreaker = true;
                    break;
                }
            }

            // Find closest active physical hazard ahead (excluding speed breakers)
            RoadHazardData activeHaz = null;
            float bestHazAlong = float.MaxValue;
            float bestHazLat = 0f;
            float bestHazHalfW = 1.0f;
            float bestHazHalfL = 1.0f;

            var sceneHazards = _cachedHazards;
            foreach (var h in sceneHazards)
            {
                if (h == null || !h.gameObject.activeInHierarchy) continue;
                if (string.Equals(h.status, "Resolved", StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(h.hazardType) && h.hazardType.ToLowerInvariant().Contains("speed_breaker")) continue;

                TryGetHazardRoadBounds(h, roadRight, legDir, out Vector3 hazCenter, out float hw, out float hl);
                Vector3 rel = new Vector3(hazCenter.x - a.x, 0f, hazCenter.z - a.z);
                float hAlong = Vector3.Dot(rel, legDir);
                float hLat = Vector3.Dot(rel, roadRight);

                // Must be near this road's width and within [-halfVehL - 2.8m .. +physicalDetectRangeM]
                if (Mathf.Abs(hLat) > halfRoadW + hw + 1.0f) continue;
                float distAhead = hAlong - vehAlong;
                if (distAhead < -(halfVehL + hl + 1.8f) || distAhead > physicalDetectRangeM) continue;

                if (hAlong < bestHazAlong)
                {
                    bestHazAlong = hAlong;
                    bestHazLat = hLat;
                    bestHazHalfW = hw;
                    bestHazHalfL = hl;
                    activeHaz = h;
                }
            }

            // No hazard nearby: smoothly merge back into original lane if offset is non-zero
            if (activeHaz == null)
            {
                _avoidingHazardId = null;
                _committedSide = 0;
                _driver.hazardAvoidOffsetM = 0f;
                if (Mathf.Abs(_driver.CurrentAvoidOffsetM) > 0.12f && _driver.hasActiveHazardAvoidance)
                {
                    _avoidPhase = AvoidancePhase.MergingBack;
                    _driver.hazardSpeedFactor = crossingSpeedBreaker ? 0.48f : 0.88f;
                    _driver.hazardStateOverride = "RETURNING TO ORIGINAL ROUTE";
                    responseStatus = "RETURNING TO ORIGINAL ROUTE";
                }
                else
                {
                    _avoidPhase = AvoidancePhase.None;
                    _driver.hasActiveHazardAvoidance = false;
                    if (crossingSpeedBreaker)
                    {
                        _driver.hazardSpeedFactor = 0.48f;
                        _driver.hazardStateOverride = "CROSSING SPEED BREAKER";
                        responseStatus = "CROSSING SPEED BREAKER";
                    }
                    else if (_driver.hazardStateOverride == "RETURNING TO ORIGINAL ROUTE" ||
                        _driver.hazardStateOverride == "CROSSING SPEED BREAKER" ||
                        _driver.hazardStateOverride == "PASSING HAZARD" ||
                        _driver.hazardStateOverride == "AVOIDING LEFT" ||
                        _driver.hazardStateOverride == "AVOIDING RIGHT" ||
                        _driver.hazardStateOverride == "REROUTING — AVOIDING BLOCKED ROAD" ||
                        _driver.hazardStateOverride == "PLANNING ALTERNATIVE PATH" ||
                        _driver.hazardStateOverride == "WAITING — ROAD BLOCKED")
                    {
                        _driver.hazardSpeedFactor = 1.0f;
                        _driver.hazardStateOverride = null;
                        if (PrimaryAlert == null) responseStatus = "NORMAL DRIVING";
                    }
                }
                return;
            }

            float clearanceNeeded = bestHazHalfW + halfVehW + safetyMarginM;
            float distBumperToHazard = (bestHazAlong - bestHazHalfL) - (vehAlong + halfVehL);
            bool alreadyPassed = (vehAlong - halfVehL) > (bestHazAlong + bestHazHalfL + 1.4f);

            if (alreadyPassed)
            {
                _avoidingHazardId = null;
                _committedSide = 0;
                _avoidPhase = AvoidancePhase.MergingBack;
                _driver.hazardAvoidOffsetM = 0f;
                _driver.hasActiveHazardAvoidance = true;
                _driver.hazardSpeedFactor = 0.88f;
                _driver.hazardStateOverride = "RETURNING TO ORIGINAL ROUTE";
                responseStatus = $"RETURNING TO ORIGINAL ROUTE (Cleared {activeHaz.hazardType})";
                return;
            }

            // Does base lane collide with hazard?
            bool baseLaneBlocked = Mathf.Abs(baseLane - bestHazLat) < clearanceNeeded;
            if (!baseLaneBlocked && _avoidingHazardId != activeHaz.hazardId)
            {
                _avoidPhase = AvoidancePhase.None;
                _driver.hazardAvoidOffsetM = 0f;
                _driver.hasActiveHazardAvoidance = false;
                _driver.hazardSpeedFactor = 0.90f;
                _driver.hazardStateOverride = "PASSING HAZARD";
                responseStatus = $"PASSING HAZARD ({activeHaz.hazardType})";
                return;
            }

            // Persistent state machine: if already committed to a side for this hazard, hold that side
            // smoothly forward until we pass it — never oscillate left/right or reverse!
            float candLeft = bestHazLat - clearanceNeeded;
            float candRight = bestHazLat + clearanceNeeded;
            Vector3 roadCenterAtHaz = a + legDir * bestHazAlong;

            float chosenOffset = _chosenAvoidTotalOffset;
            bool hasSafeSide = false;

            if ((_avoidPhase == AvoidancePhase.Approaching || _avoidPhase == AvoidancePhase.Passing)
                && _avoidingHazardId == activeHaz.hazardId
                && _committedSide != 0)
            {
                chosenOffset = _committedSide < 0 ? candLeft : candRight;
                hasSafeSide = true;
            }
            else
            {
                bool leftOk = IsLateralSideClear(activeHaz, candLeft, halfRoadW, halfVehW, roadCenterAtHaz, roadRight, bestHazAlong, bestHazHalfL, legDir, a, 0.15f);
                bool rightOk = IsLateralSideClear(activeHaz, candRight, halfRoadW, halfVehW, roadCenterAtHaz, roadRight, bestHazAlong, bestHazHalfL, legDir, a, 0.15f);

                // Fallback: allow controlled road-shoulder margin (0.65m beyond road edge) if clear of buildings/fences
                if (!leftOk && !rightOk)
                {
                    leftOk = IsLateralSideClear(activeHaz, candLeft, halfRoadW + 0.65f, halfVehW, roadCenterAtHaz, roadRight, bestHazAlong, bestHazHalfL, legDir, a, 0.0f);
                    rightOk = IsLateralSideClear(activeHaz, candRight, halfRoadW + 0.65f, halfVehW, roadCenterAtHaz, roadRight, bestHazAlong, bestHazHalfL, legDir, a, 0.0f);
                }

                if (leftOk && rightOk)
                {
                    bool pickLeft = Mathf.Abs(candLeft - baseLane) <= Mathf.Abs(candRight - baseLane);
                    chosenOffset = pickLeft ? candLeft : candRight;
                    _committedSide = pickLeft ? -1 : 1;
                    hasSafeSide = true;
                }
                else if (leftOk)
                {
                    chosenOffset = candLeft;
                    _committedSide = -1;
                    hasSafeSide = true;
                }
                else if (rightOk)
                {
                    chosenOffset = candRight;
                    _committedSide = 1;
                    hasSafeSide = true;
                }
            }

            if (hasSafeSide)
            {
                _avoidingHazardId = activeHaz.hazardId;
                _chosenAvoidTotalOffset = chosenOffset;
                _driver.hazardAvoidOffsetM = chosenOffset - baseLane;
                _driver.hasActiveHazardAvoidance = true;

                bool isAbreast = distBumperToHazard <= 1.5f;
                if (isAbreast)
                {
                    _avoidPhase = AvoidancePhase.Passing;
                    _driver.hazardSpeedFactor = 0.65f;
                    _driver.hazardStateOverride = "PASSING HAZARD";
                    responseStatus = $"PASSING HAZARD ({activeHaz.hazardType})";
                }
                else
                {
                    _avoidPhase = AvoidancePhase.Approaching;
                    bool avoidingLeft = _committedSide < 0;
                    _driver.hazardSpeedFactor = 0.72f;
                    _driver.hazardStateOverride = avoidingLeft ? "AVOIDING LEFT" : "AVOIDING RIGHT";
                    responseStatus = $"{_driver.hazardStateOverride} ({activeHaz.hazardType}, {Mathf.Max(0f, distBumperToHazard):F0}m)";
                }
            }
            else
            {
                // Both sides tightly constrained: pick the wider clear direction forward AND mark segment for forward reroute at next node
                float leftRoom = (bestHazLat - bestHazHalfW) - (-halfRoadW);
                float rightRoom = halfRoadW - (bestHazLat + bestHazHalfW);
                bool pickLeft = leftRoom >= rightRoom;
                _committedSide = pickLeft ? -1 : 1;
                _avoidingHazardId = activeHaz.hazardId;
                _chosenAvoidTotalOffset = pickLeft
                    ? Mathf.Max(-halfRoadW + halfVehW * 0.5f, candLeft)
                    : Mathf.Min(halfRoadW - halfVehW * 0.5f, candRight);
                _avoidPhase = AvoidancePhase.Approaching;

                _driver.hazardAvoidOffsetM = _chosenAvoidTotalOffset - baseLane;
                _driver.hasActiveHazardAvoidance = true;
                _driver.PlanForwardRerouteAvoiding(_driver.CurrentSegmentId);
                _driver.hazardSpeedFactor = 0.48f;
                _driver.hazardStateOverride = "PLANNING ALTERNATIVE PATH";
                responseStatus = $"PLANNING ALTERNATIVE PATH ({activeHaz.hazardType})";
                if (_loggedStops.Add(activeHaz.hazardId))
                    RecordHistoryEvent(activeHaz.hazardId, activeHaz.hazardType, _driver.CurrentSegmentId, 0.9f, activeHaz.severity, activeHaz.riskScore, "Rerouting", responseStatus);
            }
        }

        private bool IsLateralSideClear(
            RoadHazardData currentHaz, float candidateOffset, float halfRoadW, float halfVehW,
            Vector3 roadCenterAtHaz, Vector3 roadRight, float hazAlong, float hazHalfL, Vector3 legDir, Vector3 legStart, float edgeMargin)
        {
            // 1. Keep vehicle within drivable road / shoulder bounds
            if (candidateOffset - halfVehW < -halfRoadW + edgeMargin) return false;
            if (candidateOffset + halfVehW > halfRoadW - edgeMargin) return false;

            // 2. Check other vehicles & reserved corridors on the same road leg
            foreach (var other in CarDriver.AllDrivers)
            {
                if (other == null || other == _driver || !other.enabled) continue;
                Vector3 rel = new Vector3(other.transform.position.x - legStart.x, 0f, other.transform.position.z - legStart.z);
                float oAlong = Vector3.Dot(rel, legDir);
                float oLat = Vector3.Dot(rel, roadRight);
                float oFwdAlong = Vector3.Dot(other.transform.forward, legDir);
                float oAlongFuture = oAlong + oFwdAlong * other.currentSpeedMps * 2.5f;
                float minA = Mathf.Min(oAlong, oAlongFuture);
                float maxA = Mathf.Max(oAlong, oAlongFuture);

                if (maxA >= hazAlong - hazHalfL - 8f && minA <= hazAlong + hazHalfL + 10f)
                {
                    float minLatGap = halfVehW + other.vehicleWidth * 0.5f + 0.55f;
                    if (Mathf.Abs(oLat - candidateOffset) < minLatGap)
                        return false;
                    if (other.IsPassingOrAvoiding && _driver.CurrentSegmentId == other.ReservedSegmentId &&
                        Mathf.Abs(other.ReservedTotalOffset - candidateOffset) < halfVehW + other.ReservedHalfWidth)
                        return false;
                }
            }

            // 3. Check static obstacles (buildings/fences/other hazards) via OverlapBox
            Vector3 probeCenter = roadCenterAtHaz + roadRight * candidateOffset + Vector3.up * 1.0f;
            var hits = Physics.OverlapBox(probeCenter, new Vector3(halfVehW, 0.6f, hazHalfL + 1.0f), Quaternion.LookRotation(legDir, Vector3.up));
            foreach (var col in hits)
            {
                if (col == null || col.isTrigger) continue;
                if (col.GetComponentInParent<CarDriver>() != null) continue;
                var hitHaz = col.GetComponentInParent<RoadHazardData>();
                if (hitHaz != null && hitHaz == currentHaz) continue;
                // Ignore road surface mesh itself (on layer 8 Roads)
                if (col.gameObject.layer == 8) continue;
                return false;
            }

            return true;
        }

        private static void TryGetHazardRoadBounds(RoadHazardData h, Vector3 roadRight, Vector3 legDir, out Vector3 worldCenter, out float halfW, out float halfL)
        {
            int id = h.GetInstanceID();
            Bounds combined = default;
            bool hasBounds = !h.isDynamic && _cachedHazardBounds.TryGetValue(id, out combined);

            if (!hasBounds)
            {
                var renderers = h.GetComponentsInChildren<Renderer>(false);
                foreach (var r in renderers)
                {
                    if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                    if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                    else combined.Encapsulate(r.bounds);
                }

                if (!hasBounds)
                {
                    var cols = h.GetComponentsInChildren<Collider>(false);
                    foreach (var c in cols)
                    {
                        if (c == null) continue;
                        if (!hasBounds) { combined = c.bounds; hasBounds = true; }
                        else combined.Encapsulate(c.bounds);
                    }
                }

                if (hasBounds && !h.isDynamic)
                    _cachedHazardBounds[id] = combined;
            }

            if (hasBounds)
            {
                worldCenter = combined.center;
                float projW = Mathf.Abs(roadRight.x) * combined.extents.x + Mathf.Abs(roadRight.z) * combined.extents.z;
                float projL = Mathf.Abs(legDir.x) * combined.extents.x + Mathf.Abs(legDir.z) * combined.extents.z;
                halfW = Mathf.Clamp(projW, 0.55f, 6.0f);
                halfL = Mathf.Clamp(projL, 0.55f, 5.0f);
                return;
            }

            worldCenter = h.transform.position;
            halfW = 1.1f;
            halfL = 1.1f;
        }

        public void EvaluateRouteHazards()
        {
            if (_driver == null || !_driver.enabled) return;
            var edges = _driver.GetRemainingRouteEdges();
            if (edges.Count == 0) return;

            routeSummary = $"{_driver.CurrentFromNodeId} -> {_driver.destinationNodeId} ({edges.Count} segs)";

            var api = RoadMemoryApiClient.Instance;
            if (api == null || !api.isBackendConnected || api.CachedHazards.Count == 0)
            {
                UpcomingAlerts.Clear();
                return;
            }

            UpcomingAlerts.Clear();
            float accumulatedRouteDist = 0f;

            for (int eIdx = 0; eIdx < edges.Count; eIdx++)
            {
                RoadEdge e = edges[eIdx];
                if (e == null || e.points == null || e.points.Count < 2) continue;

                float edgeLength = e.lengthM > 0f ? e.lengthM : ComputePolylineLength(e.points);
                float startOffset = eIdx == 0 ? ProjectDistanceAlongPolyline(e.points, transform.position) : 0f;

                if (api.HazardsBySegment.TryGetValue(e.segmentId, out var segHazards) && segHazards.Count > 0)
                {
                    for (int hIdx = 0; hIdx < segHazards.Count; hIdx++)
                    {
                        var h = segHazards[hIdx];
                        if (h == null) continue;

                    if (h.status == "Resolved")
                    {
                        if (_knownAlertStatuses.TryGetValue(h.hazard_id, out var prevSt) && prevSt != "Resolved")
                        {
                            _knownAlertStatuses[h.hazard_id] = "Resolved";
                            RecordHistoryEvent(h.hazard_id, h.hazard_type, e.segmentId, h.detection_confidence, h.severity, h.risk_score, "Resolved", "Alert cleared after backend resolution");
                        }
                        continue;
                    }

                    Vector3 hPos = new Vector3(h.x, 0f, h.z);
                    float hazAlongEdge = ProjectDistanceAlongPolyline(e.points, hPos);
                    float distToHazard = eIdx == 0
                        ? (hazAlongEdge <= startOffset - 2.0f ? -1f : Mathf.Max(0f, hazAlongEdge - startOffset))
                        : accumulatedRouteDist + hazAlongEdge;

                    if (distToHazard >= 0f && distToHazard <= monitoringRangeM)
                    {
                        var alert = new RouteHazardAlert
                        {
                            hazardId = h.hazard_id,
                            hazardType = h.hazard_type,
                            severity = string.IsNullOrEmpty(h.severity) ? "Medium" : h.severity,
                            riskScore = h.risk_score,
                            confidence = h.detection_confidence,
                            roadSegmentId = h.road_segment_id,
                            status = string.IsNullOrEmpty(h.status) ? "Active" : h.status,
                            distanceAlongRouteM = distToHazard,
                            source = h.source,
                            worldPosition = hPos
                        };
                        UpcomingAlerts.Add(alert);

                        if (!_knownAlertStatuses.TryGetValue(h.hazard_id, out var oldSt) || oldSt != alert.status)
                        {
                            _knownAlertStatuses[h.hazard_id] = alert.status;
                            string note = alert.status == "Probably Repaired"
                                ? "Hazard may be repaired — re-evaluating route"
                                : $"Route alert ({distToHazard:F0}m ahead)";
                            RecordHistoryEvent(h.hazard_id, h.hazard_type, e.segmentId, h.detection_confidence, alert.severity, h.risk_score, alert.status, note);
                        }
                        }
                    }
                }

                accumulatedRouteDist += eIdx == 0 ? Mathf.Max(0f, edgeLength - startOffset) : edgeLength;
                if (accumulatedRouteDist > monitoringRangeM) break;
            }

            UpcomingAlerts.Sort((a, b) => a.distanceAlongRouteM.CompareTo(b.distanceAlongRouteM));

            // Request FastAPI risk-aware reroute for High or high-confidence Medium hazards ahead
            var primary = PrimaryAlert;
            if (primary == null) return;

            bool isHigh = string.Equals(primary.severity, "High", StringComparison.OrdinalIgnoreCase);
            bool isMedium = string.Equals(primary.severity, "Medium", StringComparison.OrdinalIgnoreCase);
            bool isProbablyRepaired = string.Equals(primary.status, "Probably Repaired", StringComparison.OrdinalIgnoreCase);

            string evalKey = $"{primary.hazardId}_{_driver.CurrentToNodeId}_{_driver.destinationNodeId}";
            if (!isProbablyRepaired &&
                !_evaluatingReroute &&
                _lastEvaluatedHazardKey != evalKey &&
                (isHigh || (isMedium && primary.confidence >= rerouteMinConfidence)) &&
                !string.IsNullOrEmpty(_driver.CurrentToNodeId) &&
                !string.IsNullOrEmpty(_driver.destinationNodeId) &&
                _driver.CurrentToNodeId != _driver.destinationNodeId)
            {
                _evaluatingReroute = true;
                _lastEvaluatedHazardKey = evalKey;
                string blockedSeg = primary.roadSegmentId;

                api.RequestRoute(_driver.CurrentToNodeId, _driver.destinationNodeId, 3.0f, (resp, err) =>
                {
                    _evaluatingReroute = false;
                    if (resp == null || resp.risk_weighted == null || resp.shortest == null || RoadNetwork.Instance == null)
                        return;

                    bool avoidsHazard = true;
                    if (resp.risk_weighted.segment_ids != null)
                    {
                        foreach (var sid in resp.risk_weighted.segment_ids)
                            if (sid == blockedSeg) { avoidsHazard = false; break; }
                    }

                    float baseRisk = Mathf.Max(0.01f, resp.shortest.risk_exposure);
                    float riskReduction = (baseRisk - resp.risk_weighted.risk_exposure) / baseRisk;
                    bool withinDistBudget = resp.risk_weighted.distance_m <= Mathf.Max(10f, resp.shortest.distance_m) * rerouteMaxExtraDistanceRatio;

                    if (avoidsHazard && (riskReduction >= rerouteMinRiskReduction || resp.risk_weighted.segment_ids.Length > 0) && withinDistBudget)
                    {
                        var newEdges = ConvertRouteToEdges(resp.risk_weighted);
                        if (newEdges != null && newEdges.Count > 0)
                        {
                            _driver.ApplyReroute(newEdges, _driver.destinationNodeId);
                            responseStatus = $"REROUTING — Safer route (+{(resp.risk_weighted.distance_m - resp.shortest.distance_m):F0}m)";
                            RecordHistoryEvent(primary.hazardId, primary.hazardType, blockedSeg, primary.confidence, primary.severity, primary.riskScore, "Rerouted", responseStatus);
                        }
                    }
                });
            }
        }

        private static List<RoadEdge> ConvertRouteToEdges(RoutePathDto path)
        {
            if (path == null || path.segment_ids == null || path.node_ids == null) return null;
            if (path.node_ids.Length < path.segment_ids.Length + 1) return null;

            var list = new List<RoadEdge>(path.segment_ids.Length);
            for (int i = 0; i < path.segment_ids.Length; i++)
            {
                RoadEdge edge = RoadNetwork.Instance.GetEdgeBySegmentAndFrom(path.segment_ids[i], path.node_ids[i]);
                if (edge == null) return null;
                list.Add(edge);
            }
            return list;
        }

        private void RecordHistoryEvent(string hazId, string hazType, string segId, float conf, string sev, float risk, string status, string note)
        {
            if (_tracker == null) return;
            _tracker.ReportHistory.Insert(0, new VehicleHazardReportEntry
            {
                hazardId = hazId,
                hazardType = hazType,
                timestamp = DateTime.Now.ToString("HH:mm:ss"),
                roadSegmentId = segId,
                confidence = conf,
                severity = sev,
                riskScore = risk,
                status = status,
                matchedExisting = true,
                source = "Route Hazard Monitor",
                backendAccepted = true,
                backendNote = note
            });
        }

        private static float ComputePolylineLength(List<Vector3> pts)
        {
            float len = 0f;
            for (int i = 1; i < pts.Count; i++)
                len += Vector3.Distance(new Vector3(pts[i - 1].x, 0f, pts[i - 1].z), new Vector3(pts[i].x, 0f, pts[i].z));
            return len;
        }

        private static float ProjectDistanceAlongPolyline(List<Vector3> pts, Vector3 pos)
        {
            Vector3 p = new Vector3(pos.x, 0f, pos.z);
            float bestDistSq = float.MaxValue;
            float bestCumulative = 0f;
            float cumulative = 0f;

            for (int i = 1; i < pts.Count; i++)
            {
                Vector3 a = new Vector3(pts[i - 1].x, 0f, pts[i - 1].z);
                Vector3 b = new Vector3(pts[i].x, 0f, pts[i].z);
                Vector3 ab = b - a;
                float segLen = ab.magnitude;
                float t = segLen > 0.001f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / (segLen * segLen)) : 0f;
                Vector3 proj = a + ab * t;
                float dSq = (p - proj).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestCumulative = cumulative + segLen * t;
                }
                cumulative += segLen;
            }
            return bestCumulative;
        }
    }
}
