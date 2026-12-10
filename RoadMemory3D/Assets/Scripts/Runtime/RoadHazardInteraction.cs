using System.Collections.Generic;
using RoadMemory.Data;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RoadMemory.Runtime
{
    /// <summary>
    /// Handles Play Mode hazard selection (click to inspect Hazard ID, Type, Severity, Risk Score,
    /// Road Segment ID, Simulated status), billboard label facing, and subtle dynamic hazard animation.
    /// </summary>
    public class RoadHazardInteraction : MonoBehaviour
    {
        public bool showLabels = true;
        private RoadHazardData _selectedHazard;
        private readonly List<Transform> _billboardLabels = new List<Transform>();
        private readonly List<(Transform tf, Vector3 basePos, string type)> _dynamicActors = new List<(Transform, Vector3, string)>();

        private void Start()
        {
            RefreshRegistry();
        }

        public void RefreshRegistry()
        {
            _billboardLabels.Clear();
            _dynamicActors.Clear();

            foreach (var hd in Object.FindObjectsByType<RoadHazardData>(FindObjectsSortMode.None))
            {
                Transform lbl = hd.transform.Find("HazardLabel");
                if (lbl != null) _billboardLabels.Add(lbl);

                if (hd.isDynamic && (hd.hazardType == "animals_crossing_roads" ||
                    hd.hazardType == "pedestrians_entering_roads" ||
                    hd.hazardType == "poor_visibility_fog_smoke"))
                {
                    _dynamicActors.Add((hd.transform, hd.transform.position, hd.hazardType));
                }
            }
        }

        private void Update()
        {
            HandleInput();
            UpdateBillboards();
            UpdateDynamicHazards();
        }

        private void HandleInput()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.lKey.wasPressedThisFrame)
            {
                showLabels = !showLabels;
                foreach (var lbl in _billboardLabels)
                {
                    if (lbl != null) lbl.gameObject.SetActive(showLabels);
                }
            }

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Camera.main != null)
            {
                Vector2 screenPos = mouse.position.ReadValue();
                if (!float.IsNaN(screenPos.x) && !float.IsNaN(screenPos.y) &&
                    !float.IsInfinity(screenPos.x) && !float.IsInfinity(screenPos.y) &&
                    screenPos.x >= 0f && screenPos.y >= 0f &&
                    screenPos.x <= Screen.width && screenPos.y <= Screen.height)
                {
                    Ray ray = Camera.main.ScreenPointToRay(screenPos);
                    if (Physics.Raycast(ray, out RaycastHit hit, 2500f))
                    {
                        var hd = hit.collider.GetComponentInParent<RoadHazardData>();
                        if (hd != null)
                        {
                            _selectedHazard = hd;
                        }
                    }
                }
            }
#endif
        }

        private Transform _cachedCamTf;
        private float _billboardTimer;

        private void UpdateBillboards()
        {
            if (!showLabels) return;
            _billboardTimer += Time.deltaTime;
            if (_billboardTimer < 0.06f) return;
            _billboardTimer = 0f;

            if (_cachedCamTf == null && Camera.main != null)
                _cachedCamTf = Camera.main.transform;
            if (_cachedCamTf == null) return;

            Vector3 camPos = _cachedCamTf.position;
            foreach (var lbl in _billboardLabels)
            {
                if (lbl == null || !lbl.gameObject.activeInHierarchy) continue;
                lbl.rotation = Quaternion.LookRotation(lbl.position - camPos, Vector3.up);
            }
        }

        private void UpdateDynamicHazards()
        {
            float t = Time.time;
            for (int i = 0; i < _dynamicActors.Count; i++)
            {
                var (tf, basePos, hType) = _dynamicActors[i];
                if (tf == null) continue;
                if (hType == "animals_crossing_roads" || hType == "pedestrians_entering_roads")
                {
                    float sway = Mathf.Sin(t * 1.1f + i) * 1.1f;
                    tf.position = basePos + tf.right * sway;
                }
                else if (hType == "poor_visibility_fog_smoke")
                {
                    float drift = Mathf.Sin(t * 0.6f + i) * 0.35f;
                    tf.position = basePos + new Vector3(drift, 0f, -drift);
                }
            }
        }

        private void OnGUI()
        {
            GUI.Box(new Rect(Screen.width * 0.5f - 104f, Screen.height - 38f, 208f, 28f), "Click any Hazard to inspect");

            if (_selectedHazard == null) return;

            Rect card = new Rect(Screen.width * 0.5f - 169f, Screen.height - 264f, 338f, 218f);
            GUI.Box(card, string.Empty);
            GUILayout.BeginArea(new Rect(card.x + 12f, card.y + 10f, card.width - 24f, card.height - 20f));
            GUILayout.Label($"<b>HAZARD INSPECTOR ({_selectedHazard.hazardId})</b>");
            GUILayout.Space(4f);
            GUILayout.Label($"Type: {_selectedHazard.displayName} ({_selectedHazard.hazardType})");
            GUILayout.Label($"Category: {_selectedHazard.category} [{(_selectedHazard.isDynamic ? "DYNAMIC" : "STATIC")}]");
            GUILayout.Label($"Severity: {_selectedHazard.severity}   |   Risk Score: {_selectedHazard.riskScore:F3}");
            GUILayout.Label($"Road Segment: {_selectedHazard.roadSegmentId}");
            GUILayout.Label($"Coords: {_selectedHazard.latitude:F5}, {_selectedHazard.longitude:F5}");
            GUILayout.Label($"Status: {(_selectedHazard.isSimulated ? "SIMULATED" : "VERIFIED")} ({_selectedHazard.status})");
            GUILayout.Space(4f);
            if (GUILayout.Button("Close", GUILayout.Width(80f)))
            {
                _selectedHazard = null;
            }
            GUILayout.EndArea();
        }
    }
}
