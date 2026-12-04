using System;
using System.Collections.Generic;
using RoadMemory.Builders;
using RoadMemory.Data;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadMemory.EditorTools
{
    /// <summary>
    /// Updates ONLY building signboards in the existing Unity scene without regenerating the campus.
    /// </summary>
    public static class RoadMemorySignageUpdater
    {
        [MenuItem("RoadMemory/Fix Building Signboards in Current Scene")]
        public static void FixSignboardsInCurrentSceneMenu()
        {
            int updated = UpdateAllSignboardsInActiveScene();
            Debug.Log($"[RoadMemorySignageUpdater] Updated {updated} building signboards in current scene.");
        }

        [MenuItem("RoadMemory/Create Test Sign (PRP BLOCK)")]
        public static void CreateTestPRPSignMenu()
        {
            GameObject prp = GameObject.Find("BLDG_1542862452");
            if (prp == null)
            {
                BuildingData[] all = UnityEngine.Object.FindObjectsByType<BuildingData>(FindObjectsSortMode.None);
                if (all.Length > 0) prp = all[0].gameObject;
            }
            if (prp == null)
            {
                Debug.LogWarning("[RoadMemorySignageUpdater] No building found in scene for test sign.");
                return;
            }

            SignboardBuilder.ClearExistingSignboards(prp);
            Material landmarkMat = LoadOrCreateSignMat("Assets/Materials/Mat_SignboardLandmark.mat", new Color(0.10f, 0.15f, 0.24f));
            var bData = prp.GetComponent<BuildingData>();
            var mr = prp.GetComponent<MeshRenderer>();
            Bounds b = mr != null ? mr.bounds : new Bounds(prp.transform.position, new Vector3(12f, 20f, 12f));
            Vector3 signPos = new Vector3(b.center.x, b.max.y + 1.4f, b.min.z + 2.0f);

            SignboardBuilder.CreateSignboardHierarchy(
                prp.transform,
                bData != null ? bData.buildingId : "TEST_PRP",
                "PRP BLOCK",
                BuildingArchitecturalStyle.PRP_HexModular,
                signPos,
                b.max.y,
                12.0f,
                2.2f,
                landmarkMat,
                prp.layer
            );
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[RoadMemorySignageUpdater] Created 'PRP BLOCK' test sign on {prp.name}. Enter Play Mode or inspect Scene view to verify.");
        }

        [MenuItem("RoadMemory/Fix TextMeshPro Ellipsis Warning in Current Scene")]
        public static void FixTMPEllipsisInCurrentSceneMenu()
        {
            TMP_Text[] allTexts = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None);
            int fixedCount = 0;
            foreach (TMP_Text t in allTexts)
            {
                bool changed = false;
                if (t.overflowMode == TextOverflowModes.Ellipsis)
                {
                    t.overflowMode = TextOverflowModes.Truncate;
                    changed = true;
                }
                if (!string.IsNullOrEmpty(t.text) && t.text.Contains("\u2026"))
                {
                    t.text = t.text.Replace("\u2026", "...");
                    changed = true;
                }
                if (changed)
                {
                    EditorUtility.SetDirty(t);
                    fixedCount++;
                }
            }
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && fixedCount > 0)
            {
                EditorSceneManager.MarkSceneDirty(active);
            }
            Debug.Log($"[RoadMemorySignageUpdater] Fixed TextMeshPro Ellipsis mode on {fixedCount} text components.");
        }

        public static int UpdateAllSignboardsInActiveScene()
        {
            Material academicMat = LoadOrCreateSignMat("Assets/Materials/Mat_SignboardLandmark.mat", new Color(0.10f, 0.15f, 0.24f));
            Material mensHostelMat = LoadOrCreateSignMat("Assets/Materials/Mat_SignboardMensHostel.mat", new Color(0.08f, 0.22f, 0.18f));
            Material womensHostelMat = LoadOrCreateSignMat("Assets/Materials/Mat_SignboardWomensHostel.mat", new Color(0.24f, 0.10f, 0.18f));
            Material foodMat = LoadOrCreateSignMat("Assets/Materials/Mat_SignboardFood.mat", new Color(0.28f, 0.14f, 0.10f));
            Material defaultMat = LoadOrCreateSignMat("Assets/Materials/Mat_SignboardBacking.mat", new Color(0.14f, 0.17f, 0.21f));

            BuildingData[] buildings = UnityEngine.Object.FindObjectsByType<BuildingData>(FindObjectsSortMode.None);
            var placed = new List<(string name, Vector3 pos)>();
            int count = 0;

            foreach (BuildingData bData in buildings)
            {
                SignboardBuilder.ClearExistingSignboards(bData.gameObject);

                if (!BuildingLabelCatalog.TryGetVerifiedLabel(bData.buildingId, out VerifiedBuildingLabel label))
                {
                    continue;
                }

                if (!Enum.TryParse(bData.architecturalStyle, out BuildingArchitecturalStyle style))
                {
                    style = BuildingArchitecturalStyle.Academic_Modern;
                }

                Material chosenMat = defaultMat;
                switch (label.style)
                {
                    case SignboardCategoryStyle.AcademicLandmark: chosenMat = academicMat; break;
                    case SignboardCategoryStyle.MensHostel: chosenMat = mensHostelMat; break;
                    case SignboardCategoryStyle.WomensHostel: chosenMat = womensHostelMat; break;
                    case SignboardCategoryStyle.FoodOutlet: chosenMat = foodMat; break;
                }

                var mr = bData.GetComponent<MeshRenderer>();
                Bounds b = mr != null ? mr.bounds : new Bounds(bData.transform.position, new Vector3(10f, bData.heightMeters, 10f));
                float boardWidth = Mathf.Clamp(b.size.x * 0.48f, 4.2f, 14.0f);
                float boardHeight = label.displayText.Contains("\n") ? Mathf.Clamp(boardWidth * 0.28f, 1.4f, 2.8f) : Mathf.Clamp(boardWidth * 0.22f, 1.1f, 2.2f);
                Vector3 signPos = new Vector3(b.center.x, b.max.y + 0.45f + boardHeight * 0.5f, b.min.z + Mathf.Min(b.size.z * 0.14f, 2.2f));

                foreach (var existing in placed)
                {
                    float horizDist = Vector2.Distance(new Vector2(existing.pos.x, existing.pos.z), new Vector2(signPos.x, signPos.z));
                    if (horizDist < 9.5f && Mathf.Abs(existing.pos.y - signPos.y) < 3.0f)
                    {
                        signPos.y += boardHeight + 0.6f;
                    }
                }
                placed.Add((label.displayText, signPos));

                SignboardBuilder.CreateSignboardHierarchy(
                    bData.gameObject.transform,
                    bData.buildingId,
                    label.displayText,
                    style,
                    signPos,
                    b.max.y,
                    boardWidth,
                    boardHeight,
                    chosenMat,
                    bData.gameObject.layer
                );
                count++;
            }

            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(active);
            }
            return count;
        }

        private static Material LoadOrCreateSignMat(string assetPath, Color color)
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null) return existing;

            var mat = new Material(Shader.Find("Standard")) { color = color };
            AssetDatabase.CreateAsset(mat, assetPath);
            return mat;
        }
    }
}
