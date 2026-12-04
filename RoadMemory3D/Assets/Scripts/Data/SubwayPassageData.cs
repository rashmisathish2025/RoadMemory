using UnityEngine;

namespace RoadMemory.Data
{
    /// <summary>
    /// Preserves OSM subway/underpass IDs and metadata on 3D underground passage GameObjects.
    /// </summary>
    public class SubwayPassageData : MonoBehaviour
    {
        public string featureId;
        public string osmId;
        public string passageName;
        public string classification;
        public bool crossesRailway;
        public float lengthMeters;
        public float widthMeters;
        public float depthMeters;

        public void Initialize(SubwayPassageJson src)
        {
            featureId = src.feature_id;
            osmId = src.osm_id;
            passageName = src.name;
            classification = src.classification;
            crossesRailway = src.crosses_railway;
            lengthMeters = src.length_m;
            widthMeters = src.width_m;
            depthMeters = src.depth_m;
        }
    }
}
