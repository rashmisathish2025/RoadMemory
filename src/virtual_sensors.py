"""Modular virtual vehicle sensors (GPS, MPU6050 IMU, and Virtual Camera).

Designed with clean interfaces so Unity 3D can later replace the sensor
generators while keeping the downstream RoadMemory event schema identical.
"""

from __future__ import annotations

import math
import random
from dataclasses import dataclass
from pathlib import Path
from typing import Any

from PIL import Image, ImageDraw


@dataclass
class GPSReading:
    vehicle_id: str
    timestamp: str
    latitude: float
    longitude: float
    unity_x_m: float
    unity_z_m: float
    speed_mps: float
    speed_kmh: float
    heading_deg: float
    road_segment_id: str


@dataclass
class MPU6050Reading:
    accel_x: float  # m/s^2 (lateral)
    accel_y: float  # m/s^2 (longitudinal)
    accel_z: float  # m/s^2 (vertical, gravity ~9.81)
    gyro_x: float   # deg/s (roll rate)
    gyro_y: float   # deg/s (pitch rate)
    gyro_z: float   # deg/s (yaw rate)


class VirtualGPS:
    """Simulates synchronized GPS telemetry for a virtual vehicle."""

    def __init__(self, vehicle_id: str, seed: int = 42) -> None:
        self.vehicle_id = vehicle_id
        self._rng = random.Random(seed)

    def read(
        self,
        timestamp: str,
        latitude: float,
        longitude: float,
        unity_x_m: float,
        unity_z_m: float,
        speed_mps: float,
        heading_deg: float,
        road_segment_id: str,
        add_jitter: bool = True,
    ) -> GPSReading:
        # Realistic consumer GPS jitter (~0.5 m)
        lat_out = latitude + (self._rng.gauss(0.0, 4e-6) if add_jitter else 0.0)
        lon_out = longitude + (self._rng.gauss(0.0, 4e-6) if add_jitter else 0.0)
        return GPSReading(
            vehicle_id=self.vehicle_id,
            timestamp=timestamp,
            latitude=round(lat_out, 7),
            longitude=round(lon_out, 7),
            unity_x_m=round(unity_x_m, 3),
            unity_z_m=round(unity_z_m, 3),
            speed_mps=round(speed_mps, 3),
            speed_kmh=round(speed_mps * 3.6, 2),
            heading_deg=round(heading_deg % 360.0, 2),
            road_segment_id=road_segment_id,
        )


class VirtualMPU6050:
    """Simulates 6-axis MPU6050 accelerometer + gyroscope readings from road/hazard interaction."""

    GRAVITY = 9.81

    def __init__(self, seed: int = 42) -> None:
        self._rng = random.Random(seed)

    def read(
        self,
        speed_mps: float,
        active_hazard: dict[str, Any] | None = None,
        distance_to_hazard_m: float = 999.0,
    ) -> MPU6050Reading:
        # Baseline healthy road vibration + sensor noise
        ax = self._rng.gauss(0.0, 0.09)
        ay = self._rng.gauss(0.0, 0.11)
        az = self.GRAVITY + self._rng.gauss(0.0, 0.14)
        gx = self._rng.gauss(0.0, 0.45)
        gy = self._rng.gauss(0.0, 0.45)
        gz = self._rng.gauss(0.0, 0.35)

        if active_hazard is not None and distance_to_hazard_m <= 4.5:
            h_type = str(active_hazard["hazard_type"])
            severity = str(active_hazard["severity"])
            sev_mult = {"low": 0.65, "medium": 1.0, "high": 1.45}.get(severity, 1.0)
            speed_factor = max(0.35, min(speed_mps / 7.0, 1.6))
            # Gaussian spatial envelope peaking as wheel crosses hazard center
            proximity = math.exp(-0.5 * (distance_to_hazard_m / 1.4) ** 2)
            intensity = sev_mult * speed_factor * proximity

            if h_type == "pothole":
                direction_sign = -1.0 if distance_to_hazard_m > 1.0 else 1.0
                az += direction_sign * (6.5 * intensity) + self._rng.gauss(0.0, 1.2 * intensity)
                ax += self._rng.gauss(0.0, 1.8 * intensity)
                gx += self._rng.gauss(0.0, 14.0 * intensity)
                gy += direction_sign * (18.0 * intensity)
            elif h_type == "speed_breaker":
                az += (4.8 * intensity) + self._rng.gauss(0.0, 0.4 * intensity)
                ay += -1.2 * intensity
                gy += 15.0 * intensity * (1.0 if distance_to_hazard_m > 0.8 else -1.0)
            elif h_type == "uneven_surface":
                ax += self._rng.gauss(0.0, 2.2 * intensity)
                ay += self._rng.gauss(0.0, 1.5 * intensity)
                az += self._rng.gauss(0.0, 3.2 * intensity)
                gx += self._rng.gauss(0.0, 10.0 * intensity)
                gy += self._rng.gauss(0.0, 9.0 * intensity)
            elif h_type == "waterlogging":
                ay += -2.0 * intensity + self._rng.gauss(0.0, 0.5 * intensity)
                az += self._rng.gauss(0.0, 0.8 * intensity)
                ax += self._rng.gauss(0.0, 0.6 * intensity)
            elif h_type == "road_crack":
                az += self._rng.gauss(0.0, 1.4 * intensity)
                gy += self._rng.gauss(0.0, 4.0 * intensity)

        return MPU6050Reading(
            accel_x=round(ax, 4),
            accel_y=round(ay, 4),
            accel_z=round(az, 4),
            gyro_x=round(gx, 3),
            gyro_y=round(gy, 3),
            gyro_z=round(gz, 3),
        )


class VirtualCamera:
    """Renders synthetic dashcam road-view frames with hazards visible in FOV for future YOLO."""

    WIDTH = 640
    HEIGHT = 480
    HORIZON_Y = 175

    def __init__(self, vehicle_id: str, output_dir: Path) -> None:
        self.vehicle_id = vehicle_id
        self.output_dir = output_dir / vehicle_id
        self.output_dir.mkdir(parents=True, exist_ok=True)

    def _project_to_screen(self, forward_m: float, lateral_m: float) -> tuple[int, int, float]:
        """Project local (forward, lateral) metres onto 640x480 perspective road image."""
        d = max(1.5, min(forward_m, 28.0))
        scale = 1.0 / d
        y = int(self.HORIZON_Y + (self.HEIGHT - self.HORIZON_Y) * (2.2 / (d + 1.2)))
        y = max(self.HORIZON_Y + 8, min(self.HEIGHT - 28, y))
        road_half_width_px = 45 + (y - self.HORIZON_Y) * 0.95
        x = int((self.WIDTH / 2) + (lateral_m / 3.5) * road_half_width_px)
        return x, y, scale

    def _draw_hazard(
        self,
        draw: ImageDraw.ImageDraw,
        hazard: dict[str, Any],
        forward_m: float,
        lateral_m: float,
    ) -> None:
        cx, cy, scale = self._project_to_screen(forward_m, lateral_m)
        h_type = str(hazard["hazard_type"])
        w_px = max(14, int(float(hazard["width_m"]) * 95 * scale))
        h_px = max(8, int(float(hazard["length_m"]) * 50 * scale))

        if h_type == "pothole":
            draw.ellipse([cx - w_px, cy - h_px, cx + w_px, cy + h_px], fill=(28, 28, 32), outline=(95, 85, 75), width=2)
            draw.ellipse([cx - int(w_px * 0.6), cy - int(h_px * 0.5), cx + int(w_px * 0.6), cy + int(h_px * 0.5)], fill=(15, 15, 18))
        elif h_type == "road_crack":
            pts = [
                (cx - w_px, cy),
                (cx - w_px // 3, cy - h_px // 2),
                (cx + w_px // 4, cy + h_px // 3),
                (cx + w_px, cy - h_px // 4),
            ]
            draw.line(pts, fill=(22, 22, 25), width=max(2, int(6 * scale)))
        elif h_type == "speed_breaker":
            bar_w = max(48, int(180 * scale * 2.5))
            bar_h = max(8, int(24 * scale * 2.2))
            draw.rectangle([cx - bar_w, cy - bar_h, cx + bar_w, cy + bar_h], fill=(234, 179, 8), outline=(30, 30, 30), width=2)
            for sx in range(cx - bar_w + 10, cx + bar_w - 8, 22):
                draw.rectangle([sx, cy - bar_h + 2, sx + 10, cy + bar_h - 2], fill=(30, 30, 35))
        elif h_type == "waterlogging":
            draw.ellipse([cx - w_px, cy - h_px, cx + w_px, cy + h_px], fill=(56, 118, 168), outline=(147, 197, 253), width=2)
        elif h_type == "uneven_surface":
            draw.rectangle([cx - w_px, cy - h_px, cx + w_px, cy + h_px], fill=(82, 78, 74), outline=(120, 113, 108), width=2)

    def capture(
        self,
        timestamp: str,
        gps: GPSReading,
        visible_hazards: list[tuple[dict[str, Any], float, float]],
    ) -> Path:
        """Render and save a synthetic road camera frame with metadata stamp."""
        img = Image.new("RGB", (self.WIDTH, self.HEIGHT), (186, 214, 238))
        draw = ImageDraw.Draw(img)

        # Ground / roadside grass
        draw.rectangle([0, self.HORIZON_Y, self.WIDTH, self.HEIGHT], fill=(102, 134, 88))

        # Perspective asphalt road
        road_poly = [
            (self.WIDTH // 2 - 42, self.HORIZON_Y),
            (self.WIDTH // 2 + 42, self.HORIZON_Y),
            (self.WIDTH - 40, self.HEIGHT),
            (40, self.HEIGHT),
        ]
        draw.polygon(road_poly, fill=(64, 68, 74))

        # Road shoulders & dashed center line
        draw.line([(self.WIDTH // 2 - 42, self.HORIZON_Y), (40, self.HEIGHT)], fill=(235, 235, 235), width=3)
        draw.line([(self.WIDTH // 2 + 42, self.HORIZON_Y), (self.WIDTH - 40, self.HEIGHT)], fill=(235, 235, 235), width=3)
        for step in range(6):
            y0 = self.HORIZON_Y + 15 + step * 48
            y1 = min(self.HEIGHT, y0 + 24)
            draw.line([(self.WIDTH // 2, y0), (self.WIDTH // 2, y1)], fill=(250, 204, 21), width=3)

        # Draw visible simulated hazards (furthest first for proper occlusion)
        for hazard, fwd_m, lat_m in sorted(visible_hazards, key=lambda x: -x[1]):
            self._draw_hazard(draw, hazard, fwd_m, lat_m)

        # Clean telemetry overlay (no fake detection boxes)
        draw.rectangle([0, self.HEIGHT - 24, self.WIDTH, self.HEIGHT], fill=(15, 23, 42))
        hud = (
            f"{self.vehicle_id} | {timestamp} | "
            f"GPS: {gps.latitude:.6f}, {gps.longitude:.6f} | "
            f"{gps.speed_kmh:.1f} km/h | SIMULATED_CAM"
        )
        draw.text((10, self.HEIGHT - 18), hud, fill=(226, 232, 240))

        safe_ts = timestamp.replace(":", "").replace("-", "").replace(".", "_")
        frame_path = self.output_dir / f"{self.vehicle_id}_{safe_ts}.png"
        img.save(frame_path, format="PNG")
        return frame_path
