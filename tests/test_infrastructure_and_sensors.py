"""Tests for real OSM infrastructure processing, exports, and preserved virtual sensor interfaces."""

import json
from pathlib import Path

import geopandas as gpd
from PIL import Image
from shapely.geometry import LineString, Point

from src.coordinate_converter import CoordinateConverter
from src.export_infrastructure import export_infrastructure_artifacts
from src.process_infrastructure import UNKNOWN, process_all_osm_infrastructure
from src.process_roads import process_road_network
from src.virtual_sensors import VirtualCamera, VirtualGPS, VirtualMPU6050


def test_osm_infrastructure_processing_and_exports(tmp_path: Path) -> None:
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
    roads_gdf, _ = process_road_network(g, converter=conv)

    raw_hw = gpd.GeoDataFrame(
        [
            {
                "element": "way",
                "id": 1001,
                "highway": "tertiary",
                "surface": "asphalt",
                "maxspeed": "30",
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
                "geometry": Point(79.1562, 12.9698),
            },
            # Intentional duplicate to verify deduplication
            {
                "element": "node",
                "id": 2001,
                "traffic_calming": "bump",
                "geometry": Point(79.1562, 12.9698),
            },
            {
                "element": "node",
                "id": 2002,
                "highway": "crossing",
                "crossing": "marked",
                "geometry": Point(79.1565, 12.9698),
            },
        ],
        crs="EPSG:4326",
    )
    empty_gdf = gpd.GeoDataFrame(geometry=[], crs="EPSG:4326")

    res = process_all_osm_infrastructure(
        roads_gdf=roads_gdf,
        raw_osm_highways=raw_hw,
        raw_traffic_infra=raw_traffic,
        raw_pedestrian_infra=empty_gdf,
        raw_other_infra=empty_gdf,
        raw_green_spaces=empty_gdf,
        raw_entrances=empty_gdf,
    )

    roads_enr = res["roads_enriched"]
    assert roads_enr.iloc[0]["surface"] == "asphalt"
    assert roads_enr.iloc[0]["maxspeed_osm"] == "30"
    assert roads_enr.iloc[0]["smoothness"] == UNKNOWN

    tc = res["layers"]["traffic_calming"]
    assert len(tc) == 1
    assert tc.iloc[0]["nearest_road_segment_id"] == roads_enr.iloc[0]["road_segment_id"]

    exported = export_infrastructure_artifacts(
        res,
        infra_dir=tmp_path / "infra",
        report_json_path=tmp_path / "osm_coverage_report.json",
        report_txt_path=tmp_path / "osm_coverage_report.txt",
    )
    assert exported["osm_coverage_report_json"].exists()
    assert exported["roads_enriched_geojson"].exists()
    assert exported["traffic_calming_csv"].exists()

    with exported["osm_coverage_report_json"].open("r", encoding="utf-8") as f:
        rep = json.load(f)
    assert rep["road_attribute_coverage"]["roads_with_surface"] == 1
    assert rep["specific_feature_counts"]["mapped_speed_breakers_traffic_calming"] == 1


def test_virtual_sensor_interfaces_preserved(tmp_path: Path) -> None:
    gps = VirtualGPS("VEH_TEST", seed=1)
    imu = VirtualMPU6050(seed=2)
    cam = VirtualCamera("VEH_TEST", output_dir=tmp_path)

    g_read = gps.read(
        timestamp="2026-12-02T10:00:00+00:00",
        latitude=12.9698,
        longitude=79.1559,
        unity_x_m=0.0,
        unity_z_m=0.0,
        speed_mps=6.5,
        heading_deg=90.0,
        road_segment_id="SEG_1_2_0",
    )
    i_read = imu.read(speed_mps=6.5)
    frame_path = cam.capture("2026-12-02T10:00:00+00:00", g_read, [])

    assert g_read.vehicle_id == "VEH_TEST"
    assert 8.0 < i_read.accel_z < 12.0
    assert frame_path.exists()
    with Image.open(frame_path) as img:
        assert img.size == (640, 480)
