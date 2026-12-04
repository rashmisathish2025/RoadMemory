"""Main entry point for RoadMemory — VIT Vellore 2D Digital Twin (Phase 1)."""

from __future__ import annotations

import argparse
import logging
import sys

from src.config import INTERACTIVE_MAP_PATH
from src.coordinate_converter import CoordinateConverter
from src.download_map import (
    DataDownloadError,
    download_vit_campus_data,
    download_vit_infrastructure_data,
)
from src.export_infrastructure import export_infrastructure_artifacts
from src.export_master import export_master_dataset
from src.export_unity import export_all_unity_artifacts
from src.map_visualizer import create_interactive_map
from src.process_buildings import (
    BUILDING_REGISTRY_PATH,
    export_building_registry,
    process_buildings,
    process_entrances,
    process_polygon_features,
)
from src.process_infrastructure import process_all_osm_infrastructure
from src.process_roads import process_road_network
from src.process_subways import SUBWAYS_OUTPUT_DIR, process_and_export_subways
from src.road_graph import build_road_graph, validate_road_graph

logging.basicConfig(
    level=logging.INFO,
    format="[%(levelname)s] %(message)s",
)
logger = logging.getLogger("roadmemory")


def _print_completeness_report(
    roads_gdf,
    intersections_gdf,
    buildings_gdf,
    green_spaces_gdf,
    open_areas_gdf,
    entrances_gdf,
    graph_stats,
) -> None:
    """Print an honest completeness and data quality report for the extracted OSM data."""
    unnamed_roads = int((roads_gdf["name"] == "").sum())
    verified_buildings = int((buildings_gdf["identification_status"] == "verified").sum())
    unidentified_buildings = int((buildings_gdf["identification_status"] == "unidentified").sum())
    intersection_count = int(intersections_gdf["is_intersection"].sum())

    print("\n" + "=" * 68)
    print("RoadMemory — VIT Vellore 2D Digital Twin Extraction Summary")
    print("=" * 68)
    print(f"Road segments extracted      : {len(roads_gdf)}")
    for cat, count in roads_gdf["road_category"].value_counts().items():
        print(f"  - {cat:<24}: {count}")
    print(f"Graph nodes (total)          : {graph_stats['node_count']}")
    print(f"Intersections (3+ segments)  : {intersection_count}")
    print(f"Connected components         : {graph_stats['weakly_connected_components']}")
    print(f"Building footprints          : {len(buildings_gdf)}")
    for cat, count in buildings_gdf["building_category"].value_counts().items():
        print(f"  - {cat:<24}: {count}")
    print(f"Green spaces mapped          : {len(green_spaces_gdf)}")
    print(f"Open areas / parking mapped  : {len(open_areas_gdf)}")
    print(f"Gates / entrances mapped     : {len(entrances_gdf)}")

    print("\nData Completeness & OSM Limitations:")
    print(
        f"  - Unnamed road segments    : {unnamed_roads}/{len(roads_gdf)} "
        f"({(100.0 * unnamed_roads / max(len(roads_gdf), 1)):.1f}%)"
    )
    print(
        f"  - Verified buildings       : {verified_buildings}/{len(buildings_gdf)} "
        f"({(100.0 * verified_buildings / max(len(buildings_gdf), 1)):.1f}%)"
    )
    print(
        f"  - Unidentified buildings   : {unidentified_buildings}/{len(buildings_gdf)} "
        f"({(100.0 * unidentified_buildings / max(len(buildings_gdf), 1)):.1f}%)"
    )
    if len(entrances_gdf) == 0:
        print("  - Campus entrances         : None mapped with barrier=gate/entrance in OSM.")
    if not graph_stats["is_connected"]:
        print(
            f"  - Graph connectivity       : {graph_stats['weakly_connected_components']} "
            "weakly connected components (some footpaths/side roads may be disconnected in OSM)."
        )
    print("=" * 68 + "\n")


def run_pipeline(force_refresh: bool = False) -> int:
    """Execute download, processing, graph validation, visualization, and Unity exports."""
    try:
        raw = download_vit_campus_data(force_refresh=force_refresh)
    except DataDownloadError as exc:
        logger.error("Data download failed: %s", exc)
        return 1

    converter = CoordinateConverter()

    roads_gdf, intersections_gdf = process_road_network(raw["graph"], converter=converter)
    buildings_gdf = process_buildings(raw["buildings"], converter=converter)
    registry_path = export_building_registry(buildings_gdf, BUILDING_REGISTRY_PATH)
    green_spaces_gdf = process_polygon_features(raw["green_spaces"], "green_space")
    open_areas_gdf = process_polygon_features(raw["open_areas"], "open_area")
    entrances_gdf = process_entrances(raw["entrances"])

    road_graph = build_road_graph(roads_gdf, intersections_gdf, converter=converter)
    graph_stats = validate_road_graph(road_graph)

    # Phase 2: Real OpenStreetMap road attributes & campus infrastructure
    try:
        raw_infra = download_vit_infrastructure_data(force_refresh=force_refresh)
    except DataDownloadError as exc:
        logger.error("Infrastructure download failed: %s", exc)
        return 1

    infra_result = process_all_osm_infrastructure(
        roads_gdf=roads_gdf,
        raw_osm_highways=raw_infra["osm_highways"],
        raw_traffic_infra=raw_infra["traffic_infra"],
        raw_pedestrian_infra=raw_infra["pedestrian_infra"],
        raw_other_infra=raw_infra["other_infra"],
        raw_green_spaces=raw["green_spaces"],
        raw_entrances=raw["entrances"],
    )
    roads_enriched = infra_result["roads_enriched"]
    infra_layers = infra_result["layers"]
    coverage = infra_result["coverage_report"]

    subway_reg = process_and_export_subways()
    import geopandas as _gpd
    subway_layers = {
        "underground_passages": _gpd.read_file(SUBWAYS_OUTPUT_DIR / "underground_passages.geojson"),
        "covered_walkways": _gpd.read_file(SUBWAYS_OUTPUT_DIR / "covered_walkways.geojson"),
        "subway_entrances_exits": _gpd.read_file(SUBWAYS_OUTPUT_DIR / "subway_entrances_exits.geojson"),
        "staircases_ramps": _gpd.read_file(SUBWAYS_OUTPUT_DIR / "staircases_ramps.geojson"),
        "railway_line": _gpd.read_file(SUBWAYS_OUTPUT_DIR / "railway_line.geojson"),
    }

    map_path = create_interactive_map(
        roads_gdf=roads_enriched,
        intersections_gdf=intersections_gdf,
        buildings_gdf=buildings_gdf,
        green_spaces_gdf=green_spaces_gdf,
        open_areas_gdf=open_areas_gdf,
        entrances_gdf=entrances_gdf,
        infra_layers=infra_layers,
        subway_layers=subway_layers,
        output_path=INTERACTIVE_MAP_PATH,
    )

    exported = export_all_unity_artifacts(
        roads_gdf=roads_gdf,
        intersections_gdf=intersections_gdf,
        buildings_gdf=buildings_gdf,
        road_graph=road_graph,
        converter=converter,
    )
    exported_infra = export_infrastructure_artifacts(infra_result)
    master_result = export_master_dataset(
        roads_enriched=roads_enriched,
        intersections_gdf=intersections_gdf,
        buildings_gdf=buildings_gdf,
        infra_layers=infra_layers,
        coverage_report=coverage,
        converter=converter,
    )

    _print_completeness_report(
        roads_gdf=roads_gdf,
        intersections_gdf=intersections_gdf,
        buildings_gdf=buildings_gdf,
        green_spaces_gdf=green_spaces_gdf,
        open_areas_gdf=open_areas_gdf,
        entrances_gdf=entrances_gdf,
        graph_stats=graph_stats,
    )

    print("Real OpenStreetMap Infrastructure Summary:")
    for k, v in coverage["infrastructure_category_counts"].items():
        print(f"  - {k:<28}: {v}")
    print("Road Attribute Coverage:")
    for k, v in coverage["road_attribute_coverage"].items():
        print(f"  - {k:<28}: {v}")
    print("Specific Mapped Features:")
    for k, v in coverage["specific_feature_counts"].items():
        print(f"  - {k:<34}: {v}")
    print()

    print("Generated outputs:")
    print(f"  - Building registry        : {registry_path}")
    print(f"  - Interactive 2D map       : {map_path}")
    for key, path in exported.items():
        print(f"  - {key:<24}: {path}")
    for key, path in exported_infra.items():
        print(f"  - {key:<28}: {path}")
    for key, path in master_result["paths"].items():
        print(f"  - {key:<28}: {path}")
    print(f"\nMaster Dataset Validation: {master_result['validation']['status']}")
    return 0


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="RoadMemory — VIT Vellore 2D Digital Twin (Phase 1)"
    )
    parser.add_argument(
        "--refresh",
        action="store_true",
        help="Force re-download from OpenStreetMap instead of using cached files in data/.",
    )
    return parser.parse_args(argv)


if __name__ == "__main__":
    args = parse_args()
    sys.exit(run_pipeline(force_refresh=args.refresh))
