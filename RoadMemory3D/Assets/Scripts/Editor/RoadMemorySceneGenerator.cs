using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadMemory.EditorTools
{
    /// <summary>
    /// Automates Unity layer setup, material/prefab persistence, VIT Vellore scene generation, and verification screenshots.
    /// </summary>
    public static class RoadMemorySceneGenerator
    {
        private const string MaterialsDir = "Assets/Materials";
        private const string TexturesDir = "Assets/Textures";
        private const string PrefabsDir = "Assets/Prefabs";
        private const string ScenePath = "Assets/Scenes/VIT_Vellore_Campus.unity";

        [MenuItem("RoadMemory/Build VIT Vellore Campus Scene")]
        public static void BuildCampusSceneMenu()
        {
            BuildAndSaveCampusScene();
        }

        [MenuItem("RoadMemory/Clean Missing Scripts in Current Scene")]
        public static void CleanMissingScriptsMenu()
        {
            int removed = 0;
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            }
            var cam = Camera.main;
            if (cam != null && cam.GetComponent<CameraTools.CampusCameraController>() == null)
            {
                cam.gameObject.AddComponent<CameraTools.CampusCameraController>();
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[RoadMemorySceneGenerator] Removed {removed} missing script references and verified CampusCameraController.");
        }

        [MenuItem("RoadMemory/Validate Building Triangulation (C# Earcut)")]
        public static void ValidateBuildingTriangulationMenu()
        {
            var buildingsRoot = Import.CampusJsonLoader.LoadBuildings();
            int total = 0, passed = 0, failed = 0, withHoles = 0;
            foreach (var b in buildingsRoot.buildings)
            {
                total++;
                var rawOuter = new System.Collections.Generic.List<Vector2>();
                foreach (var p in b.footprint) rawOuter.Add(new Vector2(p.x_m, p.z_m));
                var outerCCW = Geometry.PolygonTriangulator.CleanRing(rawOuter, true);

                var holesCW = new System.Collections.Generic.List<System.Collections.Generic.List<Vector2>>();
                if (b.holes != null)
                {
                    foreach (var h in b.holes)
                    {
                        if (h?.points == null) continue;
                        var rh = new System.Collections.Generic.List<Vector2>();
                        foreach (var hp in h.points) rh.Add(new Vector2(hp.x_m, hp.z_m));
                        var ch = Geometry.PolygonTriangulator.CleanRing(rh, false);
                        if (ch.Count >= 3) holesCW.Add(ch);
                    }
                }
                if (holesCW.Count > 0) withHoles++;

                if (Geometry.PolygonTriangulator.TriangulateWithHoles(outerCCW, holesCW, out _, out int[] tris, out string reason) && tris.Length >= 3)
                {
                    passed++;
                }
                else
                {
                    failed++;
                    Debug.LogError($"[Triangulation FAIL] {b.building_id} ({b.name}) outer={outerCCW.Count}, holes={holesCW.Count}: {reason}");
                }
            }
            Debug.Log($"[RoadMemory Triangulation Report] Total={total}, Passed={passed}, Failed={failed}, WithHoles={withHoles}");
        }

        public static void BuildCampusSceneBatchMode()
        {
            BuildAndSaveCampusScene();
        }

        public static void BuildAndSaveCampusScene()
        {
            EnsureNamedLayers(new[]
            {
                (8, CampusSceneBuilder.RoadsLayerName),
                (9, CampusSceneBuilder.BuildingsLayerName),
                (10, CampusSceneBuilder.GreenSpacesLayerName),
                (11, CampusSceneBuilder.GroundLayerName),
                (12, CampusSceneBuilder.SubwaysLayerName),
            });

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CampusMaterialSet mats = CreateOrLoadMaterialAssets();
            GameObject treePrefab = CreateOrLoadTreePrefab(mats);

            CampusBuildStats stats = CampusSceneBuilder.BuildCampus(mats, treePrefab);

            string sceneDir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(sceneDir) && !Directory.Exists(sceneDir))
            {
                Directory.CreateDirectory(sceneDir);
            }

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!saved)
            {
                throw new IOException($"Failed to save Unity scene to {ScenePath}");
            }

            Debug.Log(
                $"[RoadMemorySceneGenerator] Saved '{ScenePath}': " +
                $"{stats.roadsCreated} roads, {stats.intersectionsCreated} intersections, " +
                $"{stats.buildingsCreated} buildings ({stats.buildingsFailed} failed), " +
                $"{stats.greenSpacesCreated} green spaces, {stats.treesCreated} trees."
            );
        }

        private static GameObject CreateOrLoadTreePrefab(CampusMaterialSet mats)
        {
            if (!AssetDatabase.IsValidFolder(PrefabsDir))
            {
                AssetDatabase.CreateFolder("Assets", "Prefabs");
            }
            string prefabPath = $"{PrefabsDir}/StylizedTree.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null) return existing;

            GameObject temp = Builders.InfrastructureBuilder.CreateTreePrefabTemplate(
                mats.treeTrunkMat, mats.treeLeafMat, LayerMask.NameToLayer(CampusSceneBuilder.GreenSpacesLayerName)
            );
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
            Object.DestroyImmediate(temp);
            return saved;
        }

        private static CampusMaterialSet CreateOrLoadMaterialAssets()
        {
            if (!AssetDatabase.IsValidFolder(MaterialsDir)) AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(TexturesDir)) AssetDatabase.CreateFolder("Assets", "Textures");

            CampusMaterialSet d = CampusSceneBuilder.CreateDefaultMaterials();
            d.groundMat = PersistMaterial(d.groundMat);
            d.mainRoadMat = PersistMaterial(d.mainRoadMat);
            d.internalRoadMat = PersistMaterial(d.internalRoadMat);
            d.pedestrianPathMat = PersistMaterial(d.pedestrianPathMat);
            d.kerbMat = PersistMaterial(d.kerbMat);
            d.prpHexMat = PersistMaterial(d.prpHexMat);
            d.ttCurtainWallMat = PersistMaterial(d.ttCurtainWallMat);
            d.sjtRibbonMat = PersistMaterial(d.sjtRibbonMat);
            d.mainHeritageMat = PersistMaterial(d.mainHeritageMat);
            d.gdnWorkshopMat = PersistMaterial(d.gdnWorkshopMat);
            d.smvHexagonMat = PersistMaterial(d.smvHexagonMat);
            d.academicFacadeMat = PersistMaterial(d.academicFacadeMat);
            d.libraryMat = PersistMaterial(d.libraryMat);
            d.auditoriumMat = PersistMaterial(d.auditoriumMat);
            d.sportsHallMat = PersistMaterial(d.sportsHallMat);
            d.hostelTowerMat = PersistMaterial(d.hostelTowerMat);
            d.hostelFacadeMat = PersistMaterial(d.hostelFacadeMat);
            d.cafeteriaMat = PersistMaterial(d.cafeteriaMat);
            d.amenityFacadeMat = PersistMaterial(d.amenityFacadeMat);
            d.unidentifiedFacadeMat = PersistMaterial(d.unidentifiedFacadeMat);
            d.buildingTrimMat = PersistMaterial(d.buildingTrimMat);
            d.buildingRoofMat = PersistMaterial(d.buildingRoofMat);
            d.greenSpaceMat = PersistMaterial(d.greenSpaceMat);
            d.treeTrunkMat = PersistMaterial(d.treeTrunkMat);
            d.treeLeafMat = PersistMaterial(d.treeLeafMat);
            d.waterMat = PersistMaterial(d.waterMat);
            d.parkingMat = PersistMaterial(d.parkingMat);
            d.gateMat = PersistMaterial(d.gateMat);
            d.speedBreakerMat = PersistMaterial(d.speedBreakerMat);
            d.crosswalkMat = PersistMaterial(d.crosswalkMat);
            d.busShelterMat = PersistMaterial(d.busShelterMat);
            d.subwayConcreteMat = PersistMaterial(d.subwayConcreteMat);
            d.subwayPortalMat = PersistMaterial(d.subwayPortalMat);
            d.railwayMat = PersistMaterial(d.railwayMat);
            d.signboardMat = PersistMaterial(d.signboardMat);
            d.sportsCourtMat = PersistMaterial(d.sportsCourtMat);
            d.lampGlowMat = PersistMaterial(d.lampGlowMat);
            return d;
        }

        private static Material PersistMaterial(Material mat)
        {
            if (mat.mainTexture is Texture2D tex)
            {
                string texAssetPath = $"{TexturesDir}/{tex.name}.asset";
                Texture2D existingTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texAssetPath);
                if (existingTex == null)
                {
                    AssetDatabase.CreateAsset(tex, texAssetPath);
                    existingTex = tex;
                }
                mat.mainTexture = existingTex;
            }

            string assetPath = $"{MaterialsDir}/{mat.name}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                existing.color = mat.color;
                existing.mainTexture = mat.mainTexture;
                existing.mainTextureScale = mat.mainTextureScale;
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mat, assetPath);
            return mat;
        }

        private static void EnsureNamedLayers((int index, string name)[] requiredLayers)
        {
            Object[] tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagManagerAssets == null || tagManagerAssets.Length == 0) return;

            var tagManager = new SerializedObject(tagManagerAssets[0]);
            SerializedProperty layersProp = tagManager.FindProperty("layers");
            if (layersProp == null) return;

            foreach (var (index, layerName) in requiredLayers)
            {
                if (index < layersProp.arraySize)
                {
                    SerializedProperty sp = layersProp.GetArrayElementAtIndex(index);
                    if (string.IsNullOrEmpty(sp.stringValue)) sp.stringValue = layerName;
                }
            }
            tagManager.ApplyModifiedProperties();
        }
    }
}
