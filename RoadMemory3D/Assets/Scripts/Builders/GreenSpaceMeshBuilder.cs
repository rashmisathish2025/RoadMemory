using System.Collections.Generic;
using RoadMemory.Data;
using RoadMemory.Geometry;
using UnityEngine;

namespace RoadMemory.Builders
{
    /// <summary>
    /// Builds 3D ground-plane meshes for mapped OSM green spaces (preserving holes).
    /// </summary>
    public static class GreenSpaceMeshBuilder
    {
        public static GameObject CreateGreenSpaceObject(
            GreenSpaceJson green,
            Transform parent,
            Material material,
            int layer
        )
        {
            if (green.footprint == null || green.footprint.Length < 3)
            {
                return null;
            }

            var capVerts = new List<Vector2>();
            int[] tris;
            if (green.roof_vertices != null && green.roof_vertices.Length >= 3 &&
                green.roof_triangles != null && green.roof_triangles.Length >= 3)
            {
                foreach (var rv in green.roof_vertices) capVerts.Add(new Vector2(rv.x_m, rv.z_m));
                tris = green.roof_triangles;
            }
            else
            {
                var rawPts = new List<Vector2>(green.footprint.Length);
                for (int i = 0; i < green.footprint.Length; i++) rawPts.Add(new Vector2(green.footprint[i].x_m, green.footprint[i].z_m));
                List<Vector2> outerCCW = PolygonTriangulator.CleanRing(rawPts, wantCCW: true);
                if (outerCCW.Count < 3) return null;
                var holesCW = new List<List<Vector2>>();
                if (green.holes != null)
                {
                    foreach (var hObj in green.holes)
                    {
                        if (hObj?.points == null || hObj.points.Length < 3) continue;
                        var rawHole = new List<Vector2>(hObj.points.Length);
                        foreach (var hp in hObj.points) rawHole.Add(new Vector2(hp.x_m, hp.z_m));
                        var cleaned = PolygonTriangulator.CleanRing(rawHole, wantCCW: false);
                        if (cleaned.Count >= 3) holesCW.Add(cleaned);
                    }
                }
                capVerts.AddRange(PolygonTriangulator.MergeHolesIntoOuterRing(outerCCW, holesCW));
                tris = PolygonTriangulator.Triangulate(capVerts);
            }
            if (tris.Length < 3) return null;

            var vertices = new Vector3[capVerts.Count];
            var uvs = new Vector2[capVerts.Count];
            for (int i = 0; i < capVerts.Count; i++)
            {
                vertices[i] = new Vector3(capVerts[i].x, 0.015f, capVerts[i].y);
                uvs[i] = new Vector2(capVerts[i].x * 0.08f, capVerts[i].y * 0.08f);
            }

            var unityTris = new int[tris.Length];
            for (int t = 0; t < tris.Length; t += 3)
            {
                unityTris[t] = tris[t];
                unityTris[t + 1] = tris[t + 2];
                unityTris[t + 2] = tris[t + 1];
            }

            Mesh mesh = new Mesh
            {
                name = $"Mesh_{green.infra_id}",
                vertices = vertices,
                uv = uvs,
                triangles = unityTris,
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(green.infra_id);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<GreenSpaceData>().Initialize(green);
            return go;
        }
    }
}
