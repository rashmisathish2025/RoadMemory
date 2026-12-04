"""Tests for RoadMemory master Unity dataset export and validation."""

import json
from pathlib import Path

import geopandas as gpd
from shapely.geometry import LineString, Point, Polygon

from src.coordinate_converter import CoordinateConverter
from src.export_master import export_master_dataset
from src.process_buildings import process_buildings
from src.process_infrastructure import UNKNOWN, process_all_osm_infrastructure
from src.process_roads import process_road_network


def test_master_dataset_export_and_validation(tmp_path: Path) -> None:
    import networkx as nx

    g = nx.MultiDiGraph()
    g.add_node(1, x=79.1559, y=12.9698)
    g.add_node(2, x=79.1569, y=12.9698)
    g.add_edge(
        1,
        2,
        key=0,
        osmid=1001,
        highway="tertiary",
        name="Main Campus Road",
        oneway=False,
        geometry=LineString([(79.1559, 12.9698), (79.1569, 12.9698)]),
    )

    conv = CoordinateConverter()
    roads_gdf, intersections_gdf = process_road_network(g, converter=conv)
    raw_buildings = gpd.GeoDataFrame(
        [
            {
                "id": 9001,
                "name": "Main Building",
                "building": "university",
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
    buildings_gdf = process_buildings(raw_buildings, converter=conv, registry_path=None)

    raw_hw = gpd.GeoDataFrame(
        [
            {
                "element": "way",
                "id": 1001,
                "highway": "tertiary",
                "surface": "asphalt",
                "maxspeed": "20",
                "geometry": LineString([(79.1559, 12.9698), (79.1569, 12.9698)]),
            }
        ],
        crs="EPSG:4326",
    )
    raw_traffic = gpd.GeoDataFrame(
        [
            {
                "element": "node",
                "id": 2001,
                "traffic_calming": "bump",
                "geometry": Point(79.1563, 12.9698),
            }
        ],
        crs="EPSG:4326",
    )
    empty_gdf = gpd.GeoDataFrame(geometry=[], crs="EPSG:4326")

    infra = process_all_osm_infrastructure(
        roads_gdf=roads_gdf,
        raw_osm_highways=raw_hw,
        raw_traffic_infra=raw_traffic,
        raw_pedestrian_infra=empty_gdf,
        raw_other_infra=empty_gdf,
        raw_green_spaces=empty_gdf,
        raw_entrances=empty_gdf,
    )

    res = export_master_dataset(
        roads_enriched=infra["roads_enriched"],
        intersections_gdf=intersections_gdf,
        buildings_gdf=buildings_gdf,
        infra_layers=infra["layers"],
        coverage_report=infra["coverage_report"],
        converter=conv,
        output_dir=tmp_path,
        building_registry_path=None,
    )

    assert res["validation"]["status"] == "PASSED"
    assert res["validation"]["max_coordinate_roundtrip_error_deg"] < 1e-4

    paths = res["paths"]
    assert paths["road_master_json"].exists()
    assert paths["campus_master_metadata_json"].exists()
    assert paths["data_dictionary_md"].exists()

    with paths["road_master_json"].open("r", encoding="utf-8") as f:
        rm = json.load(f)
    seg = rm["road_segments"][0]
    assert seg["attributes"]["surface"] == "asphalt"
    assert seg["attributes"]["maxspeed_display"] == "20 km/h"
    assert seg["attributes"]["smoothness"] == UNKNOWN
    assert seg["linked_infrastructure_count"] == 1
    assert "future_modules" in seg
    assert "yolo_detections" in seg["future_modules"]
