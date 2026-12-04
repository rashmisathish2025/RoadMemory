"""Process OpenStreetMap buildings, green spaces, open areas, and entrances."""

from __future__ import annotations

import math
from pathlib import Path
from typing import Any

import geopandas as gpd
import pandas as pd

from src.config import DATA_DIR, UTM_EPSG
from src.coordinate_converter import CoordinateConverter

BUILDING_REGISTRY_PATH = DATA_DIR / "building_registry.csv"

# Geographically verified building names matched against the official VIT Vellore
# Office of Students' Welfare Campus Map (https://vit.ac.in/files/Campus-Map.jpg)
# and explicit OpenStreetMap tags (addr:housename, amenity, brand).
VERIFIED_BUILDING_OVERRIDES: dict[str, dict[str, str]] = {
    "BLDG_93175157": {
        "building_name": "GDN Canteen",
        "building_category": "amenity",
        "source": "VIT Vellore Official Campus Map (vit.ac.in/files/Campus-Map.jpg)",
    },
    "BLDG_93175158": {
        "building_name": "Central Store",
        "building_category": "amenity",
        "source": "VIT Vellore Official Campus Map (vit.ac.in/files/Campus-Map.jpg)",
    },
    "BLDG_21145438": {
        "building_name": "LH E Annex",
        "building_category": "hostel",
        "source": "VIT Vellore Official Campus Map (vit.ac.in/files/Campus-Map.jpg)",
    },
    "BLDG_412303843": {
        "building_name": "SJT Annex",
        "building_category": "academic",
        "source": "VIT Vellore Official Campus Map (vit.ac.in/files/Campus-Map.jpg)",
    },
    "BLDG_1544710246": {
        "building_name": "Powerhouse",
        "building_category": "amenity",
        "source": "VIT Vellore Official Campus Map (vit.ac.in/files/Campus-Map.jpg)",
    },
    "BLDG_1543934178": {
        "building_name": "PRP-Annex",
        "building_category": "academic",
        "source": "VIT Vellore Official Campus Map (vit.ac.in/files/Campus-Map.jpg)",
    },
    "BLDG_1540524509": {
        "building_name": "MH N Annexe",
        "building_category": "hostel",
        "source": "VIT Vellore Official Campus Map (vit.ac.in/files/Campus-Map.jpg)",
    },
    "BLDG_1095528147": {
        "building_name": "Comfort Inn",
        "building_category": "amenity",
        "source": "OpenStreetMap tag (addr:housename)",
    },
    "BLDG_1428296785": {
        "building_name": "Fire Station",
        "building_category": "amenity",
        "source": "OpenStreetMap tag (amenity=fire_station)",
    },
    "BLDG_1552515794": {
        "building_name": "Amazon Parcel Locker",
        "building_category": "amenity",
        "source": "OpenStreetMap tag (brand/amenity)",
    },
    "BLDG_1167593101": {
        "building_name": "Cafeteria",
        "building_category": "amenity",
        "source": "OpenStreetMap tag (amenity=fast_food)",
    },
}


def _clean_text(value: Any, default: str = "") -> str:
    if value is None:
        return default
    if isinstance(value, float) and math.isnan(value):
        return default
    text = str(value).strip()
    return "" if text.lower() in {"nan", "none"} else text


def _pick_first(row: Any, columns: list[str], default: str = "") -> str:
    for col in columns:
        if col in row.index:
            val = _clean_text(row[col])
            if val:
                return val
    return default


def classify_building(name: str, building_tag: str, amenity_tag: str) -> str:
    """Classify an OSM building into a semantic campus category."""
    combined = f"{name} {building_tag} {amenity_tag}".lower()
    if any(k in combined for k in ("library", "periyar")):
        return "library"
    if any(k in combined for k in ("hostel", "dorm", "block -", "men's", "ladies", "mh ", "lh ")):
        return "hostel"
    if any(
        k in combined
        for k in (
            "academic",
            "university",
            "school",
            "college",
            "auditorium",
            "technology tower",
            "silver jubilee",
            "gandhi",
            "pearl research",
            "mb ",
            "sjt",
            "prp",
            "smv",
            "cdmm",
            "gdn",
        )
    ):
        return "academic"
    if any(k in combined for k in ("stadium", "sports", "gym", "swimming")):
        return "sports"
    if any(k in combined for k in ("canteen", "food", "hospital", "clinic", "bank", "atm", "shop")):
        return "amenity"
    return "other"


def _load_registry_overrides(registry_path: Path | None) -> dict[str, dict[str, str]]:
    """Load verified building overrides from building_registry.csv if available."""
    merged = dict(VERIFIED_BUILDING_OVERRIDES)
    if registry_path and registry_path.exists():
        reg_df = pd.read_csv(registry_path, dtype=str).fillna("")
        for _, reg_row in reg_df.iterrows():
            bid = reg_row.get("building_id", "").strip()
            status = reg_row.get("identification_status", "").strip().lower()
            bname = reg_row.get("building_name", "").strip()
            if bid and status == "verified" and bname:
                merged[bid] = {
                    "building_name": bname,
                    "building_category": reg_row.get("building_category", "").strip() or "other",
                    "source": reg_row.get("source", "").strip() or "building_registry.csv",
                }
    return merged


def export_building_registry(
    buildings_gdf: gpd.GeoDataFrame,
    registry_path: Path = BUILDING_REGISTRY_PATH,
) -> Path:
    """Write data/building_registry.csv preserving all building IDs and coordinates."""
    registry_path.parent.mkdir(parents=True, exist_ok=True)
    reg_df = pd.DataFrame(
        {
            "building_id": buildings_gdf["building_id"],
            "building_name": buildings_gdf["name"],
            "building_category": buildings_gdf["building_category"],
            "latitude": buildings_gdf["centroid_lat"],
            "longitude": buildings_gdf["centroid_lon"],
            "identification_status": buildings_gdf["identification_status"],
            "source": buildings_gdf["name_source"],
        }
    )
    tmp_path = registry_path.with_suffix(".tmp.csv")
    if tmp_path.exists():
        tmp_path.unlink()
    reg_df.to_csv(tmp_path, index=False, encoding="utf-8")
    tmp_path.replace(registry_path)
    return registry_path


def process_buildings(
    raw_buildings: gpd.GeoDataFrame,
    converter: CoordinateConverter | None = None,
    registry_path: Path | None = BUILDING_REGISTRY_PATH,
) -> gpd.GeoDataFrame:
    """Clean and enrich OSM building footprints with area, category, and Unity coordinates."""
    if raw_buildings is None or raw_buildings.empty:
        raise ValueError("Building dataset is empty; cannot process buildings.")

    conv = converter or CoordinateConverter()
    overrides = _load_registry_overrides(registry_path)
    gdf = raw_buildings.copy()
    if gdf.crs is None:
        gdf = gdf.set_crs("EPSG:4326")
    else:
        gdf = gdf.to_crs("EPSG:4326")

    # Keep polygon footprints only
    gdf = gdf[gdf.geometry.notnull() & gdf.geometry.geom_type.isin(["Polygon", "MultiPolygon"])].copy()
    if gdf.empty:
        raise ValueError("No valid Polygon/MultiPolygon building footprints found.")

    utm_gdf = gdf.to_crs(UTM_EPSG)
    areas_m2 = utm_gdf.geometry.area.round(2)
    centroids_wgs84 = utm_gdf.geometry.centroid.to_crs("EPSG:4326")

    records: list[dict[str, Any]] = []
    for idx, row in gdf.iterrows():
        osm_id = _pick_first(row, ["id", "osmid", "element_id"], default=str(idx))
        building_id = f"BLDG_{osm_id}"
        osm_name = _pick_first(row, ["name", "name:en", "short_name"], default="")
        building_tag = _pick_first(row, ["building"], default="yes")
        amenity_tag = _pick_first(row, ["amenity"], default="")
        levels = _pick_first(row, ["building:levels"], default="")

        if osm_name:
            display_name = osm_name
            category = classify_building(osm_name, building_tag, amenity_tag)
            status = "verified"
            name_source = "OpenStreetMap"
        elif building_id in overrides:
            override = overrides[building_id]
            display_name = override["building_name"]
            category = override.get("building_category") or classify_building(
                display_name, building_tag, amenity_tag
            )
            status = "verified"
            name_source = override.get("source", "VIT Vellore Official Campus Map")
        else:
            display_name = f"Unidentified Building {building_id}"
            category = classify_building("", building_tag, amenity_tag)
            status = "unidentified"
            name_source = "OpenStreetMap (unnamed)"

        centroid_pt = centroids_wgs84.loc[idx]
        c_lat = round(float(centroid_pt.y), 7)
        c_lon = round(float(centroid_pt.x), 7)
        ux, uz = conv.latlon_to_unity_xz(c_lat, c_lon)

        records.append(
            {
                "building_id": building_id,
                "osm_id": str(osm_id),
                "name": display_name,
                "has_osm_name": bool(osm_name),
                "identification_status": status,
                "name_source": name_source,
                "building_type": building_tag,
                "building_category": category,
                "amenity": amenity_tag,
                "levels": levels,
                "area_m2": float(areas_m2.loc[idx]),
                "centroid_lat": c_lat,
                "centroid_lon": c_lon,
                "unity_x_m": ux,
                "unity_y_m": 0.0,
                "unity_z_m": uz,
                "data_source": "openstreetmap",
                "geometry": row.geometry,
            }
        )

    return gpd.GeoDataFrame(records, geometry="geometry", crs="EPSG:4326")


def process_polygon_features(
    raw_gdf: gpd.GeoDataFrame, feature_group: str
) -> gpd.GeoDataFrame:
    """Clean green spaces or open areas for visualization and inspection."""
    if raw_gdf is None or raw_gdf.empty:
        return gpd.GeoDataFrame(
            columns=["feature_id", "name", "feature_type", "feature_group", "data_source", "geometry"],
            geometry="geometry",
            crs="EPSG:4326",
        )

    gdf = raw_gdf.copy()
    if gdf.crs is None:
        gdf = gdf.set_crs("EPSG:4326")
    else:
        gdf = gdf.to_crs("EPSG:4326")

    gdf = gdf[gdf.geometry.notnull() & gdf.geometry.geom_type.isin(["Polygon", "MultiPolygon"])].copy()
    records: list[dict[str, Any]] = []
    for idx, row in gdf.iterrows():
        osm_id = _pick_first(row, ["id", "osmid"], default=str(idx))
        name = _pick_first(row, ["name"], default="")
        ftype = _pick_first(row, ["leisure", "landuse", "natural", "amenity", "place"], default=feature_group)
        records.append(
            {
                "feature_id": f"{feature_group.upper()}_{osm_id}",
                "name": name if name else ftype.replace("_", " ").title(),
                "feature_type": ftype,
                "feature_group": feature_group,
                "data_source": "openstreetmap",
                "geometry": row.geometry,
            }
        )
    return gpd.GeoDataFrame(records, geometry="geometry", crs="EPSG:4326")


def process_entrances(raw_entrances: gpd.GeoDataFrame) -> gpd.GeoDataFrame:
    """Clean mapped campus gates/entrances (Point geometries)."""
    if raw_entrances is None or raw_entrances.empty:
        return gpd.GeoDataFrame(
            columns=["entrance_id", "name", "barrier_type", "data_source", "geometry"],
            geometry="geometry",
            crs="EPSG:4326",
        )

    gdf = raw_entrances.copy()
    if gdf.crs is None:
        gdf = gdf.set_crs("EPSG:4326")
    else:
        gdf = gdf.to_crs("EPSG:4326")

    gdf = gdf[gdf.geometry.notnull()].copy()
    records: list[dict[str, Any]] = []
    for idx, row in gdf.iterrows():
        geom = row.geometry if row.geometry.geom_type == "Point" else row.geometry.centroid
        osm_id = _pick_first(row, ["id", "osmid"], default=str(idx))
        name = _pick_first(row, ["name"], default="")
        barrier = _pick_first(row, ["barrier", "entrance"], default="gate")
        records.append(
            {
                "entrance_id": f"GATE_{osm_id}",
                "name": name if name else f"Mapped {barrier.replace('_', ' ').title()}",
                "barrier_type": barrier,
                "data_source": "openstreetmap",
                "geometry": geom,
            }
        )
    return gpd.GeoDataFrame(records, geometry="geometry", crs="EPSG:4326")
