"""Frost Moon surface around the outpost (25, Adım 5): snow drifts, ice spires and dark rocks poking through the snow,
in the same places as the Home Moon's rocks (env_homemoon_surface.py: top band behind the gate, side strips outside
the walls). Made by Claude without a concept (the developer was away); same flat-shaded, palette-painted language as
the outpost kit. Outside the play field only (the play field's floor is T_PlanetFloor_FrostMoon).
Colours: snow Steel 13-15 (pale ice blue; the outer ground plane is Steel 11 under a regolith detail map), ice
spires Teal 11-13 with pale tops, a few glowing SignalGlow shards (low, so the HUD band above stays calm), rocks Void.
Arena coordinates (pivot = arena origin, placed at 0, 0, 0). Ground top GY = -0.65 (as the Home Moon's).
Run inside Blender (MCP: runpy.run_path(path, run_name="__main__")) or headless:
blender -b -P env_frostmoon_surface.py -- <out.fbx>"""
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy, bmesh
from mathutils import Matrix, Vector
from blender_common import Builder, P, export_fbx, tri_count
from outpost_common import C

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Planets\FrostMoon\Surface_FrostMoon.fbx")
GY = -0.65


def faceted(b, centre, sx, sy, sz, yaw, fam, step, subdiv, jitter, shape, top=0.8, bottom=-0.4):
    """Jittered icosphere squashed to (sx, sy, sz) half sizes, cut flat at the top / bottom fractions."""
    bm = b.bm
    before = set(bm.faces)
    verts = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)["verts"]
    rot = Matrix.Rotation(math.radians(yaw), 3, 'Y')
    for v in verts:
        u = Vector(v.co) * (1.0 + shape.uniform(-jitter, jitter))
        u = Vector((u.x * sx, min(max(u.y, bottom), top) * sy, u.z * sz))
        v.co = P(*(Vector(centre) + rot @ u))
    new = [f for f in bm.faces if f not in before]
    bmesh.ops.recalc_face_normals(bm, faces=new)
    bmesh.ops.reverse_faces(bm, faces=new)       # Builder.to_object() reverses everything once (mirrored basis)
    b._paint_new(before, fam, step)


def drift(b, x, z, size, shape):
    """Snow drift: a long low faceted mound, stretched along the wind."""
    faceted(b, (x, GY + 0.02, z), size * shape.uniform(1.2, 1.8), size * 0.32, size * shape.uniform(0.6, 0.9),
            -28 + shape.uniform(-15, 15), "Steel", shape.choice((13, 14)), 1, 0.18, shape, top=0.9, bottom=0.0)


def spire(b, x, y, z, h, r, lean, yaw, fam, step, sides=5):
    """One ice crystal: a prism with a pointed top, leaning."""
    before = set(b.bm.faces)
    bm = b.bm
    rot = (Matrix.Rotation(math.radians(yaw), 3, 'Y') @ Matrix.Rotation(math.radians(lean), 3, 'Z'))
    base = [Vector((r * math.cos(2 * math.pi * k / sides), 0.0, r * math.sin(2 * math.pi * k / sides))) for k in range(sides)]
    mid = [Vector((p.x * 0.92, h * 0.72, p.z * 0.92)) for p in base]
    tip = Vector((0.0, h, 0.0))
    o = Vector((x, y, z))
    vb = [bm.verts.new(P(*(o + rot @ p))) for p in base]
    vm = [bm.verts.new(P(*(o + rot @ p))) for p in mid]
    vt = bm.verts.new(P(*(o + rot @ tip)))
    faces = []
    for k in range(sides):
        j = (k + 1) % sides
        faces.append(bm.faces.new((vb[k], vb[j], vm[j], vm[k])))
        faces.append(bm.faces.new((vm[k], vm[j], vt)))
    faces.append(bm.faces.new(list(reversed(vb))))
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    bmesh.ops.reverse_faces(bm, faces=faces)
    b._paint_new(before, fam, step)


def cluster(b, x, z, size, shape):
    """3-5 ice spires around a centre, the middle one tallest, on a small snow base."""
    n = shape.randint(3, 5)
    for k in range(n):
        a = 2 * math.pi * k / n + shape.uniform(-0.3, 0.3)
        d = 0.0 if k == 0 else size * shape.uniform(0.25, 0.45)
        h = size * (1.6 if k == 0 else shape.uniform(0.7, 1.2))
        r = size * (0.22 if k == 0 else shape.uniform(0.12, 0.18))
        lean = 0 if k == 0 else shape.uniform(12, 28)
        fam, step = ("Teal", shape.choice((11, 12, 13)))
        if k > 0 and shape.random() < 0.25:
            fam, step = "SignalGlow", 9
        spire(b, x + d * math.cos(a), GY - 0.05, z + d * math.sin(a), h, r, lean, math.degrees(-a), fam, step)
    faceted(b, (x, GY + 0.0, z), size * 0.7, size * 0.18, size * 0.6, shape.uniform(0, 360), "Steel", 14, 1, 0.2, shape,
            top=0.9, bottom=0.0)


def rock(b, x, z, size, shape):
    faceted(b, (x, GY + size * 0.12, z), size * 0.5, size * 0.33, size * 0.42, shape.uniform(0, 360), "Void",
            shape.choice((6, 7, 8)), 1, 0.25, shape, top=0.7)
    # snow on its top
    faceted(b, (x, GY + size * 0.30, z), size * 0.36, size * 0.10, size * 0.30, shape.uniform(0, 360), "Steel", 15, 1,
            0.15, shape, top=0.9, bottom=0.0)


def build(name="Surface_FrostMoon"):
    layout = random.Random(2525)
    shape = random.Random(9525)
    b = Builder(name)
    counts = {"drift": 0, "cluster": 0, "rock": 0}
    for _ in range(46):
        band = layout.random()
        if band < 0.6:
            x, z = layout.uniform(-10.5, 10.5), layout.uniform(25.6, 33.5)
        else:
            x, z = layout.choice((-1, 1)) * layout.uniform(7.2, 11.5), layout.uniform(-1.0, 23.0)
        kind = layout.random()
        if kind < 0.45:
            drift(b, x, z, layout.uniform(0.8, 1.8), shape); counts["drift"] += 1
        elif kind < 0.75:
            cluster(b, x, z, layout.uniform(0.45, 0.9), shape); counts["cluster"] += 1
        else:
            rock(b, x, z, layout.uniform(0.4, 1.0), shape); counts["rock"] += 1
    C(b, (8.8, GY + 1.2, 26.4), 0.05, 0.05, 2.4, "Gunmetal", 4, segments=6)                   # beacon mast
    b.box((8.8, GY + 2.45, 26.4), (0.16, 0.16, 0.16), "SignalGlow", 11, bevel=0)
    ob = b.to_object()
    ob.name = name
    print(counts)
    return ob


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    old = bpy.data.objects.get("Surface_FrostMoon")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = build()
    os.makedirs(os.path.dirname(out), exist_ok=True)
    export_fbx(out, [ob])
    print("Surface_FrostMoon tris=%d -> %s" % (tri_count([ob]), out))
