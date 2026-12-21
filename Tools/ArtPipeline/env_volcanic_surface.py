"""Volcanic World surface around the outpost (25, Volcanic World Adım 5): ash dunes, basalt column clusters, dark rocks
with ash on top, and two lava rivers (the only lava outside the vents; outside the walls, so the play field's rule stays
readable), in the same places as the Home Moon's rocks (env_homemoon_surface.py: top band behind the gate, side strips
outside the walls). Made by Claude without a concept (the developer was away); same flat-shaded, palette-painted
language as the outpost kit. Outside the play field only (the play field's floor is T_PlanetFloor_VolcanicWorld).
Colours (warm greys; the first try's Void / Gunmetal read blue): ash Iron 7-9, basalt columns Iron 4-5 with Iron 7-8
tops, rocks Iron 3-4, lava AmberGlow 1 (dim: the glow rows are drawn unlit; the first try's AmberGlow 3 was a bright
orange band) with a few AmberGlow 3 streaks, crust banks Iron 2-3, floating crust plates Iron 2.
Arena coordinates (pivot = arena origin, placed at 0, 0, 0). Ground top GY = -0.65 (as the Home Moon's).
Run inside Blender (MCP: runpy.run_path(path, run_name="__main__")) or headless:
blender -b -P env_volcanic_surface.py -- <out.fbx>"""
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy, bmesh
from mathutils import Matrix, Vector
from blender_common import Builder, P, export_fbx, tri_count

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Planets\VolcanicWorld\Surface_VolcanicWorld.fbx")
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
    # outward by hand: recalc_face_normals guessed inside-out on the half-flattened dunes (dark tops, Adım 5 preview)
    c = P(*centre)
    for f in new:
        f.normal_update()
        if (f.calc_center_median() - c) @ f.normal < 0:
            f.normal_flip()
    bmesh.ops.reverse_faces(bm, faces=new)       # Builder.to_object() reverses everything once (mirrored basis)
    b._paint_new(before, fam, step)


def quads(b, rows, fam, step):
    """Strip of quads between consecutive point rows (Unity coords), facing up."""
    bm = b.bm
    before = set(bm.faces)
    vr = [[bm.verts.new(P(*p)) for p in row] for row in rows]
    faces = []
    for a, c in zip(vr, vr[1:]):
        for j in range(len(a) - 1):
            faces.append(bm.faces.new((a[j], a[j + 1], c[j + 1], c[j])))
    for f in faces:
        f.normal_update()
        if (f.normal @ P(0, 1, 0)) < 0:
            f.normal_flip()
    bmesh.ops.reverse_faces(bm, faces=faces)
    b._paint_new(before, fam, step)


def offsets(pts, d):
    """Points offset sideways by d (left of the walking direction, Unity xz)."""
    out = []
    for i, (x, z) in enumerate(pts):
        a = pts[max(0, i - 1)]
        c = pts[min(len(pts) - 1, i + 1)]
        tx, tz = c[0] - a[0], c[1] - a[1]
        L = math.hypot(tx, tz) or 1.0
        out.append((x - tz / L * d, z + tx / L * d))
    return out


def river(b, pts, width, shape):
    """Lava river along pts (Unity xz): dim lava, a brighter streak in the middle (in pieces), raised crust banks on both
    sides, a few floating crust plates."""
    w = width / 2
    for s in (1, -1):
        inner = offsets(pts, s * w * 0.95)
        rim = offsets(pts, s * (w + 0.14))
        outer = offsets(pts, s * (w + 0.42))
        quads(b, [[(x, GY + 0.004, z) for x, z in inner], [(x, GY + 0.07, z) for x, z in rim]], "Iron", 2)
        quads(b, [[(x, GY + 0.07, z) for x, z in rim], [(x, GY + 0.0, z) for x, z in outer]], "Iron", 3)
    left, right = offsets(pts, w), offsets(pts, -w)
    quads(b, [[(x, GY + 0.004, z) for x, z in left], [(x, GY + 0.004, z) for x, z in right]], "AmberGlow", 1)
    # brighter streaks in the middle, in pieces
    i = 0
    while i < len(pts) - 3:
        n = shape.randint(2, 4)
        seg = pts[i:i + n + 1]
        if len(seg) >= 2 and shape.random() < 0.6:
            quads(b, [[(x, GY + 0.008, z) for x, z in offsets(seg, w * 0.22)],
                      [(x, GY + 0.008, z) for x, z in offsets(seg, -w * 0.22)]], "AmberGlow", 3)
        i += n + shape.randint(1, 3)
    # floating crust plates
    for k in range(0, len(pts), 3):
        if shape.random() < 0.55:
            x, z = pts[k]
            off = shape.uniform(-w * 0.5, w * 0.5)
            r = shape.uniform(0.12, 0.28)
            plate = [(x + off + r * math.cos(a) * shape.uniform(0.7, 1.2), GY + 0.014, z + r * math.sin(a) * shape.uniform(0.7, 1.2))
                     for a in [2 * math.pi * j / 6 + shape.uniform(-0.2, 0.2) for j in range(6)]]
            bm = b.bm
            before = set(bm.faces)
            f = bm.faces.new([bm.verts.new(P(*p)) for p in plate])
            f.normal_update()
            if (f.normal @ P(0, 1, 0)) < 0:
                f.normal_flip()
            bmesh.ops.reverse_faces(bm, faces=[f])
            b._paint_new(before, "Iron", 2)


def path(shape, start, end, n, wobble):
    """Meandering centreline from start to end (Unity xz)."""
    pts = []
    for i in range(n + 1):
        u = i / n
        x = start[0] + (end[0] - start[0]) * u
        z = start[1] + (end[1] - start[1]) * u
        dx, dz = end[0] - start[0], end[1] - start[1]
        L = math.hypot(dx, dz)
        s = wobble * (math.sin(u * 7.0 + 1.3) * 0.7 + math.sin(u * 13.0) * 0.3) + shape.uniform(-0.08, 0.08)
        pts.append((x - dz / L * s, z + dx / L * s))
    return pts


def columns(b, x, z, size, shape):
    """Basalt column cluster: hexagonal columns of different heights, dark sides, lighter (ash) tops."""
    n = shape.randint(4, 7)
    r = size * 0.22
    for k in range(n):
        a = 2 * math.pi * k / max(1, n - 1) + shape.uniform(-0.3, 0.3)
        d = 0.0 if k == 0 else r * 1.75 * shape.uniform(0.95, 1.1)
        cx, cz = x + d * math.cos(a), z + d * math.sin(a)
        h = size * (1.7 if k == 0 else shape.uniform(0.6, 1.4))
        lean = 0.0 if shape.random() < 0.7 else shape.uniform(-10, 10)
        b.cyl((cx, GY + h / 2 - 0.05, cz), r, h, "Iron", shape.choice((4, 5)), segments=6, rot_z_deg=lean)
        b.cyl((cx, GY + h - 0.04, cz), r * 0.96, 0.03, "Iron", shape.choice((7, 8)), segments=6, rot_z_deg=lean)


def dune(b, x, z, size, shape):
    """Ash dune: a long low faceted mound, stretched along the wind."""
    faceted(b, (x, GY + 0.02, z), size * shape.uniform(1.2, 1.8), size * 0.28, size * shape.uniform(0.6, 0.9),
            24 + shape.uniform(-15, 15), "Iron", shape.choice((7, 8)), 1, 0.18, shape, top=0.9, bottom=0.0)


def rock(b, x, z, size, shape):
    faceted(b, (x, GY + size * 0.12, z), size * 0.5, size * 0.33, size * 0.42, shape.uniform(0, 360), "Iron",
            shape.choice((3, 4)), 1, 0.25, shape, top=0.7)
    faceted(b, (x, GY + size * 0.30, z), size * 0.34, size * 0.09, size * 0.28, shape.uniform(0, 360), "Iron", 9, 1,
            0.15, shape, top=0.9, bottom=0.0)


def clear_of(rivers, x, z, margin):
    for pts, w in rivers:
        for px, pz in pts:
            if (px - x) ** 2 + (pz - z) ** 2 < (w / 2 + margin) ** 2:
                return False
    return True


def build(name="Surface_VolcanicWorld"):
    layout = random.Random(2526)
    shape = random.Random(9526)
    b = Builder(name)
    # lava rivers: the left side strip down from the top band, and across the top band behind the gate
    r1 = path(shape, (-11.6, 31.5), (-8.6, -1.5), 26, 0.55)
    r2 = path(shape, (-10.0, 29.6), (11.8, 31.8), 22, 0.6)
    rivers = [(r1, 1.0), (r2, 0.9)]
    for pts, w in rivers:
        river(b, pts, w, shape)
    counts = {"dune": 0, "columns": 0, "rock": 0}
    tries = 0
    while sum(counts.values()) < 44 and tries < 400:
        tries += 1
        band = layout.random()
        if band < 0.55:
            x, z = layout.uniform(-10.5, 10.5), layout.uniform(25.6, 33.5)
        else:
            x, z = layout.choice((-1, 1)) * layout.uniform(7.2, 11.5), layout.uniform(-1.0, 23.0)
        size = layout.uniform(0.5, 1.2)
        if not clear_of(rivers, x, z, size * 0.7 + 0.3):
            continue
        kind = layout.random()
        if kind < 0.4:
            dune(b, x, z, size * 1.3, shape); counts["dune"] += 1
        elif kind < 0.72:
            columns(b, x, z, size, shape); counts["columns"] += 1
        else:
            rock(b, x, z, size, shape); counts["rock"] += 1
    ob = b.to_object()
    ob.name = name
    print(counts)
    return ob


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    old = bpy.data.objects.get("Surface_VolcanicWorld")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = build()
    if not globals().get("NO_EXPORT"):
        os.makedirs(os.path.dirname(out), exist_ok=True)
        export_fbx(out, [ob])
    print("Surface_VolcanicWorld tris=%d -> %s" % (tri_count([ob]), out))
