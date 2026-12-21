"""Shared crystal shapes for Crystal Rock (25, Crystal Rock Adım 5): used by prop_crystal.py (the bouncy crystals in the
layouts) and env_crystal_surface.py (the land outside the walls). Unity coordinates via blender_common.Builder.
A crystal is a hexagonal prism with a pointed top; its side faces are painted in two alternating tones (the facets read
from the camera above without lighting tricks), the point in a glowing turquoise (SignalGlow: drawn unlit, so the crystals
read as crystal, not as ice: the Frost Moon's ice is pale Teal 11-13 under white snow, these are deeper Teal 7-9 on dark
slate).
Rocks: jittered icospheres squashed and cut flat (same as the other planets' surfaces), slate Gunmetal 3-5."""
import math
import bmesh
from mathutils import Matrix, Vector
from blender_common import P, swatch_uv

SIDE = ("Teal", 8)
SIDE_DK = ("Teal", 6)
TIP = ("SignalGlow", 4)
TIP_HI = ("SignalGlow", 8)


def paint(b, faces, fam, step):
    u, v = swatch_uv(fam, step)
    for f in faces:
        for l in f.loops:
            l[b.uv].uv = (u, v)


def fix_normals(bm, faces, centre):
    """Outward by hand (from the shape's centre), then reversed once: Builder.to_object() reverses everything (mirrored basis)."""
    c = P(*centre)
    for f in faces:
        f.normal_update()
        if (f.calc_center_median() - c) @ f.normal < 0:
            f.normal_flip()
    bmesh.ops.reverse_faces(bm, faces=faces)


def crystal(b, base, h, r, lean=0.0, yaw=0.0, side=SIDE, side_dk=SIDE_DK, tip=TIP, tip_frac=0.28, sides=6, twist=0.0):
    """Hexagonal crystal standing on base (Unity xyz), height h, radius r, leaning `lean` degrees towards yaw
    (yaw 0 = +x, measured towards +z). The body keeps its width up to (1 - tip_frac) h, then the point."""
    bm = b.bm
    rot = (Matrix.Rotation(math.radians(-yaw), 3, 'Y') @ Matrix.Rotation(math.radians(-lean), 3, 'Z'))
    o = Vector(base)
    ring0 = [Vector((r * math.cos(2 * math.pi * k / sides + twist), 0.0, r * math.sin(2 * math.pi * k / sides + twist)))
             for k in range(sides)]
    hb = h * (1.0 - tip_frac)
    ring1 = [Vector((p.x * 0.94, hb, p.z * 0.94)) for p in ring0]
    tipv = Vector((0.0, h, 0.0))
    vb = [bm.verts.new(P(*(o + rot @ p))) for p in ring0]
    vm = [bm.verts.new(P(*(o + rot @ p))) for p in ring1]
    vt = bm.verts.new(P(*(o + rot @ tipv)))
    body_a, body_b, point = [], [], []
    for k in range(sides):
        j = (k + 1) % sides
        (body_a if k % 2 == 0 else body_b).append(bm.faces.new((vb[k], vb[j], vm[j], vm[k])))
        point.append(bm.faces.new((vm[k], vm[j], vt)))
    bottom = bm.faces.new(list(reversed(vb)))
    centre = o + rot @ Vector((0.0, h * 0.45, 0.0))
    fix_normals(bm, body_a + body_b + point + [bottom], tuple(centre))
    paint(b, body_a, *side)
    paint(b, body_b + [bottom], *side_dk)
    # the point: alternate the glow tone too
    paint(b, point[0::2], *tip)
    paint(b, point[1::2], *(tip[0], min(15, tip[1] + 3)))


def rock(b, centre, sx, sy, sz, yaw, fam, step, rng, subdiv=1, jitter=0.22, top=0.8, bottom=-0.4):
    """Jittered icosphere squashed to (sx, sy, sz) half sizes, cut flat at the top / bottom fractions."""
    bm = b.bm
    before = set(bm.faces)
    verts = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)["verts"]
    rot = Matrix.Rotation(math.radians(yaw), 3, 'Y')
    for v in verts:
        u = Vector(v.co) * (1.0 + rng.uniform(-jitter, jitter))
        u = Vector((u.x * sx, min(max(u.y, bottom), top) * sy, u.z * sz))
        v.co = P(*(Vector(centre) + rot @ u))
    new = [f for f in bm.faces if f not in before]
    fix_normals(bm, new, centre)
    paint(b, new, fam, step)


def cluster(b, x, y, z, size, rng, n=None, spread=0.4, main_lean=0.0):
    """A crystal cluster: the middle crystal tallest, the others leaning outwards around it."""
    n = n or rng.randint(3, 6)
    crystal(b, (x, y, z), size * 1.6, size * 0.24, lean=main_lean, yaw=rng.uniform(0, 360), twist=rng.uniform(0, 1))
    for k in range(1, n):
        a = 2 * math.pi * k / (n - 1) + rng.uniform(-0.35, 0.35)
        d = size * rng.uniform(spread * 0.6, spread)
        crystal(b, (x + d * math.cos(a), y, z + d * math.sin(a)), size * rng.uniform(0.6, 1.15), size * rng.uniform(0.12, 0.18),
                lean=rng.uniform(14, 32), yaw=math.degrees(a), twist=rng.uniform(0, 1),
                side=("Teal", rng.choice((7, 8, 9))), side_dk=("Teal", rng.choice((5, 6))))
