"""Engine outpost pieces shared by every planet arena (18): the same visual language on every planet
(K1: "zemin o gezegenin toprağı, kenarlar karakol metali; üs, kapı, bariyer her yerde aynı dil").
Extracted from env_station01.py (17). All coordinates in Unity space; gameplay colliders live in the scene, not here.
Each builder returns one Blender object painted with palette swatches (material M_Palette)."""
import math
from blender_common import Builder

SIDES = (-1, 1)


def C(b, center, r1, r2, h, fam, step, segments=8, rot_x_deg=0.0):
    """Cylinder / cone: bottom radius r1, top radius r2, height h (Unity coords, axis +Y before rotation)."""
    b.cyl(center, r1, h, fam, step, segments=segments, radius_top=r2, rot_x_deg=rot_x_deg)


def frame(name="Env_Frame"):
    """Metal around the planet floor: slab, edge bands, lower decks (base / top), side walkways with pipes and lamps.
    The play field itself is NOT here (planet floor, separate object and material)."""
    d = Builder(name)
    d.box((0, -0.2, 10.5), (10.0, 0.4, 23.6), "Gunmetal", 4, bevel=0.03)                 # slab under the floor
    for s in SIDES:
        d.box((s * 4.86, 0.001, 10.5), (0.22, 0.004, 23.4), "Gunmetal", 7, bevel=0)       # edge band
    d.box((0, -0.45, -2.65), (14.4, 0.4, 2.7), "Gunmetal", 3, bevel=0.03)                 # lower deck under the base
    d.box((0, -0.45, 23.95), (14.4, 0.4, 3.1), "Gunmetal", 3, bevel=0.03)                 # top deck
    for s in SIDES:
        d.box((s * 5.85, -0.45, 10.5), (0.9, 0.4, 24.2), "Gunmetal", 3, bevel=0.02)       # side walkways
        for k in range(9):
            d.box((s * 5.85, -0.245, -0.6 + k * 2.7), (0.86, 0.01, 0.08), "Gunmetal", 1, bevel=0)
        for k in range(8):
            d.box((s * 6.29, -0.24, 0.3 + k * 3.0), (0.05, 0.04, 0.35), "SignalGlow", 5, bevel=0)
        C(d, (s * 5.62, -0.13, 10.5), 0.12, 0.12, 24.0, "Copper", 6, segments=8, rot_x_deg=90)
        C(d, (s * 6.05, -0.15, 10.5), 0.09, 0.09, 24.0, "Steel", 5, segments=8, rot_x_deg=90)
    return d.to_object()


def floor(name, family, step, material):
    """The planet floor (play field, top exactly y = 0), its own material (planet detail texture)."""
    f = Builder(name)
    f.box((0, -0.005, 10.5), (9.96, 0.01, 23.56), family, step, bevel=0)
    return f.to_object(material=material)


def walls(name="Env_Walls"):
    w = Builder(name)
    z0, z1 = -1.3, 22.4
    zc, zl = (z0 + z1) / 2, z1 - z0
    for s in SIDES:
        xc = s * 5.2
        w.box((xc, 0.3, zc), (0.4, 1.4, zl), "Gunmetal", 5, bevel=0.03)
        w.box((xc, 1.1, zc), (0.5, 0.2, zl + 0.1), "Deck", 8, bevel=0.03)
        w.box((xc - s * 0.235, 1.02, zc), (0.04, 0.05, zl - 0.4), "AmberGlow", 9, bevel=0)
        for yy in (0.32, 0.64):
            w.box((xc - s * 0.2, yy, zc), (0.02, 0.03, zl - 0.2), "Gunmetal", 2, bevel=0)
        z = 1.0
        while z < 22.0:
            w.box((xc - s * 0.24, 0.45, z), (0.1, 1.05, 0.26), "Gunmetal", 3, bevel=0.02)
            w.box((xc - s * 0.3, 0.62, z), (0.03, 0.14, 0.08), "AmberGlow", 11, bevel=0)
            z += 3.5
    w.box((0, 0.3, 22.2), (10.8, 1.4, 0.4), "Gunmetal", 5, bevel=0.03)
    w.box((0, 1.1, 22.2), (10.9, 0.2, 0.5), "Deck", 8, bevel=0.03)
    for s in SIDES:
        w.box((s * 3.3, 1.02, 21.965), (3.3, 0.05, 0.04), "AmberGlow", 9, bevel=0)
    return w.to_object()


def gate(name="Env_Gate"):
    g = Builder(name)
    g.box((0, 1.2, 21.95), (2.8, 2.3, 0.04), "Void", 1, bevel=0)
    g.box((0, 1.2, 21.93), (2.5, 2.0, 0.02), "Void", 3, bevel=0)
    for s in SIDES:
        g.box((s * 1.65, 1.2, 21.8), (0.45, 2.4, 0.7), "Gunmetal", 5, bevel=0.04)
        g.box((s * 1.41, 1.2, 21.5), (0.05, 2.2, 0.06), "VioletGlow", 9, bevel=0)
        g.box((s * 1.65, 0.12, 21.8), (0.6, 0.24, 0.85), "Gunmetal", 3, bevel=0.03)
    g.box((0, 2.55, 21.8), (3.8, 0.4, 0.7), "Gunmetal", 5, bevel=0.04)
    g.box((0, 2.33, 21.5), (2.8, 0.05, 0.06), "VioletGlow", 9, bevel=0)
    g.box((0, 2.78, 21.8), (1.2, 0.08, 0.5), "VioletGlow", 6, bevel=0)
    for k in (-1, 1):
        g.box((k * 0.8, 0.004, 20.95), (0.18, 0.006, 1.1), "VioletGlow", 2, bevel=0)
    return g.to_object()


def base(name="Env_Base"):
    """The Probability Engine reactor (player side, amber)."""
    c = Builder(name)
    cz = -0.45
    c.box((0, 0.35, cz), (7.4, 1.5, 1.1), "Gunmetal", 5, bevel=0.04)
    c.box((0, 1.12, cz), (7.2, 0.06, 1.0), "Deck", 8, bevel=0)
    for s in SIDES:
        c.box((s * 2.3, 1.165, cz), (2.4, 0.03, 0.09), "AmberGlow", 9, bevel=0)
        for k in range(3):
            c.box((s * (1.6 + k * 0.7), 0.7, -1.005), (0.35, 0.05, 0.02), "SignalGlow", 6, bevel=0)
        tx = s * 4.35
        C(c, (tx, 0.55, cz), 0.75, 0.75, 1.9, "Gunmetal", 5, segments=12)
        C(c, (tx, 1.52, cz), 0.82, 0.82, 0.06, "Deck", 9, segments=12)
        C(c, (tx, 1.56, cz), 0.5, 0.5, 0.03, "AmberGlow", 10, segments=12)
        C(c, (tx, 1.75, cz), 0.18, 0.12, 0.35, "Gunmetal", 6, segments=8)
        C(c, (tx, 1.95, cz), 0.08, 0.08, 0.06, "AmberGlow", 12, segments=6)
    C(c, (0, 1.25, cz), 1.05, 1.0, 0.24, "Gunmetal", 6, segments=16)
    C(c, (0, 1.55, cz), 0.42, 0.42, 0.6, "AmberGlow", 11, segments=12)
    C(c, (0, 2.0, cz), 0.42, 0.12, 0.3, "AmberGlow", 13, segments=12)
    for k in range(6):
        a = 2 * math.pi * k / 6
        c.box((0.66 * math.cos(a), 1.62, cz + 0.66 * math.sin(a)), (0.12, 0.75, 0.34), "Hull", 8, bevel=0.02,
              rot_y_deg=-math.degrees(a))
    return c.to_object()


def barrier(name="Env_Barrier"):
    b = Builder(name)
    b.box((0, 0.06, 2.28), (10.0, 0.12, 0.22), "Gunmetal", 5, bevel=0.03)
    b.box((0, 0.2, 2.28), (10.0, 0.03, 0.05), "AmberGlow", 8, bevel=0)
    b.box((0, 0.32, 2.28), (10.0, 0.02, 0.04), "AmberGlow", 5, bevel=0)
    for i in range(6):
        x = -4.6 + i * 1.84
        b.box((x, 0.22, 2.28), (0.14, 0.44, 0.14), "Steel", 6, bevel=0.02)
        b.box((x, 0.47, 2.28), (0.1, 0.06, 0.1), "AmberGlow", 11, bevel=0)
    return b.to_object()


def top(name="Env_Top", cargo=(("Olive", 6), ("Teal", 5), ("Copper", 6))):
    """Top edge landmarks: comm tower, dish, cargo on the top deck."""
    t = Builder(name)
    t.box((-4.2, 1.25, 24.3), (2.2, 3.0, 2.0), "Gunmetal", 5, bevel=0.05)
    t.box((-4.2, 2.8, 24.3), (2.4, 0.1, 2.2), "Deck", 9, bevel=0.02)
    for yy in (1.6, 2.1):
        t.box((-4.2, yy, 23.29), (1.6, 0.07, 0.02), "SignalGlow", 7, bevel=0)
    C(t, (-4.6, 3.6, 24.3), 0.05, 0.05, 1.5, "Gunmetal", 4, segments=6)
    t.box((-4.6, 4.38, 24.3), (0.16, 0.16, 0.16), "SignalGlow", 11, bevel=0)
    C(t, (4.6, 1.0, 24.2), 0.14, 0.14, 2.5, "Gunmetal", 4, segments=8)
    C(t, (4.6, 2.45, 24.2), 1.4, 0.25, 0.35, "Hull", 9, segments=14, rot_x_deg=-35)
    C(t, (4.6, 2.55, 24.0), 0.05, 0.05, 0.9, "Gunmetal", 5, segments=6, rot_x_deg=-35)
    t.box((4.6, 2.9, 23.75), (0.12, 0.12, 0.12), "SignalGlow", 10, bevel=0)
    for (x, z, h), (fam, step) in zip(((2.6, 23.3, 0.8), (3.1, 24.6, 1.0), (-2.4, 24.8, 0.7)), cargo):
        t.box((x, -0.25 + h / 2, z), (1.2, h, 1.0), fam, step, bevel=0.03)
        t.box((x, -0.25 + h + 0.01, z), (0.3, 0.02, 0.3), "AmberGlow", 7, bevel=0)
    return t.to_object()
