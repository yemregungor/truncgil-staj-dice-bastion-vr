"""Storm Giant planet floor (25, Storm Giant Adım 5). Made by Claude procedurally (no concept), in the flat vector style
of the other planet floors: a few large flat tone areas, small stones, no gradients.
Storm Giant's outpost stands on a bare rock platform high in the gas giant's atmosphere; the wind has scoured it:
- base: dark storm-blue rock; darker smooth areas
- wind grooves: long, narrow, shallow scours along the wind (a darker groove with a thin lighter lip on one side), in
  bands; the wind lanes' own streaks (pale, moving: WindLane) are the only light, moving lines on the field, so the
  grooves stay dim and still, and run at a different angle than the lanes
- wind-swept grit: a few long pale-ish strips, small stones with a darker rim
No glowing colours (texture alpha 0 everywhere: the floor is lit; a PNG without the tRNS chunk would read alpha 1 = all
unlit). Value range matched to the Home Moon floor albedo (sRGB median grey 71, linear 0.063): on screen <= 0.10, enemies
>= 2.2 : 1. Orientation: image top = gate side (v = 1), 1024 x 2424 = 10 x 23.56 m. 48-colour palette PNG (~70 KB).
Run (cloud, Pillow + numpy): python3 tex_stormfloor.py <out.png> [seed]"""
import math, random, sys
import numpy as np
from PIL import Image, ImageDraw

W, H = 1024, 2424
SS = 2
WIND = math.radians(-24)


def lin(c):
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def lum(rgb):
    r, g, b = (lin(x) for x in rgb)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


ROCK = (60, 69, 88)
ROCK_DK = (49, 57, 74)
GROOVE = (42, 49, 64)
LIP = (72, 82, 102)
GRIT = (70, 79, 97)
GRIT_HI = (78, 88, 106)
STONE = (82, 90, 108)
STONE_RIM = (40, 46, 60)


def chaikin(pts, n=3):
    for _ in range(n):
        out = []
        for i in range(len(pts)):
            a, b = pts[i], pts[(i + 1) % len(pts)]
            out += [(0.75 * a[0] + 0.25 * b[0], 0.75 * a[1] + 0.25 * b[1]), (0.25 * a[0] + 0.75 * b[0], 0.25 * a[1] + 0.75 * b[1])]
        pts = out
    return pts


def blob(rng, cx, cy, rx, ry, rot, k=11, jitter=0.35):
    pts = []
    for i in range(k):
        a = 2 * math.pi * i / k
        r = 1.0 + rng.uniform(-jitter, jitter)
        x, y = rx * r * math.cos(a), ry * r * math.sin(a)
        c, s = math.cos(rot), math.sin(rot)
        pts.append((cx + x * c - y * s, cy + x * s + y * c))
    return chaikin(pts)


def S(pts):
    return [(x * SS, y * SS) for x, y in pts]



def groove(d, rng, cx, cy, length, width, ang):
    """A wind scour: a long narrow lens (dark) with a thin lighter lip along its upwind side."""
    p = blob(rng, cx, cy, length / 2, width / 2, ang, k=12, jitter=0.12)
    d.polygon(S(p), fill=GROOVE)
    nx, ny = -math.sin(ang) * width * 0.55, math.cos(ang) * width * 0.55
    lip = [(cx - math.cos(ang) * length * 0.42 + nx, cy - math.sin(ang) * length * 0.42 + ny),
           (cx + math.cos(ang) * length * 0.38 + nx, cy + math.sin(ang) * length * 0.38 + ny)]
    d.line(S(lip), fill=LIP, width=max(1, int(width * 0.18)) * SS)


def make(seed=25):
    rng = random.Random(seed)
    im = Image.new("RGB", (W * SS, H * SS), ROCK)
    d = ImageDraw.Draw(im)
    for _ in range(8):
        d.polygon(S(blob(rng, rng.uniform(0, W), rng.uniform(0, H), rng.uniform(170, 330), rng.uniform(240, 460),
                         rng.uniform(0, math.pi))), fill=ROCK_DK)
    # wind-swept grit strips
    for _ in range(9):
        cx, cy = rng.uniform(-80, W + 80), rng.uniform(0, H)
        L, w = rng.uniform(380, 760), rng.uniform(40, 90)
        d.polygon(S(blob(rng, cx, cy, L / 2, w / 2, WIND + rng.uniform(-0.08, 0.08), k=13, jitter=0.25)), fill=GRIT)
        if rng.random() < 0.5:
            d.polygon(S(blob(rng, cx, cy, L * 0.25, w * 0.3, WIND, k=9, jitter=0.25)), fill=GRIT_HI)
    # grooves in bands (several parallel scours together)
    for _ in range(14):
        bx, by = rng.uniform(0, W), rng.uniform(0, H)
        n = rng.randint(3, 6)
        for k in range(n):
            off = (k - n / 2) * rng.uniform(16, 26)
            ox, oy = -math.sin(WIND) * off, math.cos(WIND) * off
            groove(d, rng, bx + ox + rng.uniform(-30, 30), by + oy, rng.uniform(140, 320), rng.uniform(7, 13),
                   WIND + rng.uniform(-0.05, 0.05))
    for _ in range(50):
        x, y, r = rng.uniform(10, W - 10), rng.uniform(10, H - 10), rng.uniform(5, 13)
        p = blob(rng, x, y, r * 1.2, r, rng.uniform(0, math.pi), k=7, jitter=0.25)
        d.polygon(S(p), fill=STONE_RIM)
        d.polygon(S([(x + (px - x) * 0.72, y + (py - y) * 0.72 - r * 0.15) for px, py in p]), fill=STONE)
    return im.resize((W, H), Image.LANCZOS)


def save(img, out):
    q = img.quantize(colors=48, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    alpha = bytes(0 for _ in range(48))           # nothing glows (tRNS present: alpha 0 = lit)
    q.save(out, optimize=True, transparency=alpha)
    return 0


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "T_PlanetFloor_StormGiant.png"
    seed = int(sys.argv[2]) if len(sys.argv) > 2 else 25
    save(make(seed), out)
    img = Image.open(out).convert("RGBA")
    a = np.asarray(img).astype(np.float64)
    rgb, al = a[..., :3] / 255, a[..., 3] / 255
    l = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4) @ np.array([0.2126, 0.7152, 0.0722])
    print("albedo luminance: median %.4f p5 %.4f p95 %.4f max %.4f (Home Moon grey 71: %.4f); alpha max %.2f" % (
        np.median(l), np.percentile(l, 5), np.percentile(l, 95), l.max(), lum((71, 71, 71)), al.max()))
