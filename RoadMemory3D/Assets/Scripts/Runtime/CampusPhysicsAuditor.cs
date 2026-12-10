using RoadMemory.Data;
using RoadMemory.Vehicles;
using UnityEngine;

namespace RoadMemory.Runtime
{
    /// <summary>
    /// Audits and repairs physics colliders and vehicle Rigidbodies across the live
    /// VIT_Vellore_Campus scene at startup (and via Editor menu) so railings, fences,
    /// walls, trees, hazards, pedestrians, and all 15 vehicles have solid non-trigger
    /// collision volumes matching their visual geometry.
    /// </summary>
    public static class CampusPhysicsAuditor
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            AuditAndFixScenePhysics(logReport: true);
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("RoadMemory/Audit & Fix Scene Physics Colliders")]
        public static void MenuAuditAndFix()
        {
            AuditAndFixScenePhysics(logReport: true);
        }
#endif

        public static void AuditAndFixScenePhysics(bool logReport = false)
        {
            int fixedLakeFences = 0;
            int fixedRailings = 0;
            int fixedTrees = 0;
            int fixedHazards = 0;
            int fixedVehicles = 0;
            int fixedTriggers = 0;

            // 1. Lake perimeter fence rails (VIT_Lake_SecurityFence) - skip high-poly FenceSquareWire_Mesh for fast PhysX
            var lakeRoot = GameObject.Find("VIT_Lake_SecurityFence");
            if (lakeRoot != null)
            {
                foreach (var mf in lakeRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    if (mf.name.Contains("SquareWire"))
                    {
                        var wireMc = mf.GetComponent<MeshCollider>();
                        if (wireMc != null) Object.Destroy(wireMc);
                        continue;
                    }
                    var mc = mf.GetComponent<MeshCollider>();
                    if (mc == null)
                    {
                        mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        mc.convex = false;
                        fixedLakeFences++;
                    }
                    if (mc.isTrigger) { mc.isTrigger = false; fixedTriggers++; }
                    mc.enabled = true;
                }
            }

            // 2. Foodies perimeter & any railing/fence/guardrail segments without a continuous BoxCollider
            var allTransforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var tr in allTransforms)
            {
                if (tr == null) continue;
                string n = tr.name;

                if (n.StartsWith("Rail_") || n.Contains("Railing") || n.Contains("Guardrail") || n.Contains("FenceSpan"))
                {
                    if (tr.GetComponent<BoxCollider>() == null && tr.GetComponent<MeshCollider>() == null)
                    {
                        var renderers = tr.GetComponentsInChildren<Renderer>(false);
                        if (renderers.Length > 0)
                        {
                            Bounds b = renderers[0].bounds;
                            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                            var box = tr.gameObject.AddComponent<BoxCollider>();
                            box.center = tr.InverseTransformPoint(b.center);
                            Vector3 worldSize = b.size;
                            box.size = new Vector3(
                                Mathf.Max(0.22f, Mathf.Abs(Vector3.Dot(tr.right, worldSize))),
                                Mathf.Max(1.15f, worldSize.y),
                                Mathf.Max(0.22f, Mathf.Abs(Vector3.Dot(tr.forward, worldSize)))
                            );
                            box.isTrigger = false;
                            fixedRailings++;
                        }
                    }
                }
                else if (n.StartsWith("StylizedTree") || (n.Contains("Tree") && tr.GetComponentInChildren<Renderer>() != null && tr.GetComponent<Collider>() == null && tr.GetComponentInParent<RoadHazardData>() == null))
                {
                    var cap = tr.gameObject.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, 1.3f, 0f);
                    cap.radius = 0.25f;
                    cap.height = 2.6f;
                    cap.isTrigger = false;
                    fixedTrees++;
                }
            }

            // 3. Solid environment structures: CampusBoundaryWalls, Buildings, Subways, RailwayCorridor, MainEntranceGate
            string[] solidRoots = { "CampusBoundaryWalls", "Buildings", "Subways", "RailwayCorridor", "MainEntranceGate", "CampusInfrastructure" };
            foreach (var rootName in solidRoots)
            {
                var rootGo = GameObject.Find(rootName);
                if (rootGo == null) continue;
                foreach (var col in rootGo.GetComponentsInChildren<Collider>(true))
                {
                    if (col == null) continue;
                    if (col.GetComponent<SubwayPassageData>() != null) continue;
                    if (col.isTrigger) { col.isTrigger = false; fixedTriggers++; }
                    col.enabled = true;
                }
            }

            // 4. Hazards & Pedestrians: ensure solid non-trigger BoxCollider
            foreach (var h in Object.FindObjectsByType<RoadHazardData>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (h == null) continue;
                var col = h.GetComponent<BoxCollider>();
                if (col == null)
                {
                    col = h.gameObject.AddComponent<BoxCollider>();
                    col.center = new Vector3(0f, 0.75f, 0f);
                    col.size = new Vector3(2.4f, 1.6f, 2.4f);
                    fixedHazards++;
                }
                if (col.isTrigger) { col.isTrigger = false; fixedTriggers++; }
                col.enabled = true;
            }

            // 5. All 15 Vehicles: ensure BoxCollider (non-trigger) + Kinematic ContinuousSpeculative Rigidbody
            foreach (var driver in Object.FindObjectsByType<CarDriver>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (driver == null) continue;
                var col = driver.GetComponent<BoxCollider>();
                if (col == null)
                {
                    col = driver.gameObject.AddComponent<BoxCollider>();
                    col.center = new Vector3(0f, 0.75f, 0f);
                    col.size = new Vector3(driver.vehicleWidth, 1.5f, driver.vehicleLength);
                }
                if (col.isTrigger) { col.isTrigger = false; fixedTriggers++; }
                col.enabled = true;

                var rb = driver.GetComponent<Rigidbody>();
                if (rb == null)
                {
                    rb = driver.gameObject.AddComponent<Rigidbody>();
                    fixedVehicles++;
                }
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }

            if (logReport)
            {
                Debug.Log($"[CampusPhysicsAuditor] Physics audit complete — LakeFences:{fixedLakeFences}, Railings:{fixedRailings}, Trees:{fixedTrees}, Hazards:{fixedHazards}, VehicleRBs:{fixedVehicles}, TriggersCleared:{fixedTriggers}");
            }
        }
    }
}
