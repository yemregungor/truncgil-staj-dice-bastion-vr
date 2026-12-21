"""Crystal Rock planet floor (25, Crystal Rock Adım 5). Made by Claude procedurally (no concept), in the flat vector style
of the other planet floors: a few large flat tone areas, small stones, no gradients.
Crystal Rock's ground is dark slate rock with a cool violet cast; the crystals belong to the layouts (the bouncy prisms)
and to the edges, so on the floor they stay small and dim:
- base: dark slate; darker smooth areas; pale dust fields stretched along the (weak) wind
- crystal veins: a few long thin branching seams whose core glows turquoise (texture alpha 1: drawn unlit by PaletteLit,
  M_PlanetFloor_CrystalRock _GlowIntensity), dim, so they read as crystal in the rock, not as an effect
- shard clusters: small flat crystal shards (turquoise and pale pink facets, dark rim), here and there
- small stones with a darker rim
Turquoise / pink, not violet: violet is the swarm's colour (18), the enemies must stand apart from the ground.
Value range matched to the Home Moon floor albedo (sRGB median grey 71, linear 0.063): on screen <= 0.10, enemies >= 2.2 : 1.
Orientation: image top = gate side (v = 1), 1024 x 2424 = 10 x 23.56 m. 48-colour palette PNG, alpha (tRNS) 255 on the
glowing vein colours, 0 elsewhere (~80 KB).
Run (cloud, Pillow + numpy): python3 tex_crystalfloor.py <out.png> [seed]"""
import math, random, sys
import numpy as np
from PIL import Image, ImageDraw

W, H = 1024, 2424
SS = 2
WIND = math.radians(-18)


def lin(c):
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def lum(rgb):
    r, g, b = (lin(x) for x in rgb)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


TONE = 1.0
ROCK = (64, 62, 76)
ROCK_DK = (50, 48, 61)
DUST_LO = (74, 72, 86)
DUST = (82, 80, 94)
DUST_HI = (90, 88, 102)
RIM = (36, 34, 46)
STONE = (78, 76, 90)
STONE_RIM = (42, 40, 52)
ROCK, ROCK_DK, DUST_LO, DUST, DUST_HI, RIM, STONE, STONE_RIM = (tuple(int(round(c * TONE)) for c in t) for t in
    (ROCK, ROCK_DK, DUST_LO, DUST, DUST_HI, RIM, STONE, STONE_RIM))
VEIN = (40, 150, 150)                   # glowing turquoise core (unlit on screen)
SHARD_T = (70, 120, 124)                # shard facets (lit, not glowing)
SHARD_T2 = (92, 146, 150)
SHARD_P = (128, 98, 112)                # pale pink facets
SHARD_P2 = (150, 118, 132)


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


def vein(d, rng, x, y, a, segs, cores):
    pts = [(x, y)]
    for _ in range(segs):
        L = rng.uniform(30, 70)
        x, y = x + L * math.cos(a), y + L * math.sin(a)
        pts.append((x, y))
        a += rng.uniform(-0.45, 0.45)
        if rng.random() < 0.3:
            b = a + rng.choice((-1, 1)) * rng.uniform(0.6, 1.1)
            L2 = rng.uniform(20, 45)
            br = [(x, y), (x + L2 * math.cos(b), y + L2 * math.sin(b))]
            d.line(S(br), fill=RIM, width=5 * SS, joint="curve")
            cores.append((br, 1))
    d.line(S(pts), fill=RIM, width=7 * SS, joint="curve")
    cores.append((pts, 2))


def shard_cluster(d, rng, cx, cy):
    """3-6 flat crystal shards fanning from a point: kite shapes, two facets each (light / dark), dark rim."""
    pink = rng.random() < 0.35
    lo, hi = (SHARD_P, SHARD_P2) if pink else (SHARD_T, SHARD_T2)
    for _ in range(rng.randint(3, 6)):
        a = rng.uniform(0, 2 * math.pi)
        L, w = rng.uniform(14, 34), rng.uniform(5, 9)
        tip = (cx + L * math.cos(a), cy + L * math.sin(a))
        mid = (cx + 0.35 * L * math.cos(a), cy + 0.35 * L * math.sin(a))
        nx, ny = -math.sin(a) * w, math.cos(a) * w
        left, right = (mid[0] + nx, mid[1] + ny), (mid[0] - nx, mid[1] - ny)
        d.polygon(S([(cx, cy), left, tip, right]), fill=RIM)
        d.polygon(S([(cx, cy), (left[0] * 0.85 + cx * 0.15, left[1] * 0.85 + cy * 0.15), tip]), fill=hi)
        d.polygon(S([(cx, cy), tip, (right[0] * 0.85 + cx * 0.15, right[1] * 0.85 + cy * 0.15)]), fill=lo)


def make(seed=25):
    rng = random.Random(seed)
    im = Image.new("RGB", (W * SS, H * SS), ROCK)
    d = ImageDraw.Draw(im)
    for _ in range(8):
        d.polygon(S(blob(rng, rng.uniform(0, W), rng.uniform(0, H), rng.uniform(160, 320), rng.uniform(220, 440),
                         rng.uniform(0, math.pi))), fill=ROCK_DK)
    for _ in range(8):
        cx, cy = rng.uniform(-60, W + 60), rng.uniform(0, H)
        rx, ry = rng.uniform(130, 260), rng.uniform(320, 620)
        d.polygon(S(blob(rng, cx, cy, rx, ry, WIND + rng.uniform(-0.15, 0.15), k=13, jitter=0.28)), fill=DUST_LO)
        d.polygon(S(blob(rng, cx + rng.uniform(-40, 40), cy + rng.uniform(-60, 60), rx * 0.6, ry * 0.58,
                         WIND + rng.uniform(-0.1, 0.1), k=11, jitter=0.3)), fill=DUST)
        if rng.random() < 0.4:
            d.polygon(S(blob(rng, cx + rng.uniform(-30, 30), cy + rng.uniform(-50, 50), rx * 0.28, ry * 0.28, WIND, k=9,
                             jitter=0.3)), fill=DUST_HI)
    cores = []
    for _ in range(9):
        vein(d, rng, rng.uniform(40, W - 40), rng.uniform(60, H - 60), rng.uniform(0, 2 * math.pi), rng.randint(4, 8), cores)
    for _ in range(46):
        x, y, r = rng.uniform(10, W - 10), rng.uniform(10, H - 10), rng.uniform(5, 13)
        p = blob(rng, x, y, r * 1.2, r, rng.uniform(0, math.pi), k=7, jitter=0.25)
        d.polygon(S(p), fill=STONE_RIM)
        d.polygon(S([(x + (px - x) * 0.72, y + (py - y) * 0.72 - r * 0.15) for px, py in p]), fill=STONE)
    for _ in range(16):
        shard_cluster(d, rng, rng.uniform(30, W - 30), rng.uniform(40, H - 40))
    for pts, w in cores:
        d.line(S(pts), fill=VEIN, width=w * SS, joint="curve")
    return im.resize((W, H), Image.LANCZOS)


def is_vein(rgb):
    r, g, b = rgb
    return g >= 110 and b >= 110 and g > 2.2 * r


def save(img, out):
    q = img.quantize(colors=48, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    pal = q.getpalette()[:48 * 3]
    alpha = bytes(255 if is_vein(tuple(pal[i * 3:i * 3 + 3])) else 0 for i in range(len(pal) // 3))
    q.save(out, optimize=True, transparency=alpha)
    return sum(1 for a in alpha if a)


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "T_PlanetFloor_CrystalRock.png"
    seed = int(sys.argv[2]) if len(sys.argv) > 2 else 25
    n = save(make(seed), out)
    img = Image.open(out).convert("RGBA")
    a = np.asarray(img).astype(np.float64)
    rgb, al = a[..., :3] / 255, a[..., 3] / 255
    l = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4) @ np.array([0.2126, 0.7152, 0.0722])
    print("albedo luminance: median %.4f p5 %.4f p95 %.4f max %.4f (Home Moon grey 71: %.4f); glow colours %d, glow "
          "pixels %.2f %%" % (np.median(l), np.percentile(l, 5), np.percentile(l, 95), l.max(), lum((71, 71, 71)), n,
                               100 * (al > 0.5).mean()))
