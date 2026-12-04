"""Coordinate conversion utilities between WGS84 (lat/lon) and Unity local X/Z metres.

Coordinate System Specification for Unity 3D:
- Origin (0.0, 0.0, 0.0): Reference point at VIT Vellore (CAMPUS_ORIGIN_LAT, CAMPUS_ORIGIN_LON)
- +X axis: East (metres, derived from WGS84 / UTM Zone 44N Easting)
- +Y axis: Up (metres, 0.0 for the 2D ground plane)
- +Z axis: North (metres, derived from WGS84 / UTM Zone 44N Northing)
- Scale: 1.0 Unity world unit = 1.0 metre
"""

from __future__ import annotations

from dataclasses import dataclass
from typing import Iterable

from pyproj import Transformer
from shapely.geometry import LineString, Polygon

from src.config import (
    CAMPUS_ORIGIN_LAT,
    CAMPUS_ORIGIN_LON,
    UNITY_SCALE_METERS_PER_UNIT,
    UTM_EPSG,
    WGS84_EPSG,
)


@dataclass
class CoordinateConverter:
    """Converts between WGS84 (latitude, longitude) and Unity local (X, Z) metres."""

    origin_lat: float = CAMPUS_ORIGIN_LAT
    origin_lon: float = CAMPUS_ORIGIN_LON
    utm_epsg: str = UTM_EPSG
    scale_meters_per_unit: float = UNITY_SCALE_METERS_PER_UNIT

    def __post_init__(self) -> None:
        if self.scale_meters_per_unit <= 0:
            raise ValueError("scale_meters_per_unit must be positive.")

        self._to_utm = Transformer.from_crs(WGS84_EPSG, self.utm_epsg, always_xy=True)
        self._to_wgs84 = Transformer.from_crs(self.utm_epsg, WGS84_EPSG, always_xy=True)
        self.origin_easting, self.origin_northing = self._to_utm.transform(
            self.origin_lon, self.origin_lat
        )

    def latlon_to_unity_xz(self, lat: float, lon: float) -> tuple[float, float]:
        """Convert (latitude, longitude) to local Unity (x_m, z_m) in metres."""
        easting, northing = self._to_utm.transform(lon, lat)
        x_m = (easting - self.origin_easting) / self.scale_meters_per_unit
        z_m = (northing - self.origin_northing) / self.scale_meters_per_unit
        return round(float(x_m), 4), round(float(z_m), 4)

    def unity_xz_to_latlon(self, x_m: float, z_m: float) -> tuple[float, float]:
        """Convert local Unity (x_m, z_m) in metres back to WGS84 (latitude, longitude)."""
        easting = self.origin_easting + (x_m * self.scale_meters_per_unit)
        northing = self.origin_northing + (z_m * self.scale_meters_per_unit)
        lon, lat = self._to_wgs84.transform(easting, northing)
        return float(lat), float(lon)

    def coords_to_unity_waypoints(
        self, lon_lat_coords: Iterable[tuple[float, float]]
    ) -> list[dict[str, float]]:
        """Convert an iterable of (lon, lat) pairs into Unity waypoints preserving lat/lon."""
        waypoints: list[dict[str, float]] = []
        for coord in lon_lat_coords:
            lon, lat = float(coord[0]), float(coord[1])
            x_m, z_m = self.latlon_to_unity_xz(lat, lon)
            waypoints.append(
                {
                    "lat": round(lat, 7),
                    "lon": round(lon, 7),
                    "x_m": x_m,
                    "y_m": 0.0,
                    "z_m": z_m,
                }
            )
        return waypoints

    def linestring_to_unity_waypoints(self, geom: LineString) -> list[dict[str, float]]:
        """Convert a Shapely LineString (lon, lat) into Unity waypoints."""
        return self.coords_to_unity_waypoints(geom.coords)

    def polygon_to_unity_ring(self, geom: Polygon) -> list[dict[str, float]]:
        """Convert a Shapely Polygon exterior ring (lon, lat) into Unity points."""
        return self.coords_to_unity_waypoints(geom.exterior.coords)

    def get_metadata(self) -> dict[str, object]:
        """Return coordinate system metadata for Unity import scripts."""
        return {
            "source_crs": WGS84_EPSG,
            "projected_crs": self.utm_epsg,
            "origin_lat": self.origin_lat,
            "origin_lon": self.origin_lon,
            "origin_utm_easting": round(self.origin_easting, 4),
            "origin_utm_northing": round(self.origin_northing, 4),
            "unity_axes": {
                "x": "East (metres)",
                "y": "Up (metres, 0.0 on 2D ground plane)",
                "z": "North (metres)",
            },
            "scale_meters_per_unity_unit": self.scale_meters_per_unit,
        }
