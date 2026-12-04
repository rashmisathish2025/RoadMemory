"""Tests for GeoJSON and Unity JSON exports."""

import json
from pathlib import Path

import geopandas as gpd
from shapely.geometry import Polygon

from src.coordinate_converter import CoordinateConverter
from src.export_unity import export_all_unity_artifacts
from src.process_buildings import process_buildings
from src.process_roads import process_road_network
from src.road_graph import build_road_graph
from tests.test_road_graph import _sample_osmnx_graph


def test_geojson_and_json_exports(tmp_path: Path) -> None:
    conv = CoordinateConverter()
    raw_graph = _sample_osmnx_graph()
    roads_gdf, intersections_gdf = process_road_network(raw_graph, converter=conv)

    raw_buildings = gpd.GeoDataFrame(
        [
            {
                "id": 9001,
                "name": "Silver Jubilee Tower",
                "building": "university",
                "amenity": "",
                "geometry": Polygon(
                    [
                        (79.1560, 12.9700),
                        (79.1564, 12.9700),
                        (79.1564, 12.9704),
                        (79.1560, 12.9704),
                    ]
                ),
            }
        ],
        crs="EPSG:4326",
    )
    buildings_gdf = process_buildings(raw_buildings, converter=conv)
    road_graph = build_road_graph(roads_gdf, intersections_gdf, converter=conv)

    exported = export_all_unity_artifacts(
        roads_gdf=roads_gdf,
        intersections_gdf=intersections_gdf,
        buildings_gdf=buildings_gdf,
        road_graph=road_graph,
        converter=conv,
        output_dir=tmp_path,
    )

    for key, path in exported.items():
        assert path.exists(), f"Missing exported file: {key}"
        assert path.stat().st_size > 0, f"Empty exported file: {key}"

    # Verify GeoJSON files load cleanly with GeoPandas
    roads_loaded = gpd.read_file(exported["roads_geojson"])
    assert len(roads_loaded) == 3
    assert "road_segment_id" in roads_loaded.columns

    inter_loaded = gpd.read_file(exported["intersections_geojson"])
    assert len(inter_loaded) == 4
    assert "node_id" in inter_loaded.columns

    bldg_loaded = gpd.read_file(exported["buildings_geojson"])
    assert len(bldg_loaded) == 1
    assert "building_id" in bldg_loaded.columns

    # Verify Unity JSON structure
    with exported["road_network_json"].open("r", encoding="utf-8") as f:
        payload = json.load(f)

    assert "metadata" in payload
    assert "coordinate_system" in payload["metadata"]
    assert "nodes" in payload and len(payload["nodes"]) == 4
    assert "road_segments" in payload and len(payload["road_segments"]) == 3

    seg = payload["road_segments"][0]
    for required_key in (
        "road_segment_id",
        "start_node_id",
        "end_node_id",
        "length_m",
        "road_type",
        "waypoints",
        "future_fields",
    ):
        assert required_key in seg
    assert len(seg["waypoints"]) >= 2
    assert {"lat", "lon", "x_m", "y_m", "z_m"}.issubset(seg["waypoints"][0].keys())
