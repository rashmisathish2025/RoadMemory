"""One-command demo seeder & backup verification script for RoadMemory presentation.

Usage:
    1. Start FastAPI:  .venv\\Scripts\\uvicorn.exe main:app --host 127.0.0.1 --port 8000
    2. Seed & verify:  .venv\\Scripts\\python.exe demo_seed.py
"""
import json
import os
from pathlib import Path
import requests
from src.campus_boundary import is_xz_inside_campus

API_URL = os.environ.get("ROADMEMORY_BACKEND_URL", "http://127.0.0.1:8000")


def main():
    print(f"Checking backend at {API_URL}...")
    health = requests.get(f"{API_URL}/health", timeout=5).json()
    print("Health:", health)

    hazards_path = Path("RoadMemory3D/Assets/StreamingAssets/road_hazards_unity.json")
    if hazards_path.exists():
        data = json.loads(hazards_path.read_text(encoding="utf-8"))
        items = []
        for h in data.get("hazards", []):
            hx, hz = h.get("unity_x_m", 0.0), h.get("unity_z_m", 0.0)
            if not is_xz_inside_campus(hx, hz):
                continue
            items.append({
                "hazard_id": h.get("hazard_id"),
                "hazard_type": h.get("hazard_type", "pothole"),
                "road_segment_id": h.get("road_segment_id", "UNKNOWN"),
                "x": h.get("unity_x_m", 0.0),
                "y": h.get("unity_y_m", 0.0),
                "z": h.get("unity_z_m", 0.0),
                "severity": h.get("severity", "Medium"),
                "risk_score": h.get("risk_score", 0.5),
                "detection_confidence": 0.90,
                "source": "unity_simulated",
                "status": "Active",
                "is_simulated": True,
            })
        resp = requests.post(f"{API_URL}/hazards/bulk", json={"hazards": items}, timeout=20).json()
        print(f"Seeded {resp.get('ingested', 0)} simulated Unity campus hazards into SQLite.")

    sample_vehicles = [
        ("SUV_01_Navy", "SUV", 168.9, -115.7, 22.0, "SEG_1034973038_1034973049_0"),
        ("Sedan_01_Crimson", "Sedan", 88.0, 394.7, 20.0, "SEG_1035391385_1035448738_0"),
        ("Shuttle_01_VITBlue", "Shuttle", -61.3, -109.0, 14.0, "SEG_1035469399_1035470407_0"),
        ("Scooter_01_Red", "Scooter", 361.2, 308.5, 18.0, "SEG_1035448715_1035421348_0"),
        ("Buggy_01_CampusGreen", "Buggy", 452.3, 155.1, 12.0, "SEG_1035547452_14041614628_0"),
        ("Bicycle_01_Blue", "Bicycle", 891.9, 356.0, 10.0, "SEG_1035421345_11711562130_0"),
    ]
    for vid, vtype, x, z, spd, seg in sample_vehicles:
        requests.post(
            f"{API_URL}/telemetry",
            json={
                "vehicle_id": vid,
                "vehicle_type": vtype,
                "x": x,
                "y": 0.055,
                "z": z,
                "speed_kmh": spd,
                "heading_deg": 45.0,
                "road_segment_id": seg,
                "is_simulated": True,
            },
            timeout=5,
        )
    print(f"Seeded {len(sample_vehicles)} demonstration vehicle telemetry records.")

    pred = requests.post(
        f"{API_URL}/predict/risk",
        json={"hazard_type": "pothole", "confidence": 0.90, "imu_impact": 0.78, "speed": 28.0},
        timeout=5,
    ).json()
    print("Sample XGBoost Prediction:", pred)

    route = requests.get(
        f"{API_URL}/route",
        params={"start": "NODE_728330708", "end": "NODE_14040730563", "lam": 3.0},
        timeout=5,
    ).json()
    print(
        f"Sample Route: shortest={route['shortest']['distance_m']}m (risk={route['shortest']['risk_exposure']}), "
        f"risk_weighted={route['risk_weighted']['distance_m']}m (risk={route['risk_weighted']['risk_exposure']})"
    )


if __name__ == "__main__":
    main()
