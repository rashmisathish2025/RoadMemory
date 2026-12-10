using System.Collections.Generic;
using System.IO;
using RoadMemory.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadMemory.Builders
{
    public static class SpeedBreakerBuilder
    {
        private const string MainScenePath = "Assets/Scenes/VIT_Vellore_Campus.unity";

        // Verified inside-campus drivable segments suitable for speed breakers (near junctions & long avenues)
        private static readonly string[] TargetSegmentIds =
        {
            "SEG_1034973038_1034973049_0", // King Road
            "SEG_1035391385_1035448738_0", // Planck Avenue
            "SEG_1035404684_1035448738_0", // Planck Avenue
            "SEG_1035421344_1035426769_0", // Kissinger Road
            "SEG_1035426767_1035448737_0", // Kissinger Road
            "SEG_1035426774_14180868744_0", // Kissinger Road
            "SEG_1035448715_1035421348_0", // Gorbachev Road
            "SEG_1035469399_1035470407_0", // Main Gate approach road
            "SEG_1035547452_14041614628_0", // Jimmy Carter Road
            "SEG_1035415361_1035391385_0", // Planck Avenue
            "SEG_1035421345_11711562130_0", // Watson Road
            "SEG_1035404686_1035404684_0", // North campus internal road
            "SEG_1035454035_1035448736_0", // East campus internal road
            "SEG_1035426765_1035426769_1", // Kissinger junction approach
        };

        [MenuItem("RoadMemory/Rebuild Wider Roads & Add Speed Breakers")]
        public static void RebuildRoadsAndSpeedBreakers()
        {
            Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError($"[SpeedBreakerBuilder] Could not open {MainScenePath}");
                return;
            }

            string rmPath = Path.Combine(Application.streamingAssetsPath, "road_master.json");
            if (!File.Exists(rmPath))
            {
                Debug.LogError($"[SpeedBreakerBuilder] Missing {rmPath}");
                return;
            }

            var roadMaster = JsonUtility.FromJson<RoadMasterRoot>(File.ReadAllText(rmPath));
            if (roadMaster == null || roadMaster.road_segments == null) return;

            // 1. Rebuild Roads parent with widened RoadMeshBuilder widths while preserving materials
            GameObject oldRoads = GameObject.Find("Roads");
            Material roadMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_RoadAsphalt.mat");
            Material pathMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_PedestrianPath.mat");
            Material kerbMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_RoadKerb.mat");
            Material juncMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_RoadJunction.mat");
            if (roadMat == null) roadMat = new Material(Shader.Find("Standard")) { color = new Color(0.18f, 0.19f, 0.21f) };
            if (pathMat == null) pathMat = new Material(Shader.Find("Standard")) { color = new Color(0.45f, 0.42f, 0.38f) };
            if (kerbMat == null) kerbMat = new Material(Shader.Find("Standard")) { color = new Color(0.62f, 0.62f, 0.64f) };
            if (juncMat == null) juncMat = roadMat;

            if (oldRoads != null)
            {
                var r = oldRoads.GetComponentInChildren<MeshRenderer>();
                if (r != null && roadMat == null) roadMat = r.sharedMaterial;
                Object.DestroyImmediate(oldRoads);
            }

            GameObject roadsParent = new GameObject("Roads");
            int roadsLayer = LayerMask.NameToLayer("Roads");
            if (roadsLayer < 0) roadsLayer = 8;
            roadsParent.layer = roadsLayer;

            var byId = new Dictionary<string, RoadSegmentJson>();
            foreach (var seg in roadMaster.road_segments)
            {
                if (!string.IsNullOrEmpty(seg.road_segment_id) && !byId.ContainsKey(seg.road_segment_id))
                    byId[seg.road_segment_id] = seg;

                Material mat = seg.road_category == "pedestrian_path" ? pathMat : roadMat;
                RoadMeshBuilder.CreateRoadObject(seg, roadsParent.transform, mat, kerbMat, roadsLayer);
            }

            if (roadMaster.nodes != null)
            {
                foreach (var node in roadMaster.nodes)
                {
                    if (node.is_intersection || node.degree >= 3)
                    {
                        var inter = new IntersectionJson
                        {
                            node_id = node.node_id,
                            unity_x_m = node.unity_x_m,
                            unity_z_m = node.unity_z_m,
                            degree = node.degree
                        };
                        RoadMeshBuilder.CreateIntersectionPad(inter, roadsParent.transform, juncMat, roadsLayer);
                    }
                }
            }

            // 2. Build realistic 3D Speed Breakers
            GameObject oldSb = GameObject.Find("SpeedBreakers");
            if (oldSb != null) Object.DestroyImmediate(oldSb);

            GameObject sbParent = new GameObject("SpeedBreakers");
            Material yellowMat = GetOrCreateMat("Assets/Materials/Mat_SpeedBreakerYellow.mat", new Color(0.96f, 0.76f, 0.08f));
            Material blackMat = GetOrCreateMat("Assets/Materials/Mat_SpeedBreakerBlack.mat", new Color(0.11f, 0.12f, 0.13f));
            Mesh humpUnitMesh = BuildRoundedHumpMesh(1.0f, 0.11f, 1.15f);

            int placed = 0;
            foreach (string sid in TargetSegmentIds)
            {
                if (!byId.TryGetValue(sid, out var seg) || seg.waypoints == null || seg.waypoints.Length < 2)
                    continue;

                // Place speed breaker at ~35% along the first long leg (or midpoint) away from intersection pads
                Vector3 p0 = new Vector3(seg.waypoints[0].x_m, 0f, seg.waypoints[0].z_m);
                Vector3 p1 = new Vector3(seg.waypoints[1].x_m, 0f, seg.waypoints[1].z_m);
                Vector3 dir = p1 - p0;
                dir.y = 0f;
                float len = dir.magnitude;
                if (len < 12f) continue;
                dir /= len;

                float roadW = RoadMeshBuilder.GetRoadWidth(seg);
                float spanW = Mathf.Max(3.6f, roadW - 0.85f);
                float roadY = RoadMeshBuilder.GetRoadElevation(seg.road_category);
                Vector3 pos = p0 + dir * Mathf.Min(len * 0.45f, Mathf.Max(14f, len * 0.35f));
                pos.y = roadY + 0.005f;

                GameObject sb = new GameObject($"SpeedBreaker_{placed + 1:00}_{sid}");
                sb.transform.SetParent(sbParent.transform, false);
                sb.transform.position = pos;
                sb.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

                var marker = sb.AddComponent<SpeedBreakerMarker>();
                marker.roadSegmentId = sid;
                marker.roadName = seg.name;
                marker.spanWidthM = spanW;
                marker.recommendedCrossSpeedFactor = 0.48f;

                // Alternating yellow & black rounded hump strips across the road width
                int stripes = Mathf.Max(6, Mathf.RoundToInt(spanW / 0.72f));
                float stripW = spanW / stripes;
                for (int s = 0; s < stripes; s++)
                {
                    float offsetX = -spanW * 0.5f + (s + 0.5f) * stripW;
                    var segGo = new GameObject($"Strip_{s}");
                    segGo.transform.SetParent(sb.transform, false);
                    segGo.transform.localPosition = new Vector3(offsetX, 0f, 0f);
                    segGo.transform.localScale = new Vector3(stripW * 0.98f, 1f, 1f);
                    segGo.AddComponent<MeshFilter>().sharedMesh = humpUnitMesh;
                    segGo.AddComponent<MeshRenderer>().sharedMaterial = (s % 2 == 0) ? yellowMat : blackMat;
                }

                placed++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SpeedBreakerBuilder] Rebuilt widened Roads and placed {placed} speed breakers in {MainScenePath} (saved={saved}).");
        }

        private static Material GetOrCreateMat(string path, Color col)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Standard")) { color = col };
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.color = col;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Mesh BuildRoundedHumpMesh(float widthX, float heightY, float depthZ)
        {
            // Parabolic raised speed-breaker profile along Z, extruded along X
            const int arcSegs = 6;
            float hx = widthX * 0.5f;
            float hz = depthZ * 0.5f;

            var profile = new List<Vector2>();
            for (int i = 0; i <= arcSegs; i++)
            {
                float t = (i / (float)arcSegs) * 2f - 1f; // -1 to +1
                float z = t * hz;
                float y = heightY * (1f - t * t);
                profile.Add(new Vector2(z, y));
            }

            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < arcSegs; i++)
            {
                Vector2 a = profile[i];
                Vector2 b = profile[i + 1];
                int idx = verts.Count;
                verts.Add(new Vector3(-hx, a.y, a.x));
                verts.Add(new Vector3(-hx, b.y, b.x));
                verts.Add(new Vector3( hx, b.y, b.x));
                verts.Add(new Vector3( hx, a.y, a.x));
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
            }

            Mesh m = new Mesh { name = "SpeedBreakerHump" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
