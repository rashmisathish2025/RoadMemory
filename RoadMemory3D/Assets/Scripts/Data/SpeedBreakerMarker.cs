using UnityEngine;

namespace RoadMemory.Data
{
    /// <summary>
    /// Marks a 3D campus speed breaker so vehicles slow down smoothly to cross it
    /// without treating it as a blocked road or triggering a detour.
    /// </summary>
    public class SpeedBreakerMarker : MonoBehaviour
    {
        public string roadSegmentId;
        public string roadName;
        public float spanWidthM = 6.0f;
        public float recommendedCrossSpeedFactor = 0.48f;
    }
}
