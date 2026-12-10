using System.Collections.Generic;
using RoadMemory.Data;
using RoadMemory.Geometry;
using TMPro;
using UnityEngine;

namespace RoadMemory.Builders
{
    /// <summary>
    /// Builds real OSM trees, gates, parking areas, crossings, speed breakers, bus stops, and water bodies.
    /// </summary>
    public static class InfrastructureBuilder
    {
        public static GameObject CreateTreePrefabTemplate(Material trunkMat, Material leafMat, int layer)
        {
            var root = new GameObject("StylizedTreePrefab");
            root.layer = layer;

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trunk.name = "Trunk";
            trunk.layer = layer;
            trunk.transform.SetParent(root.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            trunk.transform.localScale = new Vector3(0.65f, 3.6f, 0.65f);
            trunk.GetComponent<MeshRenderer>().sharedMaterial = trunkMat;
            Object.DestroyImmediate(trunk.GetComponent<Collider>());

            var canopyLow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            canopyLow.name = "CanopyLower";
            canopyLow.layer = layer;
            canopyLow.transform.SetParent(root.transform, false);
            canopyLow.transform.localPosition = new Vector3(0f, 4.3f, 0f);
            canopyLow.transform.localScale = new Vector3(3.4f, 2.2f, 3.4f);
            canopyLow.GetComponent<MeshRenderer>().sharedMaterial = leafMat;
            Object.DestroyImmediate(canopyLow.GetComponent<Collider>());

            var canopyTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            canopyTop.name = "CanopyUpper";
            canopyTop.layer = layer;
            canopyTop.transform.SetParent(root.transform, false);
            canopyTop.transform.localPosition = new Vector3(0f, 5.9f, 0f);
            canopyTop.transform.localScale = new Vector3(2.2f, 1.4f, 2.2f);
            canopyTop.GetComponent<MeshRenderer>().sharedMaterial = leafMat;
            Object.DestroyImmediate(canopyTop.GetComponent<Collider>());

            return root;
        }

        public static void BuildOutdoorSeatingNearFoodOutlets(
            BuildingsRoot buildingsRoot,
            Transform parent,
            Material woodMat,
            Material frameMat,
            int layer
        )
        {
            if (buildingsRoot?.buildings == null) return;
            foreach (var b in buildingsRoot.buildings)
            {
                if (b.identification_status != "verified") continue;
                string lower = (b.name ?? string.Empty).ToLowerInvariant();
                bool isFood = lower.Contains("food") || lower.Contains("canteen") || lower.Contains("chillout") ||
                              lower.Contains("bakery") || lower.Contains("cafeteria") || lower.Contains("bites");
                if (!isFood) continue;

                // Place 2 stylised outdoor table+bench sets just outside the outlet centroid
                for (int k = 0; k < 2; k++)
                {
                    float offsetX = (k == 0 ? -4.5f : 4.5f);
                    float offsetZ = -3.8f;
                    var tableRoot = new GameObject($"Seating_{b.building_id}_{k}") { layer = layer };
                    tableRoot.transform.SetParent(parent, false);
                    tableRoot.transform.position = new Vector3(b.unity_x_m + offsetX, 0f, b.unity_z_m + offsetZ);

                    var top = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    top.layer = layer;
                    top.transform.SetParent(tableRoot.transform, false);
                    top.transform.localPosition = new Vector3(0f, 0.78f, 0f);
                    top.transform.localScale = new Vector3(1.8f, 0.12f, 1.0f);
                    top.GetComponent<MeshRenderer>().sharedMaterial = woodMat;

                    var leg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    leg.layer = layer;
                    leg.transform.SetParent(tableRoot.transform, false);
                    leg.transform.localPosition = new Vector3(0f, 0.38f, 0f);
                    leg.transform.localScale = new Vector3(1.2f, 0.76f, 0.25f);
                    leg.GetComponent<MeshRenderer>().sharedMaterial = frameMat;

                    for (int side = -1; side <= 1; side += 2)
                    {
                        var bench = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        bench.layer = layer;
                        bench.transform.SetParent(tableRoot.transform, false);
                        bench.transform.localPosition = new Vector3(0f, 0.45f, side * 0.85f);
                        bench.transform.localScale = new Vector3(1.7f, 0.12f, 0.4f);
                        bench.GetComponent<MeshRenderer>().sharedMaterial = woodMat;
                    }
                }
            }
        }

        public static void BuildCampusStreetlights(
            RoadMasterRoot roadMaster,
            Transform parent,
            Material poleMat,
            Material lampMat,
            int layer
        )
        {
            if (roadMaster?.road_segments == null) return;
            int placed = 0;
            foreach (var seg in roadMaster.road_segments)
            {
                if (seg.waypoints == null || seg.waypoints.Length < 2) continue;
                bool isLitOrMain = seg.road_category == "main_road" ||
                                   (seg.attributes != null && seg.attributes.lit == "yes");
                if (!isLitOrMain) continue;

                var wp = seg.waypoints[seg.waypoints.Length / 2];
                var poleRoot = new GameObject($"Streetlight_{seg.road_segment_id}") { layer = layer };
                poleRoot.transform.SetParent(parent, false);
                poleRoot.transform.position = new Vector3(wp.x_m + 3.8f, 0f, wp.z_m);

                var pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pole.layer = layer;
                pole.transform.SetParent(poleRoot.transform, false);
                pole.transform.localPosition = new Vector3(0f, 2.75f, 0f);
                pole.transform.localScale = new Vector3(0.22f, 5.5f, 0.22f);
                pole.GetComponent<MeshRenderer>().sharedMaterial = poleMat;
                Object.DestroyImmediate(pole.GetComponent<Collider>());

                var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lamp.layer = layer;
                lamp.transform.SetParent(poleRoot.transform, false);
                lamp.transform.localPosition = new Vector3(-0.35f, 5.55f, 0f);
                lamp.transform.localScale = new Vector3(0.75f, 0.22f, 0.35f);
                lamp.GetComponent<MeshRenderer>().sharedMaterial = lampMat;
                Object.DestroyImmediate(lamp.GetComponent<Collider>());

                placed++;
                if (placed >= 160) break;
            }
        }

        public static int BuildTrees(
            TreesRoot treesRoot,
            Transform parent,
            GameObject treePrefab,
            int layer
        )
        {
            if (treesRoot?.trees == null) return 0;
            int count = 0;
            for (int i = 0; i < treesRoot.trees.Length; i++)
            {
                var t = treesRoot.trees[i];
                var go = Object.Instantiate(treePrefab, parent);
                go.name = $"Tree_{i + 1:000}";
                go.layer = layer;
                go.transform.position = new Vector3(t.x_m, 0f, t.z_m);
                float s = t.scale > 0.2f ? t.scale : 1.0f;
                go.transform.localScale = new Vector3(s, s, s);
                count++;
            }
            return count;
        }

        public static void BuildTrafficCalming(
            InfraGroupJson group,
            Transform parent,
            Material speedBreakerMat,
            int layer
        )
        {
            if (group?.points == null) return;
            foreach (var p in group.points)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = p.infra_id;
                go.layer = layer;
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(p.x_m, 0.08f, p.z_m);
                go.transform.localScale = new Vector3(4.5f, 0.12f, 1.1f);
                go.GetComponent<MeshRenderer>().sharedMaterial = speedBreakerMat;
            }
        }

        public static void BuildCrossings(
            InfraGroupJson group,
            Transform parent,
            Material stripeMat,
            int layer
        )
        {
            if (group?.points == null) return;
            foreach (var p in group.points)
            {
                if (!p.subtype.Contains("crossing") && p.subtype != "uncontrolled" && p.subtype != "marked")
                {
                    continue;
                }
                var root = new GameObject(p.infra_id) { layer = layer };
                root.transform.SetParent(parent, false);
                root.transform.position = new Vector3(p.x_m, 0.06f, p.z_m);

                for (int s = -2; s <= 2; s++)
                {
                    var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    stripe.name = $"Stripe_{s + 2}";
                    stripe.layer = layer;
                    stripe.transform.SetParent(root.transform, false);
                    stripe.transform.localPosition = new Vector3(s * 0.7f, 0f, 0f);
                    stripe.transform.localScale = new Vector3(0.35f, 0.02f, 2.8f);
                    stripe.GetComponent<MeshRenderer>().sharedMaterial = stripeMat;
                    Object.DestroyImmediate(stripe.GetComponent<Collider>());
                }
            }
        }

        public static Vector3 ResolveRoadDirectionAtPoint(
            RoadMasterRoot roadMaster,
            string preferredSegmentId,
            Vector3 worldPos
        )
        {
            if (roadMaster?.road_segments == null || roadMaster.road_segments.Length == 0)
            {
                return Vector3.forward;
            }

            if (!string.IsNullOrEmpty(preferredSegmentId))
            {
                foreach (var seg in roadMaster.road_segments)
                {
                    if (seg.road_segment_id == preferredSegmentId && seg.waypoints != null && seg.waypoints.Length >= 2)
                    {
                        Vector3 dir = FindClosestSegmentTangent(seg.waypoints, worldPos, out _);
                        if (dir.sqrMagnitude > 0.001f) return dir;
                    }
                }
            }

            float bestDistSq = float.MaxValue;
            Vector3 bestDir = Vector3.forward;
            foreach (var seg in roadMaster.road_segments)
            {
                if (seg.waypoints == null || seg.waypoints.Length < 2) continue;
                Vector3 dir = FindClosestSegmentTangent(seg.waypoints, worldPos, out float distSq);
                if (distSq < bestDistSq && dir.sqrMagnitude > 0.001f)
                {
                    bestDistSq = distSq;
                    bestDir = dir;
                }
            }
            return bestDir;
        }

        private static Vector3 FindClosestSegmentTangent(WaypointData[] waypoints, Vector3 worldPos, out float bestDistSq)
        {
            bestDistSq = float.MaxValue;
            Vector3 bestDir = Vector3.forward;
            Vector2 p = new Vector2(worldPos.x, worldPos.z);

            for (int i = 0; i < waypoints.Length - 1; i++)
            {
                Vector2 a = new Vector2(waypoints[i].x_m, waypoints[i].z_m);
                Vector2 b = new Vector2(waypoints[i + 1].x_m, waypoints[i + 1].z_m);
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                if (lenSq < 0.0001f) continue;

                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
                Vector2 closest = a + t * ab;
                float dSq = (p - closest).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    Vector2 dir2 = ab.normalized;
                    bestDir = new Vector3(dir2.x, 0f, dir2.y);
                }
            }
            return bestDir;
        }

        public static void BuildGateStructures(
            GateStructureJson[] gateStructures,
            RoadMasterRoot roadMaster,
            Transform parent,
            Material gateMat,
            Material trimMat,
            Material signboardMat,
            int layer
        )
        {
            if (gateStructures == null) return;
            foreach (var gs in gateStructures)
            {
                Vector3 pos = new Vector3(gs.unity_x_m, 0f, gs.unity_z_m);
                Vector3 roadDir = ResolveRoadDirectionAtPoint(roadMaster, null, pos);
                bool isMainGate = (!string.IsNullOrEmpty(gs.name) && gs.name.ToLowerInvariant().Contains("main gate"))
                    || gs.building_id == "BLDG_1555145366";

                if (isMainGate)
                {
                    // Handled by MainEntranceBuilder.BuildAuthenticMainEntrance
                    continue;
                }
                else
                {
                    CreateSecondaryGateObject(gs.building_id, gs.name, pos, roadDir, parent, gateMat, trimMat, signboardMat, layer);
                }
            }
        }

        private static void CreateMainGateObject(
            string id,
            Vector3 pos,
            Vector3 roadDir,
            Transform parent,
            Material gateMat,
            Material trimMat,
            Material signboardMat,
            int layer
        )
        {
            var gateRoot = new GameObject(id) { layer = layer };
            gateRoot.transform.SetParent(parent, false);
            gateRoot.transform.position = pos;
            gateRoot.transform.rotation = Quaternion.LookRotation(roadDir, Vector3.up);

            float halfSpan = 7.2f;
            for (int side = -1; side <= 1; side += 2)
            {
                string sideName = side < 0 ? "Left" : "Right";
                CreateBlock(gateRoot.transform, $"PillarPlinth_{sideName}", new Vector3(side * halfSpan, 0.45f, 0f), new Vector3(2.6f, 0.9f, 2.6f), gateMat, layer);
                CreateBlock(gateRoot.transform, $"PillarShaft_{sideName}", new Vector3(side * halfSpan, 3.6f, 0f), new Vector3(2.0f, 5.4f, 2.0f), gateMat, layer);
                CreateBlock(gateRoot.transform, $"PillarCapital_{sideName}", new Vector3(side * halfSpan, 6.65f, 0f), new Vector3(2.5f, 0.7f, 2.5f), trimMat, layer);
                CreateBlock(gateRoot.transform, $"PillarCrown_{sideName}", new Vector3(side * halfSpan, 7.3f, 0f), new Vector3(1.2f, 0.6f, 1.2f), gateMat, layer);
            }

            CreateBlock(gateRoot.transform, "ArchBeam", new Vector3(0f, 6.2f, 0f), new Vector3(16.4f, 0.9f, 1.8f), gateMat, layer);
            CreateBlock(gateRoot.transform, "ArchCrown", new Vector3(0f, 7.1f, 0f), new Vector3(12.0f, 0.9f, 1.4f), trimMat, layer);

            for (int i = -2; i <= 2; i++)
            {
                CreateBlock(gateRoot.transform, $"Merlon_{i + 2}", new Vector3(i * 2.5f, 7.82f, 0f), new Vector3(0.95f, 0.55f, 1.15f), gateMat, layer);
            }

            CreateBlock(gateRoot.transform, "SignboardBacking", new Vector3(0f, 6.65f, 0f), new Vector3(9.6f, 1.45f, 1.92f), signboardMat, layer);
            CreateGateSignText(gateRoot.transform, "SignText_Front", "VIT VELLORE", new Vector3(0f, 6.65f, -0.98f), Quaternion.identity, 9.2f, new Color(0.98f, 0.85f, 0.35f), layer);
            CreateGateSignText(gateRoot.transform, "SignText_Back", "VIT VELLORE", new Vector3(0f, 6.65f, 0.98f), Quaternion.Euler(0f, 180f, 0f), 9.2f, new Color(0.98f, 0.85f, 0.35f), layer);
        }

        private static void CreateSecondaryGateObject(
            string id,
            string gateName,
            Vector3 pos,
            Vector3 roadDir,
            Transform parent,
            Material gateMat,
            Material trimMat,
            Material signboardMat,
            int layer
        )
        {
            var gateRoot = new GameObject(id) { layer = layer };
            gateRoot.transform.SetParent(parent, false);
            gateRoot.transform.position = pos;
            gateRoot.transform.rotation = Quaternion.LookRotation(roadDir, Vector3.up);

            float halfSpan = 4.2f;
            for (int side = -1; side <= 1; side += 2)
            {
                string sideName = side < 0 ? "Left" : "Right";
                CreateBlock(gateRoot.transform, $"PillarPlinth_{sideName}", new Vector3(side * halfSpan, 0.2f, 0f), new Vector3(1.1f, 0.4f, 1.1f), trimMat, layer);
                CreateBlock(gateRoot.transform, $"PillarShaft_{sideName}", new Vector3(side * halfSpan, 2.2f, 0f), new Vector3(0.8f, 3.6f, 0.8f), gateMat, layer);
                CreateBlock(gateRoot.transform, $"PillarCap_{sideName}", new Vector3(side * halfSpan, 4.17f, 0f), new Vector3(1.05f, 0.35f, 1.05f), trimMat, layer);
            }

            CreateBlock(gateRoot.transform, "GateArch", new Vector3(0f, 4.0f, 0f), new Vector3(9.4f, 0.65f, 0.9f), gateMat, layer);

            if (!string.IsNullOrEmpty(gateName) && gateName != "UNKNOWN")
            {
                CreateBlock(gateRoot.transform, "SignboardBacking", new Vector3(0f, 4.0f, 0f), new Vector3(4.6f, 0.8f, 0.96f), signboardMat, layer);
                CreateGateSignText(gateRoot.transform, "SignText_Front", gateName.ToUpperInvariant(), new Vector3(0f, 4.0f, -0.50f), Quaternion.identity, 4.2f, Color.white, layer);
                CreateGateSignText(gateRoot.transform, "SignText_Back", gateName.ToUpperInvariant(), new Vector3(0f, 4.0f, 0.50f), Quaternion.Euler(0f, 180f, 0f), 4.2f, Color.white, layer);
            }
        }

        private static GameObject CreateBlock(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, int layer)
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

        private static void CreateGateSignText(
            Transform parent,
            string name,
            string text,
            Vector3 localPos,
            Quaternion localRot,
            float fontSize,
            Color color,
            int layer
        )
        {
            var textGo = new GameObject(name) { layer = layer };
            textGo.transform.SetParent(parent, false);
            textGo.transform.localPosition = localPos;
            textGo.transform.localRotation = localRot;

            var tmp = textGo.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;

            var fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (fontAsset != null) tmp.font = fontAsset;

            var rt = textGo.GetComponent<RectTransform>();
            if (rt != null) rt.sizeDelta = new Vector2(10f, 2f);
        }

        public static void BuildGates(
            InfraGroupJson group,
            Transform parent,
            Material gateMat,
            int layer
        )
        {
            BuildGates(group, null, null, parent, gateMat, gateMat, gateMat, layer);
        }

        public static void BuildGates(
            InfraGroupJson group,
            RoadMasterRoot roadMaster,
            GateStructureJson[] existingGateStructures,
            Transform parent,
            Material gateMat,
            Material trimMat,
            Material signboardMat,
            int layer
        )
        {
            if (group?.points == null) return;
            foreach (var p in group.points)
            {
                if (!p.subtype.Contains("gate") && !p.subtype.Contains("bollard")) continue;
                Vector3 pos = new Vector3(p.x_m, 0f, p.z_m);

                if (p.subtype.Contains("bollard"))
                {
                    var bolRoot = new GameObject(p.infra_id) { layer = layer };
                    bolRoot.transform.SetParent(parent, false);
                    bolRoot.transform.position = pos;

                    var bol = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    bol.layer = layer;
                    bol.transform.SetParent(bolRoot.transform, false);
                    bol.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                    bol.transform.localScale = new Vector3(0.25f, 0.45f, 0.25f);
                    bol.GetComponent<MeshRenderer>().sharedMaterial = gateMat;
                    continue;
                }

                // Skip OSM barrier=gate points that sit right next to a named gate_structure (e.g. 3A Gate, Main Gate Portal)
                bool nearNamedGate = p.infra_id == "STREETLIGHTS_SAFETY_node_13164929550";
                if (!nearNamedGate && existingGateStructures != null)
                {
                    foreach (var gs in existingGateStructures)
                    {
                        float dSq = (gs.unity_x_m - pos.x) * (gs.unity_x_m - pos.x) + (gs.unity_z_m - pos.z) * (gs.unity_z_m - pos.z);
                        if (dSq < 30f * 30f)
                        {
                            nearNamedGate = true;
                            break;
                        }
                    }
                }
                if (nearNamedGate) continue;

                Vector3 roadDir = ResolveRoadDirectionAtPoint(roadMaster, p.nearest_road_segment_id, pos);
                CreateSecondaryGateObject(p.infra_id, p.name, pos, roadDir, parent, gateMat, trimMat, signboardMat, layer);
            }
        }

        public static void BuildFoodiesPerimeterAndSign(
            GreenSpaceJson foodiesGround,
            Transform parent,
            Material railingMat,
            Material signboardMat,
            int layer
        )
        {
            if (foodiesGround?.footprint == null || foodiesGround.footprint.Length < 4) return;

            var perimeterRoot = new GameObject("FoodiesPerimeter") { layer = layer };
            perimeterRoot.transform.SetParent(parent, false);

            var pts = foodiesGround.footprint;
            int n = pts.Length;

            // Identify North edge (highest average Z) and South edge (lowest average Z) for entry/exit openings
            int northEdgeIdx = 0;
            int southEdgeIdx = 0;
            float maxAvgZ = float.MinValue;
            float minAvgZ = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                float avgZ = 0.5f * (pts[i].z_m + pts[(i + 1) % n].z_m);
                if (avgZ > maxAvgZ) { maxAvgZ = avgZ; northEdgeIdx = i; }
                if (avgZ < minAvgZ) { minAvgZ = avgZ; southEdgeIdx = i; }
            }

            for (int i = 0; i < n; i++)
            {
                Vector3 a = new Vector3(pts[i].x_m, 0f, pts[i].z_m);
                Vector3 b = new Vector3(pts[(i + 1) % n].x_m, 0f, pts[(i + 1) % n].z_m);
                float edgeLen = Vector3.Distance(a, b);
                if (edgeLen < 1f) continue;

                if (i == northEdgeIdx || i == southEdgeIdx)
                {
                    float openingWidth = (i == northEdgeIdx) ? 5.5f : 4.5f;
                    float halfOpening = Mathf.Min(openingWidth * 0.5f, edgeLen * 0.25f);
                    float midDist = edgeLen * 0.5f;
                    Vector3 dir = (b - a).normalized;

                    CreateRailingSegment(perimeterRoot.transform, $"Rail_{i}_A", a, a + dir * (midDist - halfOpening), railingMat, layer);
                    CreateRailingSegment(perimeterRoot.transform, $"Rail_{i}_B", a + dir * (midDist + halfOpening), b, railingMat, layer);

                    if (i == northEdgeIdx)
                    {
                        Vector3 signPos = a + dir * (midDist + halfOpening + 1.8f);
                        Vector3 outwardNormal = new Vector3(-dir.z, 0f, dir.x);
                        if (outwardNormal.z < 0f) outwardNormal = -outwardNormal;
                        CreateFoodiesSign(perimeterRoot.transform, signPos, outwardNormal, railingMat, signboardMat, layer);
                    }
                }
                else
                {
                    CreateRailingSegment(perimeterRoot.transform, $"Rail_{i}", a, b, railingMat, layer);
                }
            }
        }

        private static void CreateRailingSegment(Transform parent, string segName, Vector3 a, Vector3 b, Material mat, int layer)
        {
            float len = Vector3.Distance(a, b);
            if (len < 0.3f) return;

            var segRoot = new GameObject(segName) { layer = layer };
            segRoot.transform.SetParent(parent, false);
            Vector3 mid = 0.5f * (a + b);
            Vector3 dir = (b - a).normalized;
            segRoot.transform.position = mid;
            segRoot.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            // Top and middle horizontal railing bars
            CreateBlock(segRoot.transform, "TopBar", new Vector3(0f, 1.05f, 0f), new Vector3(0.08f, 0.08f, len), mat, layer);
            CreateBlock(segRoot.transform, "MidBar", new Vector3(0f, 0.55f, 0f), new Vector3(0.07f, 0.07f, len), mat, layer);

            // Vertical posts every ~3.2m
            int postCount = Mathf.Max(2, Mathf.CeilToInt(len / 3.2f) + 1);
            for (int p = 0; p < postCount; p++)
            {
                float t = (postCount == 1) ? 0.5f : (float)p / (postCount - 1);
                float zOff = Mathf.Lerp(-len * 0.5f, len * 0.5f, t);
                CreateBlock(segRoot.transform, $"Post_{p}", new Vector3(0f, 0.575f, zOff), new Vector3(0.14f, 1.15f, 0.14f), mat, layer);
            }

            // Continuous solid BoxCollider so vehicles/raycasts cannot pass between bars or posts
            var railCol = segRoot.AddComponent<BoxCollider>();
            railCol.center = new Vector3(0f, 0.575f, 0f);
            railCol.size = new Vector3(0.22f, 1.15f, len);
            railCol.isTrigger = false;
        }

        private static void CreateFoodiesSign(
            Transform parent,
            Vector3 pos,
            Vector3 facingNormal,
            Material postMat,
            Material boardMat,
            int layer
        )
        {
            var signRoot = new GameObject("FOODIES_Sign") { layer = layer };
            signRoot.transform.SetParent(parent, false);
            signRoot.transform.position = pos;
            signRoot.transform.rotation = Quaternion.LookRotation(facingNormal, Vector3.up);

            CreateBlock(signRoot.transform, "PostLeft", new Vector3(-1.1f, 1.1f, 0f), new Vector3(0.14f, 2.2f, 0.14f), postMat, layer);
            CreateBlock(signRoot.transform, "PostRight", new Vector3(1.1f, 1.1f, 0f), new Vector3(0.14f, 2.2f, 0.14f), postMat, layer);
            CreateBlock(signRoot.transform, "SignBoard", new Vector3(0f, 1.85f, 0f), new Vector3(2.8f, 0.78f, 0.16f), boardMat, layer);

            CreateGateSignText(signRoot.transform, "FoodiesText_Front", "FOODIES", new Vector3(0f, 1.85f, 0.09f), Quaternion.Euler(0f, 180f, 0f), 4.4f, new Color(1f, 0.9f, 0.4f), layer);
            CreateGateSignText(signRoot.transform, "FoodiesText_Back", "FOODIES", new Vector3(0f, 1.85f, -0.09f), Quaternion.identity, 4.4f, new Color(1f, 0.9f, 0.4f), layer);
        }

        public static void BuildParkingAndBusStops(
            InfraGroupJson group,
            Transform parkingParent,
            Transform infraParent,
            Material parkingMat,
            Material shelterMat,
            int infraLayer
        )
        {
            if (group == null) return;
            if (group.polygons != null)
            {
                foreach (var poly in group.polygons)
                {
                    CreateFlatPolyObject(poly, parkingParent, parkingMat, 0.022f, infraLayer);
                }
            }
            if (group.points != null)
            {
                foreach (var pt in group.points)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = pt.infra_id;
                    go.layer = infraLayer;
                    if (pt.subtype.Contains("bus_stop") || pt.subtype.Contains("platform"))
                    {
                        go.transform.SetParent(infraParent, false);
                        go.transform.position = new Vector3(pt.x_m, 1.4f, pt.z_m);
                        go.transform.localScale = new Vector3(3.6f, 2.6f, 1.8f);
                        go.GetComponent<MeshRenderer>().sharedMaterial = shelterMat;
                    }
                    else
                    {
                        go.transform.SetParent(parkingParent, false);
                        go.transform.position = new Vector3(pt.x_m, 0.03f, pt.z_m);
                        go.transform.localScale = new Vector3(3.5f, 0.04f, 2.2f);
                        go.GetComponent<MeshRenderer>().sharedMaterial = parkingMat;
                    }
                }
            }
        }

        public static void BuildWaterBodies(
            InfraGroupJson group,
            Transform parent,
            Material waterMat,
            int layer
        )
        {
            if (group?.polygons == null) return;
            foreach (var poly in group.polygons)
            {
                CreateFlatPolyObject(poly, parent, waterMat, 0.02f, layer);
            }
        }

        private static GameObject CreateFlatPolyObject(
            InfraPolyJson poly,
            Transform parent,
            Material mat,
            float yHeight,
            int layer
        )
        {
            if (poly.footprint == null || poly.footprint.Length < 3) return null;
            var rawOuter = new List<Vector2>(poly.footprint.Length);
            foreach (var p in poly.footprint) rawOuter.Add(new Vector2(p.x_m, p.z_m));
            var outerCCW = PolygonTriangulator.CleanRing(rawOuter, wantCCW: true);
            if (outerCCW.Count < 3) return null;

            var holesCW = new List<List<Vector2>>();
            if (poly.holes != null)
            {
                foreach (var hObj in poly.holes)
                {
                    if (hObj?.points == null || hObj.points.Length < 3) continue;
                    var rh = new List<Vector2>(hObj.points.Length);
                    foreach (var hp in hObj.points) rh.Add(new Vector2(hp.x_m, hp.z_m));
                    var ch = PolygonTriangulator.CleanRing(rh, wantCCW: false);
                    if (ch.Count >= 3) holesCW.Add(ch);
                }
            }

            var merged = PolygonTriangulator.MergeHolesIntoOuterRing(outerCCW, holesCW);
            int[] tris = PolygonTriangulator.Triangulate(merged);
            if (tris.Length < 3) return null;

            var verts = new Vector3[merged.Count];
            var uvs = new Vector2[merged.Count];
            for (int i = 0; i < merged.Count; i++)
            {
                verts[i] = new Vector3(merged[i].x, yHeight, merged[i].y);
                uvs[i] = new Vector2(merged[i].x * 0.05f, merged[i].y * 0.05f);
            }
            var unityTris = new int[tris.Length];
            for (int t = 0; t < tris.Length; t += 3)
            {
                unityTris[t] = tris[t];
                unityTris[t + 1] = tris[t + 2];
                unityTris[t + 2] = tris[t + 1];
            }

            var mesh = new Mesh { name = $"Mesh_{poly.infra_id}", vertices = verts, uv = uvs, triangles = unityTris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(poly.infra_id) { layer = layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
