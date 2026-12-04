using System.Collections.Generic;
using RoadMemory.Data;
using TMPro;
using UnityEngine;

namespace RoadMemory.Builders
{
    /// <summary>
    /// Creates clean, single-label TextMeshPro architectural signboards anchored to verified buildings.
    /// Prevents duplicate labels, roof clipping, and neighbouring signboard overlaps.
    /// </summary>
    public static class SignboardBuilder
    {
        public static bool ShouldLabelBuilding(string identificationStatus, BuildingArchitecturalStyle style, string buildingName)
        {
            if (identificationStatus != "verified" || string.IsNullOrWhiteSpace(buildingName))
            {
                return false;
            }

            return style == BuildingArchitecturalStyle.Cafeteria_Kiosk ||
                   style == BuildingArchitecturalStyle.Periyar_Library ||
                   style == BuildingArchitecturalStyle.Auditorium_Hall ||
                   style == BuildingArchitecturalStyle.PRP_HexModular ||
                   style == BuildingArchitecturalStyle.TT_CurtainWall ||
                   style == BuildingArchitecturalStyle.SJT_HighRise ||
                   style == BuildingArchitecturalStyle.MainBuilding_Heritage ||
                   style == BuildingArchitecturalStyle.GDN_Workshop ||
                   style == BuildingArchitecturalStyle.SMV_Hexagon ||
                   style == BuildingArchitecturalStyle.Academic_Modern ||
                   style == BuildingArchitecturalStyle.Sports_Hall ||
                   style == BuildingArchitecturalStyle.Utility_Service;
        }

        public static void ClearExistingSignboards(GameObject buildingGo)
        {
            if (buildingGo == null) return;
            var toDestroy = new List<GameObject>();
            for (int i = 0; i < buildingGo.transform.childCount; i++)
            {
                Transform child = buildingGo.transform.GetChild(i);
                if (child.name.StartsWith("Signboard_"))
                {
                    toDestroy.Add(child.gameObject);
                }
            }
            foreach (var go in toDestroy)
            {
                Object.DestroyImmediate(go);
            }
        }

        public static void AttachSignboardIfVerified(
            GameObject buildingGo,
            BuildingJson building,
            BuildingArchitecturalStyle style,
            float roofHeight,
            Material boardMat,
            int layer,
            List<(string name, Vector3 pos)> placedSignboards = null
        )
        {
            if (buildingGo == null) return;
            ClearExistingSignboards(buildingGo);

            if (!ShouldLabelBuilding(building.identification_status, style, building.name))
            {
                return;
            }

            MeshRenderer mr = buildingGo.GetComponent<MeshRenderer>();
            Bounds b = mr != null ? mr.bounds : new Bounds(new Vector3(building.unity_x_m, roofHeight * 0.5f, building.unity_z_m), new Vector3(10f, roofHeight, 10f));

            float boardWidth = Mathf.Clamp(b.size.x * 0.48f, 3.6f, 13.5f);
            float boardHeight = Mathf.Clamp(boardWidth * 0.22f, 1.05f, 2.2f);
            float supportHeight = 0.45f;

            // Anchor on the south/front parapet edge just above the highest roof geometry
            float posX = b.center.x;
            float posY = b.max.y + supportHeight + boardHeight * 0.5f;
            float posZ = b.min.z + Mathf.Min(b.size.z * 0.14f, 2.2f);
            Vector3 signPos = new Vector3(posX, posY, posZ);

            if (placedSignboards != null)
            {
                foreach (var existing in placedSignboards)
                {
                    float horizDist = Vector2.Distance(
                        new Vector2(existing.pos.x, existing.pos.z),
                        new Vector2(signPos.x, signPos.z)
                    );
                    // Avoid duplicate identical names nearby (e.g. 3 adjacent Food Court buildings)
                    if (existing.name == building.name && horizDist < 28f)
                    {
                        return;
                    }
                    // Stagger vertically/horizontally if two different signboards are very close
                    if (horizDist < 9.5f && Mathf.Abs(existing.pos.y - signPos.y) < 2.8f)
                    {
                        signPos.y += boardHeight + 0.6f;
                    }
                }
                placedSignboards.Add((building.name, signPos));
            }

            CreateSignboardHierarchy(buildingGo.transform, building.building_id, building.name, style, signPos, b.max.y, boardWidth, boardHeight, boardMat, layer);
        }

        public static void CreateSignboardHierarchy(
            Transform parent,
            string buildingId,
            string displayName,
            BuildingArchitecturalStyle style,
            Vector3 signPos,
            float roofMaxY,
            float boardWidth,
            float boardHeight,
            Material boardMat,
            int layer,
            Color? customTextColor = null,
            float tiltDegrees = 0f
        )
        {
            var signRoot = new GameObject($"Signboard_{buildingId}") { layer = layer };
            signRoot.transform.SetParent(parent, false);
            signRoot.transform.position = signPos;
            signRoot.transform.rotation = Quaternion.identity;

            // Tilt container for aerial readability while keeping support posts vertical
            var boardPivot = new GameObject("BoardPivot") { layer = layer };
            boardPivot.transform.SetParent(signRoot.transform, false);
            boardPivot.transform.localPosition = Vector3.zero;
            boardPivot.transform.localRotation = Quaternion.Euler(tiltDegrees, 0f, 0f);

            // 1. Contrasting backing plate
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "SignBacking";
            plate.layer = layer;
            plate.transform.SetParent(boardPivot.transform, false);
            plate.transform.localScale = new Vector3(boardWidth, boardHeight, 0.18f);
            plate.GetComponent<MeshRenderer>().sharedMaterial = boardMat;
            Object.DestroyImmediate(plate.GetComponent<Collider>());

            // 2. Two slim support posts anchoring the signboard to the roof parapet (never floating)
            float postTopY = -boardHeight * 0.4f;
            float postBottomY = roofMaxY - signPos.y - 0.1f;
            float postLen = Mathf.Max(0.25f, postTopY - postBottomY);
            float postMidY = (postTopY + postBottomY) * 0.5f;
            float postOffsetX = boardWidth * 0.32f;

            for (int side = -1; side <= 1; side += 2)
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = side < 0 ? "SupportPostL" : "SupportPostR";
                post.layer = layer;
                post.transform.SetParent(signRoot.transform, false);
                post.transform.localPosition = new Vector3(side * postOffsetX, postMidY, 0f);
                post.transform.localScale = new Vector3(0.14f, postLen, 0.14f);
                post.GetComponent<MeshRenderer>().sharedMaterial = boardMat;
                Object.DestroyImmediate(post.GetComponent<Collider>());
            }

            // 3. Crisp TextMeshPro SDF labels (Cull Back shader prevents any bleed-through/duplication)
            TMP_FontAsset fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (fontAsset == null)
            {
                fontAsset = TMP_Settings.defaultFontAsset;
            }

            string cleanText = (displayName ?? string.Empty).Replace("\u2026", "...");
            Color textColor = customTextColor ?? (style == BuildingArchitecturalStyle.Cafeteria_Kiosk
                ? new Color(1.0f, 0.92f, 0.72f, 1.0f)
                : new Color(0.98f, 0.98f, 0.96f, 1.0f));

            for (int side = 0; side < 2; side++)
            {
                var textGo = new GameObject(side == 0 ? "SignLabelFront" : "SignLabelBack") { layer = layer };
                textGo.SetActive(true);
                textGo.transform.SetParent(boardPivot.transform, false);
                textGo.transform.localPosition = new Vector3(0f, 0f, side == 0 ? -0.14f : 0.14f);
                textGo.transform.localRotation = side == 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);

                var tmp = textGo.AddComponent<TextMeshPro>();
                if (fontAsset != null)
                {
                    tmp.font = fontAsset;
                    if (fontAsset.material != null)
                    {
                        tmp.fontSharedMaterial = fontAsset.material;
                    }
                }

                RectTransform rect = tmp.rectTransform;
                rect.sizeDelta = new Vector2(boardWidth * 0.92f, boardHeight * 0.84f);

                tmp.text = cleanText;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.Normal;
                tmp.overflowMode = TextOverflowModes.Truncate;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 2.0f;
                tmp.fontSizeMax = Mathf.Max(10.0f, boardHeight * 7.5f);
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = textColor;
                tmp.enabled = true;

                var mr = textGo.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.enabled = true;
                    if (fontAsset != null && fontAsset.material != null)
                    {
                        mr.sharedMaterial = fontAsset.material;
                    }
                }
                tmp.ForceMeshUpdate(true, true);
            }
        }
    }
}
