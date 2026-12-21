"""Ice block for the Frost Moon layouts (25, Adım 5): replaces the grey-box cube mesh of the bounce blocks in
Layout_Frost_IceWalls / _Glide / _Whiteout (their BoxColliders stay; the mesh fills the same unit box, pivot centre,
x / y / z in -0.5 .. 0.5, and is stretched by the block's scale, e.g. 0.5 x 1.2 x 2.6).
A faceted slab of ice: tapered body (Teal), a jagged pale crest along the top (Steel), two glowing shards.
Made by Claude without a concept (the developer was away). Unity coordinates via blender_common.Builder.
Run inside Blender (MCP: runpy.run_path(path, run_name="__main__")) or headless: blender -b -P prop_iceblock.py -- <out.fbx>"""
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy, bmesh
from mathutils import Vector
from blender_common import Builder, P, export_fbx, tri_count

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Props\IceBlock\IceBlock.fbx")
N = 7          # sections along z


def loft(b, rings, fam, step):
    bm = b.bm
    before = set(bm.faces)
    vr = [[bm.verts.new(P(*p)) for p in ring] for ring in rings]
    faces = []
    for a, c in zip(vr, vr[1:]):
        n = len(a)
        for j in range(n):
            k = (j + 1) % n
            faces.append(bm.faces.new((a[j], a[k], c[k], c[j])))
    faces.append(bm.faces.new(vr[0]))
    faces.append(bm.faces.new(list(reversed(vr[-1]))))
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    bmesh.ops.reverse_faces(bm, faces=faces)
    b._paint_new(before, fam, step)


def section(z, hw_bot, hw_top, y_bot, y_top, ch):
    """Cross-section (x, y) at z: chamfered trapezoid, counter-clockwise seen from -z."""
    return [(-hw_bot, y_bot, z), (hw_bot, y_bot, z), (hw_top + ch * 0.3, y_top - ch, z), (hw_top - ch, y_top, z),
            (-hw_top + ch, y_top, z), (-hw_top - ch * 0.3, y_top - ch, z)]


def build(name="IceBlock", seed=7):
    rng = random.Random(seed)
    b = Builder(name)
    # body: tapered, slightly uneven top line
    rings = []
    for i in range(N):
        z = -0.5 + i / (N - 1)
        top = 0.22 + rng.uniform(-0.04, 0.04)
        rings.append(section(z, 0.5, 0.40 + rng.uniform(-0.03, 0.03), -0.5, top, 0.08))
    loft(b, rings, "Teal", 12)
    # crest: jagged pale ridge sitting on the body
    rings = []
    for i in range(N):
        z = -0.46 + 0.92 * i / (N - 1)
        peak = 0.5 if i in (2, 4) else (0.40 if i in (1, 3, 5) else 0.30)
        peak += rng.uniform(-0.03, 0.0)
        rings.append(section(z, 0.36, 0.14 + rng.uniform(-0.02, 0.02), 0.12, peak, 0.05))
    loft(b, rings, "Steel", 14)
    # two glowing shards on the crest
    for (z, h) in ((-0.18, 0.18), (0.22, 0.14)):
        b.cyl((0.04, 0.42 + h * 0.3, z), 0.06, h, "SignalGlow", 10, segments=4, radius_top=0.0, rot_x_deg=8)
    ob = b.to_object()
    ob.name = name
    return ob


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    old = bpy.data.objects.get("IceBlock")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = build()
    os.makedirs(os.path.dirname(out), exist_ok=True)
    export_fbx(out, [ob])
    bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    print("IceBlock tris=%d -> %s; bounds (Blender) x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f" % (
        tri_count([ob]), out, min(v.x for v in bb), max(v.x for v in bb), min(v.y for v in bb), max(v.y for v in bb),
        min(v.z for v in bb), max(v.z for v in bb)))
