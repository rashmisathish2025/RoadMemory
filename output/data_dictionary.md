# RoadMemory — VIT Vellore Master Dataset Data Dictionary

## 1. Coordinate System & Scale (Unity 3D Ready)
- **Source CRS**: `EPSG:4326` (WGS84 Latitude / Longitude)
- **Projected CRS**: `EPSG:32644` (WGS84 / UTM Zone 44N)
- **Local Origin `(0.0, 0.0, 0.0)`**: `12.9698° N, 79.1559° E` (UTM Easting `299967.8635 m`, Northing `1434518.6872 m`)
- **Unity Axes**: `+X = East (metres)`, `+Y = Up (0.0 on 2D plane)`, `+Z = North (metres)`
- **Scale**: `1.0 Unity world unit = 1.0 metre`

> Missing OSM attributes are explicitly recorded as `"UNKNOWN"` (never fabricated).

---

## 2. `output/road_master.json`

### Top-Level Keys
| Field | Type | Description |
|---|---|---|
| `metadata` | object | Project info, coordinate system, and total segment/node/linked counts. |
| `nodes` | array | All road graph nodes and intersections. |
| `road_segments` | array | Consolidated road segments with OSM attributes, waypoints, and linked infrastructure. |

### `nodes[]` Object Fields
| Field | Type | Description |
|---|---|---|
| `node_id` | string | Stable RoadMemory node ID (`NODE_<osm_node_id>`). |
| `osm_node_id` | string | Original OpenStreetMap node ID. |
| `lat`, `lon` | float | WGS84 latitude and longitude. |
| `unity_x_m`, `unity_y_m`, `unity_z_m` | float | Local Unity 3D coordinates in metres. |
| `degree` | int | Number of connected road segments. |
| `is_intersection` | bool | `true` when `degree >= 3`. |
| `connected_road_segment_ids` | array[string] | List of connected `road_segment_id` values. |
| `data_source` | string | `"openstreetmap"`. |

### `road_segments[]` Object Fields
| Field | Type | Description |
|---|---|---|
| `road_segment_id` | string | Stable deterministic segment ID (`SEG_<u_osm>_<v_osm>_<key>`). |
| `osm_id` | string | Original OpenStreetMap way ID(s). |
| `start_node_id`, `end_node_id` | string | Endpoint `node_id` references matching `nodes[]`. |
| `name` | string | OSM road name or `"UNKNOWN"`. |
| `road_type` | string | Raw OSM `highway` tag (e.g. `residential`, `service`, `primary`, `footway`). |
| `road_category` | string | Normalized category: `main_road`, `internal_road`, `connecting_road`, `pedestrian_path`. |
| `length_m` | float | Segment length in metres. |
| `oneway` | bool | `true` if one-way restriction is mapped in OSM. |
| `direction` | string | `"oneway"` or `"bidirectional"`. |
| `attributes` | object | Real OSM tags (`surface`, `smoothness`, `width`, `lanes`, `access`, `maxspeed`, `maxspeed_unit`, `maxspeed_display`, `maxspeed_forward`, `maxspeed_backward`, `incline`, `sidewalk`, `lit`, `bridge`, `tunnel`, `traffic_calming`); missing values are `"UNKNOWN"`. |
| `waypoints` | array[object] | Ordered polyline vertices `{lat, lon, x_m, y_m, z_m}`. |
| `linked_infrastructure_count` | int | Number of OSM infrastructure features linked to this segment. |
| `linked_infrastructure` | array[object] | Linked infrastructure items `{infra_id, category, subtype, name, osm_element_type, osm_element_id, distance_to_road_m, lat, lon, unity_x_m, unity_z_m, data_source}`. |
| `future_modules` | object | Hooks for Phase 3+: `traversal_cost_m`, `hazard_count`, `risk_score`, `xgboost_risk_class`, `graphsage_node_edge_id`, `yolo_detections`. |

---

## 3. `data/building_registry.csv` & `output/vit_buildings.geojson`
| Field | Type | Description |
|---|---|---|
| `building_id` | string | Stable building ID (`BLDG_<osm_id>`). |
| `building_name` / `name` | string | Verified name or `Unidentified Building <building_id>`. |
| `building_category` | string | Semantic category (`academic`, `hostel`, `library`, `sports`, `amenity`, `other`). |
| `latitude`, `longitude` | float | Building footprint centroid in WGS84. |
| `unity_x_m`, `unity_y_m`, `unity_z_m` | float | Building centroid in Unity local metres (in GeoJSON). |
| `area_m2` | float | Footprint area in square metres (`EPSG:32644`). |
| `identification_status` | string | `"verified"` or `"unidentified"`. |
| `source` / `name_source` | string | Provenance (`OpenStreetMap`, `VIT Vellore Official Campus Map`, or `OpenStreetMap (unnamed)`). |

---

## 4. `output/infrastructure/*.geojson` & `*.csv`
| Field | Type | Description |
|---|---|---|
| `infra_id` | string | Unique infrastructure ID (`<CATEGORY>_<element>_<osm_id>`). |
| `osm_element_type`, `osm_element_id` | string | Original OSM element type (`node`/`way`/`relation`) and ID. |
| `category`, `subtype` | string | Infrastructure category and OSM tag subtype. |
| `name` | string | OSM name or `"UNKNOWN"`. |
| `nearest_road_segment_id` | string | Nearest `road_segment_id` within `35 m`, or `"UNKNOWN"`. |
| `distance_to_road_m` | float | Distance to nearest road segment in metres (`-1.0` if > `35 m`). |
| `raw_tags_json` | string | JSON-encoded original OSM tags. |
| `data_source` | string | `"openstreetmap"`. |
