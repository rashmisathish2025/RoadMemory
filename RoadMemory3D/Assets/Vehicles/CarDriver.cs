using System.Collections.Generic;
using UnityEngine;

namespace RoadMemory.Vehicles
{
    // Drives a vehicle along the road network: follows waypoints, obeys speed limits,
    // and picks a random road at each junction.
    public class CarDriver : MonoBehaviour
    {
        [Header("Speed")]
        [Tooltip("1 = drive at the road's speed limit. 0.8 = slower, 1.2 = faster.")]
        public float speedMultiplier = 1f;
        public float acceleration = 3f;      // metres per second squared
        public float turnSpeed = 120f;       // degrees per second
        public float arriveDistance = 1.5f;  // how close counts as "reached the waypoint"

        [Header("Lane")]
        public bool driveOnLeft = true;      // India drives on the left
        public float laneOffset = 1.0f;      // metres away from the road centreline

        [Header("Info (read-only)")]
        public string currentRoad;
        public float currentSpeedMps;

        RoadEdge edge;
        int targetIndex;

        void Start()
        {
            if (RoadNetwork.Instance == null || !RoadNetwork.Instance.IsLoaded)
            {
                Debug.LogError("CarDriver: no loaded RoadNetwork in the scene. Add the RoadNetwork object first.");
                enabled = false;
                return;
            }
            Respawn();
        }

        void Update()
        {
            if (edge == null) return;

            Vector3 target = GetTarget();
            Vector3 toTarget = target - transform.position;
            Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);

            if (flat.magnitude < arriveDistance)
            {
                AdvanceTarget();
                return;
            }
            Vector3 dir = flat.normalized;

            // Turn towards the target
            Quaternion want = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * Time.deltaTime);

            // Slow down in sharp turns, otherwise follow the speed limit
            float align = Mathf.Clamp01(Vector3.Dot(transform.forward, dir));
            float corner = Mathf.Lerp(0.3f, 1f, align);
            float targetSpeed = edge.speedLimitMps * speedMultiplier * corner;
            currentSpeedMps = Mathf.MoveTowards(currentSpeedMps, targetSpeed, acceleration * Time.deltaTime);

            transform.position = Vector3.MoveTowards(transform.position, target, currentSpeedMps * Time.deltaTime);
        }

        Vector3 GetTarget()
        {
            Vector3 a = edge.points[targetIndex - 1];
            Vector3 b = edge.points[targetIndex];
            Vector3 legDir = b - a;
            legDir.y = 0f;
            legDir.Normalize();
            return b + LaneOffsetVector(legDir);
        }

        Vector3 LaneOffsetVector(Vector3 travelDir)
        {
            Vector3 right = Vector3.Cross(Vector3.up, travelDir);
            return (driveOnLeft ? -right : right) * laneOffset;
        }

        void AdvanceTarget()
        {
            targetIndex++;
            if (targetIndex < edge.points.Count) return;

            // Reached the end of this road piece: choose the next one
            RoadEdge next = ChooseNext(edge);
            if (next == null)
            {
                Respawn();
                return;
            }
            edge = next;
            targetIndex = 1;
            currentRoad = edge.roadName;
        }

        RoadEdge ChooseNext(RoadEdge from)
        {
            List<RoadEdge> options = RoadNetwork.Instance.GetOutgoing(from.toNode);
            if (options == null || options.Count == 0) return null;

            // Avoid U-turns unless it's a dead end
            var candidates = new List<RoadEdge>();
            foreach (var o in options)
                if (o.toNode != from.fromNode) candidates.Add(o);
            if (candidates.Count == 0) candidates = options;

            return candidates[Random.Range(0, candidates.Count)];
        }

        void Respawn()
        {
            RoadEdge e = RoadNetwork.Instance.GetRandomEdge();
            if (e == null) return;

            edge = e;
            targetIndex = 1;
            currentRoad = e.roadName;
            currentSpeedMps = 0f;

            Vector3 dir = e.points[1] - e.points[0];
            dir.y = 0f;
            dir.Normalize();
            transform.position = e.points[0] + LaneOffsetVector(dir);
            if (dir != Vector3.zero)
                transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }
    }
}