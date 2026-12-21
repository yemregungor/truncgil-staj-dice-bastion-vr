"""Kit 9 (18): Home Moon surface around the outpost: low-poly rocks (new), craters and the beacon mast (as before).
Replaces Env_Surface of Env_HomeMoon01 (env_homemoon01.py), which is switched off in Environment_HomeMoon.
- Rocks: faceted low-poly boulders (jittered icosphere, cut flat top and bottom, flat shaded) instead of the old boxes;
  made directly in Blender without a concept (developer: "Atla, 9 Rocks'a geç"). Same layout as before: the same
  random sequence (seed 181, same draw order) gives the same positions, sizes and colours; the shape jitter uses
  its own generator so it does not move anything.
- Kit 8 Lander is dropped (developer): at (-7.4, 30.0) it was off screen on 20:9 and under the HUD elsewhere.
- The landed cargo boxes are not here any more: they are CargoCrate prefabs in the environment prefab.
- The bottom band (z -8.5 .. -4.3) is left out: since the camera anchors the screen bottom at the reactor (18,
  Kadraj) it is never visible.
Arena coordinates, pivot = arena origin, placed at (0, 0, 0). Ground top GY = -0.65.
35 (Faz 1 açıkları, madde 8; developer approved the list: "Ekleyelim önerilerini de uygulayabilirsin"): the rocks are
rebuilt in the language of the other planets' outer terrain (env_frostmoon_surface.py, env_storm_surface.py): a coarse
faceted boulder (icosphere subdivision 1, light jitter: a few big flat faces instead of the 18 "crumpled paper" ones),
dark Neutral body with a lighter dust cap on top (two tones, read from the camera above instead of a pale blob), a few
small rubble stones beside the bigger ones. Same layout (seed 181, same draw order: same places, sizes and tone steps);
craters and the beacon mast as before.
Run inside Blender (MCP: runpy.run_path) or headless: blender -b -P env_homemoon_surface.py -- <out.fbx>"""
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy, bmesh
from mathutils import Matrix, Vector
from blender_common import Builder, P, export_fbx, tri_count
from outpost_common import C

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Planets\HomeMoon\Surface_HomeMoon.fbx")
GY = -0.65


def crater(b, x, z, r):
    C(b, (x, GY + 0.07, z), r, r * 0.86, 0.14, "Neutral", 6, segments=14)       # rim
    C(b, (x, GY + 0.145, z), r * 0.8, r * 0.8, 0.01, "Neutral", 2, segments=14)  # dark bowl


def faceted(b, centre, sx, sy, sz, yaw, fam, step, subdiv, jitter, shape, top=0.8, bottom=-0.4, tilt=(0.0, 0.0)):
    """Jittered icosphere squashed to (sx, sy, sz) half sizes, cut flat at the top / bottom fractions (as the Frost Moon's)."""
    bm = b.bm
    before = set(bm.faces)
    verts = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)["verts"]
    rot = (Matrix.Rotation(math.radians(yaw), 3, 'Y') @ Matrix.Rotation(math.radians(tilt[0]), 3, 'X') @
           Matrix.Rotation(math.radians(tilt[1]), 3, 'Z'))
    for v in verts:
        u = Vector(v.co) * (1.0 + shape.uniform(-jitter, jitter))
        u = Vector((u.x * sx, min(max(u.y, bottom), top) * sy, u.z * sz))
        v.co = P(*(Vector(centre) + rot @ u))
    new = [f for f in bm.faces if f not in before]
    bmesh.ops.recalc_face_normals(bm, faces=new)
    bmesh.ops.reverse_faces(bm, faces=new)       # Builder.to_object() reverses everything once (mirrored basis)
    b._paint_new(before, fam, step)


BODY = {3: 2, 4: 3, 5: 3, 7: 4}                  # 18's tone step -> dark body (Neutral); the cap is 2 steps lighter


def rock(b, x, z, size, step, yaw, rx, rz, shape):
    """35: boulder in the outer-terrain language: coarse faceted body (Neutral 2-4), lighter dust cap on its flat top,
    1-2 rubble stones beside the bigger ones. Proportions as before (1 : 0.65 : 0.85, random stretch), sunk a little."""
    body = BODY.get(step, 3)
    k = shape.uniform(0.8, 1.2)
    sx, sy, sz = size * 0.5 * k, size * 0.65 * 0.5, size * 0.85 * 0.5 / k
    top = shape.uniform(0.6, 0.78)
    faceted(b, (x, GY + sy * 0.35, z), sx, sy, sz, yaw, "Neutral", body, 1, 0.22, shape, top=top, tilt=(rx, rz))
    # dust cap: a flat lighter slab on the cut top
    faceted(b, (x, GY + sy * (0.35 + top * 0.92), z), sx * 0.72, sy * 0.16, sz * 0.72, yaw + shape.uniform(-20, 20),
            "Neutral", body + 2, 1, 0.12, shape, top=0.9, bottom=0.0, tilt=(rx, rz))
    if size > 0.6:
        for _ in range(shape.randint(1, 2)):
            a = shape.uniform(0, 2 * math.pi)
            r = size * shape.uniform(0.55, 0.75)
            s2 = size * shape.uniform(0.22, 0.34)
            faceted(b, (x + math.cos(a) * r, GY + s2 * 0.12, z + math.sin(a) * r), s2 * 0.5, s2 * 0.32, s2 * 0.42,
                    shape.uniform(0, 360), "Neutral", body, 1, 0.22, shape, top=0.7)


def build(name="Surface_HomeMoon"):
    layout = random.Random(181)                  # same draw order as env_homemoon01.py -> same layout
    shape = random.Random(9181)
    b = Builder(name)
    for (x, z, r) in ((-6.5, 27.8, 1.6), (1.2, 29.5, 2.2), (6.8, 28.2, 1.2), (-2.8, 31.5, 1.4), (9.5, 24.0, 2.0),
                      (-9.8, 21.0, 1.8)):
        crater(b, x, z, r)
    n = 0
    for _ in range(34):
        band = layout.random()
        if band < 0.7:
            x, z = layout.uniform(-9.5, 9.5), layout.uniform(25.8, 33.0)
        elif band < 0.85:
            x, z = layout.uniform(-9.5, 9.5), layout.uniform(-8.5, -4.3)
        else:
            x, z = layout.choice((-1, 1)) * layout.uniform(7.4, 11.0), layout.uniform(0.0, 22.0)
        size = layout.uniform(0.25, 1.1)
        step = layout.choice((3, 4, 5, 7))
        yaw, rx, rz = layout.uniform(0, 360), layout.uniform(-12, 12), layout.uniform(-12, 12)
        if 0.7 <= band < 0.85:
            continue                              # bottom band: never on screen
        rock(b, x, z, size, step, yaw, rx, rz, shape)
        n += 1
    C(b, (8.8, GY + 1.2, 26.4), 0.05, 0.05, 2.4, "Gunmetal", 4, segments=6)                   # beacon mast
    b.box((8.8, GY + 2.45, 26.4), (0.16, 0.16, 0.16), "SignalGlow", 11, bevel=0)
    ob = b.to_object()
    ob.name = name
    print("rocks: %d" % n)
    return ob


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    old = bpy.data.objects.get("Surface_HomeMoon")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = build()
    if not globals().get("NO_EXPORT"):          # 35: preview without writing the FBX
        os.makedirs(os.path.dirname(out), exist_ok=True)
        export_fbx(out, [ob])
    print("Surface_HomeMoon tris=%d -> %s" % (tri_count([ob]), out))
