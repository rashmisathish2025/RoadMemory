"""Interactive 2D Folium map generator for RoadMemory — VIT Vellore."""

from __future__ import annotations

from pathlib import Path

import folium
from folium.plugins import MarkerCluster
import geopandas as gpd

from src.config import CAMPUS_ORIGIN_LAT, CAMPUS_ORIGIN_LON, INTERACTIVE_MAP_PATH


def _add_title_and_legend(
    fmap: folium.Map,
    road_count: int,
    intersection_count: int,
    node_count: int,
    building_count: int,
) -> None:
    """Attach a clean VIT Vellore title banner and legend overlay to the Folium map."""
    title_html = f"""
    <div style="
        position: fixed;
        top: 12px;
        left: 55px;
        z-index: 9999;
        background: rgba(255, 255, 255, 0.94);
        border: 1px solid #cbd5e1;
        border-radius: 8px;
        padding: 10px 14px;
        box-shadow: 0 2px 8px rgba(0, 0, 0, 0.15);
        font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
        max-width: 370px;
    ">
        <div style="font-size: 15px; font-weight: 700; color: #0f172a;">
            RoadMemory — VIT Vellore 2D Digital Twin
        </div>
        <div style="font-size: 12px; color: #475569; margin-top: 2px;">
            Vellore Institute of Technology, Vellore, Tamil Nadu (OpenStreetMap)
        </div>
        <div style="font-size: 11px; color: #334155; margin-top: 6px; line-height: 1.45;">
            <b>Segments:</b> {road_count} &nbsp;|&nbsp;
            <b>Intersections:</b> {intersection_count} (Nodes: {node_count}) &nbsp;|&nbsp;
            <b>Buildings:</b> {building_count}
        </div>
    </div>
    """

    legend_html = """
    <div style="
        position: fixed;
        bottom: 24px;
        left: 16px;
        z-index: 9999;
        background: rgba(255, 255, 255, 0.94);
        border: 1px solid #cbd5e1;
        border-radius: 8px;
        padding: 10px 12px;
        box-shadow: 0 2px 8px rgba(0, 0, 0, 0.15);
        font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
        font-size: 11.5px;
        color: #1e293b;
        line-height: 1.6;
    ">
        <div style="font-weight: 700; margin-bottom: 4px;">Map Legend</div>
        <div><span style="display:inline-block;width:18px;height:4px;background:#1e40af;vertical-align:middle;margin-right:6px;"></span>Main Roads</div>
        <div><span style="display:inline-block;width:18px;height:3px;background:#2563eb;vertical-align:middle;margin-right:6px;"></span>Internal / Connecting Roads</div>
        <div><span style="display:inline-block;width:18px;border-top:2px dashed #0284c7;vertical-align:middle;margin-right:6px;"></span>Pedestrian Paths</div>
        <div><span style="display:inline-block;width:12px;height:12px;background:#fb923c;border:1px solid #c2410c;vertical-align:middle;margin-right:6px;"></span>Buildings</div>
        <div><span style="display:inline-block;width:10px;height:10px;border-radius:50%;background:#dc2626;border:2px solid #fef08a;vertical-align:middle;margin-right:6px;"></span>Intersections (3+ ways)</div>
        <div><span style="display:inline-block;width:12px;height:12px;background:#86efac;border:1px solid #16a34a;vertical-align:middle;margin-right:6px;"></span>Green Spaces / Trees</div>
        <div><span style="display:inline-block;width:18px;border-top:3px dashed #7e22ce;vertical-align:middle;margin-right:6px;"></span>Subways &amp; Underpasses</div>
        <div><span style="display:inline-block;width:18px;border-top:3px dashed #0f172a;vertical-align:middle;margin-right:6px;"></span>Railway Line</div>
    </div>
    """
    fmap.get_root().html.add_child(folium.Element(title_html))
    fmap.get_root().html.add_child(folium.Element(legend_html))


def create_interactive_map(
    roads_gdf: gpd.GeoDataFrame,
    intersections_gdf: gpd.GeoDataFrame,
    buildings_gdf: gpd.GeoDataFrame,
    green_spaces_gdf: gpd.GeoDataFrame | None = None,
    open_areas_gdf: gpd.GeoDataFrame | None = None,
    entrances_gdf: gpd.GeoDataFrame | None = None,
    infra_layers: dict[str, gpd.GeoDataFrame] | None = None,
    subway_layers: dict[str, gpd.GeoDataFrame] | None = None,
    output_path: Path = INTERACTIVE_MAP_PATH,
) -> Path:
    """Create a polished, layered Folium 2D map of VIT Vellore campus."""
    if roads_gdf.empty or buildings_gdf.empty:
        raise ValueError("Cannot generate interactive map without road and building data.")

    bounds = roads_gdf.total_bounds  # [minx, miny, maxx, maxy]
    center_lat = float((bounds[1] + bounds[3]) / 2.0) if len(bounds) == 4 else CAMPUS_ORIGIN_LAT
    center_lon = float((bounds[0] + bounds[2]) / 2.0) if len(bounds) == 4 else CAMPUS_ORIGIN_LON

    fmap = folium.Map(
        location=[center_lat, center_lon],
        zoom_start=16,
        tiles=None,
        control_scale=True,
    )
    # Clean canvas background fallback if tiles fail to load or are toggled off
    fmap.get_root().header.add_child(
        folium.Element("<style>.leaflet-container { background: #f8fafc; }</style>")
    )
    folium.TileLayer(
        tiles="https://server.arcgisonline.com/ArcGIS/rest/services/World_Street_Map/MapServer/tile/{z}/{y}/{x}",
        attr=(
            "Powered by Esri | Sources: Esri, HERE, Garmin, USGS, Intermap, INCREMENT P, "
            "NRCan, Esri Japan, METI, Esri China (Hong Kong), Esri Korea, Esri (Thailand), "
            "NGCC, &copy; OpenStreetMap contributors, and the GIS User Community"
        ),
        name="Esri World Street Map",
        max_zoom=19,
        control=True,
    ).add_to(fmap)

    if len(bounds) == 4:
        fmap.fit_bounds(
            [[float(bounds[1]), float(bounds[0])], [float(bounds[3]), float(bounds[2])]],
            padding=(20, 20),
        )

    # 1. Green spaces & open areas (background context)
    if green_spaces_gdf is not None and not green_spaces_gdf.empty:
        green_layer = folium.FeatureGroup(name="Green Spaces", show=True)
        folium.GeoJson(
            green_spaces_gdf,
            style_function=lambda _: {
                "fillColor": "#86efac",
                "color": "#16a34a",
                "weight": 1,
                "fillOpacity": 0.30,
            },
            tooltip=folium.GeoJsonTooltip(
                fields=["name", "feature_type"],
                aliases=["Name:", "Type:"],
                sticky=False,
            ),
        ).add_to(green_layer)
        green_layer.add_to(fmap)

    if open_areas_gdf is not None and not open_areas_gdf.empty:
        open_layer = folium.FeatureGroup(name="Open Areas & Parking", show=False)
        folium.GeoJson(
            open_areas_gdf,
            style_function=lambda _: {
                "fillColor": "#fde68a",
                "color": "#ca8a04",
                "weight": 1,
                "fillOpacity": 0.25,
            },
            tooltip=folium.GeoJsonTooltip(
                fields=["name", "feature_type"],
                aliases=["Name:", "Type:"],
                sticky=False,
            ),
        ).add_to(open_layer)
        open_layer.add_to(fmap)

    # 2. Building footprints (orange)
    buildings_layer = folium.FeatureGroup(name="Buildings (Orange)", show=True)
    folium.GeoJson(
        buildings_gdf,
        style_function=lambda _: {
            "fillColor": "#fb923c",
            "color": "#c2410c",
            "weight": 1.2,
            "fillOpacity": 0.65,
        },
        highlight_function=lambda _: {
            "fillColor": "#f97316",
            "color": "#7c2d12",
            "weight": 2.2,
            "fillOpacity": 0.85,
        },
        tooltip=folium.GeoJsonTooltip(
            fields=[
                "name",
                "identification_status",
                "building_category",
                "building_type",
                "area_m2",
                "building_id",
                "name_source",
            ],
            aliases=[
                "Building:",
                "Status:",
                "Category:",
                "OSM Type:",
                "Area (m²):",
                "ID:",
                "Source:",
            ],
            sticky=True,
        ),
    ).add_to(buildings_layer)
    buildings_layer.add_to(fmap)

    # 3. Road layers (blue palette, styled by road_category)
    road_styles = {
        "main_road": (
            "Main Roads (Blue)",
            {"color": "#1e40af", "weight": 5.0, "opacity": 0.92},
        ),
        "internal_road": (
            "Internal Campus Roads (Blue)",
            {"color": "#2563eb", "weight": 3.2, "opacity": 0.88},
        ),
        "connecting_road": (
            "Connecting Roads (Blue)",
            {"color": "#3b82f6", "weight": 2.6, "opacity": 0.85},
        ),
        "pedestrian_path": (
            "Pedestrian Paths (Dashed Blue)",
            {"color": "#0284c7", "weight": 2.0, "opacity": 0.78, "dashArray": "5, 5"},
        ),
    }

    for category, (layer_name, style_dict) in road_styles.items():
        subset = roads_gdf[roads_gdf["road_category"] == category]
        if subset.empty:
            continue
        road_layer = folium.FeatureGroup(name=layer_name, show=True)
        folium.GeoJson(
            subset,
            style_function=lambda _, s=style_dict: s,
            highlight_function=lambda _: {"color": "#0ea5e9", "weight": 6, "opacity": 1.0},
            tooltip=folium.GeoJsonTooltip(
                fields=[
                    "road_segment_id",
                    "name",
                    "road_type",
                    "road_category",
                    "length_m",
                    "direction",
                ],
                aliases=[
                    "Segment ID:",
                    "Name:",
                    "OSM Type:",
                    "Category:",
                    "Length (m):",
                    "Direction:",
                ],
                sticky=True,
            ),
        ).add_to(road_layer)
        road_layer.add_to(fmap)

    # 4. Intersections (clustered when zoomed out, individual when zoomed in) & graph nodes
    intersections_layer = folium.FeatureGroup(name="Intersections (3+ Roads)", show=True)
    intersections_cluster = MarkerCluster(
        options={
            "disableClusteringAtZoom": 17,
            "spiderfyOnMaxZoom": True,
            "showCoverageOnHover": False,
            "maxClusterRadius": 45,
        }
    ).add_to(intersections_layer)
    nodes_layer = folium.FeatureGroup(name="Graph Endpoints / Nodes", show=False)

    for _, row in intersections_gdf.iterrows():
        lat = float(row["latitude"])
        lon = float(row["longitude"])
        is_inter = bool(row["is_intersection"])
        tooltip_html = (
            f"<b>{row['node_id']}</b><br>"
            f"Lat/Lon: {lat:.6f}, {lon:.6f}<br>"
            f"Unity (X, Z): ({row['unity_x_m']}m, {row['unity_z_m']}m)<br>"
            f"Connected segments ({row['connected_segment_count']}): {row['connected_road_segment_ids']}"
        )
        if is_inter:
            folium.Marker(
                location=[lat, lon],
                icon=folium.DivIcon(
                    html=(
                        '<div style="width:10px;height:10px;border-radius:50%;'
                        'background:#dc2626;border:2px solid #fef08a;'
                        'box-shadow:0 0 2px rgba(0,0,0,0.45);"></div>'
                    ),
                    icon_size=(10, 10),
                    icon_anchor=(5, 5),
                ),
                tooltip=folium.Tooltip(tooltip_html, sticky=True),
            ).add_to(intersections_cluster)
        else:
            folium.CircleMarker(
                location=[lat, lon],
                radius=3,
                color="#1e293b",
                weight=1,
                fill=True,
                fill_color="#64748b",
                fill_opacity=0.8,
                tooltip=folium.Tooltip(tooltip_html, sticky=True),
            ).add_to(nodes_layer)

    intersections_layer.add_to(fmap)
    nodes_layer.add_to(fmap)

    # 5. Campus entrances / gates
    if entrances_gdf is not None and not entrances_gdf.empty:
        entrances_layer = folium.FeatureGroup(name="Mapped Gates & Entrances", show=True)
        for _, row in entrances_gdf.iterrows():
            pt = row.geometry
            folium.CircleMarker(
                location=[float(pt.y), float(pt.x)],
                radius=5,
                color="#14532d",
                weight=1.5,
                fill=True,
                fill_color="#22c55e",
                fill_opacity=0.9,
                tooltip=f"{row['name']} ({row['barrier_type']})",
            ).add_to(entrances_layer)
        entrances_layer.add_to(fmap)

    # 6. Organized real OpenStreetMap infrastructure layers (toggleable)
    if infra_layers:
        # 6a. Road Surface and Smoothness
        if "surface" in roads_gdf.columns:
            surface_layer = folium.FeatureGroup(name="Road Surface and Smoothness", show=False)
            surface_colors = {
                "asphalt": "#334155",
                "paved": "#475569",
                "concrete": "#64748b",
                "paving_stones": "#a855f7",
                "compacted": "#b45309",
                "unpaved": "#92400e",
                "dirt": "#78350f",
                "ground": "#78350f",
            }
            folium.GeoJson(
                roads_gdf,
                style_function=lambda feat: {
                    "color": surface_colors.get(
                        str(feat["properties"].get("surface", "UNKNOWN")).lower(), "#cbd5e1"
                    ),
                    "weight": 4.0 if feat["properties"].get("surface", "UNKNOWN") != "UNKNOWN" else 1.5,
                    "opacity": 0.9 if feat["properties"].get("surface", "UNKNOWN") != "UNKNOWN" else 0.45,
                },
                tooltip=folium.GeoJsonTooltip(
                    fields=["road_segment_id", "name", "surface", "smoothness", "width"],
                    aliases=["Segment:", "Name:", "Surface:", "Smoothness:", "Width:"],
                    sticky=True,
                ),
            ).add_to(surface_layer)
            surface_layer.add_to(fmap)

        # 6b. Speed Limits
        if "maxspeed_osm" in roads_gdf.columns:
            speed_roads = roads_gdf[roads_gdf["maxspeed_osm"] != "UNKNOWN"]
            if not speed_roads.empty:
                speed_layer = folium.FeatureGroup(name=f"Speed Limits ({len(speed_roads)} Mapped)", show=False)
                folium.GeoJson(
                    speed_roads,
                    style_function=lambda _: {"color": "#e11d48", "weight": 4.5, "opacity": 0.9},
                    tooltip=folium.GeoJsonTooltip(
                        fields=["road_segment_id", "name", "maxspeed_display", "maxspeed_forward", "maxspeed_backward"],
                        aliases=["Segment:", "Name:", "Maxspeed:", "Forward:", "Backward:"],
                        sticky=True,
                    ),
                ).add_to(speed_layer)
                speed_layer.add_to(fmap)

        def _add_point_or_geom_layer(
            gdf: gpd.GeoDataFrame | None,
            layer_name: str,
            color: str,
            icon_name: str,
            poly_fill: str,
            show: bool,
        ) -> None:
            if gdf is None or gdf.empty:
                return
            fg = folium.FeatureGroup(name=f"{layer_name} ({len(gdf)})", show=show)
            non_points = gdf[~gdf.geometry.geom_type.isin(["Point"])]
            points = gdf[gdf.geometry.geom_type.isin(["Point"])]
            if not non_points.empty:
                folium.GeoJson(
                    non_points,
                    style_function=lambda _, c=color, f=poly_fill: {
                        "color": c,
                        "fillColor": f,
                        "weight": 2.5,
                        "fillOpacity": 0.35,
                    },
                    tooltip=folium.GeoJsonTooltip(
                        fields=["infra_id", "subtype", "name", "nearest_road_segment_id"],
                        aliases=["ID:", "Type:", "Name:", "Nearest Road:"],
                        sticky=True,
                    ),
                ).add_to(fg)
            for _, row in points.iterrows():
                pt = row.geometry
                tip = f"{row['infra_id']} | {row['subtype']} | {row['name']} (Road: {row['nearest_road_segment_id']})"
                folium.Marker(
                    location=[float(pt.y), float(pt.x)],
                    icon=folium.Icon(color=color, icon=icon_name, prefix="fa"),
                    tooltip=folium.Tooltip(tip),
                ).add_to(fg)
            fg.add_to(fmap)

        _add_point_or_geom_layer(
            infra_layers.get("traffic_calming"),
            "Traffic-Calming Features",
            "orange",
            "minus-circle",
            "#fb923c",
            show=True,
        )
        _add_point_or_geom_layer(
            infra_layers.get("traffic_signals_signs"),
            "Traffic Signals and Signs",
            "red",
            "exclamation",
            "#ef4444",
            show=True,
        )
        _add_point_or_geom_layer(
            infra_layers.get("pedestrian_infrastructure"),
            "Pedestrian Infrastructure",
            "cadetblue",
            "male",
            "#38bdf8",
            show=False,
        )
        _add_point_or_geom_layer(
            infra_layers.get("streetlights_safety"),
            "Streetlights and Safety Infrastructure",
            "darkpurple",
            "lightbulb-o",
            "#a855f7",
            show=False,
        )
        _add_point_or_geom_layer(
            infra_layers.get("parking_bus_stops"),
            "Parking and Bus Stops",
            "blue",
            "bus",
            "#60a5fa",
            show=True,
        )
        _add_point_or_geom_layer(
            infra_layers.get("bridges_tunnels_drainage"),
            "Bridges, Tunnels and Drainage",
            "darkblue",
            "tint",
            "#38bdf8",
            show=True,
        )
        _add_point_or_geom_layer(
            infra_layers.get("green_spaces_trees"),
            "Green Spaces and Trees",
            "green",
            "tree",
            "#86efac",
            show=False,
        )

    # 7. Subways, Underground Passages, Covered Walkways, Stairs & Railway
    if subway_layers:
        rail_gdf = subway_layers.get("railway_line")
        if rail_gdf is not None and not rail_gdf.empty:
            rail_fg = folium.FeatureGroup(name=f"Railway Line ({len(rail_gdf)})", show=True)
            folium.GeoJson(
                rail_gdf,
                style_function=lambda _: {"color": "#0f172a", "weight": 3.5, "dashArray": "8, 6", "opacity": 0.9},
            ).add_to(rail_fg)
            rail_fg.add_to(fmap)

        passages_gdf = subway_layers.get("underground_passages")
        if passages_gdf is not None and not passages_gdf.empty:
            sub_fg = folium.FeatureGroup(name=f"Underground Passages & Subways ({len(passages_gdf)})", show=True)
            folium.GeoJson(
                passages_gdf,
                style_function=lambda _: {"color": "#7e22ce", "weight": 5.5, "dashArray": "6, 4", "opacity": 0.95},
                tooltip=folium.GeoJsonTooltip(
                    fields=["feature_id", "name", "classification", "length_m", "crosses_railway", "confidence"],
                    aliases=["ID:", "Name:", "Type:", "Length (m):", "Under Railway:", "Confidence:"],
                    sticky=True,
                ),
            ).add_to(sub_fg)
            sub_fg.add_to(fmap)

        ent_gdf = subway_layers.get("subway_entrances_exits")
        if ent_gdf is not None and not ent_gdf.empty:
            ent_fg = folium.FeatureGroup(name=f"Subway Entrances & Exits ({len(ent_gdf)})", show=True)
            for _, row in ent_gdf.iterrows():
                pt = row.geometry
                folium.CircleMarker(
                    location=[float(pt.y), float(pt.x)],
                    radius=4.5,
                    color="#facc15",
                    weight=1.5,
                    fill=True,
                    fill_color="#7e22ce",
                    fill_opacity=0.95,
                    tooltip=f"{row['point_id']} ({row['point_type']}) — {row['parent_name']}",
                ).add_to(ent_fg)
            ent_fg.add_to(fmap)

        steps_gdf = subway_layers.get("staircases_ramps")
        if steps_gdf is not None and not steps_gdf.empty:
            steps_fg = folium.FeatureGroup(name=f"Subway Staircases & Ramps ({len(steps_gdf)})", show=True)
            folium.GeoJson(
                steps_gdf,
                style_function=lambda _: {"color": "#d97706", "weight": 4.0, "opacity": 0.9},
                tooltip=folium.GeoJsonTooltip(
                    fields=["feature_id", "name", "length_m", "covered"],
                    aliases=["ID:", "Name:", "Length (m):", "Covered:"],
                    sticky=True,
                ),
            ).add_to(steps_fg)
            steps_fg.add_to(fmap)

        cov_gdf = subway_layers.get("covered_walkways")
        if cov_gdf is not None and not cov_gdf.empty:
            cov_fg = folium.FeatureGroup(name=f"Covered Walkways ({len(cov_gdf)})", show=False)
            folium.GeoJson(
                cov_gdf,
                style_function=lambda _: {"color": "#0d9488", "weight": 3.5, "opacity": 0.85},
                tooltip=folium.GeoJsonTooltip(
                    fields=["feature_id", "name", "length_m"],
                    aliases=["ID:", "Name:", "Length (m):"],
                    sticky=True,
                ),
            ).add_to(cov_fg)
            cov_fg.add_to(fmap)

    folium.LayerControl(collapsed=False).add_to(fmap)

    intersection_only_count = int(intersections_gdf["is_intersection"].sum())
    _add_title_and_legend(
        fmap,
        road_count=len(roads_gdf),
        intersection_count=intersection_only_count,
        node_count=len(intersections_gdf),
        building_count=len(buildings_gdf),
    )

    output_path.parent.mkdir(parents=True, exist_ok=True)
    tmp_html = output_path.with_suffix(".tmp.html")
    if tmp_html.exists():
        tmp_html.unlink()
    fmap.save(str(tmp_html))
    tmp_html.replace(output_path)
    return output_path
