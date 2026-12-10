"""Evaluate any detector backend on a held-out SIMULATED test split (same metric for both backends).

Metrics: per-class precision / recall / AP@0.5 (all-point interpolation) and mean AP@0.5.
Usage:
    python -m src.yolo.evaluate --data data/yolo_dataset --split test --backend fallback
    python -m src.yolo.evaluate --data data/yolo_dataset --split test --backend yolo
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path

import cv2
import numpy as np

from src.yolo.detector import Detection, get_detector, iou_xyxy
from src.yolo.schema import CLASS_NAMES, IMG_H, IMG_W


def load_gt(label_path: Path) -> list[Detection]:
    gts = []
    if label_path.exists():
        for line in label_path.read_text().split("\n"):
            if line.strip():
                c, cx, cy, w, h = line.split()
                cx, cy, w, h = float(cx) * IMG_W, float(cy) * IMG_H, float(w) * IMG_W, float(h) * IMG_H
                gts.append(Detection(CLASS_NAMES[int(c)], 1.0,
                                     [round(cx - w / 2), round(cy - h / 2), round(cx + w / 2), round(cy + h / 2)]))
    return gts


def average_precision(recalls: np.ndarray, precisions: np.ndarray) -> float:
    mrec = np.concatenate(([0.0], recalls, [1.0]))
    mpre = np.concatenate(([0.0], precisions, [0.0]))
    for i in range(len(mpre) - 2, -1, -1):
        mpre[i] = max(mpre[i], mpre[i + 1])
    idx = np.where(mrec[1:] != mrec[:-1])[0]
    return float(np.sum((mrec[idx + 1] - mrec[idx]) * mpre[idx + 1]))


def evaluate(detector, data_root: Path, split: str = "test", iou_thr: float = 0.5, limit: int | None = None) -> dict:
    images = sorted((data_root / "images" / split).glob("*.jpg"))[:limit]
    records = {c: [] for c in CLASS_NAMES}  # (confidence, is_tp)
    n_gt = {c: 0 for c in CLASS_NAMES}
    for img_path in images:
        gts = load_gt(data_root / "labels" / split / (img_path.stem + ".txt"))
        preds = detector.detect(cv2.imread(str(img_path)))
        for g in gts:
            n_gt[g.hazard_type] += 1
        used = set()
        for p in sorted(preds, key=lambda d: -d.confidence):
            best, best_i = 0.0, -1
            for i, g in enumerate(gts):
                if i in used or g.hazard_type != p.hazard_type:
                    continue
                o = iou_xyxy(p.bbox_xyxy, g.bbox_xyxy)
                if o > best:
                    best, best_i = o, i
            tp = best >= iou_thr
            if tp:
                used.add(best_i)
            records[p.hazard_type].append((p.confidence, tp))
    per_class = {}
    for c in CLASS_NAMES:
        recs = sorted(records[c], key=lambda r: -r[0])
        tp = np.cumsum([r[1] for r in recs]) if recs else np.array([])
        fp = np.cumsum([not r[1] for r in recs]) if recs else np.array([])
        rec = tp / n_gt[c] if n_gt[c] and len(recs) else np.array([])
        prec = tp / np.maximum(tp + fp, 1) if len(recs) else np.array([])
        per_class[c] = {
            "ground_truth_boxes": n_gt[c],
            "predictions": len(recs),
            "precision": round(float(prec[-1]), 3) if len(prec) else 0.0,
            "recall": round(float(rec[-1]), 3) if len(rec) else 0.0,
            "AP@0.5": round(average_precision(rec, prec), 3) if len(rec) else 0.0,
        }
    out = {
        "backend": detector.backend,
        "split": split,
        "images": len(images),
        "iou_threshold": iou_thr,
        "per_class": per_class,
        "mAP@0.5": round(float(np.mean([v["AP@0.5"] for v in per_class.values()])), 3),
        "note": "Measured on held-out SIMULATED frames only; not a real-world accuracy figure.",
    }
    return out


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--data", default="data/yolo_dataset")
    ap.add_argument("--split", default="test")
    ap.add_argument("--backend", choices=["auto", "yolo", "fallback"], default="auto")
    ap.add_argument("--weights", default=None)
    ap.add_argument("--limit", type=int, default=None)
    ap.add_argument("--out", default=None, help="optional JSON output path")
    a = ap.parse_args()
    res = evaluate(get_detector(a.backend, a.weights, conf=0.001 if a.backend == "yolo" else 0.0), Path(a.data), a.split, limit=a.limit)
    print(json.dumps(res, indent=2))
    if a.out:
        Path(a.out).write_text(json.dumps(res, indent=2))


if __name__ == "__main__":
    main()
