"""Crystals for the Crystal Rock layouts (25, Crystal Rock Adım 5): replace the grey-box cube meshes of the bouncy crystals
in Layout_Crystal_Open / _Prisms / _Field (single crystals, scale ~0.6 x 1.4-1.6 x 1.6-1.8) and Layout_Crystal_Narrow
(long walls, 0.5 x 1.2 x 3.2). Their BoxColliders (PM_Crystal: very bouncy) stay; each mesh fills the unit box (pivot
centre, -0.5 .. 0.5) and is stretched by the block's scale, so it is built at its real size and divided by that scale.
CrystalPrism: a cluster along the box's long side (z): a tall middle crystal, smaller ones leaning out, on a low slate
foot. CrystalWall: a row of crystals of different heights along z on a slate ridge.
Colours (crystal_common): deeper turquoise (Teal 6-9) with glowing points (SignalGlow 4-7), dark slate foot (Gunmetal
3-4): the dice bounce off them, so they are the brightest things on the field after the dice and the enemies; turquoise,
not violet (the swarm, and here the lavender Crystal Infantry / Prism Warden). Made by Claude without a concept.
Run inside Blender (MCP: runpy.run_path(path, run_name="__main__")) or headless: blender -b -P prop_crystal.py"""
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector
from blender_common import Builder, export_fbx, tri_count
import crystal_common as cc

ROOT = r"C:\Dev\DiceSiege"
OUT_DIR = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Props\Crystal")
FOOT = ("Gunmetal", 3)


def unit_object(b, name, scale):
    """Builder geometry (real size, Unity coords centred on the box) -> object squashed into the unit box."""
    ob = b.to_object()
    ob.name = name
    sx, sy, sz = scale
    # Blender (bx, by, bz) is Unity (-bx, bz, -by): Unity x -> Blender x, Unity y -> Blender z, Unity z -> Blender y
    for v in ob.data.vertices:
        v.co = Vector((v.co.x / sx, v.co.y / sz, v.co.z / sy))
    return ob


def prism(rng, size=(0.6, 1.5, 1.7)):
    b = Builder("CrystalPrism")
    sx, sy, sz = size
    y0 = -sy / 2
    # slate foot: a low flat rock filling the box's footprint
    cc.rock(b, (0.0, y0 + 0.02, 0.0), sx * 0.52, 0.22, sz * 0.5, 0.0, *FOOT, rng, subdiv=1, jitter=0.12, top=0.5, bottom=-0.1)
    # main crystal: full height, slight lean along z
    cc.crystal(b, (0.0, y0 + 0.05, -0.05), sy - 0.05, 0.22, lean=6, yaw=90, twist=0.3)
    # side crystals along z, leaning out (front / back), short ones at the ends
    spots = [(-0.02, -0.45, 0.70, 0.15, 260), (0.05, 0.42, 0.78, 0.16, 85), (-0.08, -0.72, 0.42, 0.11, 250),
             (0.06, 0.72, 0.46, 0.11, 95), (0.12, 0.05, 0.48, 0.10, 10), (-0.13, 0.12, 0.40, 0.09, 190)]
    for x, z, hf, r, yaw in spots:
        along_z = abs(math.sin(math.radians(yaw))) > 0.7            # the box is thin in x: lean mostly along z
        cc.crystal(b, (x, y0 + 0.05, z), sy * hf, r, lean=rng.uniform(12, 18) if along_z else rng.uniform(6, 10),
                   yaw=yaw + rng.uniform(-10, 10),
                   twist=rng.uniform(0, 1), side=("Teal", rng.choice((7, 8, 9))), side_dk=("Teal", rng.choice((5, 6))))
    return unit_object(b, "CrystalPrism", size)


def wall(rng, size=(0.5, 1.2, 3.2)):
    b = Builder("CrystalWall")
    sx, sy, sz = size
    y0 = -sy / 2
    cc.rock(b, (0.0, y0 + 0.04, 0.0), sx * 0.6, 0.32, sz * 0.5, 0.0, *FOOT, rng, subdiv=2, jitter=0.1, top=0.55, bottom=-0.12)
    n = 9
    # small crystals in the gaps, leaning out to the sides (the row reads as one ridge, not loose spikes)
    for k in range(n - 1):
        z = -sz / 2 + 0.2 + (sz - 0.4) * (k + 0.5) / (n - 1)
        side = 1 if k % 2 else -1
        cc.crystal(b, (side * 0.07, y0 + 0.08, z + rng.uniform(-0.05, 0.05)), sy * rng.uniform(0.32, 0.45), 0.075,
                   lean=rng.uniform(14, 22), yaw=(0 if side > 0 else 180) + rng.uniform(-20, 20), twist=rng.uniform(0, 1),
                   side=("Teal", rng.choice((7, 8))), side_dk=("Teal", 5))
    for k in range(n):
        z = -sz / 2 + 0.2 + (sz - 0.4) * k / (n - 1)
        hf = (1.0, 0.72, 0.86, 0.62, 0.95, 0.68, 0.84, 0.6, 0.9)[k]
        r = 0.14 if hf > 0.8 else 0.11
        x = (0.03 if k % 2 else -0.03) + rng.uniform(-0.015, 0.015)
        lean = rng.uniform(6, 14)
        yaw = (90 if k % 2 else 270) + rng.uniform(-30, 30)      # lean along the row (the wall is thin in x)
        cc.crystal(b, (x, y0 + 0.05, z), (sy - 0.05) * hf, r, lean=lean, yaw=yaw, twist=rng.uniform(0, 1),
                   side=("Teal", rng.choice((7, 8, 9))), side_dk=("Teal", rng.choice((5, 6))))
    return unit_object(b, "CrystalWall", size)


if __name__ == "__main__":
    for n in ("CrystalPrism", "CrystalWall"):
        old = bpy.data.objects.get(n)
        if old:
            bpy.data.objects.remove(old, do_unlink=True)
    rng = random.Random(27)
    obs = [prism(rng), wall(rng)]
    for ob in obs:
        bb = [Vector(c) for c in ob.bound_box]
        print("%s tris=%d bounds (Blender) x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f" % (
            ob.name, tri_count([ob]), min(v.x for v in bb), max(v.x for v in bb), min(v.y for v in bb), max(v.y for v in bb),
            min(v.z for v in bb), max(v.z for v in bb)))
        if not globals().get("NO_EXPORT"):
            os.makedirs(OUT_DIR, exist_ok=True)
            export_fbx(os.path.join(OUT_DIR, ob.name + ".fbx"), [ob])
