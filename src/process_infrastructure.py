"""Process real OpenStreetMap road attributes and campus infrastructure layers."""

from __future__ import annotations

import json
import math
from typing import Any

import geopandas as gpd
import pandas as pd
from shapely.strtree import STRtree

from src.config import UTM_EPSG

UNKNOWN = "UNKNOWN"


def _clean_tag(value: Any, default: str = UNKNOWN) -> str:
    if value is None:
        return default
    if isinstance(value, float) and math.isnan(value):
        return default
    if isinstance(value, (list, tuple, set)):
        joined = ", ".join(str(x).strip() for x in value if str(x).strip())
        return joined if joined else default
    text = str(value).strip()
    if not text or text.lower() in {"nan", "none", "null"}:
        return default
    return text


def _extract_osm_key(row: pd.Series, fallback_idx: Any) -> tuple[str, str]:
    elem_type = _clean_tag(row.get("element"), default="feature")
    osm_id = _clean_tag(row.get("id", row.get("osmid")), default=str(fallback_idx))
    return elem_type, osm_id


def _dedup_gdf(gdf: gpd.GeoDataFrame) -> gpd.GeoDataFrame:
    if gdf is None or gdf.empty:
        return gpd.GeoDataFrame(geometry=[], crs="EPSG:4326")
    out = gdf.copy()
    if out.crs is None:
        out = out.set_crs("EPSG:4326")
    else:
        out = out.to_crs("EPSG:4326")
    out = out[out.geometry.notnull()].copy()
    if "id" in out.columns and "element" in out.columns:
        out = out.drop_duplicates(subset=["element", "id"]).reset_index(drop=True)
    elif "id" in out.columns:
        out = out.drop_duplicates(subset=["id"]).reset_index(drop=True)
    return out


def _attach_nearest_road(
    infra_gdf: gpd.GeoDataFrame, roads_gdf: gpd.GeoDataFrame, max_dist_m: float = 35.0
) -> gpd.GeoDataFrame:
    """Associate each infrastructure feature with its nearest road_segment_id (within max_dist_m)."""
    if infra_gdf.empty or roads_gdf.empty:
        infra_gdf["nearest_road_segment_id"] = pd.Series(dtype=str)
        infra_gdf["distance_to_road_m"] = pd.Series(dtype=float)
        return infra_gdf

    roads_utm = roads_gdf[["road_segment_id", "geometry"]].to_crs(UTM_EPSG).reset_index(drop=True)
    infra_utm = infra_gdf.to_crs(UTM_EPSG)

    road_geoms = list(roads_utm.geometry.values)
    road_ids = list(roads_utm["road_segment_id"].astype(str).values)
    tree = STRtree(road_geoms)

    nearest_ids: list[str] = []
    nearest_dists: list[float] = []
    for geom in infra_utm.geometry.values:
        idx = int(tree.nearest(geom))
        dist = float(geom.distance(road_geoms[idx]))
        if dist <= max_dist_m:
            nearest_ids.append(road_ids[idx])
            nearest_dists.append(round(dist, 2))
        else:
            nearest_ids.append(UNKNOWN)
            nearest_dists.append(-1.0)

    out = infra_gdf.copy()
    out["nearest_road_segment_id"] = nearest_ids
    out["distance_to_road_m"] = nearest_dists
    return out


def enrich_roads_with_osm_tags(
    roads_gdf: gpd.GeoDataFrame, raw_osm_highways: gpd.GeoDataFrame
) -> gpd.GeoDataFrame:
    """Enrich existing road segments with real OSM way tags (surface, smoothness, maxspeed, etc.)."""
    roads = roads_gdf.copy()
    hw = _dedup_gdf(raw_osm_highways)

    # Build lookup by OSM way ID from raw_osm_highways
    way_lookup: dict[str, dict[str, str]] = {}
    tag_cols = [
        "surface",
        "smoothness",
        "width",
        "lanes",
        "access",
        "maxspeed",
        "maxspeed:forward",
        "maxspeed:backward",
        "incline",
        "sidewalk",
        "lit",
        "bridge",
        "tunnel",
        "traffic_calming",
    ]
    for _, row in hw.iterrows():
        osm_id = _clean_tag(row.get("id", row.get("osmid")), default="")
        if not osm_id:
            continue
        way_lookup[osm_id] = {col: _clean_tag(row.get(col)) for col in tag_cols}

    enriched_cols: dict[str, list[str]] = {
        "surface": [],
        "smoothness": [],
        "width": [],
        "lanes_osm": [],
        "access": [],
        "maxspeed_osm": [],
        "maxspeed_forward": [],
        "maxspeed_backward": [],
        "incline": [],
        "sidewalk": [],
        "lit": [],
        "bridge": [],
        "tunnel": [],
        "traffic_calming": [],
    }

    for _, row in roads.iterrows():
        raw_ids = [s.strip() for s in str(row.get("osm_id", "")).split(",") if s.strip()]
        matched = [way_lookup[oid] for oid in raw_ids if oid in way_lookup]

        def _pick(col: str, fallback: str = UNKNOWN) -> str:
            for m in matched:
                if m.get(col, UNKNOWN) != UNKNOWN:
                    return m[col]
            return fallback

        enriched_cols["surface"].append(_pick("surface"))
        enriched_cols["smoothness"].append(_pick("smoothness"))
        enriched_cols["width"].append(_pick("width"))
        existing_lanes = _clean_tag(row.get("lanes"))
        enriched_cols["lanes_osm"].append(_pick("lanes", fallback=existing_lanes))
        enriched_cols["access"].append(_pick("access"))
        existing_maxspeed = _clean_tag(row.get("maxspeed"))
        enriched_cols["maxspeed_osm"].append(_pick("maxspeed", fallback=existing_maxspeed))
        enriched_cols["maxspeed_forward"].append(_pick("maxspeed:forward"))
        enriched_cols["maxspeed_backward"].append(_pick("maxspeed:backward"))
        enriched_cols["incline"].append(_pick("incline"))
        enriched_cols["sidewalk"].append(_pick("sidewalk"))
        enriched_cols["lit"].append(_pick("lit"))
        enriched_cols["bridge"].append(_pick("bridge"))
        enriched_cols["tunnel"].append(_pick("tunnel"))
        enriched_cols["traffic_calming"].append(_pick("traffic_calming"))

    for col, vals in enriched_cols.items():
        roads[col] = vals

    def _infer_speed_unit(val: str) -> str:
        if val == UNKNOWN:
            return UNKNOWN
        lower = val.lower()
        if "mph" in lower:
            return "mph"
        return "km/h"

    roads["maxspeed_unit"] = [
        _infer_speed_unit(v) for v in roads["maxspeed_osm"]
    ]
    roads["maxspeed_display"] = [
        UNKNOWN
        if v == UNKNOWN
        else (v if any(u in v.lower() for u in ("km/h", "mph")) else f"{v} {u}")
        for v, u in zip(roads["maxspeed_osm"], roads["maxspeed_unit"])
    ]
    return roads


def _build_infra_gdf(
    source_gdf: gpd.GeoDataFrame,
    category: str,
    subtype_cols: list[str],
    roads_gdf: gpd.GeoDataFrame,
    extra_cols: list[str] | None = None,
) -> gpd.GeoDataFrame:
    """Standardize an infrastructure GeoDataFrame with OSM IDs, UNKNOWN defaults, and nearest road."""
    if source_gdf.empty:
        return gpd.GeoDataFrame(
            columns=[
                "infra_id",
                "osm_element_type",
                "osm_element_id",
                "category",
                "subtype",
                "name",
                "nearest_road_segment_id",
                "distance_to_road_m",
                "data_source",
                "raw_tags_json",
                "geometry",
            ],
            geometry="geometry",
            crs="EPSG:4326",
        )

    extra_cols = extra_cols or []
    records: list[dict[str, Any]] = []
    seen_keys: set[tuple[str, str]] = set()

    for idx, row in source_gdf.iterrows():
        elem_type, osm_id = _extract_osm_key(row, idx)
        if (elem_type, osm_id) in seen_keys:
            continue
        seen_keys.add((elem_type, osm_id))

        subtype = UNKNOWN
        for col in subtype_cols:
            val = _clean_tag(row.get(col))
            if val != UNKNOWN:
                subtype = f"{col}={val}" if val in {"yes", "true"} else val
                break

        raw_tags = {}
        for col in source_gdf.columns:
            if col in {"geometry", "id", "element"}:
                continue
            val = _clean_tag(row.get(col))
            if val != UNKNOWN:
                raw_tags[col] = val

        rec: dict[str, Any] = {
            "infra_id": f"{category.upper()}_{elem_type}_{osm_id}",
            "osm_element_type": elem_type,
            "osm_element_id": osm_id,
            "category": category,
            "subtype": subtype,
            "name": _clean_tag(row.get("name")),
            "data_source": "openstreetmap",
            "raw_tags_json": json.dumps(raw_tags, ensure_ascii=False),
            "geometry": row.geometry,
        }
        for col in extra_cols:
            rec[col] = _clean_tag(row.get(col))
        records.append(rec)

    out = gpd.GeoDataFrame(records, geometry="geometry", crs="EPSG:4326")
    return _attach_nearest_road(out, roads_gdf)


def process_all_osm_infrastructure(
    roads_gdf: gpd.GeoDataFrame,
    raw_osm_highways: gpd.GeoDataFrame,
    raw_traffic_infra: gpd.GeoDataFrame,
    raw_pedestrian_infra: gpd.GeoDataFrame,
    raw_other_infra: gpd.GeoDataFrame,
    raw_green_spaces: gpd.GeoDataFrame,
    raw_entrances: gpd.GeoDataFrame,
) -> dict[str, Any]:
    """Process all real OSM road attributes and infrastructure layers without fabricating data."""
    roads_enriched = enrich_roads_with_osm_tags(roads_gdf, raw_osm_highways)

    hw = _dedup_gdf(raw_osm_highways)
    traffic = _dedup_gdf(raw_traffic_infra)
    ped = _dedup_gdf(raw_pedestrian_infra)
    other = _dedup_gdf(raw_other_infra)
    greens = _dedup_gdf(raw_green_spaces)
    entrances = _dedup_gdf(raw_entrances)

    # Combine traffic + highways for complete tag scanning
    combined_traffic = _dedup_gdf(pd.concat([traffic, hw], ignore_index=True))

    # 1. Traffic-calming features (speed breakers / tables)
    tc_mask = (
        combined_traffic["traffic_calming"].notna()
        if "traffic_calming" in combined_traffic.columns
        else pd.Series(False, index=combined_traffic.index)
    )
    traffic_calming_gdf = _build_infra_gdf(
        combined_traffic[tc_mask],
        "traffic_calming",
        ["traffic_calming"],
        roads_enriched,
    )

    # 2. Traffic signals, stop signs, crossings, kerbs
    sig_mask = pd.Series(False, index=combined_traffic.index)
    for col, vals in [
        ("highway", {"traffic_signals", "stop", "crossing", "give_way"}),
        ("crossing", None),
        ("traffic_sign", None),
        ("kerb", None),
    ]:
        if col in combined_traffic.columns:
            if vals is None:
                sig_mask |= combined_traffic[col].notna()
            else:
                sig_mask |= combined_traffic[col].astype(str).isin(vals)
    traffic_signals_signs_gdf = _build_infra_gdf(
        combined_traffic[sig_mask],
        "traffic_signals_signs",
        ["highway", "crossing", "traffic_sign", "kerb"],
        roads_enriched,
        extra_cols=["crossing", "kerb"],
    )

    # 3. Pedestrian infrastructure (footpaths, steps, pedestrian paths, sidewalks)
    ped_mask = pd.Series(False, index=ped.index)
    if "highway" in ped.columns:
        ped_mask |= ped["highway"].astype(str).isin({"footway", "pedestrian", "path", "steps"})
    if "sidewalk" in ped.columns:
        ped_mask |= ped["sidewalk"].notna()
    pedestrian_infra_gdf = _build_infra_gdf(
        ped[ped_mask],
        "pedestrian_infrastructure",
        ["highway", "sidewalk"],
        roads_enriched,
        extra_cols=["surface", "incline"],
    )

    # 4. Streetlights & safety infrastructure (street_lamp, lit=yes, barriers, gates)
    safety_sources = _dedup_gdf(pd.concat([traffic, other, hw, entrances], ignore_index=True))
    safety_mask = pd.Series(False, index=safety_sources.index)
    if "highway" in safety_sources.columns:
        safety_mask |= safety_sources["highway"].astype(str) == "street_lamp"
    if "lit" in safety_sources.columns:
        safety_mask |= safety_sources["lit"].notna()
    if "barrier" in safety_sources.columns:
        safety_mask |= safety_sources["barrier"].notna()
    if "entrance" in safety_sources.columns:
        safety_mask |= safety_sources["entrance"].notna()
    streetlights_safety_gdf = _build_infra_gdf(
        safety_sources[safety_mask],
        "streetlights_safety",
        ["highway", "barrier", "lit", "entrance"],
        roads_enriched,
        extra_cols=["lit", "barrier", "access"],
    )

    # 5. Parking & bus stops / shelters
    pb_sources = _dedup_gdf(pd.concat([ped, other, hw], ignore_index=True))
    pb_mask = pd.Series(False, index=pb_sources.index)
    if "amenity" in pb_sources.columns:
        pb_mask |= pb_sources["amenity"].astype(str).isin({"parking", "bicycle_parking", "motorcycle_parking", "bus_station"})
    if "highway" in pb_sources.columns:
        pb_mask |= pb_sources["highway"].astype(str) == "bus_stop"
    if "public_transport" in pb_sources.columns:
        pb_mask |= pb_sources["public_transport"].notna()
    if "shelter" in pb_sources.columns:
        pb_mask |= pb_sources["shelter"].notna()
    parking_bus_stops_gdf = _build_infra_gdf(
        pb_sources[pb_mask],
        "parking_bus_stops",
        ["amenity", "highway", "public_transport", "shelter"],
        roads_enriched,
        extra_cols=["shelter", "access"],
    )

    # 6. Bridges, tunnels & drainage/waterways
    btd_sources = _dedup_gdf(pd.concat([other, hw], ignore_index=True))
    btd_mask = pd.Series(False, index=btd_sources.index)
    for col in ("bridge", "tunnel", "waterway"):
        if col in btd_sources.columns:
            btd_mask |= btd_sources[col].notna()
    if "natural" in btd_sources.columns:
        btd_mask |= btd_sources["natural"].astype(str) == "water"
    if "man_made" in btd_sources.columns:
        btd_mask |= btd_sources["man_made"].astype(str).isin({"bridge", "drain", "culvert"})
    bridges_tunnels_drainage_gdf = _build_infra_gdf(
        btd_sources[btd_mask],
        "bridges_tunnels_drainage",
        ["bridge", "tunnel", "waterway", "natural", "man_made"],
        roads_enriched,
    )

    # 7. Green spaces & trees
    tree_mask = (
        other["natural"].astype(str).isin({"tree", "tree_row"})
        if "natural" in other.columns
        else pd.Series(False, index=other.index)
    )
    gt_sources = _dedup_gdf(pd.concat([greens, other[tree_mask]], ignore_index=True))
    green_trees_gdf = _build_infra_gdf(
        gt_sources,
        "green_spaces_trees",
        ["natural", "leisure", "landuse"],
        roads_enriched,
    )

    layers = {
        "traffic_calming": traffic_calming_gdf,
        "traffic_signals_signs": traffic_signals_signs_gdf,
        "pedestrian_infrastructure": pedestrian_infra_gdf,
        "streetlights_safety": streetlights_safety_gdf,
        "parking_bus_stops": parking_bus_stops_gdf,
        "bridges_tunnels_drainage": bridges_tunnels_drainage_gdf,
        "green_spaces_trees": green_trees_gdf,
    }

    coverage_report = build_osm_coverage_report(roads_enriched, layers)
    return {
        "roads_enriched": roads_enriched,
        "layers": layers,
        "coverage_report": coverage_report,
    }


def build_osm_coverage_report(
    roads_enriched: gpd.GeoDataFrame,
    layers: dict[str, gpd.GeoDataFrame],
) -> dict[str, Any]:
    """Summarize real OSM infrastructure counts and explicitly document missing/incomplete tags."""
    total_roads = len(roads_enriched)
    speed_limit_roads = int((roads_enriched["maxspeed_osm"] != UNKNOWN).sum())
    surface_roads = int((roads_enriched["surface"] != UNKNOWN).sum())
    smoothness_roads = int((roads_enriched["smoothness"] != UNKNOWN).sum())
    width_roads = int((roads_enriched["width"] != UNKNOWN).sum())
    lanes_roads = int((roads_enriched["lanes_osm"] != UNKNOWN).sum())
    incline_roads = int((roads_enriched["incline"] != UNKNOWN).sum())
    access_roads = int((roads_enriched["access"] != UNKNOWN).sum())

    sig_df = layers["traffic_signals_signs"]
    ped_crossings = int(
        sig_df["subtype"].astype(str).str.contains("crossing|uncontrolled|marked", case=False, na=False).sum()
    ) if not sig_df.empty else 0
    traffic_signals_count = int(
        (sig_df["subtype"] == "traffic_signals").sum()
    ) if not sig_df.empty else 0
    stop_signs_count = int(
        (sig_df["subtype"] == "stop").sum()
    ) if not sig_df.empty else 0

    safety_df = layers["streetlights_safety"]
    street_lamps_count = int(
        (safety_df["subtype"] == "street_lamp").sum()
    ) if not safety_df.empty else 0
    lit_ways_count = int(
        (safety_df["lit"] != UNKNOWN).sum()
    ) if not safety_df.empty and "lit" in safety_df.columns else 0

    category_counts = {k: len(v) for k, v in layers.items()}

    missing_gaps: list[str] = []
    if smoothness_roads == 0:
        missing_gaps.append("Road smoothness tag: 0 segments mapped in OSM.")
    if width_roads == 0:
        missing_gaps.append("Road width tag: 0 segments mapped in OSM.")
    if traffic_signals_count == 0:
        missing_gaps.append("Traffic signals (highway=traffic_signals): 0 mapped in OSM.")
    if stop_signs_count == 0:
        missing_gaps.append("Stop signs (highway=stop): 0 mapped in OSM.")
    if street_lamps_count == 0:
        missing_gaps.append(
            f"Point streetlights (highway=street_lamp): 0 mapped in OSM (only {lit_ways_count} ways carry lit=* tags)."
        )
    if speed_limit_roads < total_roads:
        missing_gaps.append(
            f"Speed limits: only {speed_limit_roads}/{total_roads} road segments have maxspeed mapped in OSM."
        )
    if surface_roads < total_roads:
        missing_gaps.append(
            f"Road surface: only {surface_roads}/{total_roads} road segments have surface mapped in OSM."
        )

    return {
        "data_source": "OpenStreetMap (real records only, no simulated hazards)",
        "road_attribute_coverage": {
            "total_road_segments": total_roads,
            "roads_with_speed_limits": speed_limit_roads,
            "roads_with_surface": surface_roads,
            "roads_with_smoothness": smoothness_roads,
            "roads_with_width": width_roads,
            "roads_with_lanes": lanes_roads,
            "roads_with_incline": incline_roads,
            "roads_with_access_restrictions": access_roads,
        },
        "infrastructure_category_counts": category_counts,
        "specific_feature_counts": {
            "mapped_speed_breakers_traffic_calming": len(layers["traffic_calming"]),
            "pedestrian_crossings": ped_crossings,
            "traffic_signals": traffic_signals_count,
            "stop_signs": stop_signs_count,
            "point_streetlights": street_lamps_count,
            "ways_with_lit_tag": lit_ways_count,
        },
        "missing_and_incomplete_osm_data": missing_gaps,
    }
