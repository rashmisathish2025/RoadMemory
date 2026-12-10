import os
import sqlite3
from pathlib import Path

DB_PATH = os.environ.get("ROADMEMORY_DB_PATH", str(Path(__file__).resolve().parent / "roadmemory.db"))


def get_conn(db_path: str | None = None) -> sqlite3.Connection:
    conn = sqlite3.connect(db_path or DB_PATH, check_same_thread=False)
    conn.row_factory = sqlite3.Row
    conn.execute("PRAGMA foreign_keys = ON")
    return conn


def _ensure_column(conn: sqlite3.Connection, table: str, column: str, ddl_type: str) -> None:
    cols = {row["name"] for row in conn.execute(f"PRAGMA table_info({table})").fetchall()}
    if column not in cols:
        conn.execute(f"ALTER TABLE {table} ADD COLUMN {column} {ddl_type}")


def init_db(db_path: str | None = None) -> None:
    """Safely initialize or migrate SQLite schema without deleting existing records."""
    conn = get_conn(db_path)
    try:
        conn.execute(
            """CREATE TABLE IF NOT EXISTS hazards (
                hazard_id INTEGER PRIMARY KEY AUTOINCREMENT,
                hazard_type TEXT NOT NULL,
                road_segment_id TEXT NOT NULL,
                latitude REAL,
                longitude REAL,
                severity TEXT,
                confidence REAL,
                status TEXT DEFAULT 'Active',
                report_count INTEGER DEFAULT 1,
                first_seen TEXT,
                last_seen TEXT
            )"""
        )
        # Safe additive migrations for unified hazard schema
        _ensure_column(conn, "hazards", "external_hazard_id", "TEXT")
        _ensure_column(conn, "hazards", "x", "REAL")
        _ensure_column(conn, "hazards", "y", "REAL")
        _ensure_column(conn, "hazards", "z", "REAL")
        _ensure_column(conn, "hazards", "risk_score", "REAL")
        _ensure_column(conn, "hazards", "source", "TEXT DEFAULT 'api'")
        _ensure_column(conn, "hazards", "is_simulated", "INTEGER DEFAULT 1")
        _ensure_column(conn, "hazards", "resolved_at", "TEXT")

        conn.execute(
            """CREATE TABLE IF NOT EXISTS reports (
                report_id INTEGER PRIMARY KEY AUTOINCREMENT,
                hazard_id INTEGER,
                vehicle_id TEXT,
                hazard_type TEXT,
                yolo_confidence REAL,
                imu_impact REAL,
                vehicle_speed REAL,
                risk_category TEXT,
                latitude REAL,
                longitude REAL,
                timestamp TEXT,
                FOREIGN KEY (hazard_id) REFERENCES hazards(hazard_id)
            )"""
        )

        conn.execute(
            """CREATE TABLE IF NOT EXISTS healthy_passes (
                pass_id INTEGER PRIMARY KEY AUTOINCREMENT,
                vehicle_id TEXT,
                road_segment_id TEXT,
                sensors_ok INTEGER,
                timestamp TEXT
            )"""
        )

        conn.execute(
            """CREATE TABLE IF NOT EXISTS vehicle_telemetry (
                telemetry_id INTEGER PRIMARY KEY AUTOINCREMENT,
                vehicle_id TEXT NOT NULL,
                vehicle_type TEXT,
                latitude REAL,
                longitude REAL,
                x REAL,
                y REAL,
                z REAL,
                speed_kmh REAL,
                heading_deg REAL,
                accel_x REAL,
                accel_y REAL,
                accel_z REAL,
                gyro_x REAL,
                gyro_y REAL,
                gyro_z REAL,
                road_segment_id TEXT,
                is_simulated INTEGER DEFAULT 1,
                timestamp TEXT NOT NULL
            )"""
        )

        conn.execute(
            """CREATE TABLE IF NOT EXISTS predictions (
                prediction_id INTEGER PRIMARY KEY AUTOINCREMENT,
                hazard_id INTEGER,
                road_segment_id TEXT,
                model_name TEXT NOT NULL,
                hazard_type TEXT,
                confidence REAL,
                imu_impact REAL,
                speed_kmh REAL,
                predicted_severity TEXT,
                risk_score REAL,
                is_simulated INTEGER DEFAULT 1,
                timestamp TEXT NOT NULL,
                FOREIGN KEY (hazard_id) REFERENCES hazards(hazard_id)
            )"""
        )

        conn.execute(
            """CREATE TABLE IF NOT EXISTS hazard_status_history (
                history_id INTEGER PRIMARY KEY AUTOINCREMENT,
                hazard_id INTEGER NOT NULL,
                old_status TEXT,
                new_status TEXT NOT NULL,
                note TEXT,
                changed_at TEXT NOT NULL,
                FOREIGN KEY (hazard_id) REFERENCES hazards(hazard_id)
            )"""
        )

        conn.execute(
            """CREATE TABLE IF NOT EXISTS segment_risk_history (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                road_segment_id TEXT NOT NULL,
                risk_score REAL NOT NULL,
                source TEXT NOT NULL,
                model_used TEXT,
                updated_at TEXT NOT NULL
            )"""
        )

        # Indexes for fast lookups & deduplication
        conn.execute("CREATE UNIQUE INDEX IF NOT EXISTS idx_hazards_external_id ON hazards(external_hazard_id) WHERE external_hazard_id IS NOT NULL")
        conn.execute("CREATE INDEX IF NOT EXISTS idx_hazards_segment ON hazards(road_segment_id)")
        conn.execute("CREATE INDEX IF NOT EXISTS idx_hazards_status ON hazards(status)")
        conn.execute("CREATE INDEX IF NOT EXISTS idx_telemetry_vehicle ON vehicle_telemetry(vehicle_id, timestamp)")
        conn.execute("CREATE INDEX IF NOT EXISTS idx_predictions_segment ON predictions(road_segment_id)")
        conn.commit()
    finally:
        conn.close()
