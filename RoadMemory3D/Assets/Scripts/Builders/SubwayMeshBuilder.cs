using System.Collections.Generic;
using RoadMemory.Data;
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

            float depth = passage.depth_m < -1f ? passage.depth_m : -3.6f;
            float halfW = Mathf.Max(1.4f, passage.width_m * 0.5f);
            float clearH = 3.2f;
            float rampLen = Mathf.Min(16f, totalLen * 0.28f);

            var floorPts = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float d = cumDist[i];
                float y;
                if (d < rampLen)
                    y = Mathf.Lerp(0f, depth, d / rampLen);
                else if (d > totalLen - rampLen)
                    y = Mathf.Lerp(0f, depth, (totalLen - d) / rampLen);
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
                // Left wall (facing inward)
                AddQuad(verts, uvs, tris,
                    p0 - right * halfW, p0 - right * halfW + Vector3.up * clearH,
                    p1 - right * halfW + Vector3.up * clearH, p1 - right * halfW);
                // Right wall (facing inward)
                AddQuad(verts, uvs, tris,
                    p0 + right * halfW, p1 + right * halfW,
                    p1 + right * halfW + Vector3.up * clearH, p0 + right * halfW + Vector3.up * clearH);

                // Covered roof slab on underground section (where floor <= depth * 0.75)
                if (p0.y <= depth * 0.75f && p1.y <= depth * 0.75f)
                {
                    Vector3 r0L = p0 - right * halfW + Vector3.up * clearH;
                    Vector3 r1L = p1 - right * halfW + Vector3.up * clearH;
                    Vector3 r1R = p1 + right * halfW + Vector3.up * clearH;
                    Vector3 r0R = p0 + right * halfW + Vector3.up * clearH;
                    // Underside + topside of roof slab
                    AddQuad(verts, uvs, tris, r0L, r0R, r1R, r1L);
                    AddQuad(verts, uvs, tris, r0L + Vector3.up * 0.35f, r1L + Vector3.up * 0.35f, r1R + Vector3.up * 0.35f, r0R + Vector3.up * 0.35f);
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

            // Entrance & Exit Portal Arches
            CreatePortalMarker(go.transform, floorPts[0], (floorPts[1] - floorPts[0]).normalized, halfW, portalMat, layer, "EntrancePortal");
            CreatePortalMarker(go.transform, floorPts[n - 1], (floorPts[n - 1] - floorPts[n - 2]).normalized, halfW, portalMat, layer, "ExitPortal");

            // Interior tunnel point light at midpoint
            Vector3 mid = floorPts[n / 2] + Vector3.up * (clearH - 0.5f);
            var lightGo = new GameObject("TunnelLight") { layer = layer };
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.position = mid;
            var ptLight = lightGo.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = new Color(1.0f, 0.92f, 0.75f);
            ptLight.intensity = 2.2f;
            ptLight.range = 24f;

            return go;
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
