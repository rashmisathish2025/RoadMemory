"""Export Unity-compatible road network, intersections, buildings, and GraphML files."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

import geopandas as gpd
import networkx as nx
import osmnx as ox

from src.config import (
    BUILDINGS_GEOJSON_PATH,
    CAMPUS_GRAPHML_PATH,
    INTERSECTIONS_GEOJSON_PATH,
    OUTPUT_DIR,
    ROAD_NETWORK_JSON_PATH,
    ROADS_GEOJSON_PATH,
)
from src.coordinate_converter import CoordinateConverter


def _write_geojson_atomic(gdf: gpd.GeoDataFrame, path: Path) -> None:
    """Write a non-empty GeoDataFrame to GeoJSON atomically."""
    if gdf is None or gdf.empty:
        raise ValueError(f"Refusing to export empty GeoDataFrame to {path.name}.")
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_suffix(".tmp.geojson")
    if tmp.exists():
        tmp.unlink()
    gdf.to_file(tmp, driver="GeoJSON")
    tmp.replace(path)


def _write_graphml_atomic(graph: nx.MultiDiGraph, path: Path) -> None:
    """Write the structured road graph to GraphML atomically."""
    if graph is None or graph.number_of_nodes() == 0 or graph.number_of_edges() == 0:
        raise ValueError(f"Refusing to export empty road graph to {path.name}.")
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_suffix(".tmp.graphml")
    if tmp.exists():
        tmp.unlink()
    ox.save_graphml(graph, filepath=tmp)
    tmp.replace(path)


def _write_json_atomic(payload: dict[str, Any], path: Path) -> None:
    """Write JSON payload atomically."""
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_suffix(".tmp.json")
    if tmp.exists():
        tmp.unlink()
    with tmp.open("w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2, ensure_ascii=False)
    tmp.replace(path)


def build_unity_road_network_payload(
    roads_gdf: gpd.GeoDataFrame,
    intersections_gdf: gpd.GeoDataFrame,
    buildings_gdf: gpd.GeoDataFrame,
    converter: CoordinateConverter | None = None,
) -> dict[str, Any]:
    """Build the structured JSON dictionary for Unity 3D and future RoadMemory AI/simulation modules."""
    conv = converter or CoordinateConverter()

    nodes_list: list[dict[str, Any]] = []
    for _, row in intersections_gdf.iterrows():
        connected_raw = str(row["connected_road_segment_ids"]).strip()
        connected_ids = [s.strip() for s in connected_raw.split(",") if s.strip()] if connected_raw else []
        nodes_list.append(
            {
                "node_id": str(row["node_id"]),
                "osm_node_id": str(row["osm_node_id"]),
                "lat": float(row["latitude"]),
                "lon": float(row["longitude"]),
                "unity_x_m": float(row["unity_x_m"]),
                "unity_y_m": float(row["unity_y_m"]),
                "unity_z_m": float(row["unity_z_m"]),
                "degree": int(row["degree"]),
                "is_intersection": bool(row["is_intersection"]),
                "connected_road_segment_ids": connected_ids,
                "data_source": str(row.get("data_source", "openstreetmap")),
            }
        )

    segments_list: list[dict[str, Any]] = []
    for _, row in roads_gdf.iterrows():
        waypoints = conv.linestring_to_unity_waypoints(row["geometry"])
        segments_list.append(
            {
                "road_segment_id": str(row["road_segment_id"]),
                "osm_id": str(row["osm_id"]),
                "start_node_id": str(row["start_node_id"]),
                "end_node_id": str(row["end_node_id"]),
                "name": str(row["name"]),
                "road_type": str(row["road_type"]),
                "road_category": str(row["road_category"]),
                "length_m": float(row["length_m"]),
                "oneway": bool(row["oneway"]),
                "direction": str(row["direction"]),
                "lanes": str(row["lanes"]),
                "maxspeed": str(row["maxspeed"]),
                "data_source": str(row.get("data_source", "openstreetmap")),
                "waypoints": waypoints,
                "future_fields": {
                    "traversal_cost_m": float(row["length_m"]),
                    "hazard_count": 0,
                    "risk_score": None,
                },
            }
        )

    return {
        "metadata": {
            "project": "RoadMemory — VIT Vellore 2D Digital Twin (Phase 1)",
            "campus": "Vellore Institute of Technology (VIT), Vellore, Tamil Nadu, India",
            "data_source": "OpenStreetMap via OSMnx",
            "coordinate_system": conv.get_metadata(),
            "counts": {
                "road_segments": len(segments_list),
                "nodes": len(nodes_list),
                "intersections": sum(1 for n in nodes_list if n["is_intersection"]),
                "buildings": len(buildings_gdf),
            },
            "future_compatibility": [
                "virtual_vehicles_along_waypoints",
                "virtual_cameras_and_simulated_gps_mpu6050",
                "potholes_and_yolo_hazard_detections",
                "xgboost_and_graphsage_risk_prediction",
                "risk_weighted_routing",
            ],
        },
        "nodes": nodes_list,
        "road_segments": segments_list,
    }


def export_all_unity_artifacts(
    roads_gdf: gpd.GeoDataFrame,
    intersections_gdf: gpd.GeoDataFrame,
    buildings_gdf: gpd.GeoDataFrame,
    road_graph: nx.MultiDiGraph,
    converter: CoordinateConverter | None = None,
    output_dir: Path = OUTPUT_DIR,
) -> dict[str, Path]:
    """Export all GeoJSON, GraphML, and Unity JSON files to the output directory."""
    output_dir.mkdir(parents=True, exist_ok=True)
    conv = converter or CoordinateConverter()

    roads_path = output_dir / ROADS_GEOJSON_PATH.name
    intersections_path = output_dir / INTERSECTIONS_GEOJSON_PATH.name
    buildings_path = output_dir / BUILDINGS_GEOJSON_PATH.name
    graphml_path = output_dir / CAMPUS_GRAPHML_PATH.name
    json_path = output_dir / ROAD_NETWORK_JSON_PATH.name

    _write_geojson_atomic(roads_gdf, roads_path)
    _write_geojson_atomic(intersections_gdf, intersections_path)
    _write_geojson_atomic(buildings_gdf, buildings_path)
    _write_graphml_atomic(road_graph, graphml_path)

    payload = build_unity_road_network_payload(
        roads_gdf=roads_gdf,
        intersections_gdf=intersections_gdf,
        buildings_gdf=buildings_gdf,
        converter=conv,
    )
    _write_json_atomic(payload, json_path)

    return {
        "roads_geojson": roads_path,
        "intersections_geojson": intersections_path,
        "buildings_geojson": buildings_path,
        "campus_graphml": graphml_path,
        "road_network_json": json_path,
    }
