using System.Collections.Generic;
using RoadMemory.Builders;
using RoadMemory.CameraTools;
using RoadMemory.Data;
using RoadMemory.Import;
using RoadMemory.Visuals;
using UnityEngine;

namespace RoadMemory
{
    public struct CampusBuildStats
    {
        public int roadsCreated;
        public int intersectionsCreated;
        public int buildingsCreated;
        public int buildingsFailed;
        public List<string> failedBuildingReports;
        public int greenSpacesCreated;
        public int treesCreated;
    }

    public class CampusMaterialSet
    {
        public Material groundMat;
        public Material mainRoadMat;
        public Material internalRoadMat;
        public Material pedestrianPathMat;
        public Material kerbMat;
        public Material prpHexMat;
        public Material ttCurtainWallMat;
        public Material sjtRibbonMat;
        public Material mainHeritageMat;
        public Material gdnWorkshopMat;
        public Material smvHexagonMat;
        public Material academicFacadeMat;
        public Material libraryMat;
        public Material auditoriumMat;
        public Material sportsHallMat;
        public Material hostelTowerMat;
        public Material hostelFacadeMat;
        public Material cafeteriaMat;
        public Material amenityFacadeMat;
        public Material unidentifiedFacadeMat;
        public Material buildingTrimMat;
        public Material buildingRoofMat;
        public Material greenSpaceMat;
        public Material treeTrunkMat;
        public Material treeLeafMat;
        public Material waterMat;
        public Material parkingMat;
        public Material gateMat;
        public Material speedBreakerMat;
        public Material crosswalkMat;
        public Material busShelterMat;
        public Material subwayConcreteMat;
        public Material subwayPortalMat;
        public Material railwayMat;
        public Material signboardMat;
        public Material sportsCourtMat;
        public Material lampGlowMat;
    }

    /// <summary>
    /// Orchestrates the 3D VIT Vellore digital twin scene hierarchy from verified EPSG:32644 datasets.
    /// </summary>
    public class CampusSceneBuilder : MonoBehaviour
    {
        public const string RoadsLayerName = "Roads";
        public const string BuildingsLayerName = "Buildings";
        public const string GreenSpacesLayerName = "GreenSpaces";
        public const string GroundLayerName = "CampusGround";
        public const string SubwaysLayerName = "Subways";

        public bool buildOnStart = false;

        private void Start()
        {
            if (buildOnStart && GameObject.Find("Buildings") == null)
            {
                BuildCampus(CreateDefaultMaterials(), null);
            }
        }

        public static CampusMaterialSet CreateDefaultMaterials()
        {
            Shader std = Shader.Find("Standard");

            Texture2D texMainRoad = CampusTextureGenerator.CreateAsphaltRoadTexture(true);
            Texture2D texInternalRoad = CampusTextureGenerator.CreateAsphaltRoadTexture(false);
            Texture2D texPaver = CampusTextureGenerator.CreatePaverTexture();
            Texture2D texGroundGrass = CampusTextureGenerator.CreateGrassTexture(new Color(0.42f, 0.56f, 0.34f), "Tex_CampusGroundGrass");
            Texture2D texParkGrass = CampusTextureGenerator.CreateGrassTexture(new Color(0.28f, 0.54f, 0.27f), "Tex_GreenSpaceGrass");

            Texture2D texPRP = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_PRPHexModular",
                new Color(0.86f, 0.88f, 0.87f),
                new Color(0.58f, 0.62f, 0.60f),
                new Color(0.22f, 0.42f, 0.46f),
                horizontalRibbon: true,
                greenAccentMullion: true
            );
            Texture2D texTT = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_TTCurtainWall",
                new Color(0.72f, 0.75f, 0.78f),
                new Color(0.82f, 0.84f, 0.86f),
                new Color(0.18f, 0.46f, 0.58f),
                curtainWall: true
            );
            Texture2D texSJT = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_SJTRibbon",
                new Color(0.92f, 0.92f, 0.91f),
                new Color(0.68f, 0.70f, 0.73f),
                new Color(0.16f, 0.34f, 0.56f),
                horizontalRibbon: true
            );
            Texture2D texMainHeritage = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_MainHeritage",
                new Color(0.95f, 0.94f, 0.90f),
                new Color(0.58f, 0.24f, 0.22f),
                new Color(0.22f, 0.32f, 0.44f)
            );
            Texture2D texGDN = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_GDNWorkshop",
                new Color(0.88f, 0.80f, 0.64f),
                new Color(0.66f, 0.32f, 0.24f),
                new Color(0.26f, 0.34f, 0.40f)
            );
            Texture2D texSMV = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_SMVHexagon",
                new Color(0.91f, 0.85f, 0.73f),
                new Color(0.72f, 0.40f, 0.28f),
                new Color(0.26f, 0.38f, 0.48f),
                balconyRail: true
            );
            Texture2D texAcademic = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_AcademicFacade",
                new Color(0.90f, 0.88f, 0.83f),
                new Color(0.66f, 0.65f, 0.62f),
                new Color(0.26f, 0.40f, 0.54f)
            );
            Texture2D texLibrary = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_PeriyarLibrary",
                new Color(0.84f, 0.86f, 0.88f),
                new Color(0.45f, 0.48f, 0.52f),
                new Color(0.20f, 0.42f, 0.58f),
                curtainWall: true
            );
            Texture2D texAuditorium = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_AuditoriumHall",
                new Color(0.86f, 0.83f, 0.78f),
                new Color(0.52f, 0.48f, 0.44f),
                new Color(0.30f, 0.35f, 0.40f),
                acousticFins: true
            );
            Texture2D texSports = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_SportsHall",
                new Color(0.82f, 0.84f, 0.85f),
                new Color(0.32f, 0.44f, 0.58f),
                new Color(0.35f, 0.52f, 0.66f),
                clerestoryOnly: true
            );
            Texture2D texHostelTower = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_HostelTower",
                new Color(0.86f, 0.85f, 0.84f),
                new Color(0.42f, 0.50f, 0.60f),
                new Color(0.24f, 0.32f, 0.42f),
                balconyRail: true
            );
            Texture2D texHostel = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_HostelFacade",
                new Color(0.90f, 0.82f, 0.72f),
                new Color(0.72f, 0.38f, 0.28f),
                new Color(0.24f, 0.32f, 0.42f),
                balconyRail: true
            );
            Texture2D texCafeteria = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_CafeteriaKiosk",
                new Color(0.78f, 0.48f, 0.34f),
                new Color(0.44f, 0.30f, 0.22f),
                new Color(0.32f, 0.52f, 0.64f)
            );
            Texture2D texAmenity = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_AmenityFacade",
                new Color(0.86f, 0.83f, 0.76f),
                new Color(0.62f, 0.58f, 0.52f),
                new Color(0.30f, 0.42f, 0.50f)
            );
            Texture2D texUnidentified = CampusTextureGenerator.CreateBuildingFacadeTexture(
                "Tex_UnidentifiedFacade",
                new Color(0.78f, 0.77f, 0.74f),
                new Color(0.62f, 0.61f, 0.59f),
                new Color(0.36f, 0.42f, 0.48f)
            );

            return new CampusMaterialSet
            {
                groundMat = MakeTexturedMat(std, "Mat_CampusGround", texGroundGrass, Color.white, 0.05f, 150f),
                mainRoadMat = MakeTexturedMat(std, "Mat_MainRoad", texMainRoad, Color.white, 0.15f, 1f),
                internalRoadMat = MakeTexturedMat(std, "Mat_InternalRoad", texInternalRoad, Color.white, 0.12f, 1f),
                pedestrianPathMat = MakeTexturedMat(std, "Mat_PedestrianPath", texPaver, Color.white, 0.1f, 1f),
                kerbMat = MakeMat(std, "Mat_RoadKerb", new Color(0.72f, 0.71f, 0.68f), 0.1f),
                prpHexMat = MakeTexturedMat(std, "Mat_PRPHexModular", texPRP, Color.white, 0.35f, 1f),
                ttCurtainWallMat = MakeTexturedMat(std, "Mat_TTCurtainWall", texTT, Color.white, 0.65f, 1f),
                sjtRibbonMat = MakeTexturedMat(std, "Mat_SJTRibbon", texSJT, Color.white, 0.40f, 1f),
                mainHeritageMat = MakeTexturedMat(std, "Mat_MainHeritage", texMainHeritage, Color.white, 0.18f, 1f),
                gdnWorkshopMat = MakeTexturedMat(std, "Mat_GDNWorkshop", texGDN, Color.white, 0.15f, 1f),
                smvHexagonMat = MakeTexturedMat(std, "Mat_SMVHexagon", texSMV, Color.white, 0.18f, 1f),
                academicFacadeMat = MakeTexturedMat(std, "Mat_AcademicFacade", texAcademic, Color.white, 0.18f, 1f),
                libraryMat = MakeTexturedMat(std, "Mat_PeriyarLibrary", texLibrary, Color.white, 0.45f, 1f),
                auditoriumMat = MakeTexturedMat(std, "Mat_AuditoriumHall", texAuditorium, Color.white, 0.15f, 1f),
                sportsHallMat = MakeTexturedMat(std, "Mat_SportsHall", texSports, Color.white, 0.15f, 1f),
                hostelTowerMat = MakeTexturedMat(std, "Mat_HostelTower", texHostelTower, Color.white, 0.15f, 1f),
                hostelFacadeMat = MakeTexturedMat(std, "Mat_HostelFacade", texHostel, Color.white, 0.15f, 1f),
                cafeteriaMat = MakeTexturedMat(std, "Mat_CafeteriaKiosk", texCafeteria, Color.white, 0.20f, 1f),
                amenityFacadeMat = MakeTexturedMat(std, "Mat_AmenityFacade", texAmenity, Color.white, 0.15f, 1f),
                unidentifiedFacadeMat = MakeTexturedMat(std, "Mat_UnidentifiedFacade", texUnidentified, Color.white, 0.12f, 1f),
                buildingTrimMat = MakeMat(std, "Mat_BuildingTrim", new Color(0.58f, 0.56f, 0.52f), 0.12f),
                buildingRoofMat = MakeMat(std, "Mat_BuildingRoof", new Color(0.64f, 0.62f, 0.59f), 0.08f),
                greenSpaceMat = MakeTexturedMat(std, "Mat_GreenSpace", texParkGrass, Color.white, 0.05f, 1f),
                treeTrunkMat = MakeMat(std, "Mat_TreeTrunk", new Color(0.38f, 0.25f, 0.16f), 0.05f),
                treeLeafMat = MakeMat(std, "Mat_TreeLeaf", new Color(0.22f, 0.49f, 0.21f), 0.05f),
                waterMat = MakeMat(std, "Mat_VITLakeWater", new Color(0.16f, 0.45f, 0.62f), 0.75f),
                parkingMat = MakeMat(std, "Mat_ParkingArea", new Color(0.34f, 0.36f, 0.40f), 0.15f),
                gateMat = MakeMat(std, "Mat_CampusGate", new Color(0.78f, 0.74f, 0.66f), 0.2f),
                speedBreakerMat = MakeMat(std, "Mat_SpeedBreaker", new Color(0.92f, 0.72f, 0.12f), 0.2f),
                crosswalkMat = MakeMat(std, "Mat_Crosswalk", new Color(0.94f, 0.94f, 0.94f), 0.1f),
                busShelterMat = MakeMat(std, "Mat_BusShelter", new Color(0.22f, 0.46f, 0.72f), 0.3f),
                subwayConcreteMat = MakeMat(std, "Mat_SubwayConcrete", new Color(0.54f, 0.56f, 0.59f), 0.15f),
                subwayPortalMat = MakeMat(std, "Mat_SubwayPortal", new Color(0.45f, 0.26f, 0.62f), 0.2f),
                railwayMat = MakeMat(std, "Mat_RailwayBallast", new Color(0.26f, 0.22f, 0.20f), 0.1f),
                signboardMat = MakeMat(std, "Mat_SignboardBacking", new Color(0.12f, 0.16f, 0.24f), 0.2f),
                sportsCourtMat = MakeMat(std, "Mat_SportsCourt", new Color(0.22f, 0.44f, 0.56f), 0.15f),
                lampGlowMat = MakeMat(std, "Mat_StreetlightLamp", new Color(1.0f, 0.92f, 0.65f), 0.5f),
            };
        }

        private static Material MakeMat(Shader shader, string matName, Color color, float smoothness)
        {
            var mat = new Material(shader) { name = matName, color = color };
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }

        private static Material MakeTexturedMat(Shader shader, string matName, Texture2D tex, Color tint, float smoothness, float tiling)
        {
            var mat = new Material(shader) { name = matName, color = tint, mainTexture = tex };
            mat.mainTextureScale = new Vector2(tiling, tiling);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }

        public static CampusBuildStats BuildCampus(CampusMaterialSet mats, GameObject treePrefabAsset)
        {
            string[] topGroups =
            {
                "CampusGround", "Roads", "Intersections", "Buildings",
                "GreenSpaces", "Trees", "StreetInfrastructure", "Parking", "Gates", "Subways", "Cameras"
            };
            foreach (string grp in topGroups)
            {
                var old = GameObject.Find(grp);
                if (old != null) Object.DestroyImmediate(old);
            }

            CampusMasterMetadata metadata = CampusJsonLoader.LoadMetadata();
            RoadMasterRoot roadMaster = CampusJsonLoader.LoadRoadMaster();
            BuildingsRoot buildingsRoot = CampusJsonLoader.LoadBuildings();
            OpenGroundsRoot openGroundsRoot = CampusJsonLoader.LoadOpenGrounds();
            IntersectionsRoot intersectionsRoot = CampusJsonLoader.LoadIntersections();
            GreenSpacesRoot greensRoot = CampusJsonLoader.LoadGreenSpaces();
            TreesRoot treesRoot = CampusJsonLoader.LoadTrees();
            InfrastructureRoot infraRoot = CampusJsonLoader.LoadInfrastructure();
            SubwaysRoot subwaysRoot = CampusJsonLoader.LoadSubways();

            int roadsLayer = ResolveLayer(RoadsLayerName, 8);
            int buildingsLayer = ResolveLayer(BuildingsLayerName, 9);
            int greensLayer = ResolveLayer(GreenSpacesLayerName, 10);
            int groundLayer = ResolveLayer(GroundLayerName, 11);
            int subwaysLayer = ResolveLayer(SubwaysLayerName, 12);

            var groundParent = new GameObject("CampusGround") { layer = groundLayer };
            var roadsParent = new GameObject("Roads") { layer = roadsLayer };
            var intersectionsParent = new GameObject("Intersections") { layer = roadsLayer };
            var buildingsParent = new GameObject("Buildings") { layer = buildingsLayer };
            var acadGroup = new GameObject("AcademicBuildings") { layer = buildingsLayer };
            var mensHostelGroup = new GameObject("MensHostels") { layer = buildingsLayer };
            var womensHostelGroup = new GameObject("WomensHostels") { layer = buildingsLayer };
            var libraryGroup = new GameObject("Libraries") { layer = buildingsLayer };
            var foodGroup = new GameObject("FoodOutlets") { layer = buildingsLayer };
            var otherBldgGroup = new GameObject("OtherStructures") { layer = buildingsLayer };
            acadGroup.transform.SetParent(buildingsParent.transform, false);
            mensHostelGroup.transform.SetParent(buildingsParent.transform, false);
            womensHostelGroup.transform.SetParent(buildingsParent.transform, false);
            libraryGroup.transform.SetParent(buildingsParent.transform, false);
            foodGroup.transform.SetParent(buildingsParent.transform, false);
            otherBldgGroup.transform.SetParent(buildingsParent.transform, false);

            var greensParent = new GameObject("GreenSpaces") { layer = greensLayer };
            var openGroundsGroup = new GameObject("OpenGrounds") { layer = greensLayer };
            openGroundsGroup.transform.SetParent(greensParent.transform, false);
            var treesParent = new GameObject("Trees") { layer = greensLayer };
            var streetInfraParent = new GameObject("StreetInfrastructure") { layer = roadsLayer };
            var parkingParent = new GameObject("Parking") { layer = roadsLayer };
            var gatesParent = new GameObject("Gates") { layer = buildingsLayer };
            var subwaysParent = new GameObject("Subways") { layer = subwaysLayer };
            var camerasParent = new GameObject("Cameras");

            var stats = new CampusBuildStats { failedBuildingReports = new List<string>() };
            Bounds campusBounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;

            // 1. Roads
            if (roadMaster.road_segments != null)
            {
                var renderedPairs = new HashSet<string>();
                foreach (var seg in roadMaster.road_segments)
                {
                    string a = seg.start_node_id ?? string.Empty;
                    string b = seg.end_node_id ?? string.Empty;
                    string pairKey = string.CompareOrdinal(a, b) <= 0 ? $"{a}|{b}|{seg.road_type}" : $"{b}|{a}|{seg.road_type}";
                    if (!string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) && !renderedPairs.Add(pairKey))
                    {
                        continue;
                    }

                    Material rMat = seg.road_category == "main_road"
                        ? mats.mainRoadMat
                        : (seg.road_category == "pedestrian_path" ? mats.pedestrianPathMat : mats.internalRoadMat);

                    GameObject roadGo = RoadMeshBuilder.CreateRoadObject(seg, roadsParent.transform, rMat, mats.kerbMat, roadsLayer);
                    if (roadGo != null)
                    {
                        stats.roadsCreated++;
                        var mr = roadGo.GetComponent<MeshRenderer>();
                        if (!hasBounds) { campusBounds = mr.bounds; hasBounds = true; }
                        else { campusBounds.Encapsulate(mr.bounds); }
                    }
                }
            }

            // 2. Intersection Junction Pads
            if (intersectionsRoot?.intersections != null)
            {
                foreach (var inter in intersectionsRoot.intersections)
                {
                    RoadMeshBuilder.CreateIntersectionPad(inter, intersectionsParent.transform, mats.internalRoadMat, roadsLayer);
                    stats.intersectionsCreated++;
                }
            }

            // 3. Buildings (exact footprints + holes, architectural styling)
            var placedSignboards = new List<(string name, Vector3 pos)>();
            if (buildingsRoot.buildings != null)
            {
                foreach (var bldg in buildingsRoot.buildings)
                {
                    BuildingArchitecturalStyle style = BuildingMeshBuilder.ResolveStyle(bldg);
                    Material facadeMat = SelectBuildingFacadeMaterial(style, mats);
                    Transform targetParent = otherBldgGroup.transform;
                    if (bldg.building_category == "academic") targetParent = acadGroup.transform;
                    else if (bldg.building_category == "hostel_mens") targetParent = mensHostelGroup.transform;
                    else if (bldg.building_category == "hostel_womens") targetParent = womensHostelGroup.transform;
                    else if (bldg.building_category == "library") targetParent = libraryGroup.transform;
                    else if (style == BuildingArchitecturalStyle.Cafeteria_Kiosk) targetParent = foodGroup.transform;

                    GameObject bGo = BuildingMeshBuilder.CreateBuildingObject(
                        bldg,
                        style,
                        targetParent,
                        facadeMat,
                        mats.buildingTrimMat,
                        mats.buildingRoofMat,
                        buildingsLayer,
                        out string failureReason
                    );
                    if (bGo != null)
                    {
                        stats.buildingsCreated++;
                        var bData = bGo.GetComponent<BuildingData>();
                        if (BuildingLabelCatalog.TryGetVerifiedLabel(bldg.building_id, out VerifiedBuildingLabel vLabel))
                        {
                            SignboardBuilder.AttachSignboardIfVerified(
                                bGo,
                                new BuildingJson { building_id = bldg.building_id, name = vLabel.displayText, identification_status = bldg.identification_status, unity_x_m = bldg.unity_x_m, unity_z_m = bldg.unity_z_m },
                                style,
                                bData != null ? bData.heightMeters : 8.0f,
                                mats.signboardMat,
                                buildingsLayer,
                                placedSignboards
                            );
                        }
                        var mr = bGo.GetComponent<MeshRenderer>();
                        if (!hasBounds) { campusBounds = mr.bounds; hasBounds = true; }
                        else { campusBounds.Encapsulate(mr.bounds); }
                    }
                    else
                    {
                        stats.buildingsFailed++;
                        string msg = $"{bldg.building_id} ({bldg.name}): {failureReason}";
                        stats.failedBuildingReports.Add(msg);
                        Debug.LogWarning($"[RoadMemory] Building triangulation skipped -> {msg}");
                    }
                }
            }

            // 4. Green Spaces, Sports Courts & Trees
            if (greensRoot.green_spaces != null)
            {
                foreach (var gs in greensRoot.green_spaces)
                {
                    bool isCourt = gs.subtype == "pitch" || (gs.name != null && (gs.name.ToLowerInvariant().Contains("court") || gs.name.ToLowerInvariant().Contains("stadium")));
                    Material gsMat = isCourt ? mats.sportsCourtMat : mats.greenSpaceMat;
                    if (GreenSpaceMeshBuilder.CreateGreenSpaceObject(gs, greensParent.transform, gsMat, greensLayer) != null)
                    {
                        stats.greenSpacesCreated++;
                    }
                }
            }

            GameObject treeTemplate = treePrefabAsset != null
                ? treePrefabAsset
                : InfrastructureBuilder.CreateTreePrefabTemplate(mats.treeTrunkMat, mats.treeLeafMat, greensLayer);
            stats.treesCreated = InfrastructureBuilder.BuildTrees(treesRoot, treesParent.transform, treeTemplate, greensLayer);
            if (treePrefabAsset == null) Object.DestroyImmediate(treeTemplate);

            // 4b. Reclassified Open Grounds (Foodys plaza) & Gate Entrances (Main Gate, 3A Gate)
            if (openGroundsRoot != null)
            {
                if (openGroundsRoot.open_grounds != null)
                {
                    foreach (var og in openGroundsRoot.open_grounds)
                    {
                        bool isFoodies = og.infra_id == "BLDG_93175238" || (!string.IsNullOrEmpty(og.name) && og.name.ToLowerInvariant().Contains("food"));
                        bool isRuby = og.infra_id == "BLDG_1558831284";
                        Material ogMat = (isFoodies || isRuby) ? mats.pedestrianPathMat : mats.greenSpaceMat;
                        GameObject ogGo = GreenSpaceMeshBuilder.CreateGreenSpaceObject(og, openGroundsGroup.transform, ogMat, greensLayer);
                        if (isFoodies)
                        {
                            InfrastructureBuilder.BuildFoodiesPerimeterAndSign(og, openGroundsGroup.transform, mats.buildingTrimMat, mats.signboardMat, greensLayer);
                        }
                        else if (isRuby && ogGo != null)
                        {
                            var mr = ogGo.GetComponent<MeshRenderer>();
                            Bounds b = mr != null ? mr.bounds : new Bounds(new Vector3(989.7f, 0f, 148.2f), new Vector3(110f, 0.1f, 154f));
                            SignboardBuilder.CreateSignboardHierarchy(
                                ogGo.transform,
                                og.infra_id,
                                "<b><size=150%>Ruby</size></b>",
                                BuildingArchitecturalStyle.Academic_Modern,
                                new Vector3(b.center.x, 3.2f, b.center.z),
                                0.05f,
                                24.0f,
                                6.0f,
                                mats.signboardMat,
                                greensLayer,
                                Color.white,
                                -25f
                            );
                        }
                    }
                }
                if (openGroundsRoot.gate_structures != null)
                {
                    GateStructureJson mainGateData = null;
                    foreach (var gs in openGroundsRoot.gate_structures)
                    {
                        if (gs.building_id == "BLDG_1555145366") { mainGateData = gs; break; }
                    }
                    MainEntranceBuilder.BuildAuthenticMainEntrance(
                        gatesParent.transform,
                        mainGateData,
                        roadMaster,
                        mats.gateMat,
                        mats.buildingTrimMat,
                        mats.signboardMat,
                        mats.cafeteriaMat,
                        mats.ttCurtainWallMat,
                        mats.treeLeafMat,
                        buildingsLayer
                    );
                    MainEntranceBuilder.BuildGate1A(
                        gatesParent.transform,
                        roadMaster,
                        mats.gateMat,
                        mats.buildingTrimMat,
                        mats.cafeteriaMat,
                        mats.ttCurtainWallMat,
                        mats.cafeteriaMat,
                        mats.crosswalkMat,
                        mats.cafeteriaMat,
                        buildingsLayer
                    );
                    MainEntranceBuilder.BuildGdnCommemorativePillar(
                        gatesParent.transform,
                        mats.gateMat,
                        mats.buildingTrimMat,
                        mats.cafeteriaMat,
                        mats.signboardMat,
                        buildingsLayer
                    );
                    InfrastructureBuilder.BuildGateStructures(
                        openGroundsRoot.gate_structures,
                        roadMaster,
                        gatesParent.transform,
                        mats.gateMat,
                        mats.buildingTrimMat,
                        mats.signboardMat,
                        buildingsLayer
                    );
                }
            }

            // 5. Real OSM Infrastructure (Crossings, Speed Breakers, Parking, Bus Stops, Gates, VIT Lake Water)
            if (infraRoot != null)
            {
                InfrastructureBuilder.BuildTrafficCalming(infraRoot.traffic_calming, streetInfraParent.transform, mats.speedBreakerMat, roadsLayer);
                InfrastructureBuilder.BuildCrossings(infraRoot.traffic_signals_signs, streetInfraParent.transform, mats.crosswalkMat, roadsLayer);
                InfrastructureBuilder.BuildParkingAndBusStops(infraRoot.parking_bus_stops, parkingParent.transform, streetInfraParent.transform, mats.parkingMat, mats.busShelterMat, roadsLayer);
                InfrastructureBuilder.BuildGates(
                    infraRoot.streetlights_safety,
                    roadMaster,
                    openGroundsRoot?.gate_structures,
                    gatesParent.transform,
                    mats.gateMat,
                    mats.buildingTrimMat,
                    mats.signboardMat,
                    buildingsLayer
                );
                InfrastructureBuilder.BuildWaterBodies(infraRoot.bridges_tunnels_drainage, groundParent.transform, mats.waterMat, groundLayer);
                LakeFenceBuilder.BuildLakePerimeterFenceAndGates(
                    infraRoot,
                    mats.buildingTrimMat,
                    mats.buildingTrimMat,
                    mats.gateMat,
                    mats.signboardMat,
                    buildingsLayer
                );
            }
            InfrastructureBuilder.BuildOutdoorSeatingNearFoodOutlets(buildingsRoot, streetInfraParent.transform, mats.cafeteriaMat, mats.buildingTrimMat, roadsLayer);
            InfrastructureBuilder.BuildCampusStreetlights(roadMaster, streetInfraParent.transform, mats.buildingTrimMat, mats.lampGlowMat, roadsLayer);

            // 5b. Subways, Underground Passages, Staircases, Covered Walkways & Railway Track
            if (subwaysRoot != null)
            {
                if (subwaysRoot.underground_passages != null)
                    foreach (var p in subwaysRoot.underground_passages)
                        SubwayMeshBuilder.CreateUndergroundPassage(p, subwaysParent.transform, mats.subwayConcreteMat, mats.subwayPortalMat, subwaysLayer);
                if (subwaysRoot.staircases_ramps != null)
                    foreach (var s in subwaysRoot.staircases_ramps)
                        SubwayMeshBuilder.CreateStaircaseOrRamp(s, subwaysParent.transform, mats.kerbMat, subwaysLayer);
                if (subwaysRoot.covered_walkways != null)
                    foreach (var cw in subwaysRoot.covered_walkways)
                        SubwayMeshBuilder.CreateCoveredWalkway(cw, streetInfraParent.transform, mats.busShelterMat, roadsLayer);
                if (subwaysRoot.railway_tracks != null)
                    foreach (var rt in subwaysRoot.railway_tracks)
                        SubwayMeshBuilder.CreateRailwayTrack(rt, streetInfraParent.transform, mats.railwayMat, roadsLayer);
            }

            // 6. Ground Plane + Lighting + Multi-Mode Camera
            CreateGroundPlane(groundParent.transform, campusBounds, mats.groundMat, groundLayer);
            SetupEnvironmentLighting();
            SetupCameras(camerasParent.transform, campusBounds);

            Debug.Log(
                $"[RoadMemory] Built VIT Vellore 3D Digital Twin ({metadata.coordinate_system?.projected_crs}): " +
                $"{stats.roadsCreated} roads, {stats.intersectionsCreated} intersections, " +
                $"{stats.buildingsCreated}/{buildingsRoot.total_buildings} buildings ({stats.buildingsFailed} failed), " +
                $"{stats.greenSpacesCreated} green spaces, {stats.treesCreated} trees."
            );
            return stats;
        }

        private static Material SelectBuildingFacadeMaterial(BuildingArchitecturalStyle style, CampusMaterialSet mats)
        {
            switch (style)
            {
                case BuildingArchitecturalStyle.PRP_HexModular: return mats.prpHexMat;
                case BuildingArchitecturalStyle.TT_CurtainWall: return mats.ttCurtainWallMat;
                case BuildingArchitecturalStyle.SJT_HighRise: return mats.sjtRibbonMat;
                case BuildingArchitecturalStyle.MainBuilding_Heritage: return mats.mainHeritageMat;
                case BuildingArchitecturalStyle.GDN_Workshop: return mats.gdnWorkshopMat;
                case BuildingArchitecturalStyle.SMV_Hexagon: return mats.smvHexagonMat;
                case BuildingArchitecturalStyle.Academic_Modern: return mats.academicFacadeMat;
                case BuildingArchitecturalStyle.Periyar_Library: return mats.libraryMat;
                case BuildingArchitecturalStyle.Auditorium_Hall: return mats.auditoriumMat;
                case BuildingArchitecturalStyle.Sports_Hall: return mats.sportsHallMat;
                case BuildingArchitecturalStyle.Hostel_Tower: return mats.hostelTowerMat;
                case BuildingArchitecturalStyle.Hostel_Classic: return mats.hostelFacadeMat;
                case BuildingArchitecturalStyle.Cafeteria_Kiosk: return mats.cafeteriaMat;
                case BuildingArchitecturalStyle.Utility_Service: return mats.amenityFacadeMat;
                default: return mats.unidentifiedFacadeMat;
            }
        }

        private static int ResolveLayer(string layerName, int fallbackIndex)
        {
            int idx = LayerMask.NameToLayer(layerName);
            return idx >= 0 ? idx : fallbackIndex;
        }

        private static void CreateGroundPlane(Transform parent, Bounds bounds, Material mat, int layer)
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "CampusGroundTerrain";
            ground.layer = layer;
            ground.transform.SetParent(parent, false);
            Vector3 center = bounds.center;
            float sizeX = Mathf.Max(2600f, bounds.size.x + 400f);
            float sizeZ = Mathf.Max(2600f, bounds.size.z + 400f);
            ground.transform.position = new Vector3(center.x, -0.5f, center.z);
            ground.transform.localScale = new Vector3(sizeX, 1.0f, sizeZ);
            ground.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void SetupEnvironmentLighting()
        {
            Light sun = Object.FindFirstObjectByType<Light>();
            if (sun == null)
            {
                var lightGo = new GameObject("CampusDirectionalLight");
                sun = lightGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            sun.color = new Color(1.0f, 0.96f, 0.88f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.76f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.30f, 0.25f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.78f, 0.86f, 0.94f);
            RenderSettings.fogStartDistance = 650f;
            RenderSettings.fogEndDistance = 2400f;
        }

        private static void SetupCameras(Transform camerasParent, Bounds bounds)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
            }
            cam.transform.SetParent(camerasParent, false);
            cam.nearClipPlane = 0.4f;
            cam.farClipPlane = 6000f;
            cam.backgroundColor = new Color(0.68f, 0.82f, 0.95f);

            // Static anchor for Third-Person Vehicle Follow mode (future virtual cars)
            var vehicleAnchor = new GameObject("FutureVehicleCameraAnchor");
            vehicleAnchor.transform.SetParent(camerasParent, false);
            vehicleAnchor.transform.position = new Vector3(0f, 0.5f, -80f);

            Vector3 aerialPos = new Vector3(280f, 680f, -860f);
            Vector3 aerialEuler = new Vector3(36.5f, 5f, 0f);
            cam.fieldOfView = 60f;
            cam.transform.position = aerialPos;
            cam.transform.eulerAngles = aerialEuler;

            var controller = cam.GetComponent<CampusCameraController>();
            if (controller == null) controller = cam.gameObject.AddComponent<CampusCameraController>();
            controller.activeMode = CampusCameraMode.Aerial;
            controller.defaultAerialPosition = aerialPos;
            controller.defaultAerialEuler = aerialEuler;
            controller.defaultGroundPosition = new Vector3(120f, 1.75f, -60f);
            controller.vehicleFollowTarget = vehicleAnchor.transform;
        }
    }
}
