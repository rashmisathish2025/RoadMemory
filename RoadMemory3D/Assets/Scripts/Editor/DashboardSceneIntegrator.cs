using RoadMemory.Dashboard;
using RoadMemory.Network;
using RoadMemory.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace RoadMemory.Editor
{
    public static class DashboardSceneIntegrator
    {
        private const string MainScenePath = "Assets/Scenes/VIT_Vellore_Campus.unity";

        [MenuItem("RoadMemory/Integrate Vehicle Dashboard Into Main Scene")]
        public static void IntegrateDashboard()
        {
            // 1. Attach VehicleTelemetryTracker onto all 15 fleet prefabs
            int prefabsUpdated = 0;
            foreach (var spec in DetailedVehicleFactory.All15Specs)
            {
                string prefabPath = $"{DetailedVehicleFactory.FleetFolder}/{spec.PrefabName}.prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null) continue;

                GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
                var tracker = root.GetComponent<VehicleTelemetryTracker>();
                if (tracker == null)
                    tracker = root.AddComponent<VehicleTelemetryTracker>();
                tracker.vehicleId = spec.PrefabName;
                tracker.vehicleType = RoadMemoryApiClient.InferVehicleType(spec.PrefabName);

                if (root.GetComponent<VehicleRouteAdvisor>() == null)
                    root.AddComponent<VehicleRouteAdvisor>();

                if (root.GetComponent<BoxCollider>() == null)
                {
                    var col = root.AddComponent<BoxCollider>();
                    col.center = new Vector3(0f, 0.9f, 0f);
                    col.size = new Vector3(2.0f, 1.8f, 4.2f);
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                PrefabUtility.UnloadPrefabContents(root);
                prefabsUpdated++;
            }

            // 2. Open VIT_Vellore_Campus.unity
            Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError($"[DashboardSceneIntegrator] Could not open {MainScenePath}");
                return;
            }

            // Ensure RoadMemoryApiClient is attached to TrafficSimulation
            GameObject trafficRoot = GameObject.Find("TrafficSimulation");
            if (trafficRoot != null)
            {
                var apiClient = trafficRoot.GetComponent<RoadMemoryApiClient>();
                if (apiClient == null)
                    apiClient = trafficRoot.AddComponent<RoadMemoryApiClient>();
                apiClient.apiBaseUrl = "http://127.0.0.1:8000";
                apiClient.telemetryIntervalSeconds = 2.0f;
                apiClient.hazardPollIntervalSeconds = 5.0f;
                EditorUtility.SetDirty(apiClient);
            }

            // Ensure EventSystem exists for UI clicks & raycast blocking
            var existingEs = Object.FindFirstObjectByType<EventSystem>();
            if (existingEs == null)
            {
                var esGo = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                esGo.AddComponent<InputSystemUIInputModule>();
#else
                esGo.AddComponent<StandaloneInputModule>();
#endif
            }

            // Create or replace CampusDashboardRoot
            GameObject oldDash = GameObject.Find("CampusDashboardRoot");
            if (oldDash != null)
                Object.DestroyImmediate(oldDash);

            GameObject dashRoot = new GameObject("CampusDashboardRoot");
            dashRoot.AddComponent<VehicleSelectionManager>();
            dashRoot.AddComponent<VehicleDashboardController>();

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[DashboardSceneIntegrator] Updated {prefabsUpdated}/15 fleet prefabs and integrated CampusDashboardRoot into {MainScenePath} (saved={saved}).");
        }
    }
}
