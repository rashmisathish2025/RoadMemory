using UnityEngine;

namespace RoadMemory.Runtime
{
    /// <summary>
    /// Optimises campus rendering at scene load without altering visual quality:
    /// enables GPU instancing on shared materials, combines static campus geometry
    /// via StaticBatchingUtility to slash Batches and SetPass calls, and clamps
    /// excessive camera far-clip distance.
    /// </summary>
    public static class CampusRenderOptimizer
    {
        private static readonly string[] StaticRootNames =
        {
            "Buildings",
            "Roads",
            "GreenSpaces",
            "CampusBoundaryWalls",
            "CampusInfrastructure",
            "CampusGround",
            "VIT_Lake_SecurityFence",
            "RailwayCorridor",
            "Subways",
            "SpeedBreakers",
            "MainEntranceGate"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            OptimizeSceneRendering();
        }

        public static void OptimizeSceneRendering()
        {
            int combinedRoots = 0;
            int instancedMats = 0;

            foreach (var rootName in StaticRootNames)
            {
                var root = GameObject.Find(rootName);
                if (root == null) continue;

                // Enable GPU instancing on all materials in static roots
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null) continue;
                    var mats = mr.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] != null && !mats[i].enableInstancing)
                        {
                            mats[i].enableInstancing = true;
                            instancedMats++;
                        }
                    }
                }

                StaticBatchingUtility.Combine(root);
                combinedRoots++;
            }

            if (Camera.main != null)
            {
                Camera.main.useOcclusionCulling = true;
                if (Camera.main.farClipPlane > 1000f)
                    Camera.main.farClipPlane = 1000f;
            }

            Debug.Log($"[CampusRenderOptimizer] Combined {combinedRoots} static campus roots, enabled GPU instancing on {instancedMats} materials.");
        }
    }
}
