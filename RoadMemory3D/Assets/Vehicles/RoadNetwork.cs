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
        public float roadWidthM = 6.2f;
        public float lengthM;
    }

    [Serializable]
    public class CampusBoundaryIdsFile
    {
        public string[] campus_segment_ids;
    }

    public class RoadNetwork : MonoBehaviour
    {
        public static RoadNetwork Instance { get; private set; }

        [Tooltip("File name inside StreamingAssets")]
        public string fileName = "road_master.json";

        [Tooltip("Used when a road has no speed limit in the data (km/h)")]
        public float defaultSpeedKmh = 20f;

        [Tooltip("Exclude pedestrian_path segments (footway, steps, pedestrian)")]
        public bool excludePedestrianPaths = true;

        [Tooltip("Exclude segments with private or no access")]
        public bool excludePrivateAccess = true;

        [Tooltip("Restrict drivable network strictly to verified VIT Vellore campus boundary")]
        public bool enforceCampusBoundary = true;

        public bool IsLoaded { get; private set; }

        readonly Dictionary<string, List<RoadEdge>> outgoing = new Dictionary<string, List<RoadEdge>>();
        readonly Dictionary<string, RoadEdge> edgesById = new Dictionary<string, RoadEdge>();
        readonly List<RoadEdge> allEdges = new List<RoadEdge>();
        readonly HashSet<string> campusSegmentIds = new HashSet<string>();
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

            campusSegmentIds.Clear();
            if (enforceCampusBoundary)
            {
                string boundaryPath = Path.Combine(Application.streamingAssetsPath, "vit_campus_polygon_unity.json");
                if (File.Exists(boundaryPath))
                {
                    var bData = JsonUtility.FromJson<CampusBoundaryIdsFile>(File.ReadAllText(boundaryPath));
                    if (bData != null && bData.campus_segment_ids != null)
                    {
                        foreach (var sid in bData.campus_segment_ids)
                        {
                            if (!string.IsNullOrEmpty(sid)) campusSegmentIds.Add(sid);
                        }
                    }
                }
            }

            foreach (var seg in data.road_segments)
            {
                if (seg.waypoints == null || seg.waypoints.Length < 2) continue;
                if (enforceCampusBoundary && campusSegmentIds.Count > 0 && !campusSegmentIds.Contains(seg.road_segment_id)) continue;
                if (excludePedestrianPaths && seg.road_category == "pedestrian_path") continue;
                if (excludePrivateAccess && seg.attributes != null &&
                    (seg.attributes.access == "private" || seg.attributes.access == "no")) continue;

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

            _nodeKeys = new string[outgoing.Count];
            outgoing.Keys.CopyTo(_nodeKeys, 0);
            IsLoaded = true;
            Debug.Log($"RoadNetwork: loaded {nodeCount} nodes and {allEdges.Count} drivable edges.");
        }

        string[] _nodeKeys;
        readonly Dictionary<string, float> _pfDist = new Dictionary<string, float>();
        readonly Dictionary<string, RoadEdge> _pfPrev = new Dictionary<string, RoadEdge>();
        readonly HashSet<string> _pfVisited = new HashSet<string>();
        readonly List<string> _pfOpen = new List<string>();

        void AddEdge(RoadSegmentJson seg, string from, string to, List<Vector3> pts, float speedMps)
        {
            float len = 0f;
            for (int k = 1; k < pts.Count; k++)
                len += Vector3.Distance(pts[k - 1], pts[k]);

            var e = new RoadEdge
            {
                segmentId = seg.road_segment_id,
                roadName = seg.name,
                fromNode = from,
                toNode = to,
                points = pts,
                speedLimitMps = speedMps,
                roadWidthM = ParseRoadWidthM(seg),
                lengthM = Mathf.Max(1f, len)
            };
            allEdges.Add(e);
            if (!string.IsNullOrEmpty(seg.road_segment_id) && !edgesById.ContainsKey(seg.road_segment_id))
                edgesById[seg.road_segment_id] = e;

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

        float ParseRoadWidthM(RoadSegmentJson seg)
        {
            string rType = (seg.road_type ?? string.Empty).ToLowerInvariant();
            float baseWidth;
            if (rType.Contains("primary") || rType.Contains("trunk")) baseWidth = 10.5f;
            else if (rType.Contains("secondary") || rType.Contains("tertiary")) baseWidth = 8.8f;
            else if (rType.Contains("residential") || rType.Contains("unclassified")) baseWidth = 7.4f;
            else if (rType.Contains("service")) baseWidth = 6.2f;
            else
            {
                switch (seg.road_category)
                {
                    case "main_road": baseWidth = 10.5f; break;
                    case "internal_road": baseWidth = 7.4f; break;
                    case "connecting_road": baseWidth = 6.2f; break;
                    default: baseWidth = 6.8f; break;
                }
            }

            if (seg.attributes != null && !string.IsNullOrEmpty(seg.attributes.width) && seg.attributes.width != "UNKNOWN")
            {
                string first = seg.attributes.width.Replace("m", "").Trim().Split(' ')[0];
                if (float.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && parsed >= 3.0f && parsed <= 30f)
                    return Mathf.Max(parsed, baseWidth);
            }
            return baseWidth;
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

        public RoadEdge GetEdgeBySegmentId(string segmentId)
        {
            if (string.IsNullOrEmpty(segmentId)) return null;
            return edgesById.TryGetValue(segmentId, out var edge) ? edge : null;
        }

        public RoadEdge GetEdgeBySegmentAndFrom(string segmentId, string fromNode)
        {
            if (string.IsNullOrEmpty(segmentId) || string.IsNullOrEmpty(fromNode)) return null;
            if (outgoing.TryGetValue(fromNode, out var list))
            {
                foreach (var e in list)
                {
                    if (e.segmentId == segmentId) return e;
                }
            }
            return null;
        }

        public bool IsDeadEndNode(string nodeId, string cameFromNodeId = null)
        {
            if (string.IsNullOrEmpty(nodeId) || !outgoing.TryGetValue(nodeId, out var list) || list.Count == 0)
                return true;
            if (string.IsNullOrEmpty(cameFromNodeId))
                return list.Count <= 1;
            foreach (var e in list)
            {
                if (e.toNode != cameFromNodeId)
                    return false;
            }
            return true;
        }

        public string GetRandomReachableNode(string excludeNode = null)
        {
            if (_nodeKeys == null || _nodeKeys.Length == 0) return null;
            for (int i = 0; i < 16; i++)
            {
                string cand = _nodeKeys[UnityEngine.Random.Range(0, _nodeKeys.Length)];
                if (cand != excludeNode && outgoing[cand].Count > 0)
                    return cand;
            }
            return _nodeKeys[0];
        }

        /// <summary>
        /// Deterministic shortest-distance path over the loaded campus-only drivable graph.
        /// Reuses preallocated buffers and precomputed edge lengths for zero-GC traversal.
        /// </summary>
        public List<RoadEdge> FindLocalPath(string startNode, string endNode, HashSet<string> avoidSegments = null)
        {
            if (string.IsNullOrEmpty(startNode) || string.IsNullOrEmpty(endNode) || startNode == endNode)
                return null;
            if (!outgoing.ContainsKey(startNode)) return null;

            _pfDist.Clear();
            _pfPrev.Clear();
            _pfVisited.Clear();
            _pfOpen.Clear();

            _pfOpen.Add(startNode);
            _pfDist[startNode] = 0f;

            while (_pfOpen.Count > 0)
            {
                int bestIdx = 0;
                float bestDist = _pfDist[_pfOpen[0]];
                for (int i = 1; i < _pfOpen.Count; i++)
                {
                    float d = _pfDist[_pfOpen[i]];
                    if (d < bestDist) { bestDist = d; bestIdx = i; }
                }

                string u = _pfOpen[bestIdx];
                _pfOpen.RemoveAt(bestIdx);
                if (!_pfVisited.Add(u)) continue;
                if (u == endNode) break;

                if (!outgoing.TryGetValue(u, out var edges)) continue;
                foreach (var e in edges)
                {
                    if (_pfVisited.Contains(e.toNode)) continue;
                    float penalty = (avoidSegments != null && avoidSegments.Contains(e.segmentId)) ? 4.5f : 1.0f;
                    float nd = bestDist + e.lengthM * penalty;
                    if (!_pfDist.TryGetValue(e.toNode, out float cur) || nd < cur)
                    {
                        _pfDist[e.toNode] = nd;
                        _pfPrev[e.toNode] = e;
                        if (!_pfOpen.Contains(e.toNode)) _pfOpen.Add(e.toNode);
                    }
                }
            }

            if (!_pfPrev.ContainsKey(endNode)) return null;
            var path = new List<RoadEdge>();
            string curr = endNode;
            int guard = 0;
            while (curr != startNode && _pfPrev.TryGetValue(curr, out var edge) && guard++ < 500)
            {
                path.Add(edge);
                curr = edge.fromNode;
            }
            path.Reverse();
            return path;
        }

        public RoadEdge GetUniqueRandomEdge(HashSet<string> avoidSegmentIds)
        {
            if (allEdges.Count == 0) return null;
            if (avoidSegmentIds == null || avoidSegmentIds.Count == 0) return GetRandomEdge();

            for (int i = 0; i < 24; i++)
            {
                var candidate = allEdges[UnityEngine.Random.Range(0, allEdges.Count)];
                if (!avoidSegmentIds.Contains(candidate.segmentId))
                    return candidate;
            }
            return GetRandomEdge();
        }
    }
}