"""Storm Giant surface around the outpost (25, Storm Giant Adım 5): the bare rock platform outside the walls, scoured by
the gas giant's winds: wind-carved spires leaning downwind, dark slate boulders, low grit drifts and a few lightning rods
with glowing tips (low, so the HUD band above stays calm), in the same places as the Home Moon's rocks
(env_homemoon_surface.py: top band behind the gate, side strips outside the walls). Made by Claude without a concept;
same flat-shaded, palette-painted language as the outpost kit. Outside the play field only (the play field's floor is
T_PlanetFloor_StormGiant).
Colours: spires Gunmetal 3-5 with a lighter tip (Gunmetal 6-7), boulders Gunmetal 2-4, grit Gunmetal 5-6, rods Gunmetal 6
with SignalGlow tips. Arena coordinates (pivot = arena origin, placed at 0, 0, 0). Ground top GY = -0.65.
Run inside Blender (MCP: runpy.run_path(path, run_name="__main__")) or headless: blender -b -P env_storm_surface.py -- <out.fbx>"""
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from blender_common import Builder, export_fbx, tri_count
import crystal_common as cc

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Planets\StormGiant\Surface_StormGiant.fbx")
GY = -0.65
WIND_YAW = 24.0           # downwind direction (degrees from +x towards +z), as the floor's scours


def spire(b, x, z, size, shape):
    """Wind-carved spire: a tapered five-sided rock leaning downwind, a smaller one beside it."""
    lean = shape.uniform(8, 20)
    cc.crystal(b, (x, GY - 0.05, z), size * shape.uniform(1.6, 2.4), size * 0.32, lean=lean, yaw=WIND_YAW + shape.uniform(-15, 15),
               side=("Gunmetal", shape.choice((4, 5))), side_dk=("Gunmetal", 3), tip=("Gunmetal", 7), tip_frac=0.45, sides=5,
               twist=shape.uniform(0, 1))
    if shape.random() < 0.6:
        a = shape.uniform(0, 2 * math.pi)
        cc.crystal(b, (x + math.cos(a) * size * 0.45, GY - 0.05, z + math.sin(a) * size * 0.45), size * shape.uniform(0.7, 1.2),
                   size * 0.2, lean=lean + 5, yaw=WIND_YAW, side=("Gunmetal", 4), side_dk=("Gunmetal", 3), tip=("Gunmetal", 6),
                   tip_frac=0.45, sides=5, twist=shape.uniform(0, 1))


def boulder(b, x, z, size, shape):
    cc.rock(b, (x, GY + size * 0.12, z), size * 0.55, size * 0.36, size * 0.45, shape.uniform(0, 360), "Gunmetal",
            shape.choice((2, 3, 4)), shape, subdiv=1, jitter=0.25, top=0.75)


def drift(b, x, z, size, shape):
    """Grit drift: long and low, stretched downwind."""
    cc.rock(b, (x, GY + 0.02, z), size * shape.uniform(1.3, 1.9), size * 0.2, size * shape.uniform(0.5, 0.8),
            -WIND_YAW + shape.uniform(-10, 10), "Gunmetal", shape.choice((5, 6)), shape, subdiv=1, jitter=0.18, top=0.9, bottom=0.0)


def rod(b, x, z, h):
    b.box((x, GY + h / 2, z), (0.09, h, 0.09), "Gunmetal", 6, bevel=0.01)
    b.cyl((x, GY + h + 0.09, z), 0.05, 0.18, "SignalGlow", 9, segments=6, radius_top=0.0)
    cc.rock(b, (x, GY + 0.05, z), 0.28, 0.15, 0.24, 0.0, "Gunmetal", 3, random.Random(int(x * 10 + z)), subdiv=1, jitter=0.15,
            top=0.8, bottom=0.0)


def build(name="Surface_StormGiant"):
    layout = random.Random(2528)
    shape = random.Random(9528)
    b = Builder(name)
    counts = {"spire": 0, "boulder": 0, "drift": 0, "rod": 0}
    for _ in range(44):
        top = layout.random() < 0.55
        if top:
            x, z = layout.uniform(-10.5, 10.5), layout.uniform(25.6, 33.5)
        else:
            x, z = layout.choice((-1, 1)) * layout.uniform(7.2, 11.5), layout.uniform(-1.0, 23.0)
        kind = layout.random()
        if kind < 0.42:
            spire(b, x, z, layout.uniform(0.4, 0.75) if top else layout.uniform(0.5, 0.95), shape); counts["spire"] += 1
        elif kind < 0.72:
            boulder(b, x, z, layout.uniform(0.5, 1.1), shape); counts["boulder"] += 1
        else:
            drift(b, x, z, layout.uniform(0.8, 1.6), shape); counts["drift"] += 1
    for x, z, h in ((-9.4, 27.5, 1.6), (8.9, 30.5, 1.9), (-10.2, 9.0, 2.2), (10.0, 15.5, 2.0), (-4.5, 32.0, 1.4)):
        rod(b, x, z, h); counts["rod"] += 1
    ob = b.to_object()
    ob.name = name
    print(counts)
    return ob


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    old = bpy.data.objects.get("Surface_StormGiant")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = build()
    if not globals().get("NO_EXPORT"):
        os.makedirs(os.path.dirname(out), exist_ok=True)
        export_fbx(out, [ob])
    print("Surface_StormGiant tris=%d -> %s" % (tri_count([ob]), out))
