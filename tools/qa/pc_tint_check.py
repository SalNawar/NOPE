"""PC wallpaper tint per culture (pc-30).

Usage: pc_tint_check.py <run stills folder> [--min 1.5]
Reads the stills of the scenario pc_tint: tint_none_1920x1080.png (a true no leader) and tint_<culture>_1920x1080.png.
The patch is x 200..500, y 200..400 of the 1920x1080 still. For each culture prints the mean absolute pixel difference
to the no leader still (0..255) and exits 1 when any culture is under --min (1.5 by default).
"""
import sys
import glob
import os
import numpy as np
from PIL import Image

BOX = (200, 200, 500, 400)


def patch(path):
    return np.asarray(Image.open(path).convert("RGB").crop(BOX)).astype(np.float32)


def main(argv):
    folder = argv[1]
    floor = float(argv[argv.index("--min") + 1]) if "--min" in argv else 1.5
    base = patch(os.path.join(folder, "tint_none_1920x1080.png"))
    bad = 0
    for path in sorted(glob.glob(os.path.join(folder, "tint_*_1920x1080.png"))):
        name = os.path.basename(path)[len("tint_"):-len("_1920x1080.png")]
        if name == "none":
            continue
        diff = float(np.abs(patch(path) - base).mean())
        ok = diff >= floor
        bad += not ok
        print(f"pc-30 tint.{name} meanDiff {diff:.2f} of 255 (min {floor}) {'ok' if ok else 'FAIL'}")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
