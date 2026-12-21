"""Placeholder enemy for the VAT pipeline (16, step 4): a chunky low-poly soldier, rigid-skinned to a tiny rig,
with four actions: Walk (loop), Attack (loop), Hit, Death. Built directly in Blender space (Z up, facing -Y),
exported without bake_space_transform (safer for armatures). Unity receives it facing +z.
Run: python3 char_placeholder.py <out_dir>  ->  Enemy_Placeholder.fbx (+ .blend)"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Matrix, Vector
from blender_common import swatch_uv, reset_scene, tri_count

OUT = sys.argv[-1] if len(sys.argv) > 1 else "."
FPS = 30
reset_scene()
scene = bpy.context.scene
scene.render.fps = FPS

# ---------------- rig ----------------
BONES = [  # name, head, tail, parent
    ("root", (0, 0, 0), (0, 0, 0.2), None),
    ("hips", (0, 0, 0.45), (0, 0, 0.62), "root"),
    ("spine", (0, 0, 0.62), (0, 0, 1.06), "hips"),
    ("head", (0, 0, 1.06), (0, 0, 1.5), "spine"),
    ("arm.L", (0.34, 0, 1.0), (0.34, 0, 0.52), "spine"),
    ("arm.R", (-0.34, 0, 1.0), (-0.34, 0, 0.52), "spine"),
    ("leg.L", (0.13, 0, 0.47), (0.13, 0, 0.02), "hips"),
    ("leg.R", (-0.13, 0, 0.47), (-0.13, 0, 0.02), "hips"),
]
arm_data = bpy.data.armatures.new("Rig")
rig = bpy.data.objects.new("Rig", arm_data)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='EDIT')
for name, h, t, parent in BONES:
    b = arm_data.edit_bones.new(name)
    b.head, b.tail, b.roll = Vector(h), Vector(t), 0.0
    if parent:
        b.parent = arm_data.edit_bones[parent]
bpy.ops.object.mode_set(mode='OBJECT')

# ---------------- mesh (rigid skinning: every part belongs to one bone) ----------------
bm = bmesh.new()
uvl = bm.loops.layers.uv.new("UVMap")
dl = bm.verts.layers.deform.verify()
bone_index = {name: i for i, (name, *_rest) in enumerate(BONES)}


def paint(before, fam, step, bone):
    u, v = swatch_uv(fam, step)
    gi = bone_index[bone]
    for f in bm.faces:
        if f not in before:
            for l in f.loops:
                l[uvl].uv = (u, v)
                l.vert[dl][gi] = 1.0


def box(center, size, fam, step, bone, rot=None):
    before = set(bm.faces)
    m = Matrix.Translation(Vector(center)) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((*size, 1.0))
    bmesh.ops.create_cube(bm, size=1.0, matrix=m)
    paint(before, fam, step, bone)


def cyl(center, r1, r2, depth, fam, step, bone, seg=8, rot=None):
    before = set(bm.faces)
    m = Matrix.Translation(Vector(center)) @ (rot or Matrix.Identity(4))
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r1, radius2=r2, depth=depth, matrix=m)
    paint(before, fam, step, bone)


for s, leg in ((1, "leg.L"), (-1, "leg.R")):
    box((s * 0.13, -0.03, 0.05), (0.2, 0.26, 0.1), "Gunmetal", 5, leg)         # boots
    box((s * 0.13, 0.0, 0.29), (0.17, 0.17, 0.38), "Gunmetal", 8, leg)         # legs
box((0, 0, 0.52), (0.44, 0.28, 0.16), "Hull", 8, "hips")                        # pelvis
box((0, 0, 0.6), (0.47, 0.31, 0.07), "Gunmetal", 6, "hips")                    # belt
box((0, -0.16, 0.6), (0.1, 0.02, 0.06), "VioletGlow", 8, "hips")               # buckle light
box((0, 0, 0.84), (0.5, 0.34, 0.42), "Hull", 11, "spine")                       # torso (light armor)
for s in (1, -1):
    box((s * 0.32, 0, 1.03), (0.2, 0.26, 0.1), "Violet", 10, "spine")           # shoulder pads
for s, arm in ((1, "arm.L"), (-1, "arm.R")):
    box((s * 0.34, 0, 0.8), (0.13, 0.13, 0.38), "Hull", 10, arm)                # arms
    box((s * 0.34, 0, 0.55), (0.15, 0.15, 0.13), "Gunmetal", 7, arm)          # hands
box((0, 0, 1.25), (0.42, 0.38, 0.36), "Hull", 12, "head")                        # head (helmet shell)
box((0, -0.19, 1.27), (0.3, 0.025, 0.07), "VioletGlow", 9, "head")         # visor (front = -Y)
cyl((0, 0, 1.43), 0.25, 0.25, 0.14, "Gunmetal", 6, "head")                     # helmet rim
cyl((0, 0, 1.58), 0.25, 0.02, 0.18, "Hull", 13, "head")                        # helmet top
cyl((-0.34, -0.06, 0.72), 0.035, 0.035, 1.1, "Steel", 8, "arm.R", seg=6)        # energy lance (right hand = -X)
cyl((-0.34, -0.06, 1.36), 0.06, 0.0, 0.18, "VioletGlow", 10, "arm.R", seg=4)    # lance tip
rx = Matrix.Rotation(math.radians(90), 4, 'X')
cyl((0.44, -0.08, 0.78), 0.24, 0.24, 0.06, "Gunmetal", 7, "arm.L", seg=10, rot=rx)  # shield
cyl((0.44, -0.12, 0.78), 0.07, 0.04, 0.05, "Violet", 10, "arm.L", seg=6, rot=rx)  # shield boss

me = bpy.data.meshes.new("Enemy_Placeholder")
bm.to_mesh(me)
bm.free()
for p in me.polygons:
    p.use_smooth = False
body = bpy.data.objects.new("Enemy_Placeholder", me)
scene.collection.objects.link(body)
for name, *_ in BONES:
    body.vertex_groups.new(name=name)
mat = bpy.data.materials.new("M_Palette")
me.materials.append(mat)
body.parent = rig
mod = body.modifiers.new("Armature", 'ARMATURE')
mod.object = rig

# ---------------- animation ----------------
rig.animation_data_create()
pb = rig.pose.bones
for b in pb:
    b.rotation_mode = 'XYZ'


def forward_sign(bone):
    """+1 if a positive X rotation moves the bone tail toward -Y (character's front)."""
    b = pb[bone]
    b.rotation_euler = (0, 0, 0)
    bpy.context.view_layer.update()
    t0 = (rig.matrix_world @ b.tail).copy()
    b.rotation_euler = (0.5, 0, 0)
    bpy.context.view_layer.update()
    t1 = (rig.matrix_world @ b.tail).copy()
    b.rotation_euler = (0, 0, 0)
    bpy.context.view_layer.update()
    return 1.0 if t1.y < t0.y else -1.0


SIGN = {name: forward_sign(name) for name, *_ in BONES}


def key(bone, frame, fwd_deg=0.0, lift=0.0):
    """fwd_deg: swing toward the character's front (+) / back (-). lift: move along the bone (hips bob)."""
    b = pb[bone]
    b.rotation_euler = (math.radians(fwd_deg) * SIGN[bone], 0, 0)
    b.location = (0, lift, 0)
    b.keyframe_insert("rotation_euler", frame=frame)
    b.keyframe_insert("location", frame=frame)


def new_action(name, frames, loop):
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data.action = act
    for b in pb:
        b.rotation_euler = (0, 0, 0)
        b.location = (0, 0, 0)
    for name2, *_ in BONES:          # rest keys at both ends so every bone has curves
        key(name2, 0)
        key(name2, frames)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    act.use_cyclic = loop
    return act


# Walk: 24 frames (0.8 s), legs +-30, arms opposite +-25, hips bob twice
new_action("Walk", 24, True)
for f, a in ((0, 30), (12, -30), (24, 30)):
    key("leg.L", f, a); key("leg.R", f, -a); key("arm.L", f, -a * 0.8); key("arm.R", f, a * 0.8)
for f, z in ((0, 0), (6, 0.04), (12, 0), (18, 0.04), (24, 0)):
    key("hips", f, 0, z)
for f, a in ((0, 4), (12, 4), (24, 4)):
    key("spine", f, a)

# Attack: 30 frames (1.0 s), raise the spear arm back, thrust forward, recover
new_action("Attack", 30, True)
for f, arm, sp in ((0, 0, 0), (10, -140, -10), (15, 50, 18), (19, 45, 15), (30, 0, 0)):
    key("arm.R", f, arm); key("spine", f, sp)
for f, a in ((0, 0), (15, 20), (30, 0)):
    key("arm.L", f, a)
for f in (0, 30):
    key("leg.L", f, 12); key("leg.R", f, -12)

# Hit: 12 frames (0.4 s), recoil backward
new_action("Hit", 12, False)
for f, sp, hd, ar in ((0, 0, 0, 0), (3, -28, -18, 25), (12, 0, 0, 0)):
    key("spine", f, sp); key("head", f, hd); key("arm.L", f, ar); key("arm.R", f, ar)

# Death: 36 frames (1.2 s), topple backward from the feet, small bounce, lie still
new_action("Death", 36, False)
for f, r, lift in ((0, 0, 0), (4, 8, 0), (18, -92, 0.17), (24, -84, 0.2), (30, -90, 0.17), (36, -90, 0.17)):
    key("root", f, r, lift)                      # lift: the back rests on the table instead of sinking into it
for f, a in ((0, 0), (18, 55), (36, 70)):       # arms fly up (toward the front = up when lying on the back)
    key("arm.L", f, a); key("arm.R", f, a * 0.8)
for f, a in ((0, 0), (18, 25), (36, 18)):
    key("leg.L", f, a); key("leg.R", f, a * 0.4)

rig.animation_data.action = bpy.data.actions["Walk"]

os.makedirs(OUT, exist_ok=True)
bpy.ops.object.select_all(action='DESELECT')
rig.select_set(True)
body.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Enemy_Placeholder.fbx"), use_selection=True,
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                         bake_space_transform=False, object_types={'MESH', 'ARMATURE'}, mesh_smooth_type='FACE',
                         use_mesh_modifiers=False, add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
                         use_armature_deform_only=True, bake_anim=True, bake_anim_use_all_actions=True,
                         bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_step=1.0,
                         bake_anim_simplify_factor=0.0, path_mode='STRIP')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Enemy_Placeholder.blend"))
print("signs", SIGN)
print("tris=%d verts=%d actions=%s" % (tri_count([body]), len(me.vertices), [a.name for a in bpy.data.actions]))
