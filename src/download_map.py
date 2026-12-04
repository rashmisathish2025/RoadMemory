"""Download and cache real OpenStreetMap data for VIT Vellore campus."""

from __future__ import annotations

import logging
import time
from pathlib import Path
from typing import Any

import geopandas as gpd
import networkx as nx
import osmnx as ox

from src.config import (
    DATA_DIR,
    EXTRACTION_CENTER_LAT,
    EXTRACTION_CENTER_LON,
    EXTRACTION_RADIUS_M,
    RAW_BUILDINGS_PATH,
    RAW_CAMPUS_BOUNDARY_PATH,
    RAW_ENTRANCES_PATH,
    RAW_GRAPH_PATH,
    RAW_GREEN_SPACES_PATH,
    RAW_OPEN_AREAS_PATH,
    RAW_OSM_HIGHWAYS_PATH,
    RAW_OTHER_INFRA_PATH,
    RAW_PEDESTRIAN_INFRA_PATH,
    RAW_TRAFFIC_INFRA_PATH,
)

logger = logging.getLogger(__name__)


class DataDownloadError(RuntimeError):
    """Raised when OpenStreetMap data cannot be downloaded or is empty."""


OVERPASS_MIRRORS = [
    "https://overpass-api.de/api",
    "https://overpass.kumi.systems/api",
    "https://maps.mail.ru/osm/tools/overpass/api",
]


def _configure_osmnx() -> None:
    """Configure OSMnx settings for reliable Overpass requests and caching."""
    ox.settings.use_cache = True
    ox.settings.cache_folder = str(DATA_DIR / "osmnx_cache")
    ox.settings.requests_timeout = 35
    ox.settings.overpass_url = OVERPASS_MIRRORS[0]
    ox.settings.log_console = False


def _save_gdf_safely(gdf: gpd.GeoDataFrame, path: Path) -> None:
    """Write a GeoDataFrame to GeoJSON atomically so good cache is never overwritten by empty/partial files."""
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp_path = path.with_suffix(".tmp.geojson")
    if tmp_path.exists():
        tmp_path.unlink()

    if gdf.empty:
        # Write an empty FeatureCollection with explicit CRS only if no good file exists yet
        if not path.exists():
            empty_gdf = gpd.GeoDataFrame(geometry=[], crs="EPSG:4326")
            empty_gdf.to_file(tmp_path, driver="GeoJSON")
            tmp_path.replace(path)
        return

    # Flatten list/dict attributes that GeoJSON drivers may reject, and reset index
    clean = gdf.reset_index().copy()
    for col in clean.columns:
        if col == clean.geometry.name:
            continue
        clean[col] = clean[col].apply(
            lambda v: ", ".join(str(x) for x in v) if isinstance(v, (list, tuple, set)) else v
        )

    clean.to_file(tmp_path, driver="GeoJSON")
    tmp_path.replace(path)


def _save_graph_safely(graph: nx.MultiDiGraph, path: Path) -> None:
    """Save a NetworkX/OSMnx graph to GraphML atomically."""
    if graph.number_of_nodes() == 0 or graph.number_of_edges() == 0:
        raise DataDownloadError("Refusing to save empty road network graph.")
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp_path = path.with_suffix(".tmp.graphml")
    if tmp_path.exists():
        tmp_path.unlink()
    ox.save_graphml(graph, filepath=tmp_path)
    tmp_path.replace(path)


def _fetch_features_safe(
    center_point: tuple[float, float],
    dist: float,
    tags: dict[str, Any],
    label: str,
    max_retries: int = 3,
) -> gpd.GeoDataFrame:
    """Fetch OSM features with OSMnx, retrying transient Overpass 429/5xx errors."""
    last_exc: Exception | None = None
    for attempt in range(1, max_retries + 1):
        ox.settings.overpass_url = OVERPASS_MIRRORS[(attempt - 1) % len(OVERPASS_MIRRORS)]
        try:
            gdf = ox.features_from_point(center_point, tags=tags, dist=dist)
            if gdf is None or gdf.empty:
                logger.warning("No %s features found in OSM for the target area.", label)
                return gpd.GeoDataFrame(geometry=[], crs="EPSG:4326")
            if gdf.crs is None:
                gdf = gdf.set_crs("EPSG:4326")
            else:
                gdf = gdf.to_crs("EPSG:4326")
            return gdf
        except Exception as exc:
            # OSMnx raises InsufficientResponseError when 0 features match a tag query
            if "No matching features" in str(exc) or "InsufficientResponseError" in type(exc).__name__:
                logger.warning("No %s features found in OSM (%s).", label, exc)
                return gpd.GeoDataFrame(geometry=[], crs="EPSG:4326")
            last_exc = exc
            msg = str(exc)
            if attempt < max_retries and any(
                code in msg for code in ("502", "503", "504", "429", "Timeout", "timed out")
            ):
                wait_s = 5 * attempt
                logger.warning(
                    "Overpass temporary error for %s (attempt %d/%d): %s. Retrying in %ds...",
                    label,
                    attempt,
                    max_retries,
                    msg.splitlines()[0],
                    wait_s,
                )
                time.sleep(wait_s)
                continue
            break
    raise DataDownloadError(f"Failed to download {label} from OpenStreetMap: {last_exc}") from last_exc


def download_vit_campus_data(
    center_lat: float = EXTRACTION_CENTER_LAT,
    center_lon: float = EXTRACTION_CENTER_LON,
    radius_m: int = EXTRACTION_RADIUS_M,
    force_refresh: bool = False,
) -> dict[str, Any]:
    """Download or load cached OSM data for VIT Vellore campus.

    Returns a dictionary containing:
    - graph: raw NetworkX MultiDiGraph from OSMnx
    - buildings: GeoDataFrame of building footprints
    - green_spaces: GeoDataFrame of parks, gardens, pitches, grass, woods
    - open_areas: GeoDataFrame of parking, campus grounds, squares
    - entrances: GeoDataFrame of mapped gates/entrances
    - campus_boundary: GeoDataFrame of mapped university boundary (if present)
    - used_cache: bool indicating whether cached files were reused
    """
    DATA_DIR.mkdir(parents=True, exist_ok=True)
    _configure_osmnx()

    cache_ready = (
        RAW_GRAPH_PATH.exists()
        and RAW_BUILDINGS_PATH.exists()
        and RAW_GREEN_SPACES_PATH.exists()
        and RAW_OPEN_AREAS_PATH.exists()
        and RAW_ENTRANCES_PATH.exists()
    )

    if cache_ready and not force_refresh:
        logger.info("Loading cached VIT Vellore OSM data from %s", DATA_DIR)
        graph = ox.load_graphml(RAW_GRAPH_PATH)
        buildings = gpd.read_file(RAW_BUILDINGS_PATH)
        green_spaces = gpd.read_file(RAW_GREEN_SPACES_PATH)
        open_areas = gpd.read_file(RAW_OPEN_AREAS_PATH)
        entrances = gpd.read_file(RAW_ENTRANCES_PATH)
        campus_boundary = (
            gpd.read_file(RAW_CAMPUS_BOUNDARY_PATH)
            if RAW_CAMPUS_BOUNDARY_PATH.exists()
            else gpd.GeoDataFrame(geometry=[], crs="EPSG:4326")
        )
        return {
            "graph": graph,
            "buildings": buildings,
            "green_spaces": green_spaces,
            "open_areas": open_areas,
            "entrances": entrances,
            "campus_boundary": campus_boundary,
            "used_cache": True,
        }

    center_point = (center_lat, center_lon)
    logger.info(
        "Downloading OpenStreetMap data around (%.4f, %.4f) with radius %dm...",
        center_lat,
        center_lon,
        radius_m,
    )

    try:
        # network_type='all' captures internal campus roads, main roads, connecting roads, and pedestrian paths
        graph = ox.graph_from_point(
            center_point,
            dist=radius_m,
            network_type="all",
            simplify=True,
            retain_all=False,
        )
    except Exception as exc:
        raise DataDownloadError(
            f"Network/Overpass failure while downloading road network for VIT Vellore: {exc}"
        ) from exc

    if graph is None or graph.number_of_nodes() == 0 or graph.number_of_edges() == 0:
        raise DataDownloadError(
            "Downloaded road network is empty. Aborting without overwriting existing data."
        )

    buildings = _fetch_features_safe(
        center_point, radius_m, {"building": True}, "buildings"
    )
    if buildings.empty:
        raise DataDownloadError(
            "No building footprints were retrieved from OpenStreetMap. "
            "Check network connectivity or extraction area."
        )

    green_spaces = _fetch_features_safe(
        center_point,
        radius_m,
        {
            "leisure": ["park", "garden", "pitch", "playground", "recreation_ground"],
            "landuse": ["grass", "forest", "meadow", "recreation_ground", "village_green"],
            "natural": ["wood", "scrub", "grassland"],
        },
        "green_spaces",
    )

    open_areas = _fetch_features_safe(
        center_point,
        radius_m,
        {
            "amenity": ["parking", "university"],
            "place": ["square"],
            "landuse": ["campus"],
        },
        "open_areas",
    )

    entrances = _fetch_features_safe(
        center_point,
        radius_m,
        {
            "barrier": ["gate", "lift_gate", "swing_gate"],
            "entrance": True,
        },
        "entrances",
    )

    try:
        campus_boundary = ox.geocode_to_gdf(
            "Vellore Institute of Technology, Vellore, Tamil Nadu, India"
        )
        if campus_boundary.crs is None:
            campus_boundary = campus_boundary.set_crs("EPSG:4326")
        else:
            campus_boundary = campus_boundary.to_crs("EPSG:4326")
    except Exception as exc:
        logger.warning("Could not geocode explicit VIT campus boundary polygon: %s", exc)
        campus_boundary = gpd.GeoDataFrame(geometry=[], crs="EPSG:4326")

    # Persist all datasets safely after validation
    _save_graph_safely(graph, RAW_GRAPH_PATH)
    _save_gdf_safely(buildings, RAW_BUILDINGS_PATH)
    _save_gdf_safely(green_spaces, RAW_GREEN_SPACES_PATH)
    _save_gdf_safely(open_areas, RAW_OPEN_AREAS_PATH)
    _save_gdf_safely(entrances, RAW_ENTRANCES_PATH)
    _save_gdf_safely(campus_boundary, RAW_CAMPUS_BOUNDARY_PATH)

    return {
        "graph": graph,
        "buildings": buildings,
        "green_spaces": green_spaces,
        "open_areas": open_areas,
        "entrances": entrances,
        "campus_boundary": campus_boundary,
        "used_cache": False,
    }


def download_vit_infrastructure_data(
    center_lat: float = EXTRACTION_CENTER_LAT,
    center_lon: float = EXTRACTION_CENTER_LON,
    radius_m: int = EXTRACTION_RADIUS_M,
    force_refresh: bool = False,
) -> dict[str, Any]:
    """Download or load cached real OSM infrastructure layers per category."""
    DATA_DIR.mkdir(parents=True, exist_ok=True)
    _configure_osmnx()
    center_point = (center_lat, center_lon)

    category_specs: list[tuple[str, Path, dict[str, Any]]] = [
        ("osm_highways", RAW_OSM_HIGHWAYS_PATH, {"highway": True}),
        (
            "traffic_infra",
            RAW_TRAFFIC_INFRA_PATH,
            {
                "traffic_calming": True,
                "highway": ["traffic_signals", "stop", "crossing", "give_way"],
                "crossing": True,
                "traffic_sign": True,
                "kerb": True,
                "barrier": [
                    "bollard",
                    "guard_rail",
                    "jersey_barrier",
                    "kerb",
                    "cycle_barrier",
                    "block",
                    "gate",
                    "lift_gate",
                    "swing_gate",
                ],
            },
        ),
        (
            "pedestrian_infra",
            RAW_PEDESTRIAN_INFRA_PATH,
            {
                "highway": ["footway", "pedestrian", "path", "steps", "bus_stop"],
                "public_transport": ["platform", "stop_position"],
                "amenity": ["bus_station"],
                "shelter": True,
                "sidewalk": True,
            },
        ),
        (
            "other_infra",
            RAW_OTHER_INFRA_PATH,
            {
                "highway": "street_lamp",
                "lit": True,
                "amenity": ["parking", "bicycle_parking", "motorcycle_parking"],
                "bridge": True,
                "tunnel": True,
                "man_made": ["bridge", "drain", "culvert"],
                "waterway": True,
                "natural": ["water", "tree", "tree_row"],
            },
        ),
    ]

    results: dict[str, Any] = {}
    all_cached = True
    for name, path, tags in category_specs:
        if path.exists() and not force_refresh:
            logger.info("Using cached %s from %s", name, path.name)
            results[name] = gpd.read_file(path)
        else:
            all_cached = False
            logger.info("Downloading OSM infrastructure category '%s'...", name)
            gdf = _fetch_features_safe(center_point, radius_m, tags, name)
            _save_gdf_safely(gdf, path)
            logger.info("Saved %s (%d records) to %s", name, len(gdf), path.name)
            results[name] = gdf

    results["used_cache"] = all_cached
    return results
