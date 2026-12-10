using System;
using System.Collections;
using System.Collections.Generic;
using RoadMemory.CameraTools;
using RoadMemory.Data;
using RoadMemory.Network;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RoadMemory.Dashboard
{
    public class VehicleDashboardController : MonoBehaviour
    {
        public static VehicleDashboardController Instance { get; private set; }

        private const float TopBarHeight = 52f;

        private Canvas _canvas;
        private RectTransform _rightPanel;
        private RectTransform _leftDrawer;
        private TextMeshProUGUI _simClockText;
        private TextMeshProUGUI _backendPillText;
        private Image _backendPillBg;

        // Right Dashboard Header
        private TextMeshProUGUI _vehIconText;
        private TextMeshProUGUI _vehIdText;
        private TextMeshProUGUI _vehTypeText;
        private TextMeshProUGUI _vehOnlineText;
        private TextMeshProUGUI _vehMovingText;

        // Tabs
        private int _activeTab = 0;
        private readonly Button[] _tabButtons = new Button[4];
        private readonly Image[] _tabActiveBars = new Image[4];
        private readonly GameObject[] _tabPages = new GameObject[4];

        // Persistent Route Hazard Alert Banner (visible across all tabs)
        private RectTransform _alertBanner;
        private Image _alertBannerBg;
        private TextMeshProUGUI _alertTitleText;
        private TextMeshProUGUI _alertBodyText;
        private TextMeshProUGUI _alertResponseText;
        private RectTransform _scrollRt;

        // Tab 1: Overview
        private Image _speedGaugeFill;
        private TextMeshProUGUI _speedGaugeValue;
        private TextMeshProUGUI _ovRoad, _ovGps, _ovHeading, _ovDest, _ovDist, _ovDuration, _ovDrivingState;
        private TextMeshProUGUI _ovRiskScore, _ovSegRisk, _ovLastHazard, _ovLastTx;
        private VehicleTelemetryGraph _ovGraph;
        private Button _followBtn, _routeBtn;
        private TextMeshProUGUI _followBtnLabel;

        // Tab 2: Sensors
        private TextMeshProUGUI _camStatus, _camHazard, _camConf, _camTime, _camSource;
        private TextMeshProUGUI _gpsLat, _gpsLon, _gpsAcc, _gpsNoise, _gpsTime;
        private TextMeshProUGUI _imuAccel, _imuGyro, _imuVib, _imuImpact;
        private VehicleTelemetryGraph _imuAccelVibGraph;
        private VehicleTelemetryGraph _imuGyroGraph;

        // Tab 3: AI & Risk
        private TextMeshProUGUI _xgbPred, _xgbScore, _xgbClass, _xgbStatus, _xgbTime;
        private TextMeshProUGUI _gsSeg, _gsRisk, _gsScore, _gsClass, _gsSource;
        private TextMeshProUGUI _hdType, _hdConf, _hdSource, _hdSeg, _hdAccepted;

        // Tab 4: History
        private Transform _historyListParent;
        private TextMeshProUGUI _historyDetailText;
        private int _renderedHistoryCount = -1;

        // Left Drawer
        private string _activeLeftMode = "";
        private TextMeshProUGUI _leftTitle;
        private Transform _leftListParent;
        private TextMeshProUGUI _leftDetailText;
        private TMP_InputField _settingsUrlInput;
        private GameObject _settingsGroup;

        private VehicleTelemetryTracker _selected;
        private float _uiRefreshTimer;
        private float _simMinutes = 8 * 60 + 45;
        private int _lastDisplayedSimMin = -1;
        private bool _isFollowing;
        private readonly List<TextMeshProUGUI> _fleetRowSpeeds = new List<TextMeshProUGUI>();

        private void Awake()
        {
            Instance = this;
            BuildCompleteUI();
        }

        private void Start()
        {
            if (VehicleSelectionManager.Instance != null)
                VehicleSelectionManager.Instance.OnVehicleSelected += HandleVehicleSelected;

            SetLeftDrawerVisible(false);
            StartCoroutine(AutoSelectInitialVehicle());
        }

        private IEnumerator AutoSelectInitialVehicle()
        {
            yield return null;
            if (VehicleSelectionManager.Instance != null)
            {
                VehicleSelectionManager.Instance.RefreshFleetRegistry();
                if (VehicleSelectionManager.Instance.SelectedVehicle == null && VehicleSelectionManager.Instance.Fleet.Count > 0)
                {
                    var initial = VehicleSelectionManager.Instance.Fleet.Find(v => v != null && v.vehicleId.StartsWith("SUV_01"))
                                  ?? VehicleSelectionManager.Instance.Fleet[0];
                    VehicleSelectionManager.Instance.SelectVehicle(initial);
                }
            }
        }

        private void OnDestroy()
        {
            if (VehicleSelectionManager.Instance != null)
                VehicleSelectionManager.Instance.OnVehicleSelected -= HandleVehicleSelected;
        }

        private void Update()
        {
            _simMinutes += Time.deltaTime * 2f;
            int totalMin = Mathf.FloorToInt(_simMinutes) % (24 * 60);
            if (_simClockText != null && totalMin != _lastDisplayedSimMin)
            {
                _lastDisplayedSimMin = totalMin;
                _simClockText.text = $"Day 1 | {totalMin / 60:00}:{totalMin % 60:00}";
            }

            _uiRefreshTimer += Time.deltaTime;
            if (_uiRefreshTimer >= 0.20f)
            {
                _uiRefreshTimer = 0f;
                UpdateBackendStatusPill();
                if (_selected != null && _rightPanel.gameObject.activeSelf)
                    RefreshRightDashboard();
                if (_leftDrawer.gameObject.activeSelf && _activeLeftMode == "Fleet")
                    RefreshFleetLiveRows();
            }
        }

        private void HandleVehicleSelected(VehicleTelemetryTracker tracker)
        {
            _selected = tracker;
            _renderedHistoryCount = -1;

            if (_selected == null)
            {
                SetRightPanelVisible(false);
                if (_isFollowing) ToggleFollowVehicle(false);
                return;
            }

            SetRightPanelVisible(true);
            _vehIconText.text = GetShortTypeCode(_selected.vehicleType);
            _vehIdText.text = _selected.vehicleId;
            _vehTypeText.text = _selected.vehicleType;
            _historyDetailText.text = "Select a report above to inspect details.";
            RefreshRightDashboard();

            var api = RoadMemoryApiClient.Instance;
            if (api != null && api.isBackendConnected && _selected.Driver != null)
            {
                string hType = VehicleTelemetryTracker.MapToXgbType(_selected.latestDetectedHazard);
                float conf = _selected.latestDetectionConfidence > 0f ? _selected.latestDetectionConfidence : 0.75f;
                api.RequestXGBoostPrediction(hType, conf, _selected.vibrationMagnitude, _selected.speedKmh, (pred, err) =>
                {
                    if (pred != null && _selected != null)
                    {
                        _selected.xgbSeverity = pred.predicted_severity;
                        _selected.xgbRiskScore = pred.risk_score;
                        _selected.xgbModelStatus = "XGBoost (Simulated Training)";
                        _selected.xgbTimestamp = DateTime.Now.ToString("HH:mm:ss");
                    }
                });
            }
        }

        private static string GetShortTypeCode(string vType)
        {
            if (vType.StartsWith("SUV")) return "SUV";
            if (vType.StartsWith("Sedan")) return "SED";
            if (vType.StartsWith("Shuttle")) return "BUS";
            if (vType.StartsWith("Scooter")) return "SCT";
            if (vType.StartsWith("Teacher")) return "BUG";
            if (vType.StartsWith("Bicycle")) return "CYC";
            return "VEH";
        }

        private void RefreshRightDashboard()
        {
            if (_selected == null) return;
            var api = RoadMemoryApiClient.Instance;
            bool backendOnline = api != null && api.isBackendConnected;
            bool isMoving = _selected.speedKmh > 0.5f;

            _vehOnlineText.text = backendOnline ? "Online" : "Local Sim";
            _vehOnlineText.color = backendOnline ? DashboardUIFactory.GreenOnline : DashboardUIFactory.AmberWarn;
            _vehMovingText.text = isMoving ? "Moving" : "Stopped";
            _vehMovingText.color = isMoving ? DashboardUIFactory.CyanAccent : DashboardUIFactory.TextMuted;

            UpdatePersistentAlertBanner();

            string segId = _selected.Driver != null ? _selected.Driver.CurrentSegmentId : "--";
            string roadName = _selected.Driver != null && !string.IsNullOrEmpty(_selected.Driver.currentRoad)
                ? _selected.Driver.currentRoad
                : segId;
            string destNode = _selected.Driver != null ? _selected.Driver.CurrentToNodeId : "--";
            float distM = _selected.Driver != null ? _selected.Driver.DistanceTravelledM : 0f;
            float durS = _selected.Driver != null ? _selected.Driver.TripDurationSec : 0f;
            float heading = _selected.Driver != null ? _selected.Driver.HeadingDeg : 0f;

            float segRisk = -1f;
            string segRiskSource = "Unavailable";
            if (api != null && !string.IsNullOrEmpty(segId) && api.SegmentRisks.TryGetValue(segId, out var sr))
            {
                segRisk = sr.risk;
                segRiskSource = sr.source == "observed_memory" ? "Observed SQLite Memory" : $"Precomputed ({api.segmentRiskModelUsed})";
            }

            if (_activeTab == 0)
            {
                float normSpeed = Mathf.Clamp01(_selected.speedKmh / 45f);
                _speedGaugeFill.fillAmount = normSpeed * 0.78f;
                _speedGaugeValue.text = $"{_selected.speedKmh:F1}";

                _ovRoad.text = roadName;
                _ovGps.text = $"{_selected.latitude:F5}, {_selected.longitude:F5}";
                _ovHeading.text = $"{heading:F0} deg";
                _ovDest.text = string.IsNullOrEmpty(destNode) ? "--" : destNode;
                _ovDist.text = $"{distM:F0} m";
                _ovDuration.text = $"{Mathf.FloorToInt(durS / 60f):00}:{Mathf.FloorToInt(durS % 60f):00}";
                if (_ovDrivingState != null)
                    _ovDrivingState.text = _selected.Driver != null ? _selected.Driver.drivingState : "--";

                if (_selected.xgbRiskScore > 0f)
                {
                    _ovRiskScore.text = $"{_selected.xgbRiskScore:F2} ({_selected.xgbSeverity})";
                    _ovRiskScore.color = ColorForSeverity(_selected.xgbSeverity);
                }
                else
                {
                    _ovRiskScore.text = "--";
                    _ovRiskScore.color = DashboardUIFactory.TextPrimary;
                }

                if (segRisk >= 0f)
                {
                    _ovSegRisk.text = $"{segRisk:F2} ({ClassifyRisk(segRisk)})";
                    _ovSegRisk.color = ColorForSeverity(ClassifyRisk(segRisk));
                }
                else
                {
                    _ovSegRisk.text = "Unavailable";
                    _ovSegRisk.color = DashboardUIFactory.TextMuted;
                }

                _ovLastHazard.text = _selected.latestDetectedHazard;
                string lastTx = (api != null && api.LastTelemetryTxByVehicle.TryGetValue(_selected.vehicleId, out var tx)) ? tx : "Not sent";
                _ovLastTx.text = backendOnline ? lastTx : "Backend Disconnected";
                _ovLastTx.color = backendOnline ? DashboardUIFactory.TextPrimary : DashboardUIFactory.AmberWarn;

                _ovGraph.SetData(_selected.SpeedHistory, _selected.VibrationHistory);
            }
            else if (_activeTab == 1)
            {
                _camStatus.text = _selected.cameraStatus;
                _camHazard.text = _selected.latestDetectedHazard;
                _camConf.text = _selected.latestDetectionConfidence > 0f ? $"{_selected.latestDetectionConfidence * 100f:F0}%" : "--";
                _camTime.text = _selected.lastDetectionTimestamp;
                _camSource.text = _selected.detectionBackendNote;

                _gpsLat.text = $"{_selected.latitude:F6}";
                _gpsLon.text = $"{_selected.longitude:F6}";
                _gpsAcc.text = $"+/- {_selected.gpsAccuracyM:F1} m";
                _gpsNoise.text = "Simulated (+/- 0.35m)";
                _gpsTime.text = _selected.lastGpsTimestamp;

                _imuAccel.text = $"{_selected.accelerometer.x:F2}, {_selected.accelerometer.y:F2}, {_selected.accelerometer.z:F2}";
                _imuGyro.text = $"{_selected.gyroscope.x:F1}, {_selected.gyroscope.y:F1}, {_selected.gyroscope.z:F1} deg/s";
                _imuVib.text = $"{_selected.vibrationMagnitude:F3} g (Simulated)";
                _imuImpact.text = _selected.impactStatus;
                _imuImpact.color = _selected.impactStatus == "Impact Detected" ? DashboardUIFactory.RedRisk : DashboardUIFactory.GreenOnline;

                _imuAccelVibGraph.SetData(_selected.AccelMagHistory, _selected.VibrationHistory);
                _imuGyroGraph.SetData(_selected.GyroMagHistory);
            }
            else if (_activeTab == 2)
            {
                _xgbPred.text = backendOnline ? _selected.xgbSeverity : "Backend Disconnected";
                _xgbPred.color = backendOnline ? ColorForSeverity(_selected.xgbSeverity) : DashboardUIFactory.AmberWarn;
                _xgbScore.text = _selected.xgbRiskScore > 0f ? $"{_selected.xgbRiskScore:F3}" : "--";
                _xgbClass.text = _selected.xgbSeverity;
                _xgbClass.color = ColorForSeverity(_selected.xgbSeverity);
                _xgbStatus.text = backendOnline ? _selected.xgbModelStatus : "Offline (no prediction)";
                _xgbTime.text = _selected.xgbTimestamp;

                _gsSeg.text = string.IsNullOrEmpty(segId) ? "--" : segId;
                string gsSev = segRisk >= 0f ? ClassifyRisk(segRisk) : "Unavailable";
                _gsRisk.text = gsSev;
                _gsRisk.color = segRisk >= 0f ? ColorForSeverity(gsSev) : DashboardUIFactory.TextMuted;
                _gsScore.text = segRisk >= 0f ? $"{segRisk:F3}" : "--";
                _gsClass.text = gsSev;
                _gsClass.color = segRisk >= 0f ? ColorForSeverity(gsSev) : DashboardUIFactory.TextMuted;
                _gsSource.text = backendOnline ? segRiskSource : "Backend Disconnected";

                _hdType.text = _selected.latestDetectedHazard;
                _hdConf.text = _selected.latestDetectionConfidence > 0f ? $"{_selected.latestDetectionConfidence:F2}" : "--";
                _hdSource.text = _selected.detectionBackendNote;
                _hdSeg.text = string.IsNullOrEmpty(segId) ? "--" : segId;
                bool accepted = _selected.ReportHistory.Count > 0 && _selected.ReportHistory[0].backendAccepted;
                _hdAccepted.text = _selected.ReportHistory.Count == 0 ? "No report yet" : (accepted ? "Accepted by FastAPI" : "Local Only (Offline)");
            }
            else if (_activeTab == 3)
            {
                if (_renderedHistoryCount != _selected.ReportHistory.Count)
                {
                    _renderedHistoryCount = _selected.ReportHistory.Count;
                    RebuildHistoryList();
                }
            }
        }

        private static Color ColorForSeverity(string sev)
        {
            if (sev == "High") return DashboardUIFactory.RedRisk;
            if (sev == "Medium") return DashboardUIFactory.AmberWarn;
            if (sev == "Low") return DashboardUIFactory.GreenOnline;
            return DashboardUIFactory.TextPrimary;
        }

        private void UpdatePersistentAlertBanner()
        {
            if (_alertBanner == null || _scrollRt == null || _selected == null) return;
            var advisor = _selected.GetComponent<VehicleRouteAdvisor>();
            var alert = advisor != null ? advisor.PrimaryAlert : null;

            if (alert == null)
            {
                if (_alertBanner.gameObject.activeSelf)
                {
                    _alertBanner.gameObject.SetActive(false);
                    _scrollRt.offsetMax = new Vector2(-12f, -138f);
                }
                return;
            }

            if (!_alertBanner.gameObject.activeSelf)
            {
                _alertBanner.gameObject.SetActive(true);
                _scrollRt.offsetMax = new Vector2(-12f, -242f);
            }

            bool isRepaired = string.Equals(alert.status, "Probably Repaired", StringComparison.OrdinalIgnoreCase);
            bool isHigh = string.Equals(alert.severity, "High", StringComparison.OrdinalIgnoreCase);
            bool isMed = string.Equals(alert.severity, "Medium", StringComparison.OrdinalIgnoreCase);

            if (isRepaired)
                _alertBannerBg.color = new Color(0.24f, 0.28f, 0.14f, 0.96f);
            else if (isHigh)
                _alertBannerBg.color = new Color(0.48f, 0.10f, 0.12f, 0.96f);
            else if (isMed)
                _alertBannerBg.color = new Color(0.45f, 0.26f, 0.06f, 0.96f);
            else
                _alertBannerBg.color = new Color(0.08f, 0.28f, 0.36f, 0.96f);

            int extraCount = advisor.UpcomingAlerts.Count - 1;
            string extraTag = extraCount > 0 ? $"  (+{extraCount} more)" : "";
            _alertTitleText.text = isRepaired
                ? $"HAZARD MAY BE REPAIRED{extraTag}"
                : $"ROAD HAZARD AHEAD — {alert.severity.ToUpperInvariant()}{extraTag}";

            _alertBodyText.text =
                $"{alert.hazardType}  |  {alert.distanceAlongRouteM:F0} m ahead  |  Conf: {alert.confidence * 100f:F0}%  |  {alert.status}\n" +
                $"Segment: {alert.roadSegmentId}";
            _alertResponseText.text = $"Response: {advisor.responseStatus}";
        }

        private void RebuildHistoryList()
        {
            for (int i = _historyListParent.childCount - 1; i >= 0; i--)
                Destroy(_historyListParent.GetChild(i).gameObject);

            if (_selected == null || _selected.ReportHistory.Count == 0)
            {
                var empty = DashboardUIFactory.CreateText(_historyListParent, "Empty", "No hazard reports recorded by this vehicle yet.", 14f, DashboardUIFactory.TextMuted, DashboardFontWeight.Regular);
                var ele = empty.gameObject.AddComponent<LayoutElement>();
                ele.minHeight = 24f;
                ele.preferredHeight = 24f;
                return;
            }

            foreach (var entry in _selected.ReportHistory)
            {
                var captured = entry;
                string tag = captured.matchedExisting ? "Matched" : "New";
                string label = $"{captured.hazardType} | {captured.severity} ({captured.confidence * 100f:F0}%) | {captured.status} [{tag}]";
                var btn = DashboardUIFactory.CreateButton(_historyListParent, $"Hist_{captured.hazardId}", label, DashboardUIFactory.CardSubBg, DashboardUIFactory.TextPrimary, 13.5f, DashboardFontWeight.Medium);
                var le = btn.gameObject.AddComponent<LayoutElement>();
                le.minHeight = 32f;
                le.preferredHeight = 32f;
                btn.onClick.AddListener(() =>
                {
                    _historyDetailText.text =
                        $"Hazard ID: {captured.hazardId}\n" +
                        $"Type: {captured.hazardType}\n" +
                        $"Time: {captured.timestamp}\n" +
                        $"Segment: {captured.roadSegmentId}\n" +
                        $"Confidence: {captured.confidence:F2} | Severity: {captured.severity} ({captured.riskScore:F2})\n" +
                        $"Status: {captured.status} ({(captured.matchedExisting ? "Matched existing" : "New report")})\n" +
                        $"Backend: {captured.backendNote}";
                });
            }
        }

        private static string ClassifyRisk(float score)
        {
            if (score >= 0.70f) return "High";
            if (score >= 0.40f) return "Medium";
            return "Low";
        }

        private void UpdateBackendStatusPill()
        {
            var api = RoadMemoryApiClient.Instance;
            bool ok = api != null && api.isBackendConnected;
            _backendPillText.text = ok ? "Backend Online" : "Backend Disconnected";
            _backendPillBg.color = ok ? new Color(0.08f, 0.36f, 0.20f, 0.95f) : new Color(0.50f, 0.14f, 0.14f, 0.95f);
        }

        public void SelectTab(int index)
        {
            _activeTab = index;
            for (int i = 0; i < 4; i++)
            {
                _tabPages[i].SetActive(i == index);
                var img = _tabButtons[i].GetComponent<Image>();
                img.color = i == index ? DashboardUIFactory.BlueAccent : DashboardUIFactory.CardBg;
                if (_tabActiveBars[i] != null)
                    _tabActiveBars[i].enabled = (i == index);
                var txt = _tabButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                txt.color = i == index ? Color.white : DashboardUIFactory.TextMuted;
            }
            RefreshRightDashboard();
        }

        public void ToggleFollowVehicle(bool? forceState = null)
        {
            _isFollowing = forceState ?? !_isFollowing;
            var camCtrl = FindFirstObjectByType<CampusCameraController>();
            if (camCtrl != null)
            {
                if (_isFollowing && _selected != null)
                {
                    camCtrl.vehicleFollowTarget = _selected.transform;
                    camCtrl.SetMode(CampusCameraMode.VehicleFollow);
                }
                else
                {
                    camCtrl.SetMode(CampusCameraMode.Aerial);
                }
            }
            if (_followBtnLabel != null)
                _followBtnLabel.text = _isFollowing ? "Exit Follow" : "Follow Vehicle";
        }

        public void TriggerViewRoute()
        {
            var api = RoadMemoryApiClient.Instance;
            if (api == null) return;

            if (_selected != null && _selected.Driver != null && api.isBackendConnected)
            {
                string startNode = _selected.Driver.CurrentFromNodeId;
                string endNode = "NODE_14040730563";
                if (startNode == endNode) endNode = "NODE_728330708";
                api.RequestRoute(startNode, endNode, 3.0f, (resp, err) =>
                {
                    OpenLeftMode("Routes");
                    if (resp != null && resp.risk_weighted != null)
                    {
                        _leftDetailText.text =
                            $"Vehicle: {_selected.vehicleId}\n" +
                            $"Start: {resp.start}\nEnd: {resp.end}\n" +
                            $"Shortest: {resp.shortest.distance_m}m (Risk {resp.shortest.risk_exposure})\n" +
                            $"Safest (lam={resp.lambda}): {resp.risk_weighted.distance_m}m (Risk {resp.risk_weighted.risk_exposure})";
                    }
                    else
                    {
                        _leftDetailText.text = $"Route error: {err}";
                    }
                });
            }
            else if (_selected != null && _selected.Driver != null && _selected.Driver.CurrentEdge != null)
            {
                api.DrawLocalFallbackRoute(_selected.Driver.CurrentEdge.points);
                OpenLeftMode("Routes");
                _leftDetailText.text = $"Backend Disconnected — Showing local road segment for {_selected.vehicleId} ({_selected.Driver.CurrentSegmentId}).";
            }
        }

        private void OpenLeftMode(string mode)
        {
            if (_leftDrawer.gameObject.activeSelf && _activeLeftMode == mode)
            {
                SetLeftDrawerVisible(false);
                return;
            }

            _activeLeftMode = mode;
            SetLeftDrawerVisible(true);
            _leftTitle.text = mode;
            _settingsGroup.SetActive(mode == "Settings");
            _fleetRowSpeeds.Clear();

            for (int i = _leftListParent.childCount - 1; i >= 0; i--)
                Destroy(_leftListParent.GetChild(i).gameObject);

            if (mode == "Fleet") BuildFleetDrawer();
            else if (mode == "Hazards") BuildHazardsDrawer();
            else if (mode == "Routes") BuildRoutesDrawer();
            else if (mode == "Analytics") BuildAnalyticsDrawer();
            else if (mode == "Settings")
            {
                var api = RoadMemoryApiClient.Instance;
                _settingsUrlInput.text = api != null ? api.apiBaseUrl : "http://127.0.0.1:8000";
                _leftDetailText.text = api != null ? api.lastStatusMessage : "No API client";
            }
        }

        private void BuildFleetDrawer()
        {
            var mgr = VehicleSelectionManager.Instance;
            if (mgr == null) return;
            _leftDetailText.text = $"Total Fleet: {mgr.Fleet.Count} vehicles. Click any row to inspect.";
            foreach (var v in mgr.Fleet)
            {
                var captured = v;
                var btn = DashboardUIFactory.CreateButton(_leftListParent, $"Fleet_{v.vehicleId}", $"  {v.vehicleId}", DashboardUIFactory.CardBg, DashboardUIFactory.TextPrimary, 14f, DashboardFontWeight.Medium);
                var label = btn.GetComponentInChildren<TextMeshProUGUI>();
                label.alignment = TextAlignmentOptions.Left;
                var le = btn.gameObject.AddComponent<LayoutElement>();
                le.minHeight = 34f;
                le.preferredHeight = 34f;

                var speedTxt = DashboardUIFactory.CreateText(btn.transform, "Spd", $"{v.speedKmh:F1} km/h", 13.5f, DashboardUIFactory.CyanAccent, DashboardFontWeight.Bold, TextAlignmentOptions.Right);
                DashboardUIFactory.Stretch(speedTxt.rectTransform, 10f, 2f);
                _fleetRowSpeeds.Add(speedTxt);
                btn.onClick.AddListener(() => mgr.SelectVehicle(captured));
            }
        }

        private void RefreshFleetLiveRows()
        {
            var mgr = VehicleSelectionManager.Instance;
            if (mgr == null) return;
            for (int i = 0; i < Mathf.Min(mgr.Fleet.Count, _fleetRowSpeeds.Count); i++)
            {
                var v = mgr.Fleet[i];
                if (v != null && _fleetRowSpeeds[i] != null)
                    _fleetRowSpeeds[i].text = $"{v.speedKmh:F1} km/h";
            }
        }

        private void BuildHazardsDrawer()
        {
            var api = RoadMemoryApiClient.Instance;
            var hazards = FindObjectsByType<RoadHazardData>(FindObjectsSortMode.None);
            _leftDetailText.text = $"Scene Hazards: {hazards.Length} | Backend Active: {(api != null ? api.activeBackendHazardsCount : 0)}";
            int shown = 0;
            foreach (var h in hazards)
            {
                if (shown++ >= 35) break;
                var captured = h;
                var btn = DashboardUIFactory.CreateButton(_leftListParent, $"Hz_{h.hazardId}", $"{h.hazardId} | {h.hazardType} ({h.severity})", DashboardUIFactory.CardBg, DashboardUIFactory.TextPrimary, 13.5f, DashboardFontWeight.Regular);
                var le = btn.gameObject.AddComponent<LayoutElement>();
                le.minHeight = 32f;
                le.preferredHeight = 32f;
                btn.onClick.AddListener(() =>
                {
                    _leftDetailText.text =
                        $"Hazard ID: {captured.hazardId}\nType: {captured.hazardType}\n" +
                        $"Severity: {captured.severity} (Risk {captured.riskScore:F2})\n" +
                        $"Segment: {captured.roadSegmentId}\nSimulated: {captured.isSimulated}";
                });
            }
        }

        private void BuildRoutesDrawer()
        {
            var api = RoadMemoryApiClient.Instance;
            var reqBtn = DashboardUIFactory.CreateButton(_leftListParent, "ReqRoute", "Highlight Risk-Aware Route", DashboardUIFactory.CyanAccent, DashboardUIFactory.BgDark, 14.5f, DashboardFontWeight.Bold);
            var le1 = reqBtn.gameObject.AddComponent<LayoutElement>();
            le1.minHeight = 36f;
            le1.preferredHeight = 36f;
            reqBtn.onClick.AddListener(() =>
            {
                if (_selected != null) TriggerViewRoute();
                else api?.RequestRoute("NODE_728330708", "NODE_14040730563", 3.0f);
            });

            var clrBtn = DashboardUIFactory.CreateButton(_leftListParent, "ClrRoute", "Clear Route Highlight", DashboardUIFactory.CardBg, DashboardUIFactory.TextMuted, 14f, DashboardFontWeight.Medium);
            var le2 = clrBtn.gameObject.AddComponent<LayoutElement>();
            le2.minHeight = 32f;
            le2.preferredHeight = 32f;
            clrBtn.onClick.AddListener(() => api?.ClearRouteHighlight());

            if (api != null && api.LastRouteResponse != null && api.LastRouteResponse.risk_weighted != null)
            {
                var r = api.LastRouteResponse;
                _leftDetailText.text = $"Shortest: {r.shortest.distance_m}m | Risk {r.shortest.risk_exposure}\nSafest: {r.risk_weighted.distance_m}m | Risk {r.risk_weighted.risk_exposure}";
            }
            else
            {
                _leftDetailText.text = "Click 'Highlight Risk-Aware Route' to compute shortest vs risk-weighted campus path.";
            }
        }

        private void BuildAnalyticsDrawer()
        {
            var mgr = VehicleSelectionManager.Instance;
            var api = RoadMemoryApiClient.Instance;
            int totalVeh = mgr != null ? mgr.Fleet.Count : 0;
            int moving = 0;
            if (mgr != null)
                foreach (var v in mgr.Fleet) if (v != null && v.speedKmh > 0.5f) moving++;

            _leftDetailText.text =
                $"Fleet: {moving}/{totalVeh} vehicles moving\n" +
                $"Backend: {(api != null && api.isBackendConnected ? "Connected" : "Disconnected")}\n" +
                $"Active Backend Hazards: {(api != null ? api.activeBackendHazardsCount : 0)}\n" +
                $"GraphSAGE Segments: {(api != null ? api.SegmentRisks.Count : 0)} ({(api != null ? api.segmentRiskModelUsed : "--")})\n" +
                $"Last Sync: {(api != null ? api.lastSuccessfulUpdateUtc : "--")}";
        }

        private void SetRightPanelVisible(bool visible) => _rightPanel.gameObject.SetActive(visible);
        private void SetLeftDrawerVisible(bool visible) => _leftDrawer.gameObject.SetActive(visible);

        private void BuildCompleteUI()
        {
            var canvasGo = new GameObject("RoadMemoryDashboardCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            BuildTopBar(canvasGo.transform);
            BuildRightDashboard(canvasGo.transform);
            BuildLeftDrawer(canvasGo.transform);
            SelectTab(0);
        }

        private void BuildTopBar(Transform parent)
        {
            var bar = DashboardUIFactory.CreatePanel(parent, "TopNavBar", DashboardUIFactory.BgDark, false);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(0f, TopBarHeight);

            var hlg = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 8, 8);
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            var brand = DashboardUIFactory.CreateText(bar, "Brand", "RoadMemory  <color=#94A3B8><size=14>VIT Vellore Digital Twin</size></color>", 19f, DashboardUIFactory.CyanAccent, DashboardFontWeight.Bold);
            brand.gameObject.AddComponent<LayoutElement>().preferredWidth = 330f;

            AddTopNavButton(bar, "Live View", () => { SetLeftDrawerVisible(false); ToggleFollowVehicle(false); FindFirstObjectByType<CampusCameraController>()?.ResetToOverview(); });
            AddTopNavButton(bar, "Hazards", () => OpenLeftMode("Hazards"));
            AddTopNavButton(bar, "Routes", () => OpenLeftMode("Routes"));
            AddTopNavButton(bar, "Fleet", () => OpenLeftMode("Fleet"));
            AddTopNavButton(bar, "Analytics", () => OpenLeftMode("Analytics"));

            var spacer = new GameObject("Spacer", typeof(RectTransform));
            spacer.transform.SetParent(bar, false);
            spacer.AddComponent<LayoutElement>().flexibleWidth = 1f;

            _simClockText = DashboardUIFactory.CreateText(bar, "SimClock", "Day 1 | 08:45", 14f, DashboardUIFactory.TextPrimary, DashboardFontWeight.Medium, TextAlignmentOptions.Right);
            _simClockText.gameObject.AddComponent<LayoutElement>().preferredWidth = 115f;

            var pill = DashboardUIFactory.CreatePanel(bar, "BackendPill", new Color(0.08f, 0.36f, 0.20f, 0.95f), true);
            pill.gameObject.AddComponent<LayoutElement>().preferredWidth = 178f;
            _backendPillBg = pill.GetComponent<Image>();
            _backendPillText = DashboardUIFactory.CreateText(pill, "Txt", "Checking...", 12.5f, Color.white, DashboardFontWeight.Medium, TextAlignmentOptions.Center);
            DashboardUIFactory.Stretch(_backendPillText.rectTransform, 8f, 2f);

            var setBtn = DashboardUIFactory.CreateButton(bar, "SettingsBtn", "Settings", DashboardUIFactory.CardBg, DashboardUIFactory.TextPrimary, 14f, DashboardFontWeight.Medium);
            setBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 92f;
            setBtn.onClick.AddListener(() => OpenLeftMode("Settings"));
        }

        private void AddTopNavButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            var btn = DashboardUIFactory.CreateButton(parent, $"Nav_{label}", label, DashboardUIFactory.CardBg, DashboardUIFactory.TextPrimary, 14f, DashboardFontWeight.Medium);
            btn.gameObject.AddComponent<LayoutElement>().preferredWidth = 98f;
            btn.onClick.AddListener(onClick);
        }

        private void BuildRightDashboard(Transform parent)
        {
            _rightPanel = DashboardUIFactory.CreatePanel(parent, "RightVehicleDashboard", DashboardUIFactory.BgDark, false);
            _rightPanel.anchorMin = new Vector2(0.70f, 0f);
            _rightPanel.anchorMax = new Vector2(1f, 1f);
            _rightPanel.offsetMin = new Vector2(0f, 0f);
            _rightPanel.offsetMax = new Vector2(0f, -TopBarHeight);

            var border = _rightPanel.gameObject.AddComponent<Outline>();
            border.effectColor = DashboardUIFactory.CardBorder;
            border.effectDistance = new Vector2(-1f, 0f);

            // 1. Fixed-height Compact Header (76px tall, exact RectTransform anchors - never stretches!)
            var hdr = DashboardUIFactory.CreatePanel(_rightPanel, "HeaderCard", DashboardUIFactory.CardBg, true, withBorder: true);
            hdr.anchorMin = new Vector2(0f, 1f);
            hdr.anchorMax = new Vector2(1f, 1f);
            hdr.offsetMin = new Vector2(12f, -88f);
            hdr.offsetMax = new Vector2(-12f, -12f);

            // Small vehicle icon badge on left (48x48)
            var iconBadge = DashboardUIFactory.CreatePanel(hdr, "IconBadge", DashboardUIFactory.BlueAccent, true);
            iconBadge.anchorMin = new Vector2(0f, 0.5f);
            iconBadge.anchorMax = new Vector2(0f, 0.5f);
            iconBadge.pivot = new Vector2(0f, 0.5f);
            iconBadge.anchoredPosition = new Vector2(12f, 0f);
            iconBadge.sizeDelta = new Vector2(48f, 48f);
            _vehIconText = DashboardUIFactory.CreateText(iconBadge, "Code", "SUV", 14.5f, Color.white, DashboardFontWeight.Bold, TextAlignmentOptions.Center);
            DashboardUIFactory.Stretch(_vehIconText.rectTransform);

            // Vehicle ID & Type in middle
            var idCol = new GameObject("IdCol", typeof(RectTransform)).GetComponent<RectTransform>();
            idCol.SetParent(hdr, false);
            idCol.anchorMin = new Vector2(0f, 0f);
            idCol.anchorMax = new Vector2(1f, 1f);
            idCol.offsetMin = new Vector2(70f, 8f);
            idCol.offsetMax = new Vector2(-132f, -8f);

            _vehIdText = DashboardUIFactory.CreateText(idCol, "VehId", "SUV_01_Navy", 24f, DashboardUIFactory.TextPrimary, DashboardFontWeight.Bold);
            _vehIdText.rectTransform.anchorMin = new Vector2(0f, 0.42f);
            _vehIdText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _vehIdText.rectTransform.offsetMin = Vector2.zero;
            _vehIdText.rectTransform.offsetMax = Vector2.zero;

            _vehTypeText = DashboardUIFactory.CreateText(idCol, "VehType", "SUV", 13f, DashboardUIFactory.CyanAccent, DashboardFontWeight.Medium);
            _vehTypeText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _vehTypeText.rectTransform.anchorMax = new Vector2(1f, 0.42f);
            _vehTypeText.rectTransform.offsetMin = Vector2.zero;
            _vehTypeText.rectTransform.offsetMax = Vector2.zero;

            // Online & Moving status on right
            var statusCol = new GameObject("StatusCol", typeof(RectTransform)).GetComponent<RectTransform>();
            statusCol.SetParent(hdr, false);
            statusCol.anchorMin = new Vector2(1f, 0f);
            statusCol.anchorMax = new Vector2(1f, 1f);
            statusCol.offsetMin = new Vector2(-130f, 10f);
            statusCol.offsetMax = new Vector2(-50f, -10f);

            _vehOnlineText = DashboardUIFactory.CreateText(statusCol, "Online", "Online", 12.5f, DashboardUIFactory.GreenOnline, DashboardFontWeight.Bold, TextAlignmentOptions.Right);
            _vehOnlineText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _vehOnlineText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _vehOnlineText.rectTransform.offsetMin = Vector2.zero;
            _vehOnlineText.rectTransform.offsetMax = Vector2.zero;

            _vehMovingText = DashboardUIFactory.CreateText(statusCol, "Moving", "Moving", 12.5f, DashboardUIFactory.CyanAccent, DashboardFontWeight.Medium, TextAlignmentOptions.Right);
            _vehMovingText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _vehMovingText.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _vehMovingText.rectTransform.offsetMin = Vector2.zero;
            _vehMovingText.rectTransform.offsetMax = Vector2.zero;

            // Fixed 32x32 Close button on far right
            var closeBtn = DashboardUIFactory.CreateButton(hdr, "CloseBtn", "X", DashboardUIFactory.CardSubBg, DashboardUIFactory.TextPrimary, 14f, DashboardFontWeight.Bold);
            var closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 0.5f);
            closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-10f, 0f);
            closeRt.sizeDelta = new Vector2(32f, 32f);
            closeBtn.onClick.AddListener(() => VehicleSelectionManager.Instance?.ClearSelection());

            // 2. Fixed-height Compact 4-Tab Bar (34px tall, exact anchors)
            var tabBar = new GameObject("TabBar", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            tabBar.SetParent(_rightPanel, false);
            tabBar.anchorMin = new Vector2(0f, 1f);
            tabBar.anchorMax = new Vector2(1f, 1f);
            tabBar.offsetMin = new Vector2(12f, -130f);
            tabBar.offsetMax = new Vector2(-12f, -96f);

            var tabHlg = tabBar.GetComponent<HorizontalLayoutGroup>();
            tabHlg.spacing = 6f;
            tabHlg.childControlWidth = true;
            tabHlg.childControlHeight = true;
            tabHlg.childForceExpandWidth = true;
            tabHlg.childForceExpandHeight = true;

            string[] tabNames = { "Overview", "Sensors", "AI & Risk", "History" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                _tabButtons[i] = DashboardUIFactory.CreateButton(tabBar, $"Tab_{tabNames[i]}", tabNames[i], DashboardUIFactory.CardBg, Color.white, 14f, DashboardFontWeight.Medium);
                var barLine = DashboardUIFactory.CreatePanel(_tabButtons[i].transform, "ActiveBar", DashboardUIFactory.CyanAccent, false);
                barLine.anchorMin = new Vector2(0.1f, 0f);
                barLine.anchorMax = new Vector2(0.9f, 0f);
                barLine.pivot = new Vector2(0.5f, 0f);
                barLine.sizeDelta = new Vector2(0f, 3f);
                _tabActiveBars[i] = barLine.GetComponent<Image>();
                _tabButtons[i].onClick.AddListener(() => SelectTab(idx));
            }

            // 2b. Persistent Route Hazard Alert Banner (visible across all tabs when hazard ahead)
            _alertBanner = DashboardUIFactory.CreatePanel(_rightPanel, "RouteAlertBanner", new Color(0.42f, 0.10f, 0.12f, 0.96f), true, withBorder: true);
            _alertBanner.anchorMin = new Vector2(0f, 1f);
            _alertBanner.anchorMax = new Vector2(1f, 1f);
            _alertBanner.offsetMin = new Vector2(12f, -234f);
            _alertBanner.offsetMax = new Vector2(-12f, -138f);
            _alertBannerBg = _alertBanner.GetComponent<Image>();

            var abVlg = _alertBanner.gameObject.AddComponent<VerticalLayoutGroup>();
            abVlg.padding = new RectOffset(10, 10, 6, 6);
            abVlg.spacing = 2f;
            abVlg.childControlWidth = true;
            abVlg.childControlHeight = true;
            abVlg.childForceExpandHeight = false;

            _alertTitleText = DashboardUIFactory.CreateText(_alertBanner, "AlertTitle", "ROAD HAZARD AHEAD", 13.5f, Color.white, DashboardFontWeight.Bold);
            _alertTitleText.gameObject.AddComponent<LayoutElement>().preferredHeight = 19f;
            _alertBodyText = DashboardUIFactory.CreateText(_alertBanner, "AlertBody", "--", 12.5f, DashboardUIFactory.TextPrimary, DashboardFontWeight.Medium);
            _alertBodyText.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;
            _alertResponseText = DashboardUIFactory.CreateText(_alertBanner, "AlertResp", "--", 12.5f, DashboardUIFactory.CyanAccent, DashboardFontWeight.Bold);
            _alertResponseText.gameObject.AddComponent<LayoutElement>().preferredHeight = 19f;
            _alertBanner.gameObject.SetActive(false);

            // 3. Scrollable Content Area (exact remaining height below TabBar / AlertBanner)
            var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect), typeof(Image));
            scrollGo.transform.SetParent(_rightPanel, false);
            _scrollRt = scrollGo.GetComponent<RectTransform>();
            _scrollRt.anchorMin = new Vector2(0f, 0f);
            _scrollRt.anchorMax = new Vector2(1f, 1f);
            _scrollRt.offsetMin = new Vector2(12f, 12f);
            _scrollRt.offsetMax = new Vector2(-12f, -138f);
            scrollGo.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.horizontal = false;
            sr.scrollSensitivity = 25f;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(scrollGo.transform, false);
            DashboardUIFactory.Stretch(viewport.GetComponent<RectTransform>());
            sr.viewport = viewport.GetComponent<RectTransform>();

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            var contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = new Vector2(0f, 0f);
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var cvlg = content.GetComponent<VerticalLayoutGroup>();
            cvlg.spacing = 10f;
            cvlg.childControlWidth = true;
            cvlg.childControlHeight = true;
            cvlg.childForceExpandHeight = false;
            sr.content = contentRt;

            BuildTabOverview(content.transform);
            BuildTabSensors(content.transform);
            BuildTabAiRisk(content.transform);
            BuildTabHistory(content.transform);
        }

        private GameObject CreateTabContainer(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            var vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
            return go;
        }

        private void BuildTabOverview(Transform parent)
        {
            var page = CreateTabContainer(parent, "Page_Overview");
            _tabPages[0] = page;

            // LIVE MOVEMENT CARD
            var topCard = DashboardUIFactory.CreateCard(page.transform, "LiveMovementCard", "Live Movement");
            var speedRow = new GameObject("SpeedRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            speedRow.transform.SetParent(topCard, false);
            var srLe = speedRow.AddComponent<LayoutElement>();
            srLe.minHeight = 56f;
            srLe.preferredHeight = 56f;
            srLe.flexibleHeight = 0f;
            var srHlg = speedRow.GetComponent<HorizontalLayoutGroup>();
            srHlg.spacing = 12f;
            srHlg.childControlWidth = true;
            srHlg.childControlHeight = true;
            srHlg.childForceExpandWidth = false;
            srHlg.childForceExpandHeight = false;

            var gaugeHolder = new GameObject("CompactGauge", typeof(RectTransform));
            gaugeHolder.transform.SetParent(speedRow.transform, false);
            var ghLe = gaugeHolder.AddComponent<LayoutElement>();
            ghLe.preferredWidth = 54f;
            ghLe.preferredHeight = 54f;

            var bgRing = new GameObject("BgRing", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            bgRing.transform.SetParent(gaugeHolder.transform, false);
            bgRing.sprite = DashboardUIFactory.GetRingSprite();
            bgRing.color = new Color(1f, 1f, 1f, 0.12f);
            bgRing.rectTransform.sizeDelta = new Vector2(52f, 52f);

            _speedGaugeFill = new GameObject("FillRing", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _speedGaugeFill.transform.SetParent(gaugeHolder.transform, false);
            _speedGaugeFill.sprite = DashboardUIFactory.GetRingSprite();
            _speedGaugeFill.type = Image.Type.Filled;
            _speedGaugeFill.fillMethod = Image.FillMethod.Radial360;
            _speedGaugeFill.fillOrigin = (int)Image.Origin360.Bottom;
            _speedGaugeFill.fillClockwise = true;
            _speedGaugeFill.color = DashboardUIFactory.CyanAccent;
            _speedGaugeFill.rectTransform.sizeDelta = new Vector2(52f, 52f);

            var speedTextCol = new GameObject("SpeedTxtCol", typeof(RectTransform), typeof(VerticalLayoutGroup));
            speedTextCol.transform.SetParent(speedRow.transform, false);
            speedTextCol.AddComponent<LayoutElement>().flexibleWidth = 1f;
            _speedGaugeValue = DashboardUIFactory.CreateText(speedTextCol.transform, "SpeedVal", "0.0", 28f, DashboardUIFactory.TextPrimary, DashboardFontWeight.Bold);
            DashboardUIFactory.CreateText(speedTextCol.transform, "Unit", "km/h (Simulated Campus Speed)", 12.5f, DashboardUIFactory.CyanAccent, DashboardFontWeight.Medium);

            _ovRoad = DashboardUIFactory.AddKeyValueRow(topCard, "Current Road");
            _ovGps = DashboardUIFactory.AddKeyValueRow(topCard, "GPS Position");
            _ovHeading = DashboardUIFactory.AddKeyValueRow(topCard, "Heading");
            _ovDest = DashboardUIFactory.AddKeyValueRow(topCard, "Destination Node");
            _ovDist = DashboardUIFactory.AddKeyValueRow(topCard, "Distance");
            _ovDuration = DashboardUIFactory.AddKeyValueRow(topCard, "Trip Duration");
            _ovDrivingState = DashboardUIFactory.AddKeyValueRow(topCard, "Driving State");

            // TELEMETRY GRAPH CARD
            var graphCard = DashboardUIFactory.CreateCard(page.transform, "TelemetryCard", "Telemetry — Speed & Vibration");
            var graphBg = DashboardUIFactory.CreatePanel(graphCard, "GraphBg", DashboardUIFactory.CardSubBg, true);
            var gLe = graphBg.gameObject.AddComponent<LayoutElement>();
            gLe.minHeight = 82f;
            gLe.preferredHeight = 82f;
            gLe.flexibleHeight = 0f;
            var gGo = new GameObject("Graph", typeof(RectTransform), typeof(VehicleTelemetryGraph));
            gGo.transform.SetParent(graphBg, false);
            DashboardUIFactory.Stretch(gGo.GetComponent<RectTransform>(), 4f, 4f);
            _ovGraph = gGo.GetComponent<VehicleTelemetryGraph>();
            _ovGraph.autoScaleY = true;

            // CURRENT RISK CARD
            var stCard = DashboardUIFactory.CreateCard(page.transform, "CurrentRiskCard", "Current Risk");
            _ovRiskScore = DashboardUIFactory.AddKeyValueRow(stCard, "XGBoost Risk");
            _ovSegRisk = DashboardUIFactory.AddKeyValueRow(stCard, "GraphSAGE Risk");
            _ovLastHazard = DashboardUIFactory.AddKeyValueRow(stCard, "Latest Hazard");
            _ovLastTx = DashboardUIFactory.AddKeyValueRow(stCard, "Last Telemetry TX");

            var actRow = new GameObject("ActionRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            actRow.transform.SetParent(page.transform, false);
            var actLe = actRow.AddComponent<LayoutElement>();
            actLe.minHeight = 36f;
            actLe.preferredHeight = 36f;
            actLe.flexibleHeight = 0f;
            var ahlg = actRow.GetComponent<HorizontalLayoutGroup>();
            ahlg.spacing = 8f;
            ahlg.childControlWidth = true;
            ahlg.childControlHeight = true;
            ahlg.childForceExpandWidth = true;

            _followBtn = DashboardUIFactory.CreateButton(actRow.transform, "FollowBtn", "Follow Vehicle", DashboardUIFactory.CyanAccent, DashboardUIFactory.BgDark, 14f, DashboardFontWeight.Bold);
            _followBtnLabel = _followBtn.GetComponentInChildren<TextMeshProUGUI>();
            _followBtn.onClick.AddListener(() => ToggleFollowVehicle());

            _routeBtn = DashboardUIFactory.CreateButton(actRow.transform, "RouteBtn", "View Route", DashboardUIFactory.BlueAccent, Color.white, 14f, DashboardFontWeight.Bold);
            _routeBtn.onClick.AddListener(TriggerViewRoute);

            var moreBtn = DashboardUIFactory.CreateButton(page.transform, "MoreBtn", "More Details (Sensors & AI)", DashboardUIFactory.CardBg, DashboardUIFactory.CyanAccent, 14f, DashboardFontWeight.Medium);
            var moreLe = moreBtn.gameObject.AddComponent<LayoutElement>();
            moreLe.minHeight = 34f;
            moreLe.preferredHeight = 34f;
            moreLe.flexibleHeight = 0f;
            moreBtn.onClick.AddListener(() => SelectTab(1));
        }

        private void BuildTabSensors(Transform parent)
        {
            var page = CreateTabContainer(parent, "Page_Sensors");
            _tabPages[1] = page;

            var camCard = DashboardUIFactory.CreateCard(page.transform, "CameraCard", "Camera (Simulated / OpenCV Fallback)");
            _camStatus = DashboardUIFactory.AddKeyValueRow(camCard, "Detection Status");
            _camHazard = DashboardUIFactory.AddKeyValueRow(camCard, "Hazard Type");
            _camConf = DashboardUIFactory.AddKeyValueRow(camCard, "Confidence");
            _camTime = DashboardUIFactory.AddKeyValueRow(camCard, "Latest Time");
            _camSource = DashboardUIFactory.AddKeyValueRow(camCard, "Source");

            var gpsCard = DashboardUIFactory.CreateCard(page.transform, "GpsCard", "GPS (Simulated)");
            _gpsLat = DashboardUIFactory.AddKeyValueRow(gpsCard, "Latitude");
            _gpsLon = DashboardUIFactory.AddKeyValueRow(gpsCard, "Longitude");
            _gpsAcc = DashboardUIFactory.AddKeyValueRow(gpsCard, "Accuracy");
            _gpsNoise = DashboardUIFactory.AddKeyValueRow(gpsCard, "Noise Model");
            _gpsTime = DashboardUIFactory.AddKeyValueRow(gpsCard, "Last Update");

            var imuCard = DashboardUIFactory.CreateCard(page.transform, "ImuCard", "MPU6050 (Simulated)");
            _imuAccel = DashboardUIFactory.AddKeyValueRow(imuCard, "Accel (X,Y,Z)");
            _imuGyro = DashboardUIFactory.AddKeyValueRow(imuCard, "Gyro (X,Y,Z)");
            _imuVib = DashboardUIFactory.AddKeyValueRow(imuCard, "Vibration Mag");
            _imuImpact = DashboardUIFactory.AddKeyValueRow(imuCard, "Impact Status");

            var g1Bg = DashboardUIFactory.CreatePanel(imuCard, "AccelVibGraphBg", DashboardUIFactory.CardSubBg, true);
            var g1Le = g1Bg.gameObject.AddComponent<LayoutElement>();
            g1Le.minHeight = 64f;
            g1Le.preferredHeight = 64f;
            var g1 = new GameObject("AccelVibGraph", typeof(RectTransform), typeof(VehicleTelemetryGraph));
            g1.transform.SetParent(g1Bg, false);
            DashboardUIFactory.Stretch(g1.GetComponent<RectTransform>(), 4f, 4f);
            _imuAccelVibGraph = g1.GetComponent<VehicleTelemetryGraph>();
            _imuAccelVibGraph.autoScaleY = true;

            var g2Bg = DashboardUIFactory.CreatePanel(imuCard, "GyroGraphBg", DashboardUIFactory.CardSubBg, true);
            var g2Le = g2Bg.gameObject.AddComponent<LayoutElement>();
            g2Le.minHeight = 58f;
            g2Le.preferredHeight = 58f;
            var g2 = new GameObject("GyroGraph", typeof(RectTransform), typeof(VehicleTelemetryGraph));
            g2.transform.SetParent(g2Bg, false);
            DashboardUIFactory.Stretch(g2.GetComponent<RectTransform>(), 4f, 4f);
            _imuGyroGraph = g2.GetComponent<VehicleTelemetryGraph>();
            _imuGyroGraph.primaryColor = DashboardUIFactory.GreenOnline;
            _imuGyroGraph.autoScaleY = true;
        }

        private void BuildTabAiRisk(Transform parent)
        {
            var page = CreateTabContainer(parent, "Page_AiRisk");
            _tabPages[2] = page;

            var xgbCard = DashboardUIFactory.CreateCard(page.transform, "XgbCard", "XGBoost Risk Prediction");
            _xgbPred = DashboardUIFactory.AddKeyValueRow(xgbCard, "Prediction");
            _xgbScore = DashboardUIFactory.AddKeyValueRow(xgbCard, "Risk Score");
            _xgbClass = DashboardUIFactory.AddKeyValueRow(xgbCard, "Classification");
            _xgbStatus = DashboardUIFactory.AddKeyValueRow(xgbCard, "Model Status");
            _xgbTime = DashboardUIFactory.AddKeyValueRow(xgbCard, "Timestamp");

            var gsCard = DashboardUIFactory.CreateCard(page.transform, "GsCard", "GraphSAGE Segment Risk");
            _gsSeg = DashboardUIFactory.AddKeyValueRow(gsCard, "Road Segment");
            _gsRisk = DashboardUIFactory.AddKeyValueRow(gsCard, "Segment Risk");
            _gsScore = DashboardUIFactory.AddKeyValueRow(gsCard, "Risk Score");
            _gsClass = DashboardUIFactory.AddKeyValueRow(gsCard, "Classification");
            _gsSource = DashboardUIFactory.AddKeyValueRow(gsCard, "Estimate Source");

            var hdCard = DashboardUIFactory.CreateCard(page.transform, "HdCard", "Hazard Detection Result");
            _hdType = DashboardUIFactory.AddKeyValueRow(hdCard, "Detected Hazard");
            _hdConf = DashboardUIFactory.AddKeyValueRow(hdCard, "Confidence");
            _hdSource = DashboardUIFactory.AddKeyValueRow(hdCard, "Source");
            _hdSeg = DashboardUIFactory.AddKeyValueRow(hdCard, "Road Segment");
            _hdAccepted = DashboardUIFactory.AddKeyValueRow(hdCard, "Backend Sync");
        }

        private void BuildTabHistory(Transform parent)
        {
            var page = CreateTabContainer(parent, "Page_History");
            _tabPages[3] = page;

            var listCard = DashboardUIFactory.CreateCard(page.transform, "HistoryListCard", "Vehicle Hazard Report History");
            _historyListParent = listCard;

            var detailCard = DashboardUIFactory.CreateCard(page.transform, "HistoryDetailCard", "Selected Report Details");
            _historyDetailText = DashboardUIFactory.CreateText(detailCard, "DetailTxt", "Select a report above to inspect details.", 14f, DashboardUIFactory.TextPrimary, DashboardFontWeight.Regular);
            _historyDetailText.gameObject.AddComponent<LayoutElement>().minHeight = 64f;
        }

        private void BuildLeftDrawer(Transform parent)
        {
            _leftDrawer = DashboardUIFactory.CreatePanel(parent, "LeftDrawer", DashboardUIFactory.BgDark, false);
            _leftDrawer.anchorMin = new Vector2(0f, 0f);
            _leftDrawer.anchorMax = new Vector2(0.25f, 1f);
            _leftDrawer.offsetMin = new Vector2(0f, 0f);
            _leftDrawer.offsetMax = new Vector2(0f, -TopBarHeight);

            var vlg = _leftDrawer.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 10, 10);
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;

            var hdr = new GameObject("LeftHdr", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            hdr.transform.SetParent(_leftDrawer, false);
            var hdrLe = hdr.AddComponent<LayoutElement>();
            hdrLe.minHeight = 32f;
            hdrLe.preferredHeight = 32f;
            _leftTitle = DashboardUIFactory.CreateText(hdr.transform, "Title", "Fleet", 18f, DashboardUIFactory.CyanAccent, DashboardFontWeight.Bold);
            _leftTitle.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var close = DashboardUIFactory.CreateButton(hdr.transform, "CloseLeft", "X", DashboardUIFactory.CardBg, DashboardUIFactory.TextPrimary, 13.5f, DashboardFontWeight.Bold);
            close.gameObject.AddComponent<LayoutElement>().preferredWidth = 30f;
            close.onClick.AddListener(() => SetLeftDrawerVisible(false));

            _settingsGroup = new GameObject("SettingsGroup", typeof(RectTransform), typeof(VerticalLayoutGroup));
            _settingsGroup.transform.SetParent(_leftDrawer, false);
            _settingsGroup.GetComponent<VerticalLayoutGroup>().spacing = 6f;
            var sgLe = _settingsGroup.AddComponent<LayoutElement>();
            sgLe.minHeight = 76f;
            sgLe.preferredHeight = 76f;

            var inputBg = DashboardUIFactory.CreatePanel(_settingsGroup.transform, "UrlInput", DashboardUIFactory.CardBg, true, withBorder: true);
            inputBg.gameObject.AddComponent<LayoutElement>().minHeight = 34f;
            _settingsUrlInput = inputBg.gameObject.AddComponent<TMP_InputField>();
            var txtArea = DashboardUIFactory.CreateText(inputBg, "InputTxt", "http://127.0.0.1:8000", 14f, DashboardUIFactory.TextPrimary, DashboardFontWeight.Regular);
            DashboardUIFactory.Stretch(txtArea.rectTransform, 8f, 4f);
            _settingsUrlInput.textComponent = txtArea;
            var robotoFont = DashboardUIFactory.GetFont(DashboardFontWeight.Regular);
            if (robotoFont != null) _settingsUrlInput.fontAsset = robotoFont;

            var recBtn = DashboardUIFactory.CreateButton(_settingsGroup.transform, "ReconnectBtn", "Save URL & Reconnect", DashboardUIFactory.CyanAccent, DashboardUIFactory.BgDark, 14f, DashboardFontWeight.Bold);
            recBtn.gameObject.AddComponent<LayoutElement>().minHeight = 34f;
            recBtn.onClick.AddListener(() =>
            {
                if (RoadMemoryApiClient.Instance != null)
                {
                    RoadMemoryApiClient.Instance.apiBaseUrl = _settingsUrlInput.text.Trim();
                    RoadMemoryApiClient.Instance.ReconnectNow();
                    _leftDetailText.text = $"Reconnecting to {RoadMemoryApiClient.Instance.apiBaseUrl}...";
                }
            });

            var scrollGo = new GameObject("LeftScroll", typeof(RectTransform), typeof(ScrollRect), typeof(Image));
            scrollGo.transform.SetParent(_leftDrawer, false);
            scrollGo.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            scrollGo.AddComponent<LayoutElement>().flexibleHeight = 1f;
            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.horizontal = false;

            var vp = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            vp.transform.SetParent(scrollGo.transform, false);
            DashboardUIFactory.Stretch(vp.GetComponent<RectTransform>());
            sr.viewport = vp.GetComponent<RectTransform>();

            var content = new GameObject("List", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(vp.transform, false);
            var crt = content.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var clg = content.GetComponent<VerticalLayoutGroup>();
            clg.spacing = 6f;
            clg.childControlWidth = true;
            clg.childControlHeight = true;
            clg.childForceExpandHeight = false;
            sr.content = crt;
            _leftListParent = content.transform;

            var detailCard = DashboardUIFactory.CreateCard(_leftDrawer, "LeftDetailCard", "Details");
            _leftDetailText = DashboardUIFactory.CreateText(detailCard, "Detail", "--", 13.5f, DashboardUIFactory.TextPrimary, DashboardFontWeight.Regular);
            _leftDetailText.gameObject.AddComponent<LayoutElement>().minHeight = 52f;
        }
    }
}
