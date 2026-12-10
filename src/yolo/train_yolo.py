"""Fine-tune YOLOv8 on the simulated hazard dataset and save weights to model/yolo_hazard.pt.

Run on a machine with PyTorch + Ultralytics (a laptop CPU is enough for yolov8n; a GPU or Colab is faster):

    pip install -r requirements-yolo.txt
    python -m src.yolo.make_dataset --out data/yolo_dataset
    python -m src.yolo.train_yolo --data data/yolo_dataset/data.yaml --epochs 40
"""

from __future__ import annotations

import argparse
import json
import shutil
from pathlib import Path


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--data", default="data/yolo_dataset/data.yaml")
    ap.add_argument("--base", default="yolov8n.pt", help="COCO-pretrained starting weights (auto-downloaded)")
    ap.add_argument("--epochs", type=int, default=40)
    ap.add_argument("--imgsz", type=int, default=640)
    ap.add_argument("--batch", type=int, default=8)
    ap.add_argument("--device", default="cpu", help="'cpu', '0' for first GPU, 'mps' on Apple silicon")
    ap.add_argument("--name", default="roadmemory_hazard")
    ap.add_argument("--out", default="model/yolo_hazard.pt")
    a = ap.parse_args()

    from ultralytics import YOLO

    model = YOLO(a.base)
    model.train(data=a.data, epochs=a.epochs, imgsz=a.imgsz, batch=a.batch, device=a.device,
                project="runs/yolo", name=a.name, patience=15, seed=0, exist_ok=True)
    best = Path("runs/yolo") / a.name / "weights" / "best.pt"
    Path(a.out).parent.mkdir(parents=True, exist_ok=True)
    shutil.copy(best, a.out)
    print(f"Saved trained weights -> {a.out}")

    # Held-out evaluation on the TEST split (never used for training or model selection).
    best_model = YOLO(a.out)
    m = best_model.val(data=a.data, split="test", imgsz=a.imgsz, device=a.device, verbose=False)
    metrics = {
        "split": "test (held-out SIMULATED frames)",
        "mAP50": float(m.box.map50),
        "mAP50-95": float(m.box.map),
        "precision": float(m.box.mp),
        "recall": float(m.box.mr),
        "per_class_mAP50": {best_model.names[i]: float(v) for i, v in zip(m.box.ap_class_index, m.box.ap50)},
        "note": "Simulation-only result; not real-world accuracy.",
    }
    Path("output/yolo").mkdir(parents=True, exist_ok=True)
    Path("output/yolo/metrics_yolo.json").write_text(json.dumps(metrics, indent=2))
    print(json.dumps(metrics, indent=2))


if __name__ == "__main__":
    main()
