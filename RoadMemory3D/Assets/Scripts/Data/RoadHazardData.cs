using UnityEngine;

namespace RoadMemory.Data
{
    /// <summary>
    /// Stores structured road hazard metadata on 3D hazard GameObjects for Play Mode inspection
    /// and future AI integration (YOLO, XGBoost, GraphSAGE, Dashboard).
    /// </summary>
    public class RoadHazardData : MonoBehaviour
    {
        public string hazardId;
        public string hazardType;
        public string displayName;
        public string category;
        public bool isDynamic;
        public double latitude;
        public double longitude;
        public Vector3 unityPosition;
        public string roadSegmentId;
        public string roadName;
        public string severity;
        public float riskScore;
        public string status;
        public bool isSimulated = true;

        public void Initialize(RoadHazardJson src)
        {
            hazardId = src.hazard_id;
            hazardType = src.hazard_type;
            displayName = src.display_name;
            category = src.category;
            isDynamic = src.is_dynamic;
            latitude = src.latitude;
            longitude = src.longitude;
            unityPosition = new Vector3(src.unity_x_m, src.unity_y_m, src.unity_z_m);
            roadSegmentId = src.road_segment_id;
            roadName = src.road_name;
            severity = src.severity;
            riskScore = src.risk_score;
            status = src.status;
            isSimulated = src.is_simulated;
        }
    }
}
