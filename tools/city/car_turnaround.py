"""Renders one r17 fleet car alone, large, from front, side, three-quarter and rear (city-26).

Reads Assets/Data/City/R17/city_r17_vehicles.json (the game's own mesh data), drops the hover pods as
CityR17Models.DropPods does, and draws flat toon-shaded triangles with the vertex colours.
Usage: python tools/city/car_turnaround.py <model: taxi|bus|truck|coupe> <out.png>
"""
import base64, json, struct, sys
import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.collections import PolyCollection

ROOT = __file__.replace("\\", "/").rsplit("/tools/", 1)[0]
VIEWS = [("front", 180, 8), ("side", 90, 8), ("three-quarter", 140, -18), ("rear", 0, 8)]


def load(name):
    m = json.load(open(ROOT + "/Assets/Data/City/R17/city_r17_vehicles.json"))["models"][name]
    b = lambda k: base64.b64decode(m[k])
    pos = np.frombuffer(b("pos"), "<f4").reshape(-1, 3).copy()
    col = np.frombuffer(b("col"), "u1").reshape(-1, 4)
    att = np.frombuffer(b("att"), "u1").reshape(-1, 4)
    nrm = np.frombuffer(b("nrm"), "i1").reshape(-1, 4)[:, :3] / 127.0
    idx = np.frombuffer(b("idx"), "<u2").reshape(-1, 3)
    body = pos[att[:, 2] == 128, 1].min()
    pod = (att[:, 0] == 6) | (att[:, 2] == 191) | ((att[:, 2] == 0) & (pos[:, 1] < body - 1e-3))
    return pos, col, nrm, idx[~pod[idx].any(axis=1)]


def draw(ax, mesh, yaw_deg, pitch_deg, title):
    pos, col, nrm, idx = mesh
    a, p = np.radians(yaw_deg), np.radians(pitch_deg)
    ry = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
    rx = np.array([[1, 0, 0], [0, np.cos(p), -np.sin(p)], [0, np.sin(p), np.cos(p)]])
    r = rx @ ry
    v, n = pos @ r.T, nrm @ r.T
    tri = v[idx]
    depth = tri[:, :, 2].mean(axis=1)
    order = np.argsort(-depth)  # far first
    face_n = n[idx].mean(axis=1)
    light = np.clip(face_n @ np.array([-0.4, 0.8, -0.5]), 0, 1) * 0.55 + 0.45
    c = col[idx, :3].mean(axis=1) / 255.0 * light[:, None]
    sel = order
    ax.add_collection(PolyCollection(tri[sel][:, :, :2], facecolors=np.clip(c[sel], 0, 1), edgecolors=(0, 0, 0, 0.35), linewidths=0.25))
    ax.set_xlim(v[:, 0].min() - 0.3, v[:, 0].max() + 0.3)
    ax.set_ylim(v[:, 1].min() - 0.3, v[:, 1].max() + 0.3)
    ax.set_aspect("equal")
    ax.axis("off")
    ax.set_title(title, fontsize=11)


if __name__ == "__main__":
    name, out = sys.argv[1], sys.argv[2]
    mesh = load(name)
    fig, axes = plt.subplots(2, 2, figsize=(16, 9), facecolor="#d8d4c8")
    for ax, (t, yaw, pitch) in zip(axes.flat, VIEWS):
        draw(ax, mesh, yaw, pitch, t)
    fig.suptitle(f"{name}: {len(mesh[3])} triangles drawn (low poly), pods removed", fontsize=13)
    fig.savefig(out, dpi=120)
