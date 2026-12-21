"""Crystal Rock surface around the outpost (25, Crystal Rock Adım 5): slate dust mounds, dark slate boulders (some with
small crystals growing out of them), turquoise crystal clusters, and floating rock fragments (the low-gravity planet's
mark: flat-topped rocks with a pointed underside, hovering, casting their shadows on the ground), in the same places as
the Home Moon's rocks (env_homemoon_surface.py: top band behind the gate, side strips outside the walls). Made by Claude
without a concept; same flat-shaded, palette-painted language as the outpost kit. Outside the play field only (the play
field's floor is T_PlanetFloor_CrystalRock).
Colours: dust Gunmetal 5-6, boulders Gunmetal 2-4, crystals Teal 5-9 with SignalGlow points (crystal_common; the Frost
Moon's ice is pale Teal 11-13 under white snow), floating rocks Gunmetal 2-3 under a Gunmetal 5 dusty top. The points
stay small near the top band (the HUD sits above it).
Arena coordinates (pivot = arena origin, placed at 0, 0, 0). Ground top GY = -0.65 (as the Home Moon's).
Run inside Blender (MCP: runpy.run_path(path, run_name="__main__")) or headless:
blender -b -P env_crystal_surface.py -- <out.fbx>"""
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from blender_common import Builder, export_fbx, tri_count
import crystal_common as cc

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Planets\CrystalRock\Surface_CrystalRock.fbx")
GY = -0.65
WIND = -18.0


def mound(b, x, z, size, shape):
    """Slate dust mound: long and low, stretched along the (weak) wind."""
    cc.rock(b, (x, GY + 0.02, z), size * shape.uniform(1.2, 1.8), size * 0.24, size * shape.uniform(0.6, 0.9),
            WIND + shape.uniform(-15, 15), "Gunmetal", shape.choice((5, 6)), shape, subdiv=1, jitter=0.18, top=0.9, bottom=0.0)


def boulder(b, x, z, size, shape):
    """Dark slate boulder; every other one has a few small crystals growing out of its side."""
    cc.rock(b, (x, GY + size * 0.12, z), size * 0.55, size * 0.38, size * 0.45, shape.uniform(0, 360), "Gunmetal",
            shape.choice((2, 3, 4)), shape, subdiv=1, jitter=0.25, top=0.75)
    if shape.random() < 0.5:
        a = shape.uniform(0, 2 * math.pi)
        cc.cluster(b, x + math.cos(a) * size * 0.45, GY - 0.02, z + math.sin(a) * size * 0.4, size * 0.35, shape, n=3,
                   main_lean=18)


def crystals(b, x, z, size, shape):
    """A crystal cluster on a small slate base."""
    cc.rock(b, (x, GY + 0.0, z), size * 0.7, size * 0.16, size * 0.6, shape.uniform(0, 360), "Gunmetal", 3, shape,
            subdiv=1, jitter=0.2, top=0.9, bottom=0.0)
    cc.cluster(b, x, GY - 0.03, z, size, shape, spread=0.45)


def floating(b, x, z, size, shape):
    """Floating rock fragment: flat dusty top, pointed underside, hovering; sometimes a small crystal on top."""
    y = GY + shape.uniform(0.9, 1.9)
    yaw = shape.uniform(0, 360)
    cc.rock(b, (x, y, z), size * 0.5, size * 0.75, size * 0.42, yaw, "Gunmetal", shape.choice((2, 3)), shape, subdiv=1,
            jitter=0.2, top=0.25, bottom=-1.0)
    cc.rock(b, (x, y + size * 0.17, z), size * 0.42, size * 0.06, size * 0.35, yaw + 10, "Gunmetal", 5, shape, subdiv=1,
            jitter=0.12, top=0.9, bottom=0.0)
    if shape.random() < 0.4:
        cc.crystal(b, (x, y + size * 0.15, z), size * 0.55, size * 0.1, lean=shape.uniform(5, 20), yaw=shape.uniform(0, 360))


def build(name="Surface_CrystalRock"):
    layout = random.Random(2527)
    shape = random.Random(9527)
    b = Builder(name)
    counts = {"mound": 0, "boulder": 0, "crystals": 0, "floating": 0}
    for _ in range(44):
        band = layout.random()
        top = band < 0.55
        if top:
            x, z = layout.uniform(-10.5, 10.5), layout.uniform(25.6, 33.5)
        else:
            x, z = layout.choice((-1, 1)) * layout.uniform(7.2, 11.5), layout.uniform(-1.0, 23.0)
        kind = layout.random()
        if kind < 0.3:
            mound(b, x, z, layout.uniform(0.8, 1.7), shape); counts["mound"] += 1
        elif kind < 0.72:
            crystals(b, x, z, layout.uniform(0.5, 0.85) if top else layout.uniform(0.6, 1.1), shape); counts["crystals"] += 1
        else:
            boulder(b, x, z, layout.uniform(0.5, 1.1), shape); counts["boulder"] += 1
    for _ in range(9):
        if layout.random() < 0.4:
            x, z = layout.uniform(-9.5, 9.5), layout.uniform(27.0, 33.0)
        else:
            x, z = layout.choice((-1, 1)) * layout.uniform(7.8, 11.0), layout.uniform(0.0, 22.0)
        floating(b, x, z, layout.uniform(0.45, 0.95), shape); counts["floating"] += 1
    ob = b.to_object()
    ob.name = name
    print(counts)
    return ob


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    old = bpy.data.objects.get("Surface_CrystalRock")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = build()
    if not globals().get("NO_EXPORT"):
        os.makedirs(os.path.dirname(out), exist_ok=True)
        export_fbx(out, [ob])
    print("Surface_CrystalRock tris=%d -> %s" % (tri_count([ob]), out))
