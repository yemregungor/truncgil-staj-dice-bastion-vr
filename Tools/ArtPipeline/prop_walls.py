"""Kit 4 (18): arena walls (the two side walls and the back wall around the planet floor). Modelled by Claude in
Blender from the developer's concept (ArtSource/Environment/Props/Walls/Walls_Concept.png): heavy cap, gunmetal body,
mid-grey notched panels, a glowing amber band under the cap, pillars at the joints with small amber lamps on top.
Same language as the Engine Reactor / Warp Gate / Barrier ("Sade").

Built in ARENA coordinates (pivot = arena origin, placed at 0,0,0), fitted to the gameplay colliders that stay in
the scene: inner faces flush at x = +-5.0 (side) and z = 22.0 (back), thickness 0.4, cap top y = 1.2.
Nothing sticks into the play field except the back-wall pillars (4 cm, next to the gate and in the corners).

The game camera is orthographic, pitched 50 degrees, looking straight up the arena (no yaw), so:
- the inner faces of the SIDE walls are seen exactly edge-on: only their top is visible. The concept's under-cap
  band would be invisible there, so on the side walls the amber line runs along the top of the cap, inner edge;
  no panels on the side walls.
- the BACK wall's front face (facing the camera) gets the concept as drawn: plinth, recessed body with two notched
  panels per side, glowing band under the cap. The Warp Gate covers the middle (|x| < 1.9).
- lamps glow on top (no dark lid as in the concept) so they read from above, like the Barrier post tops.
Cap Gunmetal 9 (lighter than the Barrier's 6) so the walls still frame the dark floor from above.
Coordinates are Unity space via blender_common.Builder (x right, y up, z forward = toward the gate).
Run inside Blender (MCP: runpy.run_path) or headless: blender -b -P prop_walls.py -- <out.fbx>"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy, bmesh
from blender_common import Builder, P, export_fbx, tri_count

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Props\Walls\Walls.fbx")

X_IN, Z_IN = 5.0, 22.0        # inner faces (side walls at +-X_IN, back wall at Z_IN), = collider faces
T = 0.4                       # wall thickness (collider)
Z_END = -1.3                  # camera-side end of the side walls
Y_BOT, Y_TOP = -0.4, 1.2      # below the floor .. collider top
Y_CAP = 1.04                  # cap bottom (cap 1.04 .. 1.2)
GATE_PILLAR_X = 2.15          # pillars framing the Warp Gate (gate |x| <= 1.9)
SIDE_PILLARS_Z = [-1.05, 2.2, 5.533, 8.867, 12.2, 15.533, 18.867]   # 2.2 = where the Barrier meets the wall
CORNER_Z = 22.23

BODY = ("Gunmetal", 6)
PLINTH = ("Gunmetal", 5)
PILLAR = ("Gunmetal", 7)
CAP = ("Gunmetal", 9)
PEDESTAL = ("Gunmetal", 6)
PANEL = ("Deck", 7)
BORDER = ("Gunmetal", 4)
GLOW = ("AmberGlow", 7)


def span(a0, a1):
    return (a0 + a1) / 2, a1 - a0


def box(b, x0, x1, y0, y1, z0, z1, col, bevel=0.0):
    (xc, xl), (yc, yl), (zc, zl) = span(x0, x1), span(y0, y1), span(z0, z1)
    b.box((xc, yc, zc), (xl, yl, zl), *col, bevel=bevel)


def notched(w, h, mid, notch, diag, chamfer):
    """Concept panel outline (2D, centred): chamfered corners, the middle third pinched in at top and bottom."""
    a, c = w / 2, h / 2
    m = mid / 2
    return [(-a + chamfer, -c), (-m - diag, -c), (-m, -c + notch), (m, -c + notch), (m + diag, -c), (a - chamfer, -c),
            (a, -c + chamfer), (a, c - chamfer), (a - chamfer, c), (m + diag, c), (m, c - notch), (-m, c - notch),
            (-m - diag, c), (-a + chamfer, c), (-a, c - chamfer), (-a, -c + chamfer)]


def prism(b, pts, cx, cy, z_front, z_back, col):
    """Flat plate on the back wall's front face: outline pts (x, y around cx, cy) extruded from z_front to z_back."""
    bm = b.bm
    before = set(bm.faces)
    fr = [bm.verts.new(P(cx + x, cy + y, z_front)) for x, y in pts]
    bk = [bm.verts.new(P(cx + x, cy + y, z_back)) for x, y in pts]
    n = len(pts)
    faces = [bm.faces.new(fr), bm.faces.new(list(reversed(bk)))]
    for i in range(n):
        j = (i + 1) % n
        faces.append(bm.faces.new((fr[i], bk[i], bk[j], fr[j])))
    tri = bmesh.ops.triangulate(bm, faces=faces[:2])["faces"]
    new = [f for f in bm.faces if f not in before]
    bmesh.ops.recalc_face_normals(bm, faces=new)
    bmesh.ops.reverse_faces(bm, faces=new)       # Builder.to_object() reverses everything once (mirrored basis)
    b._paint_new(before, *col)


def lamp(b, x, z):
    """Pedestal + glowing lamp on a pillar cap (cap top y 1.26)."""
    box(b, x - 0.14, x + 0.14, 1.26, 1.31, z - 0.14, z + 0.14, PEDESTAL, bevel=0.012)
    box(b, x - 0.09, x + 0.09, 1.31, 1.45, z - 0.09, z + 0.09, GLOW)


def slot(b, x, y0, y1, z_face):
    """Vertical lit-grey slot on a pillar's camera-facing side (z_face = that face)."""
    box(b, x - 0.085, x + 0.085, y0 - 0.025, y1 + 0.025, z_face - 0.006, z_face, BORDER)
    box(b, x - 0.06, x + 0.06, y0, y1, z_face - 0.011, z_face - 0.004, PANEL)


def side_wall(b, s):
    """s = -1 left, +1 right. x0 = inner face, x1 = outer face (mirrored with s)."""
    def X(a, c):                      # inner-relative range -> sorted world x
        u, v = s * (X_IN + a), s * (X_IN + c)
        return min(u, v), max(u, v)
    box(b, *X(0, T), Y_BOT, Y_CAP, Z_END, Z_IN + T, BODY)                                   # body
    box(b, *X(0, T + 0.06), Y_CAP, Y_TOP, Z_END, Z_IN + T, CAP, bevel=0.025)               # cap (overhang outward)
    pz = SIDE_PILLARS_Z + [CORNER_Z]
    for k, z in enumerate(SIDE_PILLARS_Z):
        z0, z1 = z + 0.25, pz[k + 1] - (0.29 if k + 1 == len(SIDE_PILLARS_Z) else 0.25)
        box(b, *X(0.03, 0.10), Y_TOP, Y_TOP + 0.006, z0 + 0.04, z1 - 0.04, GLOW)            # amber line on the cap
        box(b, *X(0, 0.46), Y_BOT, 1.1, z - 0.25, z + 0.25, PILLAR, bevel=0.03)             # pillar (hidden under the cap outside)
        box(b, *X(0, 0.5), 1.1, 1.26, z - 0.28, z + 0.28, CAP, bevel=0.03)                  # pillar cap
        lamp(b, s * (X_IN + 0.23), z)
    xe = s * (X_IN + 0.23)
    slot(b, xe, 0.2, 0.85, Z_END)                                                           # camera-side end pillar
    # corner pillar (shared with the back wall, sticks 4 cm into the arena on the back side)
    box(b, *X(0, 0.46), Y_BOT, 1.1, Z_IN - 0.04, Z_IN + 0.5, PILLAR, bevel=0.03)
    box(b, *X(0, 0.5), 1.1, 1.26, Z_IN - 0.06, Z_IN + 0.52, CAP, bevel=0.03)
    lamp(b, xe, CORNER_Z)
    slot(b, xe, 0.2, 0.85, Z_IN - 0.04)


def back_wall(b):
    zf = Z_IN + 0.05                                                                        # recessed body face
    box(b, -X_IN - T, X_IN + T, Y_BOT, Y_CAP, zf, Z_IN + T, BODY)                           # body
    box(b, -X_IN, X_IN, Y_BOT, 0.14, Z_IN, Z_IN + T + 0.04, PLINTH, bevel=0.025)            # plinth (flush)
    box(b, -X_IN, X_IN, 0.96, Y_CAP, zf - 0.015, zf + 0.01, GLOW)                           # glowing band under the cap
    box(b, -X_IN, X_IN, Y_CAP, Y_TOP, Z_IN - 0.01, Z_IN + T + 0.06, CAP, bevel=0.025)       # cap
    for s in (-1, 1):
        x = s * GATE_PILLAR_X                                                               # pillars framing the gate
        box(b, x - 0.22, x + 0.22, Y_BOT, 1.1, Z_IN - 0.04, Z_IN + T, PILLAR, bevel=0.03)
        box(b, x - 0.24, x + 0.24, 1.1, 1.26, Z_IN - 0.06, Z_IN + T + 0.04, CAP, bevel=0.03)
        lamp(b, x, Z_IN + 0.18)
        slot(b, x, 0.2, 0.85, Z_IN - 0.04)
        # two notched panels between the gate pillar and the corner pillar
        a0, a1 = GATE_PILLAR_X + 0.22, X_IN
        w = (a1 - a0 - 0.12 * 3) / 2
        for i in range(2):
            cx = s * (a0 + 0.12 + w / 2 + i * (w + 0.12))
            prism(b, notched(w + 0.05, 0.55, 0.36, 0.07, 0.07, 0.08), cx, 0.55, zf - 0.006, zf + 0.004, BORDER)
            prism(b, notched(w, 0.50, 0.36, 0.07, 0.07, 0.07), cx, 0.55, zf - 0.010, zf - 0.002, PANEL)


def build(name="Walls"):
    b = Builder(name)
    for s in (-1, 1):
        side_wall(b, s)
    back_wall(b)
    ob = b.to_object()
    ob.name = name
    return ob


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    old = bpy.data.objects.get("Walls")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = build()
    os.makedirs(os.path.dirname(out), exist_ok=True)
    export_fbx(out, [ob])
    print("Walls tris=%d -> %s" % (tri_count([ob]), out))
