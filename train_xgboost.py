import os
import numpy as np
import pandas as pd
import joblib
from sklearn.model_selection import train_test_split
from sklearn.metrics import classification_report, confusion_matrix
from xgboost import XGBClassifier

rng = np.random.default_rng(42)
TYPES = ["pothole", "speed_breaker", "uneven_surface", "waterlogging"]
LABELS = ["Low", "Medium", "High"]

# 1. Generate SIMULATED training data.
# Each hazard has a hidden true severity. The sensor features are
# noisy results of that severity; the model only sees the features.
rows = []
for _ in range(3000):
    htype = rng.choice(TYPES)
    sev = rng.choice([0, 1, 2], p=[0.40, 0.35, 0.25])
    speed = rng.uniform(10, 60)
    base = [0.25, 0.55, 0.85][sev]
    imu = float(np.clip(base * (0.6 + speed / 100) + rng.normal(0, 0.12), 0, 1.2))
    conf = float(np.clip(rng.normal(0.6 + 0.1 * sev, 0.15), 0.05, 0.99))
    rows.append([htype, conf, imu, speed, sev])

df = pd.DataFrame(rows, columns=["hazard_type", "confidence", "imu_impact", "speed", "severity"])
os.makedirs("data", exist_ok=True)
df.to_csv("data/training_data_simulated.csv", index=False)

# 2. Prepare features
X = df[["hazard_type", "confidence", "imu_impact", "speed"]].copy()
X["hazard_type"] = X["hazard_type"].map({t: i for i, t in enumerate(TYPES)})
y = df["severity"]

X_train, X_test, y_train, y_test = train_test_split(
    X, y, test_size=0.2, random_state=1, stratify=y)

# 3. Train
model = XGBClassifier(n_estimators=150, max_depth=4, learning_rate=0.1,
                      eval_metric="mlogloss")
model.fit(X_train, y_train)

# 4. Evaluate on held-out simulated data
pred = model.predict(X_test)
print(classification_report(y_test, pred, target_names=LABELS))
print("Confusion matrix:\n", confusion_matrix(y_test, pred))

# 5. Save
os.makedirs("model", exist_ok=True)
joblib.dump({"model": model, "types": TYPES, "labels": LABELS}, "model/risk_model.joblib")
print("Saved model/risk_model.joblib")