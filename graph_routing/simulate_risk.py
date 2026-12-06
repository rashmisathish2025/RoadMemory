"""SIMULATED ground-truth road risk (labels) for training/evaluating GraphSAGE.
Everything produced here is simulated and must be reported as such."""
import numpy as np
import networkx as nx

BASE_BY_TYPE = {"primary": 0.10, "tertiary": 0.15, "residential": 0.20,
                "unclassified": 0.25, "service": 0.25, "track": 0.40}


def simulate_truth(segments, g, seed=0, n_hotspots=12):
    """True risk = road-type base + spatially smooth hotspots + noise (hidden from the model)."""
    rng = np.random.default_rng(seed)
    n = len(segments)
    centres = rng.choice(n, n_hotspots, replace=False)
    dist = nx.multi_source_dijkstra_path_length(g, list(centres))
    hot = np.array([np.exp(-dist.get(i, 99) / 3.0) for i in range(n)])
    base = np.array([BASE_BY_TYPE.get(s["road_type"].split(",")[0].strip(), 0.2) for s in segments])
    return np.clip(base + 0.7 * hot + rng.normal(0, 0.04, n), 0, 1)


def simulate_observed(g, frac=0.35, seed=0):
    """Cars drive through connected areas, so observed segments come in clusters."""
    rng = np.random.default_rng(seed + 1)
    n = g.number_of_nodes()
    target, seen = int(frac * n), set()
    while len(seen) < target:
        start = int(rng.integers(n))
        for k, node in enumerate(nx.bfs_tree(g, start)):
            if k >= 40 or len(seen) >= target:
                break
            seen.add(node)
    mask = np.zeros(n, dtype=bool)
    mask[list(seen)] = True
    return mask


def simulate_reports(truth, observed_mask, seed=0):
    """What hazard memory would hold for observed segments (noisy view of the truth)."""
    rng = np.random.default_rng(seed + 2)
    count = np.where(observed_mask, rng.poisson(3 * truth), 0).astype(float)
    obs_risk = np.where(observed_mask, np.clip(truth + rng.normal(0, 0.08, len(truth)), 0, 1), 0.0)
    return obs_risk, count
