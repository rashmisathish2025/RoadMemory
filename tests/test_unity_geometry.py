"""Validation tests for Unity StreamingAssets geometry & ID preservation."""

import json
from pathlib import Path

import geopandas as gpd

from src.config import PROJECT_ROOT

STREAMING = PROJECT_ROOT / "RoadMemory3D" / "Assets" / "StreamingAssets"


def test_unity_buildings_preserve_ids_and_holes() -> None:
    b_geo = gpd.read_file(PROJECT_ROOT / "output" / "vit_buildings.geojson")
    with (STREAMING / "vit_buildings_unity.json").open("r", encoding="utf-8") as f:
        b_unity = json.load(f)
    with (STREAMING / "vit_open_grounds_unity.json").open("r", encoding="utf-8") as f:
        og_unity = json.load(f)

    unity_by_id = {b["building_id"]: b for b in b_unity["buildings"]}
    og_ids = {g["infra_id"] for g in og_unity["open_grounds"]}
    gate_ids = {g["building_id"] for g in og_unity["gate_structures"]}

    all_ids = set(unity_by_id.keys()) | og_ids | gate_ids
    assert len(all_ids) == len(b_geo)
    assert all_ids == set(b_geo["building_id"].astype(str))

    # Verify all 25 courtyard buildings retain their exact hole counts and valid pre-triangulation
    expected_holes = 0
    actual_holes = 0
    for _, row in b_geo.iterrows():
        bid = str(row["building_id"])
        if bid not in unity_by_id:
            continue
        assert len(unity_by_id[bid]["roof_triangles"]) >= 3, f"Missing roof triangles for {bid}"
        n_holes_geo = len(row.geometry.interiors)
        n_holes_unity = len(unity_by_id[bid]["holes"])
        assert n_holes_unity == n_holes_geo, f"Hole count mismatch for {bid}"
        expected_holes += n_holes_geo
        actual_holes += n_holes_unity

    assert expected_holes == 52
    assert actual_holes == 52


def test_unity_roads_intersections_and_infra_files_exist() -> None:
    for fname in (
        "road_master.json",
        "campus_master_metadata.json",
        "vit_buildings_unity.json",
        "vit_intersections_unity.json",
        "vit_green_spaces_unity.json",
        "vit_trees_unity.json",
        "vit_infrastructure_unity.json",
    ):
        p = STREAMING / fname
        assert p.exists() and p.stat().st_size > 0, f"Missing StreamingAsset: {fname}"
