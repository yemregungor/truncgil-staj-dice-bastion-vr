"""UI sprites + icons for the Engine Console interface (21, Design Session #21, K1 "A · Engine Console").
Panels and buttons are 9-slice textures (UI Toolkit USS: -unity-slice-*): dark translucent panels with chamfered
top-left / bottom-right corners, a thin amber line and an amber tick on the top-left cut; amber primary buttons.
USS has no gradients, box-shadows or clip-paths, so those are baked here.
Icons: white shapes with a dark outline (same language as the face glyphs, 20), tinted in USS.
Needs Python with Pillow (+ numpy). Draws at 4x and downsamples.
Usage: python ui_sprites.py [Assets/_Project/UI folder]"""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw

SS = 4
AMBER = (240, 162, 28)
AMBER_HI = (255, 186, 60)
AMBER_LO = (226, 132, 10)
PANEL = (11, 14, 21)
OUTLINE = (20, 25, 34)


def chamfer_poly(w, h, c, inset=0.0, tl=True, br=True, tr=False, bl=False):
    i = inset
    pts = []
    pts += [(i + c, i)] if tl else [(i, i)]
    pts += [(w - i - c, i), (w - i, i + c)] if tr else [(w - i, i)]
    pts += [(w - i, h - i - c), (w - i - c, h - i)] if br else [(w - i, h - i)]
    pts += [(i + c, h - i), (i, h - i - c)] if bl else [(i, h - i)]
    if tl:
        pts += [(i, i + c)]
    return pts


def canvas(w, h):
    return Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))


def down(im, w, h):
    return im.resize((w, h), Image.LANCZOS)


def scaled(pts):
    return [(x * SS, y * SS) for x, y in pts]


def vgrad(w, h, top, bottom):
    a = np.linspace(0, 1, h * SS)[:, None, None]
    t = np.array(top, float)[None, None, :]
    b = np.array(bottom, float)[None, None, :]
    g = t * (1 - a) + b * a
    g = np.repeat(g, w * SS, axis=1)
    return Image.fromarray(g.astype(np.uint8), "RGBA")


def panel(w=128, h=128, c=28, fill=PANEL + (235,), line=AMBER + (140,), lw=2, tick=True, tick_col=AMBER + (255,), tick_len=46, tick_w=6):
    im = canvas(w, h)
    d = ImageDraw.Draw(im)
    d.polygon(scaled(chamfer_poly(w, h, c)), fill=line)
    d.polygon(scaled(chamfer_poly(w, h, c, inset=lw)), fill=fill)
    if tick:
        # amber tick along the top-left cut and a bit of both edges
        t = tick_w
        d.polygon(scaled([(0, c), (c, 0), (tick_len, 0), (tick_len, t * 0.6), (c + t * 0.4, t * 0.6), (t * 0.6, c + t * 0.4), (t * 0.6, tick_len), (0, tick_len)]), fill=tick_col)
    return down(im, w, h)


def button(w=128, h=128, c=24, top=AMBER_HI + (255,), bottom=AMBER_LO + (255,), line=None, lw=3, highlight=True):
    im = canvas(w, h)
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).polygon(scaled(chamfer_poly(w, h, c)), fill=255)
    g = vgrad(w, h, top, bottom)
    im.paste(g, (0, 0), mask)
    d = ImageDraw.Draw(im)
    if line:
        ring = Image.new("L", im.size, 0)
        rd = ImageDraw.Draw(ring)
        rd.polygon(scaled(chamfer_poly(w, h, c)), fill=255)
        rd.polygon(scaled(chamfer_poly(w, h, c, inset=lw)), fill=0)
        im.paste(Image.new("RGBA", im.size, line), (0, 0), ring)
    if highlight:
        hl = Image.new("L", im.size, 0)
        hd = ImageDraw.Draw(hl)
        hd.polygon(scaled(chamfer_poly(w, h, c)), fill=255)
        hd.rectangle((0, 3 * SS, w * SS, h * SS), fill=0)
        im.paste(Image.new("RGBA", im.size, (255, 255, 255, 90)), (0, 0), hl)
    return down(im, w, h)


def outline(w=96, h=96, c=14, lw=6, fill=(16, 20, 29, 235)):
    """White chamfered ring on a dark fill. USS tints it (-unity-background-image-tint-color): the ring takes the tint,
    the dark fill stays dark. 21: dice-net cells and item slots (level / target colour), net target frame."""
    im = canvas(w, h)
    d = ImageDraw.Draw(im)
    d.polygon(scaled(chamfer_poly(w, h, c)), fill=(255, 255, 255, 255))
    d.polygon(scaled(chamfer_poly(w, h, c, inset=lw)), fill=fill)
    return down(im, w, h)


def pip(on):
    w, h = 44, 18
    im = canvas(w, h)
    d = ImageDraw.Draw(im)
    col = AMBER + (255,) if on else (255, 255, 255, 40)
    d.polygon(scaled([(8, 0), (w, 0), (w - 8, h), (0, h)]), fill=col)
    return down(im, w, h)


def nav_on():
    w, h = 16, 200
    a = np.zeros((h, w, 4), np.uint8)
    for y in range(h):
        t = y / (h - 1)
        a[y, :, :3] = AMBER
        a[y, :, 3] = int(255 if y < 6 else 60 * (1 - t) ** 1.5)
    return Image.fromarray(a, "RGBA")


def ring(size=512):
    S = size * 2
    yy, xx = np.mgrid[0:S, 0:S]
    r = np.hypot(xx - S / 2, yy - S / 2) / (S / 2)
    core = np.exp(-((r - 0.86) / 0.012) ** 2)
    glow = np.exp(-((r - 0.86) / 0.07) ** 2) * 0.55
    a = np.clip(core + glow, 0, 1)
    img = np.zeros((S, S, 4), np.uint8)
    img[..., 0], img[..., 1], img[..., 2] = AMBER
    img[..., 3] = (a * 255).astype(np.uint8)
    # ticks at 4 points
    im = Image.fromarray(img, "RGBA")
    d = ImageDraw.Draw(im)
    for k in range(4):
        ang = math.radians(45 + 90 * k)
        x0, y0 = S / 2 + math.cos(ang) * S * 0.40, S / 2 + math.sin(ang) * S * 0.40
        x1, y1 = S / 2 + math.cos(ang) * S * 0.47, S / 2 + math.sin(ang) * S * 0.47
        d.line((x0, y0, x1, y1), fill=AMBER + (255,), width=int(S * 0.012))
    return im.resize((size, size), Image.LANCZOS)


# ---------------------------------------------------------------- icons (white + dark outline, 128 px)
def icon(draw_fn, size=128):
    im = canvas(size, size)
    d = ImageDraw.Draw(im)
    s = size * SS / 64.0   # draw in a 64 unit box
    draw_fn(d, s)
    return down(im, size, size)


W = (255, 255, 255, 255)
OL = OUTLINE + (255,)


def P(pts, s):
    return [(x * s, y * s) for x, y in pts]


def stroke_poly(d, pts, s, ow=5):
    d.polygon(P(pts, s), fill=OL)
    # inner white: shrink towards centroid
    cx = sum(p[0] for p in pts) / len(pts)
    cy = sum(p[1] for p in pts) / len(pts)
    inner = []
    for x, y in pts:
        dx, dy = x - cx, y - cy
        L = math.hypot(dx, dy) or 1
        k = max(0.0, (L - ow * 0.62) / L)
        inner.append((cx + dx * k, cy + dy * k))
    d.polygon(P(inner, s), fill=W)


def ic_crystal(d, s):
    stroke_poly(d, [(32, 3), (57, 24), (32, 61), (7, 24)], s)
    d.line(P([(9, 24), (55, 24)], s), fill=OL, width=int(3 * s))
    d.line(P([(32, 6), (22, 24), (32, 58), (42, 24), (32, 6)], s), fill=OL, width=int(2.5 * s))


def ic_nut(d, s):
    pts = [(32 + 27 * math.cos(math.radians(a)), 32 + 27 * math.sin(math.radians(a))) for a in range(-90, 270, 60)]
    stroke_poly(d, pts, s)
    d.ellipse(P([(21, 21), (43, 43)], s), fill=OL)


def ic_star(d, s):
    pts = []
    for k in range(10):
        r = 29 if k % 2 == 0 else 13
        a = math.radians(-90 + k * 36)
        pts.append((32 + r * math.cos(a), 33 + r * math.sin(a)))
    stroke_poly(d, pts, s, ow=6)


def ic_lock(d, s):
    d.rounded_rectangle(P([(9, 26), (55, 60)], s), radius=6 * s, fill=OL)
    d.rounded_rectangle(P([(13.5, 30.5), (50.5, 55.5)], s), radius=4 * s, fill=W)
    d.arc(P([(17, 6), (47, 40)], s), 180, 360, fill=OL, width=int(11 * s))
    d.arc(P([(19.5, 8.5), (44.5, 37.5)], s), 180, 360, fill=W, width=int(5 * s))
    d.rectangle(P([(17, 22), (22.5, 28)], s), fill=OL)
    d.rectangle(P([(41.5, 22), (47, 28)], s), fill=OL)
    d.rectangle(P([(19.5, 22), (24, 30)], s), fill=W)
    d.rectangle(P([(40, 22), (44.5, 30)], s), fill=W)
    d.rectangle(P([(29, 37), (35, 48)], s), fill=OL)


def ic_crown(d, s):
    stroke_poly(d, [(6, 50), (6, 18), (20, 32), (32, 10), (44, 32), (58, 18), (58, 50)], s)


def ic_flag(d, s):
    d.rectangle(P([(10, 4), (19, 62)], s), fill=OL)
    d.rectangle(P([(12.5, 6.5), (16.5, 59.5)], s), fill=W)
    stroke_poly(d, [(18, 7), (58, 18), (18, 32)], s)


def ic_pause(d, s):
    for x in (12, 36):
        d.rectangle(P([(x, 8), (x + 16, 56)], s), fill=OL)
        d.rectangle(P([(x + 3, 11), (x + 13, 53)], s), fill=W)


def ic_core(d, s):
    pts = [(32 + 28 * math.cos(math.radians(a)), 32 + 28 * math.sin(math.radians(a))) for a in range(-90, 270, 60)]
    stroke_poly(d, pts, s)
    d.ellipse(P([(21, 21), (43, 43)], s), fill=OL)
    d.ellipse(P([(25, 25), (39, 39)], s), fill=W)


def ic_reactor(d, s):
    # the Probability Engine's core: round housing, four clamps, glowing centre (not a hexagon, so it never reads as scrap)
    for a in (45, 135, 225, 315):
        r = math.radians(a)
        cx, cy = 32 + 24 * math.cos(r), 32 + 24 * math.sin(r)
        d.rectangle(P([(cx - 7, cy - 7), (cx + 7, cy + 7)], s), fill=OL)
        d.rectangle(P([(cx - 4, cy - 4), (cx + 4, cy + 4)], s), fill=W)
    d.ellipse(P([(7, 7), (57, 57)], s), fill=OL)
    d.ellipse(P([(11, 11), (53, 53)], s), fill=W)
    d.ellipse(P([(19, 19), (45, 45)], s), fill=OL)
    d.ellipse(P([(23, 23), (41, 41)], s), fill=W)


def ic_planet(d, s):
    d.ellipse(P([(12, 12), (52, 52)], s), fill=OL)
    d.ellipse(P([(15.5, 15.5), (48.5, 48.5)], s), fill=W)
    # ring
    d.ellipse(P([(1, 24), (63, 40)], s), outline=OL, width=int(7 * s))
    d.ellipse(P([(3, 26), (61, 38)], s), outline=W, width=int(3 * s))
    d.ellipse(P([(17, 17), (47, 32)], s), fill=W)


def ic_return(d, s):
    d.arc(P([(10, 10), (54, 54)], s), 20, 300, fill=OL, width=int(13 * s))
    d.arc(P([(13, 13), (51, 51)], s), 22, 298, fill=W, width=int(6 * s))
    stroke_poly(d, [(40, 2), (60, 10), (46, 26)], s)


def ic_wrench(d, s):
    d.line(P([(12, 52), (38, 26)], s), fill=OL, width=int(16 * s))
    d.line(P([(14, 50), (36, 28)], s), fill=W, width=int(8 * s))
    d.ellipse(P([(30, 6), (58, 34)], s), fill=OL)
    d.ellipse(P([(34, 10), (54, 30)], s), fill=W)
    d.polygon(P([(44, 4), (52, 12), (46, 18), (38, 10)], s), fill=OL)


def ic_burst(d, s):
    pts = []
    for k in range(16):
        r = 29 if k % 2 == 0 else 14
        a = math.radians(-90 + k * 22.5)
        pts.append((32 + r * math.cos(a), 32 + r * math.sin(a)))
    stroke_poly(d, pts, s, ow=6)


def ic_shield(d, s):
    pts = [(32, 4), (56, 13)] + [(56 - 3 * t, 13 + 26 * t) for t in (0.4, 0.8)] + [(32, 61)] + [(8 + 3 * t, 13 + 26 * t) for t in (0.8, 0.4)] + [(8, 13)]
    stroke_poly(d, pts, s)


def ic_die(d, s):
    d.rounded_rectangle(P([(6, 6), (58, 58)], s), radius=10 * s, fill=OL)
    d.rounded_rectangle(P([(10.5, 10.5), (53.5, 53.5)], s), radius=7 * s, fill=W)
    for x, y in ((21, 21), (32, 32), (43, 43)):
        d.ellipse(P([(x - 5, y - 5), (x + 5, y + 5)], s), fill=OL)


def ic_die_plus(d, s):
    ic_die(d, s)
    d.ellipse(P([(36, 36), (64, 64)], s), fill=OL)
    d.ellipse(P([(39.5, 39.5), (60.5, 60.5)], s), fill=W)
    d.line(P([(50, 43), (50, 57)], s), fill=OL, width=int(4 * s))
    d.line(P([(43, 50), (57, 50)], s), fill=OL, width=int(4 * s))


def ic_card(d, s):
    d.rounded_rectangle(P([(12, 4), (52, 60)], s), radius=7 * s, fill=OL)
    d.rounded_rectangle(P([(16.5, 8.5), (47.5, 55.5)], s), radius=4 * s, fill=W)
    d.line(P([(32, 20), (32, 44)], s), fill=OL, width=int(6 * s))
    d.line(P([(20, 32), (44, 32)], s), fill=OL, width=int(6 * s))


def ic_target(d, s):
    d.ellipse(P([(5, 5), (59, 59)], s), fill=OL)
    d.ellipse(P([(10, 10), (54, 54)], s), fill=W)
    d.ellipse(P([(16, 16), (48, 48)], s), fill=OL)
    d.ellipse(P([(21, 21), (43, 43)], s), fill=W)
    d.ellipse(P([(26, 26), (38, 38)], s), fill=OL)


def ic_gem_plus(d, s):
    stroke_poly(d, [(26, 4), (48, 22), (26, 56), (4, 22)], s)
    d.ellipse(P([(36, 36), (64, 64)], s), fill=OL)
    d.ellipse(P([(39.5, 39.5), (60.5, 60.5)], s), fill=W)
    d.line(P([(50, 43), (50, 57)], s), fill=OL, width=int(4 * s))
    d.line(P([(43, 50), (57, 50)], s), fill=OL, width=int(4 * s))


def ic_market(d, s):
    # supply crate
    d.rectangle(P([(6, 16), (58, 58)], s), fill=OL)
    d.rectangle(P([(10.5, 20.5), (53.5, 53.5)], s), fill=W)
    d.rectangle(P([(4, 10), (60, 22)], s), fill=OL)
    d.rectangle(P([(8, 13), (56, 19)], s), fill=W)
    d.rectangle(P([(28, 20), (36, 40)], s), fill=OL)


def ic_gear(d, s):
    # 33: Ayarlar: 8 dişli çark, ortası delik
    pts = []
    teeth = 8
    for k in range(teeth * 4):
        a = math.radians(-90 + k * 360.0 / (teeth * 4) - 360.0 / (teeth * 8))
        r = 29 if (k % 4) in (1, 2) else 21.5
        pts.append((32 + r * math.cos(a), 32 + r * math.sin(a)))
    d.polygon(P(pts, s), fill=OL)
    inner = []
    for k in range(teeth * 4):
        a = math.radians(-90 + k * 360.0 / (teeth * 4) - 360.0 / (teeth * 8))
        r = 25.5 if (k % 4) in (1, 2) else 18
        inner.append((32 + r * math.cos(a), 32 + r * math.sin(a)))
    d.polygon(P(inner, s), fill=W)
    d.ellipse(P([(21.5, 21.5), (42.5, 42.5)], s), fill=OL)
    d.ellipse(P([(25.5, 25.5), (38.5, 38.5)], s), fill=(0, 0, 0, 0))


ICONS = {
    "Hud/T_Icon_Crystal": ic_crystal, "Hud/T_Icon_Coin": ic_nut, "Hud/T_Icon_Star": ic_star, "Hud/T_Icon_Lock": ic_lock,
    "Hud/T_Icon_Crown": ic_crown, "Hud/T_Icon_Flag": ic_flag, "Hud/T_Icon_Pause": ic_pause, "Hud/T_Icon_Castle": ic_reactor,
    "Hud/T_Icon_Planet": ic_planet, "Hud/T_Icon_Market": ic_market, "Hud/T_Icon_Settings": ic_gear,
    "Upgrades/T_Up_CastleHp": ic_reactor, "Upgrades/T_Up_WaveRepair": ic_wrench, "Upgrades/T_Up_StartShield": ic_shield,
    "Upgrades/T_Up_QuickReturn": ic_return, "Upgrades/T_Up_HeavyImpact": ic_burst, "Upgrades/T_Up_ThirdDie": ic_die_plus,
    "Upgrades/T_Up_FourthDie": ic_die_plus, "Upgrades/T_Up_SteadyHand": ic_target, "Upgrades/T_Up_GoldRush": ic_nut,
    "Upgrades/T_Up_HeadStart": ic_flag, "Upgrades/T_Up_FreeCard": ic_card, "Upgrades/T_Up_FourthCard": ic_card,
    "Upgrades/T_Up_CrystalFinder": ic_gem_plus, "Upgrades/T_Up_Repair": ic_wrench, "Upgrades/T_Up_Power": ic_burst,
}

SPRITES = {
    "Sprites/T_UI_Panel": lambda: panel(),
    "Sprites/T_UI_PanelSel": lambda: panel(line=AMBER + (255,), lw=3),
    "Sprites/T_UI_PanelDim": lambda: panel(line=(255, 255, 255, 30), tick=False),
    # 21: "done" (placed draft card, maxed upgrade, bought supply): Hull 13 line, apart from the amber selection
    "Sprites/T_UI_PanelOk": lambda: panel(line=(221, 223, 225, 255), lw=3, tick_col=(221, 223, 225, 255)),
    "Sprites/T_UI_PanelSolid": lambda: panel(fill=(16, 20, 29, 252)),
    "Sprites/T_UI_BtnPrimary": lambda: button(),
    "Sprites/T_UI_BtnPrimaryDown": lambda: button(top=(214, 128, 14, 255), bottom=(186, 104, 6, 255), highlight=False),
    "Sprites/T_UI_BtnGhost": lambda: button(top=AMBER + (22,), bottom=AMBER + (22,), line=AMBER + (150,), highlight=False),
    "Sprites/T_UI_BtnGhostDown": lambda: button(top=AMBER + (60,), bottom=AMBER + (60,), line=AMBER + (220,), highlight=False),
    "Sprites/T_UI_BtnOff": lambda: button(top=(42, 47, 58, 255), bottom=(36, 40, 50, 255), highlight=False),
    "Sprites/T_UI_BtnDanger": lambda: button(top=(178, 98, 255, 255), bottom=(132, 60, 214, 255)),
    "Sprites/T_UI_Chip": lambda: panel(w=96, h=96, c=18, tick=False),
    "Sprites/T_UI_Tile": lambda: button(w=96, h=96, c=14, top=(236, 150, 20, 255), bottom=(184, 106, 5, 255)),
    # 21: POWER supply tile, palette Copper 9 -> 6 (was TileGreen for REPAIR; repair now uses the amber T_UI_Tile)
    "Sprites/T_UI_TileCopper": lambda: button(w=96, h=96, c=14, top=(198, 113, 65, 255), bottom=(147, 76, 44, 255)),
    "Sprites/T_UI_TileOff": lambda: button(w=96, h=96, c=14, top=(70, 76, 90, 255), bottom=(52, 57, 69, 255), highlight=False),
    "Sprites/T_UI_Outline": lambda: outline(),
    "Sprites/T_UI_PipOn": lambda: pip(True),
    "Sprites/T_UI_PipOff": lambda: pip(False),
    "Sprites/T_UI_NavOn": nav_on,
    "Sprites/T_UI_Ring": ring,
}


# ---------------------------------------------------------------- menu background + planet pictures (placeholders, 21; beş gezegen 29'da ui_planets.py'ye geçti)
def space_bg(W=1080, H=1920, seed=7):
    from PIL import ImageFilter
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:H, 0:W]
    bg = np.zeros((H, W, 3), float)
    bg[:] = (8, 10, 18)

    def blob(cx, cy, r, col, a):
        d = np.hypot(xx - cx, yy - cy) / r
        m = np.exp(-d * d) * a
        for i in range(3):
            bg[..., i] += m * col[i]
    blob(820, 420, 520, (70, 30, 110), 0.55)
    blob(200, 1300, 600, (20, 60, 80), 0.45)
    blob(600, 1800, 500, (60, 25, 90), 0.35)
    noise = rng.normal(0, 1, (H // 8, W // 8))
    n = Image.fromarray(((noise - noise.min()) / np.ptp(noise) * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC).filter(ImageFilter.GaussianBlur(30))
    bg *= (0.75 + 0.5 * (np.asarray(n, float) / 255)[..., None])
    img = Image.fromarray(np.clip(bg, 0, 255).astype(np.uint8))
    px = img.load()
    for _ in range(900):
        x, y = rng.integers(0, W), rng.integers(0, H)
        b = int(rng.uniform(90, 255))
        c = (b, b, min(255, b + 20)) if rng.random() < 0.8 else (255, int(b * 0.85), int(b * 0.6))
        px[x, y] = c
    return img


def planet(c1, c2, kind, seed, size=420):
    r = np.random.default_rng(seed)
    S = size * 2
    yy, xx = np.mgrid[0:S, 0:S]
    R = S * 0.46
    dx, dy = (xx - S / 2) / R, (yy - S / 2) / R
    d = np.sqrt(dx * dx + dy * dy)
    inside = d <= 1
    z = np.sqrt(np.clip(1 - d * d, 0, 1))
    L = np.array([-0.55, -0.6, 0.58]); L /= np.linalg.norm(L)
    shade = 0.18 + 0.82 * np.clip(dx * L[0] + dy * L[1] + z * L[2], 0, 1)

    def nz(n):
        a = r.normal(0, 1, (n, n))
        return np.asarray(Image.fromarray(((a - a.min()) / np.ptp(a) * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC), float) / 255
    t, t2 = nz(16), nz(64)
    glow = None
    if kind == "bands":
        v = 0.5 + 0.5 * np.sin((dy * 7 + t * 1.6) * np.pi)
    elif kind == "crater":
        v = 0.6 * t + 0.4 * t2
        for _ in range(14):
            px_, py_ = r.uniform(-0.8, 0.8, 2); rr = r.uniform(0.06, 0.18)
            dd = np.hypot(dx - px_, dy - py_) / rr
            v += 0.25 * np.exp(-((dd - 1) ** 2) * 30)
            v -= 0.18 * (dd < 0.9)
    elif kind == "lava":
        t = nz(10); v = nz(40)
        glow = np.exp(-((t - 0.5) / 0.025) ** 2)
    else:
        v = 0.55 * t + 0.45 * t2
    v = np.clip(v, 0, 1)
    col = np.array(c1)[None, None, :] * (1 - v[..., None]) + np.array(c2)[None, None, :] * v[..., None]
    if glow is not None:
        col = col * (1 - glow[..., None]) + np.array([255, 120, 20]) * glow[..., None]
        shade = np.maximum(shade, glow * 0.95)
    out = col * shade[..., None]
    rim = np.clip((d - 0.82) / 0.18, 0, 1) * inside
    out = out * (1 - 0.35 * rim[..., None]) + (np.array(c2) * 0.6 + 60) * 0.35 * rim[..., None]
    a = np.clip((1 - d) * R * 0.5, 0, 1) * 255
    return Image.fromarray(np.dstack([np.clip(out, 0, 255), a]).astype(np.uint8), "RGBA").resize((size, size), Image.LANCZOS)


# 29: haritadaki beş gezegen artık Blender'da üretiliyor (ui_planets.py); burada yalnız henüz kullanılmayan Swarm World
# kaldı (bu betik çalışınca yeni görselleri ezmesin). Eski değerler: HomeMoon ((70, 72, 80), (150, 150, 158), "crater", 1),
# FrostMoon ((60, 110, 150), (200, 235, 250), "noise", 2), VolcanicWorld ((34, 24, 26), (70, 40, 34), "lava", 3),
# CrystalRock ((60, 30, 90), (170, 110, 230), "noise", 4), StormGiant ((20, 80, 90), (210, 170, 90), "bands", 5).
PLANETS = {
    "T_Planet_SwarmWorld": ((50, 20, 50), (150, 60, 120), "noise", 6),
}


if __name__ == "__main__":
    root = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Project", "UI")
    for name, fn in SPRITES.items():
        p = os.path.join(root, name + ".png")
        os.makedirs(os.path.dirname(p), exist_ok=True)
        fn().save(p, optimize=True)
        print(name)
    for name, fn in ICONS.items():
        p = os.path.join(root, "Icons", name + ".png")
        os.makedirs(os.path.dirname(p), exist_ok=True)
        icon(fn).save(p, optimize=True)
        print(name)
    space_bg().save(os.path.join(root, "Sprites", "T_UI_SpaceBg.png"), optimize=True)
    os.makedirs(os.path.join(root, "Planets"), exist_ok=True)
    for name, args in PLANETS.items():
        planet(*args).save(os.path.join(root, "Planets", name + ".png"), optimize=True)
        print(name)
