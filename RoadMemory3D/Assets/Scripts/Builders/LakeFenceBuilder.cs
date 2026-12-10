using System.Collections.Generic;
using RoadMemory.Data;
using RoadMemory.Geometry;
using TMPro;
using UnityEngine;

namespace RoadMemory.Builders
{
    /// <summary>
    /// Builds a complete dark powder-coated welded square-wire mesh perimeter fence
    /// following VIT Lake's exact irregular 32-vertex shoreline (offset safely onto dry land),
    /// with a tall double-leaf Main Entrance Gate ("LAKE AREA — AUTHORISED ENTRY ONLY")
    /// and a smaller matching East Maintenance Gate.
    /// </summary>
    public static class LakeFenceBuilder
    {
        private const float FenceHeight = 2.45f;
        private const float BottomRailY = 0.18f;
        private const float TopRailY = 2.38f;
        private const float ShorelineOffsetMeters = 1.6f;
        private const float GridSpacing = 0.32f;

        public static void BuildLakePerimeterFenceAndGates(
            InfrastructureRoot infraRoot,
            Material darkMetalMat,
            Material wireMeshMat,
            Material hardwareMat,
            Material signBgMat,
            int layer
        )
        {
            if (infraRoot?.bridges_tunnels_drainage?.polygons == null) return;

            InfraPolyJson lakePoly = null;
            foreach (var p in infraRoot.bridges_tunnels_drainage.polygons)
            {
                if (p.infra_id == "BRIDGES_TUNNELS_DRAINAGE_way_149737160" ||
                    (!string.IsNullOrEmpty(p.name) && p.name.ToLowerInvariant().Contains("vit lake")))
                {
                    lakePoly = p;
                    break;
                }
            }
            if (lakePoly?.footprint == null || lakePoly.footprint.Length < 3) return;

            var old = GameObject.Find("VIT_Lake_SecurityFence");
            if (old != null) Object.DestroyImmediate(old);

            var root = new GameObject("VIT_Lake_SecurityFence") { layer = layer };
            var postsParent = new GameObject("FencePosts") { layer = layer };
            postsParent.transform.SetParent(root.transform, false);
            var gatesParent = new GameObject("LakeGates") { layer = layer };
            gatesParent.transform.SetParent(root.transform, false);

            // Clean & orient lake ring CCW so outward normal is to the right of edge (a -> b)
            var raw2D = new List<Vector2>(lakePoly.footprint.Length);
            foreach (var pt in lakePoly.footprint) raw2D.Add(new Vector2(pt.x_m, pt.z_m));
            var ccw2D = PolygonTriangulator.CleanRing(raw2D, wantCCW: true);
            if (ccw2D.Count < 3) return;

            // Offset perimeter outward onto dry shoreline so fence is never in water
            var fencePts = OffsetPolygonOutward(ccw2D, ShorelineOffsetMeters);
            int n = fencePts.Count;

            // Identify West Main Access edge (nearest to (341, -23)) and East Maintenance Access edge (nearest to (663, -8))
            int mainGateEdgeIdx = FindNearestEdgeIndex(fencePts, new Vector2(341.0f, -23.1f));
            int eastGateEdgeIdx = FindNearestEdgeIndex(fencePts, new Vector2(662.9f, -7.8f));

            // Batched 3D geometry for all rails, posts, and square cross-wire grid
            var railVerts = new List<Vector3>();
            var railUvs = new List<Vector2>();
            var railTris = new List<int>();

            var wireVerts = new List<Vector3>();
            var wireUvs = new List<Vector2>();
            var wireTris = new List<int>();

            for (int i = 0; i < n; i++)
            {
                Vector3 a = new Vector3(fencePts[i].x, 0f, fencePts[i].y);
                Vector3 b = new Vector3(fencePts[(i + 1) % n].x, 0f, fencePts[(i + 1) % n].y);
                float edgeLen = Vector3.Distance(a, b);
                if (edgeLen < 0.5f) continue;

                Vector3 dir = (b - a).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;

                if (i == mainGateEdgeIdx && edgeLen > 7.5f)
                {
                    float gateWidth = 6.4f;
                    float midDist = edgeLen * 0.5f;
                    Vector3 gLeft = a + dir * (midDist - gateWidth * 0.5f);
                    Vector3 gRight = a + dir * (midDist + gateWidth * 0.5f);

                    AddFenceSpan(a, gLeft, railVerts, railUvs, railTris, wireVerts, wireUvs, wireTris, postsParent.transform, darkMetalMat, layer);
                    AddFenceSpan(gRight, b, railVerts, railUvs, railTris, wireVerts, wireUvs, wireTris, postsParent.transform, darkMetalMat, layer);

                    BuildTallMainLakeGate(
                        gatesParent.transform,
                        0.5f * (gLeft + gRight),
                        dir,
                        right,
                        gateWidth,
                        darkMetalMat,
                        wireMeshMat,
                        hardwareMat,
                        signBgMat,
                        layer
                    );
                }
                else if (i == eastGateEdgeIdx && edgeLen > 5.0f)
                {
                    float gateWidth = 3.6f;
                    float midDist = edgeLen * 0.5f;
                    Vector3 gLeft = a + dir * (midDist - gateWidth * 0.5f);
                    Vector3 gRight = a + dir * (midDist + gateWidth * 0.5f);

                    AddFenceSpan(a, gLeft, railVerts, railUvs, railTris, wireVerts, wireUvs, wireTris, postsParent.transform, darkMetalMat, layer);
                    AddFenceSpan(gRight, b, railVerts, railUvs, railTris, wireVerts, wireUvs, wireTris, postsParent.transform, darkMetalMat, layer);

                    BuildSecondaryLakeGate(
                        gatesParent.transform,
                        0.5f * (gLeft + gRight),
                        dir,
                        right,
                        gateWidth,
                        darkMetalMat,
                        wireMeshMat,
                        hardwareMat,
                        layer
                    );
                }
                else
                {
                    AddFenceSpan(a, b, railVerts, railUvs, railTris, wireVerts, wireUvs, wireTris, postsParent.transform, darkMetalMat, layer);
                }
            }

            CreateBatchedMesh(root.transform, "FenceRails_Mesh", railVerts, railUvs, railTris, darkMetalMat, layer);
            CreateBatchedMesh(root.transform, "FenceSquareWire_Mesh", wireVerts, wireUvs, wireTris, wireMeshMat, layer);
        }

        private static void AddFenceSpan(
            Vector3 a,
            Vector3 b,
            List<Vector3> railVerts, List<Vector2> railUvs, List<int> railTris,
            List<Vector3> wireVerts, List<Vector2> wireUvs, List<int> wireTris,
            Transform postsParent,
            Material darkMetalMat,
            int layer
        )
        {
            float len = Vector3.Distance(a, b);
            if (len < 0.25f) return;

            Vector3 dir = (b - a).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;

            // Support posts every ~3.4m along the span
            int postSegments = Mathf.Max(1, Mathf.CeilToInt(len / 3.4f));
            for (int p = 0; p <= postSegments; p++)
            {
                Vector3 pos = Vector3.Lerp(a, b, (float)p / postSegments);
                // Base footplate + vertical post + top cap
                AddOrientedBox(railVerts, railUvs, railTris, pos + Vector3.up * 0.04f, dir, right, 0.24f, 0.08f, 0.24f);
                AddOrientedBox(railVerts, railUvs, railTris, pos + Vector3.up * (FenceHeight * 0.5f + 0.05f), dir, right, 0.14f, FenceHeight + 0.10f, 0.14f);
                AddOrientedBox(railVerts, railUvs, railTris, pos + Vector3.up * (FenceHeight + 0.12f), dir, right, 0.18f, 0.06f, 0.18f);
            }

            // Top & bottom horizontal metal rails
            Vector3 mid = 0.5f * (a + b);
            AddOrientedBox(railVerts, railUvs, railTris, mid + Vector3.up * BottomRailY, dir, right, 0.09f, 0.09f, len);
            AddOrientedBox(railVerts, railUvs, railTris, mid + Vector3.up * TopRailY, dir, right, 0.09f, 0.09f, len);

            // Welded square cross-wire grid (horizontal + vertical wires spaced evenly at GridSpacing)
            float wireThick = 0.028f;
            for (float wy = BottomRailY + GridSpacing; wy < TopRailY - 0.05f; wy += GridSpacing)
            {
                AddOrientedBox(wireVerts, wireUvs, wireTris, mid + Vector3.up * wy, dir, right, wireThick, wireThick, len);
            }

            int vertCount = Mathf.Max(1, Mathf.FloorToInt(len / GridSpacing));
            float wireHeight = TopRailY - BottomRailY;
            float wireMidY = 0.5f * (TopRailY + BottomRailY);
            for (int v = 1; v < vertCount; v++)
            {
                Vector3 wp = Vector3.Lerp(a, b, (float)v / vertCount) + Vector3.up * wireMidY;
                AddOrientedBox(wireVerts, wireUvs, wireTris, wp, dir, right, wireThick, wireHeight, wireThick);
            }
        }

        private static void BuildTallMainLakeGate(
            Transform parent,
            Vector3 centerPos,
            Vector3 fenceDir,
            Vector3 outwardNormal,
            float gateWidth,
            Material darkMetalMat,
            Material wireMat,
            Material hardwareMat,
            Material signBgMat,
            int layer
        )
        {
            var gate = new GameObject("Lake_MainEntranceGate") { layer = layer };
            gate.transform.SetParent(parent, false);
            gate.transform.position = centerPos;
            // Forward points along fenceDir; local X = outwardNormal; local Z = fenceDir
            gate.transform.rotation = Quaternion.LookRotation(fenceDir, Vector3.up);

            const float pillarHeight = 4.6f;
            const float gateLeafHeight = 3.55f;
            float halfW = gateWidth * 0.5f;

            // Two tall sturdy metal support pillars
            for (int side = -1; side <= 1; side += 2)
            {
                float pz = side * halfW;
                CreateBox(gate.transform, $"MainPillarPlinth_{side}", new Vector3(0f, 0.16f, pz), new Vector3(0.68f, 0.32f, 0.68f), darkMetalMat, layer);
                CreateBox(gate.transform, $"MainPillarShaft_{side}", new Vector3(0f, pillarHeight * 0.5f, pz), new Vector3(0.46f, pillarHeight, 0.46f), darkMetalMat, layer);
                CreateBox(gate.transform, $"MainPillarCap_{side}", new Vector3(0f, pillarHeight + 0.14f, pz), new Vector3(0.62f, 0.24f, 0.62f), hardwareMat, layer);

                // Heavy cylindrical hinge brackets
                for (int h = 0; h < 2; h++)
                {
                    float hy = h == 0 ? 0.65f : 3.05f;
                    CreateBox(gate.transform, $"Hinge_{side}_{h}", new Vector3(0f, hy, pz - side * 0.26f), new Vector3(0.16f, 0.22f, 0.18f), hardwareMat, layer);
                }
            }

            // Overhead portal header beam & prominent "LAKE AREA — AUTHORISED ENTRY ONLY" signboard
            CreateBox(gate.transform, "OverheadPortalBeam", new Vector3(0f, pillarHeight - 0.35f, 0f), new Vector3(0.42f, 0.48f, gateWidth + 0.6f), darkMetalMat, layer);
            BuildGateSignboard(
                gate.transform,
                "LakeSignboard",
                "<b>LAKE AREA — AUTHORISED ENTRY ONLY</b>",
                new Vector3(0f, pillarHeight + 0.35f, 0f),
                Quaternion.Euler(0f, 90f, 0f),
                5.6f,
                0.95f,
                signBgMat,
                darkMetalMat,
                layer
            );

            // Full-height double-leaf welded square-wire mesh gates (angled slightly open 18 deg for inviting entry, or framed cleanly)
            float leafWidth = halfW - 0.34f;
            for (int side = -1; side <= 1; side += 2)
            {
                var leafPivot = new GameObject(side < 0 ? "GateLeaf_Left" : "GateLeaf_Right") { layer = layer };
                leafPivot.transform.SetParent(gate.transform, false);
                leafPivot.transform.localPosition = new Vector3(0f, 0f, side * (halfW - 0.28f));
                leafPivot.transform.localRotation = Quaternion.Euler(0f, side * 12f, 0f);

                float dirSign = -side;
                BuildMeshGateLeaf(leafPivot.transform, dirSign, leafWidth, gateLeafHeight, darkMetalMat, wireMat, hardwareMat, layer);
            }
        }

        private static void BuildSecondaryLakeGate(
            Transform parent,
            Vector3 centerPos,
            Vector3 fenceDir,
            Vector3 outwardNormal,
            float gateWidth,
            Material darkMetalMat,
            Material wireMat,
            Material hardwareMat,
            int layer
        )
        {
            var gate = new GameObject("Lake_EastAccessGate") { layer = layer };
            gate.transform.SetParent(parent, false);
            gate.transform.position = centerPos;
            gate.transform.rotation = Quaternion.LookRotation(fenceDir, Vector3.up);

            const float pillarHeight = 3.1f;
            const float leafHeight = 2.55f;
            float halfW = gateWidth * 0.5f;

            for (int side = -1; side <= 1; side += 2)
            {
                float pz = side * halfW;
                CreateBox(gate.transform, $"SidePillar_{side}", new Vector3(0f, pillarHeight * 0.5f, pz), new Vector3(0.32f, pillarHeight, 0.32f), darkMetalMat, layer);
                CreateBox(gate.transform, $"SideCap_{side}", new Vector3(0f, pillarHeight + 0.10f, pz), new Vector3(0.42f, 0.16f, 0.42f), hardwareMat, layer);
            }

            float leafWidth = halfW - 0.22f;
            for (int side = -1; side <= 1; side += 2)
            {
                var leafPivot = new GameObject(side < 0 ? "EastLeaf_L" : "EastLeaf_R") { layer = layer };
                leafPivot.transform.SetParent(gate.transform, false);
                leafPivot.transform.localPosition = new Vector3(0f, 0f, side * (halfW - 0.18f));
                BuildMeshGateLeaf(leafPivot.transform, -side, leafWidth, leafHeight, darkMetalMat, wireMat, hardwareMat, layer);
            }
        }

        private static void BuildMeshGateLeaf(
            Transform pivot,
            float zDirSign,
            float leafWidth,
            float leafHeight,
            Material frameMat,
            Material wireMat,
            Material hardwareMat,
            int layer
        )
        {
            float midZ = zDirSign * (leafWidth * 0.5f);
            float midY = leafHeight * 0.5f + 0.12f;

            // Strong rectangular metal frame around leaf (bottom, top, mid brace, hinge stile, lock stile)
            CreateBox(pivot, "BottomFrame", new Vector3(0f, 0.18f, midZ), new Vector3(0.11f, 0.12f, leafWidth), frameMat, layer);
            CreateBox(pivot, "TopFrame", new Vector3(0f, leafHeight + 0.12f, midZ), new Vector3(0.11f, 0.12f, leafWidth), frameMat, layer);
            CreateBox(pivot, "MidRail", new Vector3(0f, midY, midZ), new Vector3(0.09f, 0.09f, leafWidth), frameMat, layer);
            CreateBox(pivot, "HingeStile", new Vector3(0f, midY, zDirSign * 0.06f), new Vector3(0.11f, leafHeight, 0.12f), frameMat, layer);
            CreateBox(pivot, "LockStile", new Vector3(0f, midY, zDirSign * (leafWidth - 0.06f)), new Vector3(0.11f, leafHeight, 0.12f), frameMat, layer);

            // Handle & central locking latch plate
            CreateBox(pivot, "GateHandle", new Vector3(0.10f, 1.25f, zDirSign * (leafWidth - 0.18f)), new Vector3(0.12f, 0.28f, 0.06f), hardwareMat, layer);
            CreateBox(pivot, "LockBox", new Vector3(0f, 1.25f, zDirSign * (leafWidth - 0.04f)), new Vector3(0.14f, 0.22f, 0.14f), hardwareMat, layer);

            // Welded square cross-wire grid inside the gate leaf
            for (float wy = 0.44f; wy < leafHeight; wy += GridSpacing)
            {
                CreateBox(pivot, $"WireH_{wy:F2}", new Vector3(0f, wy, midZ), new Vector3(0.03f, 0.03f, leafWidth - 0.16f), wireMat, layer);
            }
            for (float wz = 0.30f; wz < leafWidth - 0.16f; wz += GridSpacing)
            {
                CreateBox(pivot, $"WireV_{wz:F2}", new Vector3(0f, midY, zDirSign * wz), new Vector3(0.03f, leafHeight - 0.10f, 0.03f), wireMat, layer);
            }
        }

        private static void BuildGateSignboard(
            Transform parent,
            string name,
            string text,
            Vector3 localPos,
            Quaternion localRot,
            float width,
            float height,
            Material bgMat,
            Material frameMat,
            int layer
        )
        {
            var sign = new GameObject(name) { layer = layer };
            sign.transform.SetParent(parent, false);
            sign.transform.localPosition = localPos;
            sign.transform.localRotation = localRot;

            CreateBox(sign.transform, "Frame", Vector3.zero, new Vector3(width + 0.16f, height + 0.16f, 0.18f), frameMat, layer);
            CreateBox(sign.transform, "Backing", Vector3.zero, new Vector3(width, height, 0.22f), bgMat, layer);

            for (int side = 0; side < 2; side++)
            {
                var tGo = new GameObject($"Text_{side}") { layer = layer };
                tGo.transform.SetParent(sign.transform, false);
                tGo.transform.localPosition = new Vector3(0f, 0f, side == 0 ? -0.14f : 0.14f);
                tGo.transform.localRotation = side == 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                var tmp = tGo.AddComponent<TextMeshPro>();
                var fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                if (fontAsset != null) tmp.font = fontAsset;
                tmp.rectTransform.sizeDelta = new Vector2(width * 0.94f, height * 0.84f);
                tmp.text = text;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 1.2f;
                tmp.fontSizeMax = 4.2f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = new Color(0.98f, 0.88f, 0.30f);
            }
        }

        private static List<Vector2> OffsetPolygonOutward(List<Vector2> ccwPts, float offsetMeters)
        {
            int n = ccwPts.Count;
            var result = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = ccwPts[(i - 1 + n) % n];
                Vector2 curr = ccwPts[i];
                Vector2 next = ccwPts[(i + 1) % n];
                Vector2 e1 = (curr - prev).normalized;
                Vector2 e2 = (next - curr).normalized;
                // Outward normal for CCW polygon in XZ is (dir.y, -dir.x)
                Vector2 n1 = new Vector2(e1.y, -e1.x);
                Vector2 n2 = new Vector2(e2.y, -e2.x);
                Vector2 bis = (n1 + n2);
                if (bis.sqrMagnitude < 1e-4f) bis = n1;
                bis.Normalize();
                float cosHalf = Mathf.Max(0.45f, Vector2.Dot(bis, n1));
                result.Add(curr + bis * (offsetMeters / cosHalf));
            }
            return result;
        }

        private static int FindNearestEdgeIndex(List<Vector2> pts, Vector2 target)
        {
            int bestIdx = 0;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 mid = 0.5f * (pts[i] + pts[(i + 1) % pts.Count]);
                float dSq = (mid - target).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, int layer)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void CreateBatchedMesh(Transform parent, string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris, Material mat, int layer)
        {
            if (verts.Count < 4 || tris.Count < 3) return;
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            var mesh = new Mesh
            {
                name = name,
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32,
                vertices = verts.ToArray(),
                uv = uvs.ToArray(),
                triangles = tris.ToArray()
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (!name.Contains("SquareWire"))
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                mc.convex = false;
            }
        }

        private static void AddOrientedBox(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 center, Vector3 fwd, Vector3 right, float width, float height, float depth)
        {
            Vector3 hx = right * (width * 0.5f);
            Vector3 hy = Vector3.up * (height * 0.5f);
            Vector3 hz = fwd * (depth * 0.5f);

            AddQuad(verts, uvs, tris, center - hx + hy - hz, center - hx + hy + hz, center + hx + hy + hz, center + hx + hy - hz);
            AddQuad(verts, uvs, tris, center - hx - hy - hz, center - hx - hy + hz, center - hx + hy + hz, center - hx + hy - hz);
            AddQuad(verts, uvs, tris, center + hx + hy - hz, center + hx + hy + hz, center + hx - hy + hz, center + hx - hy - hz);
            AddQuad(verts, uvs, tris, center - hx - hy + hz, center + hx - hy + hz, center + hx + hy + hz, center - hx + hy + hz);
            AddQuad(verts, uvs, tris, center + hx - hy - hz, center - hx - hy - hz, center - hx + hy - hz, center + hx + hy - hz);
        }

        private static void AddQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }
    }
}
