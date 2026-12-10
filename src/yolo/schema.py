"""Shared constants and the detection-event contract (Person 2 -> Person 3 backend)."""

from __future__ import annotations

# Class order is the YOLO class-id order. Do not reorder after training.
CLASS_NAMES: list[str] = [
    "pothole",
    "speed_breaker",
    "road_crack",
    "waterlogging",
    "uneven_surface",
]
CLASS_ID = {name: i for i, name in enumerate(CLASS_NAMES)}

# Frame geometry used by src/virtual_sensors.py::VirtualCamera (and expected from Unity).
IMG_W = 640
IMG_H = 480

# Default model location (relative to repo root) used by the detector factory.
DEFAULT_WEIGHTS = "model/yolo_hazard.pt"

# Fields of the JSON event sent to the backend POST /report (see main.py::Report).
REPORT_FIELDS = (
    "vehicle_id",
    "hazard_type",
    "confidence",
    "latitude",
    "longitude",
    "road_segment_id",
    "imu_raw",
    "speed_kmh",
    "timestamp",
)
