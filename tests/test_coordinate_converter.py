"""Tests for WGS84 <-> Unity local X/Z coordinate conversion."""

import math

import pytest

from src.config import CAMPUS_ORIGIN_LAT, CAMPUS_ORIGIN_LON
from src.coordinate_converter import CoordinateConverter


def test_origin_maps_to_zero() -> None:
    conv = CoordinateConverter()
    x_m, z_m = conv.latlon_to_unity_xz(CAMPUS_ORIGIN_LAT, CAMPUS_ORIGIN_LON)
    assert x_m == pytest.approx(0.0, abs=1e-4)
    assert z_m == pytest.approx(0.0, abs=1e-4)


def test_east_and_north_signs() -> None:
    conv = CoordinateConverter()
    # Moving ~111 m north (+lat) and ~108 m east (+lon)
    x_m, z_m = conv.latlon_to_unity_xz(CAMPUS_ORIGIN_LAT + 0.001, CAMPUS_ORIGIN_LON + 0.001)
    assert x_m > 90.0 and x_m < 120.0
    assert z_m > 90.0 and z_m < 120.0


def test_roundtrip_conversion_preserves_latlon() -> None:
    conv = CoordinateConverter()
    lat_in, lon_in = 12.9725, 79.1605
    x_m, z_m = conv.latlon_to_unity_xz(lat_in, lon_in)
    lat_out, lon_out = conv.unity_xz_to_latlon(x_m, z_m)
    assert math.isclose(lat_in, lat_out, abs_tol=1e-6)
    assert math.isclose(lon_in, lon_out, abs_tol=1e-6)


def test_invalid_scale_raises() -> None:
    with pytest.raises(ValueError):
        CoordinateConverter(scale_meters_per_unit=0.0)
