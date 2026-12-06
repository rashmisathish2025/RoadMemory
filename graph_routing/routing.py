"""Person 4 - shortest vs risk-weighted routing on the real VIT road network.

    from graph_routing.routing import get_routes
    result = get_routes("NODE_728330708", "NODE_14040730563", lam=3.0)

Edge cost:  Cost(e) = TravelTime(e) + lam * Risk(e)
where Risk(e) = risk_score(e) * TravelTime(e)  ("risk-exposure seconds"),
so long risky segments are penalised more than short ones. lam=0 gives the shortest route."""
import json
import math
from pathlib import Path

import networkx as nx

try:
    from .common import RISK_JSON, is_drivable, load_network, speed_kmh
except ImportError:  # running as a plain script
    from common import RISK_JSON, is_drivable, load_network, speed_kmh


class RoadRouter:
    def __init__(self, risk_json=RISK_JSON):
        nodes, segments = load_network()
        self.nodes = {n["node_id"]: n for n in nodes}
        self.segments = {s["road_segment_id"]: s for s in segments}
        self.risk = {}
        if Path(risk_json).exists():
            self.risk = {k: v["risk"] for k, v in json.loads(Path(risk_json).read_text())["segments"].items()}
        self.g = nx.MultiDiGraph()
        for s in segments:
            if not is_drivable(s):
                continue
            t = s["length_m"] / (speed_kmh(s) / 3.6)
            for u, v in ([(s["start_node_id"], s["end_node_id"])] +
                         ([] if s["oneway"] else [(s["end_node_id"], s["start_node_id"])])):
                self.g.add_edge(u, v, key=s["road_segment_id"],
                                seg=s["road_segment_id"], time=t, length=s["length_m"],
                                risk=self.risk.get(s["road_segment_id"], 0.2))
        # only nodes in the biggest strongly connected block can reach each other
        self.core = max(nx.strongly_connected_components(self.g), key=len)

    def nearest_node(self, lat, lon):
        return min(self.core, key=lambda n: (self.nodes[n]["lat"] - lat) ** 2 + (self.nodes[n]["lon"] - lon) ** 2)

    def update_risk(self, new_risk):
        """Call after hazard memory changes: new_risk = {segment_id: 0..1}."""
        self.risk.update(new_risk)
        for u, v, k, d in self.g.edges(keys=True, data=True):
            d["risk"] = self.risk.get(d["seg"], d["risk"])

    def _route(self, start, end, lam):
        def cost(u, v, edges):
            return min(d["time"] * (1 + lam * d["risk"]) for d in edges.values())
        path = nx.shortest_path(self.g, start, end, weight=cost)
        segs, t, length, exposure = [], 0.0, 0.0, 0.0
        for u, v in zip(path, path[1:]):
            d = min(self.g[u][v].values(), key=lambda d: d["time"] * (1 + lam * d["risk"]))
            segs.append(d["seg"]); t += d["time"]; length += d["length"]
            exposure += d["risk"] * d["length"]
        wp = [{"node_id": n, "x_m": self.nodes[n]["unity_x_m"], "z_m": self.nodes[n]["unity_z_m"]} for n in path]
        return {"segment_ids": segs, "node_ids": path, "waypoints": wp,
                "travel_time_s": round(t, 1), "distance_m": round(length, 1),
                "risk_exposure": round(exposure, 1)}  # sum of risk x metres driven

    def get_routes(self, start, end, lam=3.0):
        if start not in self.core or end not in self.core:
            raise ValueError("start/end must be drivable and connected (use nearest_node)")
        return {"start": start, "end": end, "lambda": lam,
                "shortest": self._route(start, end, 0.0),
                "risk_weighted": self._route(start, end, lam),
                "note": "Risk values for unobserved segments are model ESTIMATES (simulation)."}


_router = None
def get_routes(start, end, lam=3.0):
    global _router
    _router = _router or RoadRouter()
    return _router.get_routes(start, end, lam)


if __name__ == "__main__":
    import random
    r = RoadRouter()
    random.seed(3)
    best = None
    for _ in range(300):  # find a pair where the two routes actually differ
        a, b = random.sample(sorted(r.core), 2)
        res = r.get_routes(a, b, 4.0)
        if res["shortest"]["segment_ids"] != res["risk_weighted"]["segment_ids"]:
            gain = res["shortest"]["risk_exposure"] - res["risk_weighted"]["risk_exposure"]
            if best is None or gain > best[0]:
                best = (gain, res)
    res = best[1]
    print("start", res["start"], "end", res["end"])
    for k in ("shortest", "risk_weighted"):
        x = res[k]
        print(f"{k:14s} time={x['travel_time_s']}s dist={x['distance_m']}m "
              f"risk_exposure={x['risk_exposure']} segments={len(x['segment_ids'])}")
