"""Kit 1 (18): Engine Reactor from the Meshy mesh. Meshy output has no UVs, material or texture; this script
paints it with the palette itself. The 38 loose parts are sorted into 14 kinds by their bounding boxes and each
face gets a palette swatch UV (material M_Palette). Tower faces are split by height, radius and normal.
Chosen variant (developer, 30.09): "B · Sade" = 9.6 x 2.6 x 2.2 m, body depth squashed, core group 72 %,
mid-grey panels, amber glow AmberGlow 7.
Pivot bottom-centre; in Unity the long axis is X and the front face is +Z.
Run inside Blender (MCP: exec(open(path).read())) or headless: blender -b -P prop_enginereactor.py -- <out.fbx>
Source: ArtSource/Environment/Props/EngineReactor/EngineReactor_Meshy.blend (object "mesh_node")."""
import json, math, os, sys
from collections import defaultdict
import bpy, bmesh
from mathutils import Vector

ROOT = r"C:\Dev\DiceSiege"
SRC = os.path.join(ROOT, r"ArtSource\Environment\Props\EngineReactor\EngineReactor_Meshy.blend")
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Props\EngineReactor\EngineReactor.fbx")
PAL = json.load(open(os.path.join(ROOT, r"Tools\ArtPipeline\palette.json")))
ROW = {f["name"]: f["row"] for f in PAL["families"]}
STEPS = PAL["steps"]; ROWS = len(PAL["families"])

LENGTH, DEPTH, HEIGHT, CORE_XY = 9.6, 2.6, 2.2, 0.72     # variant B (metres, core group scale)
RAW_DEPTH = 0.508                                         # Meshy mesh depth when its length is 1.0
BODY = {'shell', 'plate', 'skirt', 'band', 'strap', 'end'}
COREGRP = {'core', 'ring', 'ringbase', 'clamp', 'notch', 'connector'}

SCHEMES = {
    # chosen
    "Muted": {'shell_up': ('Gunmetal', 6), 'shell_side': ('Gunmetal', 5), 'plate': ('Gunmetal', 3), 'skirt': ('Gunmetal', 3),
              'end': ('Gunmetal', 5), 'band': ('Deck', 7), 'strap': ('Gunmetal', 8), 'core': ('AmberGlow', 7),
              'ring': ('Gunmetal', 8), 'ringbase': ('Gunmetal', 3), 'clamp': ('Deck', 6), 'notch': ('Deck', 4),
              'connector': ('Deck', 5), 'conduit': ('AmberGlow', 7), 't_body': ('Gunmetal', 4), 't_down': ('Gunmetal', 3),
              't_shoulder': ('Gunmetal', 6), 't_band': ('AmberGlow', 6), 't_rim': ('Gunmetal', 8), 't_down_rim': ('Gunmetal', 5),
              't_inner': ('AmberGlow', 7)},
    # tried, kept for reference: light panels + copper tower mouths
    "Concept": {'shell_up': ('Gunmetal', 6), 'shell_side': ('Gunmetal', 5), 'plate': ('Gunmetal', 3), 'skirt': ('Gunmetal', 3),
                'end': ('Gunmetal', 5), 'band': ('Hull', 10), 'strap': ('Deck', 8), 'core': ('AmberGlow', 7),
                'ring': ('Gunmetal', 7), 'ringbase': ('Gunmetal', 3), 'clamp': ('Hull', 7), 'notch': ('Hull', 5),
                'connector': ('Hull', 6), 'conduit': ('AmberGlow', 7), 't_body': ('Gunmetal', 4), 't_down': ('Gunmetal', 3),
                't_shoulder': ('Gunmetal', 6), 't_band': ('AmberGlow', 6), 't_rim': ('Copper', 9), 't_down_rim': ('Copper', 6),
                't_inner': ('AmberGlow', 7)},
}


def swatch_uv(fam, step):
    return ((step + 0.5) / STEPS, 1.0 - (ROW[fam] + 0.5) / ROWS)


def load_raw():
    with bpy.data.libraries.load(SRC, link=False) as (data_from, data_to):
        data_to.meshes = ["mesh"]
    return data_to.meshes[0]


def kind(fs):
    """Part kind from the island bounding box (Meshy coords: length Y +-0.5, depth X +-0.254, up Z)."""
    vs = {v for f in fs for v in f.verts}
    x0 = min(v.co.x for v in vs); x1 = max(v.co.x for v in vs)
    y0 = min(v.co.y for v in vs); y1 = max(v.co.y for v in vs)
    z0 = min(v.co.z for v in vs); z1 = max(v.co.z for v in vs)
    sx, sy, sz = x1 - x0, y1 - y0, z1 - z0
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    central = abs(cx) < 0.02 and abs(cy) < 0.02
    if z0 > 0.07: return 'notch'
    if central and 0.15 < sx < 0.25 and sz > 0.2: return 'core'
    if central and 0.28 < sx < 0.33 and sz < 0.03: return 'ring'
    if central and 0.34 < sx < 0.40 and sz < 0.05: return 'ringbase'
    if sx < 0.07 and sy < 0.07 and sz > 0.2: return 'clamp'
    if sx < 0.03 and sy > 0.2: return 'conduit'
    if len(fs) > 200 and abs(cy) > 0.3: return 'tower'
    if sy > 0.9 and z1 > -0.02: return 'shell'
    if sy > 0.9: return 'plate'
    if sx > 0.5 and sz < 0.05: return 'skirt'
    if 0.15 < sx < 0.19 and 0.18 < abs(cy) < 0.34: return 'band'
    if abs(cy) < 0.06 and abs(cx) > 0.1 and sx > 0.1: return 'strap'
    if abs(cy) > 0.33 and sz > 0.12: return 'end'
    if max(sx, sy) < 0.1 and math.hypot(cx, cy) < 0.2: return 'connector'
    raise ValueError("unknown part %s" % ((round(sx, 3), round(sy, 3), round(sz, 3), round(cx, 3), round(cy, 3)),))


def tower_zone(c, n, tc):
    r = math.hypot(c.x - tc[0], c.y - tc[1])
    if n.z < -0.7: return 'down_rim' if c.z > 0.075 else 'down'
    if c.z < 0.06: return 'body'
    if c.z < 0.075: return 'shoulder' if n.z > 0.7 else 'band'
    if n.z > 0.7: return 'inner' if r < 0.04 else 'rim'
    radial = (c.x - tc[0]) * n.x + (c.y - tc[1]) * n.y
    return 'inner' if radial < 0 else 'rim'


def build(name="EngineReactor", scheme="Muted", length=LENGTH, depth=DEPTH, height=HEIGHT, core_xy=CORE_XY):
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
    flab, vlab = {}, {}
    for fs in islands.values():
        k = kind(fs)
        for f in fs:
            flab[f.index] = k
            for v in f.verts: vlab[v.index] = k
    info = [(flab[f.index], f.calc_center_median(), f.normal.copy()) for f in bm.faces]
    tcent = {}
    for sgn in (1, -1):
        cs = [c for (k, c, n) in info if k == 'tower' and c.y * sgn > 0]
        tcent[sgn] = (sum(c.x for c in cs) / len(cs), sum(c.y for c in cs) / len(cs))
    s_body = (depth / length) / RAW_DEPTH
    zmin = min(v.co.z for v in bm.verts); zmax = max(v.co.z for v in bm.verts)
    hz = (height / length) / (zmax - zmin)
    for v in bm.verts:
        x, y, z = v.co
        k = vlab[v.index]
        if k in BODY: x *= s_body
        elif k in COREGRP: x, y = x * core_xy, y * core_xy
        v.co = Vector((y * length, -x * length, (z - zmin) * hz * length))   # Meshy length Y -> Blender X
    uv = bm.loops.layers.uv.new("UVMap")
    S = SCHEMES[scheme]
    for f, (k, c, n) in zip(bm.faces, info):
        if k == 'shell': key = 'shell_up' if n.z > 0.7 else 'shell_side'
        elif k == 'tower': key = 't_' + tower_zone(c, n, tcent[1 if c.y > 0 else -1])
        else: key = k
        u, w = swatch_uv(*S[key])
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
    print("EngineReactor tris=%d -> %s" % (sum(len(p.vertices) - 2 for p in ob.data.polygons), out))
