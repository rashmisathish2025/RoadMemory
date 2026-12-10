from pathlib import Path
import joblib
import pandas as pd

MODEL_PATH = Path(__file__).resolve().parent / "model" / "risk_model.joblib"
SEVERITY_TO_SCORE = {"Low": 0.25, "Medium": 0.55, "High": 0.90}

_bundle = None


def _load_bundle():
    global _bundle
    if _bundle is None:
        if not MODEL_PATH.exists():
            raise FileNotFoundError(f"XGBoost model not found at {MODEL_PATH}")
        _bundle = joblib.load(MODEL_PATH)
    return _bundle


def is_model_loaded() -> bool:
    try:
        _load_bundle()
        return True
    except Exception:
        return False


def supported_types() -> list[str]:
    return list(_load_bundle()["types"])


def predict_risk_detailed(
    hazard_type: str,
    confidence: float,
    imu_impact: float,
    speed: float,
    strict: bool = True,
) -> dict:
    """Run trained XGBoost risk classifier with exact feature order & validation."""
    bundle = _load_bundle()
    model, types, labels = bundle["model"], bundle["types"], bundle["labels"]

    if hazard_type not in types:
        if strict:
            raise ValueError(f"Unsupported hazard_type '{hazard_type}'. Supported types: {types}")
        t_idx = 0
    else:
        t_idx = types.index(hazard_type)

    if not (0.0 <= float(confidence) <= 1.0):
        raise ValueError("confidence must be in [0.0, 1.0]")
    if float(imu_impact) < 0.0:
        raise ValueError("imu_impact must be >= 0.0")
    if float(speed) < 0.0:
        raise ValueError("speed must be >= 0.0")

    x = pd.DataFrame(
        [[t_idx, float(confidence), float(imu_impact), float(speed)]],
        columns=["hazard_type", "confidence", "imu_impact", "speed"],
    )
    pred_idx = int(model.predict(x)[0])
    probs = model.predict_proba(x)[0].tolist()
    label = labels[pred_idx]
    prob_map = {labels[i]: round(float(probs[i]), 4) for i in range(len(labels))}
    risk_score = round(
        sum(SEVERITY_TO_SCORE.get(labels[i], 0.5) * float(probs[i]) for i in range(len(labels))),
        4,
    )
    return {
        "predicted_severity": label,
        "risk_score": risk_score,
        "class_probabilities": prob_map,
        "model_name": "xgboost_risk_classifier",
        "trained_on_simulated_data": True,
    }


def predict_risk(hazard_type: str, confidence: float, imu_impact: float, speed: float) -> str:
    """Backward-compatible wrapper returning severity label ('Low'|'Medium'|'High')."""
    res = predict_risk_detailed(hazard_type, confidence, imu_impact, speed, strict=False)
    return res["predicted_severity"]
