using System.Collections.Generic;
using RoadMemory.Vehicles;
using UnityEditor;
using UnityEngine;

namespace RoadMemory.Editor
{
    public static class DetailedVehicleFactory
    {
        public const string FleetFolder = "Assets/Vehicles/Fleet";

        public struct FleetSpec
        {
            public string PrefabName;
            public string Category;
            public Color PrimaryColor;
            public Color AccentColor;
            public Color ShirtColor;
            public Color PantsColor;
            public Color HelmetColor;
            public float SpeedMultiplier;
            public float LaneOffset;
        }

        public static readonly FleetSpec[] All15Specs =
        {
            // 2 SUVs
            new FleetSpec { PrefabName = "SUV_01_Navy", Category = "SUV", PrimaryColor = new Color(0.11f, 0.21f, 0.38f), AccentColor = new Color(0.20f, 0.22f, 0.26f), ShirtColor = new Color(0.88f, 0.90f, 0.94f), PantsColor = new Color(0.16f, 0.18f, 0.24f), SpeedMultiplier = 1.05f, LaneOffset = 1.05f },
            new FleetSpec { PrefabName = "SUV_02_Forest", Category = "SUV", PrimaryColor = new Color(0.14f, 0.32f, 0.22f), AccentColor = new Color(0.18f, 0.18f, 0.20f), ShirtColor = new Color(0.76f, 0.58f, 0.36f), PantsColor = new Color(0.15f, 0.16f, 0.19f), SpeedMultiplier = 1.00f, LaneOffset = 1.05f },

            // 3 Sedans
            new FleetSpec { PrefabName = "Sedan_01_Crimson", Category = "Sedan", PrimaryColor = new Color(0.68f, 0.12f, 0.15f), AccentColor = new Color(0.18f, 0.18f, 0.20f), ShirtColor = new Color(0.25f, 0.45f, 0.72f), PantsColor = new Color(0.14f, 0.15f, 0.20f), SpeedMultiplier = 1.00f, LaneOffset = 1.00f },
            new FleetSpec { PrefabName = "Sedan_02_Silver", Category = "Sedan", PrimaryColor = new Color(0.74f, 0.77f, 0.81f), AccentColor = new Color(0.16f, 0.17f, 0.19f), ShirtColor = new Color(0.20f, 0.22f, 0.26f), PantsColor = new Color(0.12f, 0.14f, 0.18f), SpeedMultiplier = 0.95f, LaneOffset = 1.00f },
            new FleetSpec { PrefabName = "Sedan_03_Teal", Category = "Sedan", PrimaryColor = new Color(0.10f, 0.42f, 0.48f), AccentColor = new Color(0.18f, 0.18f, 0.20f), ShirtColor = new Color(0.90f, 0.84f, 0.70f), PantsColor = new Color(0.18f, 0.20f, 0.25f), SpeedMultiplier = 1.05f, LaneOffset = 1.00f },

            // 2 Shuttle Buses
            new FleetSpec { PrefabName = "Shuttle_01_VITBlue", Category = "Shuttle", PrimaryColor = new Color(0.93f, 0.94f, 0.96f), AccentColor = new Color(0.08f, 0.28f, 0.62f), ShirtColor = new Color(0.20f, 0.38f, 0.68f), PantsColor = new Color(0.12f, 0.14f, 0.20f), SpeedMultiplier = 0.65f, LaneOffset = 1.15f },
            new FleetSpec { PrefabName = "Shuttle_02_VITSaffron", Category = "Shuttle", PrimaryColor = new Color(0.95f, 0.92f, 0.84f), AccentColor = new Color(0.88f, 0.46f, 0.08f), ShirtColor = new Color(0.85f, 0.85f, 0.88f), PantsColor = new Color(0.15f, 0.16f, 0.20f), SpeedMultiplier = 0.62f, LaneOffset = 1.15f },

            // 3 Scooters with riders
            new FleetSpec { PrefabName = "Scooter_01_Red", Category = "Scooter", PrimaryColor = new Color(0.80f, 0.16f, 0.16f), AccentColor = new Color(0.16f, 0.16f, 0.18f), ShirtColor = new Color(0.22f, 0.46f, 0.78f), PantsColor = new Color(0.15f, 0.18f, 0.26f), HelmetColor = new Color(0.92f, 0.92f, 0.95f), SpeedMultiplier = 0.88f, LaneOffset = 0.75f },
            new FleetSpec { PrefabName = "Scooter_02_MatteBlack", Category = "Scooter", PrimaryColor = new Color(0.16f, 0.17f, 0.19f), AccentColor = new Color(0.75f, 0.55f, 0.14f), ShirtColor = new Color(0.82f, 0.34f, 0.22f), PantsColor = new Color(0.14f, 0.15f, 0.18f), HelmetColor = new Color(0.18f, 0.20f, 0.22f), SpeedMultiplier = 0.85f, LaneOffset = 0.75f },
            new FleetSpec { PrefabName = "Scooter_03_Mint", Category = "Scooter", PrimaryColor = new Color(0.24f, 0.68f, 0.60f), AccentColor = new Color(0.22f, 0.22f, 0.24f), ShirtColor = new Color(0.92f, 0.78f, 0.28f), PantsColor = new Color(0.18f, 0.20f, 0.28f), HelmetColor = new Color(0.22f, 0.56f, 0.78f), SpeedMultiplier = 0.82f, LaneOffset = 0.75f },

            // 2 Teacher's Electric Buggies
            new FleetSpec { PrefabName = "Buggy_01_CampusGreen", Category = "Buggy", PrimaryColor = new Color(0.92f, 0.94f, 0.90f), AccentColor = new Color(0.14f, 0.46f, 0.26f), ShirtColor = new Color(0.84f, 0.86f, 0.90f), PantsColor = new Color(0.18f, 0.20f, 0.26f), SpeedMultiplier = 0.55f, LaneOffset = 0.90f },
            new FleetSpec { PrefabName = "Buggy_02_CampusBlue", Category = "Buggy", PrimaryColor = new Color(0.94f, 0.92f, 0.86f), AccentColor = new Color(0.14f, 0.32f, 0.58f), ShirtColor = new Color(0.45f, 0.32f, 0.24f), PantsColor = new Color(0.16f, 0.16f, 0.20f), SpeedMultiplier = 0.52f, LaneOffset = 0.90f },

            // 3 Bicycles with riders
            new FleetSpec { PrefabName = "Bicycle_01_Blue", Category = "Bicycle", PrimaryColor = new Color(0.15f, 0.42f, 0.80f), AccentColor = new Color(0.14f, 0.14f, 0.16f), ShirtColor = new Color(0.88f, 0.34f, 0.26f), PantsColor = new Color(0.18f, 0.22f, 0.32f), HelmetColor = new Color(0.94f, 0.94f, 0.96f), SpeedMultiplier = 0.46f, LaneOffset = 0.60f },
            new FleetSpec { PrefabName = "Bicycle_02_Orange", Category = "Bicycle", PrimaryColor = new Color(0.88f, 0.42f, 0.10f), AccentColor = new Color(0.16f, 0.16f, 0.18f), ShirtColor = new Color(0.20f, 0.62f, 0.44f), PantsColor = new Color(0.16f, 0.16f, 0.20f), HelmetColor = new Color(0.18f, 0.20f, 0.24f), SpeedMultiplier = 0.44f, LaneOffset = 0.60f },
            new FleetSpec { PrefabName = "Bicycle_03_Yellow", Category = "Bicycle", PrimaryColor = new Color(0.88f, 0.74f, 0.14f), AccentColor = new Color(0.14f, 0.14f, 0.16f), ShirtColor = new Color(0.46f, 0.28f, 0.68f), PantsColor = new Color(0.14f, 0.16f, 0.22f), HelmetColor = new Color(0.86f, 0.24f, 0.24f), SpeedMultiplier = 0.48f, LaneOffset = 0.60f },
        };

        [MenuItem("RoadMemory/Build 15 Detailed Vehicle Prefabs")]
        public static void BuildAll15Prefabs()
        {
            VehicleMeshPrimitives.EnsureFolders();
            VehicleMeshPrimitives.ClearCaches();

            foreach (var spec in All15Specs)
            {
                BuildSinglePrefab(spec);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[DetailedVehicleFactory] Built {All15Specs.Length} detailed vehicle prefabs in {FleetFolder}.");
        }

        private static GameObject BuildSinglePrefab(FleetSpec spec)
        {
            var root = new GameObject(spec.PrefabName);

            var driver = root.AddComponent<CarDriver>();
            driver.speedMultiplier = spec.SpeedMultiplier;
            driver.laneOffset = spec.LaneOffset;
            driver.driveOnLeft = true;
            driver.roadSurfaceYOffset = 0.055f;

            var anim = root.AddComponent<VehicleAnimator>();

            var visual = new GameObject("VisualModel").transform;
            visual.SetParent(root.transform, false);

            Material bodyMat = VehicleMeshPrimitives.GetMaterial($"Body_{spec.PrefabName}", spec.PrimaryColor, 0.28f, 0.60f);
            Material accentMat = VehicleMeshPrimitives.GetMaterial($"Accent_{spec.PrefabName}", spec.AccentColor, 0.20f, 0.45f);
            Material trimMat = VehicleMeshPrimitives.GetMaterial("Common_DarkTrim", new Color(0.14f, 0.15f, 0.17f), 0.15f, 0.30f);
            Material tyreMat = VehicleMeshPrimitives.GetMaterial("Common_Tyre", new Color(0.10f, 0.10f, 0.11f), 0.05f, 0.18f);
            Material rimMat = VehicleMeshPrimitives.GetMaterial("Common_AlloyRim", new Color(0.76f, 0.78f, 0.82f), 0.75f, 0.75f);
            Material chromeMat = VehicleMeshPrimitives.GetMaterial("Common_Chrome", new Color(0.85f, 0.88f, 0.90f), 0.85f, 0.85f);
            Material glassMat = VehicleMeshPrimitives.GetMaterial("Common_GlassTint", new Color(0.18f, 0.28f, 0.36f, 0.42f), 0.15f, 0.90f, true);
            Material headlightMat = VehicleMeshPrimitives.GetMaterial("Common_Headlight", new Color(0.98f, 0.96f, 0.82f), 0.10f, 0.90f);
            Material taillightMat = VehicleMeshPrimitives.GetMaterial("Common_Taillight", new Color(0.88f, 0.12f, 0.12f), 0.10f, 0.80f);
            Material seatMat = VehicleMeshPrimitives.GetMaterial("Common_Seat", new Color(0.22f, 0.20f, 0.19f), 0.05f, 0.25f);

            switch (spec.Category)
            {
                case "SUV":
                    BuildSUV(root, visual, anim, spec, bodyMat, trimMat, tyreMat, rimMat, chromeMat, glassMat, headlightMat, taillightMat, seatMat);
                    break;
                case "Sedan":
                    BuildSedan(root, visual, anim, spec, bodyMat, trimMat, tyreMat, rimMat, chromeMat, glassMat, headlightMat, taillightMat, seatMat);
                    break;
                case "Shuttle":
                    BuildShuttle(root, visual, anim, spec, bodyMat, accentMat, trimMat, tyreMat, rimMat, chromeMat, glassMat, headlightMat, taillightMat, seatMat);
                    break;
                case "Scooter":
                    BuildScooter(root, visual, anim, spec, bodyMat, accentMat, trimMat, tyreMat, rimMat, chromeMat, headlightMat, taillightMat, seatMat);
                    break;
                case "Buggy":
                    BuildBuggy(root, visual, anim, spec, bodyMat, accentMat, trimMat, tyreMat, rimMat, chromeMat, glassMat, headlightMat, taillightMat, seatMat);
                    break;
                case "Bicycle":
                    BuildBicycle(root, visual, anim, spec, bodyMat, trimMat, tyreMat, rimMat, chromeMat, seatMat);
                    break;
            }

            string prefabPath = $"{FleetFolder}/{spec.PrefabName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void BuildSUV(
            GameObject root, Transform visual, VehicleAnimator anim, FleetSpec spec,
            Material bodyMat, Material trimMat, Material tyreMat, Material rimMat,
            Material chromeMat, Material glassMat, Material headlightMat, Material taillightMat, Material seatMat)
        {
            // Length 4.70m (-2.35 to +2.35), Width 1.94m, Height 1.78m, Raised ground clearance 0.28m
            Vector2[] suvProfile =
            {
                new Vector2(-2.30f, 0.30f),
                new Vector2( 2.30f, 0.30f),
                new Vector2( 2.35f, 0.62f),
                new Vector2( 2.25f, 0.98f),
                new Vector2( 1.15f, 1.04f),
                new Vector2( 0.62f, 1.72f),
                new Vector2(-1.82f, 1.72f),
                new Vector2(-2.24f, 1.06f),
                new Vector2(-2.34f, 0.62f),
            };
            Mesh suvShell = VehicleMeshPrimitives.BuildProfileExtrusion("SUV_Shell", suvProfile, 0.96f, 0.78f, 1.04f, 1.72f);
            VehicleMeshPrimitives.CreatePart(visual, "BodyShell", suvShell, bodyMat, Vector3.zero, Vector3.zero, Vector3.one);

            // Bumpers & Grille
            Mesh bumperMesh = VehicleMeshPrimitives.BuildTaperedBox("SUV_Bumper", new Vector3(1.96f, 0.24f, 0.22f), 0.96f, 0.92f);
            VehicleMeshPrimitives.CreatePart(visual, "FrontBumper", bumperMesh, trimMat, new Vector3(0f, 0.38f, 2.32f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "RearBumper", bumperMesh, trimMat, new Vector3(0f, 0.38f, -2.30f), Vector3.zero, Vector3.one);
            Mesh grilleMesh = VehicleMeshPrimitives.BuildTaperedBox("SUV_Grille", new Vector3(1.06f, 0.26f, 0.08f), 0.95f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "FrontGrille", grilleMesh, chromeMat, new Vector3(0f, 0.76f, 2.31f), Vector3.zero, Vector3.one);

            // Windows (semi-transparent so driver inside is visible)
            Mesh windMesh = VehicleMeshPrimitives.BuildTaperedBox("SUV_Windshield", new Vector3(1.52f, 0.66f, 0.06f), 0.92f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "Windshield", windMesh, glassMat, new Vector3(0f, 1.38f, 0.89f), new Vector3(-38f, 0f, 0f), Vector3.one);
            Mesh rearGlass = VehicleMeshPrimitives.BuildTaperedBox("SUV_RearGlass", new Vector3(1.44f, 0.58f, 0.06f), 0.94f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "RearWindow", rearGlass, glassMat, new Vector3(0f, 1.38f, -2.02f), new Vector3(32f, 0f, 0f), Vector3.one);
            Mesh sideGlass = VehicleMeshPrimitives.BuildTaperedBox("SUV_SideGlass", new Vector3(0.05f, 0.52f, 2.15f), 1f, 0.86f);
            VehicleMeshPrimitives.CreatePart(visual, "SideWindowL", sideGlass, glassMat, new Vector3(-0.88f, 1.36f, -0.56f), new Vector3(0f, 0f, -13f), Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "SideWindowR", sideGlass, glassMat, new Vector3(0.88f, 1.36f, -0.56f), new Vector3(0f, 0f, 13f), Vector3.one);

            // Roof rails
            Mesh railMesh = VehicleMeshPrimitives.BuildTaperedBox("SUV_RoofRail", new Vector3(0.06f, 0.07f, 2.10f), 1f, 0.96f);
            VehicleMeshPrimitives.CreatePart(visual, "RoofRailL", railMesh, chromeMat, new Vector3(-0.62f, 1.75f, -0.60f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "RoofRailR", railMesh, chromeMat, new Vector3(0.62f, 1.75f, -0.60f), Vector3.zero, Vector3.one);

            // Headlights, Taillights, Mirrors, Door Handles
            AddCarLightsMirrorsHandles(visual, 0.96f, 0.78f, 2.30f, -2.30f, 1.12f, 0.78f, headlightMat, taillightMat, trimMat, chromeMat);

            // 4 Wheels + Wheel Arches (r=0.38m)
            float wheelR = 0.38f;
            anim.wheelRadius = wheelR;
            AddFourWheelsWithArches(visual, anim, 0.88f, 1.48f, -1.42f, wheelR, 0.28f, tyreMat, rimMat, chromeMat, trimMat);

            // Interior seat, steering wheel & human driver (India right-hand drive: x = +0.36)
            Mesh seatBack = VehicleMeshPrimitives.BuildTaperedBox("Car_SeatBack", new Vector3(0.44f, 0.54f, 0.12f), 0.88f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "DriverSeat", seatBack, seatMat, new Vector3(0.36f, 0.88f, -0.18f), new Vector3(-12f, 0f, 0f), Vector3.one);
            Mesh steerMesh = VehicleMeshPrimitives.BuildCylinderY("Car_SteeringWheel", 0.17f, 0.17f, 0.035f, 12);
            VehicleMeshPrimitives.CreatePart(visual, "SteeringWheel", steerMesh, trimMat, new Vector3(0.36f, 1.02f, 0.44f), new Vector3(65f, 0f, 0f), Vector3.one);

            HumanCharacterBuilder.BuildHuman(visual, "Driver", HumanPoseType.Driver,
                new Vector3(0.36f, 0.62f, 0.02f), spec.ShirtColor, spec.PantsColor, new Color(0.78f, 0.58f, 0.44f),
                false, Color.clear, false, Color.clear);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.92f, 0f);
            col.size = new Vector3(1.94f, 1.68f, 4.70f);
        }

        private static void BuildSedan(
            GameObject root, Transform visual, VehicleAnimator anim, FleetSpec spec,
            Material bodyMat, Material trimMat, Material tyreMat, Material rimMat,
            Material chromeMat, Material glassMat, Material headlightMat, Material taillightMat, Material seatMat)
        {
            // Classic 3-box sedan silhouette: 4.50m long, 1.82m wide, 1.44m tall
            Vector2[] sedanProfile =
            {
                new Vector2(-2.22f, 0.22f),
                new Vector2( 2.22f, 0.22f),
                new Vector2( 2.26f, 0.54f),
                new Vector2( 2.16f, 0.82f),
                new Vector2( 1.05f, 0.88f),
                new Vector2( 0.48f, 1.42f),
                new Vector2(-0.88f, 1.42f),
                new Vector2(-1.52f, 0.92f),
                new Vector2(-2.18f, 0.88f),
                new Vector2(-2.25f, 0.54f),
            };
            Mesh sedanShell = VehicleMeshPrimitives.BuildProfileExtrusion("Sedan_Shell", sedanProfile, 0.90f, 0.72f, 0.88f, 1.42f);
            VehicleMeshPrimitives.CreatePart(visual, "BodyShell", sedanShell, bodyMat, Vector3.zero, Vector3.zero, Vector3.one);

            Mesh bumperMesh = VehicleMeshPrimitives.BuildTaperedBox("Sedan_Bumper", new Vector3(1.82f, 0.20f, 0.20f), 0.96f, 0.90f);
            VehicleMeshPrimitives.CreatePart(visual, "FrontBumper", bumperMesh, trimMat, new Vector3(0f, 0.30f, 2.22f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "RearBumper", bumperMesh, trimMat, new Vector3(0f, 0.30f, -2.20f), Vector3.zero, Vector3.one);
            Mesh grilleMesh = VehicleMeshPrimitives.BuildTaperedBox("Sedan_Grille", new Vector3(0.92f, 0.20f, 0.07f), 0.94f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "FrontGrille", grilleMesh, chromeMat, new Vector3(0f, 0.64f, 2.22f), Vector3.zero, Vector3.one);

            Mesh windMesh = VehicleMeshPrimitives.BuildTaperedBox("Sedan_Windshield", new Vector3(1.42f, 0.56f, 0.05f), 0.90f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "Windshield", windMesh, glassMat, new Vector3(0f, 1.15f, 0.76f), new Vector3(-46f, 0f, 0f), Vector3.one);
            Mesh rearGlass = VehicleMeshPrimitives.BuildTaperedBox("Sedan_RearGlass", new Vector3(1.36f, 0.54f, 0.05f), 0.90f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "RearWindow", rearGlass, glassMat, new Vector3(0f, 1.17f, -1.20f), new Vector3(48f, 0f, 0f), Vector3.one);
            Mesh sideGlass = VehicleMeshPrimitives.BuildTaperedBox("Sedan_SideGlass", new Vector3(0.05f, 0.44f, 1.56f), 1f, 0.76f);
            VehicleMeshPrimitives.CreatePart(visual, "SideWindowL", sideGlass, glassMat, new Vector3(-0.82f, 1.14f, -0.22f), new Vector3(0f, 0f, -15f), Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "SideWindowR", sideGlass, glassMat, new Vector3(0.82f, 1.14f, -0.22f), new Vector3(0f, 0f, 15f), Vector3.one);

            AddCarLightsMirrorsHandles(visual, 0.90f, 0.66f, 2.20f, -2.18f, 0.95f, 0.72f, headlightMat, taillightMat, trimMat, chromeMat);

            float wheelR = 0.33f;
            anim.wheelRadius = wheelR;
            AddFourWheelsWithArches(visual, anim, 0.82f, 1.38f, -1.36f, wheelR, 0.24f, tyreMat, rimMat, chromeMat, trimMat);

            Mesh seatBack = VehicleMeshPrimitives.BuildTaperedBox("Car_SeatBack", new Vector3(0.44f, 0.54f, 0.12f), 0.88f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "DriverSeat", seatBack, seatMat, new Vector3(0.32f, 0.72f, -0.20f), new Vector3(-14f, 0f, 0f), Vector3.one);
            Mesh steerMesh = VehicleMeshPrimitives.BuildCylinderY("Car_SteeringWheel", 0.16f, 0.16f, 0.035f, 12);
            VehicleMeshPrimitives.CreatePart(visual, "SteeringWheel", steerMesh, trimMat, new Vector3(0.32f, 0.86f, 0.36f), new Vector3(65f, 0f, 0f), Vector3.one);

            HumanCharacterBuilder.BuildHuman(visual, "Driver", HumanPoseType.Driver,
                new Vector3(0.32f, 0.48f, -0.02f), spec.ShirtColor, spec.PantsColor, new Color(0.75f, 0.55f, 0.42f),
                false, Color.clear, false, Color.clear);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.74f, 0f);
            col.size = new Vector3(1.82f, 1.40f, 4.50f);
        }

        private static void BuildShuttle(
            GameObject root, Transform visual, VehicleAnimator anim, FleetSpec spec,
            Material bodyMat, Material accentMat, Material trimMat, Material tyreMat, Material rimMat,
            Material chromeMat, Material glassMat, Material headlightMat, Material taillightMat, Material seatMat)
        {
            // Full-sized VIT shuttle bus: 8.2m long (-4.1 to +4.1), 2.34m wide, 2.95m tall
            // Lower body shell (up to window beltline 1.25m) + chamfered roof cap (2.35m to 2.88m) + window pillars
            Vector2[] lowerBusProfile =
            {
                new Vector2(-4.05f, 0.34f),
                new Vector2( 4.02f, 0.34f),
                new Vector2( 4.12f, 0.65f),
                new Vector2( 4.08f, 1.32f),
                new Vector2(-4.08f, 1.32f),
                new Vector2(-4.10f, 0.65f),
            };
            Mesh lowerBus = VehicleMeshPrimitives.BuildProfileExtrusion("Shuttle_Lower", lowerBusProfile, 1.16f, 1.14f, 1.0f, 1.32f);
            VehicleMeshPrimitives.CreatePart(visual, "LowerBody", lowerBus, bodyMat, Vector3.zero, Vector3.zero, Vector3.one);

            // Accent stripe along beltline
            Mesh stripeMesh = VehicleMeshPrimitives.BuildTaperedBox("Shuttle_Stripe", new Vector3(2.35f, 0.22f, 8.10f), 1f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "LiveryStripe", stripeMesh, accentMat, new Vector3(0f, 1.16f, 0f), Vector3.zero, Vector3.one);

            // Chamfered roof cap
            Vector2[] roofProfile =
            {
                new Vector2(-4.06f, 2.38f),
                new Vector2( 3.85f, 2.38f),
                new Vector2( 3.72f, 2.86f),
                new Vector2(-3.94f, 2.86f),
            };
            Mesh roofBus = VehicleMeshPrimitives.BuildProfileExtrusion("Shuttle_Roof", roofProfile, 1.12f, 0.98f, 2.38f, 2.86f);
            VehicleMeshPrimitives.CreatePart(visual, "RoofCap", roofBus, bodyMat, Vector3.zero, Vector3.zero, Vector3.one);

            // Roof AC pod
            Mesh acMesh = VehicleMeshPrimitives.BuildTaperedBox("Shuttle_AC", new Vector3(1.40f, 0.22f, 2.20f), 0.88f, 0.88f);
            VehicleMeshPrimitives.CreatePart(visual, "RoofAC", acMesh, accentMat, new Vector3(0f, 2.95f, -0.30f), Vector3.zero, Vector3.one);

            // Corner & window pillars
            Mesh pillarMesh = VehicleMeshPrimitives.BuildTaperedBox("Shuttle_Pillar", new Vector3(0.12f, 1.10f, 0.14f), 1f, 1f);
            for (float z = -3.95f; z <= 3.75f; z += 1.54f)
            {
                VehicleMeshPrimitives.CreatePart(visual, $"PillarL_{z:F1}", pillarMesh, trimMat, new Vector3(-1.10f, 1.85f, z), Vector3.zero, Vector3.one);
                VehicleMeshPrimitives.CreatePart(visual, $"PillarR_{z:F1}", pillarMesh, trimMat, new Vector3(1.10f, 1.85f, z), Vector3.zero, Vector3.one);
            }

            // Large panoramic front windshield + side windows + rear window
            Mesh frontGlass = VehicleMeshPrimitives.BuildTaperedBox("Shuttle_Windshield", new Vector3(2.12f, 1.12f, 0.06f), 0.95f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "Windshield", frontGlass, glassMat, new Vector3(0f, 1.88f, 3.96f), new Vector3(-11f, 0f, 0f), Vector3.one);
            Mesh sideGlass = VehicleMeshPrimitives.BuildTaperedBox("Shuttle_SideGlass", new Vector3(0.05f, 1.04f, 7.60f), 1f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "SideWindowsL", sideGlass, glassMat, new Vector3(-1.12f, 1.85f, -0.10f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "SideWindowsR", sideGlass, glassMat, new Vector3(1.12f, 1.85f, -0.10f), Vector3.zero, Vector3.one);
            Mesh rearPanel = VehicleMeshPrimitives.BuildTaperedBox("Shuttle_Rear", new Vector3(2.12f, 1.08f, 0.10f), 0.96f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "RearWall", rearPanel, bodyMat, new Vector3(0f, 1.85f, -4.02f), Vector3.zero, Vector3.one);

            // Entrance door frame on left side (Indian kerb side)
            Mesh doorMesh = VehicleMeshPrimitives.BuildTaperedBox("Shuttle_Door", new Vector3(0.08f, 1.88f, 0.96f), 1f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "PassengerDoor", doorMesh, accentMat, new Vector3(-1.15f, 1.38f, 2.75f), Vector3.zero, Vector3.one);

            // Bumpers, Headlights, Taillights, Tall Bus Mirrors
            Mesh bumper = VehicleMeshPrimitives.BuildTaperedBox("Shuttle_Bumper", new Vector3(2.36f, 0.28f, 0.24f), 0.98f, 0.92f);
            VehicleMeshPrimitives.CreatePart(visual, "FrontBumper", bumper, trimMat, new Vector3(0f, 0.44f, 4.08f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "RearBumper", bumper, trimMat, new Vector3(0f, 0.44f, -4.08f), Vector3.zero, Vector3.one);

            Mesh lightBox = VehicleMeshPrimitives.BuildTaperedBox("Shuttle_Light", new Vector3(0.32f, 0.16f, 0.08f), 0.95f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "HeadlightL", lightBox, headlightMat, new Vector3(-0.84f, 0.78f, 4.10f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "HeadlightR", lightBox, headlightMat, new Vector3(0.84f, 0.78f, 4.10f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "TaillightL", lightBox, taillightMat, new Vector3(-0.84f, 0.88f, -4.10f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "TaillightR", lightBox, taillightMat, new Vector3(0.84f, 0.88f, -4.10f), Vector3.zero, Vector3.one);

            Mesh mirrorHead = VehicleMeshPrimitives.BuildTaperedBox("Shuttle_Mirror", new Vector3(0.14f, 0.34f, 0.12f), 0.95f, 0.95f);
            VehicleMeshPrimitives.CreatePart(visual, "MirrorL", mirrorHead, trimMat, new Vector3(-1.26f, 1.98f, 3.92f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "MirrorR", mirrorHead, trimMat, new Vector3(1.26f, 1.98f, 3.92f), Vector3.zero, Vector3.one);

            // 4 Large Bus Wheels + Arches (r=0.46m)
            float wheelR = 0.46f;
            anim.wheelRadius = wheelR;
            AddFourWheelsWithArches(visual, anim, 1.04f, 2.35f, -2.35f, wheelR, 0.32f, tyreMat, rimMat, chromeMat, trimMat);

            // Interior floor, seats, steering wheel, driver + 4 seated passengers
            Mesh floorMesh = VehicleMeshPrimitives.BuildTaperedBox("Shuttle_Floor", new Vector3(2.14f, 0.08f, 7.60f), 1f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "InteriorFloor", floorMesh, trimMat, new Vector3(0f, 0.78f, -0.05f), Vector3.zero, Vector3.one);

            Mesh busSeat = VehicleMeshPrimitives.BuildTaperedBox("Shuttle_Seat", new Vector3(0.76f, 0.58f, 0.42f), 0.95f, 0.90f);
            Mesh steerMesh = VehicleMeshPrimitives.BuildCylinderY("Bus_Steering", 0.22f, 0.22f, 0.04f, 12);
            VehicleMeshPrimitives.CreatePart(visual, "SteeringWheel", steerMesh, trimMat, new Vector3(0.62f, 1.48f, 3.35f), new Vector3(42f, 0f, 0f), Vector3.one);

            // Driver in front cabin (right side)
            HumanCharacterBuilder.BuildHuman(visual, "BusDriver", HumanPoseType.Driver,
                new Vector3(0.62f, 1.02f, 2.95f), spec.ShirtColor, spec.PantsColor, new Color(0.74f, 0.54f, 0.40f),
                false, Color.clear, false, Color.clear);

            // 4 Seated passengers visible through side windows
            Color[] paxShirts = { new Color(0.86f, 0.36f, 0.28f), new Color(0.24f, 0.58f, 0.78f), new Color(0.90f, 0.76f, 0.28f), new Color(0.32f, 0.68f, 0.42f) };
            Vector3[] paxSeats = { new Vector3(-0.66f, 1.02f, 1.10f), new Vector3(0.66f, 1.02f, 0.10f), new Vector3(-0.66f, 1.02f, -1.10f), new Vector3(0.66f, 1.02f, -2.20f) };
            for (int i = 0; i < paxSeats.Length; i++)
            {
                VehicleMeshPrimitives.CreatePart(visual, $"PaxSeat_{i}", busSeat, seatMat, paxSeats[i] + new Vector3(0f, 0.14f, -0.10f), Vector3.zero, Vector3.one);
                HumanCharacterBuilder.BuildHuman(visual, $"Passenger_{i}", HumanPoseType.Passenger,
                    paxSeats[i], paxShirts[i], new Color(0.16f, 0.18f, 0.24f), new Color(0.76f, 0.56f, 0.42f),
                    false, Color.clear, false, Color.clear);
            }

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.50f, 0f);
            col.size = new Vector3(2.36f, 2.90f, 8.20f);
        }

        private static void BuildScooter(
            GameObject root, Transform visual, VehicleAnimator anim, FleetSpec spec,
            Material bodyMat, Material accentMat, Material trimMat, Material tyreMat, Material rimMat,
            Material chromeMat, Material headlightMat, Material taillightMat, Material seatMat)
        {
            // Length ~1.98m (-0.98 to +1.00)
            float wheelR = 0.24f;
            anim.wheelRadius = wheelR;

            var frontWheel = VehicleMeshPrimitives.CreateDetailedWheel(visual, "FrontWheel", wheelR, 0.12f, false, new Vector3(0f, wheelR, 0.66f), tyreMat, rimMat, chromeMat);
            var rearWheel = VehicleMeshPrimitives.CreateDetailedWheel(visual, "RearWheel", wheelR, 0.13f, false, new Vector3(0f, wheelR, -0.66f), tyreMat, rimMat, chromeMat);
            anim.wheelTransforms.Add(frontWheel);
            anim.wheelTransforms.Add(rearWheel);

            // Front fork + rear suspension
            VehicleMeshPrimitives.CreateTube(visual, "FrontForkL", new Vector3(-0.08f, wheelR, 0.66f), new Vector3(-0.08f, 0.88f, 0.42f), 0.026f, chromeMat, "ScooterFork");
            VehicleMeshPrimitives.CreateTube(visual, "FrontForkR", new Vector3(0.08f, wheelR, 0.66f), new Vector3(0.08f, 0.88f, 0.42f), 0.026f, chromeMat, "ScooterFork");
            VehicleMeshPrimitives.CreateTube(visual, "RearShock", new Vector3(-0.10f, wheelR, -0.66f), new Vector3(-0.10f, 0.60f, -0.45f), 0.024f, chromeMat, "ScooterShock");

            // Sculpted front apron, footboard, rear body panel
            Mesh apronMesh = VehicleMeshPrimitives.BuildTaperedBox("Scooter_Apron", new Vector3(0.42f, 0.62f, 0.24f), 0.72f, 0.78f);
            VehicleMeshPrimitives.CreatePart(visual, "FrontApron", apronMesh, bodyMat, new Vector3(0f, 0.58f, 0.46f), new Vector3(-18f, 0f, 0f), Vector3.one);

            Mesh footboardMesh = VehicleMeshPrimitives.BuildTaperedBox("Scooter_Footboard", new Vector3(0.40f, 0.09f, 0.56f), 0.96f, 0.96f);
            VehicleMeshPrimitives.CreatePart(visual, "Footboard", footboardMesh, trimMat, new Vector3(0f, 0.26f, 0.12f), Vector3.zero, Vector3.one);

            Mesh rearBodyMesh = VehicleMeshPrimitives.BuildTaperedBox("Scooter_RearBody", new Vector3(0.46f, 0.36f, 0.84f), 0.88f, 0.82f);
            VehicleMeshPrimitives.CreatePart(visual, "RearBody", rearBodyMesh, bodyMat, new Vector3(0f, 0.52f, -0.48f), Vector3.zero, Vector3.one);

            // Stepped seat
            Mesh seatMesh = VehicleMeshPrimitives.BuildTaperedBox("Scooter_Seat", new Vector3(0.32f, 0.14f, 0.72f), 0.86f, 0.92f);
            VehicleMeshPrimitives.CreatePart(visual, "Seat", seatMesh, seatMat, new Vector3(0f, 0.74f, -0.34f), Vector3.zero, Vector3.one);

            // Handlebar cowl + headlamp + handlebars + mirrors + taillight
            Mesh cowlMesh = VehicleMeshPrimitives.BuildTaperedBox("Scooter_HeadCowl", new Vector3(0.32f, 0.20f, 0.24f), 0.85f, 0.80f);
            VehicleMeshPrimitives.CreatePart(visual, "HeadlampCowl", cowlMesh, bodyMat, new Vector3(0f, 0.98f, 0.36f), Vector3.zero, Vector3.one);
            Mesh headLamp = VehicleMeshPrimitives.BuildTaperedBox("Scooter_HeadLamp", new Vector3(0.16f, 0.10f, 0.06f), 0.9f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "Headlamp", headLamp, headlightMat, new Vector3(0f, 0.98f, 0.48f), Vector3.zero, Vector3.one);
            Mesh tailLamp = VehicleMeshPrimitives.BuildTaperedBox("Scooter_TailLamp", new Vector3(0.18f, 0.09f, 0.06f), 0.9f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "Taillight", tailLamp, taillightMat, new Vector3(0f, 0.62f, -0.90f), Vector3.zero, Vector3.one);

            VehicleMeshPrimitives.CreateTube(visual, "Handlebar", new Vector3(-0.34f, 0.99f, 0.32f), new Vector3(0.34f, 0.99f, 0.32f), 0.020f, trimMat, "ScooterBar");
            VehicleMeshPrimitives.CreateTube(visual, "MirrorStemL", new Vector3(-0.24f, 1.00f, 0.32f), new Vector3(-0.30f, 1.16f, 0.30f), 0.010f, chromeMat, "MirrorStem");
            VehicleMeshPrimitives.CreateTube(visual, "MirrorStemR", new Vector3(0.24f, 1.00f, 0.32f), new Vector3(0.30f, 1.16f, 0.30f), 0.010f, chromeMat, "MirrorStem");
            Mesh scMirror = VehicleMeshPrimitives.BuildTaperedBox("Scooter_Mirror", new Vector3(0.12f, 0.07f, 0.03f), 0.9f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "MirrorL", scMirror, trimMat, new Vector3(-0.31f, 1.18f, 0.30f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "MirrorR", scMirror, trimMat, new Vector3(0.31f, 1.18f, 0.30f), Vector3.zero, Vector3.one);

            // Helmeted Human Rider seated on scooter seat, hands reaching handlebars, feet on footboard
            HumanCharacterBuilder.BuildHuman(visual, "ScooterRider", HumanPoseType.ScooterRider,
                new Vector3(0f, 0.78f, -0.22f), spec.ShirtColor, spec.PantsColor, new Color(0.78f, 0.58f, 0.44f),
                true, spec.HelmetColor, true, spec.AccentColor);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.78f, 0f);
            col.size = new Vector3(0.72f, 1.50f, 1.98f);
        }

        private static void BuildBuggy(
            GameObject root, Transform visual, VehicleAnimator anim, FleetSpec spec,
            Material bodyMat, Material accentMat, Material trimMat, Material tyreMat, Material rimMat,
            Material chromeMat, Material glassMat, Material headlightMat, Material taillightMat, Material seatMat)
        {
            // Teacher's Electric Campus Buggy: 3.0m long (-1.50 to +1.50), 1.42m wide, 1.88m tall
            Mesh chassis = VehicleMeshPrimitives.BuildTaperedBox("Buggy_Chassis", new Vector3(1.36f, 0.18f, 2.86f), 0.98f, 0.98f);
            VehicleMeshPrimitives.CreatePart(visual, "Chassis", chassis, trimMat, new Vector3(0f, 0.34f, 0f), Vector3.zero, Vector3.one);

            // Side steps
            Mesh step = VehicleMeshPrimitives.BuildTaperedBox("Buggy_Step", new Vector3(0.12f, 0.06f, 1.65f), 1f, 0.95f);
            VehicleMeshPrimitives.CreatePart(visual, "SideStepL", step, trimMat, new Vector3(-0.72f, 0.24f, 0f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "SideStepR", step, trimMat, new Vector3(0.72f, 0.24f, 0f), Vector3.zero, Vector3.one);

            // Front cowl & rear deck
            Mesh cowl = VehicleMeshPrimitives.BuildTaperedBox("Buggy_Cowl", new Vector3(1.34f, 0.56f, 0.78f), 0.88f, 0.84f);
            VehicleMeshPrimitives.CreatePart(visual, "FrontCowl", cowl, bodyMat, new Vector3(0f, 0.68f, 1.04f), Vector3.zero, Vector3.one);
            Mesh rearDeck = VehicleMeshPrimitives.BuildTaperedBox("Buggy_RearDeck", new Vector3(1.34f, 0.42f, 0.72f), 0.92f, 0.92f);
            VehicleMeshPrimitives.CreatePart(visual, "RearBody", rearDeck, bodyMat, new Vector3(0f, 0.60f, -1.06f), Vector3.zero, Vector3.one);

            // Canopy roof + 4 slender struts + front windshield
            Mesh canopy = VehicleMeshPrimitives.BuildTaperedBox("Buggy_Canopy", new Vector3(1.38f, 0.10f, 2.30f), 0.92f, 0.94f);
            VehicleMeshPrimitives.CreatePart(visual, "RoofCanopy", canopy, accentMat, new Vector3(0f, 1.86f, -0.08f), Vector3.zero, Vector3.one);

            VehicleMeshPrimitives.CreateTube(visual, "StrutFL", new Vector3(-0.60f, 0.92f, 0.78f), new Vector3(-0.60f, 1.84f, 0.90f), 0.025f, trimMat, "BuggyStrut");
            VehicleMeshPrimitives.CreateTube(visual, "StrutFR", new Vector3(0.60f, 0.92f, 0.78f), new Vector3(0.60f, 1.84f, 0.90f), 0.025f, trimMat, "BuggyStrut");
            VehicleMeshPrimitives.CreateTube(visual, "StrutRL", new Vector3(-0.60f, 0.78f, -1.08f), new Vector3(-0.60f, 1.84f, -1.08f), 0.025f, trimMat, "BuggyStrut");
            VehicleMeshPrimitives.CreateTube(visual, "StrutRR", new Vector3(0.60f, 0.78f, -1.08f), new Vector3(0.60f, 1.84f, -1.08f), 0.025f, trimMat, "BuggyStrut");

            Mesh wind = VehicleMeshPrimitives.BuildTaperedBox("Buggy_Windshield", new Vector3(1.16f, 0.82f, 0.04f), 0.96f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "Windshield", wind, glassMat, new Vector3(0f, 1.38f, 0.84f), new Vector3(-8f, 0f, 0f), Vector3.one);

            // Bench seats (front & rear) + steering column & wheel
            Mesh benchCushion = VehicleMeshPrimitives.BuildTaperedBox("Buggy_SeatCushion", new Vector3(1.18f, 0.14f, 0.44f), 0.96f, 0.96f);
            Mesh benchBack = VehicleMeshPrimitives.BuildTaperedBox("Buggy_SeatBack", new Vector3(1.18f, 0.42f, 0.12f), 0.96f, 0.96f);
            VehicleMeshPrimitives.CreatePart(visual, "FrontSeatCushion", benchCushion, seatMat, new Vector3(0f, 0.64f, 0.16f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "FrontSeatBack", benchBack, seatMat, new Vector3(0f, 0.92f, -0.04f), new Vector3(-10f, 0f, 0f), Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "RearSeatCushion", benchCushion, seatMat, new Vector3(0f, 0.64f, -0.68f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "RearSeatBack", benchBack, seatMat, new Vector3(0f, 0.92f, -0.88f), new Vector3(-10f, 0f, 0f), Vector3.one);

            VehicleMeshPrimitives.CreateTube(visual, "SteeringCol", new Vector3(0.28f, 0.62f, 0.84f), new Vector3(0.28f, 1.04f, 0.56f), 0.028f, trimMat, "BuggyCol");
            Mesh steerMesh = VehicleMeshPrimitives.BuildCylinderY("Buggy_SteeringWheel", 0.16f, 0.16f, 0.03f, 12);
            VehicleMeshPrimitives.CreatePart(visual, "SteeringWheel", steerMesh, trimMat, new Vector3(0.28f, 1.04f, 0.56f), new Vector3(55f, 0f, 0f), Vector3.one);

            // Bumpers & lights
            Mesh bumper = VehicleMeshPrimitives.BuildTaperedBox("Buggy_Bumper", new Vector3(1.38f, 0.14f, 0.14f), 0.96f, 0.9f);
            VehicleMeshPrimitives.CreatePart(visual, "FrontBumper", bumper, trimMat, new Vector3(0f, 0.34f, 1.46f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "RearBumper", bumper, trimMat, new Vector3(0f, 0.34f, -1.46f), Vector3.zero, Vector3.one);

            Mesh lightBox = VehicleMeshPrimitives.BuildTaperedBox("Buggy_Light", new Vector3(0.18f, 0.10f, 0.06f), 0.9f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "HeadlightL", lightBox, headlightMat, new Vector3(-0.46f, 0.70f, 1.42f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "HeadlightR", lightBox, headlightMat, new Vector3(0.46f, 0.70f, 1.42f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "TaillightL", lightBox, taillightMat, new Vector3(-0.46f, 0.62f, -1.42f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "TaillightR", lightBox, taillightMat, new Vector3(0.46f, 0.62f, -1.42f), Vector3.zero, Vector3.one);

            // 4 Wheels (r=0.26m)
            float wheelR = 0.26f;
            anim.wheelRadius = wheelR;
            AddFourWheelsWithArches(visual, anim, 0.64f, 0.96f, -0.96f, wheelR, 0.18f, tyreMat, rimMat, chromeMat, trimMat, addArches: false);

            // Seated Teacher/Staff Driver
            HumanCharacterBuilder.BuildHuman(visual, "BuggyDriver", HumanPoseType.Driver,
                new Vector3(0.28f, 0.68f, 0.16f), spec.ShirtColor, spec.PantsColor, new Color(0.76f, 0.56f, 0.42f),
                false, Color.clear, false, Color.clear);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.95f, 0f);
            col.size = new Vector3(1.42f, 1.85f, 3.00f);
        }

        private static void BuildBicycle(
            GameObject root, Transform visual, VehicleAnimator anim, FleetSpec spec,
            Material frameMat, Material trimMat, Material tyreMat, Material rimMat,
            Material chromeMat, Material seatMat)
        {
            // Length ~1.84m, wheel radius 0.34m
            float wheelR = 0.34f;
            anim.wheelRadius = wheelR;

            Vector3 frontAxle = new Vector3(0f, wheelR, 0.56f);
            Vector3 rearAxle = new Vector3(0f, wheelR, -0.54f);
            Vector3 bottomBracket = new Vector3(0f, 0.30f, -0.06f);
            Vector3 seatCluster = new Vector3(0f, 0.78f, -0.22f);
            Vector3 headTop = new Vector3(0f, 0.84f, 0.38f);
            Vector3 headBottom = new Vector3(0f, 0.68f, 0.44f);
            Vector3 saddlePos = new Vector3(0f, 0.92f, -0.26f);
            Vector3 stemTop = new Vector3(0f, 0.98f, 0.35f);

            var frontWheel = VehicleMeshPrimitives.CreateDetailedWheel(visual, "FrontWheel", wheelR, 0.055f, true, frontAxle, tyreMat, rimMat, chromeMat);
            var rearWheel = VehicleMeshPrimitives.CreateDetailedWheel(visual, "RearWheel", wheelR, 0.055f, true, rearAxle, tyreMat, rimMat, chromeMat);
            anim.wheelTransforms.Add(frontWheel);
            anim.wheelTransforms.Add(rearWheel);

            // Diamond Frame Tubes
            VehicleMeshPrimitives.CreateTube(visual, "TopTube", seatCluster, headTop, 0.018f, frameMat, "BikeTube");
            VehicleMeshPrimitives.CreateTube(visual, "DownTube", bottomBracket, headBottom, 0.020f, frameMat, "BikeTube");
            VehicleMeshPrimitives.CreateTube(visual, "SeatTube", bottomBracket, saddlePos, 0.018f, frameMat, "BikeTube");
            VehicleMeshPrimitives.CreateTube(visual, "HeadTube", headBottom, headTop, 0.022f, frameMat, "BikeTube");
            VehicleMeshPrimitives.CreateTube(visual, "ChainstayL", new Vector3(-0.04f, wheelR, -0.54f), new Vector3(-0.03f, 0.30f, -0.06f), 0.012f, frameMat, "BikeStay");
            VehicleMeshPrimitives.CreateTube(visual, "ChainstayR", new Vector3(0.04f, wheelR, -0.54f), new Vector3(0.03f, 0.30f, -0.06f), 0.012f, frameMat, "BikeStay");
            VehicleMeshPrimitives.CreateTube(visual, "SeatstayL", new Vector3(-0.04f, wheelR, -0.54f), seatCluster, 0.011f, frameMat, "BikeStay");
            VehicleMeshPrimitives.CreateTube(visual, "SeatstayR", new Vector3(0.04f, wheelR, -0.54f), seatCluster, 0.011f, frameMat, "BikeStay");

            // Front Fork, Stem, Handlebars, Grips, Brakes
            VehicleMeshPrimitives.CreateTube(visual, "ForkL", new Vector3(-0.04f, wheelR, 0.56f), headBottom, 0.015f, frameMat, "BikeFork");
            VehicleMeshPrimitives.CreateTube(visual, "ForkR", new Vector3(0.04f, wheelR, 0.56f), headBottom, 0.015f, frameMat, "BikeFork");
            VehicleMeshPrimitives.CreateTube(visual, "Stem", headTop, stemTop, 0.015f, chromeMat, "BikeStem");
            VehicleMeshPrimitives.CreateTube(visual, "Handlebar", new Vector3(-0.25f, 0.98f, 0.32f), new Vector3(0.25f, 0.98f, 0.32f), 0.014f, chromeMat, "BikeBar");
            VehicleMeshPrimitives.CreateTube(visual, "GripL", new Vector3(-0.26f, 0.98f, 0.32f), new Vector3(-0.17f, 0.98f, 0.32f), 0.019f, trimMat, "BikeGrip");
            VehicleMeshPrimitives.CreateTube(visual, "GripR", new Vector3(0.17f, 0.98f, 0.32f), new Vector3(0.26f, 0.98f, 0.32f), 0.019f, trimMat, "BikeGrip");

            // Saddle
            Mesh saddleMesh = VehicleMeshPrimitives.BuildTaperedBox("Bike_Saddle", new Vector3(0.14f, 0.06f, 0.26f), 0.65f, 0.72f);
            VehicleMeshPrimitives.CreatePart(visual, "Saddle", saddleMesh, seatMat, saddlePos + new Vector3(0f, 0.02f, -0.02f), Vector3.zero, Vector3.one);

            // Sprockets, Chain & Animated Crankset + Pedals
            Mesh frontSprocket = VehicleMeshPrimitives.BuildCylinderX("Bike_FrontSprocket", 0.095f, 0.014f, 12);
            Mesh rearSprocket = VehicleMeshPrimitives.BuildCylinderX("Bike_RearSprocket", 0.045f, 0.014f, 10);
            VehicleMeshPrimitives.CreatePart(visual, "RearSprocket", rearSprocket, chromeMat, new Vector3(0.035f, wheelR, -0.54f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreateTube(visual, "ChainTop", new Vector3(0.035f, 0.39f, -0.06f), new Vector3(0.035f, wheelR + 0.042f, -0.54f), 0.007f, trimMat, "BikeChain");
            VehicleMeshPrimitives.CreateTube(visual, "ChainBottom", new Vector3(0.035f, 0.21f, -0.06f), new Vector3(0.035f, wheelR - 0.042f, -0.54f), 0.007f, trimMat, "BikeChain");

            var crankPivot = new GameObject("CrankPivot").transform;
            crankPivot.SetParent(visual, false);
            crankPivot.localPosition = bottomBracket;
            VehicleMeshPrimitives.CreatePart(crankPivot, "FrontSprocket", frontSprocket, chromeMat, new Vector3(0.035f, 0f, 0f), Vector3.zero, Vector3.one);

            float crankR = 0.16f;
            VehicleMeshPrimitives.CreateTube(crankPivot, "CrankArmL", new Vector3(-0.07f, 0f, 0f), new Vector3(-0.07f, -crankR, 0f), 0.012f, chromeMat, "CrankArm");
            VehicleMeshPrimitives.CreateTube(crankPivot, "CrankArmR", new Vector3(0.07f, 0f, 0f), new Vector3(0.07f, crankR, 0f), 0.012f, chromeMat, "CrankArm");

            Mesh pedalMesh = VehicleMeshPrimitives.BuildTaperedBox("Bike_Pedal", new Vector3(0.09f, 0.025f, 0.08f), 0.95f, 0.95f);
            var leftPedal = new GameObject("LeftPedalPivot").transform;
            leftPedal.SetParent(crankPivot, false);
            leftPedal.localPosition = new Vector3(-0.105f, -crankR, 0f);
            VehicleMeshPrimitives.CreatePart(leftPedal, "PedalMesh", pedalMesh, trimMat, Vector3.zero, Vector3.zero, Vector3.one);

            var rightPedal = new GameObject("RightPedalPivot").transform;
            rightPedal.SetParent(crankPivot, false);
            rightPedal.localPosition = new Vector3(0.105f, crankR, 0f);
            VehicleMeshPrimitives.CreatePart(rightPedal, "PedalMesh", pedalMesh, trimMat, Vector3.zero, Vector3.zero, Vector3.one);

            // Helmeted Human Cyclist with backpack + live pedalling IK wired to VehicleAnimator
            var rig = HumanCharacterBuilder.BuildHuman(visual, "Cyclist", HumanPoseType.Cyclist,
                saddlePos + new Vector3(0f, 0.02f, -0.02f), spec.ShirtColor, spec.PantsColor, new Color(0.76f, 0.56f, 0.42f),
                true, spec.HelmetColor, true, spec.AccentColor);

            anim.animatePedalling = true;
            anim.crankPivot = crankPivot;
            anim.leftPedalPivot = leftPedal;
            anim.rightPedalPivot = rightPedal;
            anim.crankRadius = crankR;
            anim.leftHip = rig.LeftHip;
            anim.leftKnee = rig.LeftKnee;
            anim.rightHip = rig.RightHip;
            anim.rightKnee = rig.RightKnee;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.85f, 0f);
            col.size = new Vector3(0.55f, 1.60f, 1.84f);
        }

        private static void AddCarLightsMirrorsHandles(
            Transform visual, float halfW, float lightY, float frontZ, float rearZ,
            float mirrorY, float mirrorZ, Material headlightMat, Material taillightMat, Material trimMat, Material chromeMat)
        {
            Mesh lightMesh = VehicleMeshPrimitives.BuildTaperedBox("Car_Light", new Vector3(0.28f, 0.13f, 0.07f), 0.92f, 1f);
            VehicleMeshPrimitives.CreatePart(visual, "HeadlightL", lightMesh, headlightMat, new Vector3(-halfW * 0.68f, lightY, frontZ), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "HeadlightR", lightMesh, headlightMat, new Vector3(halfW * 0.68f, lightY, frontZ), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "TaillightL", lightMesh, taillightMat, new Vector3(-halfW * 0.68f, lightY + 0.05f, rearZ), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "TaillightR", lightMesh, taillightMat, new Vector3(halfW * 0.68f, lightY + 0.05f, rearZ), Vector3.zero, Vector3.one);

            Mesh mirrorMesh = VehicleMeshPrimitives.BuildTaperedBox("Car_Mirror", new Vector3(0.16f, 0.10f, 0.12f), 0.88f, 0.85f);
            VehicleMeshPrimitives.CreatePart(visual, "MirrorL", mirrorMesh, trimMat, new Vector3(-halfW - 0.06f, mirrorY, mirrorZ), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "MirrorR", mirrorMesh, trimMat, new Vector3(halfW + 0.06f, mirrorY, mirrorZ), Vector3.zero, Vector3.one);

            Mesh handleMesh = VehicleMeshPrimitives.BuildTaperedBox("Car_DoorHandle", new Vector3(0.04f, 0.04f, 0.18f), 0.9f, 0.9f);
            VehicleMeshPrimitives.CreatePart(visual, "HandleFL", handleMesh, chromeMat, new Vector3(-halfW - 0.01f, lightY + 0.12f, 0.12f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "HandleFR", handleMesh, chromeMat, new Vector3(halfW + 0.01f, lightY + 0.12f, 0.12f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "HandleRL", handleMesh, chromeMat, new Vector3(-halfW - 0.01f, lightY + 0.12f, -0.78f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(visual, "HandleRR", handleMesh, chromeMat, new Vector3(halfW + 0.01f, lightY + 0.12f, -0.78f), Vector3.zero, Vector3.one);
        }

        private static void AddFourWheelsWithArches(
            Transform visual, VehicleAnimator anim, float trackHalfX, float frontZ, float rearZ,
            float radius, float width, Material tyreMat, Material rimMat, Material chromeMat, Material trimMat, bool addArches = true)
        {
            Vector3[] positions =
            {
                new Vector3(-trackHalfX, radius, frontZ),
                new Vector3( trackHalfX, radius, frontZ),
                new Vector3(-trackHalfX, radius, rearZ),
                new Vector3( trackHalfX, radius, rearZ),
            };
            string[] names = { "WheelFL", "WheelFR", "WheelRL", "WheelRR" };

            Mesh archMesh = addArches
                ? VehicleMeshPrimitives.BuildWheelArch($"Arch_{radius:F2}", radius + 0.03f, radius + 0.11f, width + 0.06f, 8)
                : null;

            for (int i = 0; i < 4; i++)
            {
                var w = VehicleMeshPrimitives.CreateDetailedWheel(visual, names[i], radius, width, false, positions[i], tyreMat, rimMat, chromeMat);
                anim.wheelTransforms.Add(w);
                if (addArches && archMesh != null)
                {
                    VehicleMeshPrimitives.CreatePart(visual, $"Arch_{names[i]}", archMesh, trimMat, positions[i], Vector3.zero, Vector3.one);
                }
            }
        }
    }
}
