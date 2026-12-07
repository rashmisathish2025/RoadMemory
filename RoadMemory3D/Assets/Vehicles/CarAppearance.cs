using UnityEngine;

namespace RoadMemory.Vehicles
{
    // Paints the car so variants are easy to tell apart (colour shows in Play mode).
    public class CarAppearance : MonoBehaviour
    {
        public Color bodyColor = Color.white;

        void Awake()
        {
            foreach (var r in GetComponentsInChildren<Renderer>())
                r.material.color = bodyColor;
        }
    }
}