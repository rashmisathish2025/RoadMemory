"""Generate 60 simulated, road-aligned 3D hazard placements covering all 30 hazard types across VIT campus."""

from __future__ import annotations

import json
import math
import random
from pathlib import Path
from typing import Any

from shapely.geometry import Point, Polygon

from src.config import OUTPUT_DIR, PROJECT_ROOT
from src.coordinate_converter import CoordinateConverter

STREAMING_DIR = PROJECT_ROOT / "RoadMemory3D" / "Assets" / "StreamingAssets"

# (hazard_type, display_name, category, is_dynamic, severity, risk_range, lateral_offset_factor)
HAZARD_CATALOG: list[tuple[str, str, str, bool, str, tuple[float, float], float]] = [
    # A. Road surface damage
    ("pothole", "Pothole", "Road Surface Damage", False, "HIGH", (0.62, 0.78), 0.20),
    ("road_cracks", "Road Cracks", "Road Surface Damage", False, "MEDIUM", (0.38, 0.55), 0.00),
    ("uneven_road_surface", "Uneven Road Surface", "Road Surface Damage", False, "MEDIUM", (0.40, 0.58), 0.10),
    ("road_depression_rutting", "Road Depression & Rutting", "Road Surface Damage", False, "MEDIUM", (0.42, 0.60), 0.25),
    ("broken_road_edges", "Broken Road Edges", "Road Surface Damage", False, "LOW", (0.20, 0.34), 0.45),
    ("loose_gravel_debris", "Loose Gravel & Debris", "Road Surface Damage", False, "LOW", (0.22, 0.35), 0.30),
    # B. Physical obstacles
    ("fallen_branches_trees", "Fallen Branches / Tree", "Physical Obstacles", True, "HIGH", (0.65, 0.82), 0.35),
    ("construction_materials", "Construction Materials", "Physical Obstacles", True, "HIGH", (0.68, 0.84), 0.30),
    ("broken_down_vehicle", "Broken-Down Vehicle", "Physical Obstacles", True, "HIGH", (0.66, 0.80), 0.28),
    ("improperly_parked_vehicle", "Improperly Parked Vehicle", "Physical Obstacles", True, "MEDIUM", (0.44, 0.59), 0.38),
    ("fallen_objects_debris", "Fallen Objects & Debris", "Physical Obstacles", True, "MEDIUM", (0.45, 0.60), 0.22),
    ("road_barricades_closures", "Road Barricade / Closure", "Physical Obstacles", True, "CRITICAL", (0.85, 0.96), 0.00),
    # C. Water and weather hazards
    ("waterlogging_puddles", "Waterlogging & Puddle", "Water & Weather", False, "MEDIUM", (0.40, 0.56), 0.25),
    ("flooded_road_section", "Flooded Road Section", "Water & Weather", False, "CRITICAL", (0.86, 0.97), 0.00),
    ("slippery_wet_road", "Slippery Wet Road Surface", "Water & Weather", False, "HIGH", (0.60, 0.74), 0.00),
    ("mud_silt_deposits", "Mud & Silt Deposits", "Water & Weather", False, "MEDIUM", (0.36, 0.52), 0.32),
    # D. Road infrastructure hazards
    ("damaged_missing_manhole", "Damaged / Missing Manhole", "Road Infrastructure", False, "CRITICAL", (0.84, 0.95), 0.18),
    ("open_roadside_drain", "Open Roadside Drain", "Road Infrastructure", False, "HIGH", (0.64, 0.79), 0.48),
    ("damaged_speed_breaker", "Damaged Speed Breaker", "Road Infrastructure", False, "MEDIUM", (0.42, 0.58), 0.00),
    ("damaged_road_divider", "Damaged Road Divider", "Road Infrastructure", False, "HIGH", (0.62, 0.76), 0.00),
    ("damaged_missing_traffic_sign", "Damaged / Missing Traffic Sign", "Road Infrastructure", False, "LOW", (0.18, 0.32), 0.52),
    ("faded_lane_markings", "Faded Road Lane Markings", "Road Infrastructure", False, "LOW", (0.15, 0.28), 0.00),
    # E. Visibility and traffic hazards
    ("poor_street_lighting", "Poor Street Lighting", "Visibility & Traffic", False, "MEDIUM", (0.40, 0.55), 0.52),
    ("blind_turn_sharp_curve", "Blind Turn / Sharp Curve", "Visibility & Traffic", False, "HIGH", (0.65, 0.80), 0.45),
    ("poor_visibility_fog_smoke", "Poor Visibility (Fog / Smoke)", "Visibility & Traffic", True, "HIGH", (0.68, 0.84), 0.00),
    ("traffic_signal_malfunction", "Traffic Signal Malfunction", "Visibility & Traffic", True, "CRITICAL", (0.85, 0.96), 0.50),
    ("pedestrian_crossing_poor_vis", "Low-Visibility Pedestrian Crossing", "Visibility & Traffic", False, "MEDIUM", (0.45, 0.60), 0.00),
    ("unexpected_traffic_congestion", "Unexpected Traffic Congestion", "Visibility & Traffic", True, "HIGH", (0.64, 0.78), 0.00),
    ("animals_crossing_roads", "Animals Crossing Road", "Visibility & Traffic", True, "HIGH", (0.62, 0.76), 0.15),
    ("pedestrians_entering_roads", "Pedestrians Entering Road", "Visibility & Traffic", True, "CRITICAL", (0.82, 0.94), 0.25),
]


def _road_elevation(cat: str) -> float:
    return {"main_road": 0.050, "internal_road": 0.042, "connecting_road": 0.038, "pedestrian_path": 0.032}.get(cat, 0.040)


def _road_width(seg: dict[str, Any]) -> float:
    rt = str(seg.get("road_type", "")).lower()
    if "primary" in rt or "trunk" in rt:
        return 7.0
    if "secondary" in rt or "tertiary" in rt:
        return 5.8
    if "residential" in rt or "unclassified" in rt:
        return 4.4
    if "service" in rt:
        return 3.5
    return 3.6


def generate_road_hazards() -> dict[str, Any]:
    with (STREAMING_DIR / "campus_master_metadata.json").open("r", encoding="utf-8") as f:
        meta = json.load(f)["coordinate_system"]
    cc = CoordinateConverter(origin_lat=meta["origin_lat"], origin_lon=meta["origin_lon"])

    with (STREAMING_DIR / "road_master.json").open("r", encoding="utf-8") as f:
        road_segments = json.load(f)["road_segments"]
    with (STREAMING_DIR / "vit_buildings_unity.json").open("r", encoding="utf-8") as f:
        buildings = json.load(f)["buildings"]
    with (STREAMING_DIR / "vit_infrastructure_unity.json").open("r", encoding="utf-8") as f:
        infra = json.load(f)

    # Build exclusion polygons for all buildings and VIT Lake
    exclusion_polys: list[Polygon] = []
    for b in buildings:
        fp = b.get("footprint", [])
        if len(fp) >= 3:
            exclusion_polys.append(Polygon([(p["x_m"], p["z_m"]) for p in fp]).buffer(1.2))
    for wp in infra.get("bridges_tunnels_drainage", {}).get("polygons", []):
        fp = wp.get("footprint", [])
        if len(fp) >= 3:
            exclusion_polys.append(Polygon([(p["x_m"], p["z_m"]) for p in fp]).buffer(1.5))

    # Collect unique vehicle road candidates inside the core campus bounds
    seen_pairs: set[str] = set()
    candidates: list[dict[str, Any]] = []
    for seg in road_segments:
        if seg.get("road_category") == "pedestrian_path":
            continue
        wps = seg.get("waypoints", [])
        if len(wps) < 2 or float(seg.get("length_m", 0.0)) < 18.0:
            continue
        a = str(seg.get("start_node_id", ""))
        b = str(seg.get("end_node_id", ""))
        pair = f"{min(a, b)}|{max(a, b)}|{seg.get('road_type')}"
        if pair in seen_pairs:
            continue
        seen_pairs.add(pair)

        mid_i = len(wps) // 2
        p0 = wps[max(0, mid_i - 1)]
        p1 = wps[min(len(wps) - 1, mid_i)]
        mx = 0.5 * (float(p0["x_m"]) + float(p1["x_m"]))
        mz = 0.5 * (float(p0["z_m"]) + float(p1["z_m"]))
        # Keep inside core navigable campus area & away from underground subway trenches
        if not (-320.0 <= mx <= 1320.0 and -320.0 <= mz <= 680.0):
            continue
        if (992 <= mx <= 1030 and 236 <= mz <= 327) or (252 <= mx <= 272 and 120 <= mz <= 197) or (478 <= mx <= 494 and 158 <= mz <= 202):
            continue

        dx = float(p1["x_m"]) - float(p0["x_m"])
        dz = float(p1["z_m"]) - float(p0["z_m"])
        seg_len = math.hypot(dx, dz)
        if seg_len < 0.5:
            continue

        pt = Point(mx, mz)
        if any(poly.contains(pt) for poly in exclusion_polys):
            continue

        candidates.append({
            "seg": seg,
            "mx": mx,
            "mz": mz,
            "dx": dx / seg_len,
            "dz": dz / seg_len,
            "width": _road_width(seg),
            "elev": _road_elevation(str(seg.get("road_category", "internal_road"))),
        })

    rng = random.Random(20261207)
    rng.shuffle(candidates)

    # Identify busy "problem corridors" (35% of roads get higher hazard concentration)
    corridor_candidates = candidates[: max(1, len(candidates) // 3)]

    hazards: list[dict[str, Any]] = []
    placed_coords: list[tuple[float, float]] = []

    # Place 7 simulated instances of each of the 30 hazard types = 210 hazards total
    # with realistic non-uniform density (problem corridors + junction clusters + quieter stretches)
    hazard_seq = 1
    for copy_idx in range(7):
        pool = corridor_candidates if (copy_idx % 2 == 1) else candidates
        min_spacing = 12.0 if (copy_idx % 2 == 1) else 22.0
        for h_type, h_name, cat, is_dyn, sev, (r_lo, r_hi), lat_factor in HAZARD_CATALOG:
            chosen = None
            for cand in pool:
                if any(math.hypot(cand["mx"] - px, cand["mz"] - pz) < min_spacing for px, pz in placed_coords):
                    continue
                chosen = cand
                break
            if chosen is None:
                for cand in candidates:
                    if any(math.hypot(cand["mx"] - px, cand["mz"] - pz) < 10.0 for px, pz in placed_coords):
                        continue
                    chosen = cand
                    break
            if chosen is None:
                continue

            # Add slight longitudinal jitter along the road tangent so spacing is never uniform
            jitter_along = rng.uniform(-5.5, 5.5)
            base_x = chosen["mx"] + chosen["dx"] * jitter_along
            base_z = chosen["mz"] + chosen["dz"] * jitter_along

            # Compute right vector in XZ: (dz, -dx)
            rx = chosen["dz"]
            rz = -chosen["dx"]
            sign = 1.0 if (hazard_seq % 2 == 0) else -1.0
            lat_off = sign * lat_factor * (chosen["width"] * 0.5)
            hx = round(base_x + rx * lat_off, 4)
            hz = round(base_z + rz * lat_off, 4)

            # Verify offset position still avoids buildings & water
            if any(poly.contains(Point(hx, hz)) for poly in exclusion_polys):
                hx, hz = round(chosen["mx"], 4), round(chosen["mz"], 4)

            lat, lon = cc.unity_xz_to_latlon(hx, hz)
            yaw_deg = round(math.degrees(math.atan2(chosen["dx"], chosen["dz"])), 2)
            risk_score = round(rng.uniform(r_lo, r_hi), 3)

            hazards.append({
                "hazard_id": f"HAZ_{hazard_seq:03d}",
                "hazard_type": h_type,
                "display_name": h_name,
                "category": cat,
                "is_dynamic": is_dyn,
                "latitude": round(lat, 7),
                "longitude": round(lon, 7),
                "unity_x_m": hx,
                "unity_y_m": round(chosen["elev"], 4),
                "unity_z_m": hz,
                "yaw_deg": yaw_deg,
                "road_segment_id": chosen["seg"]["road_segment_id"],
                "road_name": chosen["seg"].get("name", "UNKNOWN"),
                "severity": sev,
                "risk_score": risk_score,
                "status": "SIMULATED_ACTIVE",
                "is_simulated": True,
            })
            placed_coords.append((hx, hz))
            hazard_seq += 1

    payload = {
        "schema_version": "1.0.0",
        "source": "Simulated along verified OSM road_master.json segments",
        "is_simulated": True,
        "total_hazards": len(hazards),
        "hazard_types_count": len(HAZARD_CATALOG),
        "hazards": hazards,
    }

    for out_p in (STREAMING_DIR / "road_hazards_unity.json", OUTPUT_DIR / "road_hazards_simulated.json"):
        with out_p.open("w", encoding="utf-8") as f:
            json.dump(payload, f, indent=2)

    return payload


if __name__ == "__main__":
    res = generate_road_hazards()
    print(f"Generated {res['total_hazards']} simulated hazards across {res['hazard_types_count']} types.")
