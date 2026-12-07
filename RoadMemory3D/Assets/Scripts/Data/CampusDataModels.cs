using System;

namespace RoadMemory.Data
{
    [Serializable]
    public class CoordinateSystemMetadata
    {
        public string source_crs;
        public string projected_crs;
        public double origin_lat;
        public double origin_lon;
        public double origin_utm_easting;
        public double origin_utm_northing;
        public float scale_meters_per_unity_unit;
    }

    [Serializable]
    public class CampusMasterMetadata
    {
        public string project;
        public string campus;
        public string data_source;
        public CoordinateSystemMetadata coordinate_system;
    }

    [Serializable]
    public class WaypointData
    {
        public double lat;
        public double lon;
        public float x_m;
        public float y_m;
        public float z_m;
    }

    [Serializable]
    public class RoadAttributesData
    {
        public string surface;
        public string smoothness;
        public string width;
        public string lanes;
        public string access;
        public string maxspeed;
        public string maxspeed_unit;
        public string maxspeed_display;
        public string maxspeed_forward;
        public string maxspeed_backward;
        public string incline;
        public string sidewalk;
        public string lit;
        public string bridge;
        public string tunnel;
        public string traffic_calming;
    }

    [Serializable]
    public class RoadSegmentJson
    {
        public string road_segment_id;
        public string osm_id;
        public string start_node_id;
        public string end_node_id;
        public string name;
        public string road_type;
        public string road_category;
        public float length_m;
        public bool oneway;
        public string direction;
        public RoadAttributesData attributes;
        public WaypointData[] waypoints;
        public int linked_infrastructure_count;
        public string data_source;
    }

    [Serializable]
    public class RoadNodeJson
    {
        public string node_id;
        public string osm_node_id;
        public double lat;
        public double lon;
        public float unity_x_m;
        public float unity_y_m;
        public float unity_z_m;
        public int degree;
        public bool is_intersection;
        public string[] connected_road_segment_ids;
        public string data_source;
    }

    [Serializable]
    public class RoadMasterRoot
    {
        public RoadNodeJson[] nodes;
        public RoadSegmentJson[] road_segments;
    }

    [Serializable]
    public class FootprintPointXZ
    {
        public float x_m;
        public float z_m;
    }

    [Serializable]
    public class PolygonRingJson
    {
        public FootprintPointXZ[] points;
    }

    [Serializable]
    public class BuildingJson
    {
        public string building_id;
        public string osm_id;
        public string name;
        public string building_category;
        public string identification_status;
        public float area_m2;
        public float levels;
        public float unity_x_m;
        public float unity_z_m;
        public FootprintPointXZ[] footprint;
        public PolygonRingJson[] holes;
        public FootprintPointXZ[] roof_vertices;
        public int[] roof_triangles;
    }

    [Serializable]
    public class GateStructureJson
    {
        public string building_id;
        public string name;
        public float unity_x_m;
        public float unity_z_m;
        public FootprintPointXZ[] footprint;
        public PolygonRingJson[] holes;
        public FootprintPointXZ[] roof_vertices;
        public int[] roof_triangles;
    }

    [Serializable]
    public class OpenGroundsRoot
    {
        public GreenSpaceJson[] open_grounds;
        public GateStructureJson[] gate_structures;
    }

    [Serializable]
    public class BuildingsRoot
    {
        public int total_buildings;
        public BuildingJson[] buildings;
    }

    [Serializable]
    public class IntersectionJson
    {
        public string node_id;
        public string osm_node_id;
        public float unity_x_m;
        public float unity_z_m;
        public int degree;
    }

    [Serializable]
    public class IntersectionsRoot
    {
        public IntersectionJson[] intersections;
    }

    [Serializable]
    public class GreenSpaceJson
    {
        public string infra_id;
        public string subtype;
        public string name;
        public FootprintPointXZ[] footprint;
        public PolygonRingJson[] holes;
        public FootprintPointXZ[] roof_vertices;
        public int[] roof_triangles;
    }

    [Serializable]
    public class GreenSpacesRoot
    {
        public int total_green_spaces;
        public GreenSpaceJson[] green_spaces;
    }

    [Serializable]
    public class TreePointJson
    {
        public string infra_id;
        public float x_m;
        public float z_m;
        public float scale;
    }

    [Serializable]
    public class TreesRoot
    {
        public int total_trees;
        public TreePointJson[] trees;
    }

    [Serializable]
    public class InfraPointJson
    {
        public string infra_id;
        public string subtype;
        public string name;
        public string nearest_road_segment_id;
        public float x_m;
        public float z_m;
    }

    [Serializable]
    public class InfraPolyJson
    {
        public string infra_id;
        public string subtype;
        public string name;
        public string nearest_road_segment_id;
        public FootprintPointXZ[] footprint;
        public PolygonRingJson[] holes;
        public FootprintPointXZ[] roof_vertices;
        public int[] roof_triangles;
    }

    [Serializable]
    public class InfraGroupJson
    {
        public InfraPointJson[] points;
        public InfraPolyJson[] polygons;
    }

    [Serializable]
    public class InfrastructureRoot
    {
        public InfraGroupJson traffic_calming;
        public InfraGroupJson traffic_signals_signs;
        public InfraGroupJson streetlights_safety;
        public InfraGroupJson parking_bus_stops;
        public InfraGroupJson bridges_tunnels_drainage;
    }

    [Serializable]
    public class BoundaryWallSegmentJson
    {
        public string wall_id;
        public string campus_zone;
        public FootprintPointXZ[] points;
    }

    [Serializable]
    public class BoundaryZoneJson
    {
        public string zone_id;
        public string name;
        public FootprintPointXZ[] roof_vertices;
        public int[] roof_triangles;
    }

    [Serializable]
    public class CampusBoundaryRoot
    {
        public string source;
        public int wall_segment_count;
        public int zone_count;
        public BoundaryWallSegmentJson[] wall_segments;
        public BoundaryZoneJson[] interior_polygons;
        public BoundaryZoneJson exterior_ground;
    }

    [Serializable]
    public class RoadHazardJson
    {
        public string hazard_id;
        public string hazard_type;
        public string display_name;
        public string category;
        public bool is_dynamic;
        public double latitude;
        public double longitude;
        public float unity_x_m;
        public float unity_y_m;
        public float unity_z_m;
        public float yaw_deg;
        public string road_segment_id;
        public string road_name;
        public string severity;
        public float risk_score;
        public string status;
        public bool is_simulated;
    }

    [Serializable]
    public class RoadHazardsRoot
    {
        public string schema_version;
        public string source;
        public bool is_simulated;
        public int total_hazards;
        public int hazard_types_count;
        public RoadHazardJson[] hazards;
    }
}
