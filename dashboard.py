import os
import requests
import pandas as pd
import streamlit as st

API_URL = os.environ.get("ROADMEMORY_BACKEND_URL", "http://127.0.0.1:8000")

st.set_page_config(page_title="RoadMemory Monitoring & Analytics", layout="wide")
st.title("RoadMemory — Integrated Campus Hazard & Traffic Dashboard")
st.caption(f"Connected Backend: `{API_URL}` (Simulated & Detected Data Clearly Separated)")


def api_get(path: str, params: dict | None = None):
    r = requests.get(f"{API_URL}{path}", params=params, timeout=4)
    r.raise_for_status()
    return r.json()


def api_post(path: str, json_body: dict | None = None, files=None, data=None):
    r = requests.post(f"{API_URL}{path}", json=json_body, files=files, data=data, timeout=6)
    r.raise_for_status()
    return r.json()


try:
    health = api_get("/health")
    st.success(
        f"Backend Online | XGBoost: {health['xgboost_loaded']} | "
        f"YOLO Backend: {health['yolo_backend']} | "
        f"Road Graph Nodes: {health['routing_core_nodes']}"
    )
except Exception as exc:
    st.error(f"Cannot reach FastAPI backend at {API_URL}: {exc}")
    st.stop()

# ---------------------------------------------------------------------------
# 1. KPI Summary
# ---------------------------------------------------------------------------
hazards_resp = api_get("/hazards", {"limit": 1000})
hazards = hazards_resp.get("hazards", [])
df_haz = pd.DataFrame(hazards)

c1, c2, c3, c4 = st.columns(4)
c1.metric("Total Hazards", len(hazards))
active_cnt = sum(1 for h in hazards if h.get("status") == "Active")
c2.metric("Active Hazards", active_cnt)
resolved_cnt = sum(1 for h in hazards if h.get("status") in ("Resolved", "Probably Repaired"))
c3.metric("Resolved / Repaired", resolved_cnt)
telem_resp = api_get("/telemetry", {"latest_only": True, "limit": 100})
vehicles = telem_resp.get("vehicles", [])
c4.metric("Tracked Vehicles", len(vehicles))

# ---------------------------------------------------------------------------
# 2. Hazards by Severity & Category + Resolution
# ---------------------------------------------------------------------------
tab1, tab2, tab3, tab4, tab5 = st.tabs([
    "Hazards & Resolution",
    "XGBoost Risk Predictor",
    "YOLO Frame Detection",
    "GraphSAGE Segment Risk",
    "Vehicle Telemetry & Routing",
])

with tab1:
    if not df_haz.empty:
        col_a, col_b = st.columns(2)
        with col_a:
            st.subheader("Hazards by Severity")
            st.bar_chart(df_haz["severity"].fillna("Unknown").value_counts())
        with col_b:
            st.subheader("Hazards by Category (Top 15)")
            st.bar_chart(df_haz["hazard_type"].fillna("Unknown").value_counts().head(15))

        st.subheader("Recent Hazards (Simulated vs Detected)")
        cols = [
            "hazard_id", "hazard_type", "road_segment_id", "severity",
            "risk_score", "detection_confidence", "source", "status", "is_simulated", "timestamp"
        ]
        st.dataframe(df_haz[[c for c in cols if c in df_haz.columns]], use_container_width=True)

        st.subheader("Resolve / Update Hazard")
        hid_to_resolve = st.selectbox("Select Hazard ID", df_haz["hazard_id"].tolist())
        if st.button("Mark Hazard Resolved"):
            res = api_post(f"/hazards/{hid_to_resolve}/resolve")
            st.success(f"Updated {hid_to_resolve} -> {res['hazard']['status']}")
            st.rerun()
    else:
        st.info("No hazards stored in SQLite yet.")

with tab2:
    st.subheader("XGBoost Hazard Risk Predictor (Trained on Simulated Data)")
    htype = st.selectbox("Hazard Type", ["pothole", "speed_breaker", "uneven_surface", "waterlogging"])
    conf = st.slider("Detection Confidence", 0.05, 1.0, 0.85)
    imu = st.slider("IMU Impact (0 - 1.2)", 0.0, 1.2, 0.65)
    spd = st.slider("Vehicle Speed (km/h)", 0.0, 80.0, 25.0)
    if st.button("Predict Risk"):
        pred = api_post("/predict/risk", {"hazard_type": htype, "confidence": conf, "imu_impact": imu, "speed": spd})
        st.json(pred)

with tab3:
    st.subheader(f"Visual Hazard Detection (Backend: {health['yolo_backend']})")
    uploaded = st.file_uploader("Upload camera frame (JPG/PNG)", type=["jpg", "jpeg", "png"])
    seg_input = st.text_input("Road Segment ID (optional)", "SEG_1034973038_1034973049_0")
    if uploaded is not None and st.button("Run Detection"):
        resp = api_post(
            "/detect",
            files={"file": (uploaded.name, uploaded.getvalue(), uploaded.type)},
            data={"vehicle_id": "DASHBOARD_CAM", "latitude": "12.9692", "longitude": "79.1559", "road_segment_id": seg_input, "forward": "true"},
        )
        st.json(resp)

with tab4:
    st.subheader("GraphSAGE / Segment Risk Estimates")
    risk_data = api_get("/risk/segments", {"limit": 100})
    st.caption(f"Model: `{risk_data.get('model_used')}` — {risk_data.get('note')}")
    st.dataframe(pd.DataFrame(risk_data.get("segments", [])), use_container_width=True)
    if st.button("Recompute Segment Risk from SQLite Hazard Memory"):
        st.json(api_post("/risk/recompute"))

with tab5:
    st.subheader("Live Vehicle Telemetry")
    if vehicles:
        st.dataframe(pd.DataFrame(vehicles), use_container_width=True)
    else:
        st.info("No vehicle telemetry received yet.")

    st.subheader("Risk-Aware Campus Route Planner")
    nodes_resp = api_get("/nodes", {"limit": 100})
    node_ids = [n["node_id"] for n in nodes_resp.get("nodes", [])]
    if len(node_ids) >= 2:
        s_node = st.selectbox("Start Node", node_ids, index=0)
        e_node = st.selectbox("End Node", node_ids, index=min(10, len(node_ids) - 1))
        lam = st.slider("Risk Weight (lambda)", 0.0, 10.0, 3.0)
        if st.button("Compute Shortest vs Risk-Weighted Route"):
            st.json(api_get("/route", {"start": s_node, "end": e_node, "lam": lam}))
