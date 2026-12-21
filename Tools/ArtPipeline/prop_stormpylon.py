"""Storm pylon for the Storm Giant layouts (25, Storm Giant Adım 5): replaces the grey-box cube meshes of the bounce
blocks in Layout_Storm_Tempest (scale 0.6 x 1.6 x 0.6). Their BoxColliders (PM_Arena) stay; the mesh fills the unit box
(pivot centre, -0.5 .. 0.5) and is stretched by the block's scale, so it is built at its real size and divided by it.
A lightning rod on a rock foot: a dark slate foot, a square steel mast with two cross braces and two glowing coil rings,
a glowing spike on top (SignalGlow: the storm's charge, like the Gale Walker's vents and the Storm Courier's rod).
Made by Claude without a concept. Unity coordinates via blender_common.Builder.
Run inside Blender (MCP: runpy.run_path(path, run_name="__main__")) or headless: blender -b -P prop_stormpylon.py"""
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector
from blender_common import Builder, export_fbx, tri_count
import crystal_common as cc

ROOT = r"C:\Dev\DiceSiege"
OUT_DIR = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Props\Storm")
SIZE = (0.6, 1.6, 0.6)


def unit_object(b, name, scale):
    ob = b.to_object()
    ob.name = name
    sx, sy, sz = scale
    # Blender (bx, by, bz) is Unity (-bx, bz, -by): Unity x -> Blender x, Unity y -> Blender z, Unity z -> Blender y
    for v in ob.data.vertices:
        v.co = Vector((v.co.x / sx, v.co.y / sz, v.co.z / sy))
    return ob


def pylon(rng):
    b = Builder("StormPylon")
    sx, sy, sz = SIZE
    y0 = -sy / 2
    cc.rock(b, (0.0, y0 + 0.02, 0.0), 0.30, 0.34, 0.30, rng.uniform(0, 360), "Gunmetal", 3, rng, subdiv=1, jitter=0.15,
            top=0.55, bottom=-0.1)
    top = y0 + sy - 0.05
    b.box((0.0, (y0 + 0.15 + top - 0.22) / 2, 0.0), (0.12, top - 0.22 - (y0 + 0.15), 0.12), "Gunmetal", 7, bevel=0.015)
    for yy in (y0 + 0.62, y0 + 1.02):
        b.box((0.0, yy, 0.0), (0.42, 0.05, 0.05), "Gunmetal", 5, bevel=0.01)
        b.box((0.0, yy, 0.0), (0.05, 0.05, 0.42), "Gunmetal", 5, bevel=0.01)
    for yy in (y0 + 0.82, y0 + 1.18):
        b.cyl((0.0, yy, 0.0), 0.11, 0.04, "SignalGlow", 6, segments=8)
    b.cyl((0.0, top - 0.12, 0.0), 0.06, 0.22, "SignalGlow", 10, segments=6, radius_top=0.0)
    return unit_object(b, "StormPylon", SIZE)


if __name__ == "__main__":
    old = bpy.data.objects.get("StormPylon")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = pylon(random.Random(25))
    bb = [Vector(c) for c in ob.bound_box]
    print("StormPylon tris=%d bounds (Blender) x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f" % (
        tri_count([ob]), min(v.x for v in bb), max(v.x for v in bb), min(v.y for v in bb), max(v.y for v in bb),
        min(v.z for v in bb), max(v.z for v in bb)))
    if not globals().get("NO_EXPORT"):
        os.makedirs(OUT_DIR, exist_ok=True)
        export_fbx(os.path.join(OUT_DIR, "StormPylon.fbx"), [ob])
