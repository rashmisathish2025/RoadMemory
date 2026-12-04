using UnityEngine;

namespace RoadMemory.Data
{
    /// <summary>
    /// Preserves building IDs, verified names, architectural style profile, and metadata on 3D building GameObjects.
    /// </summary>
    public class BuildingData : MonoBehaviour
    {
        public string buildingId;
        public string osmId;
        public string buildingName;
        public string buildingCategory;
        public string identificationStatus;
        public string architecturalStyle;
        public bool isApproximateModel;
        public float areaM2;
        public float heightMeters;

        public void Initialize(BuildingJson src, float extrudedHeight, string styleName, bool approximate)
        {
            buildingId = src.building_id;
            osmId = src.osm_id;
            buildingName = src.name;
            buildingCategory = src.building_category;
            identificationStatus = src.identification_status;
            architecturalStyle = styleName;
            isApproximateModel = approximate;
            areaM2 = src.area_m2;
            heightMeters = extrudedHeight;
        }
    }
}
