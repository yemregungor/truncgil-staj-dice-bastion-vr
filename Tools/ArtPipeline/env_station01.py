"""Arena 1 as a space station deck (17): arena deck, bulkhead walls with amber rails, side walkways, floating modules,
top landmarks, warp breach gate (violet), Probability Engine reactor base (amber), energy barrier, planet + moon.
All gameplay colliders stay as they are (LOG 01: visual != collider). Glow rows of the palette are self-lit in PaletteLit.
Run: python3 env_station01.py <out_dir>  ->  Env_Station01.fbx (+ .blend)"""
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Matrix, Vector
from blender_common import Builder, reset_scene, export_fbx, tri_count, swatch_uv, P, unity_linear

OUT = sys.argv[-1] if len(sys.argv) > 1 else "."


def C(b, center, r1, r2, h, fam, step, segments=8, rot_x_deg=0.0):
    """Cylinder / cone: bottom radius r1, top radius r2, height h (Unity coords, axis +Y before rotation)."""
    b.cyl(center, r1, h, fam, step, segments=segments, radius_top=r2, rot_x_deg=rot_x_deg)
random.seed(17)
reset_scene()
objs = []
SIDES = (-1, 1)

# ---------------- Deck: arena floor (top exactly y = 0) + lower decks around it ----------------
d = Builder("Env_Deck")
d.box((0, -0.2, 10.5), (10.0, 0.4, 23.6), "Gunmetal", 4, bevel=0.03)                 # arena slab
d.box((0, -0.005, 10.5), (9.96, 0.01, 23.56), "Deck", 6, bevel=0)                     # play field
for s in SIDES:
    d.box((s * 4.86, 0.001, 10.5), (0.22, 0.004, 23.4), "Gunmetal", 7, bevel=0)       # darker edge band
d.box((0, -0.45, -2.65), (14.4, 0.4, 2.7), "Gunmetal", 3, bevel=0.03)                 # lower deck under the base
d.box((0, -0.45, 23.95), (14.4, 0.4, 3.1), "Gunmetal", 3, bevel=0.03)                 # top deck
for s in SIDES:
    d.box((s * 5.85, -0.45, 10.5), (0.9, 0.4, 24.2), "Gunmetal", 3, bevel=0.02)       # side walkways (top y = -0.25)
    for k in range(9):                                                                  # walkway grating ribs
        d.box((s * 5.85, -0.245, -0.6 + k * 2.7), (0.86, 0.01, 0.08), "Gunmetal", 1, bevel=0)
    for k in range(8):                                                                  # outer edge lamps
        d.box((s * 6.29, -0.24, 0.3 + k * 3.0), (0.05, 0.04, 0.35), "SignalGlow", 5, bevel=0)
    C(d, (s * 5.62, -0.13, 10.5), 0.12, 0.12, 24.0, "Copper", 6, segments=8, rot_x_deg=90)   # pipes
    C(d, (s * 6.05, -0.15, 10.5), 0.09, 0.09, 24.0, "Steel", 5, segments=8, rot_x_deg=90)
objs.append(d.to_object())

# ---------------- Bulkhead walls with amber rails ----------------
w = Builder("Env_Walls")
Z0, Z1 = -1.3, 22.4
ZC, ZL = (Z0 + Z1) / 2, Z1 - Z0
for s in SIDES:
    xc = s * 5.2
    w.box((xc, 0.3, ZC), (0.4, 1.4, ZL), "Gunmetal", 5, bevel=0.03)
    w.box((xc, 1.1, ZC), (0.5, 0.2, ZL + 0.1), "Deck", 8, bevel=0.03)
    w.box((xc - s * 0.235, 1.02, ZC), (0.04, 0.05, ZL - 0.4), "AmberGlow", 9, bevel=0)          # rail
    for yy in (0.32, 0.64):
        w.box((xc - s * 0.2, yy, ZC), (0.02, 0.03, ZL - 0.2), "Gunmetal", 2, bevel=0)
    z = 1.0
    while z < 22.0:
        w.box((xc - s * 0.24, 0.45, z), (0.1, 1.05, 0.26), "Gunmetal", 3, bevel=0.02)
        w.box((xc - s * 0.3, 0.62, z), (0.03, 0.14, 0.08), "AmberGlow", 11, bevel=0)             # post light
        z += 3.5
w.box((0, 0.3, 22.2), (10.8, 1.4, 0.4), "Gunmetal", 5, bevel=0.03)
w.box((0, 1.1, 22.2), (10.9, 0.2, 0.5), "Deck", 8, bevel=0.03)
for s in SIDES:
    w.box((s * 3.3, 1.02, 21.965), (3.3, 0.05, 0.04), "AmberGlow", 9, bevel=0)                  # back rail (gate gap)
objs.append(w.to_object())

# ---------------- Warp breach gate (enemy side: violet) ----------------
g = Builder("Env_Gate")
g.box((0, 1.2, 21.95), (2.8, 2.3, 0.04), "Void", 1, bevel=0)                                      # dark opening
g.box((0, 1.2, 21.93), (2.5, 2.0, 0.02), "Void", 3, bevel=0)                                      # opening depth plate
for s in SIDES:
    g.box((s * 1.65, 1.2, 21.8), (0.45, 2.4, 0.7), "Gunmetal", 5, bevel=0.04)
    g.box((s * 1.41, 1.2, 21.5), (0.05, 2.2, 0.06), "VioletGlow", 9, bevel=0)                   # inner edge strips
    g.box((s * 1.65, 0.12, 21.8), (0.6, 0.24, 0.85), "Gunmetal", 3, bevel=0.03)
g.box((0, 2.55, 21.8), (3.8, 0.4, 0.7), "Gunmetal", 5, bevel=0.04)
g.box((0, 2.33, 21.5), (2.8, 0.05, 0.06), "VioletGlow", 9, bevel=0)
g.box((0, 2.78, 21.8), (1.2, 0.08, 0.5), "VioletGlow", 6, bevel=0)                                # top beacon bar
for k in (-1, 1):
    g.box((k * 0.8, 0.004, 20.95), (0.18, 0.006, 1.1), "VioletGlow", 2, bevel=0)                  # arrival marks
objs.append(g.to_object())

# ---------------- Probability Engine reactor (base, player side: amber) ----------------
c = Builder("Env_Base")
CZ = -0.45
c.box((0, 0.35, CZ), (7.4, 1.5, 1.1), "Gunmetal", 5, bevel=0.04)                                 # y -0.4 .. 1.1
c.box((0, 1.12, CZ), (7.2, 0.06, 1.0), "Deck", 8, bevel=0)
for s in SIDES:
    c.box((s * 2.3, 1.165, CZ), (2.4, 0.03, 0.09), "AmberGlow", 9, bevel=0)                      # conduits to the core
    for k in range(3):
        c.box((s * (1.6 + k * 0.7), 0.7, -1.005), (0.35, 0.05, 0.02), "SignalGlow", 6, bevel=0)   # status lamps (camera side)
    tx = s * 4.35
    C(c, (tx, 0.55, CZ), 0.75, 0.75, 1.9, "Gunmetal", 5, segments=12)                            # towers y -0.4 .. 1.5
    C(c, (tx, 1.52, CZ), 0.82, 0.82, 0.06, "Deck", 9, segments=12)
    C(c, (tx, 1.56, CZ), 0.5, 0.5, 0.03, "AmberGlow", 10, segments=12)
    C(c, (tx, 1.75, CZ), 0.18, 0.12, 0.35, "Gunmetal", 6, segments=8)
    C(c, (tx, 1.95, CZ), 0.08, 0.08, 0.06, "AmberGlow", 12, segments=6)
C(c, (0, 1.25, CZ), 1.05, 1.0, 0.24, "Gunmetal", 6, segments=16)                                  # core base ring
C(c, (0, 1.55, CZ), 0.42, 0.42, 0.6, "AmberGlow", 11, segments=12)                                # glowing core
C(c, (0, 2.0, CZ), 0.42, 0.12, 0.3, "AmberGlow", 13, segments=12)
for k in range(6):                                                                                  # fins around the core
    a = 2 * math.pi * k / 6
    c.box((0.66 * math.cos(a), 1.62, CZ + 0.66 * math.sin(a)), (0.12, 0.75, 0.34), "Hull", 8, bevel=0.02,
          rot_y_deg=-math.degrees(a))
objs.append(c.to_object())

# ---------------- Energy barrier (siege line, z 2.28) ----------------
b = Builder("Env_Barrier")
b.box((0, 0.06, 2.28), (10.0, 0.12, 0.22), "Gunmetal", 5, bevel=0.03)
b.box((0, 0.2, 2.28), (10.0, 0.03, 0.05), "AmberGlow", 8, bevel=0)
b.box((0, 0.32, 2.28), (10.0, 0.02, 0.04), "AmberGlow", 5, bevel=0)
for i in range(6):
    x = -4.6 + i * 1.84
    b.box((x, 0.22, 2.28), (0.14, 0.44, 0.14), "Steel", 6, bevel=0.02)
    b.box((x, 0.47, 2.28), (0.1, 0.06, 0.1), "AmberGlow", 11, bevel=0)
objs.append(b.to_object())

# ---------------- Top edge landmarks + cargo ----------------
t = Builder("Env_Top")
t.box((-4.2, 1.25, 24.3), (2.2, 3.0, 2.0), "Gunmetal", 5, bevel=0.05)                             # comm tower
t.box((-4.2, 2.8, 24.3), (2.4, 0.1, 2.2), "Deck", 9, bevel=0.02)
for yy in (1.6, 2.1):
    t.box((-4.2, yy, 23.29), (1.6, 0.07, 0.02), "SignalGlow", 7, bevel=0)                         # windows (camera side)
C(t, (-4.6, 3.6, 24.3), 0.05, 0.05, 1.5, "Gunmetal", 4, segments=6)
t.box((-4.6, 4.38, 24.3), (0.16, 0.16, 0.16), "SignalGlow", 11, bevel=0)
C(t, (4.6, 1.0, 24.2), 0.14, 0.14, 2.5, "Gunmetal", 4, segments=8)                                # dish
C(t, (4.6, 2.45, 24.2), 1.4, 0.25, 0.35, "Hull", 9, segments=14, rot_x_deg=-35)
C(t, (4.6, 2.55, 24.0), 0.05, 0.05, 0.9, "Gunmetal", 5, segments=6, rot_x_deg=-35)
t.box((4.6, 2.9, 23.75), (0.12, 0.12, 0.12), "SignalGlow", 10, bevel=0)
for (x, z, fam, step, h) in ((2.6, 23.3, "Olive", 6, 0.8), (3.1, 24.6, "Teal", 5, 1.0), (-2.4, 24.8, "Copper", 6, 0.7)):
    t.box((x, -0.25 + h / 2, z), (1.2, h, 1.0), fam, step, bevel=0.03)
    t.box((x, -0.25 + h + 0.01, z), (0.3, 0.02, 0.3), "AmberGlow", 7, bevel=0)
objs.append(t.to_object())

# ---------------- Floating modules in the void ----------------
m = Builder("Env_Modules")
PODS = ((-8.4, 9.0, "Teal", 5), (-8.8, 18.5, "Hull", 9), (8.3, 12.0, "Olive", 6), (8.7, 20.0, "Copper", 6), (-8.2, 1.0, "Iron", 8))
for i, (x, z, fam, step) in enumerate(PODS):
    s = 1 if x > 0 else -1
    C(m, (x, -0.55, z), 1.4, 1.3, 0.22, "Gunmetal", 4, segments=14)
    C(m, (x, -0.44, z), 1.42, 1.42, 0.02, "SignalGlow", 4, segments=14)
    m.box((x, 0.03, z), (1.3, 0.9, 1.8), fam, step, bevel=0.04, rot_y_deg=i * 17)
    m.box((x, 0.49, z), (0.25, 0.03, 0.25), "AmberGlow", 8, bevel=0)
    span = abs(x) - 1.3 - 6.3
    m.box((s * (6.3 + span / 2), -0.3, z), (span + 0.2, 0.06, 0.7), "Gunmetal", 4, bevel=0)      # catwalk
    if i in (1, 2):
        C(m, (x + s * 0.4, 1.25, z - 0.5), 0.05, 0.05, 2.6, "Gunmetal", 4, segments=6)
        m.box((x + s * 0.4, 2.62, z - 0.5), (0.18, 0.18, 0.18), "SignalGlow", 11, bevel=0)
objs.append(m.to_object())

# ---------------- Planet + moon (far below / behind the station) ----------------
def planet(name, center, radius, bands, polar):
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=18, radius=radius,
                              matrix=Matrix.Translation(P(*center)))
    cz = P(*center).z
    for f in bm.faces:
        h = (f.calc_center_median().z - cz) / radius            # -1 .. 1 (Blender Z = Unity up)
        if abs(h) > 0.82:
            fam, step = polar
        else:
            k = int((h + 1) * 0.5 * len(bands) * 1.999) % len(bands)
            fam, step = bands[k]
        u, v = swatch_uv(fam, step)
        for l in f.loops:
            l[uv].uv = (u, v)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    mat = bpy.data.materials.get("M_Palette") or bpy.data.materials.new("M_Palette")
    me.materials.append(mat)
    return ob

objs.append(planet("Env_Planet", (17.0, -20.0, 40.0), 13.0,
                   [("Teal", 6), ("Steel", 7), ("Teal", 7), ("Steel", 6), ("Teal", 5), ("Steel", 8)], ("Hull", 11)))
objs.append(planet("Env_Moon", (-14.0, -12.0, 34.0), 2.6, [("Iron", 7), ("Iron", 8), ("Iron", 6)], ("Iron", 9)))

os.makedirs(OUT, exist_ok=True)
export_fbx(os.path.join(OUT, "Env_Station01.fbx"), objs)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Env_Station01.blend"))
for o in objs:
    print("%-12s tris=%d" % (o.name, tri_count([o])))
print("TOTAL tris=%d" % tri_count(objs))
