"""Extract, verify, and export VIT Vellore subways, underpasses, covered walkways, and railway."""

from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any

import geopandas as gpd
from shapely.geometry import LineString, Point
from shapely.strtree import STRtree

from src.config import DATA_DIR, OUTPUT_DIR, PROJECT_ROOT, ROADS_GEOJSON_PATH, UTM_EPSG
from src.coordinate_converter import CoordinateConverter

SUBWAYS_OUTPUT_DIR = OUTPUT_DIR / "subways"
UNITY_SUBWAYS_JSON = PROJECT_ROOT / "RoadMemory3D" / "Assets" / "StreamingAssets" / "vit_subways_unity.json"

# Campus-verified subway group mapping from OSM + VIT Official Campus Map (vit.ac.in/files/Campus-Map.jpg)
SUBWAY_GROUP_NAMES = {
    "1259738116": ("S1 — PRP/SJT Large Hostel Subway (Vehicle Lane 1)", "road_and_pedestrian_underpass", "high"),
    "1543129933": ("S1 — PRP/SJT Large Hostel Subway (Vehicle Lane 2)", "road_and_pedestrian_underpass", "high"),
    "1432259466": ("S1 — PRP/SJT Large Hostel Subway (Pedestrian Lane West)", "pedestrian_subway", "high"),
    "1542846693": ("S1 — PRP/SJT Large Hostel Subway (Pedestrian Lane East)", "pedestrian_subway", "high"),
    "412268150": ("S2 — TT Subway (Technology Tower ↔ MH K Block)", "pedestrian_subway", "high"),
    "443998174": ("S3 — Main Subway (Vehicle Underpass)", "road_and_pedestrian_underpass", "high"),
    "1452295933": ("S3 — Main Subway (Pedestrian Underpass)", "pedestrian_subway", "high"),
    "317963387": ("S4 — West Subway (Anna Auditorium ↔ MH A/H Block)", "pedestrian_subway", "high"),
}


def _clean(val: Any, default: str = "UNKNOWN") -> str:
    if val is None or (isinstance(val, float) and math.isnan(val)):
        return default
    s = str(val).strip()
    return s if s and s.lower() not in {"nan", "none", "null"} else default


def _connected_segments(line: LineString, roads_gdf: gpd.GeoDataFrame, road_tree: STRtree) -> list[str]:
    """Find road_segment_ids touching or within 5m of either endpoint of the passage."""
    end_pts = [Point(line.coords[0]), Point(line.coords[-1])]
    found: set[str] = set()
    for pt in end_pts:
        buf = pt.buffer(0.00005)  # ~5m
        for idx in road_tree.query(buf):
            seg = roads_gdf.iloc[int(idx)]
            if seg.geometry.distance(pt) < 0.00005:
                found.add(str(seg["road_segment_id"]))
    return sorted(found)


def process_and_export_subways() -> dict[str, Any]:
    SUBWAYS_OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
    conv = CoordinateConverter()

    hw = gpd.read_file(DATA_DIR / "vit_raw_osm_highways.geojson").to_crs("EPSG:4326")
    roads_gdf = gpd.read_file(ROADS_GEOJSON_PATH).to_crs("EPSG:4326")
    rail_path = DATA_DIR / "vit_raw_railway.geojson"
    rail_gdf = gpd.read_file(rail_path).to_crs("EPSG:4326") if rail_path.exists() else gpd.GeoDataFrame(geometry=[], crs="EPSG:4326")
    rail_lines = rail_gdf[rail_gdf["railway"].astype(str) == "rail"].copy() if not rail_gdf.empty else rail_gdf

    road_tree = STRtree(list(roads_gdf.geometry.values))
    hw_utm = hw.to_crs(UTM_EPSG)

    passages_rows: list[dict[str, Any]] = []
    covered_rows: list[dict[str, Any]] = []
    steps_rows: list[dict[str, Any]] = []
    entrance_rows: list[dict[str, Any]] = []
    unity_passages: list[dict[str, Any]] = []
    unity_steps: list[dict[str, Any]] = []
    unity_covered: list[dict[str, Any]] = []
    unity_rail: list[dict[str, Any]] = []

    for idx, row in hw.iterrows():
        geom = row.geometry
        if not isinstance(geom, LineString) or len(geom.coords) < 2:
            continue

        osm_id = _clean(row.get("id"))
        hw_type = _clean(row.get("highway"))
        tunnel = _clean(row.get("tunnel"))
        layer_str = _clean(row.get("layer"))
        covered = _clean(row.get("covered"))
        raw_name = _clean(row.get("name"))
        len_m = round(float(hw_utm.loc[idx].geometry.length), 2)

        c0, c1 = geom.coords[0], geom.coords[-1]
        ent_lat, ent_lon = round(float(c0[1]), 7), round(float(c0[0]), 7)
        ext_lat, ext_lon = round(float(c1[1]), 7), round(float(c1[0]), 7)
        centroid = geom.centroid
        cen_lat, cen_lon = round(float(centroid.y), 7), round(float(centroid.x), 7)

        crosses_rail = any(geom.intersects(rg) for rg in rail_lines.geometry) if not rail_lines.empty else False
        connected_segs = _connected_segments(geom, roads_gdf, road_tree)
        waypoints = conv.linestring_to_unity_waypoints(geom)

        is_underground = (tunnel == "yes") or (layer_str in {"-1", "-2"})
        is_steps = hw_type == "steps"
        is_covered = covered == "yes"

        if is_underground and not is_steps:
            grp = SUBWAY_GROUP_NAMES.get(osm_id)
            if grp:
                verified_name, p_class, conf = grp
                evidence = "OpenStreetMap + VIT Official Campus Map (vit.ac.in/files/Campus-Map.jpg)"
            else:
                verified_name = raw_name if raw_name != "UNKNOWN" else f"OSM Tunnel/Underpass {osm_id}"
                p_class = "road_underpass" if hw_type in {"service", "residential", "unclassified"} else "pedestrian_subway"
                conf = "medium" if crosses_rail else "requires_manual_confirmation"
                evidence = "OpenStreetMap (tunnel/layer=-1)"

            width_m = 6.5 if hw_type in {"service", "residential", "unclassified"} else 3.2
            feat_id = f"SUBWAY_{osm_id}"

            passages_rows.append({
                "feature_id": feat_id,
                "osm_id": osm_id,
                "name": verified_name,
                "highway": hw_type,
                "tunnel": tunnel,
                "layer": layer_str,
                "classification": p_class,
                "crosses_railway": crosses_rail,
                "length_m": len_m,
                "estimated_width_m": width_m,
                "centroid_lat": cen_lat,
                "centroid_lon": cen_lon,
                "entrance_lat": ent_lat,
                "entrance_lon": ent_lon,
                "exit_lat": ext_lat,
                "exit_lon": ext_lon,
                "connected_road_segments": ", ".join(connected_segs),
                "evidence_source": evidence,
                "confidence": conf,
                "data_source": "openstreetmap",
                "geometry": geom,
            })

            for tag, (plat, plon) in [("entrance", (ent_lat, ent_lon)), ("exit", (ext_lat, ext_lon))]:
                px, pz = conv.latlon_to_unity_xz(plat, plon)
                entrance_rows.append({
                    "point_id": f"{feat_id}_{tag.upper()}",
                    "parent_feature_id": feat_id,
                    "parent_name": verified_name,
                    "point_type": tag,
                    "latitude": plat,
                    "longitude": plon,
                    "unity_x_m": px,
                    "unity_z_m": pz,
                    "data_source": "openstreetmap",
                    "geometry": Point(plon, plat),
                })

            unity_passages.append({
                "feature_id": feat_id,
                "osm_id": osm_id,
                "name": verified_name,
                "classification": p_class,
                "crosses_railway": crosses_rail,
                "length_m": len_m,
                "width_m": width_m,
                "depth_m": -4.2 if layer_str == "-2" else -3.6,
                "waypoints": waypoints,
            })

        elif is_steps:
            feat_id = f"STEPS_{osm_id}"
            steps_rows.append({
                "feature_id": feat_id,
                "osm_id": osm_id,
                "name": raw_name if raw_name != "UNKNOWN" else f"Subway Approach Stairs/Ramp {osm_id}",
                "layer": layer_str,
                "covered": covered,
                "length_m": len_m,
                "entrance_lat": ent_lat,
                "entrance_lon": ent_lon,
                "exit_lat": ext_lat,
                "exit_lon": ext_lon,
                "connected_road_segments": ", ".join(connected_segs),
                "evidence_source": "OpenStreetMap (highway=steps)",
                "confidence": "high" if layer_str == "-1" or "subway" in raw_name.lower() else "medium",
                "data_source": "openstreetmap",
                "geometry": geom,
            })
            unity_steps.append({
                "feature_id": feat_id,
                "osm_id": osm_id,
                "name": raw_name,
                "layer": layer_str,
                "covered": covered == "yes",
                "length_m": len_m,
                "waypoints": waypoints,
            })

        elif is_covered:
            feat_id = f"COVERED_{osm_id}"
            covered_rows.append({
                "feature_id": feat_id,
                "osm_id": osm_id,
                "name": raw_name if raw_name != "UNKNOWN" else f"Covered Walkway {osm_id}",
                "highway": hw_type,
                "length_m": len_m,
                "centroid_lat": cen_lat,
                "centroid_lon": cen_lon,
                "connected_road_segments": ", ".join(connected_segs),
                "evidence_source": "OpenStreetMap (covered=yes)",
                "confidence": "high",
                "data_source": "openstreetmap",
                "geometry": geom,
            })
            unity_covered.append({
                "feature_id": feat_id,
                "osm_id": osm_id,
                "name": raw_name,
                "length_m": len_m,
                "waypoints": waypoints,
            })

    # Export GeoJSONs
    def _save(rows: list[dict[str, Any]], fname: str) -> Path:
        p = SUBWAYS_OUTPUT_DIR / fname
        gdf = gpd.GeoDataFrame(rows, geometry="geometry", crs="EPSG:4326") if rows else gpd.GeoDataFrame(geometry=[], crs="EPSG:4326")
        gdf.to_file(p, driver="GeoJSON")
        return p

    _save(passages_rows, "underground_passages.geojson")
    _save(covered_rows, "covered_walkways.geojson")
    _save(entrance_rows, "subway_entrances_exits.geojson")
    _save(steps_rows, "staircases_ramps.geojson")
    if not rail_lines.empty:
        rail_lines.to_file(SUBWAYS_OUTPUT_DIR / "railway_line.geojson", driver="GeoJSON")
        for _, rr in rail_lines.iterrows():
            if isinstance(rr.geometry, LineString):
                unity_rail.append({
                    "osm_id": _clean(rr.get("id")),
                    "name": _clean(rr.get("name"), "Katpadi-Villupuram Railway"),
                    "waypoints": conv.linestring_to_unity_waypoints(rr.geometry),
                })

    # Export Unity JSON
    UNITY_SUBWAYS_JSON.parent.mkdir(parents=True, exist_ok=True)
    with UNITY_SUBWAYS_JSON.open("w", encoding="utf-8") as f:
        json.dump(
            {
                "coordinate_system": conv.get_metadata(),
                "underground_passages": unity_passages,
                "staircases_ramps": unity_steps,
                "covered_walkways": unity_covered,
                "railway_tracks": unity_rail,
            },
            f,
            indent=2,
            ensure_ascii=False,
        )

    # Export registry JSON & Markdown report
    registry = {
        "underground_passages_count": len(passages_rows),
        "staircases_ramps_count": len(steps_rows),
        "covered_walkways_count": len(covered_rows),
        "entrances_exits_count": len(entrance_rows),
        "railway_tracks_count": len(unity_rail),
        "underground_passages": [
            {k: v for k, v in r.items() if k != "geometry"} for r in passages_rows
        ],
        "staircases_ramps": [
            {k: v for k, v in r.items() if k != "geometry"} for r in steps_rows
        ],
        "covered_walkways": [
            {k: v for k, v in r.items() if k != "geometry"} for r in covered_rows
        ],
    }
    with (SUBWAYS_OUTPUT_DIR / "subway_registry.json").open("w", encoding="utf-8") as f:
        json.dump(registry, f, indent=2, ensure_ascii=False)

    return registry


if __name__ == "__main__":
    reg = process_and_export_subways()
    print(
        f"Exported subways: passages={reg['underground_passages_count']}, "
        f"steps={reg['staircases_ramps_count']}, covered={reg['covered_walkways_count']}, "
        f"entrances_exits={reg['entrances_exits_count']}, rail={reg['railway_tracks_count']}"
    )
    for p in reg["underground_passages"]:
        print(
            f"  {p['feature_id']} | {p['name']} | len={p['length_m']}m | "
            f"rail={p['crosses_railway']} | conf={p['confidence']} | "
            f"({p['entrance_lat']},{p['entrance_lon']}) -> ({p['exit_lat']},{p['exit_lon']})"
        )
