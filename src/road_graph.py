"""Structured road graph construction and validation for RoadMemory."""

from __future__ import annotations

from typing import Any

import geopandas as gpd
import networkx as nx

from src.coordinate_converter import CoordinateConverter


def build_road_graph(
    roads_gdf: gpd.GeoDataFrame,
    intersections_gdf: gpd.GeoDataFrame,
    converter: CoordinateConverter | None = None,
) -> nx.MultiDiGraph:
    """Build a structured NetworkX MultiDiGraph with stable IDs and Unity/RoadMemory attributes."""
    if roads_gdf.empty or intersections_gdf.empty:
        raise ValueError("Cannot build road graph from empty roads or intersections.")

    conv = converter or CoordinateConverter()
    graph = nx.MultiDiGraph()
    graph.graph["crs"] = "EPSG:4326"
    graph.graph["unity_origin_lat"] = conv.origin_lat
    graph.graph["unity_origin_lon"] = conv.origin_lon
    graph.graph["unity_scale_m"] = conv.scale_meters_per_unit
    graph.graph["data_source"] = "openstreetmap"

    for _, row in intersections_gdf.iterrows():
        node_id = str(row["node_id"])
        graph.add_node(
            node_id,
            node_id=node_id,
            osm_node_id=str(row["osm_node_id"]),
            x=float(row["longitude"]),
            y=float(row["latitude"]),
            latitude=float(row["latitude"]),
            longitude=float(row["longitude"]),
            unity_x_m=float(row["unity_x_m"]),
            unity_y_m=float(row["unity_y_m"]),
            unity_z_m=float(row["unity_z_m"]),
            degree=int(row["degree"]),
            is_intersection=bool(row["is_intersection"]),
            connected_road_segment_ids=str(row["connected_road_segment_ids"]),
            data_source=str(row.get("data_source", "openstreetmap")),
        )

    seen_segment_ids: set[str] = set()
    for _, row in roads_gdf.iterrows():
        seg_id = str(row["road_segment_id"])
        if seg_id in seen_segment_ids:
            raise ValueError(f"Duplicate road_segment_id detected: {seg_id}")
        seen_segment_ids.add(seg_id)

        u = str(row["start_node_id"])
        v = str(row["end_node_id"])
        if u not in graph or v not in graph:
            raise ValueError(f"Edge {seg_id} references missing node(s): {u} -> {v}")

        graph.add_edge(
            u,
            v,
            key=int(row["edge_key"]),
            road_segment_id=seg_id,
            osm_id=str(row["osm_id"]),
            start_node_id=u,
            end_node_id=v,
            name=str(row["name"]),
            road_type=str(row["road_type"]),
            road_category=str(row["road_category"]),
            length_m=float(row["length_m"]),
            oneway=bool(row["oneway"]),
            direction=str(row["direction"]),
            lanes=str(row["lanes"]),
            maxspeed=str(row["maxspeed"]),
            data_source=str(row.get("data_source", "openstreetmap")),
            # Future RoadMemory compatibility placeholders (GraphSAGE / XGBoost / Routing)
            traversal_cost_m=float(row["length_m"]),
            hazard_count=0,
            risk_score=-1.0,
            geometry=row["geometry"],
        )

    return graph


def validate_road_graph(graph: nx.MultiDiGraph) -> dict[str, Any]:
    """Validate graph connectivity, unique segment IDs, and return summary metrics."""
    if graph.number_of_nodes() == 0 or graph.number_of_edges() == 0:
        raise ValueError("Road graph is empty.")

    segment_ids: list[str] = []
    missing_nodes = 0
    for u, v, _, data in graph.edges(keys=True, data=True):
        seg_id = data.get("road_segment_id")
        if not seg_id:
            raise ValueError(f"Edge ({u}, {v}) is missing road_segment_id.")
        segment_ids.append(str(seg_id))
        if u not in graph.nodes or v not in graph.nodes:
            missing_nodes += 1

    if len(segment_ids) != len(set(segment_ids)):
        raise ValueError("Road graph contains duplicate road_segment_id values.")

    if missing_nodes > 0:
        raise ValueError(f"Road graph has {missing_nodes} edges with missing endpoint nodes.")

    weak_components = nx.number_weakly_connected_components(graph)
    isolated_nodes = list(nx.isolates(graph))

    return {
        "node_count": graph.number_of_nodes(),
        "edge_count": graph.number_of_edges(),
        "unique_segment_ids": len(set(segment_ids)),
        "weakly_connected_components": weak_components,
        "isolated_node_count": len(isolated_nodes),
        "is_connected": weak_components == 1,
    }
