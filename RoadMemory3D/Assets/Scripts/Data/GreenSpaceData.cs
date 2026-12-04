using UnityEngine;

namespace RoadMemory.Data
{
    /// <summary>
    /// Preserves OSM infrastructure IDs and metadata on 3D green space GameObjects.
    /// </summary>
    public class GreenSpaceData : MonoBehaviour
    {
        public string infraId;
        public string subtype;
        public string featureName;

        public void Initialize(GreenSpaceJson src)
        {
            infraId = src.infra_id;
            subtype = src.subtype;
            featureName = src.name;
        }
    }
}
