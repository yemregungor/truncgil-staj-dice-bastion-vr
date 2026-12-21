"""Top deck placeholders (18): the three cargo boxes of the old Env_Top (outpost_common.top(), identical in
Env_HomeMoon01 and Env_Station01). Kit 5 took the comm tower out (CommTower), kit 6 the dish (DishAntenna).
Env_Top is switched off in both environment prefabs and this object stands in until kit 7 (Cargo Container)
replaces it. Arena coordinates, pivot = arena origin, placed at (0, 0, 0).
Run inside Blender (MCP: runpy.run_path) or headless: blender -b -P env_topdeck_placeholder.py -- <out.fbx>"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from blender_common import Builder, export_fbx, tri_count

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\TopDeckPlaceholder.fbx")


def build(name="TopDeckPlaceholder", cargo=(("Olive", 6), ("Teal", 5), ("Copper", 6))):
    t = Builder(name)
    for (x, z, h), (fam, step) in zip(((2.6, 23.3, 0.8), (3.1, 24.6, 1.0), (-2.4, 24.8, 0.7)), cargo):
        t.box((x, -0.25 + h / 2, z), (1.2, h, 1.0), fam, step, bevel=0.03)
        t.box((x, -0.25 + h + 0.01, z), (0.3, 0.02, 0.3), "AmberGlow", 7, bevel=0)
    ob = t.to_object()
    ob.name = name
    return ob


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    old = bpy.data.objects.get("TopDeckPlaceholder")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = build()
    export_fbx(out, [ob])
    print("TopDeckPlaceholder tris=%d -> %s" % (tri_count([ob]), out))
