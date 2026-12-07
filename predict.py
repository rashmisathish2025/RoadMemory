import joblib
import pandas as pd

_bundle = joblib.load("model/risk_model.joblib")
_model, _types, _labels = _bundle["model"], _bundle["types"], _bundle["labels"]

def predict_risk(hazard_type, confidence, imu_impact, speed):
    # unknown hazard types fall back to the first type
    t = _types.index(hazard_type) if hazard_type in _types else 0
    x = pd.DataFrame([[t, confidence, imu_impact, speed]],
                     columns=["hazard_type", "confidence", "imu_impact", "speed"])
    return _labels[int(_model.predict(x)[0])]