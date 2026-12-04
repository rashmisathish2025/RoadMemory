"""Export real OpenStreetMap infrastructure GeoJSON/CSV files and coverage report."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

import geopandas as gpd

from src.config import (
    INFRA_OUTPUT_DIR,
    OSM_COVERAGE_REPORT_JSON_PATH,
    OSM_COVERAGE_REPORT_TXT_PATH,
)


def _write_gdf_geojson_and_csv(
    gdf: gpd.GeoDataFrame, base_dir: Path, stem: str
) -> tuple[Path, Path]:
    """Write both GeoJSON and CSV atomically for an infrastructure layer."""
    base_dir.mkdir(parents=True, exist_ok=True)
    geo_path = base_dir / f"{stem}.geojson"
    csv_path = base_dir / f"{stem}.csv"

    tmp_geo = geo_path.with_suffix(".tmp.geojson")
    if tmp_geo.exists():
        tmp_geo.unlink()

    if gdf.empty:
        empty_gdf = gpd.GeoDataFrame(
            columns=[c for c in gdf.columns], geometry="geometry", crs="EPSG:4326"
        )
        empty_gdf.to_file(tmp_geo, driver="GeoJSON")
    else:
        gdf.to_file(tmp_geo, driver="GeoJSON")
    tmp_geo.replace(geo_path)

    tmp_csv = csv_path.with_suffix(".tmp.csv")
    if tmp_csv.exists():
        tmp_csv.unlink()
    df = gdf.copy()
    if "geometry" in df.columns:
        df["geometry_wkt"] = df.geometry.apply(lambda g: g.wkt if g is not None else "")
        df = df.drop(columns=["geometry"])
    df.to_csv(tmp_csv, index=False, encoding="utf-8")
    tmp_csv.replace(csv_path)

    return geo_path, csv_path


def export_infrastructure_artifacts(
    infra_result: dict[str, Any],
    infra_dir: Path = INFRA_OUTPUT_DIR,
    report_json_path: Path = OSM_COVERAGE_REPORT_JSON_PATH,
    report_txt_path: Path = OSM_COVERAGE_REPORT_TXT_PATH,
) -> dict[str, Path]:
    """Export all real OSM infrastructure GeoJSON/CSV files and the coverage report."""
    exported: dict[str, Path] = {}

    roads_geo, roads_csv = _write_gdf_geojson_and_csv(
        infra_result["roads_enriched"], infra_dir, "roads_enriched"
    )
    exported["roads_enriched_geojson"] = roads_geo
    exported["roads_enriched_csv"] = roads_csv

    for category, gdf in infra_result["layers"].items():
        geo_p, csv_p = _write_gdf_geojson_and_csv(gdf, infra_dir, category)
        exported[f"{category}_geojson"] = geo_p
        exported[f"{category}_csv"] = csv_p

    report = infra_result["coverage_report"]
    report_json_path.parent.mkdir(parents=True, exist_ok=True)
    tmp_json = report_json_path.with_suffix(".tmp.json")
    with tmp_json.open("w", encoding="utf-8") as f:
        json.dump(report, f, indent=2, ensure_ascii=False)
    tmp_json.replace(report_json_path)
    exported["osm_coverage_report_json"] = report_json_path

    lines = [
        "RoadMemory — VIT Vellore OpenStreetMap Infrastructure Coverage Report",
        "=" * 70,
        f"Data Source: {report['data_source']}",
        "",
        "Road Attribute Coverage:",
    ]
    for k, v in report["road_attribute_coverage"].items():
        lines.append(f"  - {k}: {v}")
    lines.append("")
    lines.append("Infrastructure Category Counts:")
    for k, v in report["infrastructure_category_counts"].items():
        lines.append(f"  - {k}: {v}")
    lines.append("")
    lines.append("Specific Feature Counts:")
    for k, v in report["specific_feature_counts"].items():
        lines.append(f"  - {k}: {v}")
    lines.append("")
    lines.append("Missing / Incomplete OSM Data:")
    for gap in report["missing_and_incomplete_osm_data"]:
        lines.append(f"  - {gap}")

    tmp_txt = report_txt_path.with_suffix(".tmp.txt")
    tmp_txt.write_text("\n".join(lines) + "\n", encoding="utf-8")
    tmp_txt.replace(report_txt_path)
    exported["osm_coverage_report_txt"] = report_txt_path

    return exported
