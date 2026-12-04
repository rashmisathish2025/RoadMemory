"""Tests for road network processing, unique IDs, and graph connectivity."""

import networkx as nx
from shapely.geometry import LineString

from src.process_roads import process_road_network
from src.road_graph import build_road_graph, validate_road_graph


def _sample_osmnx_graph() -> nx.MultiDiGraph:
    g = nx.MultiDiGraph()
    g.add_node(101, x=79.1559, y=12.9698)
    g.add_node(102, x=79.1569, y=12.9698)
    g.add_node(103, x=79.1569, y=12.9708)
    g.add_node(104, x=79.1579, y=12.9698)

    g.add_edge(
        101,
        102,
        key=0,
        osmid=1001,
        highway="tertiary",
        name="Main Campus Road",
        oneway=False,
        geometry=LineString([(79.1559, 12.9698), (79.1569, 12.9698)]),
    )
    g.add_edge(
        102,
        103,
        key=0,
        osmid=1002,
        highway="service",
        name="Academic Block Lane",
        oneway=False,
    )
    g.add_edge(
        102,
        104,
        key=0,
        osmid=1003,
        highway="footway",
        oneway=True,
    )
    return g


def test_unique_segment_ids_and_connectivity() -> None:
    raw = _sample_osmnx_graph()
    roads_gdf, intersections_gdf = process_road_network(raw)

    assert len(roads_gdf) == 3
    assert roads_gdf["road_segment_id"].is_unique
    assert intersections_gdf["node_id"].is_unique

    # Node 102 connects 3 segments, so it must be flagged as an intersection
    node_102 = intersections_gdf[intersections_gdf["node_id"] == "NODE_102"].iloc[0]
    assert bool(node_102["is_intersection"]) is True
    assert node_102["connected_segment_count"] == 3

    graph = build_road_graph(roads_gdf, intersections_gdf)
    stats = validate_road_graph(graph)
    assert stats["is_connected"] is True
    assert stats["node_count"] == 4
    assert stats["edge_count"] == 3
    assert stats["unique_segment_ids"] == 3
