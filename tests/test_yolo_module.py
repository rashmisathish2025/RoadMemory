"""Tests for the Person 2 YOLO module (all inputs are SIMULATED frames)."""

import io
import random

import cv2
import numpy as np
from fastapi.testclient import TestClient
from PIL import Image

from src.virtual_sensors import GPSReading
from src.yolo import schema
from src.yolo.detector import OpenCVFallbackDetector, get_detector
from src.yolo.geo import estimate_forward_lateral, offset_latlon
from src.yolo.labelled_camera import LabelledVirtualCamera, yolo_label_lines
from src.yolo.pipeline import VehicleContext, build_events, to_report_payload


def _render(tmp_path, h_type="pothole", fwd=8.0, lat=1.0):
    cam = LabelledVirtualCamera("T", tmp_path)
    gps = GPSReading("T", "t", 12.97, 79.156, 0, 0, 7.0, 25.2, 90.0, "SEG")
    hz = [({"hazard_type": h_type, "width_m": 0.7, "length_m": 0.7}, fwd, lat)]
    path = cam.capture("0001", gps, hz)
    return path, cam.last_labels


def test_labels_are_exact_and_yolo_format(tmp_path):
    _, labels = _render(tmp_path)
    assert len(labels) == 1 and labels[0]["hazard_type"] == "pothole"
    line = yolo_label_lines(labels)[0].split()
    assert int(line[0]) == schema.CLASS_ID["pothole"]
    assert all(0.0 <= float(v) <= 1.0 for v in line[1:])


def test_geo_inverse_matches_simulator_projection(tmp_path):
    _, labels = _render(tmp_path, fwd=8.0, lat=1.0)
    fwd, lat = estimate_forward_lateral(labels[0]["bbox_xyxy"])
    assert abs(fwd - 8.0) < 0.6 and abs(lat - 1.0) < 0.2


def test_offset_heading_east_moves_longitude():
    la, lo = offset_latlon(12.97, 79.156, 90.0, 10.0, 0.0)
    assert lo > 79.156 and abs(la - 12.97) < 1e-6


def test_fallback_detects_rendered_pothole(tmp_path):
    path, _ = _render(tmp_path)
    dets = OpenCVFallbackDetector().detect(cv2.imread(str(path)))
    assert any(d.hazard_type == "pothole" for d in dets)


def test_empty_road_has_no_detections(tmp_path):
    cam = LabelledVirtualCamera("T", tmp_path)
    gps = GPSReading("T", "t", 12.97, 79.156, 0, 0, 7.0, 25.2, 0.0, "SEG")
    path = cam.capture("0002", gps, [])
    assert OpenCVFallbackDetector().detect(cv2.imread(str(path))) == []


def test_report_payload_matches_backend_contract(tmp_path):
    path, _ = _render(tmp_path)
    det = OpenCVFallbackDetector()
    ctx = VehicleContext("VEH_01", "2026-12-02T10:00:00+00:00", 12.97, 79.156, 90.0, 25.0, "SEG_1", {"accel_z": 9.8})
    events = build_events(det.detect(cv2.imread(str(path))), ctx, det.backend)
    assert events and events[0]["simulated"] is True and events[0]["detector_backend"] == "opencv_fallback"
    payload = to_report_payload(events[0])
    assert set(payload) <= set(schema.REPORT_FIELDS)
    assert {"vehicle_id", "hazard_type", "confidence", "latitude", "longitude"} <= set(payload)


def test_factory_falls_back_without_weights():
    assert get_detector("auto", weights="does/not/exist.pt").backend == "opencv_fallback"


def test_service_detect_endpoint(tmp_path, monkeypatch):
    monkeypatch.setenv("ROADMEMORY_FORWARD", "0")
    monkeypatch.setenv("ROADMEMORY_DETECTOR", "fallback")
    import src.yolo.service as svc

    svc._detector = None
    path, _ = _render(tmp_path)
    client = TestClient(svc.app)
    assert client.get("/health").json()["detector_backend"] == "opencv_fallback"
    with open(path, "rb") as f:
        r = client.post("/detect", files={"file": ("f.png", f, "image/png")},
                        data={"vehicle_id": "VEH_01", "timestamp": "t", "latitude": 12.97, "longitude": 79.156,
                              "heading_deg": 90, "speed_kmh": 25})
    body = r.json()
    assert r.status_code == 200 and body["events"][0]["hazard_type"] == "pothole"
    bad = client.post("/detect", files={"file": ("f.png", b"not-an-image", "image/png")},
                      data={"vehicle_id": "V", "timestamp": "t", "latitude": 1, "longitude": 1})
    assert bad.status_code == 400
