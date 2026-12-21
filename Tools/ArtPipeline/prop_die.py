"""Die (20): the amber-core die (Design Session #20, K1 "C · Kehribar çekirdek"). Modelled by Claude.
A glowing amber core (a small copy of the Probability Engine's reactor core) held by eight gunmetal corner clamps;
on each side a raised coloured panel (the face texture: dark border, coloured panel, white glyph). Between the panel
edges and the clamps the core shows as amber channels along the twelve edges.
Size 1.1 m like Die_Collider (clamps' outer faces at +-0.55, so the die rests on its clamps; panels 4 cm lower).
Seven material slots = seven submeshes in Unity:
  0..5  face panels in DieBody.FaceDirs order (+X, -X, +Y, -Y, +Z, -Z); DieFaces puts FaceConfig.faceMaterial there
        and drives _EmissionColor per submesh;
  6     body (core + clamps), palette UVs, M_Palette (AmberGlow core is self-lit, palette alpha).
Panel UVs: top quad maps the texture's 0.06..0.94 (the texture's own amber seam stays outside, the model's core gives
it); walls sample the dark border ring. Texture "up" (+v) faces the game camera on the top face (+z) and is +y on the
sides, so a face reads upright when it turns towards the player.
Coordinates are written in Unity space (x right, y up, z forward) and mapped with blender_common.P.
Run inside Blender (MCP: runpy.run_path) or headless: blender -b -P prop_die.py -- <out.fbx>"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy, bmesh
from mathutils import Vector, Matrix
from blender_common import P, AT, swatch_uv, export_fbx, tri_count

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Dice\Die_Standard.fbx")
BLEND = os.path.join(ROOT, r"ArtSource\Dice\Die_Standard.blend")
FACE_TEX = os.path.join(ROOT, r"Assets\_Project\UI\Icons\Faces")

HALF = 0.55          # outer half size (= Die_Collider)
CORE = 0.49          # core half size
CORE_BEVEL = 0.05
PANEL = 0.43         # panel top half width
PANEL_TOP = 0.51     # panel top distance from the centre (clamps stand 4 cm proud)
CLAMP = 0.15         # corner clamp half size; outer faces at HALF
CLAMP_BEVEL = 0.06
UV_IN = 0.06         # panel top samples UV_IN .. 1 - UV_IN
UV_WALL = (0.065, 0.09)   # walls: top edge, bottom edge (inside the dark border ring 0.05..0.11)
CORE_COL = ("AmberGlow", 6)
CLAMP_COL = ("Gunmetal", 6)

# DieBody.FaceDirs order: (outward normal, texture u axis, texture v axis), Unity space
FACES = [
    ((1, 0, 0), (0, 0, 1), (0, 1, 0)),
    ((-1, 0, 0), (0, 0, -1), (0, 1, 0)),
    ((0, 1, 0), (1, 0, 0), (0, 0, 1)),
    ((0, -1, 0), (-1, 0, 0), (0, 0, 1)),
    ((0, 0, 1), (-1, 0, 0), (0, 1, 0)),
    ((0, 0, -1), (1, 0, 0), (0, 1, 0)),
]
SLOTS = ["DieFace_PX", "DieFace_NX", "DieFace_PY", "DieFace_NY", "DieFace_PZ", "DieFace_NZ", "M_Palette"]
BODY = 6
PREVIEW_FACES = ["Fireball", "Blank", "FrostNova", "Blank", "Blank", "ChainLightning"]   # Blender preview only


def U(v):
    return Vector(v)


def _face(bm, uvl, pts_unity, uvs, normal_unity, mat):
    """One polygon from Unity-space points; winding fixed so its Blender normal points along normal_unity."""
    vs = [bm.verts.new(P(*p)) for p in pts_unity]
    f = bm.faces.new(vs)
    f.normal_update()
    if f.normal.dot(P(*normal_unity)) < 0:
        f.normal_flip()
        # normal_flip reverses the loop order; keep each vertex's UV with its vertex
    for l in f.loops:
        i = vs.index(l.vert)
        l[uvl].uv = uvs[i]
    f.material_index = mat
    return f


def _cube(bm, uvl, center, half, bevel, col):
    before = set(bm.faces)
    m = Matrix.Translation(P(*center)) @ Matrix.Diagonal((2 * half, 2 * half, 2 * half, 1.0))
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=m)
    edges = {e for v in res["verts"] for e in v.link_edges}
    bmesh.ops.bevel(bm, geom=list(edges), offset=bevel, segments=1, affect='EDGES', profile=0.5, clamp_overlap=True)
    u, v = swatch_uv(*col)
    for f in bm.faces:
        if f not in before:
            f.material_index = BODY
            for l in f.loops:
                l[uvl].uv = (u, v)


def build():
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    _cube(bm, uvl, (0, 0, 0), CORE, CORE_BEVEL, CORE_COL)
    c = HALF - CLAMP
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                _cube(bm, uvl, (sx * c, sy * c, sz * c), CLAMP, CLAMP_BEVEL, CLAMP_COL)
    t0 = 0.5 - UV_IN
    for slot, (n, u, v) in enumerate(FACES):
        n, u, v = U(n), U(u), U(v)
        corners = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
        top = [n * PANEL_TOP + u * (su * PANEL) + v * (sv * PANEL) for su, sv in corners]
        _face(bm, uvl, top, [(0.5 + su * t0, 0.5 + sv * t0) for su, sv in corners], n, slot)
        depth = n * (PANEL_TOP - CORE + 0.005)
        for k in range(4):
            a, b = corners[k], corners[(k + 1) % 4]
            pa, pb = top[k], top[(k + 1) % 4]
            # the side this edge is on: the axis where a and b agree
            if a[0] == b[0]:
                side, s = 0, a[0]
            else:
                side, s = 1, a[1]
            out = (u if side == 0 else v) * s

            def wall_uv(c_, w):
                q = [0.5 + c_[0] * t0, 0.5 + c_[1] * t0]
                q[side] = 0.5 + s * (0.5 - w)
                return tuple(q)
            pts = [pa, pb, pb - depth, pa - depth]
            uvs = [wall_uv(a, UV_WALL[0]), wall_uv(b, UV_WALL[0]), wall_uv(b, UV_WALL[1]), wall_uv(a, UV_WALL[1])]
            _face(bm, uvl, pts, uvs, out, slot)
    me = bpy.data.meshes.new("Die_Standard")
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = False
    ob = bpy.data.objects.new("Die_Standard", me)
    bpy.context.scene.collection.objects.link(ob)
    for i, name in enumerate(SLOTS):
        me.materials.append(_material(name, i))
    return ob


def _material(name, slot):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    bsdf.inputs['Roughness'].default_value = 0.9
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    path = None
    if slot < BODY:
        path = os.path.join(FACE_TEX, "T_Face_%s.png" % PREVIEW_FACES[slot])
    else:
        path = os.path.join(os.path.dirname(os.path.dirname(HERE)), r"Assets\_Project\Materials\Palette\T_Palette.png")
    if path and os.path.exists(path):
        tex = nt.nodes.new('ShaderNodeTexImage')
        tex.image = bpy.data.images.load(path, check_existing=True)
        if slot == BODY:
            tex.interpolation = 'Closest'
            tex.image.alpha_mode = 'CHANNEL_PACKED'
            mul = nt.nodes.new('ShaderNodeMath')
            mul.operation = 'MULTIPLY'
            mul.inputs[1].default_value = 1.6
            nt.links.new(tex.outputs['Alpha'], mul.inputs[0])
            nt.links.new(tex.outputs['Color'], bsdf.inputs['Emission Color'])
            nt.links.new(mul.outputs[0], bsdf.inputs['Emission Strength'])
        else:
            nt.links.new(tex.outputs['Color'], bsdf.inputs['Emission Color'])
            bsdf.inputs['Emission Strength'].default_value = 0.35
        nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    return m


def report(ob):
    me = ob.data
    flat = sum(len(p.vertices) for p in me.polygons)
    per = [0] * len(SLOTS)
    for p in me.polygons:
        per[p.material_index] += len(p.vertices) - 2
    lo = [min((AT.transposed() @ (ob.matrix_world @ v.co))[i] for v in me.vertices) for i in range(3)]
    hi = [max((AT.transposed() @ (ob.matrix_world @ v.co))[i] for v in me.vertices) for i in range(3)]
    return "Die_Standard tris=%d flat verts=%d tris/slot=%s unity bounds %s..%s" % (
        tri_count([ob]), flat, per, [round(x, 3) for x in lo], [round(x, 3) for x in hi])


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    old = bpy.data.objects.get("Die_Standard")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = build()
    print(report(ob))
    if not globals().get("NO_EXPORT"):
        os.makedirs(os.path.dirname(out), exist_ok=True)
        export_fbx(out, [ob])
        print("-> " + out)
