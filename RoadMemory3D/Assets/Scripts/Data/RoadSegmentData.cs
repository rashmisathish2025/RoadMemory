using UnityEngine;

namespace RoadMemory.Data
{
    /// <summary>
    /// Preserves stable RoadMemory segment IDs, topology, and OSM attributes on 3D road GameObjects.
    /// </summary>
    public class RoadSegmentData : MonoBehaviour
    {
        public string roadSegmentId;
        public string osmId;
        public string startNodeId;
        public string endNodeId;
        public string roadName;
        public string roadType;
        public string roadCategory;
        public float lengthMeters;
        public bool oneway;
        public string surface;
        public string maxspeedDisplay;

        public void Initialize(RoadSegmentJson src)
        {
            roadSegmentId = src.road_segment_id;
            osmId = src.osm_id;
            startNodeId = src.start_node_id;
            endNodeId = src.end_node_id;
            roadName = src.name;
            roadType = src.road_type;
            roadCategory = src.road_category;
            lengthMeters = src.length_m;
            oneway = src.oneway;
            surface = src.attributes != null ? src.attributes.surface : "UNKNOWN";
            maxspeedDisplay = src.attributes != null ? src.attributes.maxspeed_display : "UNKNOWN";
        }
    }
}
