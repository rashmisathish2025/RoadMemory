using System;
using System.Collections.Generic;
using System.IO;
using RoadMemory.CameraTools;
using RoadMemory.Data;
using RoadMemory.Network;
using RoadMemory.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadMemory.Editor
{
    public static class VirtualTrafficIntegrator
    {
        private const string MainScenePath = "Assets/Scenes/VIT_Vellore_Campus.unity";
        private const string TestScenePath = "Assets/Scenes/VIT_Vellore_Cars.unity";

        private struct VehicleSpawnSpec
        {
            public string PrefabName;
            public string SegmentId;
        }

        // 15 distinct, well-spaced (>=75m apart), hazard-free, non-private, well-connected road segments
        private static readonly VehicleSpawnSpec[] Specs =
        {
            // 2 SUVs
            new VehicleSpawnSpec { PrefabName = "SUV_01_Navy", SegmentId = "SEG_1034973038_1034973049_0" },
            new VehicleSpawnSpec { PrefabName = "SUV_02_Forest", SegmentId = "SEG_1034973049_1034973038_0" },
            // 3 Sedans
            new VehicleSpawnSpec { PrefabName = "Sedan_01_Crimson", SegmentId = "SEG_1035391385_1035448738_0" },
            new VehicleSpawnSpec { PrefabName = "Sedan_02_Silver", SegmentId = "SEG_1035404684_1035448738_0" },
            new VehicleSpawnSpec { PrefabName = "Sedan_03_Teal", SegmentId = "SEG_1035421344_1035426769_0" },
            // 2 Shuttle Buses
            new VehicleSpawnSpec { PrefabName = "Shuttle_01_VITBlue", SegmentId = "SEG_1035469399_1035470407_0" },
            new VehicleSpawnSpec { PrefabName = "Shuttle_02_VITSaffron", SegmentId = "SEG_1035426767_1035448737_0" },
            // 3 Scooters with riders
            new VehicleSpawnSpec { PrefabName = "Scooter_01_Red", SegmentId = "SEG_1035448715_1035421348_0" },
            new VehicleSpawnSpec { PrefabName = "Scooter_02_MatteBlack", SegmentId = "SEG_1035426765_1035426769_1" },
            new VehicleSpawnSpec { PrefabName = "Scooter_03_Mint", SegmentId = "SEG_1035426774_14180868744_0" },
            // 2 Teacher's Electric Buggies
            new VehicleSpawnSpec { PrefabName = "Buggy_01_CampusGreen", SegmentId = "SEG_1035547452_14041614628_0" },
            new VehicleSpawnSpec { PrefabName = "Buggy_02_CampusBlue", SegmentId = "SEG_1035415361_1035391385_0" },
            // 3 Bicycles with riders
            new VehicleSpawnSpec { PrefabName = "Bicycle_01_Blue", SegmentId = "SEG_1035421345_11711562130_0" },
            new VehicleSpawnSpec { PrefabName = "Bicycle_02_Orange", SegmentId = "SEG_1035404686_1035404684_0" },
            new VehicleSpawnSpec { PrefabName = "Bicycle_03_Yellow", SegmentId = "SEG_1035454035_1035448736_0" },
        };

        [MenuItem("RoadMemory/Integrate 15-Vehicle Fleet Into Main Scene")]
        public static void IntegrateMainScene()
        {
            DetailedVehicleFactory.BuildAll15Prefabs();

            Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError($"[VirtualTrafficIntegrator] Could not open {MainScenePath}");
                return;
            }

            var segmentLookup = LoadSegmentsById();

            GameObject existingRoot = GameObject.Find("TrafficSimulation");
            if (existingRoot != null)
                UnityEngine.Object.DestroyImmediate(existingRoot);

            foreach (var rn in UnityEngine.Object.FindObjectsByType<RoadNetwork>(FindObjectsSortMode.None))
            {
                if (rn != null && rn.gameObject != null)
                    UnityEngine.Object.DestroyImmediate(rn.gameObject);
            }

            GameObject root = new GameObject("TrafficSimulation");
            var network = root.AddComponent<RoadNetwork>();
            network.fileName = "road_master.json";
            network.defaultSpeedKmh = 20f;
            network.excludePedestrianPaths = true;
            network.excludePrivateAccess = true;

            var apiClient = root.AddComponent<RoadMemoryApiClient>();
            apiClient.apiBaseUrl = "http://127.0.0.1:8000";
            apiClient.telemetryIntervalSeconds = 2.0f;
            apiClient.hazardPollIntervalSeconds = 5.0f;
            apiClient.requestSampleRouteOnStart = true;

            int spawned = 0;
            Transform followTarget = null;
            foreach (var spec in Specs)
            {
                string prefabPath = $"{DetailedVehicleFactory.FleetFolder}/{spec.PrefabName}.prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null)
                {
                    Debug.LogError($"[VirtualTrafficIntegrator] Missing prefab at {prefabPath}");
                    continue;
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                instance.name = spec.PrefabName;
                if (spec.PrefabName == "SUV_01_Navy")
                    followTarget = instance.transform;

                var driver = instance.GetComponent<CarDriver>();
                if (driver != null)
                {
                    driver.initialSegmentId = spec.SegmentId;
                    driver.roadSurfaceYOffset = 0.055f;
                    EditorUtility.SetDirty(driver);
                }

                if (segmentLookup.TryGetValue(spec.SegmentId, out var seg) &&
                    seg.waypoints != null && seg.waypoints.Length >= 2)
                {
                    Vector3 p0 = new Vector3(seg.waypoints[0].x_m, seg.waypoints[0].y_m, seg.waypoints[0].z_m);
                    Vector3 p1 = new Vector3(seg.waypoints[1].x_m, seg.waypoints[1].y_m, seg.waypoints[1].z_m);
                    Vector3 dir = new Vector3(p1.x - p0.x, 0f, p1.z - p0.z);
                    if (dir.sqrMagnitude > 0.0001f) dir.Normalize();

                    float laneOffset = driver != null ? driver.laneOffset : 1.0f;
                    bool driveOnLeft = driver == null || driver.driveOnLeft;
                    Vector3 right = Vector3.Cross(Vector3.up, dir);
                    Vector3 laneVec = (driveOnLeft ? -right : right) * laneOffset;

                    Vector3 spawnPos = p0 + laneVec;
                    spawnPos.y += 0.055f;
                    instance.transform.position = spawnPos;
                    if (dir != Vector3.zero)
                        instance.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                }

                spawned++;
            }

            var camCtrl = UnityEngine.Object.FindFirstObjectByType<CampusCameraController>();
            if (camCtrl != null)
            {
                camCtrl.defaultAerialPosition = new Vector3(165f, 85f, -220f);
                camCtrl.defaultAerialEuler = new Vector3(30f, 5f, 0f);
                camCtrl.transform.position = camCtrl.defaultAerialPosition;
                camCtrl.transform.eulerAngles = camCtrl.defaultAerialEuler;
                if (followTarget != null)
                    camCtrl.vehicleFollowTarget = followTarget;
                EditorUtility.SetDirty(camCtrl);
                EditorUtility.SetDirty(camCtrl.transform);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[VirtualTrafficIntegrator] Integrated {spawned}/15 vehicles into {MainScenePath} (saved={saved}).");
        }

        private static Dictionary<string, RoadSegmentJson> LoadSegmentsById()
        {
            var dict = new Dictionary<string, RoadSegmentJson>();
            string path = Path.Combine(Application.streamingAssetsPath, "road_master.json");
            if (!File.Exists(path)) return dict;

            var data = JsonUtility.FromJson<RoadMasterRoot>(File.ReadAllText(path));
            if (data == null || data.road_segments == null) return dict;

            foreach (var seg in data.road_segments)
            {
                if (!string.IsNullOrEmpty(seg.road_segment_id) && !dict.ContainsKey(seg.road_segment_id))
                    dict[seg.road_segment_id] = seg;
            }
            return dict;
        }

        private static int _playFrames;
        private static bool _verifyingPlay;
        private static Dictionary<string, Vector3> _startPositions = new Dictionary<string, Vector3>();
        private static string _artifactDir;

        public static void RunBatchVerification()
        {
            _artifactDir = Environment.GetEnvironmentVariable("ROADMEMORY_ARTIFACT_DIR");
            if (string.IsNullOrEmpty(_artifactDir))
                _artifactDir = Path.Combine(Application.dataPath, "../../Logs");
            Directory.CreateDirectory(_artifactDir);

            Scene testScene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
            var testDrivers = UnityEngine.Object.FindObjectsByType<CarDriver>(FindObjectsSortMode.None);
            var testNet = UnityEngine.Object.FindFirstObjectByType<RoadNetwork>();
            Debug.Log($"[VerifyTestScene] Scene={testScene.name}, RoadNetwork={(testNet != null)}, CarDrivers={testDrivers.Length}");

            Scene mainScene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            var drivers = UnityEngine.Object.FindObjectsByType<CarDriver>(FindObjectsSortMode.None);
            var net = UnityEngine.Object.FindFirstObjectByType<RoadNetwork>();
            Debug.Log($"[VerifyMainScene] Scene={mainScene.name}, RoadNetwork={(net != null)}, CarDrivers={drivers.Length}");

            string[] expectedObjects = { "Buildings", "Roads", "Hazards", "Lake", "MainEntrance", "RailwayCorridor", "Subways", "TrafficSimulation" };
            foreach (string objName in expectedObjects)
            {
                bool found = GameObject.Find(objName) != null;
                Debug.Log($"[VerifyMainScene] Object '{objName}' present={found}");
            }

            _playFrames = 0;
            _verifyingPlay = true;
            _startPositions.Clear();
            EditorApplication.update += OnBatchUpdate;
            EditorApplication.isPlaying = true;
        }

        private static void OnBatchUpdate()
        {
            if (!_verifyingPlay || !EditorApplication.isPlaying) return;

            _playFrames++;
            var drivers = UnityEngine.Object.FindObjectsByType<CarDriver>(FindObjectsSortMode.None);

            if (_playFrames == 5)
            {
                foreach (var d in drivers)
                    _startPositions[d.name] = d.transform.position;
                CaptureCameraView("verify_campus_fleet.png", new Vector3(165f, 85f, -220f), new Vector3(185f, 0f, -90f));
            }
            else if (_playFrames == 120)
            {
                int moving = 0;
                foreach (var d in drivers)
                {
                    Vector3 start = _startPositions.ContainsKey(d.name) ? _startPositions[d.name] : d.transform.position;
                    float dist = Vector3.Distance(start, d.transform.position);
                    if (dist > 0.5f) moving++;
                    Debug.Log($"[VerifyPlay] {d.name}: road='{d.currentRoad}', speed={d.currentSpeedMps:F2} m/s, moved={dist:F2}m, pos={d.transform.position}");
                }
                Debug.Log($"[VerifyPlay] Summary: RoadNetworkLoaded={(RoadNetwork.Instance != null && RoadNetwork.Instance.IsLoaded)}, Moving={moving}/{drivers.Length}");

                CaptureVehicleCloseUp("SUV_01_Navy", "verify_suv.png", new Vector3(4.5f, 2.2f, 4.5f));
                CaptureVehicleCloseUp("Sedan_01_Crimson", "verify_sedan.png", new Vector3(4.2f, 2.0f, 4.2f));
                CaptureVehicleCloseUp("Shuttle_01_VITBlue", "verify_shuttle.png", new Vector3(6.8f, 3.2f, 6.5f));
                CaptureVehicleCloseUp("Scooter_01_Red", "verify_scooter.png", new Vector3(2.5f, 1.5f, 2.5f));
                CaptureVehicleCloseUp("Buggy_01_CampusGreen", "verify_buggy.png", new Vector3(3.4f, 1.9f, 3.4f));
                CaptureVehicleCloseUp("Bicycle_01_Blue", "verify_bicycle.png", new Vector3(2.4f, 1.4f, 2.4f));

                _verifyingPlay = false;
                EditorApplication.update -= OnBatchUpdate;
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
            }
        }

        private static void CaptureVehicleCloseUp(string vehicleName, string fileName, Vector3 offset)
        {
            GameObject go = GameObject.Find(vehicleName);
            if (go == null) return;
            Vector3 p = go.transform.position;
            Vector3 worldOffset = go.transform.TransformDirection(offset);
            CaptureCameraView(fileName, p + worldOffset, p + new Vector3(0f, 0.8f, 0f));
        }

        private static void CaptureCameraView(string fileName, Vector3 camPos, Vector3 lookAt)
        {
            var camGo = new GameObject("TempVerifyCam");
            var cam = camGo.AddComponent<Camera>();
            cam.transform.position = camPos;
            cam.transform.LookAt(lookAt);
            cam.farClipPlane = 2000f;

            int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;

            File.WriteAllBytes(Path.Combine(_artifactDir, fileName), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(camGo);
        }
    }
}
