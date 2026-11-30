"""Counts loose teal specks in the PC wallpaper (D2 skyline). Usage: python tools/qa/wallpaper_fringe_check.py <png> [max_specks]
A speck is a teal-line pixel group of under 60 px. The ragged sky mask left hundreds; a clean outline leaves few. Exit 1 over the limit."""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage

img = np.asarray(Image.open(sys.argv[1]).convert('RGB')).astype(int)
r, g, b = img[..., 0], img[..., 1], img[..., 2]
teal = (b - r > 8) & (r < 120) & (g > r)
lab, n = ndimage.label(teal, structure=np.ones((3, 3)))
sizes = ndimage.sum(teal, lab, range(1, n + 1)) if n else []
specks = int(sum(1 for s in sizes if s < 60))
limit = int(sys.argv[2]) if len(sys.argv) > 2 else 20
print(f'teal px {int(teal.sum())}, groups {n}, specks(<60px) {specks}, limit {limit}')
sys.exit(1 if specks > limit else 0)
