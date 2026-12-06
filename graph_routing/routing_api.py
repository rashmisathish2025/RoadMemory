"""Small API so Unity (Person 1) and the dashboard (Person 5) can ask for routes.
Run from repo root:  uvicorn graph_routing.routing_api:app --port 8001
  GET /route?start=NODE_...&end=NODE_...&lam=3
  GET /route?start_lat=..&start_lon=..&end_lat=..&end_lon=..&lam=3
  POST /refresh-risk   (re-reads output/segment_risk.json after retraining)"""
from typing import Optional

from fastapi import FastAPI

from .routing import RoadRouter

app = FastAPI(title="RoadMemory Routing")
router = RoadRouter()


@app.get("/route")
def route(start: Optional[str] = None, end: Optional[str] = None, lam: float = 3.0,
          start_lat: Optional[float] = None, start_lon: Optional[float] = None,
          end_lat: Optional[float] = None, end_lon: Optional[float] = None):
    if start is None:
        start = router.nearest_node(start_lat, start_lon)
    if end is None:
        end = router.nearest_node(end_lat, end_lon)
    return router.get_routes(start, end, lam)


@app.post("/refresh-risk")
def refresh():
    global router
    router = RoadRouter()
    return {"status": "reloaded"}
