"""Build, validate, and export RoadMemory's master Unity-ready VIT campus dataset."""

from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any

import geopandas as gpd
import pandas as pd

from src.config import (
    CAMPUS_MASTER_METADATA_JSON_PATH,
    DATA_DICTIONARY_MD_PATH,
    OUTPUT_DIR,
    ROAD_MASTER_JSON_PATH,
)
from src.coordinate_converter import CoordinateConverter
from src.process_buildings import BUILDING_REGISTRY_PATH
from src.process_infrastructure import UNKNOWN


def _clean_str(value: Any, default: str = UNKNOWN) -> str:
    if value is None:
        return default
    if isinstance(value, float) and math.isnan(value):
        return default
    text = str(value).strip()
    return text if text and text.lower() not in {"nan", "none", "null"} else default


def _write_json_atomic(payload: dict[str, Any], path: Path) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_suffix(".tmp.json")
    if tmp.exists():
        tmp.unlink()
    with tmp.open("w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2, ensure_ascii=False)
    tmp.replace(path)


def _write_text_atomic(content: str, path: Path) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_suffix(".tmp.md")
    if tmp.exists():
        tmp.unlink()
    tmp.write_text(content, encoding="utf-8")
    tmp.replace(path)


def build_road_master_payload(
    roads_enriched: gpd.GeoDataFrame,
    intersections_gdf: gpd.GeoDataFrame,
    infra_layers: dict[str, gpd.GeoDataFrame],
    converter: CoordinateConverter | None = None,
) -> dict[str, Any]:
    """Consolidate road attributes, Unity waypoints, and linked OSM infrastructure."""
    conv = converter or CoordinateConverter()

    # Index infrastructure features by nearest_road_segment_id
    linked_by_seg: dict[str, list[dict[str, Any]]] = {}
    for category, gdf in infra_layers.items():
        if gdf is None or gdf.empty:
            continue
        for _, row in gdf.iterrows():
            seg_id = _clean_str(row.get("nearest_road_segment_id"))
            if seg_id == UNKNOWN:
                continue
            geom = row.geometry
            centroid = geom.centroid if geom is not None else None
            lat = round(float(centroid.y), 7) if centroid is not None else None
            lon = round(float(centroid.x), 7) if centroid is not None else None
            ux, uz = conv.latlon_to_unity_xz(lat, lon) if lat is not None and lon is not None else (None, None)

            linked_by_seg.setdefault(seg_id, []).append(
                {
                    "infra_id": str(row["infra_id"]),
                    "category": str(row.get("category", category)),
                    "subtype": _clean_str(row.get("subtype")),
                    "name": _clean_str(row.get("name")),
                    "osm_element_type": _clean_str(row.get("osm_element_type")),
                    "osm_element_id": _clean_str(row.get("osm_element_id")),
                    "distance_to_road_m": float(row.get("distance_to_road_m", -1.0)),
                    "lat": lat,
                    "lon": lon,
                    "unity_x_m": ux,
                    "unity_z_m": uz,
                    "data_source": "openstreetmap",
                }
            )

    nodes_list: list[dict[str, Any]] = []
    for _, row in intersections_gdf.iterrows():
        connected_raw = str(row.get("connected_road_segment_ids", "")).strip()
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
                "data_source": "openstreetmap",
            }
        )

    road_segments: list[dict[str, Any]] = []
    for _, row in roads_enriched.iterrows():
        seg_id = str(row["road_segment_id"])
        waypoints = conv.linestring_to_unity_waypoints(row["geometry"])
        linked_items = linked_by_seg.get(seg_id, [])

        road_segments.append(
            {
                "road_segment_id": seg_id,
                "osm_id": _clean_str(row.get("osm_id")),
                "start_node_id": str(row["start_node_id"]),
                "end_node_id": str(row["end_node_id"]),
                "name": _clean_str(row.get("name"), default=UNKNOWN),
                "road_type": _clean_str(row.get("road_type")),
                "road_category": _clean_str(row.get("road_category")),
                "length_m": float(row["length_m"]),
                "oneway": bool(row["oneway"]),
                "direction": _clean_str(row.get("direction")),
                "attributes": {
                    "surface": _clean_str(row.get("surface")),
                    "smoothness": _clean_str(row.get("smoothness")),
                    "width": _clean_str(row.get("width")),
                    "lanes": _clean_str(row.get("lanes_osm", row.get("lanes"))),
                    "access": _clean_str(row.get("access")),
                    "maxspeed": _clean_str(row.get("maxspeed_osm", row.get("maxspeed"))),
                    "maxspeed_unit": _clean_str(row.get("maxspeed_unit")),
                    "maxspeed_display": _clean_str(row.get("maxspeed_display")),
                    "maxspeed_forward": _clean_str(row.get("maxspeed_forward")),
                    "maxspeed_backward": _clean_str(row.get("maxspeed_backward")),
                    "incline": _clean_str(row.get("incline")),
                    "sidewalk": _clean_str(row.get("sidewalk")),
                    "lit": _clean_str(row.get("lit")),
                    "bridge": _clean_str(row.get("bridge")),
                    "tunnel": _clean_str(row.get("tunnel")),
                    "traffic_calming": _clean_str(row.get("traffic_calming")),
                },
                "waypoints": waypoints,
                "linked_infrastructure_count": len(linked_items),
                "linked_infrastructure": linked_items,
                "data_source": "openstreetmap",
                "future_modules": {
                    "traversal_cost_m": float(row["length_m"]),
                    "hazard_count": 0,
                    "risk_score": None,
                    "xgboost_risk_class": None,
                    "graphsage_node_edge_id": seg_id,
                    "yolo_detections": [],
                },
            }
        )

    return {
        "metadata": {
            "project": "RoadMemory — VIT Vellore Master Road Registry",
            "data_source": "OpenStreetMap (verified records only; missing values marked UNKNOWN)",
            "coordinate_system": conv.get_metadata(),
            "total_road_segments": len(road_segments),
            "total_nodes": len(nodes_list),
            "total_linked_infrastructure": sum(s["linked_infrastructure_count"] for s in road_segments),
        },
        "nodes": nodes_list,
        "road_segments": road_segments,
    }


def validate_master_dataset(
    road_master: dict[str, Any],
    roads_enriched: gpd.GeoDataFrame,
    intersections_gdf: gpd.GeoDataFrame,
    buildings_gdf: gpd.GeoDataFrame,
    infra_layers: dict[str, gpd.GeoDataFrame],
    converter: CoordinateConverter | None = None,
    building_registry_path: Path = BUILDING_REGISTRY_PATH,
) -> dict[str, Any]:
    """Validate IDs, referential integrity, geometries, and coordinate roundtrips."""
    conv = converter or CoordinateConverter()
    nodes = road_master["nodes"]
    segments = road_master["road_segments"]

    node_ids = [n["node_id"] for n in nodes]
    if len(node_ids) != len(set(node_ids)):
        raise ValueError("Duplicate node_id found in road_master.")
    node_id_set = set(node_ids)

    seg_ids = [s["road_segment_id"] for s in segments]
    if len(seg_ids) != len(set(seg_ids)):
        raise ValueError("Duplicate road_segment_id found in road_master.")
    seg_id_set = set(seg_ids)

    # Check graph endpoint referential integrity
    for seg in segments:
        if seg["start_node_id"] not in node_id_set or seg["end_node_id"] not in node_id_set:
            raise ValueError(
                f"Segment {seg['road_segment_id']} references missing node(s): "
                f"{seg['start_node_id']} -> {seg['end_node_id']}"
            )
        if len(seg["waypoints"]) < 2:
            raise ValueError(f"Segment {seg['road_segment_id']} has fewer than 2 waypoints.")

    # Check building IDs and registry sync
    if not buildings_gdf["building_id"].is_unique:
        raise ValueError("Duplicate building_id found in buildings_gdf.")
    if building_registry_path is not None and building_registry_path.exists():
        reg_df = pd.read_csv(building_registry_path, dtype=str)
        if set(reg_df["building_id"]) != set(buildings_gdf["building_id"].astype(str)):
            raise ValueError("building_registry.csv IDs do not match buildings_gdf.")

    # Check geometry validity
    invalid_road_geoms = int((~roads_enriched.geometry.is_valid).sum())
    invalid_bldg_geoms = int((~buildings_gdf.geometry.is_valid).sum())
    if invalid_road_geoms > 0:
        raise ValueError(f"Found {invalid_road_geoms} invalid road geometries.")
    if invalid_bldg_geoms > 0:
        raise ValueError(f"Found {invalid_bldg_geoms} invalid building geometries.")

    # Check linked infrastructure IDs
    all_infra_ids: set[str] = set()
    for _, gdf in infra_layers.items():
        if gdf is None or gdf.empty:
            continue
        if not gdf["infra_id"].is_unique:
            raise ValueError("Duplicate infra_id detected in infrastructure layer.")
        all_infra_ids.update(gdf["infra_id"].astype(str).tolist())

    for seg in segments:
        for item in seg["linked_infrastructure"]:
            if item["infra_id"] not in all_infra_ids:
                raise ValueError(f"Linked infra_id {item['infra_id']} missing from infra layers.")
            if seg["road_segment_id"] not in seg_id_set:
                raise ValueError(f"Invalid segment reference {seg['road_segment_id']}.")

    # Check coordinate conversion roundtrip error across nodes
    max_roundtrip_err_deg = 0.0
    for n in nodes:
        lat_rt, lon_rt = conv.unity_xz_to_latlon(n["unity_x_m"], n["unity_z_m"])
        err = max(abs(lat_rt - n["lat"]), abs(lon_rt - n["lon"]))
        if err > max_roundtrip_err_deg:
            max_roundtrip_err_deg = err
    if max_roundtrip_err_deg > 1e-4:
        raise ValueError(f"Coordinate roundtrip error too high: {max_roundtrip_err_deg}")

    return {
        "status": "PASSED",
        "unique_road_segments": len(seg_id_set),
        "unique_nodes": len(node_id_set),
        "unique_buildings": len(buildings_gdf),
        "unique_infrastructure_features": len(all_infra_ids),
        "invalid_road_geometries": invalid_road_geoms,
        "invalid_building_geometries": invalid_bldg_geoms,
        "max_coordinate_roundtrip_error_deg": round(max_roundtrip_err_deg, 8),
    }


def build_campus_master_metadata(
    road_master: dict[str, Any],
    buildings_gdf: gpd.GeoDataFrame,
    coverage_report: dict[str, Any],
    validation_summary: dict[str, Any],
    converter: CoordinateConverter | None = None,
) -> dict[str, Any]:
    """Build campus_master_metadata.json linking all verified datasets and validation results."""
    conv = converter or CoordinateConverter()
    verified_bldg = int((buildings_gdf["identification_status"] == "verified").sum())
    unidentified_bldg = int((buildings_gdf["identification_status"] == "unidentified").sum())

    return {
        "project": "RoadMemory — VIT Vellore 2D Digital Twin (Master Unity Dataset)",
        "campus": "Vellore Institute of Technology (VIT), Vellore, Tamil Nadu, India",
        "data_source": "OpenStreetMap (real verified records only; no simulated hazards)",
        "coordinate_system": conv.get_metadata(),
        "datasets": {
            "road_master_json": "output/road_master.json",
            "vit_road_network_json": "output/vit_road_network.json",
            "vit_roads_geojson": "output/vit_roads.geojson",
            "vit_intersections_geojson": "output/vit_intersections.geojson",
            "vit_buildings_geojson": "output/vit_buildings.geojson",
            "vit_campus_graphml": "output/vit_campus.graphml",
            "building_registry_csv": "data/building_registry.csv",
            "osm_coverage_report_json": "output/osm_coverage_report.json",
            "infrastructure_dir": "output/infrastructure/",
        },
        "counts": {
            "road_segments": road_master["metadata"]["total_road_segments"],
            "nodes": road_master["metadata"]["total_nodes"],
            "intersections_3plus": sum(1 for n in road_master["nodes"] if n["is_intersection"]),
            "buildings_total": len(buildings_gdf),
            "buildings_verified": verified_bldg,
            "buildings_unidentified": unidentified_bldg,
            "linked_infrastructure_total": road_master["metadata"]["total_linked_infrastructure"],
            "infrastructure_by_category": coverage_report["infrastructure_category_counts"],
        },
        "road_attribute_coverage": coverage_report["road_attribute_coverage"],
        "validation": validation_summary,
        "future_compatibility": {
            "unity_3d": "Uses unity_x_m (+East), unity_y_m (+Up), unity_z_m (+North) at 1 unit = 1m.",
            "yolo_detection": "road_master.json includes future_modules.yolo_detections per segment.",
            "xgboost_risk": "road_master.json includes future_modules.xgboost_risk_class.",
            "graphsage_gnn": "vit_campus.graphml and graphsage_node_edge_id preserve topology.",
            "risk_routing": "future_modules.traversal_cost_m and risk_score ready for weighted A*/Dijkstra.",
        },
    }


def build_data_dictionary_markdown(metadata: dict[str, Any]) -> str:
    """Generate output/data_dictionary.md documenting every field in the master dataset."""
    cs = metadata["coordinate_system"]
    return f"""# RoadMemory — VIT Vellore Master Dataset Data Dictionary

## 1. Coordinate System & Scale (Unity 3D Ready)
- **Source CRS**: `{cs['source_crs']}` (WGS84 Latitude / Longitude)
- **Projected CRS**: `{cs['projected_crs']}` (WGS84 / UTM Zone 44N)
- **Local Origin `(0.0, 0.0, 0.0)`**: `{cs['origin_lat']}° N, {cs['origin_lon']}° E` (UTM Easting `{cs['origin_utm_easting']} m`, Northing `{cs['origin_utm_northing']} m`)
- **Unity Axes**: `+X = East (metres)`, `+Y = Up (0.0 on 2D plane)`, `+Z = North (metres)`
- **Scale**: `1.0 Unity world unit = {cs['scale_meters_per_unity_unit']} metre`

> Missing OSM attributes are explicitly recorded as `"UNKNOWN"` (never fabricated).

---

## 2. `output/road_master.json`

### Top-Level Keys
| Field | Type | Description |
|---|---|---|
| `metadata` | object | Project info, coordinate system, and total segment/node/linked counts. |
| `nodes` | array | All road graph nodes and intersections. |
| `road_segments` | array | Consolidated road segments with OSM attributes, waypoints, and linked infrastructure. |

### `nodes[]` Object Fields
| Field | Type | Description |
|---|---|---|
| `node_id` | string | Stable RoadMemory node ID (`NODE_<osm_node_id>`). |
| `osm_node_id` | string | Original OpenStreetMap node ID. |
| `lat`, `lon` | float | WGS84 latitude and longitude. |
| `unity_x_m`, `unity_y_m`, `unity_z_m` | float | Local Unity 3D coordinates in metres. |
| `degree` | int | Number of connected road segments. |
| `is_intersection` | bool | `true` when `degree >= 3`. |
| `connected_road_segment_ids` | array[string] | List of connected `road_segment_id` values. |
| `data_source` | string | `"openstreetmap"`. |

### `road_segments[]` Object Fields
| Field | Type | Description |
|---|---|---|
| `road_segment_id` | string | Stable deterministic segment ID (`SEG_<u_osm>_<v_osm>_<key>`). |
| `osm_id` | string | Original OpenStreetMap way ID(s). |
| `start_node_id`, `end_node_id` | string | Endpoint `node_id` references matching `nodes[]`. |
| `name` | string | OSM road name or `"UNKNOWN"`. |
| `road_type` | string | Raw OSM `highway` tag (e.g. `residential`, `service`, `primary`, `footway`). |
| `road_category` | string | Normalized category: `main_road`, `internal_road`, `connecting_road`, `pedestrian_path`. |
| `length_m` | float | Segment length in metres. |
| `oneway` | bool | `true` if one-way restriction is mapped in OSM. |
| `direction` | string | `"oneway"` or `"bidirectional"`. |
| `attributes` | object | Real OSM tags (`surface`, `smoothness`, `width`, `lanes`, `access`, `maxspeed`, `maxspeed_unit`, `maxspeed_display`, `maxspeed_forward`, `maxspeed_backward`, `incline`, `sidewalk`, `lit`, `bridge`, `tunnel`, `traffic_calming`); missing values are `"UNKNOWN"`. |
| `waypoints` | array[object] | Ordered polyline vertices `{{lat, lon, x_m, y_m, z_m}}`. |
| `linked_infrastructure_count` | int | Number of OSM infrastructure features linked to this segment. |
| `linked_infrastructure` | array[object] | Linked infrastructure items `{{infra_id, category, subtype, name, osm_element_type, osm_element_id, distance_to_road_m, lat, lon, unity_x_m, unity_z_m, data_source}}`. |
| `future_modules` | object | Hooks for Phase 3+: `traversal_cost_m`, `hazard_count`, `risk_score`, `xgboost_risk_class`, `graphsage_node_edge_id`, `yolo_detections`. |

---

## 3. `data/building_registry.csv` & `output/vit_buildings.geojson`
| Field | Type | Description |
|---|---|---|
| `building_id` | string | Stable building ID (`BLDG_<osm_id>`). |
| `building_name` / `name` | string | Verified name or `Unidentified Building <building_id>`. |
| `building_category` | string | Semantic category (`academic`, `hostel`, `library`, `sports`, `amenity`, `other`). |
| `latitude`, `longitude` | float | Building footprint centroid in WGS84. |
| `unity_x_m`, `unity_y_m`, `unity_z_m` | float | Building centroid in Unity local metres (in GeoJSON). |
| `area_m2` | float | Footprint area in square metres (`EPSG:32644`). |
| `identification_status` | string | `"verified"` or `"unidentified"`. |
| `source` / `name_source` | string | Provenance (`OpenStreetMap`, `VIT Vellore Official Campus Map`, or `OpenStreetMap (unnamed)`). |

---

## 4. `output/infrastructure/*.geojson` & `*.csv`
| Field | Type | Description |
|---|---|---|
| `infra_id` | string | Unique infrastructure ID (`<CATEGORY>_<element>_<osm_id>`). |
| `osm_element_type`, `osm_element_id` | string | Original OSM element type (`node`/`way`/`relation`) and ID. |
| `category`, `subtype` | string | Infrastructure category and OSM tag subtype. |
| `name` | string | OSM name or `"UNKNOWN"`. |
| `nearest_road_segment_id` | string | Nearest `road_segment_id` within `35 m`, or `"UNKNOWN"`. |
| `distance_to_road_m` | float | Distance to nearest road segment in metres (`-1.0` if > `35 m`). |
| `raw_tags_json` | string | JSON-encoded original OSM tags. |
| `data_source` | string | `"openstreetmap"`. |
"""


def export_master_dataset(
    roads_enriched: gpd.GeoDataFrame,
    intersections_gdf: gpd.GeoDataFrame,
    buildings_gdf: gpd.GeoDataFrame,
    infra_layers: dict[str, gpd.GeoDataFrame],
    coverage_report: dict[str, Any],
    converter: CoordinateConverter | None = None,
    output_dir: Path = OUTPUT_DIR,
    building_registry_path: Path | None = BUILDING_REGISTRY_PATH,
) -> dict[str, Any]:
    """Build, validate, and export road_master.json, campus_master_metadata.json, and data_dictionary.md."""
    conv = converter or CoordinateConverter()
    road_master = build_road_master_payload(
        roads_enriched=roads_enriched,
        intersections_gdf=intersections_gdf,
        infra_layers=infra_layers,
        converter=conv,
    )
    validation_summary = validate_master_dataset(
        road_master=road_master,
        roads_enriched=roads_enriched,
        intersections_gdf=intersections_gdf,
        buildings_gdf=buildings_gdf,
        infra_layers=infra_layers,
        converter=conv,
        building_registry_path=building_registry_path,
    )
    metadata = build_campus_master_metadata(
        road_master=road_master,
        buildings_gdf=buildings_gdf,
        coverage_report=coverage_report,
        validation_summary=validation_summary,
        converter=conv,
    )
    dictionary_md = build_data_dictionary_markdown(metadata)

    road_master_path = output_dir / ROAD_MASTER_JSON_PATH.name
    metadata_path = output_dir / CAMPUS_MASTER_METADATA_JSON_PATH.name
    dict_path = output_dir / DATA_DICTIONARY_MD_PATH.name

    _write_json_atomic(road_master, road_master_path)
    _write_json_atomic(metadata, metadata_path)
    _write_text_atomic(dictionary_md, dict_path)

    return {
        "paths": {
            "road_master_json": road_master_path,
            "campus_master_metadata_json": metadata_path,
            "data_dictionary_md": dict_path,
        },
        "validation": validation_summary,
    }
