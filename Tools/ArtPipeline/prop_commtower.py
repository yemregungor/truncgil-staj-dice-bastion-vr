"""Kit 5 (18): Comm Tower on the top deck, behind the back wall on the left. Modelled by Claude in Blender from the
developer's concept (ArtSource/Environment/Props/CommTower/CommTower_Concept.png: a box with corner pillars,
chamfered caps and feet, two white-cyan window slots, a recessed lower panel, light grey side panels and roof,
one mast with a beacon), with the two problems Claude raised fixed (developer: "sen bu sorunları çözerek üret"):
1. It read as a crate, not a tower -> two storeys: the concept box as the lower storey (2.1 m) and a narrower
   upper storey set back on its roof, the mast on top; thin white-cyan light strips run up the two front pillars.
2. Its identity sat on top, where the HUD strip covers it on 16:9 / 18:9 -> the windows sit in the band that is
   visible on every aspect ratio (about 0.5 .. 2.2 m above the deck; below it the back wall hides the front,
   above it the HUD). On 19.5:9 / 20:9 the upper storey, mast and beacon are visible too.
Size 2.3 x 4.1 x 2.1 m (footprint as the placeholder, 2.2 x 2.0), pivot bottom centre, front (camera side) = -z.
Placed at (-4.2, -0.25, 24.3) (deck top). Glow SignalGlow (white-cyan, palette row "lamps, screens").
Coordinates are Unity space via blender_common.Builder (x right, y up, z forward).
Run inside Blender (MCP: runpy.run_path) or headless: blender -b -P prop_commtower.py -- <out.fbx>"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy, bmesh
from blender_common import Builder, P, export_fbx, tri_count

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Props\CommTower\CommTower.fbx")

PILLAR = ("Gunmetal", 6)
CAPS = ("Gunmetal", 7)
CORE = ("Gunmetal", 4)
BEAM = ("Gunmetal", 6)
LEDGE = ("Gunmetal", 8)
FRAME = ("Gunmetal", 2)       # window frames
DOOR_FRAME = ("Gunmetal", 6)
DOOR = ("Gunmetal", 3)
LIGHT = ("Deck", 9)           # light grey side panels and roofs
RIB = ("Deck", 10)
WINDOW = ("SignalGlow", 8)
STRIP = ("SignalGlow", 6)
BEACON = ("SignalGlow", 11)

H1 = 2.1                      # lower storey height
PX, PZ = 0.92, 0.82           # corner pillar centres
UZ = 0.2                      # upper storey centre (set back)


def box(b, x0, x1, y0, y1, z0, z1, col, bevel=0.0):
    b.box(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), *col, bevel=bevel)


def cyl(b, y0, y1, r0, r1, col, x=0.0, z=0.0, seg=10):
    b.cyl((x, (y0 + y1) / 2, z), r0, y1 - y0, *col, segments=seg, radius_top=r1)


def chamfered(w, h, c):
    a, e = w / 2, h / 2
    return [(-a + c, -e), (a - c, -e), (a, -e + c), (a, e - c), (a - c, e), (-a + c, e), (-a, e - c), (-a, -e + c)]


def plate(b, pts, cx, cy, z_front, z_back, col):
    """Flat plate on a camera-facing (-z) face: outline pts around (cx, cy), extruded z_front .. z_back."""
    bm = b.bm
    before = set(bm.faces)
    fr = [bm.verts.new(P(cx + x, cy + y, z_front)) for x, y in pts]
    bk = [bm.verts.new(P(cx + x, cy + y, z_back)) for x, y in pts]
    n = len(pts)
    faces = [bm.faces.new(fr), bm.faces.new(list(reversed(bk)))]
    for i in range(n):
        j = (i + 1) % n
        faces.append(bm.faces.new((fr[i], bk[i], bk[j], fr[j])))
    bmesh.ops.triangulate(bm, faces=faces[:2])
    new = [f for f in bm.faces if f not in before]
    bmesh.ops.recalc_face_normals(bm, faces=new)
    bmesh.ops.reverse_faces(bm, faces=new)       # Builder.to_object() reverses everything once (mirrored basis)
    b._paint_new(before, *col)


def window(b, cy, w, z_face):
    box(b, -w / 2, w / 2, cy - 0.13, cy + 0.13, z_face - 0.02, z_face, FRAME)
    box(b, -w / 2 + 0.06, w / 2 - 0.06, cy - 0.08, cy + 0.08, z_face - 0.03, z_face - 0.02, WINDOW)


def lower(b):
    for sx in (-1, 1):
        for sz in (-1, 1):
            x, z = sx * PX, sz * PZ
            front = sz < 0
            box(b, x - 0.18, x + 0.18, 0.0, H1, z - 0.18, z + 0.18, PILLAR, bevel=0.03 if front else 0)
            box(b, x - 0.23, x + 0.23, 0.0, 0.26, z - 0.23, z + 0.23, CAPS, bevel=0.05 if front else 0)       # foot
            box(b, x - 0.23, x + 0.23, H1 - 0.32, H1, z - 0.23, z + 0.23, CAPS, bevel=0.06)                   # cap
    box(b, -PX, PX, 0.1, 1.95, -PZ, PZ, CORE)                                                                   # core
    for sz in (-1, 1):                                                                                          # frame beams
        z0, z1 = sorted((sz * (PZ + 0.18), sz * (PZ - 0.08)))                                                   # outer face flush with pillars
        box(b, -0.7, 0.7, H1 - 0.28, H1 - 0.02, z0, z1, BEAM, bevel=0.025 if sz < 0 else 0)
        box(b, -0.7, 0.7, 0.0, 0.26, z0, z1, BEAM)
    for sx in (-1, 1):
        box(b, sx * PX - 0.13, sx * PX + 0.13, H1 - 0.28, H1 - 0.02, -0.6, 0.6, BEAM)
        box(b, sx * PX - 0.13, sx * PX + 0.13, 0.0, 0.26, -0.6, 0.6, BEAM)
        box(b, *sorted((sx * PX, sx * (PX + 0.025))), 0.3, 1.78, -0.62, 0.62, LIGHT)                         # side panel
        box(b, *sorted((sx * PX, sx * (PX + 0.05))), 0.98, 1.1, -0.62, 0.62, RIB)
    box(b, -0.78, 0.78, 1.95, 2.03, -0.7, 0.7, LIGHT)                                                           # lower roof
    zf = -PZ                                                                                                     # core front
    window(b, 1.62, 1.2, zf)
    window(b, 1.28, 1.2, zf)
    box(b, -0.74, 0.74, 1.01, 1.11, zf - 0.09, zf + 0.01, LEDGE, bevel=0.02)
    plate(b, chamfered(1.2, 0.72, 0.1), 0, 0.62, zf - 0.012, zf + 0.01, DOOR_FRAME)
    plate(b, chamfered(1.06, 0.58, 0.08), 0, 0.62, zf - 0.02, zf - 0.008, DOOR)
    for sx in (-1, 1):                                                                                           # pillar light strips
        box(b, sx * PX - 0.03, sx * PX + 0.03, 0.4, 1.7, -PZ - 0.188, -PZ - 0.178, STRIP)


def upper(b):
    y0, y1 = 2.03, 2.8
    x, z0, z1 = 0.6, UZ - 0.57, UZ + 0.57
    box(b, -x, x, y0, y1, z0, z1, CORE)
    for sx in (-1, 1):
        for sz, zz in ((-1, z0), (1, z1)):
            box(b, sx * x - 0.12, sx * x + 0.12, y0, y1, zz - 0.12, zz + 0.12, PILLAR, bevel=0.025 if sz < 0 else 0)
        box(b, *sorted((sx * x, sx * (x + 0.02))), 2.12, 2.72, z0 + 0.15, z1 - 0.15, LIGHT)
    box(b, -0.76, 0.76, y1, y1 + 0.14, UZ - 0.72, UZ + 0.72, CAPS, bevel=0.04)                                # roof slab
    box(b, -0.6, 0.6, y1 + 0.14, y1 + 0.17, UZ - 0.56, UZ + 0.56, LIGHT)                                       # roof plate
    window(b, 2.44, 0.96, z0)
    # antenna: puck, mast, collar, beacon
    top = y1 + 0.17
    cyl(b, top, top + 0.1, 0.2, 0.2, CAPS, z=UZ)
    cyl(b, top + 0.1, top + 0.85, 0.07, 0.07, PILLAR, z=UZ, seg=8)
    cyl(b, top + 0.85, top + 0.93, 0.13, 0.13, CORE, z=UZ)
    cyl(b, top + 0.93, top + 1.05, 0.11, 0.11, BEACON, z=UZ)
    cyl(b, top + 1.05, top + 1.12, 0.11, 0.05, BEACON, z=UZ)


def build(name="CommTower"):
    b = Builder(name)
    lower(b)
    upper(b)
    ob = b.to_object()
    ob.name = name
    return ob


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    old = bpy.data.objects.get("CommTower")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = build()
    os.makedirs(os.path.dirname(out), exist_ok=True)
    export_fbx(out, [ob])
    print("CommTower tris=%d -> %s" % (tri_count([ob]), out))
