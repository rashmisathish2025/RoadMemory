"""Prepare Unity StreamingAssets JSON files using existing EPSG:32644 conversions.

Reads existing verified exports in output/ without modifying them and writes
pre-triangulated, Unity-ready JSON files into RoadMemory3D/Assets/StreamingAssets/.
"""

from __future__ import annotations

import json
import math
import random
import shutil
from pathlib import Path
from typing import Any

import geopandas as gpd
from shapely import constrained_delaunay_triangles
from shapely.geometry import LineString, MultiPolygon, Point, Polygon
from shapely.strtree import STRtree

from src.config import (
    BUILDINGS_GEOJSON_PATH,
    CAMPUS_MASTER_METADATA_JSON_PATH,
    INFRA_OUTPUT_DIR,
    INTERSECTIONS_GEOJSON_PATH,
    PROJECT_ROOT,
    ROAD_MASTER_JSON_PATH,
    ROADS_GEOJSON_PATH,
    UTM_EPSG,
)
from src.coordinate_converter import CoordinateConverter

UNITY_STREAMING_ASSETS_DIR = (
    PROJECT_ROOT / "RoadMemory3D" / "Assets" / "StreamingAssets"
)

GATE_BUILDING_IDS = {"BLDG_1555145366", "BLDG_1530184785"}
OPEN_GROUND_BUILDING_IDS = {"BLDG_93175238"}  # Foodys open ground plaza

MENS_HOSTEL_IDS = {
    "BLDG_21239227", "BLDG_1117413508", "BLDG_741164860", "BLDG_21239226",
    "BLDG_21358623", "BLDG_556539018", "BLDG_21358622", "BLDG_556539007",
    "BLDG_21358621", "BLDG_556538998", "BLDG_556538997", "BLDG_21136438",
    "BLDG_21136436", "BLDG_21109571", "BLDG_1540238549", "BLDG_21109570",
    "BLDG_1540524509", "BLDG_1539926098", "BLDG_21111598", "BLDG_21116787",
    "BLDG_1432256651",
}

WOMENS_HOSTEL_IDS = {
    "BLDG_20992887", "BLDG_370766286", "BLDG_21161420", "BLDG_21161419",
    "BLDG_21145439", "BLDG_21145438", "BLDG_21145440", "BLDG_1095528323",
    "BLDG_1095528324", "BLDG_1557664366", "BLDG_1432256652",
}


def _extract_polygons(geom: Any) -> list[Polygon]:
    if isinstance(geom, Polygon):
        return [geom]
    if isinstance(geom, MultiPolygon):
        return list(geom.geoms)
    return []


def _coords_to_xz(coords: Any, conv: CoordinateConverter) -> list[dict[str, float]]:
    pts = conv.coords_to_unity_waypoints(coords)
    if len(pts) > 1 and pts[0]["x_m"] == pts[-1]["x_m"] and pts[0]["z_m"] == pts[-1]["z_m"]:
        pts = pts[:-1]
    return [{"x_m": p["x_m"], "z_m": p["z_m"]} for p in pts]


def _triangulate_poly_in_unity_xz(poly_wgs84: Polygon, conv: CoordinateConverter) -> tuple[list[dict[str, float]], list[int]]:
    """Exact constrained Delaunay triangulation preserving all holes in EPSG:32644."""
    # Project polygon to UTM Zone 44N, triangulate, then shift by origin_easting / origin_northing
    gdf_tmp = gpd.GeoSeries([poly_wgs84], crs="EPSG:4326").to_crs(UTM_EPSG)
    poly_utm = gdf_tmp.iloc[0]
    tris_coll = constrained_delaunay_triangles(poly_utm)

    verts: list[dict[str, float]] = []
    vert_index: dict[tuple[float, float], int] = {}
    tri_indices: list[int] = []

    for tri in tris_coll.geoms:
        coords = list(tri.exterior.coords)[:3]
        if len(coords) < 3:
            continue
        # Ensure CCW in 2D (x=Easting, z=Northing)
        (x0, z0), (x1, z1), (x2, z2) = coords[0], coords[1], coords[2]
        cross = (x1 - x0) * (z2 - z0) - (z1 - z0) * (x2 - x0)
        if cross < 0:
            coords = [coords[0], coords[2], coords[1]]
        for x_utm, z_utm in coords:
            ux = round(float(x_utm - conv.origin_easting) / conv.scale_meters_per_unit, 4)
            uz = round(float(z_utm - conv.origin_northing) / conv.scale_meters_per_unit, 4)
            key = (ux, uz)
            if key not in vert_index:
                vert_index[key] = len(verts)
                verts.append({"x_m": ux, "z_m": uz})
            tri_indices.append(vert_index[key])

    return verts, tri_indices


def _poly_with_holes_to_unity(poly: Polygon, conv: CoordinateConverter) -> dict[str, Any]:
    outer = _coords_to_xz(poly.exterior.coords, conv)
    holes = []
    for interior in poly.interiors:
        h_ring = _coords_to_xz(interior.coords, conv)
        if len(h_ring) >= 3:
            holes.append({"points": h_ring})
    roof_verts, roof_tris = _triangulate_poly_in_unity_xz(poly, conv)
    return {
        "footprint": outer,
        "holes": holes,
        "roof_vertices": roof_verts,
        "roof_triangles": roof_tris,
    }


def _sample_linestring_points(line: LineString, spacing_m: float, conv: CoordinateConverter) -> list[dict[str, float]]:
    pts_xz = _coords_to_xz(line.coords, conv)
    if len(pts_xz) < 2:
        return pts_xz
    sampled: list[dict[str, float]] = [pts_xz[0]]
    accum = 0.0
    for a, b in zip(pts_xz[:-1], pts_xz[1:]):
        dx = b["x_m"] - a["x_m"]
        dz = b["z_m"] - a["z_m"]
        seg_len = math.hypot(dx, dz)
        if seg_len < 0.1:
            continue
        dist = spacing_m - accum
        while dist <= seg_len:
            t = dist / seg_len
            sampled.append({
                "x_m": round(a["x_m"] + dx * t, 4),
                "z_m": round(a["z_m"] + dz * t, 4),
            })
            dist += spacing_m
        accum = seg_len - (dist - spacing_m)
    return sampled


def prepare_unity_streaming_assets(
    streaming_dir: Path = UNITY_STREAMING_ASSETS_DIR,
) -> dict[str, Path]:
    """Copy master JSONs and export pre-triangulated EPSG:32644 Unity assets."""
    streaming_dir.mkdir(parents=True, exist_ok=True)
    conv = CoordinateConverter()

    dst_road_master = streaming_dir / "road_master.json"
    dst_metadata = streaming_dir / "campus_master_metadata.json"
    shutil.copy2(ROAD_MASTER_JSON_PATH, dst_road_master)
    shutil.copy2(CAMPUS_MASTER_METADATA_JSON_PATH, dst_metadata)

    buildings_gdf = gpd.read_file(BUILDINGS_GEOJSON_PATH)
    building_items: list[dict[str, Any]] = []
    open_ground_items: list[dict[str, Any]] = []
    gate_poly_items: list[dict[str, Any]] = []

    for _, row in buildings_gdf.iterrows():
        bid = str(row["building_id"])
        polys = _extract_polygons(row.geometry)
        for p_idx, poly in enumerate(polys):
            geom_data = _poly_with_holes_to_unity(poly, conv)
            if len(geom_data["footprint"]) < 3 or len(geom_data["roof_triangles"]) < 3:
                continue

            item_id = bid if p_idx == 0 else f"{bid}_part{p_idx}"

            if bid in GATE_BUILDING_IDS:
                gate_poly_items.append({
                    "building_id": item_id,
                    "name": str(row["name"]),
                    "unity_x_m": float(row["unity_x_m"]),
                    "unity_z_m": float(row["unity_z_m"]),
                    "footprint": geom_data["footprint"],
                    "holes": geom_data["holes"],
                    "roof_vertices": geom_data["roof_vertices"],
                    "roof_triangles": geom_data["roof_triangles"],
                })
                continue

            if bid in OPEN_GROUND_BUILDING_IDS:
                open_ground_items.append({
                    "infra_id": item_id,
                    "subtype": "food_plaza_open_ground",
                    "name": str(row["name"]),
                    "footprint": geom_data["footprint"],
                    "holes": geom_data["holes"],
                    "roof_vertices": geom_data["roof_vertices"],
                    "roof_triangles": geom_data["roof_triangles"],
                })
                continue

            levels_str = str(row.get("levels", "") or "").strip()
            try:
                levels_num = float(levels_str) if levels_str and levels_str.lower() != "nan" else 0.0
            except ValueError:
                levels_num = 0.0

            cat = str(row["building_category"])
            if bid in MENS_HOSTEL_IDS:
                cat = "hostel_mens"
            elif bid in WOMENS_HOSTEL_IDS:
                cat = "hostel_womens"

            building_items.append({
                "building_id": item_id,
                "osm_id": str(row["osm_id"]),
                "name": str(row["name"]),
                "building_category": cat,
                "identification_status": str(row.get("identification_status", "unidentified")),
                "area_m2": float(row["area_m2"]),
                "levels": levels_num,
                "unity_x_m": float(row["unity_x_m"]),
                "unity_z_m": float(row["unity_z_m"]),
                "footprint": geom_data["footprint"],
                "holes": geom_data["holes"],
                "roof_vertices": geom_data["roof_vertices"],
                "roof_triangles": geom_data["roof_triangles"],
            })

    dst_buildings = streaming_dir / "vit_buildings_unity.json"
    with dst_buildings.open("w", encoding="utf-8") as f:
        json.dump(
            {
                "coordinate_system": conv.get_metadata(),
                "total_buildings": len(building_items),
                "buildings": building_items,
            },
            f,
            indent=2,
            ensure_ascii=False,
        )

    dst_open_grounds = streaming_dir / "vit_open_grounds_unity.json"
    with dst_open_grounds.open("w", encoding="utf-8") as f:
        json.dump(
            {
                "open_grounds": open_ground_items,
                "gate_structures": gate_poly_items,
            },
            f,
            indent=2,
            ensure_ascii=False,
        )

    inter_gdf = gpd.read_file(INTERSECTIONS_GEOJSON_PATH)
    inter_items = [
        {
            "node_id": str(r["node_id"]),
            "osm_node_id": str(r["osm_node_id"]),
            "unity_x_m": float(r["unity_x_m"]),
            "unity_z_m": float(r["unity_z_m"]),
            "degree": int(r["degree"]),
        }
        for _, r in inter_gdf.iterrows()
        if bool(r.get("is_intersection", False))
    ]
    dst_intersections = streaming_dir / "vit_intersections_unity.json"
    with dst_intersections.open("w", encoding="utf-8") as f:
        json.dump({"intersections": inter_items}, f, indent=2, ensure_ascii=False)

    green_gdf = gpd.read_file(INFRA_OUTPUT_DIR / "green_spaces_trees.geojson")
    roads_gdf = gpd.read_file(ROADS_GEOJSON_PATH)
    road_tree = STRtree(list(roads_gdf.geometry.values))
    bldg_tree = STRtree(list(buildings_gdf.geometry.values))

    green_items: list[dict[str, Any]] = []
    tree_points: list[dict[str, Any]] = []
    rng = random.Random(42)

    for _, row in green_gdf.iterrows():
        geom = row.geometry
        subtype = str(row.get("subtype", "green_space"))
        if isinstance(geom, LineString) and "tree" in subtype.lower():
            for pt_xz in _sample_linestring_points(geom, 9.0, conv):
                tree_points.append({"infra_id": str(row["infra_id"]), "x_m": pt_xz["x_m"], "z_m": pt_xz["z_m"], "scale": round(rng.uniform(0.85, 1.35), 2)})
            continue

        for p_idx, poly in enumerate(_extract_polygons(geom)):
            geom_data = _poly_with_holes_to_unity(poly, conv)
            if len(geom_data["footprint"]) < 3 or len(geom_data["roof_triangles"]) < 3:
                continue
            green_items.append({
                "infra_id": str(row["infra_id"]) if p_idx == 0 else f"{row['infra_id']}_{p_idx}",
                "subtype": subtype,
                "name": str(row.get("name", "UNKNOWN")),
                "footprint": geom_data["footprint"],
                "holes": geom_data["holes"],
                "roof_vertices": geom_data["roof_vertices"],
                "roof_triangles": geom_data["roof_triangles"],
            })
            if subtype.lower() in {"wood", "forest", "park", "garden", "grass", "scrub"}:
                minx, miny, maxx, maxy = poly.bounds
                attempts, placed, target = 0, 0, (10 if subtype.lower() in {"wood", "forest"} else 4)
                while placed < target and attempts < target * 6:
                    attempts += 1
                    rx, ry = rng.uniform(minx, maxx), rng.uniform(miny, maxy)
                    pt = Point(rx, ry)
                    if not poly.contains(pt):
                        continue
                    if any(buildings_gdf.geometry.iloc[int(i)].contains(pt) for i in bldg_tree.query(pt)):
                        continue
                    if any(roads_gdf.geometry.iloc[int(i)].distance(pt) < 0.00004 for i in road_tree.query(pt.buffer(0.00005))):
                        continue
                    tx, tz = conv.latlon_to_unity_xz(ry, rx)
                    tree_points.append({"infra_id": str(row["infra_id"]), "x_m": tx, "z_m": tz, "scale": round(rng.uniform(0.8, 1.3), 2)})
                    placed += 1

    dst_greens = streaming_dir / "vit_green_spaces_unity.json"
    with dst_greens.open("w", encoding="utf-8") as f:
        json.dump(
            {
                "coordinate_system": conv.get_metadata(),
                "total_green_spaces": len(green_items),
                "green_spaces": green_items,
            },
            f,
            indent=2,
            ensure_ascii=False,
        )

    dst_trees = streaming_dir / "vit_trees_unity.json"
    with dst_trees.open("w", encoding="utf-8") as f:
        json.dump({"total_trees": len(tree_points), "trees": tree_points}, f, indent=2, ensure_ascii=False)

    def _load_point_or_poly_infra(stem: str) -> dict[str, list[dict[str, Any]]]:
        gdf = gpd.read_file(INFRA_OUTPUT_DIR / f"{stem}.geojson")
        points_out, polys_out = [], []
        for _, r in gdf.iterrows():
            g = r.geometry
            if g is None:
                continue
            if g.geom_type in {"Polygon", "MultiPolygon"}:
                for p_i, poly in enumerate(_extract_polygons(g)):
                    gd = _poly_with_holes_to_unity(poly, conv)
                    if len(gd["footprint"]) >= 3 and len(gd["roof_triangles"]) >= 3:
                        polys_out.append({
                            "infra_id": str(r["infra_id"]) if p_i == 0 else f"{r['infra_id']}_{p_i}",
                            "subtype": str(r.get("subtype", "UNKNOWN")),
                            "name": str(r.get("name", "UNKNOWN")),
                            "nearest_road_segment_id": str(r.get("nearest_road_segment_id", "UNKNOWN")),
                            "footprint": gd["footprint"],
                            "holes": gd["holes"],
                            "roof_vertices": gd["roof_vertices"],
                            "roof_triangles": gd["roof_triangles"],
                        })
            else:
                pt = g if g.geom_type == "Point" else g.centroid
                ux, uz = conv.latlon_to_unity_xz(float(pt.y), float(pt.x))
                points_out.append({
                    "infra_id": str(r["infra_id"]),
                    "subtype": str(r.get("subtype", "UNKNOWN")),
                    "name": str(r.get("name", "UNKNOWN")),
                    "nearest_road_segment_id": str(r.get("nearest_road_segment_id", "UNKNOWN")),
                    "x_m": ux,
                    "z_m": uz,
                })
        return {"points": points_out, "polygons": polys_out}

    infra_payload = {
        "traffic_calming": _load_point_or_poly_infra("traffic_calming"),
        "traffic_signals_signs": _load_point_or_poly_infra("traffic_signals_signs"),
        "streetlights_safety": _load_point_or_poly_infra("streetlights_safety"),
        "parking_bus_stops": _load_point_or_poly_infra("parking_bus_stops"),
        "bridges_tunnels_drainage": _load_point_or_poly_infra("bridges_tunnels_drainage"),
    }
    dst_infra = streaming_dir / "vit_infrastructure_unity.json"
    with dst_infra.open("w", encoding="utf-8") as f:
        json.dump(infra_payload, f, indent=2, ensure_ascii=False)

    return {
        "road_master_json": dst_road_master,
        "campus_master_metadata_json": dst_metadata,
        "vit_buildings_unity_json": dst_buildings,
        "vit_open_grounds_unity_json": dst_open_grounds,
        "vit_intersections_unity_json": dst_intersections,
        "vit_green_spaces_unity_json": dst_greens,
        "vit_trees_unity_json": dst_trees,
        "vit_infrastructure_unity_json": dst_infra,
    }


if __name__ == "__main__":
    paths = prepare_unity_streaming_assets()
    for k, p in paths.items():
        print(f"Prepared {k}: {p} ({p.stat().st_size} bytes)")
