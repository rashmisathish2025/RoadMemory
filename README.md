# RoadMemory — VIT Vellore 2D Digital Twin (Phase 1)

Geographically accurate 2D digital twin of **Vellore Institute of Technology (VIT), Vellore, Tamil Nadu, India** built from real OpenStreetMap data, with Unity-ready coordinate conversion and structured exports for Phase 2+ 3D simulation, virtual sensors, hazard detection, and risk-weighted routing.

## Project Structure

```
RoadMemory/
├── main.py                      # End-to-end pipeline entry point
├── requirements.txt             # Python dependencies
├── README.md                    # Documentation
├── src/
│   ├── config.py                # Campus origin, extraction area, file paths
│   ├── download_map.py          # OSMnx downloader with caching & atomic saves
│   ├── process_roads.py         # Road segment & intersection extraction + stable IDs
│   ├── process_buildings.py     # Building footprints, green spaces, open areas, gates
│   ├── road_graph.py            # NetworkX MultiDiGraph construction & validation
│   ├── coordinate_converter.py  # WGS84 (lat/lon) <-> Unity local (X, Z) metres
│   ├── map_visualizer.py        # Interactive Folium 2D campus map
│   └── export_unity.py          # GeoJSON, GraphML, and Unity JSON exports
├── data/                        # Cached raw OpenStreetMap files
├── output/                      # Generated map and Unity-compatible exports
└── tests/                       # Pytest suite
```

## Setup & Running

```powershell
# 1. Create and activate virtual environment (Python 3.11+)
python -m venv .venv
.venv\Scripts\Activate.ps1

# 2. Install dependencies
pip install -r requirements.txt

# 3. Run the pipeline (uses cached OSM data after first download)
python main.py

# Force re-download from OpenStreetMap:
python main.py --refresh

# 4. Run tests
pytest -v
```

## Unity Coordinate System

`src/coordinate_converter.py` projects WGS84 (`EPSG:4326`) coordinates into **WGS84 / UTM Zone 44N (`EPSG:32644`)** and shifts them relative to a consistent campus local origin:

- **Origin `(0, 0, 0)`**: `12.9698° N, 79.1559° E`
- **+X axis**: East (metres)
- **+Y axis**: Up (metres, `0.0` on the 2D ground plane)
- **+Z axis**: North (metres)
- **Scale**: `1.0 Unity unit = 1.0 metre`

Original `lat` and `lon` values are preserved alongside `unity_x_m` and `unity_z_m` in all exports.

## Outputs

- `output/vit_campus_2d.html` — Interactive Folium 2D map (blue roads by hierarchy, orange buildings, red/yellow intersections, green spaces, layer controls, and tooltips).
- `output/vit_roads.geojson` — Road segments with `road_segment_id`, endpoints, length, type, and direction.
- `output/vit_intersections.geojson` — Graph nodes/intersections with lat/lon, Unity X/Z, and connected segment IDs.
- `output/vit_buildings.geojson` — Building footprints with category, area (m²), and Unity centroid coordinates.
- `output/vit_campus.graphml` — Structured NetworkX road graph for GraphSAGE / routing.
- `output/vit_road_network.json` — Unity-ready JSON containing coordinate system metadata, nodes, road waypoints, connectivity, and placeholder fields (`traversal_cost_m`, `hazard_count`, `risk_score`) for future RoadMemory AI modules.
