"""Frame -> detections -> detection events -> backend POST /report (Person 2 -> Person 3)."""

from __future__ import annotations

import os
from dataclasses import dataclass, field
from typing import Any

import numpy as np
import requests

from src.yolo.detector import Detection, Detector
from src.yolo.geo import CameraModel, locate_hazard

BACKEND_URL = os.environ.get("ROADMEMORY_BACKEND_URL", "http://127.0.0.1:8000")


@dataclass
class VehicleContext:
    """Simulated telemetry that arrives with each camera frame."""

    vehicle_id: str
    timestamp: str
    latitude: float
    longitude: float
    heading_deg: float | None = None
    speed_kmh: float = 0.0
    road_segment_id: str | None = None
    imu_raw: dict[str, float] | None = None
    extra: dict[str, Any] = field(default_factory=dict)


def build_events(dets: list[Detection], ctx: VehicleContext, backend_name: str,
                 cam: CameraModel = CameraModel(), min_confidence: float = 0.0) -> list[dict[str, Any]]:
    """Turn detections into the event dict in the team contract (adds location + context)."""
    events = []
    for d in dets:
        if d.confidence < min_confidence:
            continue
        lat, lon, fwd = ctx.latitude, ctx.longitude, None
        if ctx.heading_deg is not None:
            lat, lon, fwd = locate_hazard(ctx.latitude, ctx.longitude, ctx.heading_deg, d.bbox_xyxy, cam)
            lat, lon, fwd = round(lat, 7), round(lon, 7), round(fwd, 2)
        events.append(
            {
                "vehicle_id": ctx.vehicle_id,
                "hazard_type": d.hazard_type,
                "confidence": round(float(d.confidence), 4),
                "bounding_box": d.bbox_xyxy,
                "latitude": lat,
                "longitude": lon,
                "estimated_distance_ahead_m": fwd,
                "road_segment_id": ctx.road_segment_id,
                "speed_kmh": ctx.speed_kmh,
                "imu_raw": ctx.imu_raw,
                "timestamp": ctx.timestamp,
                "detector_backend": backend_name,
                "simulated": True,
            }
        )
    return events


def to_report_payload(event: dict[str, Any]) -> dict[str, Any]:
    """Keep exactly the fields that main.py::Report accepts (drops None values)."""
    keys = ("vehicle_id", "hazard_type", "confidence", "latitude", "longitude",
            "road_segment_id", "imu_raw", "speed_kmh", "timestamp")
    return {k: event[k] for k in keys if event.get(k) is not None}


def post_report(event: dict[str, Any], backend_url: str = BACKEND_URL, timeout: float = 5.0) -> dict[str, Any]:
    """POST one event to the backend. Never raises: returns {'error': ...} if the backend is down."""
    try:
        r = requests.post(f"{backend_url}/report", json=to_report_payload(event), timeout=timeout)
        r.raise_for_status()
        return r.json()
    except Exception as exc:
        return {"error": str(exc)}


def process_frame(image_bgr: np.ndarray, ctx: VehicleContext, detector: Detector,
                  backend_url: str | None = BACKEND_URL, min_confidence: float = 0.0,
                  cam: CameraModel = CameraModel()) -> dict[str, Any]:
    """Run detection on one frame and (optionally) forward every event to the backend."""
    events = build_events(detector.detect(image_bgr), ctx, detector.backend, cam, min_confidence)
    forwarded = [post_report(e, backend_url) for e in events] if backend_url else []
    return {"detector_backend": detector.backend, "events": events, "backend_responses": forwarded}
