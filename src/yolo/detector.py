"""Hazard detectors: YOLOv8 (primary) and an OpenCV colour/shape fallback.

Both return the same ``Detection`` objects, so the rest of the pipeline never needs to know
which backend produced them. The backend name is always written into every event
(``detector_backend``) so reports stay honest about what actually ran.
"""

from __future__ import annotations

import os
from dataclasses import dataclass
from pathlib import Path
from typing import Protocol

import cv2
import numpy as np

from src.yolo.schema import CLASS_NAMES, DEFAULT_WEIGHTS, IMG_H

HORIZON_Y = 175  # matches VirtualCamera.HORIZON_Y
HUD_TOP = IMG_H - 24  # bottom telemetry strip


@dataclass
class Detection:
    hazard_type: str
    confidence: float
    bbox_xyxy: list[int]  # pixel box [x1, y1, x2, y2]

    @property
    def class_id(self) -> int:
        return CLASS_NAMES.index(self.hazard_type)


class Detector(Protocol):
    backend: str

    def detect(self, image_bgr: np.ndarray) -> list[Detection]: ...


class YoloDetector:
    """Wrapper around Ultralytics YOLOv8 inference (real model inference, no hard-coded outputs)."""

    backend = "yolov8"

    def __init__(self, weights: str = DEFAULT_WEIGHTS, conf: float = 0.25, iou: float = 0.45,
                 imgsz: int = 640, device: str = "cpu") -> None:
        from ultralytics import YOLO  # imported lazily so the fallback works without torch

        self.model = YOLO(weights)
        self.conf, self.iou, self.imgsz, self.device = conf, iou, imgsz, device

    def detect(self, image_bgr: np.ndarray) -> list[Detection]:
        res = self.model.predict(image_bgr, conf=self.conf, iou=self.iou, imgsz=self.imgsz,
                                 device=self.device, verbose=False)[0]
        names = res.names
        out: list[Detection] = []
        for box in res.boxes:
            name = names[int(box.cls[0])]
            if name not in CLASS_NAMES:
                continue
            x1, y1, x2, y2 = (int(round(v)) for v in box.xyxy[0].tolist())
            out.append(Detection(name, round(float(box.conf[0]), 4), [x1, y1, x2, y2]))
        return sorted(out, key=lambda d: -d.confidence)


class OpenCVFallbackDetector:
    """Simple colour/shape detector tuned to the *simulated* camera style.

    This is the 'simpler fallback' required by the team rules. It is a hand-written heuristic, NOT a
    learned model, and it will not work on frames whose look differs from src/virtual_sensors.py
    (for example Unity-rendered frames). Its ``confidence`` is a heuristic fit score in [0, 1],
    not a calibrated probability.
    """

    backend = "opencv_fallback"

    def _components(self, mask: np.ndarray, min_area: int):
        n, _, stats, _ = cv2.connectedComponentsWithStats(mask, connectivity=8)
        for i in range(1, n):
            x, y, w, h, area = stats[i]
            if area >= min_area:
                yield int(x), int(y), int(w), int(h), int(area)

    @staticmethod
    def _road_mask(rows: int, cols: int, margin: int = 6) -> np.ndarray:
        """Trapezoid covering the simulated road (narrow at the horizon, wide at the bumper)."""
        mask = np.zeros((rows, cols), np.uint8)
        for r in range(rows):
            half = int(42 + ((r + 5) / rows) * (280 - 42)) - margin
            mask[r, max(0, cols // 2 - half):min(cols, cols // 2 + half)] = 255
        return mask

    def detect(self, image_bgr: np.ndarray) -> list[Detection]:
        roi = image_bgr[HORIZON_Y:HUD_TOP]
        hsv = cv2.cvtColor(roi, cv2.COLOR_BGR2HSV)
        h, s, v = hsv[..., 0], hsv[..., 1], hsv[..., 2]
        road_mask = self._road_mask(roi.shape[0], roi.shape[1])
        gray = cv2.medianBlur(cv2.cvtColor(roi, cv2.COLOR_BGR2GRAY), 5).astype(np.float32)
        # Asphalt brightness changes with lighting, so every dark/light test is relative to it.
        road_level = float(np.median(gray[road_mask > 0]))
        k_open = cv2.getStructuringElement(cv2.MORPH_RECT, (5, 3))
        k_close = cv2.getStructuringElement(cv2.MORPH_RECT, (9, 5))
        dets: list[Detection] = []

        def add(kind: str, x: int, y: int, w: int, hh: int, score: float) -> None:
            dets.append(Detection(kind, round(float(np.clip(score, 0.05, 0.99)), 4),
                                  [x, y + HORIZON_Y, x + w, y + hh + HORIZON_Y]))

        # Speed breaker: wide yellow/black striped bar (yellow centre-line dashes are far too narrow).
        yellow = ((h >= 15) & (h <= 35) & (s > 120) & (v > 90)).astype(np.uint8) * 255
        yellow = cv2.morphologyEx(cv2.morphologyEx(yellow, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_RECT, (25, 5))),
                                  cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_RECT, (9, 3)))
        for x, y, w, hh, area in self._components(yellow, 150):
            if w >= 40 and w / max(hh, 1) >= 2.5:
                add("speed_breaker", x, y, w, hh, 0.5 + 0.5 * min(1.0, w / 120))

        # Waterlogging: saturated blue patch on the road.
        blue = ((h >= 95) & (h <= 120) & (s > 80) & (v > 60)).astype(np.uint8) * 255
        blue = cv2.morphologyEx(cv2.morphologyEx(blue, cv2.MORPH_OPEN, k_open), cv2.MORPH_CLOSE, k_close)
        for x, y, w, hh, area in self._components(blue, 60):
            fill = area / float(w * hh)
            add("waterlogging", x, y, w, hh, 0.45 + 0.55 * min(1.0, fill / 0.78))

        # Dark blobs: pothole (filled ellipse) vs road crack (thin line, low fill ratio).
        dark = ((gray < 0.62 * road_level) & (road_mask > 0)).astype(np.uint8) * 255
        dark = cv2.morphologyEx(dark, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_RECT, (3, 3)))
        bars = [d.bbox_xyxy for d in dets if d.hazard_type == "speed_breaker"]
        for x, y, w, hh, area in self._components(dark, 25):
            cxm, cym = x + w / 2, y + hh / 2 + HORIZON_Y
            if any(b[0] - 4 <= cxm <= b[2] + 4 and b[1] - 4 <= cym <= b[3] + 4 for b in bars):
                continue  # the black stripes inside a speed breaker are not potholes
            fill = area / float(w * hh)
            if area >= 40 and fill >= 0.55 and 0.8 <= w / max(hh, 1) <= 4.5:
                add("pothole", x, y, w, hh, 0.4 + 0.6 * min(1.0, fill / 0.78))

        # Road crack: thin dark line. Needs the un-blurred image (median blur would erase a 2 px line).
        fine = cv2.GaussianBlur(cv2.cvtColor(roi, cv2.COLOR_BGR2GRAY), (3, 3), 0).astype(np.float32)
        thin = ((fine < 0.80 * road_level) & (road_mask > 0)).astype(np.uint8) * 255
        thin = cv2.morphologyEx(thin, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_RECT, (5, 3)))
        taken = [d.bbox_xyxy for d in dets]
        for x, y, w, hh, area in self._components(thin, 20):
            box = [x, y + HORIZON_Y, x + w, y + hh + HORIZON_Y]
            if w < 14 or hh > 16 or w / max(hh, 1) < 2.0:
                continue
            if any(iou_xyxy(box, t) > 0.05 or (t[0] - 6 <= (box[0] + box[2]) / 2 <= t[2] + 6 and t[1] - 6 <= (box[1] + box[3]) / 2 <= t[3] + 6) for t in taken):
                continue
            add("road_crack", x, y, w, hh, 0.4 + 0.4 * min(1.0, w / 50))

        # Uneven surface: lighter-grey, low-saturation rectangle slightly brighter than asphalt.
        ratio = gray / max(road_level, 1.0)
        grey = ((ratio > 1.07) & (ratio < 1.40) & (s < 40)).astype(np.uint8) * 255
        grey = cv2.bitwise_and(cv2.morphologyEx(cv2.morphologyEx(grey, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_RECT, (7, 5))),
                                                cv2.MORPH_CLOSE, k_close), road_mask)
        for x, y, w, hh, area in self._components(grey, 80):
            fill = area / float(w * hh)
            if fill >= 0.7 and w < 220 and 0.8 <= w / max(hh, 1) <= 5:
                add("uneven_surface", x, y, w, hh, 0.4 + 0.5 * fill)

        return sorted(_nms(dets), key=lambda d: -d.confidence)


def iou_xyxy(a: list[int], b: list[int]) -> float:
    ix1, iy1, ix2, iy2 = max(a[0], b[0]), max(a[1], b[1]), min(a[2], b[2]), min(a[3], b[3])
    inter = max(0, ix2 - ix1) * max(0, iy2 - iy1)
    union = (a[2] - a[0]) * (a[3] - a[1]) + (b[2] - b[0]) * (b[3] - b[1]) - inter
    return inter / union if union > 0 else 0.0


def _nms(dets: list[Detection], thr: float = 0.5) -> list[Detection]:
    keep: list[Detection] = []
    for d in sorted(dets, key=lambda d: -d.confidence):
        if all(iou_xyxy(d.bbox_xyxy, k.bbox_xyxy) < thr for k in keep):
            keep.append(d)
    return keep


def get_detector(prefer: str = "auto", weights: str | None = None, conf: float = 0.25) -> Detector:
    """Return the best available detector.

    prefer: 'auto' (YOLO if weights + ultralytics exist, else fallback), 'yolo', or 'fallback'.
    The env var ROADMEMORY_YOLO_WEIGHTS overrides the default weights path.
    """
    weights = weights or os.environ.get("ROADMEMORY_YOLO_WEIGHTS", DEFAULT_WEIGHTS)
    if prefer in ("auto", "yolo"):
        if Path(weights).exists():
            try:
                return YoloDetector(weights, conf=conf)
            except Exception as exc:  # ultralytics/torch missing or bad weights
                if prefer == "yolo":
                    raise
                print(f"[yolo] YOLO unavailable ({exc}); using OpenCV fallback detector")
        elif prefer == "yolo":
            raise FileNotFoundError(f"YOLO weights not found: {weights}. Train them with src/yolo/train_yolo.py")
    return OpenCVFallbackDetector()
