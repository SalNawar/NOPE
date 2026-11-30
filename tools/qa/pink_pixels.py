"""Pink regions in stills (audit other-03: "there is a pink thing here?", Saleh 2026-10-19).

A pink pixel has hue 290 to 350 degrees, saturation over 0.3 and value over 0.5 (HSV). A region is a 4-connected group of such pixels.
Pale paper stock (saturation about 0.12) is not pink. The old ENTRY VISA dash ink #8A2F3B under the booklet light measured (187,115,129): saturation 0.38.
Usage: pink_pixels.py <still.png>... [--min 40]
Prints one row per region over --min px: still, pixels, bounding box, mean colour. Exit code 1 when any region is found.
Run it on the stills of the scenario read_lift_size (desk_rest and desk_rest_1280 show the whole passport with its visa box).
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage


def pink_mask(rgb):
    """Boolean mask of the pink pixels of an RGB array (floats 0 to 1)."""
    mx, mn = rgb.max(2), rgb.min(2)
    d = np.maximum(mx - mn, 1e-6)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    hue = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    return (hue >= 290) & (hue <= 350) & (sat > 0.3) & (mx > 0.5)


def regions(path, min_px=40):
    a = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255.0
    lab, _ = ndimage.label(pink_mask(a))
    out = []
    for i, sl in enumerate(ndimage.find_objects(lab), 1):
        m = lab[sl] == i
        px = int(m.sum())
        if px >= min_px:
            col = tuple(int(v) for v in a[sl][m].mean(0) * 255)
            out.append((px, sl[1].start, sl[0].start, sl[1].stop - sl[1].start, sl[0].stop - sl[0].start, col))
    return sorted(out, reverse=True)


def main(argv):
    opt = dict(zip(argv, argv[1:]))
    min_px = int(opt.get("--min", 40))
    files = [f for f in argv if f.lower().endswith(".png")]
    total = 0
    print("still\tpx\tx\ty\tw\th\tmean_rgb")
    for f in files:
        for r in regions(f, min_px):
            print("\t".join(str(v) for v in (f.replace("\\", "/").split("/")[-1],) + r))
            total += 1
    print(f"TOTAL pink regions over {min_px} px: {total}")
    return 1 if total else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
