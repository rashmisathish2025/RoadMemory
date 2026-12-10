"""Run the detector over saved simulator frames/events and (optionally) report them to the backend.

Input JSON = list of sensor events like those from src/vehicle_simulator.py (key ``camera_image_path``,
``vehicle_id``, ``timestamp``, ``latitude``, ``longitude``, ``speed_kmh``, ``road_segment_id``,
``imu_raw``; optional ``heading_deg`` enables ground-position estimation).

    python -m src.yolo.run_events --events output/sensor_events.json --post
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path

import cv2

from src.yolo.detector import get_detector
from src.yolo.pipeline import BACKEND_URL, VehicleContext, process_frame


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--events", required=True)
    ap.add_argument("--backend", choices=["auto", "yolo", "fallback"], default="auto")
    ap.add_argument("--backend-url", default=BACKEND_URL)
    ap.add_argument("--post", action="store_true", help="forward detections to POST /report")
    ap.add_argument("--out", default="output/yolo/detections.json")
    a = ap.parse_args()

    det = get_detector(a.backend)
    results, skipped = [], 0
    for ev in json.loads(Path(a.events).read_text()):
        img = cv2.imread(ev.get("camera_image_path", ""))
        if img is None:
            skipped += 1
            continue
        ctx = VehicleContext(ev["vehicle_id"], ev["timestamp"], ev["latitude"], ev["longitude"],
                             ev.get("heading_deg"), ev.get("speed_kmh", 0.0), ev.get("road_segment_id"), ev.get("imu_raw"))
        out = process_frame(img, ctx, det, a.backend_url if a.post else None)
        out["source_event_id"] = ev.get("event_id")
        results.append(out)
    Path(a.out).parent.mkdir(parents=True, exist_ok=True)
    Path(a.out).write_text(json.dumps(results, indent=2))
    n = sum(len(r["events"]) for r in results)
    print(f"[{det.backend}] frames={len(results)} skipped(no image)={skipped} detections={n} -> {a.out}")


if __name__ == "__main__":
    main()
