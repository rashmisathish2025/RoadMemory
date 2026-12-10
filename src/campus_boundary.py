"""Verified VIT Vellore campus spatial boundary utilities.

Source of truth: data/vit_raw_campus_boundary.geojson (OSM campus boundary relation/polygon).
"""
from __future__ import annotations

import json
from functools import lru_cache
from pathlib import Path
from typing import Iterable

from shapely.geometry import Point, Polygon, shape
from shapely.ops import unary_union

from src.coordinate_converter import CoordinateConverter

ROOT = Path(__file__).resolve().parents[1]
BOUNDARY_GEOJSON = ROOT / "data" / "vit_raw_campus_boundary.geojson"
ROAD_MASTER_JSON = ROOT / "RoadMemory3D" / "Assets" / "StreamingAssets" / "road_master.json"
UNITY_BOUNDARY_OUT = ROOT / "RoadMemory3D" / "Assets" / "StreamingAssets" / "vit_campus_polygon_unity.json"


@lru_cache(maxsize=1)
def get_campus_polygons(buffer_m: float = 3.0):
    """Return (wgs84_polygon, unity_xz_polygon, xz_rings) from data/vit_raw_campus_boundary.geojson."""
    gj = json.loads(BOUNDARY_GEOJSON.read_text(encoding="utf-8"))
    conv = CoordinateConverter()

    wgs_polys = []
    xz_polys = []
    xz_rings = []
    for feat in gj.get("features", []):
        g = shape(feat["geometry"])
        parts = list(g.geoms) if g.geom_type == "MultiPolygon" else ([g] if g.geom_type == "Polygon" else [])
        for sp in parts:
            wgs_polys.append(sp)
            ring_xz = [conv.latlon_to_unity_xz(lat, lon) for lon, lat in sp.exterior.coords]
            xz_polys.append(Polygon(ring_xz))
            xz_rings.append([{"x_m": x, "z_m": z} for x, z in ring_xz])

    wgs_union = unary_union(wgs_polys)
    xz_union = unary_union(xz_polys).buffer(buffer_m)
    return wgs_union, xz_union, xz_rings


def is_xz_inside_campus(x_m: float, z_m: float) -> bool:
    _, xz_union, _ = get_campus_polygons()
    return bool(xz_union.contains(Point(float(x_m), float(z_m))))


def is_latlon_inside_campus(lat: float, lon: float) -> bool:
    conv = CoordinateConverter()
    x_m, z_m = conv.latlon_to_unity_xz(float(lat), float(lon))
    return is_xz_inside_campus(x_m, z_m)


def is_segment_inside_campus(seg: dict) -> bool:
    wps = seg.get("waypoints") or []
    if not wps:
        return False
    return all(is_xz_inside_campus(w["x_m"], w["z_m"]) for w in wps)


@lru_cache(maxsize=1)
def get_campus_segment_ids() -> frozenset[str]:
    if not ROAD_MASTER_JSON.exists():
        return frozenset()
    data = json.loads(ROAD_MASTER_JSON.read_text(encoding="utf-8"))
    return frozenset(
        s["road_segment_id"]
        for s in data.get("road_segments", [])
        if is_segment_inside_campus(s)
    )


def export_unity_campus_boundary() -> Path:
    _, xz_union, xz_rings = get_campus_polygons()
    seg_ids = sorted(get_campus_segment_ids())
    minx, minz, maxx, maxz = xz_union.bounds
    payload = {
        "source": "data/vit_raw_campus_boundary.geojson",
        "bounds_xz_m": {
            "min_x": round(minx, 2),
            "min_z": round(minz, 2),
            "max_x": round(maxx, 2),
            "max_z": round(maxz, 2),
        },
        "campus_segment_count": len(seg_ids),
        "campus_segment_ids": seg_ids,
        "polygon_rings": xz_rings,
    }
    UNITY_BOUNDARY_OUT.parent.mkdir(parents=True, exist_ok=True)
    UNITY_BOUNDARY_OUT.write_text(json.dumps(payload, indent=2), encoding="utf-8")
    return UNITY_BOUNDARY_OUT


if __name__ == "__main__":
    out = export_unity_campus_boundary()
    print(f"Exported {out} with {len(get_campus_segment_ids())} verified campus segments.")
