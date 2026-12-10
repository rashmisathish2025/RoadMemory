using System.Collections.Generic;
using RoadMemory.Data;
using UnityEngine;

namespace RoadMemory.Vehicles
{
    // Drives a vehicle along the road network: follows planned campus routes,
    // maintains strict bumper-to-bumper & lateral separation, passes slower/stopped
    // vehicles when road space permits, and responds to route hazard alerts.
    public class CarDriver : MonoBehaviour
    {
        [Header("Speed")]
        [Tooltip("1 = drive at the road's speed limit. 0.8 = slower, 1.2 = faster.")]
        public float speedMultiplier = 1f;
        public float acceleration = 3.2f;    // metres per second squared
        public float turnSpeed = 120f;       // degrees per second
        public float arriveDistance = 1.5f;  // how close counts as "reached the waypoint"
        [Tooltip("Minimum non-zero movement speed (m/s) during manoeuvres and congestion.")]
        public float minSpeedMps = 1.3f;

        [Header("Lane")]
        public bool driveOnLeft = true;      // India drives on the left
        public float laneOffset = 1.0f;      // metres away from the road centreline

        [Header("Spawn")]
        [Tooltip("Optional starting road_segment_id; if empty, chooses a unique random road segment.")]
        public string initialSegmentId;
        [Tooltip("Vertical offset above road_master y_m so vehicles sit flush on the road mesh.")]
        public float roadSurfaceYOffset = 0.055f;

        [Header("Physical Dimensions & Separation")]
        public float vehicleWidth = 1.82f;
        public float vehicleLength = 4.50f;
        public float lateralSteerSpeed = 2.6f;
        public float safeFollowGapM = 3.2f;   // bumper-to-bumper following gap
        public float hardStopGapM = 1.1f;     // minimum bumper-to-bumper stop gap

        [Header("Info (read-only)")]
        public string currentRoad;
        public float currentSpeedMps;
        public string drivingState = "NORMAL DRIVING";
        public string destinationNodeId;

        [HideInInspector]
        public float hazardSpeedFactor = 1.0f;
        [HideInInspector]
        public string hazardStateOverride;
        [HideInInspector]
        public float hazardAvoidOffsetM;      // set by VehicleRouteAdvisor for physical hazards
        [HideInInspector]
        public bool hasActiveHazardAvoidance; // true while actively avoiding/passing a road hazard

        RoadEdge edge;
        int targetIndex;
        float _distanceTravelledM;
        float _tripStartTime;
        float _currentAvoidOffsetM;
        float _vehiclePassOffsetM;
        public static readonly List<CarDriver> AllDrivers = new List<CarDriver>();
        static readonly RaycastHit[] _hitBuffer = new RaycastHit[16];
        static RoadHazardData[] _cachedHazards;
        static float _lastHazardCacheTime = -10f;
        const int EnvObstacleMask = ~((1 << 8) | (1 << 10) | (1 << 11));

        CarDriver _passingTarget;
        Rigidbody _rb;
        float _envAvoidOffsetM;
        int _envAvoidSide;
        float _envAvoidHoldTimer;
        float _envScanTimer;
        float _cachedEnvFactor = 1f;
        float _cachedEnvMaxSpeed = float.MaxValue;
        float _lastEnvHitDist = float.MaxValue;
        float _stuckTimer;
        bool _isExecutingUTurn;
        Vector3 _uTurnTargetDir;
        readonly List<RoadEdge> _plannedEdges = new List<RoadEdge>();
        readonly HashSet<string> _blockedSegments = new HashSet<string>();
        int _plannedCursor;

        public string CurrentSegmentId => edge != null ? edge.segmentId : initialSegmentId;
        public string CurrentFromNodeId => edge != null ? edge.fromNode : "";
        public string CurrentToNodeId => edge != null ? edge.toNode : "";
        public RoadEdge CurrentEdge => edge;
        public int CurrentTargetIndex => targetIndex;
        public float DistanceTravelledM => _distanceTravelledM;
        public float TripDurationSec => Time.time - _tripStartTime;
        public float HeadingDeg => transform.eulerAngles.y;
        public IReadOnlyList<RoadEdge> PlannedEdges => _plannedEdges;
        public int PlannedCursor => _plannedCursor;
        public float CurrentAvoidOffsetM => _currentAvoidOffsetM;
        public bool IsPassingOrAvoiding => hasActiveHazardAvoidance || _passingTarget != null;
        public string ReservedSegmentId => edge != null ? edge.segmentId : "";
        public float ReservedTotalOffset => (driveOnLeft ? -1f : 1f) * laneOffset + _currentAvoidOffsetM;
        public float ReservedHalfWidth => vehicleWidth * 0.5f + 0.45f;

        void OnEnable()
        {
            if (!AllDrivers.Contains(this))
                AllDrivers.Add(this);
        }

        void OnDisable()
        {
            AllDrivers.Remove(this);
        }

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            if (_rb == null)
                _rb = gameObject.AddComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.useGravity = false;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var col = GetComponent<BoxCollider>();
            if (col != null)
                col.isTrigger = false;
        }

        void Start()
        {
            _tripStartTime = Time.time;
            if (RoadNetwork.Instance == null || !RoadNetwork.Instance.IsLoaded)
            {
                Debug.LogError("CarDriver: no loaded RoadNetwork in the scene. Add the RoadNetwork object first.");
                enabled = false;
                return;
            }

            // Adjust real physical dimensions & manoeuvrability per vehicle category
            if (gameObject.name.StartsWith("Shuttle"))
            {
                vehicleWidth = 2.36f;
                vehicleLength = 8.20f;
                turnSpeed = 78f;
                lateralSteerSpeed = 1.9f;
                safeFollowGapM = 4.2f;
                hardStopGapM = 1.5f;
                minSpeedMps = 1.1f;
            }
            else if (gameObject.name.StartsWith("SUV"))
            {
                vehicleWidth = 1.94f;
                vehicleLength = 4.70f;
                turnSpeed = 110f;
                lateralSteerSpeed = 2.4f;
                safeFollowGapM = 3.2f;
                hardStopGapM = 1.2f;
                minSpeedMps = 1.4f;
            }
            else if (gameObject.name.StartsWith("Buggy"))
            {
                vehicleWidth = 1.42f;
                vehicleLength = 3.00f;
                turnSpeed = 135f;
                lateralSteerSpeed = 2.5f;
                safeFollowGapM = 2.6f;
                hardStopGapM = 1.0f;
                minSpeedMps = 1.15f;
            }
            else if (gameObject.name.StartsWith("Scooter"))
            {
                vehicleWidth = 0.72f;
                vehicleLength = 1.98f;
                turnSpeed = 165f;
                lateralSteerSpeed = 3.1f;
                safeFollowGapM = 2.0f;
                hardStopGapM = 0.8f;
                minSpeedMps = 1.3f;
            }
            else if (gameObject.name.StartsWith("Bicycle"))
            {
                vehicleWidth = 0.55f;
                vehicleLength = 1.84f;
                turnSpeed = 175f;
                lateralSteerSpeed = 3.2f;
                safeFollowGapM = 1.8f;
                hardStopGapM = 0.7f;
                minSpeedMps = 1.0f;
            }
            else
            {
                minSpeedMps = 1.4f;
            }

            RoadEdge startEdge = RoadNetwork.Instance.GetEdgeBySegmentId(initialSegmentId);
            if (startEdge != null && !IsSpawnPointCrowded(startEdge))
                SpawnOnEdge(startEdge);
            else
                Respawn();

            PlanRouteFromCurrentEdge();
        }

        bool IsSpawnPointCrowded(RoadEdge candidate)
        {
            if (candidate == null || candidate.points == null || candidate.points.Count < 2) return true;
            Vector3 dir = candidate.points[1] - candidate.points[0];
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) dir.Normalize();
            Vector3 spawnPos = candidate.points[0] + LaneOffsetVector(dir);

            foreach (var other in AllDrivers)
            {
                if (other == null || other == this || other.CurrentEdge == null) continue;
                float minDist = (vehicleLength + other.vehicleLength) * 0.5f + 3.5f;
                if (Vector3.Distance(spawnPos, other.transform.position) < minDist)
                    return true;
            }
            return false;
        }

        void FixedUpdate()
        {
            if (edge == null) return;
            float dt = Time.fixedDeltaTime;

            if (_isExecutingUTurn)
            {
                StepSmoothUTurn(dt);
                return;
            }

            // Evaluate traffic ahead, side-to-side separation, predictive TTC, and intelligent passing
            float trafficFactor = EvaluateTrafficAndPassing(out string trafficState, out float maxTrafficSpeedMps);

            // Evaluate physical environment obstacles ahead (railings, fences, walls, trees, pedestrians, barriers)
            float envFactor = EvaluateEnvironmentObstacles(dt, out float envMaxSpeedMps);
            maxTrafficSpeedMps = Mathf.Min(maxTrafficSpeedMps, envMaxSpeedMps);

            // Unified lateral offset: physical hazard avoidance > environment BoxCast avoidance > vehicle passing
            float requestedAvoid = hasActiveHazardAvoidance
                ? hazardAvoidOffsetM
                : (Mathf.Abs(_envAvoidOffsetM) > 0.05f ? _envAvoidOffsetM : _vehiclePassOffsetM);

            float baseSignOffset = (driveOnLeft ? -1f : 1f) * laneOffset;
            float roadHalf = edge != null ? edge.roadWidthM * 0.5f : 3.2f;
            float maxRoadHalf = hasActiveHazardAvoidance
                ? roadHalf + 0.65f - vehicleWidth * 0.5f
                : roadHalf - vehicleWidth * 0.5f - 0.15f;
            float desiredTotal = Mathf.Clamp(baseSignOffset + requestedAvoid, -maxRoadHalf, maxRoadHalf);
            float desiredAvoid = desiredTotal - baseSignOffset;

            // Never steer sideways into an adjacent vehicle beside us
            if (IsSideBlockedByAdjacentVehicle(desiredAvoid - _currentAvoidOffsetM))
                desiredAvoid = _currentAvoidOffsetM;

            float steerFactor = Mathf.Clamp01(currentSpeedMps / 1.2f);
            _currentAvoidOffsetM = Mathf.MoveTowards(_currentAvoidOffsetM, desiredAvoid, lateralSteerSpeed * steerFactor * dt);

            Vector3 a = edge.points[Mathf.Clamp(targetIndex - 1, 0, edge.points.Count - 1)];
            Vector3 b = edge.points[Mathf.Clamp(targetIndex, 0, edge.points.Count - 1)];
            Vector3 leg = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float legLen = leg.magnitude;
            Vector3 legDir = legLen > 0.001f ? leg / legLen : transform.forward;
            float vehAlong = Vector3.Dot(new Vector3(transform.position.x - a.x, 0f, transform.position.z - a.z), legDir);

            Vector3 target = GetTarget();
            Vector3 toTarget = target - transform.position;
            Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);

            if (flat.magnitude < arriveDistance || vehAlong >= legLen - 0.35f)
            {
                AdvanceTarget();
                return;
            }
            Vector3 dir = flat.normalized;
            if (Vector3.Dot(dir, legDir) < 0.05f)
                dir = legDir;

            Quaternion want = Quaternion.LookRotation(dir, Vector3.up);
            Quaternion nextRot = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * dt);
            if (_rb != null) _rb.MoveRotation(nextRot);
            else transform.rotation = nextRot;

            float align = Mathf.Clamp01(Vector3.Dot(transform.forward, dir));
            float corner = Mathf.Lerp(0.50f, 1f, align);
            float combinedFactor = Mathf.Min(
                Mathf.Clamp(trafficFactor, 0.25f, 1f),
                Mathf.Min(Mathf.Clamp(hazardSpeedFactor, 0.35f, 1f), Mathf.Clamp(envFactor, 0.25f, 1f)));
            float rawTargetSpeed = edge.speedLimitMps * speedMultiplier * corner * combinedFactor;
            float targetSpeed = Mathf.Max(minSpeedMps, rawTargetSpeed);
            targetSpeed = Mathf.Min(targetSpeed, maxTrafficSpeedMps);

            float accelRate = targetSpeed < currentSpeedMps ? acceleration * 2.6f : acceleration;
            currentSpeedMps = Mathf.MoveTowards(currentSpeedMps, targetSpeed, accelRate * dt);
            if (maxTrafficSpeedMps >= minSpeedMps && currentSpeedMps < minSpeedMps)
                currentSpeedMps = minSpeedMps;

            Vector3 step = transform.forward * (currentSpeedMps * dt);
            Vector3 nextPos = transform.position + step;
            nextPos.y = Mathf.MoveTowards(transform.position.y, target.y, 2.5f * dt);

            // Hard physical footprint guard: never step into another vehicle or solid collider,
            // and never stay at speed=0 (immediately reroute / U-turn onto a clear path).
            bool envBlocked = _lastEnvHitDist < 4.5f && !IsStepClearOfPhysicsObstacles(step);
            bool vehBlocked = !IsNextPositionClearOfVehicles(nextPos);
            if (vehBlocked || envBlocked)
            {
                currentSpeedMps = Mathf.Max(minSpeedMps * 0.45f, 0.45f);
                drivingState = envBlocked ? "PLANNING ALTERNATIVE PATH" : "YIELDING (Rerouting)";
                if (envBlocked)
                {
                    InitiateSmoothUTurnRecovery(markBlocked: true);
                    return;
                }
                _stuckTimer += dt;
                if (_stuckTimer >= 0.45f)
                    InitiateSmoothUTurnRecovery(markBlocked: false);
                return;
            }

            _stuckTimer = 0f;

            if (!string.IsNullOrEmpty(hazardStateOverride))
                drivingState = hazardStateOverride;
            else if (Mathf.Abs(_envAvoidOffsetM) > 0.15f)
                drivingState = _envAvoidSide < 0 ? "AVOIDING LEFT (Obstacle)" : "AVOIDING RIGHT (Obstacle)";
            else if (Mathf.Abs(_vehiclePassOffsetM) > 0.15f)
                drivingState = "OVERTAKING";
            else if (trafficFactor < 0.95f || maxTrafficSpeedMps < rawTargetSpeed)
                drivingState = trafficState;
            else
                drivingState = "NORMAL DRIVING";

            _distanceTravelledM += step.magnitude;
            if (_rb != null) _rb.MovePosition(nextPos);
            else transform.position = nextPos;
        }

        void StepSmoothUTurn(float dt)
        {
            Quaternion want = Quaternion.LookRotation(_uTurnTargetDir, Vector3.up);
            Quaternion nextRot = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * 1.85f * dt);
            if (_rb != null) _rb.MoveRotation(nextRot);
            else transform.rotation = nextRot;

            drivingState = "U-TURN RECOVERY";
            float dot = Vector3.Dot(transform.forward, _uTurnTargetDir);

            // Maintain non-zero manoeuvring speed along a collision-free forward arc
            float creepSpeed = Mathf.Max(minSpeedMps * 0.65f, 0.55f);
            currentSpeedMps = creepSpeed;
            Vector3 step = transform.forward * (creepSpeed * dt);
            Vector3 nextPos = transform.position + step;
            if (IsStepClearOfPhysicsObstacles(step) && IsNextPositionClearOfVehicles(nextPos))
            {
                _distanceTravelledM += step.magnitude;
                if (_rb != null) _rb.MovePosition(nextPos);
                else transform.position = nextPos;
            }

            if (dot >= 0.72f)
            {
                _isExecutingUTurn = false;
                _stuckTimer = 0f;
                _envAvoidOffsetM = 0f;
                _envAvoidSide = 0;
            }
        }

        void InitiateSmoothUTurnRecovery(bool markBlocked)
        {
            _stuckTimer = 0f;
            if (edge == null || RoadNetwork.Instance == null) return;

            if (markBlocked)
                MarkSegmentBlocked(edge.segmentId);

            RoadEdge reverseEdge = RoadNetwork.Instance.GetEdgeBySegmentAndFrom(edge.segmentId, edge.toNode);
            if (reverseEdge == null && edge.points != null && edge.points.Count >= 2)
            {
                // Construct a temporary return edge back to edge.fromNode if this road was one-way
                var revPts = new List<Vector3>(edge.points);
                revPts.Reverse();
                reverseEdge = new RoadEdge
                {
                    segmentId = edge.segmentId,
                    roadName = edge.roadName,
                    fromNode = edge.toNode,
                    toNode = edge.fromNode,
                    points = revPts,
                    speedLimitMps = edge.speedLimitMps,
                    roadWidthM = edge.roadWidthM,
                    lengthM = edge.lengthM
                };
            }

            if (reverseEdge != null && reverseEdge.points != null && reverseEdge.points.Count >= 2)
            {
                int revTarget = Mathf.Clamp(reverseEdge.points.Count - targetIndex, 1, reverseEdge.points.Count - 1);
                Vector3 a = reverseEdge.points[revTarget - 1];
                Vector3 b = reverseEdge.points[revTarget];
                Vector3 retDir = new Vector3(b.x - a.x, 0f, b.z - a.z);
                if (retDir.sqrMagnitude < 0.001f || Vector3.Dot(retDir.normalized, transform.forward) > 0.25f)
                    retDir = -transform.forward;
                else
                    retDir.Normalize();

                edge = reverseEdge;
                targetIndex = revTarget;
                currentRoad = edge.roadName;
                hazardAvoidOffsetM = 0f;
                hasActiveHazardAvoidance = false;
                _envAvoidOffsetM = 0f;
                _envAvoidSide = 0;
                _vehiclePassOffsetM = 0f;
                _passingTarget = null;

                _uTurnTargetDir = retDir;
                _isExecutingUTurn = true;

                var altEdges = RoadNetwork.Instance.FindLocalPath(edge.toNode, destinationNodeId, _blockedSegments);
                if (altEdges != null && altEdges.Count > 0)
                    ApplyReroute(altEdges, destinationNodeId);
                else
                    PlanRouteFromCurrentEdge(_blockedSegments);
                return;
            }

            // One-way fallback: switch to a different outgoing edge at fromNode and rotate smoothly toward it
            var altFrom = RoadNetwork.Instance.GetOutgoing(edge.fromNode);
            if (altFrom != null)
            {
                foreach (var o in altFrom)
                {
                    if (o != null && o.segmentId != edge.segmentId && !_blockedSegments.Contains(o.segmentId))
                    {
                        edge = o;
                        targetIndex = 1;
                        currentRoad = edge.roadName;
                        Vector3 d = edge.points[1] - edge.points[0];
                        d.y = 0f;
                        _uTurnTargetDir = d.sqrMagnitude > 0.001f ? d.normalized : -transform.forward;
                        _isExecutingUTurn = true;
                        PlanRouteFromCurrentEdge(_blockedSegments);
                        return;
                    }
                }
            }
        }

        static bool IsIgnoredEnvironmentCollider(Collider col, Transform selfRoot, bool ignoreActiveHazard)
        {
            if (col == null || col.isTrigger) return true;
            if (col.transform.IsChildOf(selfRoot)) return true;
            int layer = col.gameObject.layer;
            // Ignore Roads (8), GreenSpaces (10), CampusGround (11)
            if (layer == 8 || layer == 10 || layer == 11) return true;
            if (col.GetComponentInParent<SpeedBreakerMarker>() != null) return true;
            if (col.GetComponentInParent<CarDriver>() != null) return true;
            if (ignoreActiveHazard && col.GetComponentInParent<RoadHazardData>() != null) return true;
            return false;
        }

        float EvaluateEnvironmentObstacles(float dt, out float envMaxSpeedMps)
        {
            if (edge == null || edge.points == null || edge.points.Count < 2)
            {
                envMaxSpeedMps = float.MaxValue;
                _lastEnvHitDist = float.MaxValue;
                return 1f;
            }

            if (_envAvoidHoldTimer > 0f)
                _envAvoidHoldTimer -= dt;

            _envScanTimer -= dt;
            if (_envScanTimer > 0f)
            {
                envMaxSpeedMps = _cachedEnvMaxSpeed;
                return _cachedEnvFactor;
            }
            _envScanTimer = 0.10f;

            envMaxSpeedMps = float.MaxValue;
            float lookDist = Mathf.Clamp(currentSpeedMps * 2.1f + 2.5f, 4.5f, 13.5f);
            Vector3 origin = transform.position + Vector3.up * 0.72f + transform.forward * (vehicleLength * 0.5f);
            Vector3 halfExtents = new Vector3(vehicleWidth * 0.48f, 0.50f, 0.25f);

            int hitCount = Physics.BoxCastNonAlloc(origin, halfExtents, transform.forward, _hitBuffer, transform.rotation, lookDist, EnvObstacleMask, QueryTriggerInteraction.Ignore);
            float closestDist = float.MaxValue;
            Collider closestCol = null;
            for (int i = 0; i < hitCount; i++)
            {
                var hit = _hitBuffer[i];
                if (IsIgnoredEnvironmentCollider(hit.collider, transform, hasActiveHazardAvoidance)) continue;
                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    closestCol = hit.collider;
                }
            }

            _lastEnvHitDist = closestDist;

            if (closestCol == null)
            {
                if (_envAvoidHoldTimer <= 0f)
                {
                    _envAvoidOffsetM = 0f;
                    _envAvoidSide = 0;
                }
                _cachedEnvMaxSpeed = float.MaxValue;
                _cachedEnvFactor = 1f;
                return 1f;
            }

            // Pick and commit to a clear left/right side around the railing/wall/tree/pedestrian
            if (_envAvoidSide == 0)
            {
                int idx = Mathf.Clamp(targetIndex, 1, edge.points.Count - 1);
                Vector3 legDir = (edge.points[idx] - edge.points[idx - 1]);
                legDir.y = 0f;
                if (legDir.sqrMagnitude > 0.001f) legDir.Normalize();
                else legDir = transform.forward;
                Vector3 roadRight = Vector3.Cross(Vector3.up, legDir);

                float halfRoadW = edge.roadWidthM * 0.5f;
                float halfVehW = vehicleWidth * 0.5f;
                float baseSignOffset = (driveOnLeft ? -1f : 1f) * laneOffset;
                float shift = Mathf.Min(2.4f, Mathf.Max(1.2f, halfRoadW - halfVehW - 0.2f));

                bool leftClear = (baseSignOffset - shift - halfVehW) >= (-halfRoadW + 0.1f) &&
                    !IsCorridorBlockedByPhysics(origin - roadRight * shift, legDir, lookDist * 0.75f, halfVehW);
                bool rightClear = (baseSignOffset + shift + halfVehW) <= (halfRoadW - 0.1f) &&
                    !IsCorridorBlockedByPhysics(origin + roadRight * shift, legDir, lookDist * 0.75f, halfVehW);

                if (leftClear && rightClear)
                {
                    _envAvoidSide = Mathf.Abs(baseSignOffset - shift) <= Mathf.Abs(baseSignOffset + shift) ? -1 : 1;
                    _envAvoidOffsetM = _envAvoidSide * shift;
                }
                else if (leftClear)
                {
                    _envAvoidSide = -1;
                    _envAvoidOffsetM = -shift;
                }
                else if (rightClear)
                {
                    _envAvoidSide = 1;
                    _envAvoidOffsetM = shift;
                }
                _envAvoidHoldTimer = 1.6f;
            }

            if (closestDist < 1.8f)
            {
                envMaxSpeedMps = Mathf.Max(minSpeedMps * 0.55f, 0.55f);
                if (_envAvoidSide == 0)
                    InitiateSmoothUTurnRecovery(markBlocked: true);
            }
            else if (closestDist < 5.0f)
                envMaxSpeedMps = Mathf.Lerp(Mathf.Max(minSpeedMps * 0.55f, 0.6f), 2.2f, (closestDist - 1.8f) / 3.2f);

            _cachedEnvMaxSpeed = envMaxSpeedMps;
            _cachedEnvFactor = closestDist < 5.0f ? 0.45f : 0.75f;
            return _cachedEnvFactor;
        }

        bool IsCorridorBlockedByPhysics(Vector3 centerStart, Vector3 dir, float dist, float halfW)
        {
            int count = Physics.BoxCastNonAlloc(centerStart, new Vector3(halfW, 0.45f, 0.25f), dir, _hitBuffer, Quaternion.LookRotation(dir, Vector3.up), dist, EnvObstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!IsIgnoredEnvironmentCollider(_hitBuffer[i].collider, transform, false))
                    return true;
            }
            return false;
        }

        bool IsStepClearOfPhysicsObstacles(Vector3 step)
        {
            float castDist = step.magnitude + 0.35f;
            Vector3 origin = transform.position + Vector3.up * 0.72f;
            Vector3 halfExtents = new Vector3(vehicleWidth * 0.46f, 0.48f, vehicleLength * 0.48f);
            int count = Physics.BoxCastNonAlloc(origin, halfExtents, transform.forward, _hitBuffer, transform.rotation, castDist, EnvObstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!IsIgnoredEnvironmentCollider(_hitBuffer[i].collider, transform, false))
                    return false;
            }
            return true;
        }

        void OnCollisionEnter(Collision collision)
        {
            if (collision == null || collision.collider == null) return;
            if (IsIgnoredEnvironmentCollider(collision.collider, transform, false)) return;
            Debug.LogWarning($"[CarDriver] {name} physical contact with {collision.collider.name} on {CurrentSegmentId}");
        }

        bool IsNextPositionClearOfVehicles(Vector3 candidatePos)
        {
            var allDrivers = AllDrivers;
            Vector3 myFwd = transform.forward;
            Vector3 myRight = transform.right;
            float myHalfL = vehicleLength * 0.5f;
            float myHalfW = vehicleWidth * 0.5f;

            foreach (var other in allDrivers)
            {
                if (other == null || other == this || !other.enabled) continue;
                Vector3 delta = other.transform.position - candidatePos;
                delta.y = 0f;
                float fwdProj = Vector3.Dot(delta, myFwd);
                if (fwdProj <= 0.05f) continue;

                float latProj = Mathf.Abs(Vector3.Dot(delta, myRight));
                Vector3 otherFwd = other.transform.forward;
                Vector3 otherRight = other.transform.right;
                float otherExtentFwd = Mathf.Abs(Vector3.Dot(otherFwd, myFwd)) * (other.vehicleLength * 0.5f)
                                     + Mathf.Abs(Vector3.Dot(otherRight, myFwd)) * (other.vehicleWidth * 0.5f);
                float otherExtentLat = Mathf.Abs(Vector3.Dot(otherFwd, myRight)) * (other.vehicleLength * 0.5f)
                                     + Mathf.Abs(Vector3.Dot(otherRight, myRight)) * (other.vehicleWidth * 0.5f);

                float edgeGapLong = fwdProj - (myHalfL + otherExtentFwd);
                float edgeGapLat = latProj - (myHalfW + otherExtentLat);
                if (edgeGapLong < 0.35f && edgeGapLat < 0.35f)
                    return false;
            }
            return true;
        }

        float EvaluateTrafficAndPassing(out string state, out float maxTrafficSpeedMps)
        {
            state = "NORMAL DRIVING";
            float factor = 1.0f;
            maxTrafficSpeedMps = float.MaxValue;
            var allDrivers = AllDrivers;

            Vector3 myFwd = transform.forward;
            Vector3 myRight = transform.right;
            float myHalfL = vehicleLength * 0.5f;
            float myHalfW = vehicleWidth * 0.5f;
            float distToMyEnd = edge != null && edge.points.Count > 0
                ? Vector3.Distance(transform.position, edge.points[edge.points.Count - 1])
                : 999f;

            CarDriver blockingLead = null;
            float bestLeadEdgeGap = float.MaxValue;

            foreach (var other in allDrivers)
            {
                if (other == null || other == this || !other.enabled) continue;
                Vector3 delta = other.transform.position - transform.position;
                delta.y = 0f;

                float fwdProj = Vector3.Dot(delta, myFwd);
                float latProj = Mathf.Abs(Vector3.Dot(delta, myRight));

                Vector3 otherFwd = other.transform.forward;
                Vector3 otherRight = other.transform.right;
                float otherExtentFwd = Mathf.Abs(Vector3.Dot(otherFwd, myFwd)) * (other.vehicleLength * 0.5f)
                                     + Mathf.Abs(Vector3.Dot(otherRight, myFwd)) * (other.vehicleWidth * 0.5f);
                float otherExtentLat = Mathf.Abs(Vector3.Dot(otherFwd, myRight)) * (other.vehicleLength * 0.5f)
                                     + Mathf.Abs(Vector3.Dot(otherRight, myRight)) * (other.vehicleWidth * 0.5f);

                float edgeGapLong = fwdProj - (myHalfL + otherExtentFwd);
                float edgeGapLat = latProj - (myHalfW + otherExtentLat);
                float sameDirDot = Vector3.Dot(myFwd, otherFwd);

                // 1. Strict forward OBB separation (never overlap or pass through!)
                if (fwdProj > 0.05f && edgeGapLat < 0.55f)
                {
                    if (edgeGapLong <= hardStopGapM)
                    {
                        if (edgeGapLong < bestLeadEdgeGap)
                        {
                            bestLeadEdgeGap = edgeGapLong;
                            blockingLead = other;
                        }
                        factor = Mathf.Min(factor, 0.25f);
                        // If lead is moving same direction and we still have >0.45m gap, match 75% of its speed;
                        // if <0.45m or oncoming/crossing, yield to 0 so we never rear-end or overlap!
                        float minCruise = Mathf.Max(minSpeedMps * 0.45f, 0.45f);
                        float cap = (sameDirDot > 0.35f && edgeGapLong > 0.45f)
                            ? Mathf.Max(minCruise, other.currentSpeedMps * 0.75f)
                            : minCruise;
                        maxTrafficSpeedMps = Mathf.Min(maxTrafficSpeedMps, cap);
                        state = sameDirDot > 0.35f ? "Following Vehicle" : "YIELDING (Clearance)";
                    }
                    else if (edgeGapLong <= safeFollowGapM + 2.5f)
                    {
                        float t = Mathf.InverseLerp(hardStopGapM, safeFollowGapM + 2.5f, edgeGapLong);
                        float f = Mathf.Lerp(0.15f, 0.85f, t);
                        if (f < factor)
                        {
                            factor = f;
                            state = "Following Vehicle";
                        }
                        if (sameDirDot > 0.35f)
                        {
                            float matchSpeed = Mathf.Max(minSpeedMps * 0.55f, other.currentSpeedMps * 0.92f);
                            maxTrafficSpeedMps = Mathf.Min(maxTrafficSpeedMps, Mathf.Lerp(matchSpeed, 99f, t));
                        }
                        else if (other.GetInstanceID() < GetInstanceID())
                        {
                            maxTrafficSpeedMps = Mathf.Min(maxTrafficSpeedMps, Mathf.Lerp(0.4f, 2.0f, t));
                            state = "YIELDING";
                        }
                        if (edgeGapLong < bestLeadEdgeGap)
                        {
                            bestLeadEdgeGap = edgeGapLong;
                            blockingLead = other;
                        }
                    }
                }

                // 2. Predictive Time-To-Collision (0.8s & 1.6s ahead) for oncoming & crossing paths
                if (delta.magnitude < 22f)
                {
                    for (int stepIdx = 1; stepIdx <= 2; stepIdx++)
                    {
                        float t = stepIdx * 0.8f;
                        Vector3 myFuture = transform.position + myFwd * (currentSpeedMps * t);
                        Vector3 otherFuture = other.transform.position + otherFwd * (other.currentSpeedMps * t);
                        Vector3 fDelta = otherFuture - myFuture;
                        fDelta.y = 0f;
                        float fFwd = Vector3.Dot(fDelta, myFwd);
                        float fLat = Mathf.Abs(Vector3.Dot(fDelta, myRight));
                        float fGapLong = fFwd - (myHalfL + otherExtentFwd);
                        float fGapLat = fLat - (myHalfW + otherExtentLat);

                        if (fFwd > 0.05f && fGapLong < 1.2f && fGapLat < 0.45f)
                        {
                            bool yieldToOther = sameDirDot > 0.35f
                                || other.GetInstanceID() < GetInstanceID()
                                || Mathf.Abs(_currentAvoidOffsetM) > Mathf.Abs(other.CurrentAvoidOffsetM) + 0.15f;
                            if (yieldToOther)
                            {
                                factor = Mathf.Min(factor, 0.38f);
                                if (sameDirDot <= 0.35f)
                                {
                                    maxTrafficSpeedMps = Mathf.Min(maxTrafficSpeedMps, stepIdx == 1 ? 0.6f : 1.2f);
                                    state = "YIELDING (Predictive)";
                                }
                            }
                            break;
                        }
                    }
                }

                // 3. Intersection conflict check with deterministic tie-breaker
                if (edge != null && other.CurrentEdge != null &&
                    edge.toNode == other.CurrentToNodeId &&
                    edge.segmentId != other.CurrentSegmentId &&
                    distToMyEnd < 11f)
                {
                    float otherDistToNode = Vector3.Distance(
                        other.transform.position,
                        other.CurrentEdge.points[other.CurrentEdge.points.Count - 1]);
                    bool otherHasPriority = otherDistToNode < distToMyEnd - 0.5f ||
                        (Mathf.Abs(otherDistToNode - distToMyEnd) <= 0.5f && other.GetInstanceID() < GetInstanceID());

                    if (otherHasPriority && otherDistToNode < 10.5f && delta.magnitude < (myHalfL + otherExtentFwd) + 4.5f)
                    {
                        float yf = 0.35f;
                        if (yf < factor)
                        {
                            factor = yf;
                            state = "YIELDING";
                        }
                        if (distToMyEnd < 4.5f)
                            maxTrafficSpeedMps = Mathf.Min(maxTrafficSpeedMps, 0.5f);
                    }
                }
            }

            // 3. Intelligent Passing: if blocked by a slower/stationary vehicle and not already avoiding a hazard or passing
            if (!hasActiveHazardAvoidance && _passingTarget == null && blockingLead != null && edge != null && edge.points.Count >= 2)
            {
                float normalMax = edge.speedLimitMps * speedMultiplier;
                bool leadIsSlower = blockingLead.currentSpeedMps < normalMax * 0.72f || blockingLead.currentSpeedMps < 1.5f;
                if (leadIsSlower && TryChoosePassingOffset(blockingLead, allDrivers, out float passOffset))
                {
                    _passingTarget = blockingLead;
                    _vehiclePassOffsetM = passOffset;
                    // Allow moving around the obstruction rather than staying stuck at 0 speed
                    if (factor < 0.60f && bestLeadEdgeGap > 0.35f)
                    {
                        factor = 0.65f;
                        state = passOffset < 0f ? "AVOIDING LEFT (Passing)" : "AVOIDING RIGHT (Passing)";
                    }
                }
            }
            else if (_passingTarget != null)
            {
                // Hold committed passing offset until our rear bumper clears the passed vehicle's front bumper
                Vector3 delta = _passingTarget.transform.position - transform.position;
                float fwd = Vector3.Dot(delta, myFwd);
                float minClear = (vehicleLength + _passingTarget.vehicleLength) * 0.5f + 1.8f;
                if (fwd < -minClear || Vector3.Distance(transform.position, _passingTarget.transform.position) > minClear + 7f)
                {
                    _passingTarget = null;
                    _vehiclePassOffsetM = 0f;
                }
                else if (factor < 0.60f && bestLeadEdgeGap > 0.35f)
                {
                    factor = 0.65f;
                    state = _vehiclePassOffsetM < 0f ? "AVOIDING LEFT (Passing)" : "AVOIDING RIGHT (Passing)";
                }
            }

            return factor;
        }

        bool IsSideBlockedByAdjacentVehicle(float deltaOffset)
        {
            if (Mathf.Abs(deltaOffset) < 0.05f) return false;
            float sideDir = Mathf.Sign(deltaOffset);
            var allDrivers = AllDrivers;
            foreach (var other in allDrivers)
            {
                if (other == null || other == this || !other.enabled) continue;
                Vector3 delta = other.transform.position - transform.position;
                delta.y = 0f;
                float fwd = Mathf.Abs(Vector3.Dot(delta, transform.forward));
                float latSigned = Vector3.Dot(delta, transform.right);
                if (fwd < (vehicleLength + other.vehicleLength) * 0.5f + 1.2f &&
                    latSigned * sideDir > 0f &&
                    Mathf.Abs(latSigned) < (vehicleWidth + other.vehicleWidth) * 0.5f + 0.9f)
                {
                    return true;
                }
            }
            return false;
        }

        bool TryChoosePassingOffset(CarDriver lead, IReadOnlyList<CarDriver> allDrivers, out float chosenPassOffset)
        {
            chosenPassOffset = 0f;
            int idx = Mathf.Clamp(targetIndex, 1, edge.points.Count - 1);
            Vector3 a = edge.points[idx - 1];
            Vector3 b = edge.points[idx];
            Vector3 legDir = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float legLen = legDir.magnitude;
            if (legLen < 1f) return false;
            legDir /= legLen;
            Vector3 roadRight = Vector3.Cross(Vector3.up, legDir);

            float halfRoadW = edge.roadWidthM * 0.5f;
            float halfVehW = vehicleWidth * 0.5f;
            float baseLane = (driveOnLeft ? -1f : 1f) * laneOffset;

            Vector3 leadRel = new Vector3(lead.transform.position.x - a.x, 0f, lead.transform.position.z - a.z);
            float leadAlong = Vector3.Dot(leadRel, legDir);
            float leadLat = Vector3.Dot(leadRel, roadRight);
            float clearance = halfVehW + lead.vehicleWidth * 0.5f + 0.65f;

            float candLeft = leadLat - clearance;
            float candRight = leadLat + clearance;

            bool leftOk = IsPassingCorridorClear(candLeft, halfRoadW, halfVehW, leadAlong, lead.vehicleLength * 0.5f, legDir, roadRight, a, allDrivers, lead);
            bool rightOk = IsPassingCorridorClear(candRight, halfRoadW, halfVehW, leadAlong, lead.vehicleLength * 0.5f, legDir, roadRight, a, allDrivers, lead);

            if (!leftOk && !rightOk) return false;

            float totalChosen = (leftOk && rightOk)
                ? (Mathf.Abs(candLeft - baseLane) <= Mathf.Abs(candRight - baseLane) ? candLeft : candRight)
                : (leftOk ? candLeft : candRight);
            chosenPassOffset = totalChosen - baseLane;
            return true;
        }

        bool IsPassingCorridorClear(
            float candOffset, float halfRoadW, float halfVehW, float leadAlong, float leadHalfL,
            Vector3 legDir, Vector3 roadRight, Vector3 legStart, IReadOnlyList<CarDriver> allDrivers, CarDriver lead)
        {
            if (candOffset - halfVehW < -halfRoadW + 0.15f) return false;
            if (candOffset + halfVehW > halfRoadW - 0.15f) return false;

            float vehAlong = Vector3.Dot(new Vector3(transform.position.x - legStart.x, 0f, transform.position.z - legStart.z), legDir);

            foreach (var other in allDrivers)
            {
                if (other == null || other == this || other == lead || !other.enabled) continue;
                Vector3 rel = new Vector3(other.transform.position.x - legStart.x, 0f, other.transform.position.z - legStart.z);
                float oAlong = Vector3.Dot(rel, legDir);
                float oLat = Vector3.Dot(rel, roadRight);
                float oFwdAlong = Vector3.Dot(other.transform.forward, legDir);

                // Predict oncoming vehicle travel over the next 2.5s so we never pass into oncoming traffic
                float oAlongFuture = oAlong + oFwdAlong * other.currentSpeedMps * 2.5f;
                float minA = Mathf.Min(oAlong, oAlongFuture);
                float maxA = Mathf.Max(oAlong, oAlongFuture);

                if (maxA >= vehAlong - 3f && minA <= leadAlong + leadHalfL + 10f)
                {
                    if (Mathf.Abs(oLat - candOffset) < halfVehW + other.vehicleWidth * 0.5f + 0.65f)
                        return false;
                }

                // Coordinated space reservation: reject if another vehicle already reserved this lateral corridor
                if (other.IsPassingOrAvoiding && edge != null && other.ReservedSegmentId == edge.segmentId &&
                    maxA >= vehAlong - 6f && minA <= leadAlong + leadHalfL + 12f)
                {
                    if (Mathf.Abs(other.ReservedTotalOffset - candOffset) < halfVehW + other.ReservedHalfWidth)
                        return false;
                }
            }

            // Also check physical hazards in the passing corridor
            if (_cachedHazards == null || Time.time - _lastHazardCacheTime > 2.0f)
            {
                _cachedHazards = FindObjectsByType<RoadHazardData>(FindObjectsSortMode.None);
                _lastHazardCacheTime = Time.time;
            }
            var hazards = _cachedHazards;
            foreach (var h in hazards)
            {
                if (h == null || !h.gameObject.activeInHierarchy || h.status == "Resolved") continue;
                Vector3 hRel = new Vector3(h.transform.position.x - legStart.x, 0f, h.transform.position.z - legStart.z);
                float hAlong = Vector3.Dot(hRel, legDir);
                float hLat = Vector3.Dot(hRel, roadRight);
                if (hAlong >= vehAlong - 2f && hAlong <= leadAlong + leadHalfL + 7f)
                {
                    if (Mathf.Abs(hLat - candOffset) < halfVehW + 1.3f)
                        return false;
                }
            }

            return true;
        }

        public void PlanRouteFromCurrentEdge(HashSet<string> avoidSegments = null)
        {
            _plannedEdges.Clear();
            _plannedCursor = 0;
            if (edge == null || RoadNetwork.Instance == null) return;

            var mergedAvoid = avoidSegments != null ? new HashSet<string>(avoidSegments) : new HashSet<string>();
            foreach (var b in _blockedSegments) mergedAvoid.Add(b);

            for (int attempt = 0; attempt < 6; attempt++)
            {
                string dest = RoadNetwork.Instance.GetRandomReachableNode(edge.toNode);
                if (string.IsNullOrEmpty(dest)) continue;
                var path = RoadNetwork.Instance.FindLocalPath(edge.toNode, dest, mergedAvoid);
                if (path != null && path.Count >= 2)
                {
                    _plannedEdges.AddRange(path);
                    destinationNodeId = dest;
                    return;
                }
            }
            destinationNodeId = edge.toNode;
        }

        public void ApplyReroute(List<RoadEdge> futureEdges, string newDestinationNode)
        {
            if (futureEdges == null || futureEdges.Count == 0) return;
            _plannedEdges.Clear();
            _plannedEdges.AddRange(futureEdges);
            _plannedCursor = 0;
            if (!string.IsNullOrEmpty(newDestinationNode))
                destinationNodeId = newDestinationNode;
        }

        public void MarkSegmentBlocked(string segmentId)
        {
            if (!string.IsNullOrEmpty(segmentId))
                _blockedSegments.Add(segmentId);
        }

        /// <summary>
        /// Plans a forward-only alternative route from the next intersection ahead (edge.toNode)
        /// that avoids the blocked segment, without ever reversing or spinning in place.
        /// </summary>
        public bool PlanForwardRerouteAvoiding(string blockedSegmentId)
        {
            if (edge == null || RoadNetwork.Instance == null) return false;
            MarkSegmentBlocked(blockedSegmentId);

            var altEdges = RoadNetwork.Instance.FindLocalPath(edge.toNode, destinationNodeId, _blockedSegments);
            if (altEdges != null && altEdges.Count > 0)
            {
                ApplyReroute(altEdges, destinationNodeId);
                return true;
            }

            PlanRouteFromCurrentEdge(_blockedSegments);
            return _plannedEdges.Count > 0;
        }

        public List<RoadEdge> GetRemainingRouteEdges()
        {
            var list = new List<RoadEdge>();
            if (edge != null) list.Add(edge);
            for (int i = _plannedCursor; i < _plannedEdges.Count; i++)
            {
                if (_plannedEdges[i] != null) list.Add(_plannedEdges[i]);
            }
            return list;
        }

        Vector3 GetTarget()
        {
            Vector3 a = edge.points[targetIndex - 1];
            Vector3 b = edge.points[targetIndex];
            Vector3 legDir = b - a;
            legDir.y = 0f;
            float legLen = legDir.magnitude;
            if (legLen > 0.001f)
                legDir /= legLen;

            Vector3 right = Vector3.Cross(Vector3.up, legDir);
            Vector3 baseLane = (driveOnLeft ? -right : right) * laneOffset;
            Vector3 avoidVec = right * _currentAvoidOffsetM;

            Vector3 toVeh = new Vector3(transform.position.x - a.x, 0f, transform.position.z - a.z);
            float along = Mathf.Max(0f, Vector3.Dot(toVeh, legDir));
            float lookAhead = Mathf.Clamp(currentSpeedMps * 1.15f, 4.5f, 8.5f);
            float proj = Mathf.Clamp(along + lookAhead, 0f, legLen);
            Vector3 lookPt = a + legDir * proj + baseLane + avoidVec;
            lookPt.y = Mathf.Lerp(a.y, b.y, legLen > 0.001f ? proj / legLen : 1f) + roadSurfaceYOffset;
            return lookPt;
        }

        Vector3 LaneOffsetVector(Vector3 travelDir)
        {
            Vector3 right = Vector3.Cross(Vector3.up, travelDir);
            return (driveOnLeft ? -right : right) * laneOffset;
        }

        void AdvanceTarget()
        {
            targetIndex++;
            if (targetIndex < edge.points.Count) return;

            while (_plannedCursor < _plannedEdges.Count)
            {
                RoadEdge plannedNext = _plannedEdges[_plannedCursor++];
                if (plannedNext != null && plannedNext.fromNode == edge.toNode)
                {
                    edge = plannedNext;
                    targetIndex = 1;
                    currentRoad = edge.roadName;
                    return;
                }
            }

            RoadEdge next = ChooseNext(edge);
            if (next == null)
            {
                Respawn();
                PlanRouteFromCurrentEdge();
                return;
            }
            edge = next;
            targetIndex = 1;
            currentRoad = edge.roadName;
            PlanRouteFromCurrentEdge();
        }

        RoadEdge ChooseNext(RoadEdge from)
        {
            List<RoadEdge> options = RoadNetwork.Instance.GetOutgoing(from.toNode);
            if (options == null || options.Count == 0) return null;

            var candidates = new List<RoadEdge>();
            foreach (var o in options)
            {
                if (o.toNode != from.fromNode &&
                    !_blockedSegments.Contains(o.segmentId) &&
                    !RoadNetwork.Instance.IsDeadEndNode(o.toNode, o.fromNode))
                {
                    candidates.Add(o);
                }
            }
            if (candidates.Count == 0)
            {
                foreach (var o in options)
                    if (o.toNode != from.fromNode && !_blockedSegments.Contains(o.segmentId))
                        candidates.Add(o);
            }
            if (candidates.Count == 0)
            {
                foreach (var o in options)
                    if (o.toNode != from.fromNode) candidates.Add(o);
            }
            if (candidates.Count == 0)
            {
                // Cul-de-sac dead end: smoothly U-turn onto the return edge
                RoadEdge ret = options[0];
                if (ret.points != null && ret.points.Count >= 2)
                {
                    Vector3 d = ret.points[1] - ret.points[0];
                    d.y = 0f;
                    if (d.sqrMagnitude > 0.001f)
                    {
                        _uTurnTargetDir = d.normalized;
                        _isExecutingUTurn = true;
                    }
                }
                return ret;
            }

            return candidates[Random.Range(0, candidates.Count)];
        }

        void Respawn()
        {
            var occupied = new HashSet<string>();
            foreach (var other in AllDrivers)
            {
                if (other != this && other.edge != null && !string.IsNullOrEmpty(other.edge.segmentId))
                    occupied.Add(other.edge.segmentId);
            }

            RoadEdge e = RoadNetwork.Instance.GetUniqueRandomEdge(occupied);
            if (e == null) return;
            SpawnOnEdge(e);
        }

        void SpawnOnEdge(RoadEdge e)
        {
            edge = e;
            targetIndex = 1;
            currentRoad = e.roadName;
            currentSpeedMps = minSpeedMps;

            Vector3 dir = e.points[1] - e.points[0];
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
                dir.Normalize();
            Vector3 pos = e.points[0] + LaneOffsetVector(dir);
            pos.y += roadSurfaceYOffset;
            transform.position = pos;
            if (dir != Vector3.zero)
                transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            if (_rb != null)
            {
                _rb.position = transform.position;
                _rb.rotation = transform.rotation;
            }
            Physics.SyncTransforms();
        }
    }
}
