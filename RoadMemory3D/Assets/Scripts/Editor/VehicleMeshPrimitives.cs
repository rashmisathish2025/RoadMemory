using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RoadMemory.Editor
{
    public static class VehicleMeshPrimitives
    {
        public const string MeshFolder = "Assets/Vehicles/Meshes";
        public const string MaterialFolder = "Assets/Vehicles/Materials";

        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();

        public static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Vehicles"))
                AssetDatabase.CreateFolder("Assets", "Vehicles");
            if (!AssetDatabase.IsValidFolder(MeshFolder))
                AssetDatabase.CreateFolder("Assets/Vehicles", "Meshes");
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/Vehicles", "Materials");
            if (!AssetDatabase.IsValidFolder("Assets/Vehicles/Fleet"))
                AssetDatabase.CreateFolder("Assets/Vehicles", "Fleet");
        }

        public static void ClearCaches()
        {
            MeshCache.Clear();
            MatCache.Clear();
        }

        public static Material GetMaterial(string name, Color color, float metallic = 0.15f, float smoothness = 0.45f, bool transparent = false)
        {
            if (MatCache.TryGetValue(name, out var cached) && cached != null)
                return cached;

            string path = $"{MaterialFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.color = color;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", smoothness);

            if (transparent)
            {
                mat.SetFloat("_Mode", 3f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = 3000;
            }
            else
            {
                mat.SetFloat("_Mode", 0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                mat.SetInt("_ZWrite", 1);
                mat.DisableKeyword("_ALPHABLEND_ON");
                mat.renderQueue = -1;
            }

            EditorUtility.SetDirty(mat);
            MatCache[name] = mat;
            return mat;
        }

        public static Mesh SaveMesh(string name, Mesh mesh)
        {
            mesh.name = name;
            string path = $"{MeshFolder}/{name}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                MeshCache[name] = existing;
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            MeshCache[name] = mesh;
            return mesh;
        }

        public static Mesh GetCachedMesh(string name)
        {
            if (MeshCache.TryGetValue(name, out var m) && m != null) return m;
            string path = $"{MeshFolder}/{name}.asset";
            m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) MeshCache[name] = m;
            return m;
        }

        /// <summary>
        /// Extrudes a closed 2D side-profile (z, y) along the X axis with optional roof taper
        /// above taperStartY so vehicles have authentic chamfered/sculpted silhouettes.
        /// Profile points must be ordered counter-clockwise in the (z, y) plane.
        /// </summary>
        public static Mesh BuildProfileExtrusion(
            string meshName,
            Vector2[] zyProfile,
            float halfWidth,
            float topHalfWidth,
            float taperStartY,
            float taperFullY)
        {
            var cached = GetCachedMesh(meshName);
            if (cached != null) return cached;

            int n = zyProfile.Length;
            var verts = new List<Vector3>();
            var tris = new List<int>();

            float WidthAtY(float y)
            {
                if (y <= taperStartY || taperFullY <= taperStartY) return halfWidth;
                float t = Mathf.Clamp01((y - taperStartY) / (taperFullY - taperStartY));
                return Mathf.Lerp(halfWidth, topHalfWidth, t);
            }

            // Perimeter quads (chamfered side-to-side)
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector2 a = zyProfile[i];
                Vector2 b = zyProfile[j];
                float wa = WidthAtY(a.y);
                float wb = WidthAtY(b.y);

                Vector3 aL = new Vector3(-wa, a.y, a.x);
                Vector3 aR = new Vector3(wa, a.y, a.x);
                Vector3 bL = new Vector3(-wb, b.y, b.x);
                Vector3 bR = new Vector3(wb, b.y, b.x);

                AddQuadFlat(verts, tris, aL, bL, bR, aR);
            }

            // Side caps (ear-clipping triangulation for arbitrary non-convex silhouettes like wheel arches)
            int[] capTris = Triangulate2D(zyProfile);
            // Left cap (-X)
            for (int i = 0; i < capTris.Length; i += 3)
            {
                Vector2 p0 = zyProfile[capTris[i]];
                Vector2 p1 = zyProfile[capTris[i + 1]];
                Vector2 p2 = zyProfile[capTris[i + 2]];
                AddTriFlat(verts, tris,
                    new Vector3(-WidthAtY(p0.y), p0.y, p0.x),
                    new Vector3(-WidthAtY(p2.y), p2.y, p2.x),
                    new Vector3(-WidthAtY(p1.y), p1.y, p1.x));
            }
            // Right cap (+X)
            for (int i = 0; i < capTris.Length; i += 3)
            {
                Vector2 p0 = zyProfile[capTris[i]];
                Vector2 p1 = zyProfile[capTris[i + 1]];
                Vector2 p2 = zyProfile[capTris[i + 2]];
                AddTriFlat(verts, tris,
                    new Vector3(WidthAtY(p0.y), p0.y, p0.x),
                    new Vector3(WidthAtY(p1.y), p1.y, p1.x),
                    new Vector3(WidthAtY(p2.y), p2.y, p2.x));
            }

            Mesh m = new Mesh();
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return SaveMesh(meshName, m);
        }

        public static Mesh BuildTaperedBox(string meshName, Vector3 size, float topScaleX = 1f, float topScaleZ = 1f)
        {
            var cached = GetCachedMesh(meshName);
            if (cached != null) return cached;

            float hx = size.x * 0.5f;
            float hy = size.y * 0.5f;
            float hz = size.z * 0.5f;
            float thx = hx * topScaleX;
            float thz = hz * topScaleZ;

            Vector3 b0 = new Vector3(-hx, -hy, -hz);
            Vector3 b1 = new Vector3(hx, -hy, -hz);
            Vector3 b2 = new Vector3(hx, -hy, hz);
            Vector3 b3 = new Vector3(-hx, -hy, hz);

            Vector3 t0 = new Vector3(-thx, hy, -thz);
            Vector3 t1 = new Vector3(thx, hy, -thz);
            Vector3 t2 = new Vector3(thx, hy, thz);
            Vector3 t3 = new Vector3(-thx, hy, thz);

            var verts = new List<Vector3>();
            var tris = new List<int>();

            AddQuadFlat(verts, tris, b0, b1, b2, b3); // bottom
            AddQuadFlat(verts, tris, t3, t2, t1, t0); // top
            AddQuadFlat(verts, tris, b3, b2, t2, t3); // front (+Z)
            AddQuadFlat(verts, tris, b1, b0, t0, t1); // back (-Z)
            AddQuadFlat(verts, tris, b0, b3, t3, t0); // left (-X)
            AddQuadFlat(verts, tris, b2, b1, t1, t2); // right (+X)

            Mesh m = new Mesh();
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return SaveMesh(meshName, m);
        }

        public static Mesh BuildCylinderX(string meshName, float radius, float width, int sides = 14)
        {
            var cached = GetCachedMesh(meshName);
            if (cached != null) return cached;

            var verts = new List<Vector3>();
            var tris = new List<int>();
            float hw = width * 0.5f;

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                float y0 = Mathf.Cos(a0) * radius;
                float z0 = Mathf.Sin(a0) * radius;
                float y1 = Mathf.Cos(a1) * radius;
                float z1 = Mathf.Sin(a1) * radius;

                // Outer tread
                AddQuadFlat(verts, tris,
                    new Vector3(-hw, y0, z0),
                    new Vector3(-hw, y1, z1),
                    new Vector3(hw, y1, z1),
                    new Vector3(hw, y0, z0));

                // Left cap (-X)
                AddTriFlat(verts, tris,
                    new Vector3(-hw, 0f, 0f),
                    new Vector3(-hw, y1, z1),
                    new Vector3(-hw, y0, z0));

                // Right cap (+X)
                AddTriFlat(verts, tris,
                    new Vector3(hw, 0f, 0f),
                    new Vector3(hw, y0, z0),
                    new Vector3(hw, y1, z1));
            }

            Mesh m = new Mesh();
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return SaveMesh(meshName, m);
        }

        public static Mesh BuildCylinderY(string meshName, float bottomR, float topR, float height, int sides = 10)
        {
            var cached = GetCachedMesh(meshName);
            if (cached != null) return cached;

            var verts = new List<Vector3>();
            var tris = new List<int>();
            float hh = height * 0.5f;

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                AddQuadFlat(verts, tris,
                    new Vector3(c0 * bottomR, -hh, s0 * bottomR),
                    new Vector3(c1 * bottomR, -hh, s1 * bottomR),
                    new Vector3(c1 * topR, hh, s1 * topR),
                    new Vector3(c0 * topR, hh, s0 * topR));

                AddTriFlat(verts, tris,
                    new Vector3(0f, -hh, 0f),
                    new Vector3(c1 * bottomR, -hh, s1 * bottomR),
                    new Vector3(c0 * bottomR, -hh, s0 * bottomR));

                AddTriFlat(verts, tris,
                    new Vector3(0f, hh, 0f),
                    new Vector3(c0 * topR, hh, s0 * topR),
                    new Vector3(c1 * topR, hh, s1 * topR));
            }

            Mesh m = new Mesh();
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return SaveMesh(meshName, m);
        }

        public static Mesh BuildWheelArch(string meshName, float innerR, float outerR, float width, int arcSegs = 8)
        {
            var cached = GetCachedMesh(meshName);
            if (cached != null) return cached;

            var verts = new List<Vector3>();
            var tris = new List<int>();
            float hw = width * 0.5f;

            for (int i = 0; i < arcSegs; i++)
            {
                float a0 = Mathf.Lerp(Mathf.PI, 0f, i / (float)arcSegs);
                float a1 = Mathf.Lerp(Mathf.PI, 0f, (i + 1) / (float)arcSegs);

                Vector2 i0 = new Vector2(Mathf.Cos(a0) * innerR, Mathf.Sin(a0) * innerR);
                Vector2 o0 = new Vector2(Mathf.Cos(a0) * outerR, Mathf.Sin(a0) * outerR);
                Vector2 i1 = new Vector2(Mathf.Cos(a1) * innerR, Mathf.Sin(a1) * innerR);
                Vector2 o1 = new Vector2(Mathf.Cos(a1) * outerR, Mathf.Sin(a1) * outerR);

                AddQuadFlat(verts, tris,
                    new Vector3(-hw, o0.y, o0.x),
                    new Vector3(-hw, o1.y, o1.x),
                    new Vector3(hw, o1.y, o1.x),
                    new Vector3(hw, o0.y, o0.x));

                AddQuadFlat(verts, tris,
                    new Vector3(hw, i0.y, i0.x),
                    new Vector3(hw, i1.y, i1.x),
                    new Vector3(-hw, i1.y, i1.x),
                    new Vector3(-hw, i0.y, i0.x));

                AddQuadFlat(verts, tris,
                    new Vector3(hw, i0.y, i0.x),
                    new Vector3(hw, o0.y, o0.x),
                    new Vector3(hw, o1.y, o1.x),
                    new Vector3(hw, i1.y, i1.x));

                AddQuadFlat(verts, tris,
                    new Vector3(-hw, o0.y, o0.x),
                    new Vector3(-hw, i0.y, i0.x),
                    new Vector3(-hw, i1.y, i1.x),
                    new Vector3(-hw, o1.y, o1.x));
            }

            Mesh m = new Mesh();
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return SaveMesh(meshName, m);
        }

        public static GameObject CreatePart(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 localEuler, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        public static GameObject CreateTube(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material mat, string meshKey = null)
        {
            Vector3 delta = b - a;
            float len = delta.magnitude;
            if (len < 0.001f) return null;

            string key = string.IsNullOrEmpty(meshKey) ? "UnitTubeY" : meshKey;
            Mesh m = BuildCylinderY(key, radius, radius, 1f, 8);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (a + b) * 0.5f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
            go.transform.localScale = new Vector3(1f, len, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        public static Transform CreateDetailedWheel(Transform parent, string name, float radius, float width, bool spoked, Vector3 localPos, Material tyreMat, Material rimMat, Material metalMat)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPos;

            if (!spoked)
            {
                Mesh tyreMesh = BuildCylinderX($"Tyre_{radius:F2}_{width:F2}", radius, width, 16);
                Mesh rimMesh = BuildCylinderX($"Rim_{radius:F2}_{width:F2}", radius * 0.62f, width + 0.015f, 12);
                Mesh hubMesh = BuildCylinderX($"Hub_{radius:F2}_{width:F2}", radius * 0.22f, width + 0.03f, 10);

                CreatePart(pivot, "Tyre", tyreMesh, tyreMat, Vector3.zero, Vector3.zero, Vector3.one);
                CreatePart(pivot, "Rim", rimMesh, rimMat, Vector3.zero, Vector3.zero, Vector3.one);
                CreatePart(pivot, "Hub", hubMesh, metalMat, Vector3.zero, Vector3.zero, Vector3.one);
            }
            else
            {
                // Bicycle spoked wheel: outer tyre ring + inner alloy rim + hub + 10 radial spokes
                int segs = 18;
                float tyreR = radius;
                float rimR = radius * 0.88f;
                float innerRimR = radius * 0.80f;

                Mesh ringTyre = BuildRingX($"BikeTyre_{radius:F2}", rimR, tyreR, width, segs);
                Mesh ringRim = BuildRingX($"BikeRim_{radius:F2}", innerRimR, rimR, width * 0.82f, segs);
                Mesh hub = BuildCylinderX($"BikeHub_{radius:F2}", 0.032f, 0.08f, 8);

                CreatePart(pivot, "Tyre", ringTyre, tyreMat, Vector3.zero, Vector3.zero, Vector3.one);
                CreatePart(pivot, "Rim", ringRim, rimMat, Vector3.zero, Vector3.zero, Vector3.one);
                CreatePart(pivot, "Hub", hub, metalMat, Vector3.zero, Vector3.zero, Vector3.one);

                for (int i = 0; i < 10; i++)
                {
                    float ang = (i / 10f) * Mathf.PI * 2f;
                    Vector3 rimPt = new Vector3(0f, Mathf.Cos(ang) * innerRimR, Mathf.Sin(ang) * innerRimR);
                    CreateTube(pivot, $"Spoke_{i}", Vector3.zero, rimPt, 0.005f, rimMat, "SpokeTube");
                }
            }

            return pivot;
        }

        private static Mesh BuildRingX(string meshName, float innerR, float outerR, float width, int segs)
        {
            var cached = GetCachedMesh(meshName);
            if (cached != null) return cached;

            var verts = new List<Vector3>();
            var tris = new List<int>();
            float hw = width * 0.5f;

            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                Vector2 i0 = new Vector2(Mathf.Sin(a0) * innerR, Mathf.Cos(a0) * innerR);
                Vector2 o0 = new Vector2(Mathf.Sin(a0) * outerR, Mathf.Cos(a0) * outerR);
                Vector2 i1 = new Vector2(Mathf.Sin(a1) * innerR, Mathf.Cos(a1) * innerR);
                Vector2 o1 = new Vector2(Mathf.Sin(a1) * outerR, Mathf.Cos(a1) * outerR);

                AddQuadFlat(verts, tris, new Vector3(-hw, o0.y, o0.x), new Vector3(-hw, o1.y, o1.x), new Vector3(hw, o1.y, o1.x), new Vector3(hw, o0.y, o0.x));
                AddQuadFlat(verts, tris, new Vector3(hw, i0.y, i0.x), new Vector3(hw, i1.y, i1.x), new Vector3(-hw, i1.y, i1.x), new Vector3(-hw, i0.y, i0.x));
                AddQuadFlat(verts, tris, new Vector3(hw, i0.y, i0.x), new Vector3(hw, o0.y, o0.x), new Vector3(hw, o1.y, o1.x), new Vector3(hw, i1.y, i1.x));
                AddQuadFlat(verts, tris, new Vector3(-hw, o0.y, o0.x), new Vector3(-hw, i0.y, i0.x), new Vector3(-hw, i1.y, i1.x), new Vector3(-hw, o1.y, o1.x));
            }

            Mesh m = new Mesh();
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return SaveMesh(meshName, m);
        }

        private static void AddTriFlat(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            int idx = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            tris.Add(idx);
            tris.Add(idx + 1);
            tris.Add(idx + 2);
        }

        private static void AddQuadFlat(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            AddTriFlat(verts, tris, a, b, c);
            AddTriFlat(verts, tris, a, c, d);
        }

        // Ear-clipping triangulator for 2D simple polygons
        private static int[] Triangulate2D(Vector2[] pts)
        {
            var indices = new List<int>();
            int n = pts.Length;
            if (n < 3) return indices.ToArray();

            var V = new List<int>(n);
            if (SignedArea(pts) > 0)
                for (int i = 0; i < n; i++) V.Add(i);
            else
                for (int i = n - 1; i >= 0; i--) V.Add(i);

            int nv = n;
            int count = 2 * nv;
            for (int m = 0, v = nv - 1; nv > 2;)
            {
                if ((count--) <= 0) break;
                int u = v; if (nv <= u) u = 0;
                v = u + 1; if (nv <= v) v = 0;
                int w = v + 1; if (nv <= w) w = 0;

                if (Snip(pts, u, v, w, nv, V))
                {
                    indices.Add(V[u]);
                    indices.Add(V[v]);
                    indices.Add(V[w]);
                    m++;
                    V.RemoveAt(v);
                    nv--;
                    count = 2 * nv;
                }
            }
            return indices.ToArray();
        }

        private static float SignedArea(Vector2[] pts)
        {
            float a = 0f;
            for (int p = pts.Length - 1, q = 0; q < pts.Length; p = q++)
                a += pts[p].x * pts[q].y - pts[q].x * pts[p].y;
            return a * 0.5f;
        }

        private static bool Snip(Vector2[] pts, int u, int v, int w, int n, List<int> V)
        {
            Vector2 A = pts[V[u]], B = pts[V[v]], C = pts[V[w]];
            if (((B.x - A.x) * (C.y - A.y)) - ((B.y - A.y) * (C.x - A.x)) < 1e-6f)
                return false;

            for (int p = 0; p < n; p++)
            {
                if (p == u || p == v || p == w) continue;
                if (PointInTri(pts[V[p]], A, B, C)) return false;
            }
            return true;
        }

        private static bool PointInTri(Vector2 P, Vector2 A, Vector2 B, Vector2 C)
        {
            float ax = C.x - B.x, ay = C.y - B.y;
            float bx = A.x - C.x, by = A.y - C.y;
            float cx = B.x - A.x, cy = B.y - A.y;
            float apx = P.x - A.x, apy = P.y - A.y;
            float bpx = P.x - B.x, bpy = P.y - B.y;
            float cpx = P.x - C.x, cpy = P.y - C.y;
            return (ax * bpy - ay * bpx >= 0f) && (bx * cpy - by * cpx >= 0f) && (cx * apy - cy * apx >= 0f);
        }
    }
}
