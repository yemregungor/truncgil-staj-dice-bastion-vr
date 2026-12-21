"""Volcanic World planet floor (25, Volcanic World Adım 5). Made by Claude procedurally (the developer was away), in the
flat vector style of the Home Moon / Frost Moon floors: a few large flat tone areas, small stones, no gradients.
Volcanic World's ground is NOT lava: lava is only in the vents (the planet's rule, K2), which must stay the only round,
bright orange shapes on the floor. The ground is cooled basalt with ash, in warm dark greys:
- base: dark basalt; darker areas of older, smoother flows
- ash drifts: lighter, muted grey-beige fields stretched along the wind (diagonal)
- columnar joints: in a few patches the basalt shows the tops of its columns (polygon cells with dark seams)
- ember cracks: a few long branching cracks, a dark rim with a thin core that glows (texture alpha 1: drawn unlit by
  PaletteLit, M_PlanetFloor_VolcanicWorld _GlowIntensity), dim, so they read as hot ground, not as vents
- small stones with a darker rim
Value range matched to the Home Moon floor albedo (sRGB median grey 71, linear 0.063), so the on-screen floor stays
<= 0.10 and the enemies >= 2.2 : 1 (18).
Orientation: image top = gate side (v = 1), 1024 x 2424 = 10 x 23.56 m, like T_PlanetFloor_HomeMoon.
Output: 48-colour palette PNG; alpha (tRNS) 255 on the ember-core colours, 0 elsewhere (~80 KB; RGBA ~200 KB could not
be written to the device).
Run (cloud, Pillow + numpy): python3 tex_volcanicfloor.py <out.png> [seed]"""
import math, random, sys
import numpy as np
from PIL import Image, ImageDraw

W, H = 1024, 2424
SS = 2                                   # supersampling for clean edges
WIND = math.radians(24)                  # wind direction (stretch of the ash drifts), from vertical


def lin(c):
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def lum(rgb):
    r, g, b = (lin(x) for x in rgb)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


# tones (sRGB), x TONE; the albedo median then matches the Home Moon floor's (grey 71: 0.063)
TONE = 1.0
BASALT = (66, 60, 58)
BASALT_DK = (52, 47, 46)
ASH_LO = (76, 71, 67)
ASH = (85, 79, 74)
ASH_HI = (94, 88, 82)
SEAM = (40, 36, 36)
RIM = (34, 29, 28)
STONE = (80, 74, 70)
STONE_RIM = (44, 40, 39)
BASALT, BASALT_DK, ASH_LO, ASH, ASH_HI, SEAM, RIM, STONE, STONE_RIM = (tuple(int(round(c * TONE)) for c in t) for t in
    (BASALT, BASALT_DK, ASH_LO, ASH, ASH_HI, SEAM, RIM, STONE, STONE_RIM))
EMBER = (176, 64, 22)                    # glowing core (unlit on screen), not scaled by TONE
EMBER_HOT = (214, 104, 34)               # a few brighter spots along the cores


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


def columns(d, rng, cx, cy, rx, ry, cell=46):
    """Columnar joints: jittered hexagonal grid inside an ellipse, each cell's outline drawn as a dark seam, a few cells
    a shade darker or lighter (columns at slightly different heights)."""
    pts = []
    row = 0
    y = cy - ry
    while y <= cy + ry:
        x = cx - rx + (cell * 0.5 if row % 2 else 0)
        while x <= cx + rx:
            if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1.0:
                pts.append((x + rng.uniform(-6, 6), y + rng.uniform(-6, 6)))
            x += cell
        y += cell * 0.866
        row += 1
    for (px, py) in pts:
        hexa = [(px + cell * 0.55 * math.cos(math.radians(60 * k + 30)) + rng.uniform(-2.5, 2.5),
                 py + cell * 0.55 * math.sin(math.radians(60 * k + 30)) + rng.uniform(-2.5, 2.5)) for k in range(6)]
        shade = rng.random()
        fill = BASALT_DK if shade < 0.2 else (ASH_LO if shade > 0.92 else BASALT)
        d.polygon(S(hexa), fill=fill, outline=SEAM, width=2 * SS)


def crack(d, rng, x, y, a, segs, glow_cores):
    """Ember crack: a dark rim polyline; its core polyline is drawn later (glowing)."""
    pts = [(x, y)]
    for _ in range(segs):
        L = rng.uniform(26, 60)
        x, y = x + L * math.cos(a), y + L * math.sin(a)
        pts.append((x, y))
        a += rng.uniform(-0.55, 0.55)
        if rng.random() < 0.3:
            b = a + rng.choice((-1, 1)) * rng.uniform(0.7, 1.2)
            L2 = rng.uniform(18, 40)
            br = [(x, y), (x + L2 * math.cos(b), y + L2 * math.sin(b))]
            d.line(S(br), fill=RIM, width=5 * SS, joint="curve")
            glow_cores.append((br, 1))
    d.line(S(pts), fill=RIM, width=7 * SS, joint="curve")
    glow_cores.append((pts, 2))


def make(seed=25):
    rng = random.Random(seed)
    im = Image.new("RGB", (W * SS, H * SS), BASALT)
    d = ImageDraw.Draw(im)
    # 1. darker areas of older, smoother flows
    for _ in range(8):
        d.polygon(S(blob(rng, rng.uniform(0, W), rng.uniform(0, H), rng.uniform(160, 320), rng.uniform(220, 440),
                         rng.uniform(0, math.pi))), fill=BASALT_DK)
    # 2. columnar joints in a few patches
    for _ in range(3):
        columns(d, rng, rng.uniform(120, W - 120), rng.uniform(150, H - 150), rng.uniform(110, 190), rng.uniform(130, 230))
    # 3. ash drifts along the wind
    for _ in range(8):
        cx, cy = rng.uniform(-60, W + 60), rng.uniform(0, H)
        rx, ry = rng.uniform(130, 260), rng.uniform(320, 620)
        d.polygon(S(blob(rng, cx, cy, rx, ry, WIND + rng.uniform(-0.15, 0.15), k=13, jitter=0.28)), fill=ASH_LO)
        d.polygon(S(blob(rng, cx + rng.uniform(-40, 40), cy + rng.uniform(-60, 60), rx * 0.6, ry * 0.58,
                         WIND + rng.uniform(-0.1, 0.1), k=11, jitter=0.3)), fill=ASH)
        if rng.random() < 0.4:
            d.polygon(S(blob(rng, cx + rng.uniform(-30, 30), cy + rng.uniform(-50, 50), rx * 0.28, ry * 0.28, WIND, k=9,
                             jitter=0.3)), fill=ASH_HI)
    # 4. ember cracks (rims now, glowing cores last)
    cores = []
    for _ in range(11):
        crack(d, rng, rng.uniform(40, W - 40), rng.uniform(60, H - 60), rng.uniform(0, 2 * math.pi), rng.randint(4, 8), cores)
    # 5. small stones
    for _ in range(50):
        x, y, r = rng.uniform(10, W - 10), rng.uniform(10, H - 10), rng.uniform(5, 13)
        p = blob(rng, x, y, r * 1.2, r, rng.uniform(0, math.pi), k=7, jitter=0.25)
        d.polygon(S(p), fill=STONE_RIM)
        d.polygon(S([(x + (px - x) * 0.72, y + (py - y) * 0.72 - r * 0.15) for px, py in p]), fill=STONE)
    # 6. glowing cores on top
    for pts, w in cores:
        d.line(S(pts), fill=EMBER, width=w * SS, joint="curve")
        if w == 2 and rng.random() < 0.6:
            k = rng.randrange(1, len(pts))
            (x0, y0), (x1, y1) = pts[k - 1], pts[k]
            u = rng.uniform(0.3, 0.7)
            hx, hy = x0 + (x1 - x0) * u, y0 + (y1 - y0) * u
            d.line(S([(hx - (x1 - x0) * 0.12, hy - (y1 - y0) * 0.12), (hx + (x1 - x0) * 0.12, hy + (y1 - y0) * 0.12)]),
                   fill=EMBER_HOT, width=3 * SS)
    return im.resize((W, H), Image.LANCZOS)


def is_ember(rgb):
    r, g, b = rgb
    return r >= 120 and r > 1.9 * g and g > b


def save(img, out):
    """48 colours, no dither; alpha 255 on the ember colours (glow), 0 elsewhere."""
    q = img.quantize(colors=48, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    pal = q.getpalette()[:48 * 3]
    alpha = bytes(255 if is_ember(tuple(pal[i * 3:i * 3 + 3])) else 0 for i in range(len(pal) // 3))
    q.save(out, optimize=True, transparency=alpha)
    return sum(1 for a in alpha if a)


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "T_PlanetFloor_VolcanicWorld.png"
    seed = int(sys.argv[2]) if len(sys.argv) > 2 else 25
    n = save(make(seed), out)
    img = Image.open(out).convert("RGBA")
    a = np.asarray(img).astype(np.float64)
    rgb, al = a[..., :3] / 255, a[..., 3] / 255
    l = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4) @ np.array([0.2126, 0.7152, 0.0722])
    print("albedo luminance: median %.4f p5 %.4f p95 %.4f max %.4f (Home Moon grey 71: %.4f); glow colours %d, glow "
          "pixels %.2f %%" % (np.median(l), np.percentile(l, 5), np.percentile(l, 95), l.max(), lum((71, 71, 71)), n,
                               100 * (al > 0.5).mean()))
