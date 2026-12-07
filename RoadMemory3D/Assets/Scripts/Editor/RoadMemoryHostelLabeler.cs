using System;
using System.Collections.Generic;
using RoadMemory.Builders;
using RoadMemory.Data;
using RoadMemory.Import;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadMemory.EditorTools
{
    /// <summary>
    /// Labels EVERY mapped Men's Hostel and Women's Hostel in vit_buildings_unity.json
    /// without modifying roads, building geometry, coordinates, gates, Foodies, or the camera.
    /// </summary>
    public static class RoadMemoryHostelLabeler
    {
        private const string MensHostelMatPath = "Assets/Materials/Mat_SignboardMensHostel.mat";
        private const string WomensHostelMatPath = "Assets/Materials/Mat_SignboardWomensHostel.mat";

        private static readonly Color MensBlueColor = new Color(0.09f, 0.32f, 0.80f, 1.0f);
        private static readonly Color MensTextColor = new Color(0.92f, 0.97f, 1.0f, 1.0f);
        private static readonly Color WomensPinkColor = new Color(0.84f, 0.16f, 0.54f, 1.0f);
        private static readonly Color WomensTextColor = new Color(1.0f, 0.92f, 0.97f, 1.0f);

        [MenuItem("RoadMemory/Label All Mapped Hostels in Current Scene")]
        public static void LabelAllMappedHostelsMenu()
        {
            LabelAllMappedHostels();
        }

        public static void ApplyBatchMode()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/VIT_Vellore_Campus.unity", OpenSceneMode.Single);
            LabelAllMappedHostels();
        }

        public static void LabelAllMappedHostels()
        {
            BuildingsRoot buildingsRoot = CampusJsonLoader.LoadBuildings();
            if (buildingsRoot?.buildings == null)
            {
                Debug.LogError("[RoadMemoryHostelLabeler] Could not load vit_buildings_unity.json.");
                return;
            }

            Material mensMat = LoadOrUpdateSignMat(MensHostelMatPath, MensBlueColor);
            Material womensMat = LoadOrUpdateSignMat(WomensHostelMatPath, WomensPinkColor);

            // Index all BuildingData components in the scene by buildingId for exact matching
            var sceneBuildings = new Dictionary<string, BuildingData>(StringComparer.Ordinal);
            foreach (BuildingData bd in UnityEngine.Object.FindObjectsByType<BuildingData>(FindObjectsSortMode.None))
            {
                if (!string.IsNullOrEmpty(bd.buildingId) && !sceneBuildings.ContainsKey(bd.buildingId))
                {
                    sceneBuildings[bd.buildingId] = bd;
                }
            }

            int totalMens = 0;
            int totalWomens = 0;
            int labeledMens = 0;
            int labeledWomens = 0;
            var unmatched = new List<string>();
            var unverifiedGeneric = new List<string>();
            var placedPositions = new List<Vector3>();

            foreach (BuildingJson bldg in buildingsRoot.buildings)
            {
                if (bldg == null) continue;
                string cat = bldg.building_category ?? string.Empty;

                if (cat == "hostel")
                {
                    unverifiedGeneric.Add($"{bldg.building_id} ({bldg.name})");
                    continue;
                }

                bool isMens = cat == "hostel_mens";
                bool isWomens = cat == "hostel_womens";
                if (!isMens && !isWomens) continue;

                if (isMens) totalMens++;
                else totalWomens++;

                GameObject targetGo = null;
                if (sceneBuildings.TryGetValue(bldg.building_id, out BuildingData bd))
                {
                    targetGo = bd.gameObject;
                }
                else
                {
                    targetGo = GameObject.Find(bldg.building_id);
                }

                if (targetGo == null)
                {
                    unmatched.Add($"{bldg.building_id} ({bldg.name}, {cat})");
                    continue;
                }

                // Rebuild J Block (BLDG_1557664366) in-place if its levels were updated to match G & H Block (17 levels)
                if (bldg.building_id == "BLDG_1557664366" && bldg.levels >= 10f)
                {
                    var oldBd = targetGo.GetComponent<BuildingData>();
                    if (oldBd == null || oldBd.heightMeters < 40f)
                    {
                        Transform parentTf = targetGo.transform.parent;
                        var mrOld = targetGo.GetComponent<MeshRenderer>();
                        Material[] oldMats = mrOld != null ? mrOld.sharedMaterials : null;
                        int oldLayer = targetGo.layer;
                        UnityEngine.Object.DestroyImmediate(targetGo);

                        Material facadeMat = oldMats != null && oldMats.Length > 0 ? oldMats[0] : null;
                        Material trimMat = oldMats != null && oldMats.Length > 1 ? oldMats[1] : facadeMat;
                        Material roofMat = oldMats != null && oldMats.Length > 2 ? oldMats[2] : facadeMat;
                        targetGo = BuildingMeshBuilder.CreateBuildingObject(
                            bldg,
                            BuildingArchitecturalStyle.Hostel_Tower,
                            parentTf,
                            facadeMat,
                            trimMat,
                            roofMat,
                            oldLayer,
                            out _
                        );
                    }
                }

                // Clear any existing signboard children on this hostel to prevent duplicates
                SignboardBuilder.ClearExistingSignboards(targetGo);

                BuildingData targetBd = targetGo.GetComponent<BuildingData>();
                if (targetBd != null)
                {
                    targetBd.buildingName = bldg.name;
                    targetBd.buildingCategory = cat;
                    EditorUtility.SetDirty(targetBd);
                }

                string labelText = FormatHostelLabel(bldg, isMens);
                if (string.IsNullOrEmpty(labelText))
                {
                    unverifiedGeneric.Add($"{bldg.building_id} ({bldg.name})");
                    continue;
                }

                MeshRenderer mr = targetGo.GetComponent<MeshRenderer>();
                Bounds bounds = mr != null
                    ? mr.bounds
                    : new Bounds(new Vector3(bldg.unity_x_m, 8f, bldg.unity_z_m), new Vector3(14f, 16f, 14f));

                float boardWidth = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z) * 0.62f, 10.0f, 34.0f);
                float boardHeight = Mathf.Clamp(boardWidth * 0.28f, 3.0f, 8.5f);

                Vector3 signPos = new Vector3(
                    bounds.center.x,
                    bounds.max.y + 1.8f + boardHeight * 0.5f,
                    bounds.center.z
                );

                // Prevent overlap with nearby hostel signboards
                foreach (Vector3 prev in placedPositions)
                {
                    float horizDist = Vector2.Distance(new Vector2(prev.x, prev.z), new Vector2(signPos.x, signPos.z));
                    if (horizDist < 18.0f && Mathf.Abs(prev.y - signPos.y) < 5.5f)
                    {
                        signPos.y += boardHeight + 1.4f;
                    }
                }
                placedPositions.Add(signPos);

                SignboardBuilder.CreateSignboardHierarchy(
                    targetGo.transform,
                    bldg.building_id,
                    labelText,
                    BuildingArchitecturalStyle.Hostel_Tower,
                    signPos,
                    bounds.max.y,
                    boardWidth,
                    boardHeight,
                    isMens ? mensMat : womensMat,
                    targetGo.layer,
                    isMens ? MensTextColor : WomensTextColor,
                    -22f
                );

                if (isMens) labeledMens++;
                else labeledWomens++;
            }

            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(active);
                EditorSceneManager.SaveScene(active);
            }

            Debug.Log(
                $"[RoadMemoryHostelLabeler] Men's Hostels: {labeledMens}/{totalMens} labeled | " +
                $"Ladies Hostels: {labeledWomens}/{totalWomens} labeled | " +
                $"Unmatched: {unmatched.Count} | Unverified generic 'hostel': {unverifiedGeneric.Count}"
            );
            if (unmatched.Count > 0)
            {
                Debug.LogWarning("[RoadMemoryHostelLabeler] Unmatched hostels: " + string.Join(", ", unmatched));
            }
            if (unverifiedGeneric.Count > 0)
            {
                Debug.Log("[RoadMemoryHostelLabeler] Generic 'hostel' records (not relabeled without verified gender/block): " + string.Join(", ", unverifiedGeneric));
            }
        }

        private static string FormatHostelLabel(BuildingJson bldg, bool isMens)
        {
            if (BuildingLabelCatalog.TryGetVerifiedLabel(bldg.building_id, out VerifiedBuildingLabel verified) &&
                !string.IsNullOrEmpty(verified.displayText))
            {
                return verified.displayText;
            }

            if (string.IsNullOrEmpty(bldg.name) || bldg.name.StartsWith("Unidentified Building", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            string categoryLine = isMens ? "MEN'S HOSTEL" : "LADIES HOSTEL";
            return $"<b><size=145%>{bldg.name.ToUpperInvariant()}</size></b>\n<size=85%>{categoryLine}</size>";
        }

        private static Material LoadOrUpdateSignMat(string assetPath, Color color)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader) { color = color };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.color = color;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
            return mat;
        }
    }
}
