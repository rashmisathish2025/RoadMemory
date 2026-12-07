using System.IO;
using RoadMemory.Data;
using UnityEngine;

namespace RoadMemory.Import
{
    /// <summary>
    /// Loads pre-projected VIT Vellore master JSON datasets from StreamingAssets.
    /// </summary>
    public static class CampusJsonLoader
    {
        public static T LoadFromStreamingAssets<T>(string fileName)
        {
            string path = Path.Combine(Application.streamingAssetsPath, fileName);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException(
                    $"Required RoadMemory dataset not found in StreamingAssets: {path}"
                );
            }

            string json = File.ReadAllText(path);
            T parsed = JsonUtility.FromJson<T>(json);
            if (parsed == null)
            {
                throw new InvalidDataException($"Failed to parse JSON dataset: {fileName}");
            }
            return parsed;
        }

        public static CampusMasterMetadata LoadMetadata() =>
            LoadFromStreamingAssets<CampusMasterMetadata>("campus_master_metadata.json");

        public static RoadMasterRoot LoadRoadMaster() =>
            LoadFromStreamingAssets<RoadMasterRoot>("road_master.json");

        public static BuildingsRoot LoadBuildings() =>
            LoadFromStreamingAssets<BuildingsRoot>("vit_buildings_unity.json");

        public static OpenGroundsRoot LoadOpenGrounds() =>
            LoadFromStreamingAssets<OpenGroundsRoot>("vit_open_grounds_unity.json");

        public static IntersectionsRoot LoadIntersections() =>
            LoadFromStreamingAssets<IntersectionsRoot>("vit_intersections_unity.json");

        public static GreenSpacesRoot LoadGreenSpaces() =>
            LoadFromStreamingAssets<GreenSpacesRoot>("vit_green_spaces_unity.json");

        public static TreesRoot LoadTrees() =>
            LoadFromStreamingAssets<TreesRoot>("vit_trees_unity.json");

        public static InfrastructureRoot LoadInfrastructure() =>
            LoadFromStreamingAssets<InfrastructureRoot>("vit_infrastructure_unity.json");

        public static SubwaysRoot LoadSubways() =>
            LoadFromStreamingAssets<SubwaysRoot>("vit_subways_unity.json");

        public static CampusBoundaryRoot LoadCampusBoundary() =>
            LoadFromStreamingAssets<CampusBoundaryRoot>("vit_campus_boundary_unity.json");

        public static RoadHazardsRoot LoadRoadHazards() =>
            LoadFromStreamingAssets<RoadHazardsRoot>("road_hazards_unity.json");
    }
}
