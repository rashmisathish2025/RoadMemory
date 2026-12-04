"""Virtual vehicle movement and synchronized sensor-driven hazard event simulation."""

from __future__ import annotations

import math
from datetime import datetime, timedelta, timezone
from pathlib import Path
from typing import Any

import geopandas as gpd
import networkx as nx
import pandas as pd

from src.config import CAMERA_FRAMES_DIR
from src.coordinate_converter import CoordinateConverter
from src.virtual_sensors import VirtualCamera, VirtualGPS, VirtualMPU6050


def _build_drivable_subgraph(road_graph: nx.MultiDiGraph) -> nx.DiGraph:
    """Build a simplified weighted DiGraph of drivable campus roads for route planning."""
    drivable = nx.DiGraph()
    for u, v, data in road_graph.edges(data=True):
        if data.get("road_category") == "pedestrian_path":
            continue
        length_m = float(data.get("length_m", 10.0))
        seg_id = str(data.get("road_segment_id", ""))
        if not drivable.has_edge(u, v) or length_m < drivable[u][v]["length_m"]:
            drivable.add_edge(u, v, length_m=length_m, road_segment_id=seg_id)
        if not bool(data.get("oneway", False)):
            if not drivable.has_edge(v, u) or length_m < drivable[v][u]["length_m"]:
                drivable.add_edge(v, u, length_m=length_m, road_segment_id=seg_id)
    return drivable


def _select_vehicle_routes(
    road_graph: nx.MultiDiGraph,
    roads_gdf: gpd.GeoDataFrame,
    hazards_gdf: gpd.GeoDataFrame,
    num_vehicles: int = 3,
) -> list[tuple[str, list[dict[str, Any]]]]:
    """Plan connected campus routes for virtual vehicles passing through hazard-bearing segments."""
    drivable = _build_drivable_subgraph(road_graph)
    if drivable.number_of_nodes() < 2:
        raise ValueError("Drivable road graph has insufficient nodes for vehicle routing.")

    # Map road_segment_id -> edge endpoints & geometry
    seg_lookup = roads_gdf.set_index("road_segment_id").to_dict(orient="index")
    hazard_segs = list(dict.fromkeys(hazards_gdf["road_segment_id"].astype(str).tolist()))

    largest_scc = max(nx.strongly_connected_components(drivable), key=len)
    scc_nodes = sorted(largest_scc)

    # Pick anchor nodes on hazard-bearing segments inside the largest strongly connected component
    anchor_nodes: list[str] = []
    for seg_id in hazard_segs:
        info = seg_lookup.get(seg_id)
        if not info:
            continue
        u, v = str(info["start_node_id"]), str(info["end_node_id"])
        if u in largest_scc and v in largest_scc:
            if u not in anchor_nodes:
                anchor_nodes.append(u)
            if len(anchor_nodes) >= num_vehicles * 4:
                break

    if len(anchor_nodes) < num_vehicles * 2:
        step = max(1, len(scc_nodes) // (num_vehicles * 3))
        anchor_nodes = scc_nodes[::step][: num_vehicles * 3]

    routes: list[tuple[str, list[dict[str, Any]]]] = []
    for idx in range(num_vehicles):
        veh_id = f"VEH_{idx + 1:02d}"
        waypoints_chain = [
            anchor_nodes[(idx * 3 + k) % len(anchor_nodes)] for k in range(4)
        ]

        node_path: list[str] = []
        for a, b in zip(waypoints_chain[:-1], waypoints_chain[1:]):
            if a == b:
                continue
            try:
                sub_path = nx.shortest_path(drivable, a, b, weight="length_m")
                if node_path:
                    node_path.extend(sub_path[1:])
                else:
                    node_path.extend(sub_path)
            except nx.NetworkXNoPath:
                continue

        # Convert node path into ordered edge steps (cap at ~18 segments per vehicle for fast runtime)
        edge_steps: list[dict[str, Any]] = []
        for u, v in zip(node_path[:-1], node_path[1:]):
            edge_data = drivable[u][v]
            seg_id = str(edge_data["road_segment_id"])
            seg_info = seg_lookup.get(seg_id)
            if not seg_info:
                continue
            coords = list(seg_info["geometry"].coords)
            if str(seg_info["start_node_id"]) != u:
                coords = list(reversed(coords))
            edge_steps.append(
                {
                    "road_segment_id": seg_id,
                    "length_m": float(seg_info["length_m"]),
                    "coords": coords,
                }
            )
            if len(edge_steps) >= 18:
                break

        if edge_steps:
            routes.append((veh_id, edge_steps))

    if not routes:
        raise RuntimeError("Could not plan any valid drivable routes for virtual vehicles.")
    return routes


def simulate_vehicles_and_sensors(
    road_graph: nx.MultiDiGraph,
    roads_gdf: gpd.GeoDataFrame,
    hazards_gdf: gpd.GeoDataFrame,
    converter: CoordinateConverter | None = None,
    camera_dir: Path = CAMERA_FRAMES_DIR,
    num_vehicles: int = 3,
    dt_seconds: float = 0.5,
) -> dict[str, Any]:
    """Run synchronized GPS, MPU6050, and VirtualCamera simulation for virtual vehicles."""
    conv = converter or CoordinateConverter()
    routes = _select_vehicle_routes(road_graph, roads_gdf, hazards_gdf, num_vehicles=num_vehicles)

    hazards_records = hazards_gdf.to_dict(orient="records")
    sensor_rows: list[dict[str, Any]] = []
    sensor_events: list[dict[str, Any]] = []
    captured_frames: list[Path] = []

    base_time = datetime(2026, 12, 2, 10, 0, 0, tzinfo=timezone.utc)
    event_counter = 0

    for v_idx, (veh_id, edge_steps) in enumerate(routes):
        gps = VirtualGPS(vehicle_id=veh_id, seed=100 + v_idx)
        imu = VirtualMPU6050(seed=200 + v_idx)
        cam = VirtualCamera(vehicle_id=veh_id, output_dir=camera_dir)

        speed_mps = 6.5 + (v_idx * 0.6)  # ~23-28 km/h campus driving speed
        sim_time = base_time + timedelta(minutes=v_idx * 5)
        last_cam_time = sim_time - timedelta(seconds=10)
        last_frame_path: Path | None = None
        crossed_hazards: set[str] = set()
        approached_cam_hazards: set[str] = set()

        for step in edge_steps:
            seg_id = step["road_segment_id"]
            # Convert polyline coords into Unity metric points
            pts_m = [conv.latlon_to_unity_xz(lat, lon) for lon, lat in step["coords"]]

            for (x0, z0), (x1, z1) in zip(pts_m[:-1], pts_m[1:]):
                seg_dx = x1 - x0
                seg_dz = z1 - z0
                sub_len = math.hypot(seg_dx, seg_dz)
                if sub_len < 0.2:
                    continue

                # Heading: 0 deg = North (+Z), 90 deg = East (+X)
                heading_rad = math.atan2(seg_dx, seg_dz)
                heading_deg = math.degrees(heading_rad) % 360.0
                fwd_ux = seg_dx / sub_len
                fwd_uz = seg_dz / sub_len
                # Right-hand lateral unit vector
                right_ux = fwd_uz
                right_uz = -fwd_ux

                n_steps = max(1, int(math.ceil(sub_len / (speed_mps * dt_seconds))))
                for s_i in range(n_steps):
                    t_frac = s_i / n_steps
                    vx = x0 + seg_dx * t_frac
                    vz = z0 + seg_dz * t_frac
                    vlat, vlon = conv.unity_xz_to_latlon(vx, vz)
                    ts_iso = sim_time.isoformat()

                    # Evaluate relative position to all simulated ground-truth hazards
                    nearest_hazard: dict[str, Any] | None = None
                    nearest_dist = 999.0
                    visible_hazards: list[tuple[dict[str, Any], float, float]] = []

                    for h in hazards_records:
                        dx = float(h["unity_x_m"]) - vx
                        dz = float(h["unity_z_m"]) - vz
                        radial = math.hypot(dx, dz)
                        if radial < nearest_dist:
                            nearest_dist = radial
                            nearest_hazard = h

                        fwd_m = dx * fwd_ux + dz * fwd_uz
                        lat_m = dx * right_ux + dz * right_uz
                        if 1.5 <= fwd_m <= 24.0 and abs(lat_m) <= 3.5:
                            visible_hazards.append((h, fwd_m, lat_m))

                    gps_reading = gps.read(
                        timestamp=ts_iso,
                        latitude=vlat,
                        longitude=vlon,
                        unity_x_m=vx,
                        unity_z_m=vz,
                        speed_mps=speed_mps,
                        heading_deg=heading_deg,
                        road_segment_id=seg_id,
                    )
                    imu_reading = imu.read(
                        speed_mps=speed_mps,
                        active_hazard=nearest_hazard,
                        distance_to_hazard_m=nearest_dist,
                    )

                    # Capture camera frame at regular 4s intervals OR on first clear hazard approach (~6-14m)
                    approach_trigger = any(
                        str(h["hazard_id"]) not in approached_cam_hazards and 4.0 <= fwd_m <= 14.0
                        for h, fwd_m, _ in visible_hazards
                    )
                    interval_trigger = (sim_time - last_cam_time).total_seconds() >= 4.0

                    if approach_trigger or interval_trigger:
                        last_frame_path = cam.capture(ts_iso, gps_reading, visible_hazards)
                        captured_frames.append(last_frame_path)
                        last_cam_time = sim_time
                        for h, fwd_m, _ in visible_hazards:
                            if fwd_m <= 16.0:
                                approached_cam_hazards.add(str(h["hazard_id"]))

                    sensor_rows.append(
                        {
                            "vehicle_id": veh_id,
                            "timestamp": ts_iso,
                            "latitude": gps_reading.latitude,
                            "longitude": gps_reading.longitude,
                            "unity_x_m": gps_reading.unity_x_m,
                            "unity_z_m": gps_reading.unity_z_m,
                            "speed_mps": gps_reading.speed_mps,
                            "speed_kmh": gps_reading.speed_kmh,
                            "heading_deg": gps_reading.heading_deg,
                            "road_segment_id": seg_id,
                            "accel_x": imu_reading.accel_x,
                            "accel_y": imu_reading.accel_y,
                            "accel_z": imu_reading.accel_z,
                            "gyro_x": imu_reading.gyro_x,
                            "gyro_y": imu_reading.gyro_y,
                            "gyro_z": imu_reading.gyro_z,
                            "camera_image_path": str(last_frame_path) if last_frame_path else "",
                        }
                    )

                    # Emit raw sensor-driven hazard event when vehicle crosses a hazard
                    if nearest_hazard is not None and nearest_dist <= 4.0:
                        hid = str(nearest_hazard["hazard_id"])
                        if hid not in crossed_hazards:
                            crossed_hazards.add(hid)
                            event_counter += 1
                            sensor_events.append(
                                {
                                    "event_id": f"EVT_{event_counter:04d}",
                                    "vehicle_id": veh_id,
                                    "timestamp": ts_iso,
                                    "latitude": gps_reading.latitude,
                                    "longitude": gps_reading.longitude,
                                    "speed_kmh": gps_reading.speed_kmh,
                                    "road_segment_id": seg_id,
                                    "camera_image_path": str(last_frame_path) if last_frame_path else "",
                                    "imu_raw": {
                                        "accel_x": imu_reading.accel_x,
                                        "accel_y": imu_reading.accel_y,
                                        "accel_z": imu_reading.accel_z,
                                        "gyro_x": imu_reading.gyro_x,
                                        "gyro_y": imu_reading.gyro_y,
                                        "gyro_z": imu_reading.gyro_z,
                                    },
                                    "detection_status": "pending_yolo_inference",
                                    "nearest_ground_truth_hazard_id_debug": hid,
                                }
                            )

                    sim_time += timedelta(seconds=dt_seconds)

    sensor_readings_df = pd.DataFrame(sensor_rows)
    return {
        "sensor_readings_df": sensor_readings_df,
        "sensor_events": sensor_events,
        "captured_frames": captured_frames,
        "vehicle_count": len(routes),
    }
