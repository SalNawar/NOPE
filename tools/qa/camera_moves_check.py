"""Lists the frames of a camera_moves run that show a black patch which is not in the frames before and after it.

usage: python tools/qa/camera_moves_check.py <run folder>/seq   (each sub folder is one move)
A patch is a blob of at least MIN px (at quarter size) under LUMA that neither neighbour frame has within GROW px.
Exit code 1 when any frame is listed.
"""
import glob, os, sys
import numpy as np
from PIL import Image
from scipy import ndimage

LUMA, MIN, GROW = 18, 12, 8


def dark(path):
    im = Image.open(path).convert("L")
    im = im.resize((im.width // 4, im.height // 4))
    return np.asarray(im) < LUMA


def main(root):
    bad = 0
    for move in sorted(d for d in glob.glob(os.path.join(root, "*")) if os.path.isdir(d)):
        files = sorted(glob.glob(os.path.join(move, "*.png")) + glob.glob(os.path.join(move, "*.jpg")))
        masks = [dark(f) for f in files]
        grown = [ndimage.binary_dilation(m, iterations=GROW) for m in masks]
        for i, m in enumerate(masks):
            near = np.zeros_like(m)
            for j in (i - 1, i + 1):
                if 0 <= j < len(masks):
                    near |= grown[j]
            lab, n = ndimage.label(m & ~near)
            for k, sl in enumerate(ndimage.find_objects(lab), 1):
                c = int((lab[sl] == k).sum())
                if c >= MIN:
                    bad += 1
                    print(f"{os.path.basename(move)} {os.path.basename(files[i])} box x{sl[1].start*4}-{sl[1].stop*4} y{sl[0].start*4}-{sl[0].stop*4} px {c*16}")
    print("frames on the list:", bad)
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
