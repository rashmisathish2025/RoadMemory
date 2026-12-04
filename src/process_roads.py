"""Process OpenStreetMap road network into structured road segments and intersections."""

from __future__ import annotations

import math
from typing import Any

import geopandas as gpd
import networkx as nx
from shapely.geometry import LineString, Point

from src.coordinate_converter import CoordinateConverter

MAIN_ROAD_TYPES = {"motorway", "trunk", "primary", "secondary", "tertiary", "primary_link", "secondary_link", "tertiary_link"}
INTERNAL_ROAD_TYPES = {"unclassified", "residential", "service", "living_street", "road"}
CONNECTING_ROAD_TYPES = {"track", "turning_circle", "turning_loop"}
PEDESTRIAN_TYPES = {"footway", "path", "pedestrian", "steps", "cycleway", "corridor"}


def _normalize_tag(value: Any, default: str = "") -> str:
    """Convert OSM tag values (possibly lists or NaN) into clean strings."""
    if value is None:
        return default
    if isinstance(value, float) and math.isnan(value):
        return default
    if isinstance(value, (list, tuple, set)):
        return ", ".join(str(v) for v in value)
    return str(value).strip()


def classify_road_category(highway_tag: str) -> str:
    """Classify an OSM highway tag into a RoadMemory road category."""
    primary_type = highway_tag.split(",")[0].strip().lower()
    if primary_type in MAIN_ROAD_TYPES:
        return "main_road"
    if primary_type in PEDESTRIAN_TYPES:
        return "pedestrian_path"
    if primary_type in CONNECTING_ROAD_TYPES:
        return "connecting_road"
    if primary_type in INTERNAL_ROAD_TYPES:
        return "internal_road"
    return "internal_road"


def _parse_oneway(value: Any) -> bool:
    """Parse OSM oneway attribute into a boolean."""
    if isinstance(value, bool):
        return value
    text = _normalize_tag(value).lower()
    return text in {"yes", "true", "1", "-1"}


def make_node_id(osm_node_id: Any) -> str:
    """Create a stable, deterministic node ID from an OSM node ID."""
    return f"NODE_{osm_node_id}"


def make_segment_id(u: Any, v: Any, key: Any) -> str:
    """Create a stable, deterministic road segment ID from graph edge keys."""
    return f"SEG_{u}_{v}_{key}"


def process_road_network(
    raw_graph: nx.MultiDiGraph,
    converter: CoordinateConverter | None = None,
) -> tuple[gpd.GeoDataFrame, gpd.GeoDataFrame]:
    """Extract structured road segments and intersections from an OSMnx MultiDiGraph.

    Returns:
        (roads_gdf, intersections_gdf) in WGS84 (EPSG:4326) with Unity local coordinates included.
    """
    if raw_graph is None or raw_graph.number_of_nodes() == 0 or raw_graph.number_of_edges() == 0:
        raise ValueError("Cannot process an empty road network graph.")

    conv = converter or CoordinateConverter()
    road_records: list[dict[str, Any]] = []
    node_connected_segments: dict[Any, list[str]] = {n: [] for n in raw_graph.nodes()}

    for u, v, key, data in raw_graph.edges(keys=True, data=True):
        u_data = raw_graph.nodes[u]
        v_data = raw_graph.nodes[v]

        u_lon, u_lat = float(u_data["x"]), float(u_data["y"])
        v_lon, v_lat = float(v_data["x"]), float(v_data["y"])

        geom = data.get("geometry")
        if geom is None or not isinstance(geom, LineString):
            geom = LineString([(u_lon, u_lat), (v_lon, v_lat)])

        segment_id = make_segment_id(u, v, key)
        start_node_id = make_node_id(u)
        end_node_id = make_node_id(v)

        node_connected_segments[u].append(segment_id)
        if v != u:
            node_connected_segments[v].append(segment_id)

        highway_tag = _normalize_tag(data.get("highway"), default="unclassified")
        road_category = classify_road_category(highway_tag)
        name = _normalize_tag(data.get("name"), default="")
        oneway = _parse_oneway(data.get("oneway", False))
        lanes = _normalize_tag(data.get("lanes"), default="")
        maxspeed = _normalize_tag(data.get("maxspeed"), default="")

        length_m = data.get("length")
        if length_m is None or (isinstance(length_m, float) and math.isnan(length_m)):
            # Compute length in local Unity metre space
            waypoints = conv.linestring_to_unity_waypoints(geom)
            length_m = sum(
                math.hypot(
                    waypoints[i + 1]["x_m"] - waypoints[i]["x_m"],
                    waypoints[i + 1]["z_m"] - waypoints[i]["z_m"],
                )
                for i in range(len(waypoints) - 1)
            )
        length_m = round(float(length_m), 3)

        road_records.append(
            {
                "road_segment_id": segment_id,
                "osm_id": _normalize_tag(data.get("osmid"), default=""),
                "start_node_id": start_node_id,
                "end_node_id": end_node_id,
                "start_osm_node": str(u),
                "end_osm_node": str(v),
                "edge_key": int(key),
                "name": name,
                "road_type": highway_tag,
                "road_category": road_category,
                "length_m": length_m,
                "oneway": oneway,
                "direction": "oneway" if oneway else "bidirectional",
                "lanes": lanes,
                "maxspeed": maxspeed,
                "data_source": "openstreetmap",
                "geometry": geom,
            }
        )

    roads_gdf = gpd.GeoDataFrame(road_records, geometry="geometry", crs="EPSG:4326")

    intersection_records: list[dict[str, Any]] = []
    for node_osm_id, data in raw_graph.nodes(data=True):
        lon = float(data["x"])
        lat = float(data["y"])
        x_m, z_m = conv.latlon_to_unity_xz(lat, lon)
        connected_ids = sorted(set(node_connected_segments.get(node_osm_id, [])))

        intersection_records.append(
            {
                "node_id": make_node_id(node_osm_id),
                "osm_node_id": str(node_osm_id),
                "latitude": round(lat, 7),
                "longitude": round(lon, 7),
                "unity_x_m": x_m,
                "unity_y_m": 0.0,
                "unity_z_m": z_m,
                "degree": len(connected_ids),
                "is_intersection": len(connected_ids) >= 3,
                "connected_road_segment_ids": ", ".join(connected_ids),
                "connected_segment_count": len(connected_ids),
                "data_source": "openstreetmap",
                "geometry": Point(lon, lat),
            }
        )

    intersections_gdf = gpd.GeoDataFrame(
        intersection_records, geometry="geometry", crs="EPSG:4326"
    )
    return roads_gdf, intersections_gdf
