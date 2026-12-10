using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using RoadMemory.Vehicles;
using UnityEngine;
using UnityEngine.Networking;

namespace RoadMemory.Network
{
    [Serializable]
    public class Vector3Dto
    {
        public float x;
        public float y;
        public float z;
    }

    [Serializable]
    public class TelemetryPayload
    {
        public string vehicle_id;
        public string vehicle_type;
        public float x;
        public float y;
        public float z;
        public float speed_kmh;
        public float heading_deg;
        public Vector3Dto acceleration;
        public Vector3Dto gyroscope;
        public string road_segment_id;
        public bool is_simulated = true;
        public string timestamp;
    }

    [Serializable]
    public class BackendHazardItem
    {
        public string hazard_id;
        public string hazard_type;
        public string road_segment_id;
        public string severity;
        public float risk_score;
        public float detection_confidence;
        public string source;
        public string status;
        public int report_count;
        public string timestamp;
        public float x;
        public float z;
    }

    [Serializable]
    public class BackendHazardListResponse
    {
        public int count;
        public BackendHazardItem[] hazards;
    }

    [Serializable]
    public class RouteWaypointDto
    {
        public string node_id;
        public float x_m;
        public float z_m;
    }

    [Serializable]
    public class RoutePathDto
    {
        public string[] segment_ids;
        public string[] node_ids;
        public RouteWaypointDto[] waypoints;
        public float travel_time_s;
        public float distance_m;
        public float risk_exposure;
    }

    [Serializable]
    public class RouteResponseDto
    {
        public string start;
        public string end;
        public float lambda;
        public RoutePathDto shortest;
        public RoutePathDto risk_weighted;
    }

    [Serializable]
    public class PredictRiskRequestDto
    {
        public string hazard_type;
        public float confidence;
        public float imu_impact;
        public float speed;
    }

    [Serializable]
    public class PredictRiskResponseDto
    {
        public string predicted_severity;
        public float risk_score;
        public string model_name;
        public bool trained_on_simulated_data;
    }

    [Serializable]
    public class HazardReportRequestDto
    {
        public string vehicle_id;
        public string hazard_type;
        public float confidence;
        public float x;
        public float y;
        public float z;
        public string road_segment_id;
        public float imu_impact;
        public float speed_kmh;
        public string source;
        public bool is_simulated = true;
        public string timestamp;
    }

    [Serializable]
    public class HazardReportResponseDto
    {
        public int hazard_id;
        public string segment;
        public string action;
        public string risk_category;
        public float risk_score;
        public string model_used;
    }

    [Serializable]
    public class SegmentRiskItemDto
    {
        public string road_segment_id;
        public float risk;
        public string source;
    }

    [Serializable]
    public class SegmentRiskListResponseDto
    {
        public string model_used;
        public string note;
        public int total_segments;
        public int returned;
        public SegmentRiskItemDto[] segments;
    }

    /// <summary>
    /// Non-blocking FastAPI client for Unity:
    /// - Streams simulated vehicle telemetry at a configurable interval.
    /// - Polls active/resolved hazards & GraphSAGE segment risk estimates from FastAPI.
    /// - Provides async XGBoost prediction, hazard reporting, and risk-aware routing callbacks.
    /// </summary>
    public class RoadMemoryApiClient : MonoBehaviour
    {
        public static RoadMemoryApiClient Instance { get; private set; }

        [Header("Backend Connection")]
        public string apiBaseUrl = "http://127.0.0.1:8000";
        public int requestTimeoutSeconds = 3;
        public float telemetryIntervalSeconds = 2.0f;
        public float hazardPollIntervalSeconds = 5.0f;

        [Header("Route Visualization")]
        public bool requestSampleRouteOnStart = false;
        public string sampleStartNode = "NODE_728330708";
        public string sampleEndNode = "NODE_14040730563";
        public float routeLambda = 3.0f;

        [Header("Status (Read-Only)")]
        public bool isBackendConnected;
        public string lastStatusMessage = "Not started";
        public string lastSuccessfulUpdateUtc = "Never";
        public int activeBackendHazardsCount;
        public string segmentRiskModelUsed = "unavailable";

        public readonly Dictionary<string, SegmentRiskItemDto> SegmentRisks = new Dictionary<string, SegmentRiskItemDto>();
        public readonly List<BackendHazardItem> CachedHazards = new List<BackendHazardItem>();
        public readonly Dictionary<string, List<BackendHazardItem>> HazardsBySegment = new Dictionary<string, List<BackendHazardItem>>();
        public readonly Dictionary<string, string> LastTelemetryTxByVehicle = new Dictionary<string, string>();
        private readonly Dictionary<string, GameObject> _hazardGoById = new Dictionary<string, GameObject>();
        public RouteResponseDto LastRouteResponse { get; private set; }

        private readonly Dictionary<string, float> _prevSpeeds = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _prevHeadings = new Dictionary<string, float>();
        private LineRenderer _routeLine;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            StopAllCoroutines();
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            SetupRouteRenderer();
            StartCoroutine(CheckHealthAndSegmentRisksCoroutine());
            StartCoroutine(TelemetryLoop());
            StartCoroutine(HazardPollLoop());

            if (requestSampleRouteOnStart)
                RequestRoute(sampleStartNode, sampleEndNode, routeLambda);
        }

        public void ReconnectNow()
        {
            StartCoroutine(CheckHealthAndSegmentRisksCoroutine());
        }

        private void SetupRouteRenderer()
        {
            _routeLine = GetComponent<LineRenderer>();
            if (_routeLine == null)
                _routeLine = gameObject.AddComponent<LineRenderer>();

            _routeLine.startWidth = 2.2f;
            _routeLine.endWidth = 2.2f;
            _routeLine.useWorldSpace = true;
            _routeLine.positionCount = 0;
            _routeLine.material = new Material(Shader.Find("Sprites/Default"));
            _routeLine.startColor = new Color(0.13f, 0.83f, 0.93f, 0.95f);
            _routeLine.endColor = new Color(0.10f, 0.85f, 0.55f, 0.95f);
        }

        public void ClearRouteHighlight()
        {
            if (_routeLine != null)
                _routeLine.positionCount = 0;
        }

        private IEnumerator CheckHealthAndSegmentRisksCoroutine()
        {
            using var req = UnityWebRequest.Get($"{apiBaseUrl}/health");
            req.timeout = requestTimeoutSeconds;
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                isBackendConnected = true;
                lastStatusMessage = "Connected to RoadMemory FastAPI";
                lastSuccessfulUpdateUtc = DateTime.Now.ToString("HH:mm:ss");
                yield return FetchSegmentRisksCoroutine();
            }
            else
            {
                isBackendConnected = false;
                lastStatusMessage = $"BACKEND DISCONNECTED ({req.error})";
            }
        }

        private IEnumerator FetchSegmentRisksCoroutine()
        {
            using var req = UnityWebRequest.Get($"{apiBaseUrl}/risk/segments?limit=2500");
            req.timeout = requestTimeoutSeconds;
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success) yield break;

            var resp = JsonUtility.FromJson<SegmentRiskListResponseDto>(req.downloadHandler.text);
            if (resp != null && resp.segments != null)
            {
                segmentRiskModelUsed = string.IsNullOrEmpty(resp.model_used) ? "precomputed" : resp.model_used;
                SegmentRisks.Clear();
                foreach (var s in resp.segments)
                {
                    if (!string.IsNullOrEmpty(s.road_segment_id))
                        SegmentRisks[s.road_segment_id] = s;
                }
            }
        }

        private IEnumerator TelemetryLoop()
        {
            var wait = new WaitForSeconds(telemetryIntervalSeconds);
            while (true)
            {
                yield return wait;
                if (!isBackendConnected) continue;
                var drivers = FindObjectsByType<CarDriver>(FindObjectsSortMode.None);
                foreach (var d in drivers)
                {
                    if (d == null || !d.enabled) continue;
                    yield return SendVehicleTelemetry(d);
                }
            }
        }

        private IEnumerator SendVehicleTelemetry(CarDriver d)
        {
            string vid = d.gameObject.name;
            float speedKmh = d.currentSpeedMps * 3.6f;
            float heading = d.transform.eulerAngles.y;

            _prevSpeeds.TryGetValue(vid, out float prevSpeed);
            _prevHeadings.TryGetValue(vid, out float prevHeading);
            float dt = Mathf.Max(0.1f, telemetryIntervalSeconds);
            float accelForward = (d.currentSpeedMps - prevSpeed) / dt;
            float yawRate = Mathf.DeltaAngle(prevHeading, heading) / dt;
            _prevSpeeds[vid] = d.currentSpeedMps;
            _prevHeadings[vid] = heading;

            var payload = new TelemetryPayload
            {
                vehicle_id = vid,
                vehicle_type = InferVehicleType(vid),
                x = d.transform.position.x,
                y = d.transform.position.y,
                z = d.transform.position.z,
                speed_kmh = speedKmh,
                heading_deg = heading,
                acceleration = new Vector3Dto { x = 0f, y = accelForward, z = 9.81f },
                gyroscope = new Vector3Dto { x = 0f, y = yawRate, z = 0f },
                road_segment_id = d.CurrentSegmentId,
                is_simulated = true,
                timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss")
            };

            string json = JsonUtility.ToJson(payload);
            using var req = new UnityWebRequest($"{apiBaseUrl}/telemetry", "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = requestTimeoutSeconds;
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                isBackendConnected = true;
                lastStatusMessage = "Streaming telemetry";
                string ts = DateTime.Now.ToString("HH:mm:ss");
                lastSuccessfulUpdateUtc = ts;
                LastTelemetryTxByVehicle[vid] = ts;
            }
            else
            {
                isBackendConnected = false;
                lastStatusMessage = "BACKEND DISCONNECTED";
            }
        }

        private IEnumerator HazardPollLoop()
        {
            var wait = new WaitForSeconds(hazardPollIntervalSeconds);
            while (true)
            {
                yield return PollHazardsOnce();
                yield return wait;
            }
        }

        public IEnumerator PollHazardsOnce()
        {
            using var req = UnityWebRequest.Get($"{apiBaseUrl}/hazards?limit=500");
            req.timeout = requestTimeoutSeconds;
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                isBackendConnected = false;
                lastStatusMessage = "BACKEND DISCONNECTED";
                yield break;
            }

            isBackendConnected = true;
            lastSuccessfulUpdateUtc = DateTime.Now.ToString("HH:mm:ss");
            var resp = JsonUtility.FromJson<BackendHazardListResponse>(req.downloadHandler.text);
            if (resp != null && resp.hazards != null)
            {
                if (_hazardGoById.Count == 0)
                {
                    foreach (var hd in FindObjectsByType<RoadMemory.Data.RoadHazardData>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        if (hd != null && !string.IsNullOrEmpty(hd.hazardId))
                            _hazardGoById[hd.hazardId] = hd.gameObject;
                    }
                }

                CachedHazards.Clear();
                CachedHazards.AddRange(resp.hazards);
                foreach (var kv in HazardsBySegment) kv.Value.Clear();

                int active = 0;
                foreach (var h in resp.hazards)
                {
                    if (h.status == "Active") active++;
                    if (!string.IsNullOrEmpty(h.road_segment_id))
                    {
                        if (!HazardsBySegment.TryGetValue(h.road_segment_id, out var list))
                        {
                            list = new List<BackendHazardItem>(4);
                            HazardsBySegment[h.road_segment_id] = list;
                        }
                        list.Add(h);
                    }
                    if (_hazardGoById.TryGetValue(h.hazard_id, out var go) && go != null)
                    {
                        bool shouldShow = h.status == "Active";
                        if (go.activeSelf != shouldShow)
                            go.SetActive(shouldShow);
                    }
                }
                activeBackendHazardsCount = active;
            }
        }

        public void RequestXGBoostPrediction(string hazardType, float confidence, float imuImpact, float speedKmh, Action<PredictRiskResponseDto, string> onDone)
        {
            StartCoroutine(PredictRiskCoroutine(hazardType, confidence, imuImpact, speedKmh, onDone));
        }

        private IEnumerator PredictRiskCoroutine(string hazardType, float confidence, float imuImpact, float speedKmh, Action<PredictRiskResponseDto, string> onDone)
        {
            var payload = new PredictRiskRequestDto
            {
                hazard_type = hazardType,
                confidence = Mathf.Clamp01(confidence),
                imu_impact = Mathf.Max(0f, imuImpact),
                speed = Mathf.Max(0f, speedKmh)
            };
            using var req = new UnityWebRequest($"{apiBaseUrl}/predict/risk", "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload)));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = requestTimeoutSeconds;
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                isBackendConnected = true;
                lastSuccessfulUpdateUtc = DateTime.Now.ToString("HH:mm:ss");
                onDone?.Invoke(JsonUtility.FromJson<PredictRiskResponseDto>(req.downloadHandler.text), null);
            }
            else
            {
                onDone?.Invoke(null, req.error);
            }
        }

        public void SendHazardReport(HazardReportRequestDto payload, Action<HazardReportResponseDto, string> onDone)
        {
            StartCoroutine(SendHazardReportCoroutine(payload, onDone));
        }

        private IEnumerator SendHazardReportCoroutine(HazardReportRequestDto payload, Action<HazardReportResponseDto, string> onDone)
        {
            using var req = new UnityWebRequest($"{apiBaseUrl}/report", "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload)));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = requestTimeoutSeconds;
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                isBackendConnected = true;
                lastSuccessfulUpdateUtc = DateTime.Now.ToString("HH:mm:ss");
                onDone?.Invoke(JsonUtility.FromJson<HazardReportResponseDto>(req.downloadHandler.text), null);
            }
            else
            {
                onDone?.Invoke(null, req.error);
            }
        }

        public void RequestRoute(string startNodeId, string endNodeId, float lam = 3.0f, Action<RouteResponseDto, string> onDone = null)
        {
            StartCoroutine(RequestRouteCoroutine(startNodeId, endNodeId, lam, onDone));
        }

        private IEnumerator RequestRouteCoroutine(string startNodeId, string endNodeId, float lam, Action<RouteResponseDto, string> onDone)
        {
            if (string.IsNullOrEmpty(startNodeId) || string.IsNullOrEmpty(endNodeId))
            {
                onDone?.Invoke(null, "Missing start or end node");
                yield break;
            }

            string url = $"{apiBaseUrl}/route?start={UnityWebRequest.EscapeURL(startNodeId)}&end={UnityWebRequest.EscapeURL(endNodeId)}&lam={lam}";
            using var req = UnityWebRequest.Get(url);
            req.timeout = requestTimeoutSeconds;
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                onDone?.Invoke(null, req.error);
                yield break;
            }

            var resp = JsonUtility.FromJson<RouteResponseDto>(req.downloadHandler.text);
            LastRouteResponse = resp;
            if (resp != null && resp.risk_weighted != null && resp.risk_weighted.waypoints != null && _routeLine != null)
            {
                var wps = resp.risk_weighted.waypoints;
                _routeLine.positionCount = wps.Length;
                for (int i = 0; i < wps.Length; i++)
                {
                    _routeLine.SetPosition(i, new Vector3(wps[i].x_m, 0.30f, wps[i].z_m));
                }
                lastStatusMessage = $"Route: {wps.Length} nodes ({resp.risk_weighted.distance_m}m)";
            }
            onDone?.Invoke(resp, null);
        }

        public void DrawLocalFallbackRoute(List<Vector3> worldPoints)
        {
            if (_routeLine == null || worldPoints == null || worldPoints.Count < 2) return;
            _routeLine.positionCount = worldPoints.Count;
            for (int i = 0; i < worldPoints.Count; i++)
            {
                _routeLine.SetPosition(i, new Vector3(worldPoints[i].x, 0.30f, worldPoints[i].z));
            }
        }

        public static string InferVehicleType(string name)
        {
            if (name.StartsWith("SUV")) return "SUV";
            if (name.StartsWith("Sedan")) return "Sedan";
            if (name.StartsWith("Shuttle")) return "Shuttle Bus";
            if (name.StartsWith("Scooter")) return "Scooter";
            if (name.StartsWith("Buggy")) return "Teacher Buggy";
            if (name.StartsWith("Bicycle")) return "Bicycle";
            return "Vehicle";
        }
    }
}
