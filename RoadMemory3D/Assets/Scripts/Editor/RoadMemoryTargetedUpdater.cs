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

        [MenuItem("RoadMemory/Recreate Real VIT Main Entrance")]
        public static void RecreateRealMainEntranceMenu()
        {
            RoadMasterRoot roadMaster = CampusJsonLoader.LoadRoadMaster();
            OpenGroundsRoot openGroundsRoot = CampusJsonLoader.LoadOpenGrounds();
            InfrastructureRoot infraRoot = CampusJsonLoader.LoadInfrastructure();
            CampusMaterialSet mats = LoadOrCreateMaterials();
            int buildingsLayer = ResolveLayer(CampusSceneBuilder.BuildingsLayerName, 9);

            GameObject stray = GameObject.Find("BLDG_1555145366");
            if (stray != null) Object.DestroyImmediate(stray);

            GameObject gatesParent = GameObject.Find("Gates") ?? new GameObject("Gates") { layer = buildingsLayer };
            ClearChildren(gatesParent.transform);

            BuildAllGatesWithAuthenticMainEntrance(gatesParent.transform, openGroundsRoot, infraRoot, roadMaster, mats, buildingsLayer);
            ConfigureNaturalDaylight();

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("[RoadMemoryTargetedUpdater] Recreated authentic VIT Vellore Main Entrance, Main Gate Portal, and GDN 40-Year Commemorative Pillar.");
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
