using System.Collections.Generic;
using System.Globalization;
using RoadMemory.Data;
using UnityEngine;

namespace RoadMemory.Builders
{
    /// <summary>
    /// Generates accurate, smooth 3D drivable road meshes from OpenStreetMap centerlines
    /// with realistic OSM road-type widths, corner beveling, miter compensation, kerb setbacks,
    /// and flush intersection pads.
    /// </summary>
    public static class RoadMeshBuilder
    {
        public static float GetRoadWidth(RoadSegmentJson segment)
        {
            string rType = (segment.road_type ?? string.Empty).ToLowerInvariant();
            if (segment.road_category == "pedestrian_path" || rType.Contains("footway") || rType.Contains("pedestrian") || rType.Contains("path") || rType.Contains("steps"))
                return 1.9f;

            float baseWidth;
            if (rType.Contains("primary") || rType.Contains("trunk")) baseWidth = 10.5f;
            else if (rType.Contains("secondary") || rType.Contains("tertiary")) baseWidth = 8.8f;
            else if (rType.Contains("residential") || rType.Contains("unclassified")) baseWidth = 7.4f;
            else if (rType.Contains("service")) baseWidth = 6.2f;
            else
            {
                switch (segment.road_category)
                {
                    case "main_road": baseWidth = 10.5f; break;
                    case "internal_road": baseWidth = 7.4f; break;
                    case "connecting_road": baseWidth = 6.2f; break;
                    default: baseWidth = 6.8f; break;
                }
            }

            if (segment.attributes != null && !string.IsNullOrEmpty(segment.attributes.width) && segment.attributes.width != "UNKNOWN")
            {
                string clean = segment.attributes.width.Replace("m", "").Trim();
                if (float.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedWidth) && parsedWidth >= 3.0f && parsedWidth <= 30f)
                    return Mathf.Max(parsedWidth, baseWidth);
            }

            return baseWidth;
        }

        public static float GetRoadElevation(string roadCategory)
        {
            switch (roadCategory)
            {
                case "main_road": return 0.050f;
                case "internal_road": return 0.042f;
                case "connecting_road": return 0.038f;
                case "pedestrian_path": return 0.032f;
                default: return 0.040f;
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
            if (segment.waypoints == null || segment.waypoints.Length < 2) return null;

            float halfWidth = GetRoadWidth(segment) * 0.5f;
            float y = GetRoadElevation(segment.road_category);
            bool addKerbs = segment.road_category == "main_road" || segment.road_category == "internal_road";
            float kerbWidth = 0.42f;
            float kerbY = y + 0.032f;

            var rawPts = new List<Vector3>(segment.waypoints.Length);
            for (int i = 0; i < segment.waypoints.Length; i++)
            {
                var wp = segment.waypoints[i];
                Vector3 p = new Vector3(wp.x_m, y, wp.z_m);
                if (rawPts.Count == 0 || Vector3.SqrMagnitude(p - rawPts[rawPts.Count - 1]) > 0.04f)
                {
                    rawPts.Add(p);
                }
            }
            if (rawPts.Count < 2) return null;

            // Smooth sharp interior corners while keeping exact OSM start/end node positions locked
            var pts = SmoothInteriorCorners(rawPts);
            int n = pts.Count;

            float totalLen = 0f;
            var cumDist = new float[n];
            for (int i = 1; i < n; i++)
            {
                totalLen += Vector3.Distance(pts[i - 1], pts[i]);
                cumDist[i] = totalLen;
            }
            if (totalLen < 0.2f) return null;

            // Set back kerbs at intersections so kerbs never cut across junctions
            float kerbSetback = Mathf.Min(3.0f, totalLen * 0.25f);
            bool hasLongEnoughBodyForKerbs = addKerbs && totalLen > 6.5f;

            var vertices = new List<Vector3>(n * (hasLongEnoughBodyForKerbs ? 6 : 2));
            var uvs = new List<Vector2>(n * (hasLongEnoughBodyForKerbs ? 6 : 2));
            var roadTris = new List<int>((n - 1) * 6);
            var kerbTris = new List<int>((n - 1) * 12);
            int stride = hasLongEnoughBodyForKerbs ? 6 : 2;

            for (int i = 0; i < n; i++)
            {
                Vector3 miterRight = ComputeMiterRight(pts, i, out float miterScale);
                float effectiveHalfW = halfWidth * miterScale;
                float vCoord = cumDist[i] * 0.14f;

                vertices.Add(pts[i] - miterRight * effectiveHalfW);
                vertices.Add(pts[i] + miterRight * effectiveHalfW);
                uvs.Add(new Vector2(0f, vCoord));
                uvs.Add(new Vector2(1f, vCoord));

                if (hasLongEnoughBodyForKerbs)
                {
                    Vector3 centerKerb = new Vector3(pts[i].x, kerbY, pts[i].z);
                    vertices.Add(centerKerb - miterRight * effectiveHalfW);
                    vertices.Add(centerKerb - miterRight * (effectiveHalfW + kerbWidth));
                    uvs.Add(new Vector2(0f, vCoord));
                    uvs.Add(new Vector2(1f, vCoord));

                    vertices.Add(centerKerb + miterRight * effectiveHalfW);
                    vertices.Add(centerKerb + miterRight * (effectiveHalfW + kerbWidth));
                    uvs.Add(new Vector2(0f, vCoord));
                    uvs.Add(new Vector2(1f, vCoord));
                }

                if (i < n - 1)
                {
                    int b0 = i * stride;
                    int b1 = (i + 1) * stride;

                    roadTris.Add(b0 + 0); roadTris.Add(b1 + 0); roadTris.Add(b0 + 1);
                    roadTris.Add(b0 + 1); roadTris.Add(b1 + 0); roadTris.Add(b1 + 1);

                    if (hasLongEnoughBodyForKerbs)
                    {
                        float midDist = 0.5f * (cumDist[i] + cumDist[i + 1]);
                        if (midDist >= kerbSetback && midDist <= totalLen - kerbSetback)
                        {
                            kerbTris.Add(b0 + 3); kerbTris.Add(b1 + 3); kerbTris.Add(b0 + 2);
                            kerbTris.Add(b0 + 2); kerbTris.Add(b1 + 3); kerbTris.Add(b1 + 2);

                            kerbTris.Add(b0 + 4); kerbTris.Add(b1 + 4); kerbTris.Add(b0 + 5);
                            kerbTris.Add(b0 + 5); kerbTris.Add(b1 + 4); kerbTris.Add(b1 + 5);
                        }
                    }
                }
            }

            Mesh mesh = new Mesh
            {
                name = $"Mesh_{segment.road_segment_id}",
                vertices = vertices.ToArray(),
                uv = uvs.ToArray(),
                subMeshCount = hasLongEnoughBodyForKerbs && kerbTris.Count > 0 ? 2 : 1,
            };
            mesh.SetTriangles(roadTris, 0);
            if (mesh.subMeshCount > 1)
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
            mr.sharedMaterials = mesh.subMeshCount > 1 ? new[] { carriagewayMat, kerbMat } : new[] { carriagewayMat };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<RoadSegmentData>().Initialize(segment);

            return go;
        }

        private static List<Vector3> SmoothInteriorCorners(List<Vector3> pts)
        {
            if (pts.Count < 3) return pts;
            var smoothed = new List<Vector3>(pts.Count * 2);
            smoothed.Add(pts[0]); // Lock exact OSM start node

            for (int i = 1; i < pts.Count - 1; i++)
            {
                Vector3 prev = pts[i - 1];
                Vector3 curr = pts[i];
                Vector3 next = pts[i + 1];
                Vector3 d1 = (curr - prev).normalized;
                Vector3 d2 = (next - curr).normalized;
                float dot = Vector3.Dot(d1, d2);

                // Bevel bends sharper than ~22 degrees while preserving centerline
                if (dot < 0.92f && Vector3.Distance(prev, curr) > 2.2f && Vector3.Distance(curr, next) > 2.2f)
                {
                    smoothed.Add(Vector3.Lerp(prev, curr, 0.80f));
                    smoothed.Add(Vector3.Lerp(curr, next, 0.20f));
                }
                else
                {
                    smoothed.Add(curr);
                }
            }

            smoothed.Add(pts[pts.Count - 1]); // Lock exact OSM end node
            return smoothed;
        }

        private static Vector3 ComputeMiterRight(List<Vector3> pts, int i, out float scale)
        {
            scale = 1.0f;
            if (i == 0)
            {
                Vector3 d = (pts[1] - pts[0]).normalized;
                return new Vector3(d.z, 0f, -d.x);
            }
            if (i == pts.Count - 1)
            {
                Vector3 d = (pts[i] - pts[i - 1]).normalized;
                return new Vector3(d.z, 0f, -d.x);
            }

            Vector3 d1 = (pts[i] - pts[i - 1]).normalized;
            Vector3 d2 = (pts[i + 1] - pts[i]).normalized;
            Vector3 n1 = new Vector3(d1.z, 0f, -d1.x);
            Vector3 n2 = new Vector3(d2.z, 0f, -d2.x);
            Vector3 miter = (n1 + n2);
            if (miter.sqrMagnitude < 1e-4f) return n1;
            miter.Normalize();

            float cosHalf = Vector3.Dot(miter, n1);
            scale = cosHalf > 0.4f ? Mathf.Clamp(1.0f / cosHalf, 0.85f, 1.45f) : 1.0f;
            return miter;
        }

        public static GameObject CreateIntersectionPad(
            IntersectionJson node,
            Transform parent,
            Material asphaltMat,
            int layer,
            float customRadius = -1f
        )
        {
            const int segments = 16;
            float radius = customRadius > 0f ? customRadius : (node.degree >= 4 ? 5.2f : 4.0f);
            float y = 0.051f;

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
