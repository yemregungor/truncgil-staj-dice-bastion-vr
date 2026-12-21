"""Arena 1 environment: table, board, wooden frame walls, gate, castle, barricade, table props.
Run: python3 env_arena01.py <out_dir>   -> Env_Arena01.fbx (+ .blend)
All sizes follow the gameplay colliders (LOG 01: visual != collider); visuals may extend below the board."""
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from blender_common import Builder, reset_scene, export_fbx, tri_count

OUT = sys.argv[-1] if len(sys.argv) > 1 else "."
random.seed(16)
reset_scene()
objs = []

# ---------------- Table (walnut planks under everything) ----------------
t = Builder("Env_Table")
TABLE_Y = -0.4                      # table top = bottom of the board
t.box((0, TABLE_Y - 0.35, 13), (26, 0.6, 44), "Walnut", 1, bevel=0)          # dark underlay seen in plank gaps
x = -13.0
i = 0
while x < 13.0:
    w = 0.9 + random.uniform(-0.12, 0.12)
    step = [4, 5, 6, 5, 4, 6][i % 6]
    t.box((x + w / 2, TABLE_Y - 0.06, 13), (w - 0.04, 0.12, 44), "Walnut", step, bevel=0.02)
    x += w
    i += 1
objs.append(t.to_object())

# ---------------- Board (play surface top exactly at y = 0) ----------------
b = Builder("Env_Board")
b.box((0, -0.2, 10.5), (10.0, 0.4, 23.6), "Oak", 4, bevel=0.03)             # board slab (edge visible near the castle)
b.box((0, -0.005, 10.5), (9.96, 0.01, 23.56), "Board", 7, bevel=0)           # painted field (top at y = 0)
objs.append(b.to_object())

# ---------------- Frame walls ----------------
w = Builder("Env_Walls")
Z0, Z1 = -1.3, 22.4
for side in (-1, 1):
    xc = side * 5.2
    w.box((xc, 0.3, (Z0 + Z1) / 2), (0.4, 1.4, Z1 - Z0), "Walnut", 6, bevel=0.03)             # body y -0.4..1.0
    w.box((xc, 1.1, (Z0 + Z1) / 2), (0.5, 0.2, Z1 - Z0 + 0.1), "Walnut", 8, bevel=0.03)       # top cap
    for yy in (0.33, 0.66):                                                                   # plank grooves (inner face)
        w.box((xc - side * 0.2, yy, (Z0 + Z1) / 2), (0.02, 0.03, Z1 - Z0 - 0.2), "Walnut", 4, bevel=0)
    z = 1.0
    while z < 22.0:                                                                           # posts on the inner face
        w.box((xc - side * 0.23, 0.45, z), (0.1, 1.05, 0.28), "Walnut", 4, bevel=0.02)
        z += 3.5
    w.box((xc, 1.1, Z1 - 0.05), (0.56, 0.26, 0.56), "Iron", 6, bevel=0.02)                  # corner brackets
    w.box((xc, 1.1, Z0 + 0.25), (0.56, 0.26, 0.5), "Iron", 6, bevel=0.02)
w.box((0, 0.3, 22.2), (10.8, 1.4, 0.4), "Walnut", 6, bevel=0.03)                               # back wall
w.box((0, 1.1, 22.2), (10.9, 0.2, 0.5), "Walnut", 8, bevel=0.03)
for yy in (0.33, 0.66):
    w.box((0, yy, 21.99), (10.2, 0.03, 0.02), "Walnut", 4, bevel=0)
objs.append(w.to_object())

# ---------------- Gate (enemy portal, in front of the back wall) ----------------
g = Builder("Env_Gate")
g.box((0, 0.95, 21.93), (2.5, 1.9, 0.06), "Neutral", 1, bevel=0)                           # dark opening
for side in (-1, 1):
    g.box((side * 1.3, 1.1, 21.6), (0.42, 2.2, 0.5), "Stone", 7, bevel=0.04)                 # pillars
    g.box((side * 1.3, 2.3, 21.6), (0.56, 0.2, 0.62), "Stone", 10, bevel=0.03)               # pillar caps
    g.box((side * 1.3, 0.1, 21.6), (0.56, 0.2, 0.62), "Stone", 5, bevel=0.03)                # pillar bases
g.box((0, 2.05, 21.6), (2.4, 0.34, 0.46), "Oak", 5, bevel=0.03)                              # lintel beam
for k in range(-2, 3):                                                                       # teeth of a raised portcullis
    g.box((k * 0.45, 1.75, 21.55), (0.07, 0.3, 0.07), "Iron", 5, bevel=0)
g.box((0, 1.82, 21.55), (2.2, 0.06, 0.06), "Iron", 4, bevel=0)
g.box((0, 2.55, 21.9), (0.9, 0.5, 0.05), "Crimson", 6, bevel=0)                              # banner above the gate
objs.append(g.to_object())

# ---------------- Castle (seen from behind and above) ----------------
c = Builder("Env_Castle")
CZ0, CZ1 = -1.0, 0.2
CZ = (CZ0 + CZ1) / 2
c.box((0, 0.45, CZ), (7.4, 1.7, 1.2), "Stone", 8, bevel=0.04)                                # curtain wall y -0.4..1.3
c.box((0, 1.28, CZ - 0.08), (7.2, 0.06, 0.9), "Stone", 11, bevel=0)                          # wall walk
for yy in (0.2, 0.75):                                                                        # masonry courses (back face)
    c.box((0, yy, CZ0 - 0.005), (7.3, 0.04, 0.02), "Stone", 5, bevel=0)
xx = -3.45
while xx <= 3.46:                                                                             # merlons on the enemy side
    c.box((xx, 1.48, CZ1 - 0.12), (0.34, 0.36, 0.24), "Stone", 9, bevel=0.03)
    xx += 0.6
c.box((0, 1.37, CZ0 + 0.05), (7.3, 0.14, 0.1), "Stone", 9, bevel=0.02)                      # low back parapet
for side in (-1, 1):                                                                          # corner towers
    tx = side * 4.35
    c.cyl((tx, 0.8, CZ), 0.78, 2.4, "Stone", 8, segments=10)                                  # y -0.4..2.0
    c.cyl((tx, 2.07, CZ), 0.86, 0.14, "Stone", 10, segments=10)
    for k in range(10):                                                                       # tower merlons
        a = 2 * math.pi * k / 10
        c.box((tx + 0.72 * math.cos(a), 2.3, CZ + 0.72 * math.sin(a)), (0.24, 0.32, 0.24), "Stone", 9,
              bevel=0.02, rot_y_deg=-math.degrees(a))
    c.cyl((tx, 2.2, CZ), 0.62, 0.06, "Stone", 6, segments=10)                                # tower floor (inside the merlons)
    c.cyl((tx, 2.9, CZ), 0.03, 1.4, "Oak", 3, segments=6)                                     # tower flag pole
    c.box((tx - side * 0.3, 3.4, CZ), (0.55, 0.36, 0.03), "Crimson", 7, bevel=0)             # tower flag
# gatehouse in the middle
c.box((0, 0.75, CZ - 0.05), (1.8, 2.3, 1.4), "Stone", 9, bevel=0.04)                         # y -0.4..1.9
c.box((0, 1.93, CZ - 0.05), (1.9, 0.06, 1.5), "Stone", 11, bevel=0)
for k in (-0.65, 0, 0.65):
    for zz in (CZ - 0.6, CZ + 0.5):
        c.box((k, 2.1, zz), (0.3, 0.32, 0.26), "Stone", 9, bevel=0.02)
c.cyl((0, 2.95, CZ - 0.05), 0.035, 1.9, "Oak", 3, segments=6)                                # flag pole
c.box((0.38, 3.55, CZ - 0.05), (0.7, 0.45, 0.03), "Crimson", 7, bevel=0)                    # flag
c.box((0.38, 3.55, CZ - 0.07), (0.28, 0.2, 0.02), "Gold", 9, bevel=0)                       # flag emblem
objs.append(c.to_object())

# ---------------- Barricade (low palisade at z 2.28) ----------------
r = Builder("Env_Barricade")
r.box((0, 0.16, 2.28), (10.0, 0.14, 0.16), "Oak", 6, bevel=0.03)                             # main beam
r.box((0, 0.05, 2.28), (10.0, 0.1, 0.24), "Oak", 4, bevel=0.02)                              # foot beam
xx = -4.75
k = 0
while xx <= 4.76:
    r.box((xx, 0.2, 2.34), (0.08, 0.34, 0.08), "Oak", 7 + (k % 2), bevel=0.01, rot_x_deg=35)  # stakes lean toward enemies
    r.cyl((xx, 0.39, 2.47), 0.05, 0.12, "Oak", 10, segments=4, radius_top=0.0, rot_x_deg=35)  # sharpened tips
    xx += 0.5
    k += 1
for xx in (-3.34, 0.0, 3.34):
    r.box((xx, 0.16, 2.28), (0.1, 0.2, 0.2), "Iron", 5, bevel=0.01)                          # iron bands
objs.append(r.to_object())

# ---------------- Table props (outside the board only) ----------------
p = Builder("Env_Props")
for (px, pz, n) in ((-7.2, 24.5, 6), (-8.1, 23.6, 4), (4.3, -2.45, 4)):                       # coin stacks
    for k in range(n):
        p.cyl((px + random.uniform(-0.03, 0.03), TABLE_Y + 0.05 + 0.1 * k, pz), 0.34, 0.09, "Gold", 8 + (k % 2), segments=12)
p.cyl((7.6, TABLE_Y + 0.6, 25.0), 0.75, 1.2, "Leather", 5, segments=12, radius_top=0.85)    # dice cup
p.cyl((7.6, TABLE_Y + 1.18, 25.0), 0.62, 0.04, "Leather", 2, segments=12)                    # cup mouth (dark)
p.cyl((-7.6, TABLE_Y + 0.5, 28.0), 0.32, 1.0, "Bone", 12, segments=10)                      # candle
p.cyl((-7.6, TABLE_Y + 0.05, 28.0), 0.5, 0.1, "Iron", 6, segments=10)                        # candle dish
p.cyl((-7.6, TABLE_Y + 1.06, 28.0), 0.03, 0.12, "Neutral", 1, segments=4)                    # wick
p.box((6.6, TABLE_Y + 0.08, 16.0), (1.2, 0.16, 2.0), "Bone", 11, bevel=0.03, rot_y_deg=18)  # card deck
p.box((6.6, TABLE_Y + 0.17, 16.0), (1.1, 0.02, 1.9), "Crimson", 6, bevel=0, rot_y_deg=18)
p.box((-4.2, TABLE_Y + 0.05, -2.35), (1.0, 0.1, 0.7), "Bone", 12, bevel=0.02, rot_y_deg=-12)  # score card near the castle
objs.append(p.to_object())

os.makedirs(OUT, exist_ok=True)
export_fbx(os.path.join(OUT, "Env_Arena01.fbx"), objs)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Env_Arena01.blend"))
for o in objs:
    print("%-14s tris=%d" % (o.name, tri_count([o])))
print("TOTAL tris=%d" % tri_count(objs))
