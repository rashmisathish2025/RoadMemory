using RoadMemory.Builders;
using RoadMemory.CameraTools;
using RoadMemory.Data;
using RoadMemory.Import;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadMemory.EditorTools
{
    /// <summary>
    /// Applies ONLY the three targeted improvements to the active VIT_Vellore_Campus scene
    /// without regenerating the campus, roads, buildings, labels, or triangulation:
    /// 1. Minecraft-inspired 3D Campus Gates (Main Gate with "VIT VELLORE" + secondary gates)
    /// 2. Foodies Open Ground (continuous ground, perimeter railings with openings, "FOODIES" sign)
    /// 3. Default 3/4 Aerial Campus Overview Camera (Game camera + SceneView)
    /// </summary>
    public static class RoadMemoryTargetedUpdater
    {
        private const string MaterialsDir = "Assets/Materials";
        private static readonly Vector3 DefaultAerialPos = new Vector3(280f, 680f, -860f);
        private static readonly Vector3 DefaultAerialEuler = new Vector3(36.5f, 5f, 0f);
        private static readonly Vector3 CampusLookTarget = new Vector3(360f, 0f, 60f);

        [MenuItem("RoadMemory/Build 30 Road Hazard Types & Prefabs")]
        public static void BuildRoadHazardsMenu()
        {
            RoadHazardsRoot hazardsRoot = CampusJsonLoader.LoadRoadHazards();
            if (hazardsRoot?.hazards == null || hazardsRoot.hazards.Length == 0)
            {
                Debug.LogError("[RoadMemoryTargetedUpdater] road_hazards_unity.json not found or empty.");
                return;
            }

            int roadsLayer = ResolveLayer(CampusSceneBuilder.RoadsLayerName, 8);
            const string prefabDir = "Assets/Prefabs/Hazards";
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
            if (!AssetDatabase.IsValidFolder(prefabDir)) AssetDatabase.CreateFolder("Assets/Prefabs", "Hazards");

            var mats = new RoadHazardBuilder.HazardMaterialSet
            {
                darkAsphalt = LoadOrCreateSolidMat("Assets/Materials/Mat_HazAsphalt.mat", new Color(0.16f, 0.16f, 0.18f, 1f), 0.10f),
                crackBlack = LoadOrCreateSolidMat("Assets/Materials/Mat_HazCrack.mat", new Color(0.06f, 0.06f, 0.07f, 1f), 0.05f),
                gravelGrey = LoadOrCreateSolidMat("Assets/Materials/Mat_HazGravel.mat", new Color(0.48f, 0.47f, 0.45f, 1f), 0.08f),
                woodBrown = LoadOrCreateSolidMat("Assets/Materials/Mat_HazWood.mat", new Color(0.42f, 0.27f, 0.14f, 1f), 0.10f),
                foliageGreen = LoadOrCreateSolidMat("Assets/Materials/Mat_HazFoliage.mat", new Color(0.18f, 0.46f, 0.18f, 1f), 0.08f),
                concreteGrey = LoadOrCreateSolidMat("Assets/Materials/Mat_HazConcrete.mat", new Color(0.68f, 0.69f, 0.70f, 1f), 0.12f),
                orangeCone = LoadOrCreateSolidMat("Assets/Materials/Mat_HazOrange.mat", new Color(0.95f, 0.42f, 0.08f, 1f), 0.35f),
                whitePaint = LoadOrCreateSolidMat("Assets/Materials/Mat_HazWhite.mat", new Color(0.92f, 0.92f, 0.90f, 1f), 0.20f),
                yellowWarn = LoadOrCreateSolidMat("Assets/Materials/Mat_HazYellow.mat", new Color(0.95f, 0.78f, 0.12f, 1f), 0.28f),
                waterReflective = LoadOrCreateSolidMat("Assets/Materials/Mat_HazWater.mat", new Color(0.16f, 0.38f, 0.56f, 1f), 0.92f),
                floodMuddy = LoadOrCreateSolidMat("Assets/Materials/Mat_HazFlood.mat", new Color(0.28f, 0.36f, 0.34f, 1f), 0.85f),
                mudBrown = LoadOrCreateSolidMat("Assets/Materials/Mat_HazMud.mat", new Color(0.38f, 0.28f, 0.18f, 1f), 0.12f),
                darkMetal = LoadOrCreateMetallicMat("Assets/Materials/Mat_HazMetal.mat", new Color(0.20f, 0.22f, 0.24f, 1f), 0.70f, 0.50f),
                vehicleBlue = LoadOrCreateSolidMat("Assets/Materials/Mat_HazVehBlue.mat", new Color(0.18f, 0.36f, 0.68f, 1f), 0.55f),
                vehicleRed = LoadOrCreateSolidMat("Assets/Materials/Mat_HazVehRed.mat", new Color(0.76f, 0.18f, 0.16f, 1f), 0.55f),
                vehicleSilver = LoadOrCreateMetallicMat("Assets/Materials/Mat_HazVehSilver.mat", new Color(0.74f, 0.76f, 0.78f, 1f), 0.65f, 0.60f),
                glassDark = LoadOrCreateSolidMat("Assets/Materials/Mat_HazGlass.mat", new Color(0.12f, 0.18f, 0.24f, 1f), 0.75f),
                fogTranslucent = LoadOrCreateTransparentMat("Assets/Materials/Mat_HazFog.mat", new Color(0.84f, 0.86f, 0.88f, 0.42f)),
                sevLowGreen = LoadOrCreateSolidMat("Assets/Materials/Mat_SevLowGreen.mat", new Color(0.20f, 0.88f, 0.30f, 1f), 0.35f),
                sevMedYellow = LoadOrCreateSolidMat("Assets/Materials/Mat_SevMedYellow.mat", new Color(0.98f, 0.85f, 0.15f, 1f), 0.35f),
                sevHighOrange = LoadOrCreateSolidMat("Assets/Materials/Mat_SevHighOrange.mat", new Color(0.98f, 0.48f, 0.10f, 1f), 0.35f),
                sevCritRed = LoadOrCreateSolidMat("Assets/Materials/Mat_SevCritRed.mat", new Color(0.95f, 0.16f, 0.16f, 1f), 0.35f)
            };

            // Save 30 reusable hazard prefabs under Assets/Prefabs/Hazards/
            var prefabCache = new System.Collections.Generic.Dictionary<string, GameObject>();
            foreach (var h in hazardsRoot.hazards)
            {
                if (string.IsNullOrEmpty(h.hazard_type) || prefabCache.ContainsKey(h.hazard_type)) continue;
                string pPath = $"{prefabDir}/Prefab_{h.hazard_type}.prefab";
                GameObject temp = RoadHazardBuilder.CreateHazardModelRoot(h.hazard_type, mats, roadsLayer);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, pPath);
                Object.DestroyImmediate(temp);
                prefabCache[h.hazard_type] = saved;
            }

            RoadHazardBuilder.BuildAllHazardsInScene(
                hazardsRoot,
                mats,
                roadsLayer,
                t => prefabCache.TryGetValue(t, out GameObject p) ? p : null
            );

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log($"[RoadMemoryTargetedUpdater] Built {prefabCache.Count} hazard prefabs and placed {hazardsRoot.total_hazards} simulated road hazards across the campus.");
        }

        [MenuItem("RoadMemory/Build VIT Lake Security Fence & Gate")]
        public static void BuildLakeSecurityFenceMenu()
        {
            InfrastructureRoot infraRoot = CampusJsonLoader.LoadInfrastructure();
            int buildingsLayer = ResolveLayer(CampusSceneBuilder.BuildingsLayerName, 9);

            Material darkMetalMat = LoadOrCreateMetallicMat("Assets/Materials/Mat_LakeFenceMetal.mat", new Color(0.14f, 0.15f, 0.17f, 1.0f), 0.55f, 0.42f);
            Material wireMeshMat = LoadOrCreateMetallicMat("Assets/Materials/Mat_LakeWireMesh.mat", new Color(0.18f, 0.19f, 0.21f, 1.0f), 0.65f, 0.48f);
            Material hardwareMat = LoadOrCreateMetallicMat("Assets/Materials/Mat_LakeHardware.mat", new Color(0.58f, 0.60f, 0.63f, 1.0f), 0.80f, 0.65f);
            Material signBgMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITNavy.mat", new Color(0.12f, 0.18f, 0.32f, 1.0f), 0.15f);

            LakeFenceBuilder.BuildLakePerimeterFenceAndGates(
                infraRoot,
                darkMetalMat,
                wireMeshMat,
                hardwareMat,
                signBgMat,
                buildingsLayer
            );

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("[RoadMemoryTargetedUpdater] Built VIT Lake welded square-wire perimeter fence, tall Main Entrance Gate, and East Maintenance Gate.");
        }

        [MenuItem("RoadMemory/Build TT Tunnel (Stairs + Central Road)")]
        public static void BuildTTTunnelMenu()
        {
            BuildBothUndergroundSubwaysMenu();
        }

        [MenuItem("RoadMemory/Build Both Underground Subways (PRP-S/T & SMV)")]
        public static void BuildBothUndergroundSubwaysMenu()
        {
            SubwaysRoot subwaysRoot = CampusJsonLoader.LoadSubways();
            CampusBoundaryRoot boundaryRoot = CampusJsonLoader.LoadCampusBoundary();
            CampusMaterialSet mats = LoadOrCreateMaterials();

            int buildingsLayer = ResolveLayer(CampusSceneBuilder.BuildingsLayerName, 9);
            int groundLayer = ResolveLayer(CampusSceneBuilder.GroundLayerName, 11);
            int roadsLayer = ResolveLayer(CampusSceneBuilder.RoadsLayerName, 8);
            int subwaysLayer = ResolveLayer(CampusSceneBuilder.SubwaysLayerName, 12);

            // 1. Cut open trenches for S1 (PRP-S/T) and S3 (SMV) into CampusGround & CampusInteriorTurf
            Material wallConcreteMat = LoadOrCreateWhiteMarbleMat("Assets/Materials/Mat_VITWhiteMarble.mat", new Color(0.92f, 0.92f, 0.91f, 1.0f), 0.28f);
            Material wallTrimMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITGranite.mat", new Color(0.28f, 0.29f, 0.31f, 1.0f), 0.18f);
            Material exteriorGroundMat = LoadOrCreateSolidMat("Assets/Materials/Mat_ExteriorGround.mat", new Color(0.48f, 0.45f, 0.39f, 1.0f), 0.05f);
            Material interiorGrassMat = mats.groundMat != null ? mats.groundMat : mats.greenSpaceMat;

            MainEntranceBuilder.BuildCampusBoundaryWallsAndTerrain(
                boundaryRoot,
                wallConcreteMat,
                wallTrimMat,
                interiorGrassMat,
                exteriorGroundMat,
                buildingsLayer,
                groundLayer
            );

            // 2. Remove surface road stubs directly overlapping the S1 & S3 underground trenches
            GameObject roadsParent = GameObject.Find("Roads");
            if (roadsParent != null)
            {
                foreach (var rd in roadsParent.GetComponentsInChildren<RoadSegmentData>())
                {
                    if (rd == null) continue;
                    string rName = rd.roadName ?? string.Empty;
                    if (rName.Contains("PRP/SJT Subway") || rName.Contains("Main Subway") || rName.Contains("TT Subway"))
                    {
                        Object.DestroyImmediate(rd.gameObject);
                    }
                }
            }

            // 3. Rebuild RailwayUnderpasses with full descending/underground/ascending geometry, lighting & signboards
            GameObject railRoot = GameObject.Find("RailwayInfrastructure");
            Transform underpassesParent = railRoot != null ? railRoot.transform.Find("RailwayUnderpasses") : null;
            if (underpassesParent == null)
            {
                GameObject subRoot = GameObject.Find("Subways") ?? new GameObject("Subways") { layer = subwaysLayer };
                ClearChildren(subRoot.transform);
                underpassesParent = subRoot.transform;
            }
            else
            {
                ClearChildren(underpassesParent);
            }

            Material concreteMat = LoadOrCreateSolidMat("Assets/Materials/Mat_RailwayConcrete.mat", new Color(0.68f, 0.69f, 0.70f, 1.0f), 0.12f);
            Material portalMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITNavy.mat", new Color(0.12f, 0.18f, 0.32f, 1.0f), 0.15f);

            if (subwaysRoot?.underground_passages != null)
            {
                foreach (var p in subwaysRoot.underground_passages)
                {
                    if (p.waypoints == null || p.waypoints.Length < 2) continue;
                    SubwayMeshBuilder.CreateUndergroundPassage(p, underpassesParent, concreteMat, portalMat, roadsLayer);
                }
            }

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("[RoadMemoryTargetedUpdater] Built underground S1 (PRP to S/T Block) & S3 (SMV) subways with open terrain trenches, ramps, tunnel ceilings, lights, and signboards.");
        }

        [MenuItem("RoadMemory/Reconstruct Full OSM Road Network")]
        public static void ReconstructFullOsmRoadNetworkMenu()
        {
            RoadMasterRoot roadMaster = CampusJsonLoader.LoadRoadMaster();
            IntersectionsRoot intersectionsRoot = CampusJsonLoader.LoadIntersections();
            CampusMaterialSet mats = LoadOrCreateMaterials();
            int roadsLayer = ResolveLayer(CampusSceneBuilder.RoadsLayerName, 8);

            GameObject roadsParent = GameObject.Find("Roads") ?? new GameObject("Roads") { layer = roadsLayer };
            GameObject intersectionsParent = GameObject.Find("Intersections") ?? new GameObject("Intersections") { layer = roadsLayer };
            ClearChildren(roadsParent.transform);
            ClearChildren(intersectionsParent.transform);

            var nodeMaxHalfW = new System.Collections.Generic.Dictionary<string, float>();
            var nodePositions = new System.Collections.Generic.Dictionary<string, Vector3>();
            var nodeElevations = new System.Collections.Generic.Dictionary<string, float>();
            var nodeDegrees = new System.Collections.Generic.Dictionary<string, int>();
            var renderedSegments = new System.Collections.Generic.HashSet<string>();
            int builtRoads = 0;
            int skippedDupes = 0;

            if (roadMaster?.road_segments != null)
            {
                foreach (var seg in roadMaster.road_segments)
                {
                    if (seg == null || seg.waypoints == null || seg.waypoints.Length < 2) continue;
                    string a = seg.start_node_id ?? string.Empty;
                    string b = seg.end_node_id ?? string.Empty;
                    var midWp = seg.waypoints[seg.waypoints.Length / 2];
                    int lenKey = Mathf.RoundToInt(seg.length_m * 10f);
                    int mx = Mathf.RoundToInt(midWp.x_m);
                    int mz = Mathf.RoundToInt(midWp.z_m);

                    // Deduplicate ONLY true reverse duplicates with identical length & midpoint geometry
                    string geomKey = string.CompareOrdinal(a, b) <= 0
                        ? $"{a}|{b}|{seg.road_type}|{lenKey}|{mx}|{mz}"
                        : $"{b}|{a}|{seg.road_type}|{lenKey}|{mx}|{mz}";

                    if (!string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) && a != b && !renderedSegments.Add(geomKey))
                    {
                        skippedDupes++;
                        continue;
                    }

                    float halfW = RoadMeshBuilder.GetRoadWidth(seg) * 0.5f;
                    float elev = RoadMeshBuilder.GetRoadElevation(seg.road_category) + 0.001f;
                    var firstWp = seg.waypoints[0];
                    var lastWp = seg.waypoints[seg.waypoints.Length - 1];

                    if (!string.IsNullOrEmpty(a))
                    {
                        nodeMaxHalfW[a] = nodeMaxHalfW.TryGetValue(a, out float wa) ? Mathf.Max(wa, halfW) : halfW;
                        nodeElevations[a] = nodeElevations.TryGetValue(a, out float ea) ? Mathf.Max(ea, elev) : elev;
                        nodePositions[a] = new Vector3(firstWp.x_m, 0f, firstWp.z_m);
                        nodeDegrees[a] = nodeDegrees.TryGetValue(a, out int da) ? da + 1 : 1;
                    }
                    if (!string.IsNullOrEmpty(b))
                    {
                        nodeMaxHalfW[b] = nodeMaxHalfW.TryGetValue(b, out float wb) ? Mathf.Max(wb, halfW) : halfW;
                        nodeElevations[b] = nodeElevations.TryGetValue(b, out float eb) ? Mathf.Max(eb, elev) : elev;
                        nodePositions[b] = new Vector3(lastWp.x_m, 0f, lastWp.z_m);
                        nodeDegrees[b] = nodeDegrees.TryGetValue(b, out int db) ? db + 1 : 1;
                    }

                    Material rMat = seg.road_category == "main_road"
                        ? mats.mainRoadMat
                        : (seg.road_category == "pedestrian_path" ? mats.pedestrianPathMat : mats.internalRoadMat);

                    if (RoadMeshBuilder.CreateRoadObject(seg, roadsParent.transform, rMat, mats.kerbMat, roadsLayer) != null)
                    {
                        builtRoads++;
                    }
                }
            }

            // Build flush junction/bend caps at EVERY connected road node (all 881 nodes, not just degree>=3)
            int builtIntersections = 0;
            foreach (var kv in nodePositions)
            {
                string nodeId = kv.Key;
                int deg = nodeDegrees.TryGetValue(nodeId, out int d) ? d : 1;
                if (deg < 2) continue;

                float halfW = nodeMaxHalfW.TryGetValue(nodeId, out float mw) ? mw : 1.75f;
                float elev = nodeElevations.TryGetValue(nodeId, out float e) ? e : 0.043f;
                Material padMat = halfW >= 3.2f ? mats.mainRoadMat : (halfW <= 1.1f ? mats.pedestrianPathMat : mats.internalRoadMat);

                var inter = new IntersectionJson
                {
                    node_id = nodeId,
                    unity_x_m = kv.Value.x,
                    unity_z_m = kv.Value.z,
                    degree = deg
                };
                GameObject pad = RoadMeshBuilder.CreateIntersectionPad(inter, intersectionsParent.transform, padMat, roadsLayer, halfW + 0.15f);
                if (pad != null)
                {
                    Vector3 p = pad.transform.position;
                    pad.transform.position = new Vector3(p.x, elev - 0.051f, p.z);
                    builtIntersections++;
                }
            }

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log($"[RoadMemoryTargetedUpdater] Reconstructed {builtRoads} true OSM road segments (skipped {skippedDupes} exact reverse duplicates) and {builtIntersections} flush junction/bend caps.");
        }

        [MenuItem("RoadMemory/Build Railway Corridor, Bridge, RUB & Katpadi")]
        public static void BuildRailwayCorridorMenu()
        {
            SubwaysRoot subwaysRoot = CampusJsonLoader.LoadSubways();
            RoadMasterRoot roadMaster = CampusJsonLoader.LoadRoadMaster();
            CampusMaterialSet mats = LoadOrCreateMaterials();

            int subwaysLayer = ResolveLayer(CampusSceneBuilder.SubwaysLayerName, 12);
            int roadsLayer = ResolveLayer(CampusSceneBuilder.RoadsLayerName, 8);

            // Remove old flat surface railway tracks/passages from Subways group to avoid duplicate tracks
            GameObject oldSubways = GameObject.Find("Subways");
            if (oldSubways != null) Object.DestroyImmediate(oldSubways);

            Material concreteMat = LoadOrCreateSolidMat("Assets/Materials/Mat_RailwayConcrete.mat", new Color(0.68f, 0.69f, 0.70f, 1.0f), 0.12f);
            Material steelMat = LoadOrCreateMetallicMat("Assets/Materials/Mat_RailwaySteel.mat", new Color(0.32f, 0.34f, 0.38f, 1.0f), 0.78f, 0.62f);
            Material ballastMat = LoadOrCreateBallastMat("Assets/Materials/Mat_RailwayBallast.mat", new Color(0.46f, 0.44f, 0.41f, 1.0f), 0.05f);
            Material sleeperMat = LoadOrCreateSolidMat("Assets/Materials/Mat_RailwaySleeper.mat", new Color(0.56f, 0.55f, 0.52f, 1.0f), 0.10f);
            Material locoRedMat = LoadOrCreateSolidMat("Assets/Materials/Mat_IndianRailRed.mat", new Color(0.76f, 0.18f, 0.14f, 1.0f), 0.32f);
            Material coachBlueMat = LoadOrCreateSolidMat("Assets/Materials/Mat_IndianRailBlue.mat", new Color(0.14f, 0.32f, 0.64f, 1.0f), 0.30f);
            Material creamMat = LoadOrCreateWhiteMarbleMat("Assets/Materials/Mat_VITWhiteMarble.mat", new Color(0.92f, 0.92f, 0.91f, 1.0f), 0.28f);
            Material glassMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITBoothGlass.mat", new Color(0.16f, 0.24f, 0.30f, 1.0f), 0.55f);
            Material yellowSignMat = LoadOrCreateSolidMat("Assets/Materials/Mat_IndianRailYellow.mat", new Color(0.96f, 0.76f, 0.12f, 1.0f), 0.20f);
            Material exteriorPadMat = LoadOrCreateSolidMat("Assets/Materials/Mat_ExteriorGround.mat", new Color(0.48f, 0.45f, 0.39f, 1.0f), 0.05f);

            RailwayCorridorBuilder.BuildCompleteRailwaySystem(
                subwaysRoot,
                roadMaster,
                concreteMat,
                steelMat,
                ballastMat,
                sleeperMat,
                locoRedMat,
                coachBlueMat,
                creamMat,
                glassMat,
                yellowSignMat,
                exteriorPadMat,
                subwaysLayer,
                roadsLayer
            );

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("[RoadMemoryTargetedUpdater] Built elevated Railway Corridor, Bridge, RUBs, Animated Indian Passenger Train, and Katpadi Junction Station.");
        }

        [MenuItem("RoadMemory/Apply Main Gate, Gate 1A & Boundary Walls")]
        public static void ApplyEntranceAndBoundaryMenu()
        {
            RecreateRealMainEntranceMenu();
        }

        [MenuItem("RoadMemory/Fix Main Gate Entry & Exit Roads")]
        public static void FixMainGateEntryExitRoadsMenu()
        {
            RoadMasterRoot roadMaster = CampusJsonLoader.LoadRoadMaster();
            CampusMaterialSet mats = LoadOrCreateMaterials();
            int roadsLayer = ResolveLayer(CampusSceneBuilder.RoadsLayerName, 8);

            GameObject roadsParent = GameObject.Find("Roads");
            GameObject intersectionsParent = GameObject.Find("Intersections");
            Material whiteLineMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITBarrierWhite.mat", new Color(0.94f, 0.94f, 0.92f, 1.0f), 0.25f);
            if (roadsParent != null)
            {
                MainEntranceBuilder.BuildMainGateEntryExitRoads(
                    roadsParent.transform,
                    intersectionsParent != null ? intersectionsParent.transform : null,
                    roadMaster,
                    mats.mainRoadMat != null ? mats.mainRoadMat : mats.internalRoadMat,
                    mats.kerbMat,
                    whiteLineMat,
                    roadsLayer
                );
            }

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("[RoadMemoryTargetedUpdater] Updated ONLY Main Gate Entry/Exit road connections & junction aprons.");
        }

        [MenuItem("RoadMemory/Recreate Real VIT Main Entrance")]
        public static void RecreateRealMainEntranceMenu()
        {
            RoadMasterRoot roadMaster = CampusJsonLoader.LoadRoadMaster();
            OpenGroundsRoot openGroundsRoot = CampusJsonLoader.LoadOpenGrounds();
            InfrastructureRoot infraRoot = CampusJsonLoader.LoadInfrastructure();
            CampusBoundaryRoot boundaryRoot = CampusJsonLoader.LoadCampusBoundary();
            CampusMaterialSet mats = LoadOrCreateMaterials();
            int buildingsLayer = ResolveLayer(CampusSceneBuilder.BuildingsLayerName, 9);
            int groundLayer = ResolveLayer(CampusSceneBuilder.GroundLayerName, 11);

            GameObject stray = GameObject.Find("BLDG_1555145366");
            if (stray != null) Object.DestroyImmediate(stray);

            GameObject gatesParent = GameObject.Find("Gates") ?? new GameObject("Gates") { layer = buildingsLayer };
            ClearChildren(gatesParent.transform);

            BuildAllGatesWithAuthenticMainEntrance(gatesParent.transform, openGroundsRoot, infraRoot, roadMaster, mats, buildingsLayer);

            Material wallConcreteMat = LoadOrCreateWhiteMarbleMat("Assets/Materials/Mat_VITWhiteMarble.mat", new Color(0.92f, 0.92f, 0.91f, 1.0f), 0.28f);
            Material wallTrimMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITGranite.mat", new Color(0.28f, 0.29f, 0.31f, 1.0f), 0.18f);
            Material exteriorGroundMat = LoadOrCreateSolidMat("Assets/Materials/Mat_ExteriorGround.mat", new Color(0.48f, 0.45f, 0.39f, 1.0f), 0.05f);
            Material interiorGrassMat = mats.groundMat != null ? mats.groundMat : mats.greenSpaceMat;

            MainEntranceBuilder.BuildCampusBoundaryWallsAndTerrain(
                boundaryRoot,
                wallConcreteMat,
                wallTrimMat,
                interiorGrassMat,
                exteriorGroundMat,
                buildingsLayer,
                groundLayer
            );

            ConfigureNaturalDaylight();

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log($"[RoadMemoryTargetedUpdater] Applied enlarged Main Gate, Gate 1A, Entry/Exit roads, and {boundaryRoot?.wall_segment_count ?? 0} verified boundary wall segments.");
        }

        [MenuItem("RoadMemory/Remove Ruby Building & Label as Ruby")]
        public static void ConvertRubyToOpenGroundMenu()
        {
            OpenGroundsRoot openGroundsRoot = CampusJsonLoader.LoadOpenGrounds();
            CampusMaterialSet mats = LoadOrCreateMaterials();
            int greensLayer = ResolveLayer(CampusSceneBuilder.GreenSpacesLayerName, 10);

            // Remove the extruded BLDG_1558831284 building from the scene
            foreach (BuildingData bd in Object.FindObjectsByType<BuildingData>(FindObjectsSortMode.None))
            {
                if (bd.buildingId == "BLDG_1558831284")
                {
                    Object.DestroyImmediate(bd.gameObject);
                }
            }
            GameObject strayRuby = GameObject.Find("BLDG_1558831284");
            if (strayRuby != null) Object.DestroyImmediate(strayRuby);

            GameObject greenSpacesParent = GameObject.Find("GreenSpaces") ?? new GameObject("GreenSpaces") { layer = greensLayer };
            Transform openGroundsTf = greenSpacesParent.transform.Find("OpenGrounds");
            GameObject openGroundsGroup = openGroundsTf != null
                ? openGroundsTf.gameObject
                : new GameObject("OpenGrounds") { layer = greensLayer };
            openGroundsGroup.transform.SetParent(greenSpacesParent.transform, false);

            // Remove any previous Ruby open-ground object so re-running never duplicates
            for (int i = openGroundsGroup.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = openGroundsGroup.transform.GetChild(i);
                if (child.name == "BLDG_1558831284" || child.name == "Ruby")
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            Material barrenMat = LoadOrCreateBarrenLandMat();

            if (openGroundsRoot?.open_grounds != null)
            {
                foreach (var og in openGroundsRoot.open_grounds)
                {
                    if (og.infra_id != "BLDG_1558831284") continue;
                    GameObject ogGo = GreenSpaceMeshBuilder.CreateGreenSpaceObject(
                        og,
                        openGroundsGroup.transform,
                        barrenMat,
                        greensLayer
                    );
                    if (ogGo != null)
                    {
                        var mr = ogGo.GetComponent<MeshRenderer>();
                        Bounds b = mr != null ? mr.bounds : new Bounds(new Vector3(989.7f, 0f, 148.2f), new Vector3(110f, 0.1f, 154f));
                        SignboardBuilder.CreateSignboardHierarchy(
                            ogGo.transform,
                            og.infra_id,
                            "<b><size=150%>Ruby</size></b>",
                            BuildingArchitecturalStyle.Academic_Modern,
                            new Vector3(b.center.x, 3.2f, b.center.z),
                            0.05f,
                            24.0f,
                            6.0f,
                            mats.signboardMat,
                            greensLayer,
                            Color.white,
                            -25f
                        );
                    }
                }
            }

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("[RoadMemoryTargetedUpdater] Removed extruded Ruby building (BLDG_1558831284) and labeled area as RUBY.");
        }

        [MenuItem("RoadMemory/Apply Gates, Foodies & Default Camera")]
        public static void ApplyTargetedUpdates()
        {
            RoadMasterRoot roadMaster = CampusJsonLoader.LoadRoadMaster();
            OpenGroundsRoot openGroundsRoot = CampusJsonLoader.LoadOpenGrounds();
            InfrastructureRoot infraRoot = CampusJsonLoader.LoadInfrastructure();
            CampusMaterialSet mats = LoadOrCreateMaterials();

            int buildingsLayer = ResolveLayer(CampusSceneBuilder.BuildingsLayerName, 9);
            int greensLayer = ResolveLayer(CampusSceneBuilder.GreenSpacesLayerName, 10);

            // Ensure old building/gate objects for Foodys, Main Gate, and 3A Gate are not duplicated under Buildings
            string[] movedIds = { "BLDG_93175238", "BLDG_1555145366", "BLDG_1530184785" };
            foreach (string id in movedIds)
            {
                GameObject stray = GameObject.Find(id);
                if (stray != null)
                {
                    Object.DestroyImmediate(stray);
                }
            }

            // 1. Update ONLY Campus Gates
            GameObject gatesParent = GameObject.Find("Gates");
            if (gatesParent == null)
            {
                gatesParent = new GameObject("Gates") { layer = buildingsLayer };
            }
            ClearChildren(gatesParent.transform);

            BuildAllGatesWithAuthenticMainEntrance(gatesParent.transform, openGroundsRoot, infraRoot, roadMaster, mats, buildingsLayer);

            // 2. Update ONLY Foodies Open Ground
            GameObject greenSpacesParent = GameObject.Find("GreenSpaces");
            if (greenSpacesParent == null)
            {
                greenSpacesParent = new GameObject("GreenSpaces") { layer = greensLayer };
            }
            Transform openGroundsTf = greenSpacesParent.transform.Find("OpenGrounds");
            GameObject openGroundsGroup = openGroundsTf != null
                ? openGroundsTf.gameObject
                : new GameObject("OpenGrounds") { layer = greensLayer };
            openGroundsGroup.transform.SetParent(greenSpacesParent.transform, false);
            ClearChildren(openGroundsGroup.transform);

            if (openGroundsRoot?.open_grounds != null)
            {
                foreach (var og in openGroundsRoot.open_grounds)
                {
                    GreenSpaceMeshBuilder.CreateGreenSpaceObject(
                        og,
                        openGroundsGroup.transform,
                        mats.pedestrianPathMat,
                        greensLayer
                    );
                    InfrastructureBuilder.BuildFoodiesPerimeterAndSign(
                        og,
                        openGroundsGroup.transform,
                        mats.buildingTrimMat,
                        mats.signboardMat,
                        greensLayer
                    );
                }
            }

            // 3. Fix & Save Default Campus Overview Camera (Game + SceneView)
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.nearClipPlane = 0.4f;
                cam.farClipPlane = 6000f;
                cam.fieldOfView = 60f;
                cam.transform.position = DefaultAerialPos;
                cam.transform.eulerAngles = DefaultAerialEuler;

                var controller = cam.GetComponent<CampusCameraController>();
                if (controller != null)
                {
                    controller.activeMode = CampusCameraMode.Aerial;
                    controller.defaultAerialPosition = DefaultAerialPos;
                    controller.defaultAerialEuler = DefaultAerialEuler;
                    EditorUtility.SetDirty(controller);
                }
                EditorUtility.SetDirty(cam.gameObject);
            }

            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.LookAt(
                    CampusLookTarget,
                    Quaternion.Euler(DefaultAerialEuler),
                    980f,
                    false
                );
                SceneView.lastActiveSceneView.Repaint();
            }

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            Debug.Log("[RoadMemoryTargetedUpdater] Applied Gates, Foodies Open Ground, and Default Campus View, and saved scene.");
        }

        public static void ApplyBatchMode()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/VIT_Vellore_Campus.unity", OpenSceneMode.Single);
            ApplyTargetedUpdates();
        }

        public static void ApplyAndCaptureBatchMode()
        {
            ApplyBatchMode();

            string outDir = @"C:\Users\rashm\.gemini\antigravity\brain\23368bf0-7f38-4b74-97c6-934071fea3f8";
            Camera cam = Camera.main;
            if (cam == null) return;

            // 1. Default Campus Overview
            RenderCameraToPng(cam, DefaultAerialPos, DefaultAerialEuler, $"{outDir}\\verify_campus_overview.png", 1440, 900);

            // 2. Main Gate close-up
            RenderCameraToPng(cam, new Vector3(-25.12f, 11.5f, -184f), new Vector3(14f, 0f, 0f), $"{outDir}\\verify_main_gate.png", 1280, 720);

            // 3. Foodies Open Ground close-up
            RenderCameraToPng(cam, new Vector3(264f, 22f, -54f), new Vector3(32f, 180f, 0f), $"{outDir}\\verify_foodies.png", 1280, 720);

            // Restore default aerial camera
            cam.transform.position = DefaultAerialPos;
            cam.transform.eulerAngles = DefaultAerialEuler;
            EditorUtility.SetDirty(cam.gameObject);
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }

        private static void RenderCameraToPng(Camera cam, Vector3 pos, Vector3 euler, string filePath, int width, int height)
        {
            cam.transform.position = pos;
            cam.transform.eulerAngles = euler;

            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prev = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;

            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            cam.targetTexture = prev;
            RenderTexture.active = prevActive;
            Object.DestroyImmediate(rt);

            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            System.IO.File.WriteAllBytes(filePath, png);
            Debug.Log($"[RoadMemoryTargetedUpdater] Captured screenshot: {filePath}");
        }

        private static void BuildAllGatesWithAuthenticMainEntrance(
            Transform gatesParent,
            OpenGroundsRoot openGroundsRoot,
            InfrastructureRoot infraRoot,
            RoadMasterRoot roadMaster,
            CampusMaterialSet mats,
            int buildingsLayer
        )
        {
            Material whiteMarbleMat = LoadOrCreateWhiteMarbleMat("Assets/Materials/Mat_VITWhiteMarble.mat", new Color(0.92f, 0.92f, 0.91f, 1.0f), 0.28f);
            Material darkStoneMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITGranite.mat", new Color(0.28f, 0.29f, 0.31f, 1.0f), 0.18f);
            Material bronzeTrimMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITBronzeTrim.mat", new Color(0.55f, 0.35f, 0.16f, 1.0f), 0.15f);
            Material terracottaMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITTerracotta.mat", new Color(0.62f, 0.28f, 0.15f, 1.0f), 0.10f);
            Material navyMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITNavy.mat", new Color(0.12f, 0.18f, 0.32f, 1.0f), 0.15f);
            Material glassMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITBoothGlass.mat", new Color(0.16f, 0.24f, 0.30f, 1.0f), 0.55f);
            Material barrierRedMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITBarrierRed.mat", new Color(0.82f, 0.14f, 0.14f, 1.0f), 0.35f);
            Material barrierWhiteMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITBarrierWhite.mat", new Color(0.92f, 0.92f, 0.90f, 1.0f), 0.35f);
            Material barrierBodyMat = LoadOrCreateSolidMat("Assets/Materials/Mat_VITBarrierBody.mat", new Color(0.88f, 0.62f, 0.12f, 1.0f), 0.35f);
            Material foliageMat = mats.treeLeafMat != null
                ? mats.treeLeafMat
                : LoadOrCreateSolidMat("Assets/Materials/Mat_VITEntranceHedge.mat", new Color(0.16f, 0.40f, 0.16f, 1.0f), 0.06f);

            GateStructureJson mainGateData = null;
            if (openGroundsRoot?.gate_structures != null)
            {
                foreach (var gs in openGroundsRoot.gate_structures)
                {
                    if (gs.building_id == "BLDG_1555145366")
                    {
                        mainGateData = gs;
                        break;
                    }
                }
            }

            MainEntranceBuilder.BuildAuthenticMainEntrance(
                gatesParent,
                mainGateData,
                roadMaster,
                whiteMarbleMat,
                darkStoneMat,
                bronzeTrimMat,
                terracottaMat,
                glassMat,
                foliageMat,
                buildingsLayer,
                barrierRedMat,
                barrierWhiteMat,
                barrierBodyMat
            );

            MainEntranceBuilder.BuildGate1A(
                gatesParent,
                roadMaster,
                whiteMarbleMat,
                darkStoneMat,
                bronzeTrimMat,
                glassMat,
                barrierRedMat,
                barrierWhiteMat,
                barrierBodyMat,
                buildingsLayer
            );

            MainEntranceBuilder.BuildGdnCommemorativePillar(
                gatesParent,
                whiteMarbleMat,
                darkStoneMat,
                bronzeTrimMat,
                navyMat,
                buildingsLayer
            );

            if (openGroundsRoot?.gate_structures != null)
            {
                InfrastructureBuilder.BuildGateStructures(
                    openGroundsRoot.gate_structures,
                    roadMaster,
                    gatesParent,
                    mats.gateMat,
                    mats.buildingTrimMat,
                    mats.signboardMat,
                    buildingsLayer
                );
            }
            if (infraRoot?.streetlights_safety != null)
            {
                InfrastructureBuilder.BuildGates(
                    infraRoot.streetlights_safety,
                    roadMaster,
                    openGroundsRoot?.gate_structures,
                    gatesParent,
                    mats.gateMat,
                    mats.buildingTrimMat,
                    mats.signboardMat,
                    buildingsLayer
                );
            }
        }

        private static void ConfigureNaturalDaylight()
        {
            Light sun = null;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional)
                {
                    sun = l;
                    break;
                }
            }
            if (sun != null)
            {
                sun.color = new Color(1.0f, 0.98f, 0.95f);
                sun.intensity = 1.05f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.65f;
                sun.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
                EditorUtility.SetDirty(sun);
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.78f, 0.90f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.60f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.34f, 0.32f);
        }

        private static Material LoadOrCreateTransparentMat(string assetPath, Color color)
        {
            Material mat = LoadOrCreateSolidMat(assetPath, color, 0.05f);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Material LoadOrCreateMetallicMat(string assetPath, Color color, float metallic, float smoothness)
        {
            Material mat = LoadOrCreateSolidMat(assetPath, color, smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Material LoadOrCreateBallastMat(string assetPath, Color tint, float smoothness)
        {
            const string texDir = "Assets/Textures";
            const string texPath = "Assets/Textures/Tex_RailwayBallast.png";
            if (!AssetDatabase.IsValidFolder(texDir)) AssetDatabase.CreateFolder("Assets", "Textures");

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                const int size = 128;
                tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
                var pixels = new Color[size * size];
                var rng = new System.Random(42);
                for (int i = 0; i < pixels.Length; i++)
                {
                    float g = 0.65f + (float)rng.NextDouble() * 0.35f;
                    pixels[i] = new Color(g, g * 0.98f, g * 0.95f, 1f);
                }
                tex.SetPixels(pixels);
                tex.Apply();
                System.IO.File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            }
            if (tex != null) tex.wrapMode = TextureWrapMode.Repeat;

            Material mat = LoadOrCreateSolidMat(assetPath, tint, smoothness);
            if (tex != null)
            {
                mat.mainTexture = tex;
                mat.mainTextureScale = new Vector2(4f, 4f);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssets();
            }
            return mat;
        }

        private static Material LoadOrCreateWhiteMarbleMat(string assetPath, Color tint, float smoothness)
        {
            const string texDir = "Assets/Textures";
            const string texPath = "Assets/Textures/Tex_VITWhiteMarble.png";
            if (!AssetDatabase.IsValidFolder(texDir)) AssetDatabase.CreateFolder("Assets", "Textures");

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                const int size = 128;
                tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    int row = y / 32;
                    bool isHorizJoint = (y % 32) == 0;
                    int xOffset = (row % 2 == 1) ? 32 : 0;
                    for (int x = 0; x < size; x++)
                    {
                        bool isVertJoint = ((x + xOffset) % 64) == 0;
                        float vein = Mathf.Sin((x * 0.14f + y * 0.09f)) * Mathf.Cos((y * 0.12f - x * 0.05f));
                        float marbleTone = (vein > 0.55f) ? -0.08f : (vein < -0.60f ? -0.04f : 0f);
                        float v = (isHorizJoint || isVertJoint) ? 0.84f : Mathf.Clamp01(0.96f + marbleTone);
                        pixels[y * size + x] = new Color(v, v, v * 0.99f, 1f);
                    }
                }
                tex.SetPixels(pixels);
                tex.Apply();
                System.IO.File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            }
            if (tex != null) tex.wrapMode = TextureWrapMode.Repeat;

            Material mat = LoadOrCreateSolidMat(assetPath, tint, smoothness);
            if (tex != null)
            {
                mat.mainTexture = tex;
                mat.mainTextureScale = new Vector2(2f, 2f);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssets();
            }
            return mat;
        }

        private static Material LoadOrCreateStoneAshlarMat(string assetPath, Color tint, float smoothness)
        {
            const string texDir = "Assets/Textures";
            const string texPath = "Assets/Textures/Tex_VITStoneAshlar.png";
            if (!AssetDatabase.IsValidFolder(texDir)) AssetDatabase.CreateFolder("Assets", "Textures");

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                const int size = 128;
                tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    int row = y / 32;
                    bool isHorizJoint = (y % 32) == 0;
                    int xOffset = (row % 2 == 1) ? 32 : 0;
                    for (int x = 0; x < size; x++)
                    {
                        bool isVertJoint = ((x + xOffset) % 64) == 0;
                        float blockTone = (((row * 3 + ((x + xOffset) / 64)) % 4) - 1.5f) * 0.025f;
                        float v = (isHorizJoint || isVertJoint) ? 0.78f : (0.94f + blockTone);
                        pixels[y * size + x] = new Color(v, v * 0.98f, v * 0.94f, 1f);
                    }
                }
                tex.SetPixels(pixels);
                tex.Apply();
                System.IO.File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            }
            if (tex != null) tex.wrapMode = TextureWrapMode.Repeat;

            Material mat = LoadOrCreateSolidMat(assetPath, tint, smoothness);
            if (tex != null)
            {
                mat.mainTexture = tex;
                mat.mainTextureScale = new Vector2(2f, 2f);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssets();
            }
            return mat;
        }

        private static Material LoadOrCreateSolidMat(string assetPath, Color color, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            mat.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }
        }

        private static int ResolveLayer(string name, int fallback)
        {
            int idx = LayerMask.NameToLayer(name);
            return idx >= 0 ? idx : fallback;
        }

        private static CampusMaterialSet LoadOrCreateMaterials()
        {
            CampusMaterialSet d = CampusSceneBuilder.CreateDefaultMaterials();
            d.groundMat = LoadMatOrFallback(d.groundMat);
            d.mainRoadMat = LoadMatOrFallback(d.mainRoadMat);
            d.internalRoadMat = LoadMatOrFallback(d.internalRoadMat);
            d.kerbMat = LoadMatOrFallback(d.kerbMat);
            d.greenSpaceMat = LoadMatOrFallback(d.greenSpaceMat);
            d.pedestrianPathMat = LoadMatOrFallback(d.pedestrianPathMat);
            d.buildingTrimMat = LoadMatOrFallback(d.buildingTrimMat);
            d.gateMat = LoadMatOrFallback(d.gateMat);
            d.signboardMat = LoadMatOrFallback(d.signboardMat);
            d.treeLeafMat = LoadMatOrFallback(d.treeLeafMat);
            return d;
        }

        private static Material LoadOrCreateBarrenLandMat()
        {
            const string path = "Assets/Materials/Mat_RubyBarrenLand.mat";
            Color barrenColor = new Color(0.58f, 0.50f, 0.38f, 1.0f);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader) { color = barrenColor };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", barrenColor);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
                AssetDatabase.CreateAsset(mat, path);
                AssetDatabase.SaveAssets();
            }
            return mat;
        }

        private static Material LoadMatOrFallback(Material fallback)
        {
            if (fallback == null) return null;
            string path = $"{MaterialsDir}/{fallback.name}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            return existing != null ? existing : fallback;
        }
    }
}
