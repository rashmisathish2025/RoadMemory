using System;
using System.Collections.Generic;
using RoadMemory.Data;
using RoadMemory.Network;
using RoadMemory.Vehicles;
using TMPro;
using UnityEngine;

namespace RoadMemory.Dashboard
{
    [Serializable]
    public class VehicleHazardReportEntry
    {
        public string hazardId;
        public string hazardType;
        public string timestamp;
        public string roadSegmentId;
        public float confidence;
        public string severity;
        public float riskScore;
        public string status;          // Active, Confirmed, Probably Repaired, Resolved
        public bool matchedExisting;   // true = matched existing, false = newly created
        public string source;          // "Simulated Camera (OpenCV Fallback)"
        public bool backendAccepted;
        public string backendNote;
    }

    /// <summary>
    /// Tracks live movement, simulated GPS, simulated MPU6050, simulated camera hazard detections,
    /// rolling telemetry graphs, and vehicle-specific report history for one vehicle.
    /// </summary>
    public class VehicleTelemetryTracker : MonoBehaviour
    {
        public const int HistoryCapacity = 60;

        [Header("Identity")]
        public string vehicleId;
        public string vehicleType;

        [Header("Live Movement & GPS (SIMULATED)")]
        public float speedKmh;
        public double latitude;
        public double longitude;
        public float gpsAccuracyM = 2.4f;
        public string lastGpsTimestamp = "--";

        [Header("MPU6050 (SIMULATED)")]
        public Vector3 accelerometer;
        public Vector3 gyroscope;
        public float vibrationMagnitude;
        public string impactStatus = "Normal";

        [Header("Camera / Detection (SIMULATED)")]
        public string cameraStatus = "Active (Simulated Frame)";
        public string latestDetectedHazard = "None";
        public float latestDetectionConfidence;
        public string lastDetectionTimestamp = "--";
        public string detectionBackendNote = "Simulated Proximity / OpenCV Fallback";

        [Header("AI & Risk")]
        public string xgbSeverity = "Unavailable";
        public float xgbRiskScore;
        public string xgbModelStatus = "Waiting";
        public string xgbTimestamp = "--";

        // Rolling graph buffers
        public readonly List<float> SpeedHistory = new List<float>(HistoryCapacity);
        public readonly List<float> VibrationHistory = new List<float>(HistoryCapacity);
        public readonly List<float> AccelMagHistory = new List<float>(HistoryCapacity);
        public readonly List<float> GyroMagHistory = new List<float>(HistoryCapacity);
        public readonly List<VehicleHazardReportEntry> ReportHistory = new List<VehicleHazardReportEntry>();

        public CarDriver Driver { get; private set; }

        // VIT Vellore origin matching src/config.py & src/coordinate_converter.py
        private const double OriginLat = 12.9692;
        private const double OriginLon = 79.1559;
        private const double MetersPerDegLat = 110574.0;
        private const double MetersPerDegLon = 108550.0; // cos(12.97 deg) * 111320

        private float _prevSpeedMps;
        private float _prevHeadingDeg;
        private float _sampleTimer;
        private float _hazardScanTimer;
        private int _lastGpsSec = -1;
        private readonly HashSet<string> _recentlyReportedHazards = new HashSet<string>();

        private LineRenderer _selectionRing;
        private TextMeshPro _selectedTag;
        private bool _isSelected;

        private void Awake()
        {
            Driver = GetComponent<CarDriver>();
            if (string.IsNullOrEmpty(vehicleId))
                vehicleId = gameObject.name;
            if (string.IsNullOrEmpty(vehicleType))
                vehicleType = RoadMemoryApiClient.InferVehicleType(vehicleId);

            CreateSelectionVisuals();
            SetSelected(false);
        }

        private void Update()
        {
            UpdateKinematicsAndSensors();
            UpdateSelectionBillboard();

            _sampleTimer += Time.deltaTime;
            if (_sampleTimer >= 0.25f)
            {
                _sampleTimer = 0f;
                PushHistorySample();
            }

            _hazardScanTimer += Time.deltaTime;
            if (_hazardScanTimer >= 0.6f)
            {
                _hazardScanTimer = 0f;
                ScanNearbySimulatedHazards();
            }
        }

        private void UpdateKinematicsAndSensors()
        {
            float dt = Mathf.Max(0.016f, Time.deltaTime);
            float speedMps = Driver != null ? Driver.currentSpeedMps : 0f;
            speedKmh = speedMps * 3.6f;

            // Convert Unity (x, z) to simulated WGS84 lat/lon + tiny simulated GPS jitter
            float jitterX = Mathf.Sin(Time.time * 1.3f + GetInstanceID()) * 0.35f;
            float jitterZ = Mathf.Cos(Time.time * 1.1f + GetInstanceID()) * 0.35f;
            latitude = OriginLat + (transform.position.z + jitterZ) / MetersPerDegLat;
            longitude = OriginLon + (transform.position.x + jitterX) / MetersPerDegLon;
            int curSec = Mathf.FloorToInt(Time.time);
            if (curSec != _lastGpsSec)
            {
                _lastGpsSec = curSec;
                lastGpsTimestamp = DateTime.Now.ToString("HH:mm:ss");
            }

            // Simulated MPU6050 readings from actual motion + road roughness
            float accelForward = (speedMps - _prevSpeedMps) / dt;
            float heading = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(_prevHeadingDeg, heading) / dt;
            _prevSpeedMps = speedMps;
            _prevHeadingDeg = heading;

            float roadNoise = speedMps > 0.2f ? Mathf.Sin(Time.time * 17f + transform.position.x) * 0.22f : 0.02f;
            float bump = 0f;
            if (impactStatus == "Impact Detected")
                bump = 3.2f;

            accelerometer = new Vector3(
                roadNoise * 0.6f,
                accelForward + roadNoise * 0.4f,
                9.81f + roadNoise + bump
            );
            gyroscope = new Vector3(
                roadNoise * 1.8f,
                yawRate,
                roadNoise * 1.4f
            );
            vibrationMagnitude = Mathf.Clamp(
                Mathf.Abs(roadNoise) * 1.6f + Mathf.Abs(accelForward) * 0.12f + (bump > 0f ? 0.65f : 0f),
                0.01f,
                1.2f
            );
        }

        private void PushHistorySample()
        {
            AddRolling(SpeedHistory, speedKmh);
            AddRolling(VibrationHistory, vibrationMagnitude);
            AddRolling(AccelMagHistory, accelerometer.magnitude);
            AddRolling(GyroMagHistory, gyroscope.magnitude);
        }

        private static void AddRolling(List<float> list, float val)
        {
            if (list.Count >= HistoryCapacity) list.RemoveAt(0);
            list.Add(val);
        }

        private void ScanNearbySimulatedHazards()
        {
            var hazards = FindObjectsByType<RoadHazardData>(FindObjectsSortMode.None);
            RoadHazardData nearest = null;
            float bestDist = 16f;
            foreach (var h in hazards)
            {
                if (h == null || !h.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(transform.position, h.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    nearest = h;
                }
            }

            if (nearest == null)
            {
                impactStatus = "Normal";
                return;
            }

            impactStatus = bestDist < 5.5f ? "Impact Detected" : "Proximity Alert";
            if (_recentlyReportedHazards.Contains(nearest.hazardId)) return;
            _recentlyReportedHazards.Add(nearest.hazardId);

            float conf = Mathf.Clamp(0.78f + (1f - bestDist / 16f) * 0.18f, 0.72f, 0.96f);
            latestDetectedHazard = nearest.hazardType;
            latestDetectionConfidence = conf;
            lastDetectionTimestamp = DateTime.Now.ToString("HH:mm:ss");

            var entry = new VehicleHazardReportEntry
            {
                hazardId = nearest.hazardId,
                hazardType = nearest.hazardType,
                timestamp = lastDetectionTimestamp,
                roadSegmentId = string.IsNullOrEmpty(nearest.roadSegmentId) ? (Driver != null ? Driver.CurrentSegmentId : "") : nearest.roadSegmentId,
                confidence = conf,
                severity = string.IsNullOrEmpty(nearest.severity) ? "Medium" : nearest.severity,
                riskScore = nearest.riskScore,
                status = "Active",
                matchedExisting = false,
                source = "Simulated Camera (OpenCV Fallback)",
                backendAccepted = false,
                backendNote = "Local simulation"
            };
            ReportHistory.Insert(0, entry);

            // Send to FastAPI /report and /predict/risk if connected
            var api = RoadMemoryApiClient.Instance;
            if (api != null && api.isBackendConnected)
            {
                string mappedType = MapToXgbType(nearest.hazardType);
                api.RequestXGBoostPrediction(mappedType, conf, vibrationMagnitude, speedKmh, (pred, err) =>
                {
                    if (pred != null)
                    {
                        xgbSeverity = pred.predicted_severity;
                        xgbRiskScore = pred.risk_score;
                        xgbModelStatus = "XGBoost (Simulated Training)";
                        xgbTimestamp = DateTime.Now.ToString("HH:mm:ss");
                    }
                    else
                    {
                        xgbModelStatus = $"Error: {err}";
                    }
                });

                var req = new HazardReportRequestDto
                {
                    vehicle_id = vehicleId,
                    hazard_type = mappedType,
                    confidence = conf,
                    x = transform.position.x,
                    y = transform.position.y,
                    z = transform.position.z,
                    road_segment_id = entry.roadSegmentId,
                    imu_impact = vibrationMagnitude,
                    speed_kmh = speedKmh,
                    source = "unity_simulated",
                    is_simulated = true,
                    timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss")
                };
                api.SendHazardReport(req, (resp, err) =>
                {
                    if (resp != null)
                    {
                        entry.backendAccepted = true;
                        entry.matchedExisting = resp.action == "updated_existing";
                        entry.status = entry.matchedExisting ? "Confirmed" : "Active";
                        entry.severity = resp.risk_category;
                        entry.riskScore = resp.risk_score;
                        entry.backendNote = $"{resp.action} (#{resp.hazard_id})";
                    }
                    else
                    {
                        entry.backendNote = "Backend offline";
                    }
                });
            }
        }

        public static string MapToXgbType(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "pothole";
            string s = raw.ToLowerInvariant();
            if (s.Contains("pothole")) return "pothole";
            if (s.Contains("speed") || s.Contains("breaker")) return "speed_breaker";
            if (s.Contains("water") || s.Contains("flood")) return "waterlogging";
            if (s.Contains("uneven") || s.Contains("crack") || s.Contains("rut")) return "uneven_surface";
            return "pothole";
        }

        private void CreateSelectionVisuals()
        {
            var ringGo = new GameObject("SelectionRing");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            _selectionRing = ringGo.AddComponent<LineRenderer>();
            _selectionRing.useWorldSpace = false;
            _selectionRing.loop = true;
            _selectionRing.startWidth = 0.22f;
            _selectionRing.endWidth = 0.22f;
            _selectionRing.material = new Material(Shader.Find("Sprites/Default"));
            _selectionRing.startColor = new Color(0.13f, 0.85f, 0.96f, 0.95f);
            _selectionRing.endColor = new Color(0.13f, 0.85f, 0.96f, 0.95f);

            int pts = 32;
            _selectionRing.positionCount = pts;
            float rx = vehicleType == "Shuttle Bus" ? 2.2f : (vehicleType == "Bicycle" || vehicleType == "Scooter" ? 1.1f : 1.7f);
            float rz = vehicleType == "Shuttle Bus" ? 4.6f : (vehicleType == "Bicycle" || vehicleType == "Scooter" ? 1.4f : 2.8f);
            for (int i = 0; i < pts; i++)
            {
                float ang = (i / (float)pts) * Mathf.PI * 2f;
                _selectionRing.SetPosition(i, new Vector3(Mathf.Cos(ang) * rx, 0f, Mathf.Sin(ang) * rz));
            }

            var tagGo = new GameObject("SelectedVehicleTag");
            tagGo.transform.SetParent(transform, false);
            tagGo.transform.localPosition = new Vector3(0f, vehicleType == "Shuttle Bus" ? 3.8f : 2.6f, 0f);
            _selectedTag = tagGo.AddComponent<TextMeshPro>();
            _selectedTag.text = vehicleId;
            _selectedTag.fontSize = 4.5f;
            _selectedTag.alignment = TextAlignmentOptions.Center;
            _selectedTag.color = new Color(0.22f, 0.92f, 1.0f, 1f);
            _selectedTag.outlineWidth = 0.2f;
            _selectedTag.outlineColor = new Color(0.05f, 0.08f, 0.12f, 1f);
        }

        public void SetSelected(bool selected)
        {
            _isSelected = selected;
            if (_selectionRing != null) _selectionRing.enabled = selected;
            if (_selectedTag != null) _selectedTag.gameObject.SetActive(selected);
        }

        private void UpdateSelectionBillboard()
        {
            if (_isSelected && _selectedTag != null && Camera.main != null)
            {
                _selectedTag.transform.rotation = Quaternion.LookRotation(_selectedTag.transform.position - Camera.main.transform.position, Vector3.up);
            }
        }
    }
}
