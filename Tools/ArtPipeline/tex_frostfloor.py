"""Frost Moon planet floor (25, Adım 5). Made by Claude procedurally (the developer was away; the Home Moon floor was a
Nano Banana Pro image, 18), in the same flat vector style: a few large flat tone areas, small stones, no gradients.
Frost Moon's ground is NOT ice: the ice patches are the planet's rule (K2) and must be the only glossy, bright-rimmed
shapes on the floor. The ground is frozen, wind-packed snow over dark rock, in cold blue-slate tones:
- base: dark frozen rock (Void / slate blue)
- large wind-packed snow fields (lighter, irregular, stretched along the wind: diagonal)
- sastrugi: thin curved wind ripples on the snow fields
- frost cracks: thin dark branching lines on the rock
- small stones with a darker rim, like the Home Moon floor
No ellipses with bright rims (those read as ice patches / effect rings).
Value range matched to the Home Moon floor albedo (sRGB 60..82, median 71 grey; here the same luminance in blue), so
the on-screen floor stays <= 0.10 and the enemies >= 2.2 : 1 (18).
Orientation: image top = gate side (v = 1), 1024 x 2424 = 10 x 23.56 m, like T_PlanetFloor_HomeMoon. Alpha 0.
Run (cloud, Pillow + numpy): python3 tex_frostfloor.py <out.png> [seed]"""
import math, random, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H = 1024, 2424
SS = 2                                   # supersampling for clean edges
WIND = math.radians(-28)                 # wind direction (stretch of the snow fields), from vertical


def lin(c):
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def lum(rgb):
    r, g, b = (lin(x) for x in rgb)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


# tones (sRGB), x TONE; the albedo median then matches the Home Moon floor's (grey 71: 0.063)
TONE = 0.89
ROCK_DK = (44, 56, 76)
ROCK = (52, 66, 88)
SNOW_LO = (66, 82, 104)
SNOW = (76, 92, 114)
SNOW_HI = (86, 102, 124)
CRACK = (34, 44, 62)
STONE = (70, 84, 104)
STONE_RIM = (40, 50, 68)
ROCK_DK, ROCK, SNOW_LO, SNOW, SNOW_HI, CRACK, STONE, STONE_RIM = (tuple(int(round(c * TONE)) for c in t) for t in
    (ROCK_DK, ROCK, SNOW_LO, SNOW, SNOW_HI, CRACK, STONE, STONE_RIM))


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


def make(seed=25):
    rng = random.Random(seed)
    im = Image.new("RGB", (W * SS, H * SS), ROCK)
    d = ImageDraw.Draw(im)
    # 1. darker rock areas
    for _ in range(7):
        d.polygon(S(blob(rng, rng.uniform(0, W), rng.uniform(0, H), rng.uniform(160, 320), rng.uniform(220, 420),
                         rng.uniform(0, math.pi))), fill=ROCK_DK)
    # 2. wind-packed snow fields, stretched along the wind
    fields = []
    for _ in range(9):
        cx, cy = rng.uniform(-60, W + 60), rng.uniform(0, H)
        rx, ry = rng.uniform(150, 300), rng.uniform(380, 700)
        p = blob(rng, cx, cy, rx, ry, WIND + rng.uniform(-0.15, 0.15), k=13, jitter=0.28)
        d.polygon(S(p), fill=SNOW_LO)
        fields.append((cx, cy, rx, ry))
        # lighter crest inside the field
        p2 = blob(rng, cx + rng.uniform(-40, 40), cy + rng.uniform(-60, 60), rx * 0.62, ry * 0.6,
                  WIND + rng.uniform(-0.1, 0.1), k=11, jitter=0.3)
        d.polygon(S(p2), fill=SNOW)
        if rng.random() < 0.5:
            p3 = blob(rng, cx + rng.uniform(-30, 30), cy + rng.uniform(-50, 50), rx * 0.3, ry * 0.3, WIND, k=9, jitter=0.3)
            d.polygon(S(p3), fill=SNOW_HI)
    # 3. sastrugi: thin curved wind ripples on the snow
    for (cx, cy, rx, ry) in fields:
        for _ in range(rng.randint(2, 4)):
            ox, oy = rng.uniform(-rx * 0.5, rx * 0.5), rng.uniform(-ry * 0.5, ry * 0.5)
            L = rng.uniform(90, 200)
            pts = []
            for t in range(12):
                u = t / 11 - 0.5
                x = u * L
                y = 10 * math.sin(u * 3.0 + rng.uniform(0, 1))
                c, s = math.cos(WIND + math.pi / 2), math.sin(WIND + math.pi / 2)
                pts.append((cx + ox + x * c - y * s, cy + oy + x * s + y * c))
            d.line(S(pts), fill=SNOW_HI, width=3 * SS, joint="curve")
    # 4. frost cracks on the rock: branching thin dark lines
    for _ in range(14):
        x, y = rng.uniform(0, W), rng.uniform(0, H)
        a = rng.uniform(0, 2 * math.pi)
        for seg in range(rng.randint(3, 6)):
            L = rng.uniform(30, 80)
            nx, ny = x + L * math.cos(a), y + L * math.sin(a)
            d.line([(x * SS, y * SS), (nx * SS, ny * SS)], fill=CRACK, width=3 * SS)
            if rng.random() < 0.4:
                b = a + rng.choice((-1, 1)) * rng.uniform(0.6, 1.1)
                L2 = rng.uniform(20, 45)
                d.line([(nx * SS, ny * SS), ((nx + L2 * math.cos(b)) * SS, (ny + L2 * math.sin(b)) * SS)], fill=CRACK, width=2 * SS)
            x, y = nx, ny
            a += rng.uniform(-0.6, 0.6)
    # 5. small stones (irregular, darker rim), sparse
    for _ in range(46):
        x, y, r = rng.uniform(10, W - 10), rng.uniform(10, H - 10), rng.uniform(5, 13)
        p = blob(rng, x, y, r * 1.2, r, rng.uniform(0, math.pi), k=7, jitter=0.25)
        d.polygon(S(p), fill=STONE_RIM)
        p2 = [(x + (px - x) * 0.72, y + (py - y) * 0.72 - r * 0.15) for px, py in p]
        d.polygon(S(p2), fill=STONE)
    im = im.resize((W, H), Image.LANCZOS)
    a = np.asarray(im)
    rgba = np.dstack([a, np.zeros(a.shape[:2], np.uint8)])
    return Image.fromarray(rgba, "RGBA")


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "T_PlanetFloor_FrostMoon.png"
    seed = int(sys.argv[2]) if len(sys.argv) > 2 else 25
    img = make(seed)
    # 48 renge indirgenmiş, alfası 0 (tRNS) PNG: düz renkli stilde kayıp yok, dosya ~80 KB (RGBA ~200 KB cihaza aktarılamadı)
    q = img.convert("RGB").quantize(colors=48, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    q.save(out, optimize=True, transparency=bytes([0] * (len(q.getpalette()) // 3)))
    img = Image.open(out).convert("RGBA")
    a = np.asarray(img)[..., :3].astype(np.float64) / 255
    l = np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4) @ np.array([0.2126, 0.7152, 0.0722])
    print("albedo luminance: median %.4f p5 %.4f p95 %.4f max %.4f (Home Moon grey 71: %.4f)" %
          (np.median(l), np.percentile(l, 5), np.percentile(l, 95), l.max(), lum((71, 71, 71))))
