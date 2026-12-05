import math
from datetime import datetime
from typing import Optional
from fastapi import FastAPI
from pydantic import BaseModel
from database import get_conn

try:
    from predict import predict_risk as xgb_predict
except Exception as e:
    print("XGBoost model not loaded, using rule fallback:", e)
    xgb_predict = None

app = FastAPI(title="RoadMemory Backend")

MATCH_DISTANCE_M = 15
HEALTHY_PASSES_NEEDED = 3
GRID = 0.0005  # about 55 m, only used if no segment ID is sent

class Report(BaseModel):
    vehicle_id: str
    hazard_type: str
    confidence: float
    latitude: float
    longitude: float
    road_segment_id: Optional[str] = None
    imu_impact: Optional[float] = None
    imu_raw: Optional[dict] = None
    vehicle_speed: Optional[float] = None
    speed_kmh: Optional[float] = None
    timestamp: Optional[str] = None

class Pass(BaseModel):
    vehicle_id: str
    road_segment_id: Optional[str] = None
    latitude: Optional[float] = None
    longitude: Optional[float] = None
    sensors_ok: bool = True
    timestamp: Optional[str] = None

def now():
    return datetime.now().isoformat(timespec="seconds")

def segment_from_gps(lat, lon):
    return f"cell_{round(lat / GRID)}_{round(lon / GRID)}"

def distance_m(lat1, lon1, lat2, lon2):
    R = 6371000
    p1, p2 = math.radians(lat1), math.radians(lat2)
    dp, dl = p2 - p1, math.radians(lon2 - lon1)
    a = math.sin(dp/2)**2 + math.cos(p1)*math.cos(p2)*math.sin(dl/2)**2
    return 2 * R * math.asin(math.sqrt(a))

def imu_from_raw(raw):
    # converts raw MPU6050 values (m/s^2) to a 0-1 impact score
    if not raw:
        return 0.0
    dz = abs(raw.get("accel_z", 9.81) - 9.81)
    dx = abs(raw.get("accel_x", 0.0))
    dy = abs(raw.get("accel_y", 0.0))
    return min(1.0, max(dz, dx, dy) / 10.0)

def rule_risk(confidence, imu_impact, speed):
    score = confidence * 0.4 + min(imu_impact, 1.0) * 0.5 + min(speed / 100, 1.0) * 0.1
    return "High" if score > 0.7 else "Medium" if score > 0.4 else "Low"

def get_risk(hazard_type, confidence, imu_impact, speed):
    if xgb_predict is not None:
        try:
            return xgb_predict(hazard_type, confidence, imu_impact, speed)
        except Exception as e:
            print("Model error, using fallback:", e)
    return rule_risk(confidence, imu_impact, speed)

@app.post("/report")
def report(r: Report):
    ts = r.timestamp or now()
    seg = r.road_segment_id or segment_from_gps(r.latitude, r.longitude)
    imu = r.imu_impact if r.imu_impact is not None else imu_from_raw(r.imu_raw)
    speed = r.vehicle_speed if r.vehicle_speed is not None else (r.speed_kmh or 0.0)
    risk = get_risk(r.hazard_type, r.confidence, imu, speed)

    conn = get_conn()
    cur = conn.cursor()

    rows = cur.execute(
        "SELECT * FROM hazards WHERE road_segment_id=? AND hazard_type=?",
        (seg, r.hazard_type)).fetchall()
    match = None
    for h in rows:
        if distance_m(r.latitude, r.longitude, h["latitude"], h["longitude"]) <= MATCH_DISTANCE_M:
            match = h
            break

    if match:
        hazard_id = match["hazard_id"]
        new_conf = match["confidence"] + (1 - match["confidence"]) * r.confidence * 0.5
        cur.execute(
            """UPDATE hazards SET confidence=?, report_count=report_count+1,
               last_seen=?, severity=?, status='Active' WHERE hazard_id=?""",
            (new_conf, ts, risk, hazard_id))
        action = "updated_existing"
    else:
        cur.execute(
            """INSERT INTO hazards (hazard_type, road_segment_id, latitude, longitude,
               severity, confidence, status, report_count, first_seen, last_seen)
               VALUES (?,?,?,?,?,?,'Active',1,?,?)""",
            (r.hazard_type, seg, r.latitude, r.longitude,
             risk, r.confidence, ts, ts))
        hazard_id = cur.lastrowid
        action = "created_new"

    cur.execute(
        """INSERT INTO reports (hazard_id, vehicle_id, hazard_type, yolo_confidence,
           imu_impact, vehicle_speed, risk_category, latitude, longitude, timestamp)
           VALUES (?,?,?,?,?,?,?,?,?,?)""",
        (hazard_id, r.vehicle_id, r.hazard_type, r.confidence, imu,
         speed, risk, r.latitude, r.longitude, ts))
    conn.commit()
    conn.close()
    return {"hazard_id": hazard_id, "segment": seg, "action": action, "risk_category": risk}

@app.post("/pass")
def healthy_pass(p: Pass):
    ts = p.timestamp or now()
    seg = p.road_segment_id
    if seg is None and p.latitude is not None and p.longitude is not None:
        seg = segment_from_gps(p.latitude, p.longitude)
    if seg is None:
        return