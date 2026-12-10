# RoadMemory — Integrated Architecture & Run Guide

## System Overview
1. **FastAPI Backend (`main.py`)** — Central API on port `8000` connecting SQLite, XGBoost, YOLO/OpenCV fallback, GraphSAGE segment risk, NetworkX risk-aware routing, Unity 6.0, and Streamlit.
2. **SQLite Hazard Memory (`database.py`, `roadmemory.db`)** — Persists `hazards`, `reports`, `healthy_passes`, `vehicle_telemetry`, `predictions`, `hazard_status_history`, and `segment_risk_history`.
3. **XGBoost Risk Predictor (`predict.py`, `model/risk_model.joblib`)** — Predicts severity (`Low`, `Medium`, `High`) and probability-weighted `risk_score` from `["hazard_type", "confidence", "imu_impact", "speed"]` (trained on simulated data in `data/training_data_simulated.csv`).
4. **YOLO / Visual Detector (`src/yolo/`)** — Uses Ultralytics YOLOv8 when `model/yolo_hazard.pt` + `ultralytics` are available, or `OpenCVFallbackDetector` (`opencv_fallback`) for simulated camera frames.
5. **GraphSAGE & Risk-Aware Routing (`graph_routing/`)** — Computes segment risk (`output/segment_risk.json`) and shortest vs risk-weighted routes on `output/vit_road_network.json`.
6. **Unity 6.0 Digital Twin (`RoadMemory3D/Assets/Scenes/VIT_Vellore_Campus.unity`)** — Streams simulated telemetry from the 15-vehicle fleet (`RoadMemoryApiClient.cs`), polls hazard status, and visualizes recommended routes.
7. **Streamlit Dashboard (`dashboard.py`)** — Live analytics, hazard resolution, XGBoost predictor, YOLO frame upload, segment risk, vehicle telemetry, and route planner.

## Launch Commands
```powershell
# 1. Start FastAPI Backend
.venv\Scripts\uvicorn.exe main:app --host 127.0.0.1 --port 8000

# 2. Start Streamlit Dashboard (separate terminal)
.venv\Scripts\streamlit.exe run dashboard.py --server.port 8501

# 3. Run Integrated Tests
.venv\Scripts\pytest.exe tests -v
```

## Unity 6.0 Steps
1. Open `RoadMemory3D` in Unity `6000.0.85f2`.
2. Open `Assets/Scenes/VIT_Vellore_Campus.unity`.
3. If integrating for the first time, run **RoadMemory → Integrate 15-Vehicle Fleet Into Main Scene**.
4. Press **Play** to run the 15-vehicle simulation and stream telemetry/hazards/routes with FastAPI.
