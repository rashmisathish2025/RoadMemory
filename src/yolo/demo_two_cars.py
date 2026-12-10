"""End-to-end demo of the Person 2 -> Person 3 link on SIMULATED frames.

Two virtual cars approach the same pothole from different spots. For each car we render a dashcam
frame (src/virtual_sensors.py style), run detector inference, estimate the hazard's ground position,
and POST the event to the backend. The backend should CREATE the hazard for car 1 and UPDATE it
(not duplicate it) for car 2.

    uvicorn main:app --port 8000        # terminal 1 (Person 3's backend)
    python -m src.yolo.demo_two_cars    # terminal 2
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path

import cv2

from src.virtual_sensors import GPSReading
from src.yolo.detector import get_detector
from src.yolo.geo import offset_latlon
from src.yolo.labelled_camera import LabelledVirtualCamera
from src.yolo.pipeline import BACKEND_URL, VehicleContext, process_frame


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--backend-url", default=BACKEND_URL)
    ap.add_argument("--detector", choices=["auto", "yolo", "fallback"], default="auto")
    ap.add_argument("--no-post", action="store_true")
    ap.add_argument("--out", default="output/yolo/demo")
    a = ap.parse_args()

    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    det = get_detector(a.detector)
    hazard_lat, hazard_lon = 12.9712, 79.1600  # the one real (simulated) pothole in this demo
    heading = 90.0  # both cars drive east
    # (vehicle, forward distance to hazard, lateral offset of hazard to the right, speed km/h, imu)
    cars = [("VEH_01", 11.0, 0.6, 24.0, {"accel_x": 0.4, "accel_y": 0.0, "accel_z": 4.1}),
            ("VEH_02", 7.5, -0.8, 27.0, {"accel_x": -0.5, "accel_y": 0.1, "accel_z": 5.2})]
    results = []
    for i, (vid, fwd, lat_m, speed, imu) in enumerate(cars):
        v_lat, v_lon = offset_latlon(hazard_lat, hazard_lon, heading, -fwd, -lat_m)
        gps = GPSReading(vid, f"t{i}", v_lat, v_lon, 0.0, 0.0, speed / 3.6, speed, heading, "SEG_DEMO")
        cam = LabelledVirtualCamera(vid, out)
        hazard = {"hazard_type": "pothole", "width_m": 0.7, "length_m": 0.7}
        frame_path = cam.capture(f"2026-12-02T10:0{i}:00", gps, [(hazard, fwd, lat_m)])
        img = cv2.imread(str(frame_path))
        ctx = VehicleContext(vid, f"2026-12-02T10:0{i}:00", v_lat, v_lon, heading, speed, "SEG_DEMO", imu)
        res = process_frame(img, ctx, det, None if a.no_post else a.backend_url)
        for ev in res["events"]:
            x1, y1, x2, y2 = ev["bounding_box"]
            cv2.rectangle(img, (x1, y1), (x2, y2), (0, 0, 255), 2)
            cv2.putText(img, f"{ev['hazard_type']} {ev['confidence']:.2f}", (x1, max(12, y1 - 6)),
                        cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 0, 255), 2)
        cv2.imwrite(str(out / f"{vid}_annotated.jpg"), img)
        res["true_hazard_position"] = [hazard_lat, hazard_lon]
        results.append(res)
        for ev, resp in zip(res["events"], res["backend_responses"] or [None] * len(res["events"])):
            print(f"{vid}: {ev['hazard_type']} conf={ev['confidence']} box={ev['bounding_box']} "
                  f"est=({ev['latitude']}, {ev['longitude']}) backend={resp}")
    (out / "demo_result.json").write_text(json.dumps(results, indent=2))


if __name__ == "__main__":
    main()
