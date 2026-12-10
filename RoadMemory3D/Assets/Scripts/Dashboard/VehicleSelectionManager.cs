using System;
using System.Collections.Generic;
using RoadMemory.Vehicles;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RoadMemory.Dashboard
{
    /// <summary>
    /// Handles raycast vehicle selection in the 3D campus scene, maintains the fleet registry
    /// of all 15 vehicles, and notifies the dashboard controller on selection changes.
    /// </summary>
    public class VehicleSelectionManager : MonoBehaviour
    {
        public static VehicleSelectionManager Instance { get; private set; }

        public VehicleTelemetryTracker SelectedVehicle { get; private set; }
        public readonly List<VehicleTelemetryTracker> Fleet = new List<VehicleTelemetryTracker>();

        public event Action<VehicleTelemetryTracker> OnVehicleSelected;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            RefreshFleetRegistry();
        }

        public void RefreshFleetRegistry()
        {
            Fleet.Clear();
            var drivers = FindObjectsByType<CarDriver>(FindObjectsSortMode.None);
            foreach (var d in drivers)
            {
                if (d == null) continue;
                var tracker = d.GetComponent<VehicleTelemetryTracker>();
                if (tracker == null)
                    tracker = d.gameObject.AddComponent<VehicleTelemetryTracker>();

                if (d.GetComponent<VehicleRouteAdvisor>() == null)
                    d.gameObject.AddComponent<VehicleRouteAdvisor>();

                // Ensure collider exists for camera raycast selection
                if (d.GetComponentInChildren<Collider>() == null)
                {
                    var col = d.gameObject.AddComponent<BoxCollider>();
                    col.center = new Vector3(0f, 0.9f, 0f);
                    col.size = new Vector3(2.0f, 1.8f, 4.2f);
                }

                Fleet.Add(tracker);
            }

            Fleet.Sort((a, b) => string.CompareOrdinal(a.vehicleId, b.vehicleId));
        }

        private void Update()
        {
            if (!WasLeftClickPressed()) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            Camera cam = Camera.main;
            if (cam == null) return;

            Vector2 screenPos = GetPointerPosition();
            if (float.IsNaN(screenPos.x) || float.IsNaN(screenPos.y) ||
                float.IsInfinity(screenPos.x) || float.IsInfinity(screenPos.y) ||
                screenPos.x < 0f || screenPos.y < 0f ||
                screenPos.x > Screen.width || screenPos.y > Screen.height)
                return;

            Ray ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 3000f))
            {
                var tracker = hit.collider.GetComponentInParent<VehicleTelemetryTracker>();
                if (tracker != null)
                {
                    SelectVehicle(tracker);
                }
            }
        }

        public void SelectVehicle(VehicleTelemetryTracker vehicle)
        {
            if (SelectedVehicle == vehicle) return;

            if (SelectedVehicle != null)
                SelectedVehicle.SetSelected(false);

            SelectedVehicle = vehicle;
            if (SelectedVehicle != null)
                SelectedVehicle.SetSelected(true);

            OnVehicleSelected?.Invoke(SelectedVehicle);
        }

        public void SelectVehicleById(string vehicleId)
        {
            foreach (var v in Fleet)
            {
                if (v != null && string.Equals(v.vehicleId, vehicleId, StringComparison.OrdinalIgnoreCase))
                {
                    SelectVehicle(v);
                    return;
                }
            }
        }

        public void ClearSelection()
        {
            if (SelectedVehicle == null) return;
            SelectedVehicle.SetSelected(false);
            SelectedVehicle = null;
            OnVehicleSelected?.Invoke(null);
        }

        private static bool WasLeftClickPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        private static Vector2 GetPointerPosition()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
            return Input.mousePosition;
#endif
        }
    }
}
