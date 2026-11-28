"""Neon regions in stills (office-no-neon, audit pc-19).

A neon pixel has saturation over 0.75 and value over 0.8 (HSV). A region is a 4-connected group of such pixels.
Usage: neon_pixels.py <still.png>... [--min 200] [--out table.tsv] [--sheet sheet.png]
Prints one row per region over --min px: still, pixels, bounding box, mean colour. Exit code 1 when any region is found.
The hall behind the window is the wall's painted art and is not masked: the table lists it, the report names it.
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage


def regions(path, min_px=200):
    a = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255.0
    mx, mn = a.max(2), a.min(2)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    mask = (sat > 0.75) & (mx > 0.8)
    lab, n = ndimage.label(mask)
    out = []
    for i, sl in enumerate(ndimage.find_objects(lab), 1):
        m = lab[sl] == i
        px = int(m.sum())
        if px < min_px:
            continue
        col = tuple(int(v) for v in a[sl][m].mean(0) * 255)
        out.append((px, sl[1].start, sl[0].start, sl[1].stop - sl[1].start, sl[0].stop - sl[0].start, tuple(col)))
    return sorted(out, reverse=True)


def main(argv):
    args = [x for x in argv if not x.startswith("--")]
    opt = dict(zip(argv, argv[1:]))
    min_px = int(opt.get("--min", 200))
    files = [f for f in args if f.lower().endswith(".png") and f != opt.get("--sheet")]
    rows, total = [], 0
    for f in files:
        for r in regions(f, min_px):
            rows.append((f.replace("\\", "/").split("/")[-1],) + r)
            total += 1
    print("still\tpx\tx\ty\tw\th\tmean_rgb")
    for r in rows:
        print("\t".join(str(v) for v in r))
    print(f"TOTAL regions over {min_px} px: {total}")
    return 1 if total else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
