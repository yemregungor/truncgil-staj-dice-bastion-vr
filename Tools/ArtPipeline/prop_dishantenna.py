"""Kit 6 (18): Dish Antenna on the top deck, behind the back wall on the right. Modelled by Claude in Blender from the
developer's concept (ArtSource/Environment/Props/DishAntenna/DishAntenna_Concept.png: square chamfered base with a
white-cyan status strip, turntable, chunky yoke with light grey side panels, round dish with a thick rim, feed
horn with a glowing tip). Developer: "bahsettiğin sorunları da çözebilirsin önerini uygula":
- the placeholder dish (radius 1.4 at x 4.6) ran off the right screen edge on 20:9 and sat under the pause button:
  this one is smaller (rim radius ~1.07) and lower, placed at (4.4, -0.25, 24.2)
- mid grey inside (the placeholder's light grey bowl was a big bright disc right under the HUD)
- the concept's feed sat off-centre on thin, uneven struts: here it is on the dish axis, held by three even struts
  as thick as the rule allows; the dish faces the camera (up 45 degrees, toward -z), yoke symmetric.
Pivot bottom centre of the base, front (camera side) = -z. Glow SignalGlow (as the Comm Tower).
Coordinates are Unity space via blender_common.Builder (x right, y up, z forward).
Run inside Blender (MCP: runpy.run_path) or headless: blender -b -P prop_dishantenna.py -- <out.fbx>"""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy, bmesh
from mathutils import Matrix, Vector
from blender_common import Builder, P, A, AT, swatch_uv, export_fbx, tri_count

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Props\DishAntenna\DishAntenna.fbx")

BASE = ("Gunmetal", 5)
PLATE = ("Gunmetal", 7)
PED = ("Gunmetal", 6)
DARK = ("Gunmetal", 4)
YOKE = ("Gunmetal", 5)
PANEL = ("Deck", 9)
BOWL_IN = ("Deck", 7)          # mid grey (not the placeholder's light grey)
BOWL_BACK = ("Gunmetal", 5)
RIM = ("Gunmetal", 6)
STRUT = ("Gunmetal", 6)
STATUS = ("SignalGlow", 8)
TIP = ("SignalGlow", 11)

PIVOT = Vector((0.0, 1.25, 0.0))   # yoke axle (x axis)
TILT = -45.0                       # dish axis = up 45 degrees toward -z (camera)
RD = Matrix.Rotation(math.radians(TILT), 3, 'X')   # dish frame -> Unity (local Y = dish axis)
A0 = 0.22                          # bowl back vertex along the axis from the pivot
R = 0.96                           # bowl radius (rim outer radius 1.07)
DEPTH = 0.24
SEG = 16


def box(b, x0, x1, y0, y1, z0, z1, col, bevel=0.0):
    b.box(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), *col, bevel=bevel)


def dish_point(r, a, t):
    return PIVOT + RD @ Vector((r * math.cos(t), a, r * math.sin(t)))


def lathe(b, profile, cols):
    """Closed profile [(r, a)] revolved around the dish axis; cols[i] paints the band from point i to i+1."""
    bm, uv = b.bm, b.uv
    before = set(bm.faces)
    n = len(profile)
    ring = [[bm.verts.new(P(*dish_point(r, a, 2 * math.pi * j / SEG))) for j in range(SEG)] for r, a in profile]
    for i in range(n):
        u, v = swatch_uv(*cols[i])
        for j in range(SEG):
            k = (j + 1) % SEG
            f = bm.faces.new((ring[i][j], ring[(i + 1) % n][j], ring[(i + 1) % n][k], ring[i][k]))
            for lp in f.loops:
                lp[uv].uv = (u, v)
    new = [f for f in bm.faces if f not in before]
    bmesh.ops.recalc_face_normals(bm, faces=new)
    bmesh.ops.reverse_faces(bm, faces=new)       # Builder.to_object() reverses everything once (mirrored basis)


def obox(b, center, rot, size, col):
    """Box with an arbitrary Unity-space rotation matrix (same convention as Builder.box)."""
    before = set(b.bm.faces)
    m = Matrix.Translation(P(*center)) @ (AT @ rot @ Matrix.Diagonal(size) @ A).to_4x4()
    bmesh.ops.create_cube(b.bm, size=1.0, matrix=m)
    b._paint_new(before, *col)


def strut(b, p0, p1, thick, col):
    d = p1 - p0
    y = d.normalized()
    x = y.cross(Vector((0, 0, 1)))
    if x.length < 1e-3:
        x = y.cross(Vector((1, 0, 0)))
    x.normalize()
    z = x.cross(y)
    rot = Matrix((x, y, z)).transposed()
    obox(b, (p0 + p1) / 2, rot, (thick, d.length, thick), col)


def axis_cyl(b, a0, a1, r0, r1, col, seg=10):
    c = PIVOT + RD @ Vector((0, (a0 + a1) / 2, 0))
    b.cyl(tuple(c), r0, a1 - a0, *col, segments=seg, radius_top=r1, rot_x_deg=TILT)


def base(b):
    box(b, -0.65, 0.65, 0.0, 0.45, -0.65, 0.65, BASE, bevel=0.08)
    box(b, -0.3, 0.3, 0.18, 0.36, -0.66, -0.64, PLATE)                                # status plate (camera side)
    box(b, -0.24, 0.24, 0.23, 0.31, -0.675, -0.66, STATUS)
    box(b, -0.36, 0.36, 0.45, 0.51, -0.36, 0.36, DARK)                                 # collar
    box(b, -0.28, 0.28, 0.51, 0.76, -0.28, 0.28, PED, bevel=0.04)                     # turntable


def yoke(b):
    box(b, -0.72, 0.72, 0.74, 0.92, -0.2, 0.2, YOKE, bevel=0.04)                      # cross bar
    for s in (-1, 1):
        x0, x1 = sorted((s * 0.52, s * 0.74))
        box(b, x0, x1, 0.74, PIVOT.y + 0.2, -0.2, 0.2, YOKE, bevel=0.05)             # arm
        px0, px1 = sorted((s * 0.74, s * 0.755))
        box(b, px0, px1, 0.86, PIVOT.y + 0.08, -0.13, 0.13, PANEL)                    # light grey outer panel
    b.cyl(tuple(PIVOT), 0.12, 1.3, *DARK, segments=8, rot_z_deg=90)                   # axle


def dish(b):
    def a(r):
        return A0 + DEPTH * (r / R) ** 2
    bowl = [(0.14, a(0.14)), (0.6, a(0.6)), (R, a(R)),                                 # inside
            (R, a(R) - 0.07), (0.6, a(0.6) - 0.07), (0.14, a(0.14) - 0.07)]           # back
    lathe(b, bowl, [BOWL_IN, BOWL_IN, BOWL_BACK, BOWL_BACK, BOWL_BACK, BOWL_BACK])
    ar = a(R)
    rim = [(0.93, ar - 0.1), (1.07, ar - 0.1), (1.07, ar + 0.06), (0.93, ar + 0.06)]
    lathe(b, rim, [RIM] * 4)
    axis_cyl(b, 0.02, A0 + 0.02, 0.16, 0.16, DARK, seg=8)                            # mount from the axle to the bowl
    axis_cyl(b, A0 - 0.02, A0 + 0.1, 0.2, 0.2, BOWL_BACK)                            # hub
    f0, f1 = A0 + 0.62, A0 + 0.8
    axis_cyl(b, f0, f1, 0.1, 0.1, DARK)                                               # feed body
    axis_cyl(b, f1, f1 + 0.1, 0.09, 0.09, TIP)                                        # glowing tip
    axis_cyl(b, f1 + 0.1, f1 + 0.15, 0.09, 0.05, TIP)
    feed = PIVOT + RD @ Vector((0, f0 + 0.04, 0))
    for k in range(3):                                                                 # three even struts
        t = math.radians(90 + 120 * k)
        strut(b, dish_point(0.9, ar - 0.02, t), feed, 0.07, STRUT)


def build(name="DishAntenna"):
    b = Builder(name)
    base(b)
    yoke(b)
    dish(b)
    ob = b.to_object()
    ob.name = name
    return ob


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    old = bpy.data.objects.get("DishAntenna")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = build()
    os.makedirs(os.path.dirname(out), exist_ok=True)
    export_fbx(out, [ob])
    print("DishAntenna tris=%d -> %s" % (tri_count([ob]), out))
