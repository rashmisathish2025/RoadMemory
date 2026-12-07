"""Person 4 - road-risk estimation for poorly observed segments.

Run from the repo root:   python graph_routing/train_graphsage.py
Writes output/segment_risk.json (used by routing + dashboard).
All numbers are SIMULATION results (labels come from simulate_risk.py)."""
import json
import sys
from pathlib import Path

import numpy as np
from scipy.stats import spearmanr
from sklearn.ensemble import GradientBoostingRegressor

sys.path.insert(0, str(Path(__file__).parent))
from common import (RISK_JSON, build_segment_graph, hazard_memory_from_db,
                    load_network, static_features)
from simulate_risk import simulate_observed, simulate_reports, simulate_truth

SEED = 0


def metrics(true, pred):
    return {"MAE": float(np.mean(np.abs(true - pred))),
            "RMSE": float(np.sqrt(np.mean((true - pred) ** 2))),
            "Spearman": float(spearmanr(true, pred)[0])}


def neighbour_average(g, obs_mask, obs_risk, iters=60):
    """Baseline 1: unobserved segments copy the average of their neighbours."""
    score = np.where(obs_mask, obs_risk, obs_risk[obs_mask].mean())
    for _ in range(iters):
        new = score.copy()
        for i in range(len(score)):
            if not obs_mask[i]:
                nb = list(g.neighbors(i))
                if nb:
                    new[i] = score[nb].mean()
        score = new
    return score


def road_features_only(X_static, obs_mask, obs_risk):
    """Baseline 2: gradient boosting on road attributes only (no graph)."""
    m = GradientBoostingRegressor(random_state=SEED).fit(X_static[obs_mask], obs_risk[obs_mask])
    return m.predict(X_static)


def run_graphsage(g, X_static, obs_mask, obs_risk, count, epochs=300):
    import torch
    import torch.nn.functional as F
    from torch_geometric.nn import SAGEConv
    from torch_geometric.utils import from_networkx

    torch.manual_seed(SEED)
    edge_index = from_networkx(g).edge_index
    # input = static road features + [observed flag, observed risk, hazard count]
    obs_cols = np.stack([obs_mask.astype(np.float32), obs_risk, count / 6], axis=1)
    X = torch.tensor(np.concatenate([X_static, obs_cols], axis=1), dtype=torch.float32)
    y = torch.tensor(obs_risk, dtype=torch.float32)
    obs_idx = np.where(obs_mask)[0]

    class Net(torch.nn.Module):
        def __init__(self, d):
            super().__init__()
            self.c1, self.c2 = SAGEConv(d, 32), SAGEConv(32, 32)
            self.out = torch.nn.Linear(32, 1)

        def forward(self, x, ei):
            x = F.dropout(F.relu(self.c1(x, ei)), 0.2, self.training)
            x = F.relu(self.c2(x, ei))
            return torch.sigmoid(self.out(x)).squeeze(-1)

    model = Net(X.shape[1])
    opt = torch.optim.Adam(model.parameters(), lr=0.01, weight_decay=5e-4)
    rng = np.random.default_rng(SEED)
    split = rng.permutation(obs_idx)
    val_idx, train_idx = split[: len(split) // 5], split[len(split) // 5:]
    best, best_state = 1e9, None
    for ep in range(epochs):
        model.train()
        # Hide the observed-risk input of ~30% of training nodes and predict THEM.
        # This teaches the model to estimate risk for segments nobody has observed,
        # instead of just copying its own input.
        hide = rng.random(len(train_idx)) < 0.3
        hidden = train_idx[hide]
        Xin = X.clone()
        Xin[np.concatenate([hidden, val_idx]), -3:] = 0
        pred = model(Xin, edge_index)
        loss = F.mse_loss(pred[hidden], y[hidden])
        opt.zero_grad(); loss.backward(); opt.step()
        model.eval()
        with torch.no_grad():
            v = F.mse_loss(model(Xin, edge_index)[val_idx], y[val_idx]).item()
        if v < best:
            best, best_state = v, {k: t.clone() for k, t in model.state_dict().items()}
    model.load_state_dict(best_state)
    model.eval()
    with torch.no_grad():
        return model(X, edge_index).numpy()


def main(use_db=False):
    nodes, segments = load_network()
    ids, index, g = build_segment_graph(segments)
    X_static = static_features(segments, g)

    if use_db:  # real hazard memory from Person 3's database (no ground truth available)
        obs_mask_f, obs_risk, count = hazard_memory_from_db(ids)
        obs_mask, truth = obs_mask_f.astype(bool), None
    else:       # SIMULATED labelled data for training/evaluation
        truth = simulate_truth(segments, g, SEED)
        obs_mask = simulate_observed(g, 0.35, SEED)
        obs_risk, count = simulate_reports(truth, obs_mask, SEED)
    unobs = ~obs_mask
    print(f"{len(ids)} segments | observed {obs_mask.sum()} | unobserved {unobs.sum()}")

    preds = {"neighbour_average": neighbour_average(g, obs_mask, obs_risk),
             "road_features_only": road_features_only(X_static, obs_mask, obs_risk)}
    try:
        preds["graphsage"] = run_graphsage(g, X_static, obs_mask, obs_risk, count)
    except (ImportError, OSError) as e:
        print("GraphSAGE skipped (install torch + torch_geometric):", e)

    final_name = "graphsage" if "graphsage" in preds else "neighbour_average"
    if truth is not None:
        results = {k: metrics(truth[unobs], v[unobs]) for k, v in preds.items()}
        results["predict_global_mean"] = metrics(truth[unobs], np.full(unobs.sum(), obs_risk[obs_mask].mean()))
        print("\nHeld-out UNOBSERVED segments (simulated):")
        for k, v in results.items():
            print(f"  {k:20s} MAE={v['MAE']:.3f}  RMSE={v['RMSE']:.3f}  Spearman={v['Spearman']:.3f}")
        Path(RISK_JSON).with_name("graphsage_metrics_simulated.json").write_text(json.dumps(results, indent=2))

    final = preds[final_name]
    out = {"note": "ESTIMATES from a simulation-trained model, not confirmed hazards.",
           "model_used": final_name,
           "segments": {sid: {"risk": round(float(np.clip(final[i], 0, 1)), 4),
                               "source": "observed_memory" if obs_mask[i] else "predicted_estimate"}
                        for i, sid in enumerate(ids)}}
    for i, sid in enumerate(ids):  # observed segments keep their real memory value
        if obs_mask[i]:
            out["segments"][sid]["risk"] = round(float(obs_risk[i]), 4)
    Path(RISK_JSON).write_text(json.dumps(out))
    print("saved", RISK_JSON, "using", final_name)


if __name__ == "__main__":
    main(use_db="--db" in sys.argv)
