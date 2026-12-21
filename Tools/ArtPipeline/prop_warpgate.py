"""Kit 2 (18): Warp Gate from the Meshy mesh (smart topology, no texture). Same method as prop_enginereactor.py:
the loose parts are sorted into kinds by their bounding boxes, faces get palette swatch UVs (material M_Palette).
Inside the main frame the top light slot and the glow channels on the pillar sides are found by face position.
Colours follow the reactor's chosen "Sade" scheme (mid-grey panels) with violet glow (swarm / danger colour).
Size 3.8 x 2.8 m (the concept came out square: height squashed, all parts are boxy so nothing distorts badly);
depth follows the width scale (frame ~0.74 m, feet front and back ~1.5 m).
Pivot bottom-centre; in Unity the long axis is X, the model is symmetric front / back.
Run inside Blender (MCP: runpy.run_path) or headless: blender -b -P prop_warpgate.py -- <out.fbx>
Source: ArtSource/Environment/Props/WarpGate/WarpGate_Meshy.blend (mesh "mesh")."""
import json, math, os, sys
from collections import defaultdict
import bpy, bmesh
from mathutils import Vector

ROOT = r"C:\Dev\DiceSiege"
SRC = os.path.join(ROOT, r"ArtSource\Environment\Props\WarpGate\WarpGate_Meshy.blend")
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Props\WarpGate\WarpGate.fbx")
PAL = json.load(open(os.path.join(ROOT, r"Tools\ArtPipeline\palette.json")))
ROW = {f["name"]: f["row"] for f in PAL["families"]}
STEPS = PAL["steps"]; ROWS = len(PAL["families"])

WIDTH, HEIGHT = 3.8, 2.8          # metres

SCHEME = {'frame_up': ('Gunmetal', 6), 'frame_side': ('Gunmetal', 5), 'feet_up': ('Gunmetal', 6), 'feet_side': ('Gunmetal', 5),
          'beam_panel': ('Deck', 7), 'pillar_panel': ('Deck', 7), 'panel_border': ('Gunmetal', 4),
          'liner': ('VioletGlow', 9), 'slot': ('VioletGlow', 9), 'channel': ('VioletGlow', 9), 'portal': ('Violet', 1)}


def swatch_uv(fam, step):
    return ((step + 0.5) / STEPS, 1.0 - (ROW[fam] + 0.5) / ROWS)


def load_raw():
    with bpy.data.libraries.load(SRC, link=False) as (data_from, data_to):
        data_to.meshes = ["mesh"]
    return data_to.meshes[0]


def kind(fs, n_faces_max):
    """Part kind from the island bounding box (Meshy coords: width X +-0.5, depth Y +-0.2, up Z +-0.5)."""
    vs = {v for f in fs for v in f.verts}
    x0 = min(v.co.x for v in vs); x1 = max(v.co.x for v in vs)
    y0 = min(v.co.y for v in vs); y1 = max(v.co.y for v in vs)
    z0 = min(v.co.z for v in vs); z1 = max(v.co.z for v in vs)
    sx, sy, sz = x1 - x0, y1 - y0, z1 - z0
    if len(fs) == n_faces_max: return 'frame'
    if sx > 0.62 and sz > 0.8: return 'liner'
    if sx > 0.55 and sz > 0.75: return 'portal'
    if abs((y0 + y1) / 2) > 0.1 and z1 < -0.3: return 'feet'
    if z0 > 0.3 and sz < 0.2: return 'beam_panel'
    if sx < 0.085 and sz > 0.5: return 'pillar_panel'
    if sx < 0.12 and sz > 0.5: return 'panel_border'
    raise ValueError("unknown part %s" % ((round(sx, 3), round(sy, 3), round(sz, 3), round((x0 + x1) / 2, 3), round(z0, 3)),))


def frame_zone(c, n):
    """Glow faces inside the main frame: the light slot on top of the beam and the channels on the pillar sides."""
    if c.z > 0.47 and abs(c.y) < 0.045 and abs(c.x) < 0.31 and not (n.z > 0.9 and c.z > 0.495): return 'slot'
    if 0.44 < abs(c.x) < 0.475 and abs(c.y) < 0.045 and -0.32 < c.z < 0.3 and abs(n.z) < 0.5: return 'channel'
    return 'frame_up' if n.z > 0.7 else 'frame_side'


def build(name="WarpGate", width=WIDTH, height=HEIGHT):
    me = load_raw(); me.name = name
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); bm.verts.ensure_lookup_table()
    parent = list(range(len(bm.verts)))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]; a = parent[a]
        return a
    for e in bm.edges:
        a, b = find(e.verts[0].index), find(e.verts[1].index)
        if a != b: parent[a] = b
    islands = defaultdict(list)
    for f in bm.faces: islands[find(f.verts[0].index)].append(f)
    nmax = max(len(fs) for fs in islands.values())
    flab = {}
    for fs in islands.values():
        k = kind(fs, nmax)
        for f in fs: flab[f.index] = k
    info = [(flab[f.index], f.calc_center_median(), f.normal.copy()) for f in bm.faces]
    xs = [v.co.x for v in bm.verts]; zs = [v.co.z for v in bm.verts]
    s = width / (max(xs) - min(xs)); zmin = min(zs); hz = height / (max(zs) - zmin)
    for v in bm.verts:
        x, y, z = v.co
        v.co = Vector((x * s, y * s, (z - zmin) * hz))
    uv = bm.loops.layers.uv.new("UVMap")
    for f, (k, c, n) in zip(bm.faces, info):
        if k == 'frame': key = frame_zone(c, n)
        elif k == 'feet': key = 'feet_up' if n.z > 0.7 else 'feet_side'
        else: key = k
        u, w = swatch_uv(*SCHEME[key])
        for lp in f.loops: lp[uv].uv = (u, w)
    bm.to_mesh(me); bm.free()
    for a in list(me.color_attributes): me.color_attributes.remove(a)
    me.materials.clear()
    me.materials.append(bpy.data.materials.get("M_Palette") or bpy.data.materials.new("M_Palette"))
    old = bpy.data.objects.get(name)
    if old: bpy.data.objects.remove(old, do_unlink=True)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def export_fbx(ob, path=OUT):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH'},
                             mesh_smooth_type='FACE', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False,
                             path_mode='STRIP')


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    ob = build()
    export_fbx(ob, out)
    print("WarpGate tris=%d -> %s" % (sum(len(p.vertices) - 2 for p in ob.data.polygons), out))
