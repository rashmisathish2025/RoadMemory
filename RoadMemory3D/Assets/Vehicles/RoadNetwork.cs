using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using RoadMemory.Data;

namespace RoadMemory.Vehicles
{
    // Shape of road_master.json (JsonUtility ignores fields we don't list)
    [Serializable]
    public class RoadMasterFileForCars
    {
        public RoadNodeJson[] nodes;
        public RoadSegmentJson[] road_segments;
    }

    // One drivable direction along a road segment
    public class RoadEdge
    {
        public string segmentId;
        public string roadName;
        public string fromNode;
        public string toNode;
        public List<Vector3> points = new List<Vector3>();
        public float speedLimitMps;
    }

    public class RoadNetwork : MonoBehaviour
    {
        public static RoadNetwork Instance { get; private set; }

        [Tooltip("File name inside StreamingAssets")]
        public string fileName = "road_master.json";

        [Tooltip("Used when a road has no speed limit in the data (km/h)")]
        public float defaultSpeedKmh = 20f;

        public bool IsLoaded { get; private set; }

        readonly Dictionary<string, List<RoadEdge>> outgoing = new Dictionary<string, List<RoadEdge>>();
        readonly List<RoadEdge> allEdges = new List<RoadEdge>();
        int nodeCount;

        void Awake()
        {
            Instance = this;
            Load();
        }

        void Load()
        {
            string path = Path.Combine(Application.streamingAssetsPath, fileName);
            if (!File.Exists(path))
            {
                Debug.LogError("RoadNetwork: file not found at " + path);
                return;
            }

            var data = JsonUtility.FromJson<RoadMasterFileForCars>(File.ReadAllText(path));
            if (data == null || data.road_segments == null || data.nodes == null)
            {
                Debug.LogError("RoadNetwork: could not read nodes/road_segments from the JSON");
                return;
            }
            nodeCount = data.nodes.Length;

            foreach (var seg in data.road_segments)
            {
                if (seg.waypoints == null || seg.waypoints.Length < 2) continue;

                var forwardPoints = new List<Vector3>();
                foreach (var w in seg.waypoints)
                    forwardPoints.Add(new Vector3(w.x_m, w.y_m, w.z_m));

                float speed = ParseSpeedMps(seg);

                AddEdge(seg, seg.start_node_id, seg.end_node_id, forwardPoints, speed);

                if (!seg.oneway)
                {
                    var reversed = new List<Vector3>(forwardPoints);
                    reversed.Reverse();
                    AddEdge(seg, seg.end_node_id, seg.start_node_id, reversed, speed);
                }
            }

            IsLoaded = true;
            Debug.Log($"RoadNetwork: loaded {nodeCount} nodes and {allEdges.Count} drivable edges.");
        }

        void AddEdge(RoadSegmentJson seg, string from, string to, List<Vector3> pts, float speedMps)
        {
            var e = new RoadEdge
            {
                segmentId = seg.road_segment_id,
                roadName = seg.name,
                fromNode = from,
                toNode = to,
                points = pts,
                speedLimitMps = speedMps
            };
            allEdges.Add(e);

            if (!outgoing.TryGetValue(from, out var list))
            {
                list = new List<RoadEdge>();
                outgoing[from] = list;
            }
            list.Add(e);
        }

        // maxspeed_display looks like "20 km/h" or "UNKNOWN"
        float ParseSpeedMps(RoadSegmentJson seg)
        {
            float kmh = defaultSpeedKmh;
            if (seg.attributes != null && !string.IsNullOrEmpty(seg.attributes.maxspeed_display))
            {
                string first = seg.attributes.maxspeed_display.Split(' ')[0];
                if (float.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && parsed > 0f)
                    kmh = parsed;
            }
            return kmh / 3.6f;
        }

        public List<RoadEdge> GetOutgoing(string nodeId)
        {
            return outgoing.TryGetValue(nodeId, out var list) ? list : null;
        }

        public RoadEdge GetRandomEdge()
        {
            if (allEdges.Count == 0) return null;
            return allEdges[UnityEngine.Random.Range(0, allEdges.Count)];
        }
    }
}