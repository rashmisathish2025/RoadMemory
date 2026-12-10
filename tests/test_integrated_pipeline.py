import json
from pathlib import Path
from fastapi.testclient import TestClient

import database
import main


def test_end_to_end_integrated_pipeline(tmp_path, monkeypatch):
    # Use a temporary copy of SQLite DB for isolated persistence testing
    db_file = tmp_path / "test_roadmemory.db"
    monkeypatch.setattr(database, "DB_PATH", str(db_file))
    database.init_db(str(db_file))

    with TestClient(main.app) as client:
        # 1. Health check
        h = client.get("/health")
        assert h.status_code == 200
        hdata = h.json()
        assert hdata["status"] == "ok"
        assert hdata["xgboost_loaded"] is True
        assert hdata["routing_loaded"] is True
        assert hdata["routing_core_nodes"] > 100

        # 2. Telemetry ingestion (Unity -> FastAPI -> SQLite)
        t_resp = client.post("/telemetry", json={
            "vehicle_id": "SUV_01_Navy",
            "vehicle_type": "SUV",
            "x": 168.9,
            "y": 0.055,
            "z": -115.7,
            "speed_kmh": 22.5,
            "heading_deg": 45.0,
            "acceleration": {"x": 0.0, "y": 0.2, "z": 9.81},
            "gyroscope": {"x": 0.0, "y": 1.1, "z": 0.0},
            "road_segment_id": "SEG_1034973038_1034973049_0",
            "is_simulated": True,
        })
        assert t_resp.status_code == 200
        tdata = t_resp.json()
        assert 12.9 <= tdata["latitude"] <= 13.0
        assert 79.1 <= tdata["longitude"] <= 79.2

        t_list = client.get("/telemetry").json()
        assert t_list["count"] >= 1

        # 3. Simulated hazard report -> SQLite + XGBoost
        r_resp = client.post("/report", json={
            "vehicle_id": "SUV_01_Navy",
            "hazard_type": "pothole",
            "confidence": 0.88,
            "x": 168.9,
            "y": 0.0,
            "z": -115.7,
            "road_segment_id": "SEG_1034973038_1034973049_0",
            "imu_impact": 0.72,
            "speed_kmh": 22.5,
            "source": "unity_simulated",
            "is_simulated": True,
        })
        assert r_resp.status_code == 200
        rdata = r_resp.json()
        assert rdata["risk_category"] in ("Low", "Medium", "High")
        assert 0.0 <= rdata["risk_score"] <= 1.0

        # 4. Retrieve and resolve hazard, verify persistence
        haz_list = client.get("/hazards", params={"road_segment_id": "SEG_1034973038_1034973049_0"}).json()
        assert haz_list["count"] == 1
        hid = haz_list["hazards"][0]["hazard_id"]

        res_resp = client.post(f"/hazards/{hid}/resolve")
        assert res_resp.status_code == 200
        assert res_resp.json()["hazard"]["status"] == "Resolved"

        # 5. Direct XGBoost prediction endpoint (valid & invalid)
        p_ok = client.post("/predict/risk", json={
            "hazard_type": "pothole",
            "confidence": 0.9,
            "imu_impact": 0.8,
            "speed": 30.0,
        })
        assert p_ok.status_code == 200
        assert p_ok.json()["predicted_severity"] in ("Low", "Medium", "High")

        p_bad = client.post("/predict/risk", json={
            "hazard_type": "invalid_type",
            "confidence": 0.9,
            "imu_impact": 0.8,
            "speed": 30.0,
        })
        assert p_bad.status_code == 422

        # 6. YOLO / OpenCV fallback detection endpoint on demo image
        demo_img = Path("output/yolo/demo/VEH_01_annotated.jpg")
        if demo_img.exists():
            with demo_img.open("rb") as f:
                d_resp = client.post(
                    "/detect",
                    files={"file": ("VEH_01_annotated.jpg", f, "image/jpeg")},
                    data={
                        "vehicle_id": "SUV_01_Navy",
                        "latitude": "12.9692",
                        "longitude": "79.1559",
                        "speed_kmh": "20.0",
                        "forward": "true",
                    },
                )
            assert d_resp.status_code == 200
            assert d_resp.json()["detector_backend"] in ("yolov8", "opencv_fallback")

        # 7. GraphSAGE segment risk & risk-aware routing
        risk_resp = client.get("/risk/segments", params={"limit": 10})
        assert risk_resp.status_code == 200
        assert len(risk_resp.json()["segments"]) > 0

        nodes_resp = client.get("/nodes", params={"limit": 20}).json()["nodes"]
        route_resp = client.get("/route", params={
            "start": nodes_resp[0]["node_id"],
            "end": nodes_resp[-1]["node_id"],
            "lam": 3.0,
        })
        assert route_resp.status_code == 200
        route_data = route_resp.json()
        assert len(route_data["shortest"]["waypoints"]) >= 1
        assert len(route_data["risk_weighted"]["waypoints"]) >= 1
