using RoadMemory.Data;
using RoadMemory.Runtime;
using UnityEngine;

namespace RoadMemory.Builders
{
    /// <summary>
    /// Builds 30 distinct, high-visibility Minecraft-inspired low-poly 3D road hazard models
    /// with NO floating text labels in the 3D world (identified purely by physical 3D geometry,
    /// with structured metadata preserved on RoadHazardData for Play Mode click inspection & AI backend).
    /// </summary>
    public static class RoadHazardBuilder
    {
        public struct HazardMaterialSet
        {
            public Material darkAsphalt;
            public Material crackBlack;
            public Material gravelGrey;
            public Material woodBrown;
            public Material foliageGreen;
            public Material concreteGrey;
            public Material orangeCone;
            public Material whitePaint;
            public Material yellowWarn;
            public Material waterReflective;
            public Material floodMuddy;
            public Material mudBrown;
            public Material darkMetal;
            public Material vehicleBlue;
            public Material vehicleRed;
            public Material vehicleSilver;
            public Material glassDark;
            public Material fogTranslucent;
            public Material sevLowGreen;
            public Material sevMedYellow;
            public Material sevHighOrange;
            public Material sevCritRed;
        }

        public static void BuildAllHazardsInScene(
            RoadHazardsRoot hazardsRoot,
            HazardMaterialSet mats,
            int layer,
            System.Func<string, GameObject> prefabProvider = null
        )
        {
            if (hazardsRoot?.hazards == null) return;

            var old = GameObject.Find("RoadHazards");
            if (old != null) Object.DestroyImmediate(old);

            var root = new GameObject("RoadHazards") { layer = layer };
            var staticParent = new GameObject("StaticHazards") { layer = layer };
            staticParent.transform.SetParent(root.transform, false);
            var dynamicParent = new GameObject("DynamicHazards") { layer = layer };
            dynamicParent.transform.SetParent(root.transform, false);

            var managerGo = new GameObject("RoadHazardManager") { layer = layer };
            managerGo.transform.SetParent(root.transform, false);
            var interaction = managerGo.AddComponent<RoadHazardInteraction>();

            foreach (var h in hazardsRoot.hazards)
            {
                if (h == null) continue;
                Transform targetParent = h.is_dynamic ? dynamicParent.transform : staticParent.transform;

                GameObject hazGo = null;
                if (prefabProvider != null)
                {
                    GameObject prefab = prefabProvider(h.hazard_type);
                    if (prefab != null)
                    {
                        hazGo = Object.Instantiate(prefab, targetParent);
                    }
                }
                if (hazGo == null)
                {
                    hazGo = CreateHazardModelRoot(h.hazard_type, mats, layer);
                    hazGo.transform.SetParent(targetParent, false);
                }

                hazGo.name = $"{h.hazard_id}_{h.hazard_type}";
                hazGo.layer = layer;
                hazGo.transform.position = new Vector3(h.unity_x_m, h.unity_y_m, h.unity_z_m);
                hazGo.transform.rotation = Quaternion.Euler(0f, h.yaw_deg, 0f);

                var data = hazGo.GetComponent<RoadHazardData>() ?? hazGo.AddComponent<RoadHazardData>();
                data.Initialize(h);
            }

            interaction.RefreshRegistry();
        }

        public static GameObject CreateHazardModelRoot(string hazardType, HazardMaterialSet m, int layer)
        {
            var root = new GameObject($"Prefab_{hazardType}") { layer = layer };
            var visual = new GameObject("Visual") { layer = layer };
            visual.transform.SetParent(root.transform, false);

            BuildDistinctGeometry(visual.transform, hazardType, m, layer);

            // Selection collider covering the hazard cleanly for Play Mode click inspection
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.75f, 0f);
            col.size = new Vector3(2.8f, 1.8f, 3.2f);

            return root;
        }

        private static void BuildDistinctGeometry(Transform parent, string hType, HazardMaterialSet m, int layer)
        {
            switch (hType)
            {
                case "pothole":
                    // Large broken asphalt crater with raised crumbled concrete/gravel rim chunks
                    Box(parent, "BrokenRimBase", new Vector3(0f, 0.025f, 0f), new Vector3(2.35f, 0.05f, 2.05f), m.gravelGrey, layer, 8f);
                    Box(parent, "CraterOuter", new Vector3(0.06f, 0.04f, -0.05f), new Vector3(1.85f, 0.06f, 1.60f), m.darkAsphalt, layer, -6f);
                    Box(parent, "CraterCore", new Vector3(-0.08f, 0.055f, 0.06f), new Vector3(1.25f, 0.07f, 1.05f), m.crackBlack, layer, 14f);
                    Box(parent, "RimChunkL", new Vector3(-1.05f, 0.09f, 0.25f), new Vector3(0.38f, 0.14f, 0.55f), m.concreteGrey, layer, 22f);
                    Box(parent, "RimChunkR", new Vector3(0.95f, 0.09f, -0.35f), new Vector3(0.42f, 0.14f, 0.48f), m.gravelGrey, layer, -18f);
                    break;

                case "road_cracks":
                    // Thick, branching alligator & longitudinal cracks clearly visible from driving & aerial view
                    Box(parent, "MainCrack", new Vector3(0f, 0.03f, 0f), new Vector3(0.20f, 0.035f, 4.4f), m.crackBlack, layer);
                    Box(parent, "ParallelCrack", new Vector3(0.55f, 0.03f, 0.2f), new Vector3(0.15f, 0.035f, 3.1f), m.crackBlack, layer, 6f);
                    Box(parent, "BranchA", new Vector3(0.55f, 0.03f, 0.85f), new Vector3(1.65f, 0.035f, 0.16f), m.crackBlack, layer, 28f);
                    Box(parent, "BranchB", new Vector3(-0.55f, 0.03f, -0.65f), new Vector3(1.55f, 0.035f, 0.16f), m.crackBlack, layer, -34f);
                    Box(parent, "BranchC", new Vector3(0.32f, 0.03f, -1.25f), new Vector3(1.20f, 0.035f, 0.14f), m.crackBlack, layer, 42f);
                    Box(parent, "CrossCrack", new Vector3(-0.35f, 0.03f, 1.15f), new Vector3(1.10f, 0.035f, 0.14f), m.crackBlack, layer, -22f);
                    break;

                case "uneven_road_surface":
                    // Noticeable buckled asphalt heave + sunken grey dip slab
                    Box(parent, "BuckledHeave", new Vector3(-0.45f, 0.15f, 0.55f), new Vector3(2.2f, 0.28f, 1.8f), m.darkAsphalt, layer, 5f);
                    Box(parent, "HeaveCrest", new Vector3(-0.45f, 0.26f, 0.55f), new Vector3(1.4f, 0.10f, 0.9f), m.gravelGrey, layer);
                    Box(parent, "SunkenDip", new Vector3(0.65f, 0.04f, -0.75f), new Vector3(1.9f, 0.08f, 1.7f), m.crackBlack, layer, -4f);
                    break;

                case "road_depression_rutting":
                    // Twin deep dark wheel-path ruts + raised center ridge
                    Box(parent, "RutLeft", new Vector3(-0.82f, 0.035f, 0f), new Vector3(0.72f, 0.05f, 4.6f), m.crackBlack, layer);
                    Box(parent, "RutRight", new Vector3(0.82f, 0.035f, 0f), new Vector3(0.72f, 0.05f, 4.6f), m.crackBlack, layer);
                    Box(parent, "CenterRidge", new Vector3(0f, 0.09f, 0f), new Vector3(0.76f, 0.16f, 4.4f), m.darkAsphalt, layer);
                    Box(parent, "OuterRidgeL", new Vector3(-1.32f, 0.07f, 0f), new Vector3(0.28f, 0.12f, 4.4f), m.gravelGrey, layer);
                    break;

                case "broken_road_edges":
                    Box(parent, "CrumbledA", new Vector3(0f, 0.09f, -1.0f), new Vector3(1.05f, 0.18f, 1.3f), m.gravelGrey, layer, 12f);
                    Box(parent, "ExposedEarth", new Vector3(0.25f, 0.07f, 0.35f), new Vector3(0.95f, 0.14f, 1.6f), m.mudBrown, layer, -15f);
                    Box(parent, "AsphaltChunkA", new Vector3(-0.32f, 0.14f, 1.1f), new Vector3(0.55f, 0.22f, 0.58f), m.darkAsphalt, layer, 25f);
                    Box(parent, "AsphaltChunkB", new Vector3(0.35f, 0.12f, -0.2f), new Vector3(0.42f, 0.18f, 0.45f), m.concreteGrey, layer, -28f);
                    break;

                case "loose_gravel_debris":
                    Box(parent, "DustPatch", new Vector3(0f, 0.025f, 0f), new Vector3(2.4f, 0.03f, 2.6f), m.mudBrown, layer);
                    for (int i = 0; i < 20; i++)
                    {
                        float ox = ((i % 5) - 2.0f) * 0.44f + ((i % 2) * 0.14f);
                        float oz = ((i / 5) - 1.5f) * 0.58f;
                        float sz = 0.20f + (i % 3) * 0.06f;
                        Box(parent, $"Stone_{i}", new Vector3(ox, 0.09f, oz), new Vector3(sz, 0.14f, sz), i % 3 == 0 ? m.concreteGrey : m.gravelGrey, layer, i * 27f);
                    }
                    break;

                case "fallen_branches_trees":
                    Box(parent, "MainTrunk", new Vector3(0f, 0.30f, 0f), new Vector3(3.6f, 0.48f, 0.48f), m.woodBrown, layer, 18f);
                    Box(parent, "BranchA", new Vector3(0.95f, 0.46f, 0.52f), new Vector3(1.5f, 0.28f, 0.28f), m.woodBrown, layer, -28f);
                    Box(parent, "BranchB", new Vector3(-0.85f, 0.38f, -0.45f), new Vector3(1.2f, 0.22f, 0.22f), m.woodBrown, layer, 35f);
                    Box(parent, "CanopyA", new Vector3(-1.25f, 0.68f, -0.3f), new Vector3(1.65f, 0.95f, 1.45f), m.foliageGreen, layer);
                    Box(parent, "CanopyB", new Vector3(1.35f, 0.58f, 0.45f), new Vector3(1.25f, 0.80f, 1.15f), m.foliageGreen, layer);
                    break;

                case "construction_materials":
                    Box(parent, "SandPile", new Vector3(-0.70f, 0.38f, 0f), new Vector3(1.7f, 0.76f, 1.8f), m.mudBrown, layer);
                    Box(parent, "BlockStackA", new Vector3(0.75f, 0.32f, 0.4f), new Vector3(0.95f, 0.64f, 0.95f), m.concreteGrey, layer);
                    Box(parent, "BlockStackB", new Vector3(0.75f, 0.84f, 0.4f), new Vector3(0.68f, 0.42f, 0.68f), m.concreteGrey, layer);
                    Box(parent, "PipeA", new Vector3(0.55f, 0.20f, -0.75f), new Vector3(2.2f, 0.34f, 0.34f), m.orangeCone, layer, 14f);
                    Box(parent, "PipeB", new Vector3(0.55f, 0.20f, -1.12f), new Vector3(2.2f, 0.34f, 0.34f), m.concreteGrey, layer, 12f);
                    break;

                case "broken_down_vehicle":
                    BuildLowPolyCar(parent, Vector3.zero, m.vehicleRed, m.darkMetal, m.glassDark, layer, hoodOpen: true);
                    Box(parent, "WarnConeA", new Vector3(-0.4f, 0.36f, -2.9f), new Vector3(0.42f, 0.72f, 0.42f), m.orangeCone, layer);
                    Box(parent, "WarnConeB", new Vector3(0.5f, 0.36f, -2.5f), new Vector3(0.42f, 0.72f, 0.42f), m.orangeCone, layer);
                    break;

                case "improperly_parked_vehicle":
                    BuildLowPolyCar(parent, Vector3.zero, m.vehicleSilver, m.darkMetal, m.glassDark, layer, hoodOpen: false, yawOffset: 24f);
                    break;

                case "fallen_objects_debris":
                    Box(parent, "Crate", new Vector3(-0.45f, 0.45f, 0.15f), new Vector3(1.05f, 0.90f, 1.05f), m.woodBrown, layer, 22f);
                    Box(parent, "Barrel", new Vector3(0.68f, 0.38f, -0.35f), new Vector3(0.72f, 0.72f, 1.25f), m.orangeCone, layer, -35f);
                    Box(parent, "Scrap", new Vector3(0.15f, 0.12f, 0.90f), new Vector3(0.95f, 0.20f, 0.60f), m.darkMetal, layer, 15f);
                    break;

                case "road_barricades_closures":
                    for (int s = -1; s <= 1; s += 2)
                        Box(parent, $"Leg_{s}", new Vector3(s * 1.25f, 0.65f, 0f), new Vector3(0.18f, 1.30f, 0.70f), m.darkMetal, layer);
                    Box(parent, "BarOrange", new Vector3(0f, 1.02f, 0f), new Vector3(3.1f, 0.36f, 0.18f), m.orangeCone, layer);
                    Box(parent, "BarWhite", new Vector3(0f, 0.58f, 0f), new Vector3(3.1f, 0.28f, 0.18f), m.whitePaint, layer);
                    Box(parent, "ConeL", new Vector3(-1.85f, 0.38f, -0.55f), new Vector3(0.46f, 0.76f, 0.46f), m.orangeCone, layer);
                    Box(parent, "ConeR", new Vector3(1.85f, 0.38f, -0.55f), new Vector3(0.46f, 0.76f, 0.46f), m.orangeCone, layer);
                    break;

                case "waterlogging_puddles":
                    Box(parent, "PuddleA", new Vector3(0f, 0.04f, 0f), new Vector3(3.2f, 0.05f, 2.8f), m.waterReflective, layer, 16f);
                    Box(parent, "PuddleB", new Vector3(0.85f, 0.04f, 0.85f), new Vector3(1.8f, 0.05f, 1.6f), m.waterReflective, layer, -12f);
                    break;

                case "flooded_road_section":
                    Box(parent, "FloodSheet", new Vector3(0f, 0.09f, 0f), new Vector3(4.6f, 0.14f, 6.8f), m.floodMuddy, layer);
                    Box(parent, "RippleA", new Vector3(-0.8f, 0.16f, 1.4f), new Vector3(1.6f, 0.04f, 0.48f), m.waterReflective, layer);
                    Box(parent, "RippleB", new Vector3(0.7f, 0.16f, -1.3f), new Vector3(1.8f, 0.04f, 0.48f), m.waterReflective, layer);
                    break;

                case "slippery_wet_road":
                    Box(parent, "WetSheen", new Vector3(0f, 0.035f, 0f), new Vector3(3.2f, 0.04f, 4.4f), m.waterReflective, layer);
                    Box(parent, "CautionCone", new Vector3(1.25f, 0.42f, 0f), new Vector3(0.48f, 0.84f, 0.48f), m.yellowWarn, layer);
                    break;

                case "mud_silt_deposits":
                    Box(parent, "MudMain", new Vector3(0f, 0.10f, 0f), new Vector3(2.6f, 0.18f, 3.2f), m.mudBrown, layer, 14f);
                    Box(parent, "MudMound", new Vector3(-0.65f, 0.18f, 0.55f), new Vector3(1.3f, 0.24f, 1.5f), m.mudBrown, layer, -20f);
                    break;

                case "damaged_missing_manhole":
                    Box(parent, "Rim", new Vector3(0f, 0.04f, 0f), new Vector3(1.45f, 0.07f, 1.45f), m.concreteGrey, layer);
                    Box(parent, "OpenShaft", new Vector3(0f, 0.06f, 0f), new Vector3(1.05f, 0.09f, 1.05f), m.crackBlack, layer);
                    Box(parent, "DisplacedCover", new Vector3(0.95f, 0.10f, 0.45f), new Vector3(1.02f, 0.10f, 1.02f), m.darkMetal, layer, 24f);
                    break;

                case "open_roadside_drain":
                    Box(parent, "DrainTrench", new Vector3(0f, 0.04f, 0f), new Vector3(1.05f, 0.07f, 4.4f), m.crackBlack, layer);
                    Box(parent, "CurbL", new Vector3(-0.62f, 0.14f, 0f), new Vector3(0.22f, 0.24f, 4.4f), m.concreteGrey, layer);
                    Box(parent, "CurbR", new Vector3(0.62f, 0.14f, 0f), new Vector3(0.22f, 0.24f, 4.4f), m.concreteGrey, layer);
                    Box(parent, "BrokenGrate", new Vector3(0f, 0.14f, 1.1f), new Vector3(0.95f, 0.06f, 0.75f), m.darkMetal, layer, 16f);
                    break;

                case "damaged_speed_breaker":
                    Box(parent, "BumpL", new Vector3(-1.25f, 0.11f, 0f), new Vector3(1.45f, 0.22f, 0.75f), m.yellowWarn, layer);
                    Box(parent, "BumpR", new Vector3(1.25f, 0.11f, 0f), new Vector3(1.45f, 0.22f, 0.75f), m.darkAsphalt, layer);
                    Box(parent, "BrokenGap", new Vector3(0f, 0.04f, 0f), new Vector3(0.90f, 0.06f, 0.75f), m.gravelGrey, layer);
                    break;

                case "damaged_road_divider":
                    Box(parent, "BarrierA", new Vector3(0f, 0.50f, -0.95f), new Vector3(0.55f, 1.00f, 1.7f), m.concreteGrey, layer);
                    var tilted = Box(parent, "BarrierTilted", new Vector3(0.32f, 0.42f, 0.95f), new Vector3(0.55f, 1.00f, 1.6f), m.concreteGrey, layer, 22f);
                    tilted.transform.localRotation = Quaternion.Euler(0f, 22f, 34f);
                    break;

                case "damaged_missing_traffic_sign":
                    var pole = Box(parent, "BentPole", new Vector3(0f, 1.35f, 0f), new Vector3(0.16f, 2.7f, 0.16f), m.darkMetal, layer);
                    pole.transform.localRotation = Quaternion.Euler(0f, 0f, 26f);
                    Box(parent, "FallenPlate", new Vector3(0.75f, 0.08f, 0.35f), new Vector3(0.90f, 0.07f, 0.90f), m.sevCritRed, layer, 35f);
                    break;

                case "faded_lane_markings":
                    for (int i = -1; i <= 1; i++)
                        Box(parent, $"FadedDash_{i}", new Vector3(0f, 0.035f, i * 1.45f), new Vector3(0.28f, 0.03f, 0.75f), m.gravelGrey, layer);
                    break;

                case "poor_street_lighting":
                    Box(parent, "PoleBase", new Vector3(0f, 0.25f, 0f), new Vector3(0.46f, 0.50f, 0.46f), m.concreteGrey, layer);
                    var lampPole = Box(parent, "UnlitPole", new Vector3(0f, 2.5f, 0f), new Vector3(0.18f, 4.8f, 0.18f), m.darkMetal, layer);
                    lampPole.transform.localRotation = Quaternion.Euler(0f, 0f, -10f);
                    Box(parent, "DarkLampHead", new Vector3(-0.55f, 4.65f, 0f), new Vector3(1.05f, 0.24f, 0.38f), m.crackBlack, layer);
                    break;

                case "blind_turn_sharp_curve":
                    Box(parent, "Post", new Vector3(0f, 1.45f, 0f), new Vector3(0.18f, 2.9f, 0.18f), m.darkMetal, layer);
                    Box(parent, "ChevronBoard", new Vector3(0f, 2.25f, 0f), new Vector3(1.25f, 0.95f, 0.14f), m.yellowWarn, layer);
                    Box(parent, "ConvexMirror", new Vector3(0f, 3.05f, 0f), new Vector3(0.85f, 0.85f, 0.18f), m.vehicleSilver, layer);
                    break;

                case "poor_visibility_fog_smoke":
                    Box(parent, "FogLow", new Vector3(0f, 0.95f, 0f), new Vector3(4.4f, 1.8f, 4.8f), m.fogTranslucent, layer);
                    Box(parent, "FogMid", new Vector3(0.5f, 1.75f, 0.5f), new Vector3(3.4f, 1.4f, 3.6f), m.fogTranslucent, layer);
                    break;

                case "traffic_signal_malfunction":
                    Box(parent, "SignalPost", new Vector3(0f, 1.9f, 0f), new Vector3(0.22f, 3.8f, 0.22f), m.darkMetal, layer);
                    Box(parent, "SignalBox", new Vector3(0f, 3.35f, 0f), new Vector3(0.55f, 1.45f, 0.45f), m.crackBlack, layer);
                    Box(parent, "FaultRed", new Vector3(0f, 3.75f, -0.25f), new Vector3(0.32f, 0.32f, 0.10f), m.sevCritRed, layer);
                    Box(parent, "FaultAmber", new Vector3(0f, 3.35f, -0.25f), new Vector3(0.32f, 0.32f, 0.10f), m.sevHighOrange, layer);
                    break;

                case "pedestrian_crossing_poor_vis":
                    for (int s = -2; s <= 2; s++)
                        Box(parent, $"FadedZebra_{s}", new Vector3(s * 0.72f, 0.035f, 0f), new Vector3(0.38f, 0.03f, 2.4f), m.gravelGrey, layer);
                    break;

                case "unexpected_traffic_congestion":
                    BuildLowPolyCar(parent, new Vector3(0f, 0f, -2.5f), m.vehicleBlue, m.darkMetal, m.glassDark, layer);
                    BuildLowPolyCar(parent, new Vector3(0f, 0f, 2.1f), m.vehicleSilver, m.darkMetal, m.glassDark, layer);
                    break;

                case "animals_crossing_roads":
                    Box(parent, "Torso", new Vector3(0f, 0.72f, 0f), new Vector3(0.54f, 0.56f, 1.25f), m.mudBrown, layer, 90f);
                    Box(parent, "Head", new Vector3(0.78f, 0.98f, 0f), new Vector3(0.40f, 0.38f, 0.36f), m.mudBrown, layer, 90f);
                    for (int lx = -1; lx <= 1; lx += 2)
                        for (int lz = -1; lz <= 1; lz += 2)
                            Box(parent, $"Leg_{lx}_{lz}", new Vector3(lx * 0.42f, 0.28f, lz * 0.18f), new Vector3(0.14f, 0.56f, 0.14f), m.mudBrown, layer);
                    break;

                case "pedestrians_entering_roads":
                    Box(parent, "LegL", new Vector3(-0.14f, 0.44f, 0f), new Vector3(0.20f, 0.88f, 0.22f), m.vehicleBlue, layer);
                    Box(parent, "LegR", new Vector3(0.14f, 0.44f, 0.18f), new Vector3(0.20f, 0.88f, 0.22f), m.vehicleBlue, layer);
                    Box(parent, "Torso", new Vector3(0f, 1.20f, 0.05f), new Vector3(0.52f, 0.68f, 0.30f), m.orangeCone, layer);
                    Box(parent, "Head", new Vector3(0f, 1.72f, 0.05f), new Vector3(0.34f, 0.34f, 0.34f), m.concreteGrey, layer);
                    break;

                default:
                    Box(parent, "DefaultHazard", new Vector3(0f, 0.4f, 0f), new Vector3(1.0f, 0.8f, 1.0f), m.yellowWarn, layer);
                    break;
            }
        }

        private static void BuildLowPolyCar(Transform parent, Vector3 offset, Material bodyMat, Material wheelMat, Material glassMat, int layer, bool hoodOpen = false, float yawOffset = 0f)
        {
            var car = new GameObject("Vehicle") { layer = layer };
            car.transform.SetParent(parent, false);
            car.transform.localPosition = offset;
            car.transform.localRotation = Quaternion.Euler(0f, yawOffset, 0f);

            Box(car.transform, "Chassis", new Vector3(0f, 0.55f, 0f), new Vector3(1.85f, 0.62f, 3.8f), bodyMat, layer);
            Box(car.transform, "Cabin", new Vector3(0f, 1.12f, -0.25f), new Vector3(1.58f, 0.56f, 1.9f), glassMat, layer);
            for (int wx = -1; wx <= 1; wx += 2)
                for (int wz = -1; wz <= 1; wz += 2)
                    Box(car.transform, $"Wheel_{wx}_{wz}", new Vector3(wx * 0.92f, 0.28f, wz * 1.25f), new Vector3(0.24f, 0.56f, 0.56f), wheelMat, layer);

            if (hoodOpen)
            {
                var hood = Box(car.transform, "OpenHood", new Vector3(0f, 1.05f, 1.25f), new Vector3(1.65f, 0.10f, 1.05f), bodyMat, layer);
                hood.transform.localRotation = Quaternion.Euler(-44f, 0f, 0f);
            }
        }

        private static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, int layer, float yawDeg = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale = localScale;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
