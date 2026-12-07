"""Export verified OSM campus boundary walls (with road/gate openings) and interior ground polygons for Unity."""

from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any

from shapely.geometry import LineString, Point, Polygon, box
from shapely.ops import substring, unary_union

from src.config import DATA_DIR, PROJECT_ROOT
from src.coordinate_converter import CoordinateConverter
from src.prepare_unity_assets import _triangulate_poly_in_unity_xz

STREAMING_DIR = PROJECT_ROOT / "RoadMemory3D" / "Assets" / "StreamingAssets"


def _cut_gaps_from_ring(ring_pts: list[tuple[float, float]], gap_centers: list[tuple[float, float, float]]) -> list[list[dict[str, float]]]:
    """Split a closed boundary ring into continuous wall polylines, leaving clean openings at verified roads/gates."""
    line = LineString(ring_pts)
    total_len = line.length
    if total_len < 1.0:
        return []

    blocked_intervals: list[tuple[float, float]] = []
    for gx, gz, half_gap in gap_centers:
        pt = Point(gx, gz)
        if line.distance(pt) > half_gap + 4.0:
            continue
        proj = line.project(pt)
        start = proj - half_gap
        end = proj + half_gap
        if start < 0.0:
            blocked_intervals.append((0.0, end))
            blocked_intervals.append((total_len + start, total_len))
        elif end > total_len:
            blocked_intervals.append((start, total_len))
            blocked_intervals.append((0.0, end - total_len))
        else:
            blocked_intervals.append((start, end))

    # Merge overlapping blocked intervals
    blocked_intervals.sort()
    merged: list[tuple[float, float]] = []
    for s, e in blocked_intervals:
        if not merged or s > merged[-1][1]:
            merged.append((s, e))
        else:
            merged[-1] = (merged[-1][0], max(merged[-1][1], e))

    # Invert blocked intervals to get wall intervals
    wall_intervals: list[tuple[float, float]] = []
    cursor = 0.0
    for s, e in merged:
        if s > cursor + 0.8:
            wall_intervals.append((cursor, s))
        cursor = max(cursor, e)
    if cursor < total_len - 0.8:
        wall_intervals.append((cursor, total_len))

    segments: list[list[dict[str, float]]] = []
    for s, e in wall_intervals:
        sub = substring(line, s, e)
        coords = list(sub.coords)
        if len(coords) >= 2:
            segments.append([{"x_m": round(float(x), 4), "z_m": round(float(z), 4)} for x, z in coords])
    return segments


def export_campus_boundary_unity() -> dict[str, Any]:
    with (STREAMING_DIR / "campus_master_metadata.json").open("r", encoding="utf-8") as f:
        meta = json.load(f)["coordinate_system"]
    cc = CoordinateConverter(origin_lat=meta["origin_lat"], origin_lon=meta["origin_lon"])

    with (DATA_DIR / "vit_raw_campus_boundary.geojson").open("r", encoding="utf-8") as f:
        cb = json.load(f)
    with (STREAMING_DIR / "road_master.json").open("r", encoding="utf-8") as f:
        road_segments = json.load(f)["road_segments"]
    with (STREAMING_DIR / "vit_open_grounds_unity.json").open("r", encoding="utf-8") as f:
        og_root = json.load(f)
    with (STREAMING_DIR / "vit_infrastructure_unity.json").open("r", encoding="utf-8") as f:
        infra_root = json.load(f)

    geom = cb["features"][0]["geometry"]
    raw_polys = geom["coordinates"] if geom["type"] == "MultiPolygon" else [geom["coordinates"]]

    # Collect all verified gap locations (x, z, half_gap_m)
    gap_centers: list[tuple[float, float, float]] = []

    # Main Gate 5-Tower Portal opening (-15.8m..+15.8m) along POLY_0 south boundary;
    # wall connects seamlessly into OuterWest (-15.8m) and OuterEast (+15.8m) pillars.
    gap_centers.append((0.0, -178.56, 15.8))    # Main Gate 5-Tower Portal opening on boundary
    gap_centers.append((-10.0, -177.2, 5.5))    # Main Gate Entry approach
    gap_centers.append((9.0, -179.8, 5.5))      # Main Gate Exit approach

    # Gate 1A on Chandra Avenue
    gap_centers.append((-64.5, -176.3, 5.5))

    # Named gate structures (e.g., 3A Gate)
    for gs in og_root.get("gate_structures", []):
        gap_centers.append((float(gs["unity_x_m"]), float(gs["unity_z_m"]), 6.0))

    # OSM barrier=gate points
    for pt in infra_root.get("streetlights_safety", {}).get("points", []):
        if "gate" in str(pt.get("subtype", "")).lower():
            gap_centers.append((float(pt["x_m"]), float(pt["z_m"]), 5.0))

    # Verified underground subway trench footprints (S1: PRP-S/T, S2: TT Tunnel, S3: SMV) in Unity XZ
    s1_trench = LineString([(1012.0, 238.5), (1008.0, 324.5)]).buffer(14.5, cap_style=2)
    s2_trench = LineString([(485.7, 159.5), (485.7, 201.0)]).buffer(6.8, cap_style=2)
    s3_trench = LineString([(264.5, 121.0), (259.5, 196.0)]).buffer(8.5, cap_style=2)
    trench_union_xz = unary_union([s1_trench, s2_trench, s3_trench])

    def _xz_poly_to_wgs84(poly_xz: Polygon) -> Polygon:
        ext = [cc.unity_xz_to_latlon(x, z)[::-1] for x, z in poly_xz.exterior.coords]
        holes = [[cc.unity_xz_to_latlon(x, z)[::-1] for x, z in r.coords] for r in poly_xz.interiors]
        return Polygon(ext, holes)

    # Every mapped drivable road & subway crossing on each boundary polygon
    wall_segments: list[dict[str, Any]] = []
    interior_polygons: list[dict[str, Any]] = []

    for idx, poly_coords in enumerate(raw_polys):
        ring_xz = [cc.latlon_to_unity_xz(c[1], c[0]) for c in poly_coords[0]]
        poly = Polygon(ring_xz)
        bline = poly.boundary

        poly_gaps = list(gap_centers)
        for s in road_segments:
            rtype = str(s.get("road_type", ""))
            half_w = 2.6 if rtype in ("footway", "path", "steps") else 5.2
            ls = LineString([(w["x_m"], w["z_m"]) for w in s["waypoints"]])
            if bline.intersects(ls):
                inter = bline.intersection(ls)
                pts = [inter] if inter.geom_type == "Point" else list(getattr(inter, "geoms", []))
                for p in pts:
                    if p.geom_type == "Point":
                        poly_gaps.append((float(p.x), float(p.y), half_w))

        segs = _cut_gaps_from_ring(ring_xz, poly_gaps)
        for s_idx, pts in enumerate(segs):
            wall_segments.append({
                "wall_id": f"BOUNDARY_{idx}_{s_idx}",
                "campus_zone": "South_Academic_Campus" if idx == 0 else "North_Hostel_Campus",
                "points": pts,
            })

        # Cut S1 & S3 open subway trenches out of campus interior turf
        poly_cut = poly.difference(trench_union_xz)
        sub_polys = [poly_cut] if poly_cut.geom_type == "Polygon" else [g for g in getattr(poly_cut, "geoms", []) if g.geom_type == "Polygon"]
        for sp_idx, sub_p in enumerate(sub_polys):
            wgs84_poly = _xz_poly_to_wgs84(sub_p)
            verts_dicts, tris = _triangulate_poly_in_unity_xz(wgs84_poly, cc)
            interior_polygons.append({
                "zone_id": f"CAMPUS_ZONE_{idx}_{sp_idx}",
                "name": "South Academic Campus" if idx == 0 else "North Hostel Campus",
                "roof_vertices": verts_dicts,
                "roof_triangles": [int(t) for t in tris],
            })

    # Exterior ground plane covering campus + Katpadi Junction with S1 & S3 trenches cut out
    ext_box_xz = box(-2200.0, -1200.0, 2200.0, 1400.0).difference(trench_union_xz)
    ext_wgs84 = _xz_poly_to_wgs84(ext_box_xz)
    ext_verts, ext_tris = _triangulate_poly_in_unity_xz(ext_wgs84, cc)
    exterior_ground = {
        "zone_id": "EXTERIOR_GROUND_WITH_TRENCHES",
        "name": "Exterior Terrain",
        "roof_vertices": ext_verts,
        "roof_triangles": [int(t) for t in ext_tris],
    }

    payload = {
        "source": "data/vit_raw_campus_boundary.geojson",
        "wall_segment_count": len(wall_segments),
        "zone_count": len(interior_polygons),
        "wall_segments": wall_segments,
        "interior_polygons": interior_polygons,
        "exterior_ground": exterior_ground,
    }
    out_path = STREAMING_DIR / "vit_campus_boundary_unity.json"
    with out_path.open("w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2)
    return payload


if __name__ == "__main__":
    res = export_campus_boundary_unity()
    print(f"Exported {res['wall_segment_count']} boundary wall segments and {res['zone_count']} interior campus zones.")
