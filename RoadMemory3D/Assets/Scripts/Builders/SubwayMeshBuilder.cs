using System.Collections.Generic;
using RoadMemory.Data;
using TMPro;
using UnityEngine;

namespace RoadMemory.Builders
{
    /// <summary>
    /// Builds actual 3D underground subways (approaches, tunnel floor/walls/roof, portals, lights),
    /// staircases, covered walkways, and the surface railway track passing above S1-S4.
    /// </summary>
    public static class SubwayMeshBuilder
    {
        public static GameObject CreateUndergroundPassage(
            SubwayPassageJson passage,
            Transform parent,
            Material concreteMat,
            Material portalMat,
            int layer
        )
        {
            if (passage.waypoints == null || passage.waypoints.Length < 2) return null;

            if (passage.feature_id == "SUBWAY_412268150")
            {
                return CreateTTTunnelWithStaircases(passage, parent, concreteMat, portalMat, layer);
            }

            var rawPts = new List<Vector3>(passage.waypoints.Length);
            foreach (var wp in passage.waypoints)
            {
                Vector3 p = new Vector3(wp.x_m, 0f, wp.z_m);
                if (rawPts.Count == 0 || Vector3.SqrMagnitude(p - rawPts[rawPts.Count - 1]) > 0.01f)
                    rawPts.Add(p);
            }
            if (rawPts.Count < 2) return null;

            // Subdivide into >= 6 segments so entrance/exit ramps descend smoothly from 0m to depth_m
            var pts = SubdividePolyline(rawPts, 8.0f);
            int n = pts.Count;
            float totalLen = 0f;
            var cumDist = new float[n];
            for (int i = 1; i < n; i++)
            {
                totalLen += Vector3.Distance(pts[i - 1], pts[i]);
                cumDist[i] = totalLen;
            }
            if (totalLen < 1f) return null;

            float depth = passage.depth_m < -1f ? Mathf.Min(passage.depth_m, -4.4f) : -4.4f;
            float halfW = Mathf.Max(1.6f, passage.width_m * 0.5f);
            float clearH = 4.1f;
            float rampLen = Mathf.Min(24f, totalLen * 0.30f);

            var floorPts = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float d = cumDist[i];
                float y;
                if (d < rampLen)
                    y = Mathf.Lerp(0f, depth, Mathf.SmoothStep(0f, 1f, d / rampLen));
                else if (d > totalLen - rampLen)
                    y = Mathf.Lerp(0f, depth, Mathf.SmoothStep(0f, 1f, (totalLen - d) / rampLen));
                else
                    y = depth;
                floorPts[i] = new Vector3(pts[i].x, y, pts[i].z);
            }

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = floorPts[i];
                Vector3 p1 = floorPts[i + 1];
                Vector3 dir = new Vector3(p1.x - p0.x, 0f, p1.z - p0.z).normalized;
                if (dir.sqrMagnitude < 1e-4f) continue;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);

                // Floor quad
                AddQuad(verts, uvs, tris,
                    p0 - right * halfW, p1 - right * halfW, p1 + right * halfW, p0 + right * halfW);

                // Side drainage / safety curb ledges along both walls
                for (int side = -1; side <= 1; side += 2)
                {
                    float inner = halfW - 0.38f;
                    Vector3 c0 = p0 + right * (side * inner);
                    Vector3 c1 = p1 + right * (side * inner);
                    Vector3 e0 = p0 + right * (side * halfW);
                    Vector3 e1 = p1 + right * (side * halfW);
                    if (side < 0)
                        AddQuad(verts, uvs, tris, e0 + Vector3.up * 0.18f, e1 + Vector3.up * 0.18f, c1 + Vector3.up * 0.18f, c0 + Vector3.up * 0.18f);
                    else
                        AddQuad(verts, uvs, tris, c0 + Vector3.up * 0.18f, c1 + Vector3.up * 0.18f, e1 + Vector3.up * 0.18f, e0 + Vector3.up * 0.18f);
                }

                // Retaining walls rising up to surface y = 0.25m on ramps, or clearH in tunnel
                float wallTop0 = Mathf.Max(p0.y + clearH, 0.25f);
                float wallTop1 = Mathf.Max(p1.y + clearH, 0.25f);
                // Left wall (facing inward)
                AddQuad(verts, uvs, tris,
                    p0 - right * halfW, new Vector3(p0.x, wallTop0, p0.z) - right * halfW,
                    new Vector3(p1.x, wallTop1, p1.z) - right * halfW, p1 - right * halfW);
                // Right wall (facing inward)
                AddQuad(verts, uvs, tris,
                    p0 + right * halfW, p1 + right * halfW,
                    new Vector3(p1.x, wallTop1, p1.z) + right * halfW, new Vector3(p0.x, wallTop0, p0.z) + right * halfW);

                // Covered reinforced-concrete roof slab on underground section (where floor <= depth * 0.65)
                if (p0.y <= depth * 0.65f && p1.y <= depth * 0.65f)
                {
                    Vector3 r0L = p0 - right * halfW + Vector3.up * clearH;
                    Vector3 r1L = p1 - right * halfW + Vector3.up * clearH;
                    Vector3 r1R = p1 + right * halfW + Vector3.up * clearH;
                    Vector3 r0R = p0 + right * halfW + Vector3.up * clearH;
                    AddQuad(verts, uvs, tris, r0L, r0R, r1R, r1L);
                    AddQuad(verts, uvs, tris, r0L + Vector3.up * 0.45f, r1L + Vector3.up * 0.45f, r1R + Vector3.up * 0.45f, r0R + Vector3.up * 0.45f);
                }
            }

            Mesh mesh = new Mesh
            {
                name = $"Mesh_{passage.feature_id}",
                vertices = verts.ToArray(),
                uv = uvs.ToArray(),
                triangles = tris.ToArray(),
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(passage.feature_id) { layer = layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = concreteMat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<SubwayPassageData>().Initialize(passage);

            // Entrance & Exit Portal Arches + Signboards for verified Main & SMV Subways
            Vector3 startDir = (floorPts[1] - floorPts[0]).normalized;
            Vector3 endDir = (floorPts[n - 1] - floorPts[n - 2]).normalized;
            CreatePortalMarker(go.transform, floorPts[0], startDir, halfW, portalMat, layer, "EntrancePortal");
            CreatePortalMarker(go.transform, floorPts[n - 1], endDir, halfW, portalMat, layer, "ExitPortal");

            string labelText = null;
            if (passage.feature_id == "SUBWAY_1259738116" || passage.feature_id == "SUBWAY_1543129933")
                labelText = "<b>MAIN SUBWAY</b>\n<size=72%>PRP TO S/T BLOCK</size>";
            else if (passage.feature_id == "SUBWAY_443998174")
                labelText = "<b>SMV SUBWAY</b>\n<size=72%>UNDERGROUND PASSAGE</size>";

            if (!string.IsNullOrEmpty(labelText))
            {
                CreateSubwaySignboard(go.transform, floorPts[0] + Vector3.up * 4.2f, startDir, labelText, portalMat, layer, "Sign_Entrance");
                CreateSubwaySignboard(go.transform, floorPts[n - 1] + Vector3.up * 4.2f, -endDir, labelText, portalMat, layer, "Sign_Exit");
            }

            // Three interior tunnel ceiling lights (entrance, midpoint, exit of covered section)
            int[] lightIndices = { n / 3, n / 2, (2 * n) / 3 };
            foreach (int li in lightIndices)
            {
                Vector3 lp = floorPts[Mathf.Clamp(li, 0, n - 1)] + Vector3.up * (clearH - 0.35f);
                var lightGo = new GameObject($"TunnelLight_{li}") { layer = layer };
                lightGo.transform.SetParent(go.transform, false);
                lightGo.transform.position = lp;
                var ptLight = lightGo.AddComponent<Light>();
                ptLight.type = LightType.Point;
                ptLight.color = new Color(1.0f, 0.92f, 0.75f);
                ptLight.intensity = 4.5f;
                ptLight.range = 24f;
            }

            return go;
        }

        private static GameObject CreateTTTunnelWithStaircases(
            SubwayPassageJson passage,
            Transform parent,
            Material concreteMat,
            Material portalMat,
            int layer
        )
        {
            // S2 — TT Tunnel: x = 485.7, z = 159.8 (South/TT) to z = 200.8 (North/K Block)
            Vector3 pStart = new Vector3(passage.waypoints[0].x_m, 0f, passage.waypoints[0].z_m);
            Vector3 pEnd = new Vector3(passage.waypoints[passage.waypoints.Length - 1].x_m, 0f, passage.waypoints[passage.waypoints.Length - 1].z_m);
            float totalLen = Vector3.Distance(pStart, pEnd);
            if (totalLen < 10f) return null;

            Vector3 dir = (pEnd - pStart).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);

            var root = new GameObject(passage.feature_id) { layer = layer };
            root.transform.SetParent(parent, false);
            root.transform.position = pStart;
            root.transform.rotation = rot;
            root.AddComponent<SubwayPassageData>().Initialize(passage);

            const float depth = -4.2f;
            const float clearH = 4.0f;
            const float roadHalfW = 2.6f;     // 5.2m central vehicle road
            const float totalHalfW = 5.4f;    // includes separated 2.2m staircase/walkway bays on both sides
            float rampLen = Mathf.Min(13.5f, totalLen * 0.32f);

            // 1. Central Underground Vehicle Road (descending ramp -> tunnel beneath railway -> ascending ramp)
            int roadSegs = 12;
            var roadVerts = new List<Vector3>();
            var roadUvs = new List<Vector2>();
            var roadTris = new List<int>();
            Vector3 prevCenter = Vector3.zero;

            for (int i = 0; i <= roadSegs; i++)
            {
                float d = (totalLen * i) / roadSegs;
                float y;
                if (d < rampLen) y = Mathf.Lerp(0f, depth, Mathf.SmoothStep(0f, 1f, d / rampLen));
                else if (d > totalLen - rampLen) y = Mathf.Lerp(0f, depth, Mathf.SmoothStep(0f, 1f, (totalLen - d) / rampLen));
                else y = depth;

                Vector3 curr = new Vector3(0f, y, d);
                if (i > 0)
                {
                    AddQuad(roadVerts, roadUvs, roadTris,
                        prevCenter + new Vector3(-roadHalfW, 0f, 0f),
                        curr + new Vector3(-roadHalfW, 0f, 0f),
                        curr + new Vector3(roadHalfW, 0f, 0f),
                        prevCenter + new Vector3(roadHalfW, 0f, 0f));

                    // Outer concrete retaining walls at +-totalHalfW
                    float wallTopPrev = Mathf.Max(prevCenter.y + clearH, 0.30f);
                    float wallTopCurr = Mathf.Max(curr.y + clearH, 0.30f);
                    AddQuad(roadVerts, roadUvs, roadTris,
                        new Vector3(-totalHalfW, prevCenter.y, prevCenter.z),
                        new Vector3(-totalHalfW, wallTopPrev, prevCenter.z),
                        new Vector3(-totalHalfW, wallTopCurr, curr.z),
                        new Vector3(-totalHalfW, curr.y, curr.z));
                    AddQuad(roadVerts, roadUvs, roadTris,
                        new Vector3(totalHalfW, prevCenter.y, prevCenter.z),
                        new Vector3(totalHalfW, curr.y, curr.z),
                        new Vector3(totalHalfW, wallTopCurr, curr.z),
                        new Vector3(totalHalfW, wallTopPrev, prevCenter.z));

                    // Tunnel ceiling slab beneath the railway corridor (middle underground section)
                    if (prevCenter.y <= depth * 0.65f && curr.y <= depth * 0.65f)
                    {
                        AddQuad(roadVerts, roadUvs, roadTris,
                            new Vector3(-totalHalfW, clearH + depth, prevCenter.z),
                            new Vector3(totalHalfW, clearH + depth, prevCenter.z),
                            new Vector3(totalHalfW, clearH + depth, curr.z),
                            new Vector3(-totalHalfW, clearH + depth, curr.z));
                        AddQuad(roadVerts, roadUvs, roadTris,
                            new Vector3(-totalHalfW, clearH + depth + 0.45f, prevCenter.z),
                            new Vector3(-totalHalfW, clearH + depth + 0.45f, curr.z),
                            new Vector3(totalHalfW, clearH + depth + 0.45f, curr.z),
                            new Vector3(totalHalfW, clearH + depth + 0.45f, prevCenter.z));
                    }
                }
                prevCenter = curr;
            }

            var mesh = new Mesh
            {
                name = $"Mesh_{passage.feature_id}_TT",
                vertices = roadVerts.ToArray(),
                uv = roadUvs.ToArray(),
                triangles = roadTris.ToArray()
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = concreteMat;
            root.AddComponent<MeshCollider>().sharedMesh = mesh;

            // 2. Pedestrian Staircases on BOTH sides (West & East side bays, z = 0..rampLen & totalLen-rampLen..totalLen)
            // Separated safely from the central 5.2m vehicle road by concrete safety curbs!
            for (int side = -1; side <= 1; side += 2)
            {
                float bayCenterX = side * (roadHalfW + 1.35f); // +-3.95m
                float bayWidth = 2.1f;

                // Safety separator curb dividing central road from pedestrian walkway/stairs
                float innerWallX = side * (roadHalfW + 0.18f);
                CreateLocalBox(root.transform, $"RoadBarrierCurb_{side}", new Vector3(innerWallX, depth + 0.45f, totalLen * 0.5f), new Vector3(0.32f, 0.90f, totalLen - 2f), portalMat, layer);

                // Underground flat pedestrian walkway floor inside tunnel
                float tunnelWalkLen = Mathf.Max(2f, totalLen - 2f * rampLen);
                CreateLocalBox(root.transform, $"UndergroundWalkway_{side}", new Vector3(bayCenterX, depth - 0.1f, totalLen * 0.5f), new Vector3(bayWidth, 0.2f, tunnelWalkLen + 0.5f), concreteMat, layer);

                // Descending staircase at Start (TT side) & Ascending staircase at End (Hostel side)
                BuildDetailedStairFlight(root.transform, $"Stairs_Start_{side}", bayCenterX, bayWidth, 0f, rampLen, 0f, depth, concreteMat, portalMat, layer);
                BuildDetailedStairFlight(root.transform, $"Stairs_End_{side}", bayCenterX, bayWidth, totalLen - rampLen, totalLen, depth, 0f, concreteMat, portalMat, layer);
            }

            // 3. TT TUNNEL Entrance & Exit Signboards + Warm Tunnel Ceiling Lights
            CreateSubwaySignboard(root.transform, pStart + Vector3.up * 4.1f, dir, "<b>TT TUNNEL</b>\n<size=72%>STAIRS + CENTRAL ROAD</size>", portalMat, layer, "Sign_TT_Start");
            CreateSubwaySignboard(root.transform, pEnd + Vector3.up * 4.1f, -dir, "<b>TT TUNNEL</b>\n<size=72%>STAIRS + CENTRAL ROAD</size>", portalMat, layer, "Sign_TT_End");

            for (int l = 0; l < 3; l++)
            {
                float lz = Mathf.Lerp(rampLen + 2f, totalLen - rampLen - 2f, l / 2f);
                var lightGo = new GameObject($"TT_TunnelLight_{l}") { layer = layer };
                lightGo.transform.SetParent(root.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, depth + clearH - 0.35f, lz);
                var pt = lightGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.92f, 0.75f);
                pt.intensity = 4.5f;
                pt.range = 20f;
            }

            return root;
        }

        private static void BuildDetailedStairFlight(
            Transform parent,
            string name,
            float centerX,
            float width,
            float zStart,
            float zEnd,
            float yStart,
            float yEnd,
            Material stepMat,
            Material railMat,
            int layer
        )
        {
            var flight = new GameObject(name) { layer = layer };
            flight.transform.SetParent(parent, false);

            const int steps = 14;
            float dz = (zEnd - zStart) / steps;
            float dy = (yEnd - yStart) / steps;
            float stepHeight = Mathf.Abs(dy) + 0.08f;

            for (int s = 0; s < steps; s++)
            {
                float sz = zStart + (s + 0.5f) * dz;
                float sy = yStart + (s + 0.5f) * dy;
                CreateLocalBox(flight.transform, $"Step_{s}", new Vector3(centerX, sy - 0.05f, sz), new Vector3(width, stepHeight, Mathf.Abs(dz) * 1.05f), stepMat, layer);
            }

            // Metal handrails along both sides of the staircase
            float len = Vector3.Distance(new Vector3(0f, yStart, zStart), new Vector3(0f, yEnd, zEnd));
            float midZ = 0.5f * (zStart + zEnd);
            float midY = 0.5f * (yStart + yEnd) + 0.95f;
            float pitch = Mathf.Atan2(yStart - yEnd, zEnd - zStart) * Mathf.Rad2Deg;

            for (int side = -1; side <= 1; side += 2)
            {
                float rx = centerX + side * (width * 0.46f);
                var rail = CreateLocalBox(flight.transform, $"Handrail_{side}", new Vector3(rx, midY, midZ), new Vector3(0.08f, 0.08f, len), railMat, layer);
                rail.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                // Start, mid, end handrail posts
                CreateLocalBox(flight.transform, $"PostA_{side}", new Vector3(rx, yStart + 0.48f, zStart + 0.2f), new Vector3(0.08f, 0.96f, 0.08f), railMat, layer);
                CreateLocalBox(flight.transform, $"PostM_{side}", new Vector3(rx, 0.5f * (yStart + yEnd) + 0.48f, midZ), new Vector3(0.08f, 0.96f, 0.08f), railMat, layer);
                CreateLocalBox(flight.transform, $"PostB_{side}", new Vector3(rx, yEnd + 0.48f, zEnd - 0.2f), new Vector3(0.08f, 0.96f, 0.08f), railMat, layer);
            }
        }

        private static GameObject CreateLocalBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, int layer)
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

        private static void CreateSubwaySignboard(Transform parent, Vector3 pos, Vector3 forward, string text, Material boardMat, int layer, string name)
        {
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            var sign = new GameObject(name) { layer = layer };
            sign.transform.SetParent(parent, false);
            sign.transform.position = pos;
            sign.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "SignPlate";
            plate.layer = layer;
            plate.transform.SetParent(sign.transform, false);
            plate.transform.localScale = new Vector3(6.8f, 1.45f, 0.22f);
            if (boardMat != null) plate.GetComponent<MeshRenderer>().sharedMaterial = boardMat;
            Object.DestroyImmediate(plate.GetComponent<Collider>());

            for (int side = 0; side < 2; side++)
            {
                var tGo = new GameObject($"Text_{side}") { layer = layer };
                tGo.transform.SetParent(sign.transform, false);
                tGo.transform.localPosition = new Vector3(0f, 0f, side == 0 ? -0.14f : 0.14f);
                tGo.transform.localRotation = side == 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                var tmp = tGo.AddComponent<TextMeshPro>();
                var fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                if (fontAsset != null) tmp.font = fontAsset;
                tmp.rectTransform.sizeDelta = new Vector2(6.4f, 1.25f);
                tmp.text = text;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 1.5f;
                tmp.fontSizeMax = 4.8f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = Color.white;
            }
        }

        public static GameObject CreateStaircaseOrRamp(
            SubwayStepsJson steps,
            Transform parent,
            Material stairMat,
            int layer
        )
        {
            if (steps.waypoints == null || steps.waypoints.Length < 2) return null;
            var p0 = new Vector3(steps.waypoints[0].x_m, 0f, steps.waypoints[0].z_m);
            var p1 = new Vector3(steps.waypoints[steps.waypoints.Length - 1].x_m, steps.layer == "-1" ? -3.4f : 0f, steps.waypoints[steps.waypoints.Length - 1].z_m);
            Vector3 mid = (p0 + p1) * 0.5f;
            float len = Vector3.Distance(p0, p1);
            if (len < 0.5f) return null;

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = steps.feature_id;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.position = mid;
            go.transform.LookAt(p1);
            go.transform.localScale = new Vector3(2.4f, 0.35f, len);
            go.GetComponent<MeshRenderer>().sharedMaterial = stairMat;
            return go;
        }

        public static GameObject CreateCoveredWalkway(
            CoveredWalkwayJson walkway,
            Transform parent,
            Material canopyMat,
            int layer
        )
        {
            if (walkway.waypoints == null || walkway.waypoints.Length < 2) return null;
            var root = new GameObject(walkway.feature_id) { layer = layer };
            root.transform.SetParent(parent, false);

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const float halfW = 1.25f;
            const float roofH = 2.9f;

            for (int i = 0; i < walkway.waypoints.Length - 1; i++)
            {
                Vector3 a = new Vector3(walkway.waypoints[i].x_m, roofH, walkway.waypoints[i].z_m);
                Vector3 b = new Vector3(walkway.waypoints[i + 1].x_m, roofH, walkway.waypoints[i + 1].z_m);
                Vector3 dir = (b - a).normalized;
                if (dir.sqrMagnitude < 1e-4f) continue;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                AddQuad(verts, uvs, tris, a - right * halfW, b - right * halfW, b + right * halfW, a + right * halfW);
            }

            if (verts.Count >= 4)
            {
                var mesh = new Mesh { name = $"Mesh_{walkway.feature_id}", vertices = verts.ToArray(), uv = uvs.ToArray(), triangles = tris.ToArray() };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                root.AddComponent<MeshRenderer>().sharedMaterial = canopyMat;
            }
            return root;
        }

        public static GameObject CreateRailwayTrack(
            RailwayTrackJson track,
            Transform parent,
            Material railMat,
            int layer
        )
        {
            if (track.waypoints == null || track.waypoints.Length < 2) return null;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const float halfW = 2.2f;
            const float y = 0.22f;

            for (int i = 0; i < track.waypoints.Length - 1; i++)
            {
                Vector3 a = new Vector3(track.waypoints[i].x_m, y, track.waypoints[i].z_m);
                Vector3 b = new Vector3(track.waypoints[i + 1].x_m, y, track.waypoints[i + 1].z_m);
                Vector3 dir = (b - a).normalized;
                if (dir.sqrMagnitude < 1e-4f) continue;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                AddQuad(verts, uvs, tris, a - right * halfW, b - right * halfW, b + right * halfW, a + right * halfW);
            }

            var mesh = new Mesh { name = $"Mesh_Rail_{track.osm_id}", vertices = verts.ToArray(), uv = uvs.ToArray(), triangles = tris.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject($"Railway_{track.osm_id}") { layer = layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = railMat;
            return go;
        }

        private static void CreatePortalMarker(
            Transform parent,
            Vector3 pos,
            Vector3 dir,
            float halfW,
            Material mat,
            int layer,
            string portalName
        )
        {
            var portal = new GameObject(portalName) { layer = layer };
            portal.transform.SetParent(parent, false);
            portal.transform.position = pos;
            if (dir.sqrMagnitude > 1e-4f) portal.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z));

            for (int side = -1; side <= 1; side += 2)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.layer = layer;
                p.transform.SetParent(portal.transform, false);
                p.transform.localPosition = new Vector3(side * (halfW + 0.25f), 1.4f, 0f);
                p.transform.localScale = new Vector3(0.45f, 2.8f, 0.5f);
                p.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lintel.layer = layer;
            lintel.transform.SetParent(portal.transform, false);
            lintel.transform.localPosition = new Vector3(0f, 2.9f, 0f);
            lintel.transform.localScale = new Vector3((halfW + 0.5f) * 2f, 0.5f, 0.6f);
            lintel.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static List<Vector3> SubdividePolyline(List<Vector3> pts, float maxStep)
        {
            var outPts = new List<Vector3> { pts[0] };
            for (int i = 0; i < pts.Count - 1; i++)
            {
                float dist = Vector3.Distance(pts[i], pts[i + 1]);
                int steps = Mathf.Max(1, Mathf.CeilToInt(dist / maxStep));
                for (int s = 1; s <= steps; s++)
                    outPts.Add(Vector3.Lerp(pts[i], pts[i + 1], s / (float)steps));
            }
            return outPts;
        }

        private static void AddQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(1f, 0f));
            tris.Add(idx + 0); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 3);
        }
    }
}
