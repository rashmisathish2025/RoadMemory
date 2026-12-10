from __future__ import annotations

import json
import math
import os
from contextlib import asynccontextmanager
from datetime import datetime
from pathlib import Path
from typing import Any, Optional

from fastapi import FastAPI, File, Form, HTTPException, Query, UploadFile
from pydantic import BaseModel, Field

from database import get_conn, init_db
from src.campus_boundary import get_campus_segment_ids, is_xz_inside_campus
from src.coordinate_converter import CoordinateConverter

try:
    from predict import is_model_loaded as xgb_loaded, predict_risk_detailed as xgb_predict_detailed
except Exception as exc:
    print("XGBoost model not loaded:", exc)
    xgb_loaded = lambda: False
    xgb_predict_detailed = None

try:
    from graph_routing.routing import RoadRouter
    from graph_routing.common import RISK_JSON
except Exception as exc:
    print("Graph routing not loaded:", exc)
    RoadRouter = None
    RISK_JSON = Path("output/segment_risk.json")

try:
    import cv2
    import numpy as np
    from src.yolo.detector import get_detector
    from src.yolo.pipeline import VehicleContext, build_events
    from src.yolo.schema import CLASS_NAMES as YOLO_CLASSES
except Exception as exc:
    print("YOLO module not loaded:", exc)
    cv2 = None
    np = None
    get_detector = None
    VehicleContext = None
    build_events = None
    YOLO_CLASSES = []

MATCH_DISTANCE_M = 15.0
HEALTHY_PASSES_NEEDED = 3
GRID = 0.0005  # ~55 m fallback grid cell if no road_segment_id supplied

_converter: Optional[CoordinateConverter] = None
_router: Optional[Any] = None
_yolo_detector: Optional[Any] = None


def get_converter() -> CoordinateConverter:
    global _converter
    if _converter is None:
        _converter = CoordinateConverter()
    return _converter


def get_router() -> Optional[Any]:
    global _router
    if _router is None and RoadRouter is not None:
        _router = RoadRouter()
    return _router


def get_yolo():
    global _yolo_detector
    if _yolo_detector is None and get_detector is not None:
        _yolo_detector = get_detector(os.environ.get("ROADMEMORY_DETECTOR", "auto"))
    return _yolo_detector


@asynccontextmanager
async def lifespan(app: FastAPI):
    init_db()
    yield


app = FastAPI(title="RoadMemory Integrated Backend", version="2.0.0", lifespan=lifespan)


# ---------------------------------------------------------------------------
# Pydantic Schemas
# ---------------------------------------------------------------------------

class Report(BaseModel):
    vehicle_id: str
    hazard_type: str
    confidence: float = Field(..., ge=0.0, le=1.0)
    latitude: Optional[float] = None
    longitude: Optional[float] = None
    x: Optional[float] = None
    y: Optional[float] = 0.0
    z: Optional[float] = None
    road_segment_id: Optional[str] = None
    external_hazard_id: Optional[str] = None
    imu_impact: Optional[float] = Field(default=None, ge=0.0)
    imu_raw: Optional[dict] = None
    vehicle_speed: Optional[float] = Field(default=None, ge=0.0)
    speed_kmh: Optional[float] = Field(default=None, ge=0.0)
    severity: Optional[str] = None
    source: Optional[str] = "api"
    is_simulated: bool = True
    timestamp: Optional[str] = None


class BulkHazardItem(BaseModel):
    hazard_id: Optional[str] = None
    hazard_type: str
    road_segment_id: str
    latitude: Optional[float] = None
    longitude: Optional[float] = None
    x: Optional[float] = None
    y: Optional[float] = 0.0
    z: Optional[float] = None
    severity: Optional[str] = "Medium"
    risk_score: Optional[float] = None
    detection_confidence: float = 0.85
    source: str = "unity_simulated"
    status: str = "Active"
    is_simulated: bool = True
    timestamp: Optional[str] = None


class BulkHazardRequest(BaseModel):
    hazards: list[BulkHazardItem]


class Pass(BaseModel):
    vehicle_id: str
    road_segment_id: Optional[str] = None
    latitude: Optional[float] = None
    longitude: Optional[float] = None
    x: Optional[float] = None
    z: Optional[float] = None
    sensors_ok: bool = True
    timestamp: Optional[str] = None


class TelemetryReading(BaseModel):
    vehicle_id: str
    vehicle_type: str = "Car"
    latitude: Optional[float] = None
    longitude: Optional[float] = None
    x: Optional[float] = None
    y: Optional[float] = 0.0
    z: Optional[float] = None
    speed_kmh: float = Field(default=0.0, ge=0.0)
    heading_deg: float = 0.0
    acceleration: Optional[dict[str, float]] = None
    gyroscope: Optional[dict[str, float]] = None
    road_segment_id: Optional[str] = None
    is_simulated: bool = True
    timestamp: Optional[str] = None


class PredictRequest(BaseModel):
    hazard_type: str
    confidence: float = Field(..., ge=0.0, le=1.0)
    imu_impact: float = Field(..., ge=0.0)
    speed: float = Field(..., ge=0.0)


class HazardStatusUpdate(BaseModel):
    status: str
    note: Optional[str] = None


# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------

def now() -> str:
    return datetime.now().isoformat(timespec="seconds")


def resolve_coords(
    lat: Optional[float], lon: Optional[float], x: Optional[float], y: Optional[float], z: Optional[float]
) -> tuple[float, float, float, float, float]:
    conv = get_converter()
    if lat is not None and lon is not None:
        ux, uz = conv.latlon_to_unity_xz(lat, lon)
        rx, ry, rz = float(x if x is not None else ux), float(y or 0.0), float(z if z is not None else uz)
        rlat, rlon = float(lat), float(lon)
    elif x is not None and z is not None:
        wlat, wlon = conv.unity_xz_to_latlon(x, z)
        rx, ry, rz = float(x), float(y or 0.0), float(z)
        rlat, rlon = round(wlat, 7), round(wlon, 7)
    else:
        raise HTTPException(status_code=422, detail="Either (latitude, longitude) or (x, z) coordinates must be provided.")

    if not is_xz_inside_campus(rx, rz):
        raise HTTPException(status_code=422, detail=f"Coordinates ({rx:.1f}, {rz:.1f}) lie outside the verified VIT Vellore campus boundary.")
    return rlat, rlon, rx, ry, rz


def validate_campus_segment(road_segment_id: Optional[str]) -> None:
    if not road_segment_id or road_segment_id.startswith("cell_"):
        return
    campus_ids = get_campus_segment_ids()
    if campus_ids and road_segment_id not in campus_ids:
        raise HTTPException(status_code=422, detail=f"Road segment '{road_segment_id}' lies outside the verified VIT Vellore campus boundary.")


def segment_from_gps(lat: float, lon: float) -> str:
    return f"cell_{round(lat / GRID)}_{round(lon / GRID)}"


def distance_m(lat1: float, lon1: float, lat2: float, lon2: float) -> float:
    R = 6371000.0
    p1, p2 = math.radians(lat1), math.radians(lat2)
    dp, dl = p2 - p1, math.radians(lon2 - lon1)
    a = math.sin(dp / 2) ** 2 + math.cos(p1) * math.cos(p2) * math.sin(dl / 2) ** 2
    return 2.0 * R * math.asin(math.sqrt(a))


def imu_from_raw(raw: Optional[dict]) -> float:
    if not raw:
        return 0.0
    dz = abs(float(raw.get("accel_z", 9.81)) - 9.81)
    dx = abs(float(raw.get("accel_x", 0.0)))
    dy = abs(float(raw.get("accel_y", 0.0)))
    return min(1.0, max(dz, dx, dy) / 10.0)


def rule_risk(confidence: float, imu_impact: float, speed: float) -> tuple[str, float]:
    score = round(min(1.0, confidence * 0.4 + min(imu_impact, 1.0) * 0.5 + min(speed / 100.0, 1.0) * 0.1), 4)
    label = "High" if score > 0.7 else "Medium" if score > 0.4 else "Low"
    return label, score


def evaluate_risk(hazard_type: str, confidence: float, imu_impact: float, speed: float) -> tuple[str, float, str]:
    if xgb_predict_detailed is not None and xgb_loaded():
        try:
            res = xgb_predict_detailed(hazard_type, confidence, imu_impact, speed, strict=False)
            return res["predicted_severity"], res["risk_score"], "xgboost_risk_classifier"
        except Exception as exc:
            print("XGBoost prediction error, falling back to rule:", exc)
    label, score = rule_risk(confidence, imu_impact, speed)
    return label, score, "rule_fallback"


def _ingest_hazard_record(
    *,
    vehicle_id: str,
    hazard_type: str,
    confidence: float,
    lat: float,
    lon: float,
    x: float,
    y: float,
    z: float,
    road_segment_id: str,
    imu_impact: float,
    speed: float,
    source: str,
    is_simulated: bool,
    ts: str,
    external_hazard_id: Optional[str] = None,
    override_severity: Optional[str] = None,
    override_risk_score: Optional[float] = None,
) -> dict[str, Any]:
    pred_sev, pred_score, model_used = evaluate_risk(hazard_type, confidence, imu_impact, speed)
    severity = override_severity or pred_sev
    risk_score = override_risk_score if override_risk_score is not None else pred_score

    conn = get_conn()
    try:
        cur = conn.cursor()
        match = None
        if external_hazard_id:
            match = cur.execute(
                "SELECT * FROM hazards WHERE external_hazard_id=?", (external_hazard_id,)
            ).fetchone()

        if match is None:
            rows = cur.execute(
                "SELECT * FROM hazards WHERE road_segment_id=? AND hazard_type=?",
                (road_segment_id, hazard_type),
            ).fetchall()
            for h in rows:
                if h["latitude"] is not None and h["longitude"] is not None:
                    if distance_m(lat, lon, h["latitude"], h["longitude"]) <= MATCH_DISTANCE_M:
                        match = h
                        break

        if match:
            hazard_id = match["hazard_id"]
            old_conf = float(match["confidence"] or 0.0)
            new_conf = round(min(0.99, old_conf + (1.0 - old_conf) * confidence * 0.5), 4)
            cur.execute(
                """UPDATE hazards
                   SET confidence=?, report_count=report_count+1, last_seen=?,
                       severity=?, risk_score=?, status='Active',
                       x=COALESCE(x, ?), y=COALESCE(y, ?), z=COALESCE(z, ?)
                   WHERE hazard_id=?""",
                (new_conf, ts, severity, risk_score, x, y, z, hazard_id),
            )
            action = "updated_existing"
        else:
            ext_id = external_hazard_id or None
            cur.execute(
                """INSERT INTO hazards
                   (external_hazard_id, hazard_type, road_segment_id, latitude, longitude,
                    x, y, z, severity, risk_score, confidence, source, status,
                    report_count, first_seen, last_seen, is_simulated)
                   VALUES (?,?,?,?,?,?,?,?,?,?,?,?,'Active',1,?,?,?)""",
                (
                    ext_id, hazard_type, road_segment_id, lat, lon,
                    x, y, z, severity, risk_score, confidence, source,
                    ts, ts, 1 if is_simulated else 0,
                ),
            )
            hazard_id = cur.lastrowid
            if not ext_id:
                ext_id = f"HAZ_{hazard_id:04d}"
                cur.execute("UPDATE hazards SET external_hazard_id=? WHERE hazard_id=?", (ext_id, hazard_id))
            action = "created_new"

        cur.execute(
            """INSERT INTO reports
               (hazard_id, vehicle_id, hazard_type, yolo_confidence, imu_impact,
                vehicle_speed, risk_category, latitude, longitude, timestamp)
               VALUES (?,?,?,?,?,?,?,?,?,?)""",
            (hazard_id, vehicle_id, hazard_type, confidence, imu_impact, speed, severity, lat, lon, ts),
        )

        cur.execute(
            """INSERT INTO predictions
               (hazard_id, road_segment_id, model_name, hazard_type, confidence,
                imu_impact, speed_kmh, predicted_severity, risk_score, is_simulated, timestamp)
               VALUES (?,?,?,?,?,?,?,?,?,?,?)""",
            (hazard_id, road_segment_id, model_used, hazard_type, confidence, imu_impact, speed, pred_sev, pred_score, 1 if is_simulated else 0, ts),
        )

        conn.commit()
    finally:
        conn.close()

    router = get_router()
    if router is not None:
        router.update_risk({road_segment_id: float(risk_score)})

    return {
        "hazard_id": hazard_id,
        "road_segment_id": road_segment_id,
        "action": action,
        "severity": severity,
        "risk_score": risk_score,
        "model_used": model_used,
    }


def _row_to_hazard_dict(row) -> dict[str, Any]:
    d = dict(row)
    return {
        "hazard_id": d.get("external_hazard_id") or f"HAZ_{d['hazard_id']:04d}",
        "db_id": d["hazard_id"],
        "hazard_type": d["hazard_type"],
        "latitude": d["latitude"],
        "longitude": d["longitude"],
        "x": d.get("x"),
        "y": d.get("y"),
        "z": d.get("z"),
        "road_segment_id": d["road_segment_id"],
        "severity": d["severity"],
        "risk_score": d.get("risk_score"),
        "detection_confidence": d["confidence"],
        "source": d.get("source") or "api",
        "status": d["status"],
        "report_count": d.get("report_count", 1),
        "timestamp": d.get("last_seen") or d.get("first_seen"),
        "first_seen": d.get("first_seen"),
        "last_seen": d.get("last_seen"),
        "is_simulated": bool(d.get("is_simulated", 1)),
    }


# ---------------------------------------------------------------------------
# Health & System Endpoints
# ---------------------------------------------------------------------------

@app.get("/health")
def health():
    router = get_router()
    yolo_det = get_yolo()
    conn = get_conn()
    try:
        hazard_count = conn.execute("SELECT COUNT(*) FROM hazards").fetchone()[0]
        active_count = conn.execute("SELECT COUNT(*) FROM hazards WHERE status='Active'").fetchone()[0]
        telemetry_count = conn.execute("SELECT COUNT(*) FROM vehicle_telemetry").fetchone()[0]
    finally:
        conn.close()

    return {
        "status": "ok",
        "database": "connected",
        "hazards_total": hazard_count,
        "hazards_active": active_count,
        "telemetry_records": telemetry_count,
        "xgboost_loaded": xgb_loaded(),
        "yolo_backend": yolo_det.backend if yolo_det is not None else "unavailable",
        "yolo_classes": YOLO_CLASSES,
        "routing_loaded": router is not None,
        "routing_core_nodes": len(router.core) if router is not None else 0,
        "routing_segments": len(router.segments) if router is not None else 0,
    }


# ---------------------------------------------------------------------------
# Vehicle Telemetry Endpoints
# ---------------------------------------------------------------------------

@app.post("/telemetry")
def ingest_telemetry(t: TelemetryReading):
    ts = t.timestamp or now()
    lat, lon, x, y, z = resolve_coords(t.latitude, t.longitude, t.x, t.y, t.z)
    validate_campus_segment(t.road_segment_id)
    ax = (t.acceleration or {}).get("x", 0.0)
    ay = (t.acceleration or {}).get("y", 0.0)
    az = (t.acceleration or {}).get("z", 9.81)
    gx = (t.gyroscope or {}).get("x", 0.0)
    gy = (t.gyroscope or {}).get("y", 0.0)
    gz = (t.gyroscope or {}).get("z", 0.0)

    conn = get_conn()
    try:
        cur = conn.cursor()
        cur.execute(
            """INSERT INTO vehicle_telemetry
               (vehicle_id, vehicle_type, latitude, longitude, x, y, z,
                speed_kmh, heading_deg, accel_x, accel_y, accel_z,
                gyro_x, gyro_y, gyro_z, road_segment_id, is_simulated, timestamp)
               VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)""",
            (
                t.vehicle_id, t.vehicle_type, lat, lon, x, y, z,
                t.speed_kmh, t.heading_deg, ax, ay, az,
                gx, gy, gz, t.road_segment_id, 1 if t.is_simulated else 0, ts,
            ),
        )
        conn.commit()
        tid = cur.lastrowid
    finally:
        conn.close()

    return {
        "telemetry_id": tid,
        "vehicle_id": t.vehicle_id,
        "vehicle_type": t.vehicle_type,
        "latitude": lat,
        "longitude": lon,
        "x": x,
        "y": y,
        "z": z,
        "speed_kmh": t.speed_kmh,
        "road_segment_id": t.road_segment_id,
        "is_simulated": t.is_simulated,
        "timestamp": ts,
    }


@app.get("/telemetry")
def get_telemetry(latest_only: bool = True, limit: int = Query(default=50, ge=1, le=500)):
    conn = get_conn()
    try:
        if latest_only:
            rows = conn.execute(
                """SELECT vt.* FROM vehicle_telemetry vt
                   INNER JOIN (
                       SELECT vehicle_id, MAX(telemetry_id) AS max_id
                       FROM vehicle_telemetry GROUP BY vehicle_id
                   ) latest ON vt.telemetry_id = latest.max_id
                   ORDER BY vt.telemetry_id DESC LIMIT ?""",
                (limit,),
            ).fetchall()
        else:
            rows = conn.execute(
                "SELECT * FROM vehicle_telemetry ORDER BY telemetry_id DESC LIMIT ?",
                (limit,),
            ).fetchall()
        return {"count": len(rows), "vehicles": [dict(r) for r in rows]}
    finally:
        conn.close()


# ---------------------------------------------------------------------------
# Hazard Ingestion, Retrieval, and Resolution
# ---------------------------------------------------------------------------

@app.post("/report")
def report(r: Report):
    ts = r.timestamp or now()
    lat, lon, x, y, z = resolve_coords(r.latitude, r.longitude, r.x, r.y, r.z)
    validate_campus_segment(r.road_segment_id)
    seg = r.road_segment_id or segment_from_gps(lat, lon)
    imu = r.imu_impact if r.imu_impact is not None else imu_from_raw(r.imu_raw)
    speed = r.vehicle_speed if r.vehicle_speed is not None else (r.speed_kmh or 0.0)

    res = _ingest_hazard_record(
        vehicle_id=r.vehicle_id,
        hazard_type=r.hazard_type,
        confidence=r.confidence,
        lat=lat,
        lon=lon,
        x=x,
        y=y,
        z=z,
        road_segment_id=seg,
        imu_impact=imu,
        speed=speed,
        source=r.source or "api",
        is_simulated=r.is_simulated,
        ts=ts,
        external_hazard_id=r.external_hazard_id,
        override_severity=r.severity,
    )
    return {
        "hazard_id": res["hazard_id"],
        "segment": res["road_segment_id"],
        "action": res["action"],
        "risk_category": res["severity"],
        "risk_score": res["risk_score"],
        "model_used": res["model_used"],
    }


@app.post("/hazards/bulk")
def bulk_ingest_hazards(payload: BulkHazardRequest):
    results = []
    for item in payload.hazards:
        ts = item.timestamp or now()
        lat, lon, x, y, z = resolve_coords(item.latitude, item.longitude, item.x, item.y, item.z)
        res = _ingest_hazard_record(
            vehicle_id="UNITY_SIM",
            hazard_type=item.hazard_type,
            confidence=item.detection_confidence,
            lat=lat,
            lon=lon,
            x=x,
            y=y,
            z=z,
            road_segment_id=item.road_segment_id,
            imu_impact=0.35,
            speed=20.0,
            source=item.source,
            is_simulated=item.is_simulated,
            ts=ts,
            external_hazard_id=item.hazard_id,
            override_severity=item.severity,
            override_risk_score=item.risk_score,
        )
        results.append(res)
    return {"ingested": len(results), "results": results}


@app.get("/hazards")
def list_hazards(
    status: Optional[str] = None,
    hazard_type: Optional[str] = None,
    severity: Optional[str] = None,
    road_segment_id: Optional[str] = None,
    source: Optional[str] = None,
    lat: Optional[float] = None,
    lon: Optional[float] = None,
    radius_m: float = Query(default=50.0, gt=0.0),
    limit: int = Query(default=500, ge=1, le=2000),
):
    clauses = []
    params: list[Any] = []
    if status:
        clauses.append("status=?")
        params.append(status)
    if hazard_type:
        clauses.append("hazard_type=?")
        params.append(hazard_type)
    if severity:
        clauses.append("severity=?")
        params.append(severity)
    if road_segment_id:
        clauses.append("road_segment_id=?")
        params.append(road_segment_id)
    if source:
        clauses.append("source=?")
        params.append(source)

    where = ("WHERE " + " AND ".join(clauses)) if clauses else ""
    conn = get_conn()
    try:
        rows = conn.execute(
            f"SELECT * FROM hazards {where} ORDER BY hazard_id DESC LIMIT ?",
            (*params, limit),
        ).fetchall()
    finally:
        conn.close()

    items = [_row_to_hazard_dict(r) for r in rows]
    if lat is not None and lon is not None:
        items = [
            it for it in items
            if it["latitude"] is not None and it["longitude"] is not None
            and distance_m(lat, lon, it["latitude"], it["longitude"]) <= radius_m
        ]

    return {"count": len(items), "hazards": items}


@app.patch("/hazards/{hazard_id}/status")
def update_hazard_status(hazard_id: str, body: HazardStatusUpdate):
    ts = now()
    conn = get_conn()
    try:
        cur = conn.cursor()
        row = cur.execute(
            "SELECT * FROM hazards WHERE external_hazard_id=? OR CAST(hazard_id AS TEXT)=?",
            (hazard_id, hazard_id),
        ).fetchone()
        if row is None:
            raise HTTPException(status_code=404, detail=f"Hazard '{hazard_id}' not found")

        old_status = row["status"]
        resolved_at = ts if body.status in ("Resolved", "Probably Repaired") else row["resolved_at"]
        cur.execute(
            "UPDATE hazards SET status=?, resolved_at=? WHERE hazard_id=?",
            (body.status, resolved_at, row["hazard_id"]),
        )
        cur.execute(
            """INSERT INTO hazard_status_history (hazard_id, old_status, new_status, note, changed_at)
               VALUES (?,?,?,?,?)""",
            (row["hazard_id"], old_status, body.status, body.note, ts),
        )
        conn.commit()
        updated = cur.execute("SELECT * FROM hazards WHERE hazard_id=?", (row["hazard_id"],)).fetchone()
    finally:
        conn.close()

    router = get_router()
    if router is not None and body.status in ("Resolved", "Probably Repaired"):
        router.update_risk({updated["road_segment_id"]: 0.2})

    return {"status": "updated", "hazard": _row_to_hazard_dict(updated)}


@app.post("/hazards/{hazard_id}/resolve")
def resolve_hazard(hazard_id: str, note: Optional[str] = "Resolved via API"):
    return update_hazard_status(hazard_id, HazardStatusUpdate(status="Resolved", note=note))


@app.post("/pass")
def healthy_pass(p: Pass):
    ts = p.timestamp or now()
    seg = p.road_segment_id
    if seg is None and p.latitude is not None and p.longitude is not None:
        seg = segment_from_gps(p.latitude, p.longitude)
    if seg is None and p.x is not None and p.z is not None:
        lat, lon = get_converter().unity_xz_to_latlon(p.x, p.z)
        seg = segment_from_gps(lat, lon)
    if seg is None:
        raise HTTPException(status_code=422, detail="Provide road_segment_id or coordinates.")

    conn = get_conn()
    resolved_count = 0
    try:
        cur = conn.cursor()
        cur.execute(
            "INSERT INTO healthy_passes (vehicle_id, road_segment_id, sensors_ok, timestamp) VALUES (?,?,?,?)",
            (p.vehicle_id, seg, 1 if p.sensors_ok else 0, ts),
        )
        if p.sensors_ok:
            pass_cnt = cur.execute(
                "SELECT COUNT(*) FROM healthy_passes WHERE road_segment_id=? AND sensors_ok=1",
                (seg,),
            ).fetchone()[0]
            if pass_cnt >= HEALTHY_PASSES_NEEDED:
                active = cur.execute(
                    "SELECT hazard_id FROM hazards WHERE road_segment_id=? AND status='Active'",
                    (seg,),
                ).fetchall()
                for row in active:
                    cur.execute(
                        "UPDATE hazards SET status='Probably Repaired', resolved_at=? WHERE hazard_id=?",
                        (ts, row["hazard_id"]),
                    )
                    cur.execute(
                        "INSERT INTO hazard_status_history (hazard_id, old_status, new_status, note, changed_at) VALUES (?,?,?,?,?)",
                        (row["hazard_id"], "Active", "Probably Repaired", f"Cleared after {pass_cnt} healthy passes", ts),
                    )
                    resolved_count += 1
        conn.commit()
    finally:
        conn.close()

    if resolved_count > 0 and get_router() is not None:
        get_router().update_risk({seg: 0.2})

    return {"road_segment_id": seg, "sensors_ok": p.sensors_ok, "hazards_resolved": resolved_count}


# ---------------------------------------------------------------------------
# XGBoost Risk Prediction Endpoint
# ---------------------------------------------------------------------------

@app.post("/predict")
@app.post("/predict/risk")
def predict_endpoint(req: PredictRequest):
    if xgb_predict_detailed is None or not xgb_loaded():
        raise HTTPException(status_code=503, detail="XGBoost model is not loaded.")
    try:
        return xgb_predict_detailed(req.hazard_type, req.confidence, req.imu_impact, req.speed, strict=True)
    except ValueError as exc:
        raise HTTPException(status_code=422, detail=str(exc))


# ---------------------------------------------------------------------------
# YOLO Detection Endpoints
# ---------------------------------------------------------------------------

@app.get("/yolo/health")
def yolo_health():
    det = get_yolo()
    if det is None:
        return {"status": "unavailable", "classes": YOLO_CLASSES}
    return {"status": "ok", "detector_backend": det.backend, "classes": YOLO_CLASSES}


@app.post("/detect")
async def detect_image(
    file: UploadFile = File(...),
    vehicle_id: str = Form("UNITY_CAM_01"),
    timestamp: Optional[str] = Form(None),
    latitude: float = Form(12.9692),
    longitude: float = Form(79.1559),
    heading_deg: Optional[float] = Form(None),
    speed_kmh: float = Form(20.0),
    road_segment_id: Optional[str] = Form(None),
    imu_json: Optional[str] = Form(None),
    forward: bool = Form(True),
):
    det = get_yolo()
    if det is None or cv2 is None or np is None:
        raise HTTPException(status_code=503, detail="YOLO/OpenCV detector dependencies are unavailable.")

    raw_bytes = await file.read()
    arr = np.frombuffer(raw_bytes, np.uint8)
    image = cv2.imdecode(arr, cv2.IMREAD_COLOR)
    if image is None:
        raise HTTPException(status_code=400, detail="Could not decode uploaded image.")

    try:
        imu = json.loads(imu_json) if imu_json else None
    except json.JSONDecodeError:
        raise HTTPException(status_code=400, detail="imu_json is not valid JSON.")

    ts = timestamp or now()
    ctx = VehicleContext(vehicle_id, ts, latitude, longitude, heading_deg, speed_kmh, road_segment_id, imu)
    dets = det.detect(image)
    events = build_events(dets, ctx, det.backend)

    stored = []
    if forward:
        for ev in events:
            lat, lon, x, y, z = resolve_coords(ev["latitude"], ev["longitude"], None, 0.0, None)
            seg = ev.get("road_segment_id") or segment_from_gps(lat, lon)
            stored.append(
                _ingest_hazard_record(
                    vehicle_id=vehicle_id,
                    hazard_type=ev["hazard_type"],
                    confidence=ev["confidence"],
                    lat=lat,
                    lon=lon,
                    x=x,
                    y=y,
                    z=z,
                    road_segment_id=seg,
                    imu_impact=imu_from_raw(imu),
                    speed=speed_kmh,
                    source=f"yolo_{det.backend}",
                    is_simulated=True,
                    ts=ts,
                )
            )

    return {"detector_backend": det.backend, "detections_count": len(events), "events": events, "stored": stored}


# ---------------------------------------------------------------------------
# GraphSAGE Risk & Routing Endpoints
# ---------------------------------------------------------------------------

@app.get("/risk/segments")
def get_segment_risks(limit: int = Query(default=200, ge=1, le=3000), min_risk: float = Query(default=0.0, ge=0.0, le=1.0)):
    if not Path(RISK_JSON).exists():
        raise HTTPException(status_code=404, detail=f"Risk file not found at {RISK_JSON}")
    data = json.loads(Path(RISK_JSON).read_text(encoding="utf-8"))
    segs = data.get("segments", {})
    router = get_router()

    items = []
    for sid, info in segs.items():
        r = router.risk.get(sid, info.get("risk", 0.2)) if router else info.get("risk", 0.2)
        if r >= min_risk:
            items.append({"road_segment_id": sid, "risk": r, "source": info.get("source", "predicted_estimate")})

    items.sort(key=lambda x: -x["risk"])
    return {
        "model_used": data.get("model_used"),
        "note": data.get("note"),
        "total_segments": len(segs),
        "returned": min(len(items), limit),
        "segments": items[:limit],
    }


@app.post("/risk/recompute")
def recompute_risk_from_db():
    try:
        from graph_routing.train_graphsage import main as run_risk_pipeline
        run_risk_pipeline(use_db=True)
    except Exception as exc:
        raise HTTPException(status_code=500, detail=f"Risk recomputation failed: {exc}")

    global _router
    if RoadRouter is not None:
        _router = RoadRouter()
    return {"status": "recomputed", "risk_file": str(RISK_JSON)}


@app.get("/nodes")
def list_core_nodes(limit: int = Query(default=50, ge=1, le=1000)):
    router = get_router()
    if router is None:
        raise HTTPException(status_code=503, detail="RoadRouter is unavailable.")
    nodes = [
        {
            "node_id": nid,
            "lat": router.nodes[nid]["lat"],
            "lon": router.nodes[nid]["lon"],
            "x_m": router.nodes[nid]["unity_x_m"],
            "z_m": router.nodes[nid]["unity_z_m"],
        }
        for nid in sorted(router.core)[:limit]
    ]
    return {"total_core_nodes": len(router.core), "nodes": nodes}


@app.get("/route")
def route(
    start: Optional[str] = None,
    end: Optional[str] = None,
    lam: float = Query(default=3.0, ge=0.0),
    start_lat: Optional[float] = None,
    start_lon: Optional[float] = None,
    end_lat: Optional[float] = None,
    end_lon: Optional[float] = None,
):
    router = get_router()
    if router is None:
        raise HTTPException(status_code=503, detail="RoadRouter is unavailable.")

    if start is None:
        if start_lat is None or start_lon is None:
            raise HTTPException(status_code=422, detail="Provide start node_id or start_lat/start_lon.")
        resolve_coords(start_lat, start_lon, None, 0.0, None)
        start = router.nearest_node(start_lat, start_lon)
    if end is None:
        if end_lat is None or end_lon is None:
            raise HTTPException(status_code=422, detail="Provide end node_id or end_lat/end_lon.")
        resolve_coords(end_lat, end_lon, None, 0.0, None)
        end = router.nearest_node(end_lat, end_lon)

    try:
        return router.get_routes(start, end, lam)
    except ValueError as exc:
        raise HTTPException(status_code=422, detail=str(exc))
