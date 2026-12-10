"""Image-box -> ground position for the simulated dashcam.

Inverts ``VirtualCamera._project_to_screen`` (a simple pinhole-like road model) to estimate how
far ahead, and how far to the right, a detected hazard lies, then offsets the vehicle's GPS fix.
The camera model is an explicit parameter set so it can be re-fitted for Unity's camera.
"""

from __future__ import annotations

import math
from dataclasses import dataclass

from src.yolo.schema import IMG_H, IMG_W


@dataclass(frozen=True)
class CameraModel:
    width: int = IMG_W
    height: int = IMG_H
    horizon_y: int = 175
    road_half_width_m: float = 3.5  # lateral metres mapped to the road edge in the simulated camera
    min_forward_m: float = 1.5
    max_forward_m: float = 28.0


def estimate_forward_lateral(bbox_xyxy: list[int], cam: CameraModel = CameraModel()) -> tuple[float, float]:
    """Return (forward_m, lateral_right_m) of the box's ground-contact point."""
    x1, y1, x2, y2 = bbox_xyxy
    cx, cy = (x1 + x2) / 2.0, (y1 + y2) / 2.0  # the simulator projects the hazard CENTRE to (cx, cy)
    dy = max(cy - cam.horizon_y, 1.0)
    forward = 2.2 * (cam.height - cam.horizon_y) / dy - 1.2
    forward = min(max(forward, cam.min_forward_m), cam.max_forward_m)
    half_px = 45 + (cy - cam.horizon_y) * 0.95
    lateral = (cx - cam.width / 2.0) / half_px * cam.road_half_width_m
    return forward, lateral


def offset_latlon(lat: float, lon: float, heading_deg: float, forward_m: float, lateral_m: float) -> tuple[float, float]:
    """Move (forward, right) metres from a GPS fix; heading 0=North, 90=East."""
    h = math.radians(heading_deg)
    east = forward_m * math.sin(h) + lateral_m * math.cos(h)
    north = forward_m * math.cos(h) - lateral_m * math.sin(h)
    dlat = north / 111_320.0
    dlon = east / (111_320.0 * math.cos(math.radians(lat)))
    return lat + dlat, lon + dlon


def locate_hazard(lat: float, lon: float, heading_deg: float, bbox_xyxy: list[int],
                  cam: CameraModel = CameraModel()) -> tuple[float, float, float]:
    """Return (hazard_lat, hazard_lon, forward_m)."""
    fwd, lat_m = estimate_forward_lateral(bbox_xyxy, cam)
    hl, ho = offset_latlon(lat, lon, heading_deg, fwd, lat_m)
    return hl, ho, fwd
