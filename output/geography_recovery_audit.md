# RoadMemory3D — Campus Geography Recovery Audit Report

**Backup Created**: `backups/backup_pre_recovery/` (includes `RoadMemory3D/Assets`, `Packages`, `ProjectSettings`, and `output/*.json` / `*.geojson`).

---

## A. Original OSM Dataset (Source of Truth)
- **Roads** (`output/vit_roads.geojson`): `2,271` segments (`1,751` internal, `368` pedestrian, `132` main, `20` connecting)
- **Nodes & Intersections** (`output/vit_intersections.geojson`): `881` nodes (`716` intersections with 3+ segments)
- **Buildings** (`output/vit_buildings.geojson`): `411` footprints (`386` simple polygons, `25` courtyard polygons with `52` interior holes)
- **Coordinate System** (`output/campus_master_metadata.json`): `EPSG:4326` → `EPSG:32644` (UTM Zone 44N), origin `(12.9698° N, 79.1559° E)`, `1 Unity unit = 1.0 m`

## B. Current Unity Scene & StreamingAssets
- `road_master.json`: `2,271` segments, `881` nodes (`0.0°` roundtrip error)
- `vit_buildings_unity.json`: `411` footprints exported
- **Critical Bug Found in `PolygonTriangulator.cs`**: All **`25` courtyard buildings (`52` holes)** failed C# ear-clipping triangulation after `MergeHolesIntoOuterRing` due to coincident bridge-edge vertices, causing `CreateBuildingObject` to return `null` and silently omit all `25` major campus landmarks and courtyard hostels from the Unity scene.

## C. Missing / Hidden Buildings in Current Unity Scene (`25` Failed Triangulations)
| Building ID | Name | Holes | Unity (X, Z) m |
|---|---|---:|---|
| `BLDG_14938176` | Main Building (`MB — Dr. M.G.R. Block`) | 2 | `(-1.64, -59.91)` |
| `BLDG_20827200` | Sir M Visvesvaraya Block (`SMV`) | 7 | `(197.73, -63.19)` |
| `BLDG_20994538` | G.D Naidu Block (`GDN`) | 5 | `(-115.39, 18.37)` |
| `BLDG_20995799` | Silver Jubilee Tower (`SJT`) | 4 | `(873.31, 121.57)` |
| `BLDG_21134208` | Technology Tower (`TT`) | 4 | `(394.38, 90.45)` |
| `BLDG_20992887` | Women's Hostel Block A (`LH-A`) | 1 | `(247.69, -165.41)` |
| `BLDG_21161420` | Mother Teresa Block (`LH-C`) | 1 | `(517.41, 127.26)` |
| `BLDG_21161419` | Jhansi Rani Block (`LH-D`) | 1 | `(589.55, 134.88)` |
| `BLDG_21145439` | Ida Scudder Block (`LH-E`) | 1 | `(666.95, 119.16)` |
| `BLDG_21145438` | LH E Annex | 1 | `(709.22, 112.18)` |
| `BLDG_21145440` | Suu Kyi Block (`LH-F`) | 1 | `(753.72, 126.22)` |
| `BLDG_21239227` | Men's Hostel Block A (`MH-A`) | 1 | `(156.39, 362.97)` |
| `BLDG_21239226` | Men's Hostel Block C (`MH-C`) | 1 | `(249.57, 355.37)` |
| `BLDG_21358623` | Men's Hostel Block D (`MH-D`) | 2 | `(318.57, 346.78)` |
| `BLDG_21358622` | Men's Hostel Block E (`MH-E`) | 2 | `(424.56, 347.40)` |
| `BLDG_21358621` | Men's Hostel Block G (`MH-G`) | 2 | `(421.22, 395.74)` |
| `BLDG_21136438` | Men's Hostel Block K (`MH-K`) | 2 | `(603.60, 271.90)` |
| `BLDG_21136436` | Men's Hostel Block L (`MH-L`) | 1 | `(743.19, 293.34)` |
| `BLDG_21109571` | Men's Hostel Block M (`MH-M`) | 1 | `(903.31, 327.71)` |
| `BLDG_21109570` | Men's Hostel Block N (`MH-N`) | 1 | `(898.61, 575.53)` |
| `BLDG_21111598` | Men's Hostel Block Q (`MH-Q`) | 3 | `(828.24, 446.98)` |
| `BLDG_21116787` | Men's Hostel Block R (`MH-R`) | 2 | `(799.69, 381.63)` |
| `BLDG_21227412` | VIT Guest House | 1 | `(322.77, -223.58)` |
| `BLDG_15792479` | Shristhi Matriculation | 1 | `(1256.84, -202.51)` |
| `BLDG_21136437` | Unidentified Building `BLDG_21136437` | 4 | `(670.59, 285.09)` |

- **Note on A.L. Mudaliar Block (`ALM`)**: Not separately mapped as its own polygon in OSM (located in the Health Centre `BLDG_370765052` / CDMM `BLDG_370764917` west-campus area; not fabricated).

## D. Roads & Coordinate Conversion
- `road_master.json` matches `vit_roads.geojson` (`2,271` segments, `0.0°` roundtrip error). No displaced roads in `road_master.json`.

## E. Incorrect Feature Classifications Found
1. `BLDG_1555145366` (`Main Gate UNI Entrance`) and `BLDG_1530184785` (`3A Gate`) were extruded as `Buildings` instead of `Gates`.
2. `BLDG_93175238` (`Foodys`, `938.4 m²`) was extruded as a building instead of an `OpenGrounds` plaza.
3. `BLDG_1432256652` (`S Block`) is `WOMEN'S HOSTEL` (`LH S Block`), while `BLDG_21109570` (`N Block`), `BLDG_21358621` (`G Block`), `BLDG_1540238549` (`M Annexe`) were tagged `other` instead of `MEN'S HOSTEL`.
4. `BLDG_1095528323` (`G Block`), `BLDG_1095528324` (`H Block`), `BLDG_1557664366` (`J Block`) were tagged `other` instead of `WOMEN'S HOSTEL`.

## F. Recovery Plan
1. Pre-triangulate all `411` footprints + `52` holes in `src/prepare_unity_assets.py` using `shapely.constrained_delaunay_triangles` (`411/411` = `100%` success, `0` failures).
2. Reclassify `Main Gate UNI Entrance` & `3A Gate` to `Gates`, `Foodys` to `OpenGrounds`, and all Men's/Women's Hostels accurately.
3. Update `CampusDataModels.cs`, `BuildingMeshBuilder.cs`, and `CampusSceneBuilder.cs` to use the exact pre-triangulated meshes and clean separate category groups without decorative clutter.
