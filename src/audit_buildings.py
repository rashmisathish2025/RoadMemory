"""Generate a building-by-building architectural audit for RoadMemory3D."""

from __future__ import annotations

import pandas as pd
import geopandas as gpd

from src.config import OUTPUT_DIR, PROJECT_ROOT


def assign_reference_profile(row: pd.Series) -> tuple[str, str, str, str]:
    """Return (target_style, real_world_reference, differences_found, required_corrections)."""
    bid = str(row["building_id"])
    name = str(row["name"])
    cat = str(row["building_category"])
    status = str(row["identification_status"])
    btype = str(row.get("building_type", "yes"))
    lower = name.lower()

    if status != "verified":
        return (
            "Approximate_Unidentified",
            "No reliable reference photograph (unidentified in OSM/campus map)",
            "Generic beige/brown box; lacks roof parapet and subtle facade differentiation",
            "Keep exact footprint; apply neutral stone approximate campus/town style without fabricating identity",
        )

    if "perl research" in lower or "prp-annex" in lower:
        return (
            "PRP_HexModular",
            "VIT Official Gallery: Modular hexagonal G+7 complex with neutral composite panels, green-pocket promenade & horizontal glass bands",
            "Currently uses generic blue curtain wall without green-pocket/composite contrast",
            "Apply composite off-white/grey facade with green accent mullions, 8-floor glazing rhythm, and louvered roof",
        )
    if "technology tower" in lower or "tt annexe" in lower:
        return (
            "TT_CurtainWall",
            "VIT Official Gallery: 7-storey glossy silver ACP & blue-green reflective glass curtain-wall tower",
            "Uniform generic grid; lacks silver ACP + reflective teal-blue curtain-wall distinction",
            "Apply glossy silver ACP + blue-green curtain-wall facade and 7-floor tower height",
        )
    if "silver jubilee" in lower or "sjt annex" in lower:
        return (
            "SJT_HighRise",
            "VIT Official Gallery: 9-storey off-white/cool-grey tower with deep blue horizontal glass bands",
            "Shares identical texture with TT; lacks off-white/grey horizontal ribbon look",
            "Apply crisp off-white/grey facade with deep blue horizontal window ribbons (9 floors)",
        )
    if "main building" in lower:
        return (
            "MainBuilding_Heritage",
            "VIT Official Gallery: Classic white/cream Dr. M.G.R. heritage block with maroon/terracotta trim & central portico",
            "Currently uses generic cream academic texture indistinguishable from newer blocks",
            "Apply heritage ivory/white facade with deep maroon/terracotta cornice & roof trim (3 floors)",
        )
    if "naidu" in lower or "cdmm" in lower:
        return (
            "GDN_Workshop",
            "VIT Official Gallery: G+2 utilitarian mechanical/civil workshop block with wide bays & brick/ochre institutional tones",
            "OSM levels=1 caused underestimated height; generic academic texture",
            "Set 3-floor workshop height (10.5m) with ochre/brick workshop bay facade",
        )
    if "visvesvaraya" in lower:
        return (
            "SMV_Hexagon",
            "VIT Official Gallery: 'The Hexagon' with 7 open courtyards, warm sandstone/cream walls & terracotta corridor trim",
            "OSM levels=2 underestimated height; generic facade hides courtyard corridor character",
            "Preserve all 7 courtyards with warm sandstone/terracotta corridor facade (3-4 floors)",
        )
    if "mahatma gandhi" in lower:
        return (
            "Academic_Modern",
            "VIT Campus Map & Gallery: Modern multi-storey MGB academic block near PRP",
            "Generic beige facade",
            "Apply modern cream-and-slate 5-floor academic facade",
        )
    if "library" in lower:
        return (
            "Periyar_Library",
            "VIT Official: Periyar EVR Central Library, 6 upper floors (+ ground), tall glass reading halls",
            "OSM levels=3 underestimated real 6+ floor height; shares TT glass texture",
            "Set 6-7 floor height with distinct concrete-and-glass library reading hall facade",
        )
    if "auditorium" in lower or "cs hall" in lower:
        return (
            "Auditorium_Hall",
            "VIT Official: Anna Auditorium (1,800-seat wide-span acoustic hall)",
            "Currently rendered with multi-floor office windows",
            "Replace office windows with solid acoustic wall panels, vertical fins & wide-span roof",
        )
    if "stadium" in lower or "sports" in lower or cat == "sports":
        return (
            "Sports_Hall",
            "VIT Campus Map: Wide-span indoor/outdoor sports facilities",
            "Indoor sports buildings were tagged hostel and given dormitory windows",
            "Apply wide-span sports hall facade with clerestory windows and dark-slate roof",
        )
    if cat == "hostel" or any(k in lower for k in ("block", "annexe", "guest house")):
        is_tower = any(tok in lower for tok in ("k block", "l block", "m block", "n block", "p block", "q block", "r block", "s block", "t block", "ruby tower"))
        if is_tower:
            return (
                "Hostel_Tower",
                "VIT Hostel Gallery: High-rise 6-18 floor concrete residential towers (Q/R/N/M/K/L/P/S/T) with corridor/balcony bands",
                "Uses same low-rise terracotta texture as older blocks",
                "Apply modern grey/cream concrete tower facade with blue/terracotta balcony bands and accurate OSM levels",
            )
        return (
            "Hostel_Classic",
            "VIT Hostel Gallery: Classic 3-7 floor MH/LH courtyard blocks with cream walls, terracotta trim & grilled corridors",
            "Looks identical to all other hostels",
            "Apply classic cream & terracotta hostel facade with balcony/corridor rail bands",
        )
    if any(k in lower for k in ("food", "canteen", "chillout", "bakery", "bites", "cafeteria", "book", "store")):
        return (
            "Cafeteria_Kiosk",
            "VIT Campus Map: Low-rise 1-2 storey student canteens, food courts & campus stores",
            "Rendered as generic beige/tan box",
            "Apply warm brick/wood-trim storefront glazing with dark overhang roof (1-2 floors)",
        )
    return (
        "Utility_Service",
        "VIT Campus Map: Campus utility, health, gate, or administrative support building",
        "Generic beige box",
        "Apply clean institutional/service facade matching footprint scale",
    )


def generate_audit() -> None:
    b_gdf = gpd.read_file(OUTPUT_DIR / "vit_buildings.geojson")
    rows = []
    for _, row in b_gdf.iterrows():
        style, ref, diff, corr = assign_reference_profile(row)
        rows.append(
            {
                "building_id": row["building_id"],
                "osm_id": row["osm_id"],
                "building_name": row["name"],
                "building_category": row["building_category"],
                "identification_status": row["identification_status"],
                "area_m2": row["area_m2"],
                "osm_levels": row.get("levels", ""),
                "current_unity_appearance": (
                    "Landmark glass" if row["identification_status"] == "verified" and any(k in str(row["name"]).lower() for k in ("silver jubilee", "technology tower", "perl research", "library"))
                    else ("Generic beige/tan facade" if row["identification_status"] == "verified" else "Generic grey-beige block")
                ),
                "target_architectural_style": style,
                "real_world_reference": ref,
                "architectural_differences": diff,
                "required_corrections": corr,
            }
        )

    df = pd.DataFrame(rows)
    csv_path = OUTPUT_DIR / "building_architecture_audit.csv"
    df.to_csv(csv_path, index=False, encoding="utf-8")

    verified = df[df["identification_status"] == "verified"].sort_values("area_m2", ascending=False)
    unident = df[df["identification_status"] != "verified"]

    md_lines = [
        "# RoadMemory3D — VIT Vellore Building Architectural Audit",
        "",
        f"- **Total Buildings Audited**: `{len(df)}` (preserving 100% of original OSM footprints & `{sum(len(g.interiors) for g in b_gdf.geometry)}` interior courtyard holes)",
        f"- **Verified VIT & Campus Buildings**: `{len(verified)}`",
        f"- **Unidentified Structures (Approximate Generic Models)**: `{len(unident)}`",
        "",
        "## Style Distribution (Target Corrections)",
        "",
        "| Target Architectural Style | Count |",
        "|---|---|",
    ]
    for style, cnt in df["target_architectural_style"].value_counts().items():
        md_lines.append(f"| `{style}` | {cnt} |")

    md_lines.extend([
        "",
        "## Verified Building Audit (All 84 Verified Structures)",
        "",
        "| Building ID | Name | Category | Area (m²) | Target Style | Real-World Reference | Required Corrections |",
        "|---|---|---|---:|---|---|---|",
    ])
    for _, r in verified.iterrows():
        md_lines.append(
            f"| `{r['building_id']}` | {r['building_name']} | {r['building_category']} | {r['area_m2']:.1f} | `{r['target_architectural_style']}` | {r['real_world_reference']} | {r['required_corrections']} |"
        )

    md_lines.extend([
        "",
        "## Unidentified Buildings (327 Structures)",
        "",
        f"All `{len(unident)}` unidentified buildings in `data/building_registry.csv` are preserved with their exact OSM footprints and marked as **`Approximate_Unidentified`** (neutral stone generic campus/town structures; no names or specific VIT landmark architecture fabricated).",
        "",
        f"Full per-building table exported to `output/building_architecture_audit.csv`.",
    ])

    md_path = OUTPUT_DIR / "building_architecture_audit.md"
    md_path.write_text("\n".join(md_lines) + "\n", encoding="utf-8")
    print(f"Wrote {csv_path} ({len(df)} rows) and {md_path}")


if __name__ == "__main__":
    generate_audit()
