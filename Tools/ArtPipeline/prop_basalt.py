"""Basalt columns for the Volcanic World layouts (25, Volcanic World Adım 5): replace the grey-box cube meshes of the
bounce blocks in Layout_Volcanic_Basalt (pillars, scale ~0.7 x 1.6 x 0.7) and Layout_Volcanic_Caldera (straight walls,
0.5 x 1.2 x 3.5). Their BoxColliders stay; each mesh fills the unit box (pivot centre, -0.5 .. 0.5) and is stretched by the
block's scale, so it is built at its real size and divided by that scale (the hexagons are not distorted in the game).
BasaltPillar: a cluster of hexagonal columns, the middle one full height. BasaltWall: a row of columns along z.
Dark sides (Iron 4-5), lighter ash tops (Iron 8-9) so the camera above reads them against the dark floor. No orange on
them (a first try had an ember seam at the foot: orange stays the vents' colour). Made by Claude without a concept (the developer was away). Unity coordinates via
blender_common.Builder.
Run inside Blender (MCP: runpy.run_path(path, run_name="__main__")) or headless: blender -b -P prop_basalt.py"""
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector
from blender_common import Builder, export_fbx, tri_count

ROOT = r"C:\Dev\DiceSiege"
OUT_DIR = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Props\Basalt")


def column(b, x, z, r, h, y0, rng):
    b.cyl((x, y0 + h / 2, z), r, h, "Iron", rng.choice((4, 5)), segments=6)
    b.cyl((x, y0 + h + 0.012, z), r * 0.97, 0.024, "Iron", rng.choice((8, 9)), segments=6)


def unit_object(b, name, scale):
    """Builder geometry (real size, Unity coords centred on the box) -> object squashed into the unit box."""
    ob = b.to_object()
    ob.name = name
    sx, sy, sz = scale
    # Blender (bx, by, bz) is Unity (-bx, bz, -by): Unity x -> Blender x, Unity y -> Blender z, Unity z -> Blender y
    for v in ob.data.vertices:
        v.co = Vector((v.co.x / sx, v.co.y / sz, v.co.z / sy))
    return ob


def pillar(rng, size=(0.7, 1.6, 0.7)):
    b = Builder("BasaltPillar")
    sx, sy, sz = size
    y0 = -sy / 2
    r = 0.17
    spots = [(0.0, 0.0, 1.0)] + [(0.30 * math.cos(math.radians(30 + 60 * k)), 0.30 * math.sin(math.radians(30 + 60 * k)),
                                   rng.uniform(0.72, 0.92)) for k in range(6)]
    for x, z, hf in spots:
        x, z = max(-sx / 2 + r, min(sx / 2 - r, x)), max(-sz / 2 + r, min(sz / 2 - r, z))
        column(b, x, z, r, sy * hf - 0.024, y0, rng)
    return unit_object(b, "BasaltPillar", size)


def wall(rng, size=(0.5, 1.2, 3.5)):
    b = Builder("BasaltWall")
    sx, sy, sz = size
    y0 = -sy / 2
    r = 0.235
    n = 8
    for k in range(n):
        z = -sz / 2 + r + (sz - 2 * r) * k / (n - 1)
        x = rng.uniform(-0.01, 0.01)
        column(b, x, z, r, sy * rng.uniform(0.8, 1.0) - 0.024, y0, rng)
    return unit_object(b, "BasaltWall", size)


if __name__ == "__main__":
    for n in ("BasaltPillar", "BasaltWall"):
        old = bpy.data.objects.get(n)
        if old:
            bpy.data.objects.remove(old, do_unlink=True)
    rng = random.Random(25)
    obs = [pillar(rng), wall(rng)]
    for ob in obs:
        bb = [Vector(c) for c in ob.bound_box]
        print("%s tris=%d bounds (Blender) x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f" % (
            ob.name, tri_count([ob]), min(v.x for v in bb), max(v.x for v in bb), min(v.y for v in bb), max(v.y for v in bb),
            min(v.z for v in bb), max(v.z for v in bb)))
        if not globals().get("NO_EXPORT"):
            os.makedirs(OUT_DIR, exist_ok=True)
            export_fbx(os.path.join(OUT_DIR, ob.name + ".fbx"), [ob])
