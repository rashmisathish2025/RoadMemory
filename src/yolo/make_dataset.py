"""Generate a labelled YOLO dataset from the project's own simulated dashcam frames.

Everything here is SIMULATED data. Labels are exact (taken from the simulator's projection),
and light augmentation (brightness, noise, blur, haze) is added so the task is not trivial.

Usage (from repo root):
    python -m src.yolo.make_dataset --out data/yolo_dataset --train 1500 --val 300 --test 300
"""

from __future__ import annotations

import argparse
import json
import random
import shutil
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

from src.virtual_sensors import GPSReading
from src.yolo.labelled_camera import LabelledVirtualCamera, yolo_label_lines
from src.yolo.schema import CLASS_NAMES

# (min_w, max_w, min_l, max_l) in metres for each hazard type.
SIZE_RANGES = {
    "pothole": (0.35, 0.9, 0.35, 0.9),
    "speed_breaker": (2.5, 3.5, 0.3, 0.5),
    "road_crack": (0.6, 1.6, 0.3, 1.0),
    "waterlogging": (1.0, 3.0, 0.8, 2.5),
    "uneven_surface": (0.8, 2.0, 0.8, 2.0),
}


def random_scene(rng: random.Random) -> list[tuple[dict, float, float]]:
    """Return a list of (hazard_dict, forward_m, lateral_m) as the simulator would pass in."""
    if rng.random() < 0.15:
        return []  # negative frame: empty road
    scene = []
    used_fwd: list[float] = []
    for _ in range(rng.choice([1, 1, 1, 2, 2, 3])):
        h_type = rng.choice(CLASS_NAMES)
        w0, w1, l0, l1 = SIZE_RANGES[h_type]
        fwd = rng.uniform(3.5, 20.0)
        if any(abs(fwd - u) < 3.0 for u in used_fwd):
            continue  # avoid heavily overlapping hazards
        used_fwd.append(fwd)
        lat = rng.uniform(-2.2, 2.2)
        scene.append(
            (
                {"hazard_type": h_type, "width_m": rng.uniform(w0, w1), "length_m": rng.uniform(l0, l1)},
                fwd,
                lat,
            )
        )
    return scene


def augment(img: Image.Image, rng: random.Random, np_rng: np.random.Generator) -> Image.Image:
    arr = np.asarray(img).astype(np.float32)
    arr = arr * rng.uniform(0.65, 1.25) + rng.uniform(-18, 18)  # brightness / contrast
    arr += np_rng.normal(0, rng.uniform(0, 9), arr.shape)  # sensor noise
    out = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    if rng.random() < 0.4:
        out = out.filter(ImageFilter.GaussianBlur(rng.uniform(0.4, 1.3)))  # motion/defocus blur
    return out


def build_split(name: str, count: int, root: Path, seed: int) -> dict[str, int]:
    rng, np_rng = random.Random(seed), np.random.default_rng(seed)
    img_dir, lab_dir = root / "images" / name, root / "labels" / name
    img_dir.mkdir(parents=True, exist_ok=True)
    lab_dir.mkdir(parents=True, exist_ok=True)
    tmp = root / "_tmp"
    cam = LabelledVirtualCamera("DS", tmp)
    per_class = {c: 0 for c in CLASS_NAMES}
    for i in range(count):
        speed = rng.uniform(15, 35)
        gps = GPSReading("DS", f"sim_{name}_{i}", 12.97, 79.156, 0.0, 0.0, speed / 3.6, speed, 0.0, "SEG")
        scene = random_scene(rng)
        frame_path = cam.capture(f"{name}{i:05d}", gps, scene)
        img = augment(Image.open(frame_path).convert("RGB"), rng, np_rng)
        stem = f"{name}_{i:05d}"
        img.save(img_dir / f"{stem}.jpg", quality=92)
        (lab_dir / f"{stem}.txt").write_text("\n".join(yolo_label_lines(cam.last_labels)) + "\n")
        for lab in cam.last_labels:
            per_class[lab["hazard_type"]] += 1
        frame_path.unlink()
    shutil.rmtree(tmp, ignore_errors=True)
    return per_class


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--out", default="data/yolo_dataset")
    ap.add_argument("--train", type=int, default=1500)
    ap.add_argument("--val", type=int, default=300)
    ap.add_argument("--test", type=int, default=300)
    ap.add_argument("--seed", type=int, default=7)
    a = ap.parse_args()
    root = Path(a.out)
    manifest = {"source": "SIMULATED frames from src/virtual_sensors.VirtualCamera", "seed": a.seed, "splits": {}}
    for k, (name, n) in enumerate([("train", a.train), ("val", a.val), ("test", a.test)]):
        manifest["splits"][name] = {"images": n, "boxes_per_class": build_split(name, n, root, a.seed + 1000 * k)}
        print(name, manifest["splits"][name])
    (root / "data.yaml").write_text(
        f"path: {root.resolve().as_posix()}\ntrain: images/train\nval: images/val\ntest: images/test\n"
        f"nc: {len(CLASS_NAMES)}\nnames: {CLASS_NAMES}\n"
    )
    (root / "dataset_manifest.json").write_text(json.dumps(manifest, indent=2))


if __name__ == "__main__":
    main()
