using System;
using UnityEngine;

namespace RoadMemory.Data
{
    [Serializable]
    public class SubwayPassageJson
    {
        public string feature_id;
        public string osm_id;
        public string name;
        public string classification;
        public bool crosses_railway;
        public float length_m;
        public float width_m;
        public float depth_m;
        public WaypointData[] waypoints;
    }

    [Serializable]
    public class SubwayStepsJson
    {
        public string feature_id;
        public string osm_id;
        public string name;
        public string layer;
        public bool covered;
        public float length_m;
        public WaypointData[] waypoints;
    }

    [Serializable]
    public class CoveredWalkwayJson
    {
        public string feature_id;
        public string osm_id;
        public string name;
        public float length_m;
        public WaypointData[] waypoints;
    }

    [Serializable]
    public class RailwayTrackJson
    {
        public string osm_id;
        public string name;
        public WaypointData[] waypoints;
    }

    [Serializable]
    public class SubwaysRoot
    {
        public SubwayPassageJson[] underground_passages;
        public SubwayStepsJson[] staircases_ramps;
        public CoveredWalkwayJson[] covered_walkways;
        public RailwayTrackJson[] railway_tracks;
    }
}
