using System.Collections.Generic;
using UnityEngine;

namespace RoadMemory.Vehicles
{
    /// <summary>
    /// Animates rotating vehicle wheels and, for bicycles, live crank/pedal/leg pedalling motion
    /// driven by CarDriver.currentSpeedMps.
    /// </summary>
    public class VehicleAnimator : MonoBehaviour
    {
        [Header("Wheels")]
        public List<Transform> wheelTransforms = new List<Transform>();
        public float wheelRadius = 0.35f;

        [Header("Bicycle Pedalling (Optional)")]
        public bool animatePedalling = false;
        public Transform crankPivot;
        public Transform leftPedalPivot;
        public Transform rightPedalPivot;
        public float crankRadius = 0.17f;

        [Header("Cyclist Legs (Optional)")]
        public Transform leftHip;
        public Transform leftKnee;
        public Transform rightHip;
        public Transform rightKnee;
        public float thighLength = 0.40f;
        public float shinLength = 0.40f;

        private CarDriver _driver;
        private Vector3 _lastPos;
        private float _crankAngleDeg;

        private void Awake()
        {
            _driver = GetComponent<CarDriver>();
            _lastPos = transform.position;
        }

        private void Update()
        {
            float speed = 0f;
            if (_driver != null && _driver.enabled)
            {
                speed = _driver.currentSpeedMps;
            }
            else if (Time.deltaTime > 0.0001f)
            {
                speed = Vector3.Distance(transform.position, _lastPos) / Time.deltaTime;
            }
            _lastPos = transform.position;

            if (speed > 0.02f && wheelRadius > 0.01f)
            {
                float wheelDeg = (speed / wheelRadius) * Mathf.Rad2Deg * Time.deltaTime;
                for (int i = 0; i < wheelTransforms.Count; i++)
                {
                    if (wheelTransforms[i] != null)
                        wheelTransforms[i].Rotate(wheelDeg, 0f, 0f, Space.Self);
                }

                if (animatePedalling && crankPivot != null)
                {
                    // Realistic cadence proportional to cycling speed
                    float crankDeg = (speed / (wheelRadius * 1.35f)) * Mathf.Rad2Deg * Time.deltaTime;
                    _crankAngleDeg = (_crankAngleDeg + crankDeg) % 360f;
                    crankPivot.localRotation = Quaternion.Euler(_crankAngleDeg, 0f, 0f);

                    // Keep pedals level in bike local space
                    if (leftPedalPivot != null)
                        leftPedalPivot.localRotation = Quaternion.Euler(-_crankAngleDeg, 0f, 0f);
                    if (rightPedalPivot != null)
                        rightPedalPivot.localRotation = Quaternion.Euler(-_crankAngleDeg, 0f, 0f);

                    SolveLegIK(leftHip, leftKnee, leftPedalPivot);
                    SolveLegIK(rightHip, rightKnee, rightPedalPivot);
                }
            }
        }

        private void SolveLegIK(Transform hip, Transform knee, Transform pedalTarget)
        {
            if (hip == null || knee == null || pedalTarget == null) return;

            // Work in the vehicle's local YZ sagittal plane
            Vector3 hipLocal = transform.InverseTransformPoint(hip.position);
            Vector3 footLocal = transform.InverseTransformPoint(pedalTarget.position);

            float dz = footLocal.z - hipLocal.z;
            float dy = footLocal.y - hipLocal.y;
            float dist = Mathf.Sqrt(dz * dz + dy * dy);
            float maxReach = (thighLength + shinLength) * 0.98f;
            float minReach = Mathf.Abs(thighLength - shinLength) + 0.05f;
            dist = Mathf.Clamp(dist, minReach, maxReach);

            // Angle from straight-down (-Y) toward forward (+Z)
            float targetAngle = Mathf.Atan2(dz, -dy);

            // Law of cosines for thigh & knee bend (knee bends forward: +Z)
            float cosHipOffset = Mathf.Clamp(
                (thighLength * thighLength + dist * dist - shinLength * shinLength) / (2f * thighLength * dist),
                -1f, 1f);
            float hipOffset = Mathf.Acos(cosHipOffset);
            float thighAngleFromDown = targetAngle + hipOffset;

            float cosKneeInterior = Mathf.Clamp(
                (thighLength * thighLength + shinLength * shinLength - dist * dist) / (2f * thighLength * shinLength),
                -1f, 1f);
            float kneeBend = Mathf.PI - Mathf.Acos(cosKneeInterior);

            // Local rotation around X: positive X pitches forward/up?
            // Note: In Unity left-handed coordinates, +X rotation moves +Y toward +Z and -Y toward -Z.
            // So rotating -thighAngleFromDown around X moves -Y toward +Z!
            hip.localRotation = Quaternion.Euler(-thighAngleFromDown * Mathf.Rad2Deg, 0f, 0f);
            knee.localRotation = Quaternion.Euler(kneeBend * Mathf.Rad2Deg, 0f, 0f);
        }
    }
}
