"""Central configuration for RoadMemory VIT Vellore 2D Digital Twin."""

from pathlib import Path

# Project directories
PROJECT_ROOT = Path(__file__).resolve().parent.parent
DATA_DIR = PROJECT_ROOT / "data"
OUTPUT_DIR = PROJECT_ROOT / "output"

# VIT Vellore reference coordinates (consistent local origin for Unity X/Z)
CAMPUS_ORIGIN_LAT = 12.9698
CAMPUS_ORIGIN_LON = 79.1559

# Extraction area: centered slightly east of the western main gate so both
# academic blocks and eastern hostels/PRP are included within the radius.
EXTRACTION_CENTER_LAT = 12.9710
EXTRACTION_CENTER_LON = 79.1590
EXTRACTION_RADIUS_M = 1350

# Projected CRS for Vellore, Tamil Nadu, India (WGS84 / UTM Zone 44N)
WGS84_EPSG = "EPSG:4326"
UTM_EPSG = "EPSG:32644"
UNITY_SCALE_METERS_PER_UNIT = 1.0

# Cached raw OSM files (prevents unnecessary repeated downloads)
RAW_GRAPH_PATH = DATA_DIR / "vit_raw_graph.graphml"
RAW_BUILDINGS_PATH = DATA_DIR / "vit_raw_buildings.geojson"
RAW_GREEN_SPACES_PATH = DATA_DIR / "vit_raw_green_spaces.geojson"
RAW_OPEN_AREAS_PATH = DATA_DIR / "vit_raw_open_areas.geojson"
RAW_ENTRANCES_PATH = DATA_DIR / "vit_raw_entrances.geojson"
RAW_CAMPUS_BOUNDARY_PATH = DATA_DIR / "vit_raw_campus_boundary.geojson"

# Final output files
INTERACTIVE_MAP_PATH = OUTPUT_DIR / "vit_campus_2d.html"
ROADS_GEOJSON_PATH = OUTPUT_DIR / "vit_roads.geojson"
INTERSECTIONS_GEOJSON_PATH = OUTPUT_DIR / "vit_intersections.geojson"
BUILDINGS_GEOJSON_PATH = OUTPUT_DIR / "vit_buildings.geojson"
CAMPUS_GRAPHML_PATH = OUTPUT_DIR / "vit_campus.graphml"
ROAD_NETWORK_JSON_PATH = OUTPUT_DIR / "vit_road_network.json"

# Phase 2: Real OpenStreetMap Infrastructure cache & exports
RAW_OSM_HIGHWAYS_PATH = DATA_DIR / "vit_raw_osm_highways.geojson"
RAW_TRAFFIC_INFRA_PATH = DATA_DIR / "vit_raw_traffic_infra.geojson"
RAW_PEDESTRIAN_INFRA_PATH = DATA_DIR / "vit_raw_pedestrian_infra.geojson"
RAW_OTHER_INFRA_PATH = DATA_DIR / "vit_raw_other_infra.geojson"

INFRA_OUTPUT_DIR = OUTPUT_DIR / "infrastructure"
OSM_COVERAGE_REPORT_JSON_PATH = OUTPUT_DIR / "osm_coverage_report.json"
OSM_COVERAGE_REPORT_TXT_PATH = OUTPUT_DIR / "osm_coverage_report.txt"
CAMERA_FRAMES_DIR = OUTPUT_DIR / "camera_frames"

# Master Unity-ready dataset outputs
ROAD_MASTER_JSON_PATH = OUTPUT_DIR / "road_master.json"
CAMPUS_MASTER_METADATA_JSON_PATH = OUTPUT_DIR / "campus_master_metadata.json"
DATA_DICTIONARY_MD_PATH = OUTPUT_DIR / "data_dictionary.md"
