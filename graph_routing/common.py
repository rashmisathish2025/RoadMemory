"""Shared helpers for Person 4 (GraphSAGE risk + routing).
Reads Person 1's real road network: output/vit_road_network.json
Segment IDs (SEG_...) are the same IDs Person 3's backend and Unity use."""
import json
import sqlite3
from pathlib import Path

import networkx as nx
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
NETWORK_JSON = ROOT / "output" / "vit_road_network.json"
RISK_JSON = ROOT / "output" / "segment_risk.json"
DB_PATH = ROOT / "roadmemory.db"

SEVERITY_SCORE = {"Low": 0.2, "Medium": 0.5, "High": 0.9}
ROAD_TYPES = ["residential", "service", "unclassified", "primary", "tertiary", "track"]
DEFAULT_SPEED_KMH = {"primary": 40, "tertiary": 30, "residential": 20,
                     "unclassified": 20, "service": 15, "track": 10}


def load_network(path=NETWORK_JSON):
    d = json.loads(Path(path).read_text())
    return d["nodes"], d["road_segments"]


def is_drivable(seg):
    if seg["road_category"] == "pedestrian_path":
        return False
    try:
        from src.campus_boundary import get_campus_segment_ids
        campus_ids = get_campus_segment_ids()
        if campus_ids and seg["road_segment_id"] not in campus_ids:
            return False
    except Exception:
        pass
    return True


def speed_kmh(seg):
    try:
        return float(seg["maxspeed"])
    except (TypeError, ValueError):
        return DEFAULT_SPEED_KMH.get(seg["road_type"].split(",")[0], 20)


def build_segment_graph(segments):
    """GraphSAGE graph: nodes = road segments, edge = two segments share an intersection."""
    ids = [s["road_segment_id"] for s in segments]
    index = {sid: i for i, sid in enumerate(ids)}
    by_node = {}
    for s in segments:
        for n in (s["start_node_id"], s["end_node_id"]):
            by_node.setdefault(n, []).append(index[s["road_segment_id"]])
    g = nx.Graph()
    g.add_nodes_from(range(len(ids)))
    for members in by_node.values():
        for a in members:
            for b in members:
                if a < b:
                    g.add_edge(a, b)
    return ids, index, g


def static_features(segments, g):
    """Features that exist for EVERY segment, observed or not."""
    node_deg = {}
    for s in segments:
        for n in (s["start_node_id"], s["end_node_id"]):
            node_deg[n] = node_deg.get(n, 0) + 1
    rows = []
    for s in segments:
        rt = s["road_type"].split(",")[0].strip()
        onehot = [1.0 if rt == t else 0.0 for t in ROAD_TYPES]
        rows.append([np.log1p(s["length_m"]) / 6, speed_kmh(s) / 50,
                     float(s["oneway"]),
                     node_deg[s["start_node_id"]] / 6, node_deg[s["end_node_id"]] / 6,
                     *onehot])
    return np.array(rows, dtype=np.float32)


def hazard_memory_from_db(ids, db_path=DB_PATH):
    """Reads Person 3's SQLite memory. Returns (observed_flag, obs_risk, hazard_count) arrays.
    A segment counts as observed if a car reported a hazard OR made a healthy pass on it."""
    index = {sid: i for i, sid in enumerate(ids)}
    n = len(ids)
    observed, risk, count = np.zeros(n), np.zeros(n), np.zeros(n)
    if not Path(db_path).exists():
        return observed, risk, count
    con = sqlite3.connect(db_path)
    for seg, sev, rc, status in con.execute(
            "SELECT road_segment_id, severity, report_count, status FROM hazards"):
        if seg in index and status != "Probably Repaired":
            i = index[seg]
            observed[i] = 1
            count[i] += rc
            risk[i] = max(risk[i], SEVERITY_SCORE.get(sev, 0.3))
    for (seg,) in con.execute("SELECT DISTINCT road_segment_id FROM healthy_passes"):
        if seg in index:
            observed[index[seg]] = 1
    con.close()
    return observed, risk, count
