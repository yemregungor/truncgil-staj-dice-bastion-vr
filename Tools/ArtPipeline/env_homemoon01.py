"""Planet 1 · Home Moon (18): the Engine outpost on a grey moon. Same outpost pieces as the station (outpost_common),
the play field is lunar regolith (own material M_Floor -> M_Floor_HomeMoon with the regolith detail texture),
the ground around it is moon surface (M_Ground -> M_Ground_HomeMoon) with craters, rocks, landed cargo and a lander.
With the orthographic 50 deg camera only the top strip (z ~24..29) and a thin bottom strip are visible outside the arena.
Run: python3 env_homemoon01.py <out_dir>  ->  Env_HomeMoon01.fbx (+ .blend)"""
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from blender_common import Builder, reset_scene, export_fbx, tri_count
import outpost_common as oc
from outpost_common import C

OUT = sys.argv[-1] if len(sys.argv) > 1 else "."
random.seed(181)
reset_scene()
objs = []

# ---------------- Outpost (same on every planet) ----------------
objs.append(oc.frame("Env_Frame"))
objs.append(oc.floor("Env_Floor", "Neutral", 4, "M_Floor"))            # moon grey, rendered ~0.07 (enemies >= 2.6)
objs.append(oc.walls())
objs.append(oc.gate())
objs.append(oc.base())
objs.append(oc.barrier())
objs.append(oc.top(cargo=(("Olive", 6), ("Teal", 5), ("Copper", 6))))

# ---------------- Moon ground ----------------
GY = -0.65                                                     # ground top
g = Builder("Env_Ground")
g.box((0, GY - 0.1, 12.0), (70.0, 0.2, 70.0), "Neutral", 3, bevel=0)
objs.append(g.to_object(material="M_Ground"))

# ---------------- Surface props: craters, rocks, lander, landed cargo ----------------
s = Builder("Env_Surface")


def crater(x, z, r):
    C(s, (x, GY + 0.07, z), r, r * 0.86, 0.14, "Neutral", 6, segments=14)       # rim
    C(s, (x, GY + 0.145, z), r * 0.8, r * 0.8, 0.01, "Neutral", 2, segments=14)  # dark bowl


def rock(x, z, size):
    s.box((x, GY + size * 0.3, z), (size, size * 0.65, size * 0.85), "Neutral", random.choice((3, 4, 5, 7)),
          bevel=min(0.08, size * 0.15), rot_y_deg=random.uniform(0, 360), rot_x_deg=random.uniform(-12, 12),
          rot_z_deg=random.uniform(-12, 12))


# visible top strip (behind the top deck) and a thin bottom strip; a few further out for wider screens
for (x, z, r) in ((-6.5, 27.8, 1.6), (1.2, 29.5, 2.2), (6.8, 28.2, 1.2), (-2.8, 31.5, 1.4), (9.5, 24.0, 2.0),
                  (-9.8, 21.0, 1.8), (-7.0, -6.2, 1.5), (7.5, -6.8, 1.9)):
    crater(x, z, r)
for _ in range(34):
    band = random.random()
    if band < 0.7:
        x, z = random.uniform(-9.5, 9.5), random.uniform(25.8, 33.0)
    elif band < 0.85:
        x, z = random.uniform(-9.5, 9.5), random.uniform(-8.5, -4.3)
    else:
        x, z = random.choice((-1, 1)) * random.uniform(7.4, 11.0), random.uniform(0.0, 22.0)
    rock(x, z, random.uniform(0.25, 1.1))

# lander (top left, behind the comm tower)
LX, LZ = -7.4, 30.0
s.box((LX, GY + 1.25, LZ), (1.8, 1.0, 1.6), "Hull", 10, bevel=0.06)
s.box((LX, GY + 1.8, LZ), (1.0, 0.25, 0.9), "Gunmetal", 6, bevel=0.04)
s.box((LX + 0.2, GY + 1.3, LZ - 0.81), (0.6, 0.12, 0.02), "SignalGlow", 7, bevel=0)
for dx in (-1, 1):
    for dz in (-1, 1):
        C(s, (LX + dx * 0.95, GY + 0.45, LZ + dz * 0.85), 0.06, 0.06, 1.0, "Steel", 6, segments=6)
        C(s, (LX + dx * 1.05, GY + 0.03, LZ + dz * 0.95), 0.22, 0.22, 0.06, "Steel", 5, segments=8)
# landed cargo + beacon (top right)
for (x, z, fam, st, rot) in ((6.2, 27.2, "Teal", 5, 12), (7.6, 28.4, "Olive", 6, -20), (5.4, 29.0, "Hull", 8, 35)):
    s.box((x, GY + 0.4, z), (1.3, 0.8, 1.0), fam, st, bevel=0.04, rot_y_deg=rot)
C(s, (8.8, GY + 1.2, 26.4), 0.05, 0.05, 2.4, "Gunmetal", 4, segments=6)
s.box((8.8, GY + 2.45, 26.4), (0.16, 0.16, 0.16), "SignalGlow", 11, bevel=0)
objs.append(s.to_object())

os.makedirs(OUT, exist_ok=True)
export_fbx(os.path.join(OUT, "Env_HomeMoon01.fbx"), objs)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Env_HomeMoon01.blend"))
for o in objs:
    print("%-12s tris=%d mat=%s" % (o.name, tri_count([o]), o.data.materials[0].name))
print("TOTAL tris=%d" % tri_count(objs))
