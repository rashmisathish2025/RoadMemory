using System.Collections.Generic;
using System.Globalization;
using RoadMemory.Data;
using UnityEngine;

namespace RoadMemory.Builders
{
    /// <summary>
    /// Generates 3D drivable road meshes with kerbs/sidewalks and smooth intersection pads.
    /// </summary>
    public static class RoadMeshBuilder
    {
        public static float GetRoadWidth(RoadSegmentJson segment)
        {
            // Preserve mapped OSM width when available
            if (segment.attributes != null && !string.IsNullOrEmpty(segment.attributes.width) && segment.attributes.width != "UNKNOWN")
            {
                string clean = segment.attributes.width.Replace("m", "").Trim();
                if (float.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedWidth) && parsedWidth >= 1.5f && parsedWidth <= 30f)
                {
                    return parsedWidth;
                }
            }

            // Documented visual approximations when OSM width is unmapped
            switch (segment.road_category)
            {
                case "main_road":
                    return 7.5f;
                case "internal_road":
                    return 5.0f;
                case "connecting_road":
                    return 4.0f;
                case "pedestrian_path":
                    return 2.2f;
                default:
                    return 4.5f;
            }
        }

        public static float GetRoadElevation(string roadCategory)
        {
            switch (roadCategory)
            {
                case "main_road":
                    return 0.05f;
                case "internal_road":
                    return 0.04f;
                case "connecting_road":
                    return 0.035f;
                case "pedestrian_path":
                    return 0.03f;
                default:
                    return 0.035f;
            }
        }

        public static GameObject CreateRoadObject(
            RoadSegmentJson segment,
            Transform parent,
            Material carriagewayMat,
            Material kerbMat,
            int layer
        )
        {
            if (segment.waypoints == null || segment.waypoints.Length < 2)
            {
                return null;
            }

            float halfWidth = GetRoadWidth(segment) * 0.5f;
            float y = GetRoadElevation(segment.road_category);
            bool addKerbs = segment.road_category == "main_road" || segment.road_category == "internal_road";
            float kerbWidth = 0.6f;
            float kerbY = y + 0.06f;

            var pts = new List<Vector3>(segment.waypoints.Length);
            for (int i = 0; i < segment.waypoints.Length; i++)
            {
                var wp = segment.waypoints[i];
                Vector3 p = new Vector3(wp.x_m, y, wp.z_m);
                if (pts.Count == 0 || Vector3.SqrMagnitude(p - pts[pts.Count - 1]) > 0.0025f)
                {
                    pts.Add(p);
                }
            }

            if (pts.Count < 2)
            {
                return null;
            }

            int n = pts.Count;
            var vertices = new List<Vector3>(n * (addKerbs ? 6 : 2));
            var uvs = new List<Vector2>(n * (addKerbs ? 6 : 2));
            var roadTris = new List<int>((n - 1) * 6);
            var kerbTris = new List<int>((n - 1) * 12);
            float cumulativeDist = 0f;

            int stride = addKerbs ? 6 : 2;

            for (int i = 0; i < n; i++)
            {
                Vector3 dir;
                if (i == 0) dir = (pts[1] - pts[0]).normalized;
                else if (i == n - 1) dir = (pts[n - 1] - pts[n - 2]).normalized;
                else
                {
                    Vector3 d1 = (pts[i] - pts[i - 1]).normalized;
                    Vector3 d2 = (pts[i + 1] - pts[i]).normalized;
                    dir = (d1 + d2).sqrMagnitude > 1e-4f ? (d1 + d2).normalized : d1;
                }

                if (i > 0) cumulativeDist += Vector3.Distance(pts[i - 1], pts[i]);

                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                float vCoord = cumulativeDist * 0.12f;

                // Carriageway left (0) & right (1)
                vertices.Add(pts[i] - right * halfWidth);
                vertices.Add(pts[i] + right * halfWidth);
                uvs.Add(new Vector2(0f, vCoord));
                uvs.Add(new Vector2(1f, vCoord));

                if (addKerbs)
                {
                    Vector3 centerKerb = new Vector3(pts[i].x, kerbY, pts[i].z);
                    // Left kerb inner (2) & outer (3)
                    vertices.Add(centerKerb - right * halfWidth);
                    vertices.Add(centerKerb - right * (halfWidth + kerbWidth));
                    uvs.Add(new Vector2(0f, vCoord));
                    uvs.Add(new Vector2(1f, vCoord));
                    // Right kerb inner (4) & outer (5)
                    vertices.Add(centerKerb + right * halfWidth);
                    vertices.Add(centerKerb + right * (halfWidth + kerbWidth));
                    uvs.Add(new Vector2(0f, vCoord));
                    uvs.Add(new Vector2(1f, vCoord));
                }

                if (i < n - 1)
                {
                    int b0 = i * stride;
                    int b1 = (i + 1) * stride;

                    // Carriageway quad
                    roadTris.Add(b0 + 0); roadTris.Add(b1 + 0); roadTris.Add(b0 + 1);
                    roadTris.Add(b0 + 1); roadTris.Add(b1 + 0); roadTris.Add(b1 + 1);

                    if (addKerbs)
                    {
                        // Left kerb strip
                        kerbTris.Add(b0 + 3); kerbTris.Add(b1 + 3); kerbTris.Add(b0 + 2);
                        kerbTris.Add(b0 + 2); kerbTris.Add(b1 + 3); kerbTris.Add(b1 + 2);
                        // Right kerb strip
                        kerbTris.Add(b0 + 4); kerbTris.Add(b1 + 4); kerbTris.Add(b0 + 5);
                        kerbTris.Add(b0 + 5); kerbTris.Add(b1 + 4); kerbTris.Add(b1 + 5);
                    }
                }
            }

            Mesh mesh = new Mesh
            {
                name = $"Mesh_{segment.road_segment_id}",
                vertices = vertices.ToArray(),
                uv = uvs.ToArray(),
                subMeshCount = addKerbs ? 2 : 1,
            };
            mesh.SetTriangles(roadTris, 0);
            if (addKerbs)
            {
                mesh.SetTriangles(kerbTris, 1);
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(segment.road_segment_id);
            go.transform.SetParent(parent, false);
            go.layer = layer;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = addKerbs ? new[] { carriagewayMat, kerbMat } : new[] { carriagewayMat };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<RoadSegmentData>().Initialize(segment);

            return go;
        }

        public static GameObject CreateIntersectionPad(
            IntersectionJson node,
            Transform parent,
            Material asphaltMat,
            int layer
        )
        {
            const int segments = 12;
            float radius = node.degree >= 4 ? 4.2f : 3.4f;
            float y = 0.045f;

            var verts = new Vector3[segments + 1];
            var uvs = new Vector2[segments + 1];
            var tris = new int[segments * 3];

            verts[0] = new Vector3(node.unity_x_m, y, node.unity_z_m);
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                float vx = node.unity_x_m + Mathf.Cos(angle) * radius;
                float vz = node.unity_z_m + Mathf.Sin(angle) * radius;
                verts[i + 1] = new Vector3(vx, y, vz);
                uvs[i + 1] = new Vector2(0.5f + Mathf.Cos(angle) * 0.5f, 0.5f + Mathf.Sin(angle) * 0.5f);

                int next = (i + 1) % segments + 1;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = next;
                tris[i * 3 + 2] = i + 1;
            }

            Mesh mesh = new Mesh { name = $"Mesh_{node.node_id}", vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(node.node_id);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = asphaltMat;
            return go;
        }
    }
}
