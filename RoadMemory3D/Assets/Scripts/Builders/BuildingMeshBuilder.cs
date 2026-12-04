using System.Collections.Generic;
using RoadMemory.Data;
using RoadMemory.Geometry;
using UnityEngine;

namespace RoadMemory.Builders
{
    public enum BuildingArchitecturalStyle
    {
        PRP_HexModular,
        TT_CurtainWall,
        SJT_HighRise,
        MainBuilding_Heritage,
        GDN_Workshop,
        SMV_Hexagon,
        Academic_Modern,
        Periyar_Library,
        Auditorium_Hall,
        Sports_Hall,
        Hostel_Tower,
        Hostel_Classic,
        Cafeteria_Kiosk,
        Utility_Service,
        Approximate_Unidentified
    }

    /// <summary>
    /// Extrudes reference-guided stylised 3D architecture from exact OSM footprints and interior holes.
    /// Submeshes: 0 = Facade, 1 = Plinth & Parapet trim, 2 = Roof surface.
    /// </summary>
    public static class BuildingMeshBuilder
    {
        private const float FloorHeightMeters = 3.5f;
        private const float PlinthHeightMeters = 0.55f;
        private const float ParapetHeightMeters = 0.55f;

        public static BuildingArchitecturalStyle ResolveStyle(BuildingJson building)
        {
            if (building.identification_status != "verified")
            {
                return BuildingArchitecturalStyle.Approximate_Unidentified;
            }

            string lower = (building.name ?? string.Empty).ToLowerInvariant();
            if (lower.Contains("perl research") || lower.Contains("prp-annex"))
                return BuildingArchitecturalStyle.PRP_HexModular;
            if (lower.Contains("technology tower") || lower.Contains("tt annexe"))
                return BuildingArchitecturalStyle.TT_CurtainWall;
            if (lower.Contains("silver jubilee") || lower.Contains("sjt annex"))
                return BuildingArchitecturalStyle.SJT_HighRise;
            if (lower.Contains("main building"))
                return BuildingArchitecturalStyle.MainBuilding_Heritage;
            if (lower.Contains("naidu") || lower.Contains("cdmm"))
                return BuildingArchitecturalStyle.GDN_Workshop;
            if (lower.Contains("visvesvaraya"))
                return BuildingArchitecturalStyle.SMV_Hexagon;
            if (lower.Contains("mahatma gandhi"))
                return BuildingArchitecturalStyle.Academic_Modern;
            if (lower.Contains("library"))
                return BuildingArchitecturalStyle.Periyar_Library;
            if (lower.Contains("auditorium") || lower.Contains("cs hall"))
                return BuildingArchitecturalStyle.Auditorium_Hall;
            if (lower.Contains("stadium") || lower.Contains("sports") || building.building_category == "sports")
                return BuildingArchitecturalStyle.Sports_Hall;

            if (building.building_category == "hostel" || lower.Contains("block") || lower.Contains("annexe") || lower.Contains("guest house") || lower.Contains("ruby tower"))
            {
                if (lower.Contains("k block") || lower.Contains("l block") || lower.Contains("m block") ||
                    lower.Contains("n block") || lower.Contains("p block") || lower.Contains("q block") ||
                    lower.Contains("r block") || lower.Contains("s block") || lower.Contains("t block") ||
                    lower.Contains("ruby tower"))
                {
                    return BuildingArchitecturalStyle.Hostel_Tower;
                }
                return BuildingArchitecturalStyle.Hostel_Classic;
            }

            if (lower.Contains("food") || lower.Contains("canteen") || lower.Contains("chillout") ||
                lower.Contains("bakery") || lower.Contains("bites") || lower.Contains("cafeteria") ||
                lower.Contains("book") || lower.Contains("store"))
            {
                return BuildingArchitecturalStyle.Cafeteria_Kiosk;
            }

            return building.building_category == "academic"
                ? BuildingArchitecturalStyle.Academic_Modern
                : BuildingArchitecturalStyle.Utility_Service;
        }

        public static float EstimateHeightMeters(BuildingJson building, BuildingArchitecturalStyle style)
        {
            // Override known underestimated OSM levels for iconic VIT landmarks
            switch (style)
            {
                case BuildingArchitecturalStyle.Periyar_Library:
                    return Mathf.Max(building.levels * FloorHeightMeters, 22.0f); // 6+ upper floors
                case BuildingArchitecturalStyle.GDN_Workshop:
                    return Mathf.Max(building.levels * FloorHeightMeters, 10.5f); // G+2 workshop block
                case BuildingArchitecturalStyle.SMV_Hexagon:
                    return Mathf.Max(building.levels * FloorHeightMeters, 14.0f); // 4 levels
                case BuildingArchitecturalStyle.PRP_HexModular:
                    return building.levels > 0f ? Mathf.Clamp(building.levels * FloorHeightMeters, 14f, 40f) : 28.0f;
                case BuildingArchitecturalStyle.TT_CurtainWall:
                    return building.levels > 0f ? Mathf.Clamp(building.levels * FloorHeightMeters, 14f, 40f) : 24.5f;
                case BuildingArchitecturalStyle.SJT_HighRise:
                    return building.levels > 0f ? Mathf.Clamp(building.levels * FloorHeightMeters, 14f, 45f) : 31.5f;
                case BuildingArchitecturalStyle.Auditorium_Hall:
                    return 12.0f;
                case BuildingArchitecturalStyle.Sports_Hall:
                    return 9.5f;
                case BuildingArchitecturalStyle.Cafeteria_Kiosk:
                    return building.area_m2 > 500f ? 6.5f : 4.2f;
            }

            if (building.levels > 0f)
            {
                return Mathf.Clamp(building.levels * FloorHeightMeters, 4.0f, 64f);
            }

            switch (style)
            {
                case BuildingArchitecturalStyle.MainBuilding_Heritage:
                    return 12.0f;
                case BuildingArchitecturalStyle.Academic_Modern:
                    return 17.5f;
                case BuildingArchitecturalStyle.Hostel_Tower:
                    return 24.5f;
                case BuildingArchitecturalStyle.Hostel_Classic:
                    return 14.0f;
                case BuildingArchitecturalStyle.Utility_Service:
                    return 5.5f;
                default:
                    return building.area_m2 > 900f ? 10.5f : 7.0f;
            }
        }

        public static GameObject CreateBuildingObject(
            BuildingJson building,
            BuildingArchitecturalStyle style,
            Transform parent,
            Material facadeMat,
            Material trimMat,
            Material roofMat,
            int layer,
            out string failureReason
        )
        {
            failureReason = null;
            if (building.footprint == null || building.footprint.Length < 3)
            {
                failureReason = "Outer footprint has fewer than 3 vertices.";
                return null;
            }

            var rawOuter = new List<Vector2>(building.footprint.Length);
            for (int i = 0; i < building.footprint.Length; i++)
            {
                rawOuter.Add(new Vector2(building.footprint[i].x_m, building.footprint[i].z_m));
            }
            List<Vector2> outerCCW = PolygonTriangulator.CleanRing(rawOuter, wantCCW: true);
            if (outerCCW.Count < 3)
            {
                failureReason = "Cleaned outer footprint collapsed below 3 vertices.";
                return null;
            }

            var holesCW = new List<List<Vector2>>();
            if (building.holes != null)
            {
                for (int h = 0; h < building.holes.Length; h++)
                {
                    var hObj = building.holes[h];
                    if (hObj?.points == null || hObj.points.Length < 3) continue;
                    var rawHole = new List<Vector2>(hObj.points.Length);
                    for (int k = 0; k < hObj.points.Length; k++)
                    {
                        rawHole.Add(new Vector2(hObj.points[k].x_m, hObj.points[k].z_m));
                    }
                    List<Vector2> cleanedHole = PolygonTriangulator.CleanRing(rawHole, wantCCW: false);
                    if (cleanedHole.Count >= 3)
                    {
                        holesCW.Add(cleanedHole);
                    }
                }
            }

            List<Vector2> capVerts;
            int[] roofTris;
            if (!PolygonTriangulator.TriangulateWithHoles(outerCCW, holesCW, out capVerts, out roofTris, out failureReason))
            {
                if (building.roof_vertices != null && building.roof_vertices.Length >= 3 &&
                    building.roof_triangles != null && building.roof_triangles.Length >= 3)
                {
                    capVerts = new List<Vector2>(building.roof_vertices.Length);
                    for (int i = 0; i < building.roof_vertices.Length; i++)
                    {
                        capVerts.Add(new Vector2(building.roof_vertices[i].x_m, building.roof_vertices[i].z_m));
                    }
                    roofTris = building.roof_triangles;
                    failureReason = null;
                }
                else
                {
                    failureReason = $"[{building.building_id} | {building.name}] outer={outerCCW.Count}, holes={holesCW.Count}: {failureReason}";
                    return null;
                }
            }

            float totalHeight = EstimateHeightMeters(building, style);
            float parapetTop = totalHeight + ParapetHeightMeters;

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var facadeTris = new List<int>();
            var trimTris = new List<int>();
            var roofSubTris = new List<int>();

            // 1. Roof cap (+Y) & Base/Floor cap (-Y) using exact pre-triangulated vertices/holes
            int roofOffset = vertices.Count;
            for (int i = 0; i < capVerts.Count; i++)
            {
                vertices.Add(new Vector3(capVerts[i].x, totalHeight, capVerts[i].y));
                uvs.Add(new Vector2(capVerts[i].x * 0.1f, capVerts[i].y * 0.1f));
            }
            for (int t = 0; t < roofTris.Length; t += 3)
            {
                roofSubTris.Add(roofOffset + roofTris[t]);
                roofSubTris.Add(roofOffset + roofTris[t + 2]);
                roofSubTris.Add(roofOffset + roofTris[t + 1]);
            }

            int baseCapOffset = vertices.Count;
            for (int i = 0; i < capVerts.Count; i++)
            {
                vertices.Add(new Vector3(capVerts[i].x, 0f, capVerts[i].y));
                uvs.Add(new Vector2(capVerts[i].x * 0.1f, capVerts[i].y * 0.1f));
            }
            for (int t = 0; t < roofTris.Length; t += 3)
            {
                trimTris.Add(baseCapOffset + roofTris[t]);
                trimTris.Add(baseCapOffset + roofTris[t + 1]);
                trimTris.Add(baseCapOffset + roofTris[t + 2]);
            }

            // 2. Outer walls + parapet
            AddRingWalls(outerCCW, 0f, PlinthHeightMeters, 4.0f, PlinthHeightMeters, vertices, uvs, trimTris);
            AddRingWalls(outerCCW, PlinthHeightMeters, totalHeight, 4.0f, FloorHeightMeters, vertices, uvs, facadeTris);
            AddRingWalls(outerCCW, totalHeight, parapetTop, 4.0f, ParapetHeightMeters, vertices, uvs, trimTris);

            // 3. Inner courtyard walls for every hole
            foreach (var hole in holesCW)
            {
                AddRingWalls(hole, 0f, PlinthHeightMeters, 4.0f, PlinthHeightMeters, vertices, uvs, trimTris);
                AddRingWalls(hole, PlinthHeightMeters, totalHeight, 4.0f, FloorHeightMeters, vertices, uvs, facadeTris);
                AddRingWalls(hole, totalHeight, parapetTop, 4.0f, ParapetHeightMeters, vertices, uvs, trimTris);
            }

            Mesh mesh = new Mesh
            {
                name = $"Mesh_{building.building_id}",
                indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16,
                vertices = vertices.ToArray(),
                uv = uvs.ToArray(),
                subMeshCount = 3,
            };
            mesh.SetTriangles(facadeTris, 0);
            mesh.SetTriangles(trimTris, 1);
            mesh.SetTriangles(roofSubTris, 2);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(building.building_id);
            go.transform.SetParent(parent, false);
            go.layer = layer;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { facadeMat, trimMat, roofMat };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;

            var dataComp = go.AddComponent<BuildingData>();
            dataComp.Initialize(
                building,
                totalHeight,
                style.ToString(),
                style == BuildingArchitecturalStyle.Approximate_Unidentified
            );

            // 4. Style-appropriate roof silhouette details (only on solid-roof landmarks)
            if (holesCW.Count == 0 && (style == BuildingArchitecturalStyle.Periyar_Library || style == BuildingArchitecturalStyle.Auditorium_Hall))
            {
                AddRoofCrown(go.transform, building.unity_x_m, building.unity_z_m, totalHeight, trimMat, layer);
            }

            return go;
        }

        private static void AddRingWalls(
            IReadOnlyList<Vector2> ring,
            float yBottom,
            float yTop,
            float uScaleMeters,
            float vScaleMeters,
            List<Vector3> vertices,
            List<Vector2> uvs,
            List<int> tris
        )
        {
            int n = ring.Count;
            float wallH = yTop - yBottom;
            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = ring[i];
                Vector2 p1 = ring[(i + 1) % n];
                float edgeLen = Vector2.Distance(p0, p1);
                if (edgeLen < 0.05f) continue;

                int baseIdx = vertices.Count;
                vertices.Add(new Vector3(p0.x, yBottom, p0.y));
                vertices.Add(new Vector3(p1.x, yBottom, p1.y));
                vertices.Add(new Vector3(p1.x, yTop, p1.y));
                vertices.Add(new Vector3(p0.x, yTop, p0.y));

                float uMax = Mathf.Max(1f, Mathf.Round(edgeLen / uScaleMeters));
                float vMax = Mathf.Max(1f, wallH / vScaleMeters);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(uMax, 0f));
                uvs.Add(new Vector2(uMax, vMax));
                uvs.Add(new Vector2(0f, vMax));

                tris.Add(baseIdx + 0);
                tris.Add(baseIdx + 2);
                tris.Add(baseIdx + 1);

                tris.Add(baseIdx + 0);
                tris.Add(baseIdx + 3);
                tris.Add(baseIdx + 2);
            }
        }

        private static void AddRoofCrown(
            Transform parent,
            float cx,
            float cz,
            float roofY,
            Material trimMat,
            int layer
        )
        {
            var crown = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crown.name = "RoofCrownStructure";
            crown.layer = layer;
            crown.transform.SetParent(parent, false);
            crown.transform.position = new Vector3(cx, roofY + 1.25f, cz);
            crown.transform.localScale = new Vector3(9.0f, 2.5f, 9.0f);
            crown.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
        }
    }
}
