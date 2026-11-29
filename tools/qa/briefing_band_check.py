"""documents-08 band measure: longest run of rows without ink in the main column and the right column of the morning paper, as a share of the paper's height.
usage: python band.py <stills dir> [debug dir]"""
import sys, glob, os
from PIL import Image, ImageDraw
import numpy as np
LIMIT = 4.0
def paper_box(a):
    cream = (a[:,:,0] > 215) & (a[:,:,1] > 205) & (a[:,:,2] > 170) & (a[:,:,2] < 245)
    h, w = cream.shape
    rows = np.where(cream.sum(1) > 0.35 * w * 0.64)[0]
    cols = np.where(cream[rows[0]:rows[-1]].sum(0) > 0.35 * (rows[-1]-rows[0]))[0]
    return cols[0], rows[0], cols[-1], rows[-1]
def longest(empty):
    best = cur = 0; at = 0
    for i, e in enumerate(empty):
        cur = cur + 1 if e else 0
        if cur > best: best, at = cur, i - cur + 1
    return best, at
def measure(path, dbg=None):
    im = Image.open(path).convert('RGB'); a = np.asarray(im).astype(int)
    x0, y0, x1, y1 = paper_box(a); W, H = x1 - x0, y1 - y0
    paper = np.median(a[y0 + int(.76*H):y0 + int(.8*H), x0 + int(.1*W):x0 + int(.2*W)].reshape(-1, 3), axis=0)  # clear cream between the rules
    ink = np.abs(a - paper).sum(2) > 60
    out = {}
    d = ImageDraw.Draw(im)
    for name, (xa, xb, ya, yb) in {'main': (.03, .64, .74, .085), 'right': (.69, .97, .725, .085)}.items():
        ta, tb = int(y0 + (1 - ya) * H), int(y0 + (1 - yb) * H)
        cx0, cx1 = int(x0 + xa * W), int(x0 + xb * W)
        empty = [(ink[r, cx0:cx1].sum() < 3) for r in range(ta, tb)]
        run, at = longest(empty)
        out[name] = 100.0 * run / H
        d.rectangle([cx0, ta, cx1, tb], outline=(0, 255, 0))
        d.rectangle([cx0, ta + at, cx1, ta + at + run], outline=(255, 0, 0))
    if dbg: im.resize((im.width // 2, im.height // 2)).save(dbg)
    return (x0, y0, x1, y1), out
if __name__ == '__main__':
    d = sys.argv[1]; dbg = sys.argv[2] if len(sys.argv) > 2 else None
    bad = 0
    for p in sorted(glob.glob(os.path.join(d, '*_briefing_*.png'))):
        n = os.path.basename(p)
        box, o = measure(p, os.path.join(dbg, n) if dbg else None)
        ok = max(o.values()) <= LIMIT; bad += not ok
        print(f"{n}: paper {box[2]-box[0]}x{box[3]-box[1]} main {o['main']:.1f}% right {o['right']:.1f}% {'ok' if ok else 'RED'}")
    print('band: %d of 8 red' % bad)
    sys.exit(1 if bad else 0)
