"""VirtualCamera subclass that also returns exact YOLO ground-truth boxes.

The original ``VirtualCamera`` (src/virtual_sensors.py) is left untouched. We reuse its
rendering and projection code and only record the pixel box of every hazard it draws,
so training labels come from the simulator itself and are never hand-drawn.
"""

from __future__ import annotations

from pathlib import Path
from typing import Any

from src.virtual_sensors import GPSReading, VirtualCamera
from src.yolo.schema import CLASS_ID, IMG_H, IMG_W


class LabelledVirtualCamera(VirtualCamera):
    """Renders the same frames as VirtualCamera and stores ``last_labels`` for each capture."""

    def __init__(self, vehicle_id: str, output_dir: Path) -> None:
        super().__init__(vehicle_id, output_dir)
        self.last_labels: list[dict[str, Any]] = []

    def _box_for(self, hazard: dict[str, Any], forward_m: float, lateral_m: float):
        cx, cy, scale = self._project_to_screen(forward_m, lateral_m)
        h_type = str(hazard["hazard_type"])
        w_px = max(14, int(float(hazard["width_m"]) * 95 * scale))
        h_px = max(8, int(float(hazard["length_m"]) * 50 * scale))
        if h_type == "speed_breaker":
            w_px = max(48, int(180 * scale * 2.5))
            h_px = max(8, int(24 * scale * 2.2))
            return cx - w_px, cy - h_px, cx + w_px, cy + h_px
        if h_type == "road_crack":
            return cx - w_px, cy - h_px // 2, cx + w_px, cy + h_px // 3
        return cx - w_px, cy - h_px, cx + w_px, cy + h_px

    def _draw_hazard(self, draw, hazard, forward_m, lateral_m) -> None:  # noqa: ANN001
        super()._draw_hazard(draw, hazard, forward_m, lateral_m)
        x1, y1, x2, y2 = self._box_for(hazard, forward_m, lateral_m)
        # Clip to the drivable image area (the bottom 24 px are the HUD strip).
        x1, x2 = max(0, x1), min(IMG_W - 1, x2)
        y1, y2 = max(0, y1), min(IMG_H - 25, y2)
        if x2 - x1 >= 8 and y2 - y1 >= 5:
            self.last_labels.append(
                {
                    "class_id": CLASS_ID[str(hazard["hazard_type"])],
                    "hazard_type": str(hazard["hazard_type"]),
                    "bbox_xyxy": [int(x1), int(y1), int(x2), int(y2)],
                }
            )

    def capture(self, timestamp: str, gps: GPSReading, visible_hazards) -> Path:  # noqa: ANN001
        self.last_labels = []
        return super().capture(timestamp, gps, visible_hazards)


def yolo_label_lines(labels: list[dict[str, Any]]) -> list[str]:
    """Convert pixel boxes to YOLO txt lines: ``class cx cy w h`` (normalised 0-1)."""
    lines = []
    for lab in labels:
        x1, y1, x2, y2 = lab["bbox_xyxy"]
        cx, cy = (x1 + x2) / 2 / IMG_W, (y1 + y2) / 2 / IMG_H
        w, h = (x2 - x1) / IMG_W, (y2 - y1) / IMG_H
        lines.append(f"{lab['class_id']} {cx:.6f} {cy:.6f} {w:.6f} {h:.6f}")
    return lines
