"""YOLO inference service (Unity -> YOLO -> backend). Run on port 8001:

    uvicorn src.yolo.service:app --port 8001

Unity POSTs one camera frame (multipart) plus the simulated telemetry; the service runs real
detector inference, builds detection events and forwards them to the backend's POST /report.
Environment: ROADMEMORY_BACKEND_URL (default http://127.0.0.1:8000), ROADMEMORY_FORWARD=0 to disable
forwarding, ROADMEMORY_YOLO_WEIGHTS to point at trained weights, ROADMEMORY_DETECTOR=auto|yolo|fallback.
"""

from __future__ import annotations

import json
import os
from typing import Optional

import cv2
import numpy as np
from fastapi import FastAPI, File, Form, HTTPException, UploadFile

from src.yolo.detector import get_detector
from src.yolo.pipeline import BACKEND_URL, VehicleContext, process_frame
from src.yolo.schema import CLASS_NAMES

app = FastAPI(title="RoadMemory YOLO Hazard Detection Service (SIMULATED frames)")
_detector = None


def detector():
    global _detector
    if _detector is None:
        _detector = get_detector(os.environ.get("ROADMEMORY_DETECTOR", "auto"))
    return _detector


@app.get("/health")
def health():
    d = detector()
    return {"status": "ok", "detector_backend": d.backend, "classes": CLASS_NAMES, "backend_url": BACKEND_URL}


@app.post("/detect")
async def detect(
    file: UploadFile = File(..., description="camera frame (JPEG/PNG) rendered by Unity"),
    vehicle_id: str = Form(...),
    timestamp: str = Form(...),
    latitude: float = Form(...),
    longitude: float = Form(...),
    heading_deg: Optional[float] = Form(None),
    speed_kmh: float = Form(0.0),
    road_segment_id: Optional[str] = Form(None),
    imu_json: Optional[str] = Form(None, description='e.g. {"accel_x":0.1,"accel_y":0,"accel_z":9.8}'),
    forward: bool = Form(True, description="forward events to the backend /report"),
):
    data = np.frombuffer(await file.read(), np.uint8)
    image = cv2.imdecode(data, cv2.IMREAD_COLOR)
    if image is None:
        raise HTTPException(status_code=400, detail="could not decode image")
    try:
        imu = json.loads(imu_json) if imu_json else None
    except json.JSONDecodeError:
        raise HTTPException(status_code=400, detail="imu_json is not valid JSON")
    ctx = VehicleContext(vehicle_id, timestamp, latitude, longitude, heading_deg, speed_kmh, road_segment_id, imu)
    do_forward = forward and os.environ.get("ROADMEMORY_FORWARD", "1") != "0"
    return process_frame(image, ctx, detector(), BACKEND_URL if do_forward else None)
