"""Face icons / die face textures (20). Glyphs are white shapes with a dark outline (256x256 SVG viewBox, rendered with
cairosvg); each face is a panel like the amber-core die face: amber seam, dark border (face colour x 0.62), coloured
panel, glyph at 70 %. The same texture is the UI icon (cards, shop, throw guide) and the die face (the die panel maps
UV 0.06..0.94, so the amber seam there comes from the model's core, not from the texture).
Colours = palette v1 (20: min Lab dE 29.1, red-green CVD min 14.2). FaceConfig.color uses the same values.
25: Glacier added (glyph: faceted ice block on a patch; colour (0.15, 0.60, 0.90), min dE 33.8).
25: Eruption added (glyph: volcano cone with lava blobs; colour (0.95, 0.45, 0.08), min dE 32.6).
25: Levitate added (glyph: a cube floating above its shadow, two up arrows; colour (0.40, 0.95, 0.80), min dE 32.5).
25: Gale added (glyph: the wind sign, three gusts with curled ends; colour (0.58, 0.47, 0.18) storm bronze, min dE 47:
    the palette has no free pale / blue / white hue left (pale blues 18-25 from Cryo Nova / Glacier / Salvage), violet is the
    swarm's colour).
34: Fusion Bomb no longer red (it read as Plasma Blast's twin: both red panels, both red blasts): graphite panel inside a
    yellow / black hazard-stripe frame, glyph = a round bomb with a lit fuse and a radiation trefoil; colour hazard yellow
    (0.98, 0.77, 0.07), min dE 29.0 (amber seam) / 32.8 (Chain Lightning); the frame is a pattern no other face uses.
Needs Python with cairosvg + Pillow (not Blender):  python tex_face_icons.py [output folder] [asset names, e.g. BombFuse]"""
import math, io, json, os, sys
from PIL import ImageDraw
import cairosvg
from PIL import Image

W = "#ffffff"; O = "#141922"; OW = 14   # outline extra width (total)

def svg(body):
    return '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" width="256" height="256">%s</svg>' % body

def twice(shape_fn):
    """shape_fn(color, extra) -> svg; outline pass then white pass."""
    return shape_fn(O, OW) + shape_fn(W, 0)

def poly(pts):
    return " ".join("%.1f,%.1f" % p for p in pts)

def plasma(c, e):
    s = '<circle cx="128" cy="128" r="%.1f" fill="%s" stroke="%s" stroke-width="%d"/>' % (44, c, c, e)
    for k in range(8):
        a = math.radians(k * 45 + 22.5)
        da = math.radians(10)
        tip = (128 + 112 * math.cos(a), 128 + 112 * math.sin(a))
        b1 = (128 + 56 * math.cos(a - da), 128 + 56 * math.sin(a - da))
        b2 = (128 + 56 * math.cos(a + da), 128 + 56 * math.sin(a + da))
        s += '<polygon points="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (poly([b1, tip, b2]), c, c, e + 6)
    return s

def fusion(c, e):
    s = ""
    for r in (0, 60, 120):
        s += '<ellipse cx="128" cy="128" rx="98" ry="36" transform="rotate(%d 128 128)" fill="none" stroke="%s" stroke-width="%d"/>' % (r, c, 16 + e)
    s += '<circle cx="128" cy="128" r="%d" fill="%s"/>' % (22 + e // 2, c)
    return s

def bomb(c, e):
    """34: Fusion Bomb: a round bomb (body, collar, curled fuse, four-point spark), a dark radiation trefoil on the body.
    (The atom glyph above was Fusion Bomb's until 34.)"""
    s = '<circle cx="118" cy="146" r="%d" fill="%s" stroke="%s" stroke-width="%d"/>' % (82, c, c, e)
    s += '<rect x="%d" y="%d" width="%d" height="%d" rx="6" transform="rotate(40 176 82)" fill="%s" stroke="%s" stroke-width="%d"/>' % (
        150, 64, 52, 36, c, c, e)
    s += '<path d="M 186 66 C 196 40 214 34 226 44" fill="none" stroke="%s" stroke-width="%d" stroke-linecap="round"/>' % (c, 12 + e)
    pts = []
    for k in range(8):
        a = math.radians(k * 45 - 90)
        r = 26 if k % 2 == 0 else 9
        pts.append((228 + r * math.cos(a), 34 + r * math.sin(a)))
    s += '<polygon points="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (poly(pts), c, c, e + 2)
    if c == W:
        cx, cy = 118, 146
        s += '<circle cx="%d" cy="%d" r="11" fill="%s"/>' % (cx, cy, O)
        for k in range(3):
            a0 = math.radians(k * 120 - 120); a1 = math.radians(k * 120 - 60)
            r0, r1 = 18, 52
            d = "M %.1f %.1f L %.1f %.1f A %d %d 0 0 1 %.1f %.1f L %.1f %.1f A %d %d 0 0 0 %.1f %.1f Z" % (
                cx + r0 * math.cos(a0), cy + r0 * math.sin(a0), cx + r1 * math.cos(a0), cy + r1 * math.sin(a0), r1, r1,
                cx + r1 * math.cos(a1), cy + r1 * math.sin(a1), cx + r0 * math.cos(a1), cy + r0 * math.sin(a1), r0, r0,
                cx + r0 * math.cos(a0), cy + r0 * math.sin(a0))
            s += '<path d="%s" fill="%s"/>' % (d, O)
    return s

def vortex(c, e):
    pts = []
    for i in range(0, 361):
        t = i / 360.0 * 2.6 * math.pi
        r = 10 + 32 * t / math.pi
        pts.append((128 + r * math.cos(t - 1.2), 128 + r * math.sin(t - 1.2)))
    return '<polyline points="%s" fill="none" stroke="%s" stroke-width="%d" stroke-linecap="round" stroke-linejoin="round"/>' % (poly(pts), c, 24 + e)

def overcharge(c, e):
    s = ""
    for y in (0, 62):
        s += '<polyline points="%s" fill="none" stroke="%s" stroke-width="%d" stroke-linecap="round" stroke-linejoin="round"/>' % (
            poly([(54, 136 + y), (128, 70 + y), (202, 136 + y)]), c, 32 + e)
    return s

def shockwave(c, e):
    """Pushes enemies back: a core with four arrows pointing out (diagonals; Plasma's spikes are eight solid rays)."""
    s = '<circle cx="128" cy="128" r="%d" fill="%s"/>' % (24 + e // 2, c)
    for k in range(4):
        a = math.radians(45 + k * 90)
        ux, uy = math.cos(a), math.sin(a)
        px, py = -uy, ux
        p0 = (128 + 44 * ux, 128 + 44 * uy); p1 = (128 + 84 * ux, 128 + 84 * uy)
        s += '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%d" stroke-linecap="round"/>' % (p0[0], p0[1], p1[0], p1[1], c, 20 + e)
        tip = (128 + 118 * ux, 128 + 118 * uy)
        w1 = (128 + 80 * ux + 30 * px, 128 + 80 * uy + 30 * py); w2 = (128 + 80 * ux - 30 * px, 128 + 80 * uy - 30 * py)
        s += '<polygon points="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (poly([w1, tip, w2]), c, c, e + 4)
    return s

def cryo(c, e):
    s = ""
    for k in range(6):
        a = math.radians(k * 60 - 90)
        tip = (128 + 104 * math.cos(a), 128 + 104 * math.sin(a))
        s += '<line x1="128" y1="128" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%d" stroke-linecap="round"/>' % (tip[0], tip[1], c, 20 + e)
        m = (128 + 66 * math.cos(a), 128 + 66 * math.sin(a))
        for d in (-1, 1):
            b = a + d * math.radians(50)
            q = (m[0] + 34 * math.cos(b), m[1] + 34 * math.sin(b))
            s += '<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%d" stroke-linecap="round"/>' % (m[0], m[1], q[0], q[1], c, 16 + e)
    s += '<polygon points="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (
        poly([(128 + 30 * math.cos(math.radians(k * 60)), 128 + 30 * math.sin(math.radians(k * 60))) for k in range(6)]), c, c, e)
    return s

def chain(c, e):
    p = [(156, 18), (66, 142), (120, 142), (92, 238), (196, 104), (140, 104), (178, 18)]
    return '<polygon points="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (poly(p), c, c, e + 4)

def drop(x, y, s_):
    return ('M %.1f %.1f C %.1f %.1f %.1f %.1f %.1f %.1f A %.1f %.1f 0 1 1 %.1f %.1f C %.1f %.1f %.1f %.1f %.1f %.1f Z' %
            (x, y - 30 * s_, x + 10 * s_, y - 14 * s_, x + 17 * s_, y - 4 * s_, x + 17 * s_, y + 6 * s_, 17 * s_, 17 * s_,
             x - 17 * s_, y + 6 * s_, x - 17 * s_, y - 4 * s_, x - 10 * s_, y - 14 * s_, x, y - 30 * s_))

def acid(c, e):
    s = ""
    for cx, cy, r in ((84, 118, 40), (130, 94, 52), (176, 120, 38)):
        s += '<circle cx="%d" cy="%d" r="%d" fill="%s" stroke="%s" stroke-width="%d"/>' % (cx, cy, r, c, c, e)
    s += '<rect x="%d" y="%d" width="%d" height="%d" rx="%d" fill="%s" stroke="%s" stroke-width="%d"/>' % (46, 112, 168, 50, 25, c, c, e)
    for x, y, k in ((96, 206, 1.0), (152, 222, 0.85)):
        s += '<path d="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (drop(x, y, k), c, c, e)
    return s

def shield(c, e):
    d = "M128 26 L212 58 L212 124 C212 178 176 214 128 234 C80 214 44 178 44 124 L44 58 Z"
    s = '<path d="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (d, c, c, e)
    if c == W:
        s += '<polyline points="%s" fill="none" stroke="%s" stroke-width="20" stroke-linecap="round" stroke-linejoin="round"/>' % (
            poly([(88, 112), (128, 152), (168, 112)]), O)
    return s

def turret(c, e):
    """Gun turret: wide base, round head, a thick barrel with a muzzle brake pointing up-right."""
    s = '<line x1="128" y1="150" x2="206" y2="72" stroke="%s" stroke-width="%d" stroke-linecap="butt"/>' % (c, 30 + e)
    s += '<rect x="%d" y="%d" width="%d" height="%d" rx="4" transform="rotate(-45 212 66)" fill="%s" stroke="%s" stroke-width="%d"/>' % (190, 48, 44, 36, c, c, e)
    s += '<polygon points="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (
        poly([(36, 232), (220, 232), (194, 194), (62, 194)]), c, c, e)
    s += '<circle cx="118" cy="160" r="%d" fill="%s"/>' % (50 + e // 2, c)
    if c == W:
        s += '<circle cx="118" cy="160" r="16" fill="%s"/>' % O
    return s

def twin(c, e):
    s = '<rect x="104" y="30" width="112" height="112" rx="22" transform="rotate(14 160 86)" fill="%s" stroke="%s" stroke-width="%d"/>' % (c, c, e)
    s += '<rect x="38" y="104" width="122" height="122" rx="24" transform="rotate(-8 99 165)" fill="%s" stroke="%s" stroke-width="%d"/>' % (c, c, e + (10 if c == W else 0))
    if c == W:
        for x, y in ((72, 136), (99, 165), (126, 194)):
            s += '<circle cx="%d" cy="%d" r="12" fill="%s"/>' % (x, y, O)
        for x, y in ((140, 66), (180, 106)):
            s += '<circle cx="%d" cy="%d" r="11" fill="%s"/>' % (x, y, O)
    return s

def salvage(c, e):
    pts = [(128 + 96 * math.cos(math.radians(k * 60 + 30)), 128 + 96 * math.sin(math.radians(k * 60 + 30))) for k in range(6)]
    s = '<polygon points="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (poly(pts), c, c, e + 6)
    if c == W:
        s += '<circle cx="128" cy="128" r="40" fill="%s"/>' % O
    return s

def glacier(c, e):
    """25: Glacier: a faceted ice block (three peaks) standing on a flat ice patch (the patch it leaves)."""
    pk = [(40, 178), (78, 92), (104, 116), (140, 38), (178, 106), (198, 86), (222, 178)]
    s = '<polygon points="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (poly(pk), c, c, e + 6)
    s += '<rect x="%d" y="%d" width="%d" height="%d" rx="%d" fill="%s" stroke="%s" stroke-width="%d"/>' % (
        22, 190, 212, 34, 17, c, c, e)
    if c == W:
        for a_, b_ in (((140, 38), (124, 178)), ((78, 92), (92, 178)), ((198, 86), (184, 178)), ((140, 38), (160, 128))):
            s += '<line x1="%d" y1="%d" x2="%d" y2="%d" stroke="%s" stroke-width="9" stroke-linecap="round"/>' % (
                a_[0], a_[1], b_[0], b_[1], O)
    return s

def eruption(c, e):
    """25: Eruption: a volcano cone with a notched crater and three lava blobs thrown up (the vent it opens)."""
    cone = [(22, 234), (92, 132), (110, 132), (118, 146), (138, 146), (146, 132), (164, 132), (234, 234)]
    s = '<polygon points="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (poly(cone), c, c, e + 6)
    for cx, cy, r in ((128, 100, 20), (84, 70, 15), (174, 64, 17), (126, 40, 12)):
        s += '<circle cx="%d" cy="%d" r="%d" fill="%s" stroke="%s" stroke-width="%d"/>' % (cx, cy, r, c, c, e)
    if c == W:
        s += '<polyline points="%s" fill="none" stroke="%s" stroke-width="10" stroke-linecap="round" stroke-linejoin="round"/>' % (
            poly([(128, 152), (114, 184), (134, 208), (124, 230)]), O)
    return s

def levitate(c, e):
    """25: Levitate: a cube (a die, or a block of the swarm) floating above its shadow, two arrows pushing it up."""
    hexa = [(128, 30), (182, 60), (182, 118), (128, 148), (74, 118), (74, 60)]
    s = '<polygon points="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (poly(hexa), c, c, e + 6)
    s += '<ellipse cx="128" cy="226" rx="%d" ry="%d" fill="%s" stroke="%s" stroke-width="%d"/>' % (66, 13, c, c, e)
    for x in (98, 158):
        s += '<line x1="%d" y1="208" x2="%d" y2="176" stroke="%s" stroke-width="%d" stroke-linecap="round"/>' % (x, x, c, 14 + e)
        s += '<polygon points="%s" fill="%s" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (
            poly([(x - 17, 180), (x, 158), (x + 17, 180)]), c, c, e + 4)
    if c == W:
        for (x2, y2) in ((74, 60), (182, 60), (128, 148)):
            s += '<line x1="128" y1="89" x2="%d" y2="%d" stroke="%s" stroke-width="9" stroke-linecap="round"/>' % (x2, y2, O)
    return s

def gale(c, e):
    """25: Gale: the wind sign: three gusts, the top one curling up at its end, the bottom one curling down."""
    def curl(x0, x1, y, r, up):
        pts = [(x0, y), (x1, y)]
        cy = y - r if up else y + r
        for k in range(0, 271, 15):
            t = math.radians(k)
            pts.append((x1 + r * math.sin(t), cy + (r * math.cos(t) if up else -r * math.cos(t))))
        return pts
    s = ""
    for pts in (curl(34, 150, 96, 30, True), [(26, 136), (226, 136)], curl(52, 166, 176, 28, False)):
        s += '<polyline points="%s" fill="none" stroke="%s" stroke-width="%d" stroke-linecap="round" stroke-linejoin="round"/>' % (
            poly(pts), c, 22 + e)
    return s

ICONS = {"PlasmaBlast": plasma, "FusionBomb": bomb, "Vortex": vortex, "Overcharge": overcharge, "Shockwave": shockwave,
         "CryoNova": cryo, "ChainLightning": chain, "AcidCloud": acid, "Shield": shield, "Turret": turret, "Twin": twin,
         "Salvage": salvage, "Glacier": glacier, "Eruption": eruption,
         "Levitate": levitate, "Gale": gale}

def render(name, size=256):
    data = cairosvg.svg2png(bytestring=svg(twice(ICONS[name])).encode(), output_width=size, output_height=size)
    return Image.open(io.BytesIO(data)).convert("RGBA")

if __name__ == "__main__":
    for n in ICONS:
        render(n).save("glyph_%s.png" % n)
    print("ok", len(ICONS))


# ---- panels (20) ----
PALETTE_V1 = {  # sRGB 0..1, asset name -> (display name, colour)
    "Fireball": ("PlasmaBlast", (0.910, 0.062, 0.042)), "BombFuse": ("FusionBomb", (0.980, 0.769, 0.071)),   # 34: was (0.693, 0.081, 0.155) crimson
    "Vortex": ("Vortex", (0.778, 0.178, 0.606)), "Blessing": ("Overcharge", (0.971, 0.352, 0.579)),
    "Shockwave": ("Shockwave", (0.098, 0.272, 0.797)), "FrostNova": ("CryoNova", (0.140, 0.798, 0.934)),
    "ChainLightning": ("ChainLightning", (0.975, 0.936, 0.489)), "PoisonCloud": ("AcidCloud", (0.542, 0.868, 0.132)),
    "Shield": ("Shield", (0.132, 0.642, 0.391)), "Turret": ("Turret", (0.119, 0.512, 0.450)),
    "Twin": ("Twin", (0.510, 0.481, 0.894)), "Gold": ("Salvage", (0.671, 0.722, 0.754)),
    "Blank": ("Blank", (0.275, 0.318, 0.388)),
    # 25: Glacier (Frost Moon). Min Lab dE to the others 33.8 (Twin); palette v1's minimum stays 29.1
    "Glacier": ("Glacier", (0.150, 0.600, 0.900)),
    # 25: Eruption (Volcanic World). Min Lab dE 32.6 (Plasma Blast); in a deutan / protan simulation 12.8 / 24.3, above the
    # palette's own minimum (3.7 / 11.9)
    "Eruption": ("Eruption", (0.950, 0.450, 0.080)),
    # 25: Levitate (Crystal Rock). Min Lab dE 32.5 (Shield); deutan / protan 14.9 / 24.5
    "Levitate": ("Levitate", (0.400, 0.950, 0.800)),
    # 25: Gale (Storm Giant). Min Lab dE 47.4 (Chain Lightning); a pale / blue "wind" colour would be < 26 from Cryo Nova,
    # Glacier or Salvage, violet is the swarm's colour: storm bronze
    "Gale": ("Gale", (0.580, 0.470, 0.180)),
}
AMBER = (232, 139, 4)


# 34: faces drawn as a hazard panel (graphite inside a yellow / black striped frame) instead of a coloured panel
HAZARD = {"FusionBomb"}
HAZ_Y = (250, 196, 18); HAZ_K = (28, 28, 32); HAZ_INNER = (43, 43, 48)


def panel_hazard(name, size=256, frame=0.16, stripe=0.085):
    S = size * 4
    im = Image.new("RGBA", (S, S), AMBER + (255,))
    m = int(S * 0.05)
    st = Image.new("RGBA", (S, S), HAZ_K + (255,))
    d = ImageDraw.Draw(st)
    w = int(S * stripe)
    for k in range(-S, 2 * S, 2 * w):
        d.polygon([(k, 0), (k + w, 0), (k + w - S, S), (k - S, S)], fill=HAZ_Y + (255,))
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle((m, m, S - m, S - m), radius=int(S * 0.10), fill=255)
    im.paste(st, (0, 0), mask)
    b = int(S * frame); k_ = int(S * 0.012)
    dd = ImageDraw.Draw(im)
    dd.rounded_rectangle((b - k_, b - k_, S - b + k_, S - b + k_), radius=int(S * 0.075), fill=HAZ_K + (255,))
    dd.rounded_rectangle((b, b, S - b, S - b), radius=int(S * 0.065), fill=HAZ_INNER + (255,))
    g = render(name, int(S * 0.70))
    im.alpha_composite(g, ((S - g.width) // 2, (S - g.height) // 2))
    return im.resize((size, size), Image.LANCZOS).convert("RGB")


def panel(name, rgb, size=256):
    if name in HAZARD:
        return panel_hazard(name, size)
    c = tuple(int(round(x * 255)) for x in rgb)
    S = size * 4
    im = Image.new("RGBA", (S, S), AMBER + (255,))           # amber core seam around the panel
    d = ImageDraw.Draw(im)
    m = int(S * 0.05)
    d.rounded_rectangle((m, m, S - m, S - m), radius=int(S * 0.10), fill=tuple(int(x * 0.62) for x in c) + (255,))
    b = int(S * 0.11)
    d.rounded_rectangle((b, b, S - b, S - b), radius=int(S * 0.07), fill=c + (255,))
    if name in ICONS:
        g = render(name, int(S * 0.70))
        im.alpha_composite(g, ((S - g.width) // 2, (S - g.height) // 2))
    return im.resize((size, size), Image.LANCZOS).convert("RGB")


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                                           "..", "..", "Assets", "_Project", "UI", "Icons", "Faces")
    only = set(sys.argv[2:])   # 34: only these assets (e.g. BombFuse); others may have been retouched since
    for asset, (name, rgb) in PALETTE_V1.items():
        if only and asset not in only:
            continue
        panel(name, rgb).save(os.path.join(out, "T_Face_%s.png" % asset), optimize=True)
        print("T_Face_%s.png  (%s)" % (asset, name))
