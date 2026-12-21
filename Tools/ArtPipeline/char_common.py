"""Shared helpers for rigged enemy characters (19), taken from char_infantry.py (which keeps its own copy, unchanged).
- Geometry: rings (rect / circle / diamond) lofted into closed parts, placed by a frame; every part is painted with one
  palette swatch and bound to one bone (rigid skin). Built in Blender space: Z up, the character faces -Y, its left is +X.
- Posing: rotations about the character's axes in degrees (x: +X, y: +Y = back, z: up), converted to bone space;
  "_hips" moves the hips (metres, character axes).
- Clips: each key pose is measured with no action assigned; optionally the posed mesh is lifted so its lowest point
  touches the floor; then every bone is keyed (quaternions, sign-continuous); loops get Cycles modifiers.
- Legs: two-bone IK in the side plane; Gait gives ankle paths (planted foot moves back at the walking speed).
- Export: FBX settings of char_placeholder.py / char_infantry.py, plus a .blend of the rig, body and actions."""
import math, os
import bpy, bmesh
from mathutils import Matrix, Vector, Euler, Quaternion
from blender_common import swatch_uv

IDENT = Matrix.Identity(4)
CLIPS = ("Walk", "Attack", "Hit", "Death")


# ---------------------------------------------------------------- rings and frames
def rect(w, d, ch=0.0, z=0.0, dx=0.0, dy=0.0):
    """Rectangle (w along local x, d along local y) at height z; ch > 0 cuts the corners (octagon)."""
    a, b = w / 2, d / 2
    if ch <= 0:
        pts = [(-a, -b), (a, -b), (a, b), (-a, b)]
    else:
        c = min(ch, 0.45 * min(w, d))
        pts = [(-a + c, -b), (a - c, -b), (a, -b + c), (a, b - c), (a - c, b), (-a + c, b), (-a, b - c), (-a, -b + c)]
    return [(x + dx, y + dy, z) for x, y in pts]


def circle(r, z=0.0, seg=8):
    return [(r * math.cos(2 * math.pi * (j + 0.5) / seg), r * math.sin(2 * math.pi * (j + 0.5) / seg), z)
            for j in range(seg)]


def diamond(w, t, z, dx=0.0):
    return [(w / 2 + dx, 0, z), (dx, t / 2, z), (-w / 2 + dx, 0, z), (dx, -t / 2, z)]


def frame(origin, zdir=(0, 0, 1), xhint=(1, 0, 0)):
    """4x4 placing local coords: local Z along zdir, local X as close as possible to xhint."""
    z = Vector(zdir).normalized()
    x = Vector(xhint)
    x = (x - x.dot(z) * z).normalized()
    y = z.cross(x)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


class Body:
    """One bmesh for the whole character; every part is painted with one palette swatch and bound to one bone."""

    def __init__(self, bones):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.dl = self.bm.verts.layers.deform.verify()
        self.bone_index = {b[0]: i for i, b in enumerate(bones)}

    def loft(self, M, rings, col, bone, cap0=True, cap1=True, close=False):
        """Rings of local points (same count; a single point makes a tip), joined side by side, placed by M.
        close=True also joins the last ring back to the first (a closed tube profile, e.g. a collar), no caps."""
        bm = self.bm
        vr = [[bm.verts.new(M @ Vector(p)) for p in ring] for ring in rings]
        faces = []
        pairs = list(zip(vr, vr[1:])) + ([(vr[-1], vr[0])] if close else [])
        if close:
            cap0 = cap1 = False
        for a, b in pairs:
            n = max(len(a), len(b))
            for j in range(n):
                k = (j + 1) % n
                if len(b) == 1:
                    faces.append(bm.faces.new((a[j], a[k], b[0])))
                elif len(a) == 1:
                    faces.append(bm.faces.new((a[0], b[k], b[j])))
                else:
                    faces.append(bm.faces.new((a[j], a[k], b[k], b[j])))
        if cap0 and len(vr[0]) > 2:
            faces.append(bm.faces.new(vr[0]))
        if cap1 and len(vr[-1]) > 2:
            faces.append(bm.faces.new(list(reversed(vr[-1]))))
        bmesh.ops.recalc_face_normals(bm, faces=faces)
        u, v = swatch_uv(*col)
        gi = self.bone_index[bone]
        for f in faces:
            for lp in f.loops:
                lp[self.uv].uv = (u, v)
                lp.vert[self.dl][gi] = 1.0

    def box(self, center, size, col, bone, ch=0.0, M=None):
        w, d, h = size
        m = (M if M is not None else IDENT) @ Matrix.Translation(Vector(center))
        self.loft(m, [rect(w, d, ch, -h / 2), rect(w, d, ch, h / 2)], col, bone)

    def disc(self, center, axis, r, width, col, bone, seg=6):
        """Short cylinder (joint disc) centred on center, along axis."""
        m = frame(center, axis, (0, 0, 1) if abs(Vector(axis).normalized().z) < 0.9 else (1, 0, 0))
        self.loft(m, [circle(r, -width / 2, seg), circle(r, width / 2, seg)], col, bone)

    def flat_verts(self):
        return sum(len(f.verts) for f in self.bm.faces)

    def to_object(self, name, scene, rig, bones):
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for p in me.polygons:
            p.use_smooth = False
        body = bpy.data.objects.new(name, me)
        scene.collection.objects.link(body)
        for bname, *_ in bones:
            body.vertex_groups.new(name=bname)
        me.materials.append(bpy.data.materials.get("M_Palette") or bpy.data.materials.new("M_Palette"))
        body.parent = rig
        mod = body.modifiers.new("Armature", 'ARMATURE')
        mod.object = rig
        return body


# ---------------------------------------------------------------- scene, rig
def clear_old(names, actions=CLIPS):
    for n in names:
        ob = bpy.data.objects.get(n)
        if ob:
            data = ob.data
            bpy.data.objects.remove(ob, do_unlink=True)
            if data and data.users == 0:
                (bpy.data.meshes if isinstance(data, bpy.types.Mesh) else bpy.data.armatures).remove(data)
    for a in list(bpy.data.actions):
        if a.name.split(".")[0] in actions:
            bpy.data.actions.remove(a)


def build_rig(scene, name, bones):
    arm = bpy.data.armatures.new(name)
    rig = bpy.data.objects.new(name, arm)
    scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    for bname, h, t, parent in bones:
        eb = arm.edit_bones.new(bname)
        eb.head, eb.tail, eb.roll = Vector(h), Vector(t), 0.0
        if parent:
            eb.parent = arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    for pb in rig.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    REST.clear()
    REST.update({b.name: b.matrix_local.to_3x3() for b in rig.data.bones})
    return rig


# ---------------------------------------------------------------- posing
REST = {}


def local_quat(bone, xyz):
    R = REST[bone]
    W = Euler([math.radians(a) for a in xyz], 'XYZ').to_matrix()
    return (R.inverted() @ W @ R).to_quaternion()


def local_vec(bone, v):
    return REST[bone].inverted() @ Vector(v)


def apply_pose(rig, pose, ground):
    for pb in rig.pose.bones:
        pb.rotation_quaternion = local_quat(pb.name, pose.get(pb.name, (0, 0, 0)))
        pb.location = (0, 0, 0)
    rig.pose.bones["hips"].location = local_vec("hips", pose.get("_hips", (0, 0, 0)))
    rig.pose.bones["root"].location = local_vec("root", (0, 0, ground))


def min_z(body, group=None):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = body.evaluated_get(dg)
    me = ev.to_mesh()
    if group is None:
        z = min(v.co.z for v in me.vertices)
    else:
        gi = body.vertex_groups[group].index
        z = min((v.co.z for v in me.vertices if any(g.group == gi for g in v.groups)), default=9.0)
    ev.to_mesh_clear()
    return z


def action_fcurves(act):
    try:
        return list(act.fcurves)
    except AttributeError:
        out = []
        for layer in act.layers:
            for strip in layer.strips:
                for cb in strip.channelbags:
                    out += list(cb.fcurves)
        return out


def make_clip(rig, body, name, frames, loop, keys, report, ground=True):
    """keys: [(frame, pose)]. Each pose is measured first (no action, so nothing overrides it); with ground=True the
    lowest point of the mesh is put on the floor (IK-driven clips pass ground=False: their feet are already placed)."""
    rig.animation_data_create()
    rig.animation_data.action = None
    solved = []
    for f, pose in keys:
        apply_pose(rig, pose, 0.0)
        bpy.context.view_layer.update()
        low = min_z(body)
        dz = -low if ground else 0.0
        feet = (min_z(body, "foot.L") + dz, min_z(body, "foot.R") + dz)
        ankle = rig.pose.bones["foot.L"].head
        solved.append((f, pose, dz))
        report.append("%s f%02d lift %+.3f low %+.3f feet L %.3f R %.3f  ankle.L y %+.3f" %
                      (name, f, dz, low + dz, feet[0], feet[1], ankle.y))
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data.action = act
    prev = {}
    for f, pose, dz in solved:
        apply_pose(rig, pose, dz)
        for pb in rig.pose.bones:
            q = pb.rotation_quaternion.copy()
            if pb.name in prev and prev[pb.name].dot(q) < 0:
                q = Quaternion((-q.w, -q.x, -q.y, -q.z))
                pb.rotation_quaternion = q
            prev[pb.name] = q
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            pb.keyframe_insert("location", frame=f, group=pb.name)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    act.use_cyclic = loop
    if loop:
        for fc in action_fcurves(act):
            fc.modifiers.new('CYCLES')
            fc.update()
    return act


def leg(side, fwd, knee, pitch):
    """fwd: thigh swing forward (deg), knee: shin bend back, pitch: foot's world pitch (+ = toe down)."""
    return {"thigh." + side: (-fwd, 0, 0), "shin." + side: (knee, 0, 0), "foot." + side: (pitch + fwd - knee, 0, 0)}


def leg_ik(side, hip, ankle, pitch, thigh, shin):
    """hip, ankle: (y, z) in the side plane; the knee bends forward. thigh / shin: bone lengths."""
    fy, dn = -(ankle[0] - hip[0]), hip[1] - ankle[1]
    d = min(math.hypot(fy, dn), thigh + shin - 1e-4)
    phi = math.atan2(fy, dn)
    beta = math.acos(max(-1.0, min(1.0, (thigh ** 2 + d * d - shin ** 2) / (2 * thigh * d))))
    kint = math.acos(max(-1.0, min(1.0, (thigh ** 2 + shin ** 2 - d * d) / (2 * thigh * shin))))
    return leg(side, math.degrees(phi + beta), math.degrees(math.pi - kint), pitch)


def swap(name):
    if name.endswith(".L"):
        return name[:-2] + ".R"
    if name.endswith(".R"):
        return name[:-2] + ".L"
    return name


def mirror(pose):
    out = {}
    for k, v in pose.items():
        if k == "_hips":
            out[k] = (-v[0], v[1], v[2])
        else:
            out[swap(k)] = (v[0], -v[1], -v[2])
    return out


def merged(*dicts):
    out = {}
    for d in dicts:
        out.update(d)
    return out


class Gait:
    """Ankle path of one foot over a cycle: planted for `stance` frames (moving back at `speed`, heel strike at the
    start, rolling over the toe at the end), then swung forward with a lift."""

    def __init__(self, speed, frames, stance, lift, heel, toe, sole, strike=8.0, roll=25.0, fps=30):
        self.speed, self.frames, self.stance, self.lift = speed, frames, stance, lift
        self.heel, self.toe, self.sole, self.strike, self.roll, self.fps = heel, toe, sole, strike, roll, fps

    def stance_ankle(self, p):
        s = self.speed * self.stance / self.fps
        y = -s / 2 + self.speed * p / self.fps
        if p < 2 and self.strike > 0:
            a = math.radians(self.strike * (1 - p / 2))
            hy = y + self.heel
            return (hy - self.heel * math.cos(a) + self.sole * math.sin(a),
                    self.heel * math.sin(a) + self.sole * math.cos(a)), -math.degrees(a)
        if p > self.stance - 3 and self.roll > 0:
            b = math.radians(self.roll * (p - (self.stance - 3)) / 3)
            ty = y - self.toe
            return (ty + self.toe * math.cos(b) - self.sole * math.sin(b),
                    self.toe * math.sin(b) + self.sole * math.cos(b)), math.degrees(b)
        return (y, self.sole), 0.0

    def path(self, p):
        p %= self.frames
        if p <= self.stance:
            return self.stance_ankle(p)
        u = (p - self.stance) / (self.frames - self.stance)
        (y0, z0), a0 = self.stance_ankle(self.stance)
        (y1, z1), a1 = self.stance_ankle(0)
        e = 0.5 - 0.5 * math.cos(math.pi * u)
        return (y0 + (y1 - y0) * e, z0 + (z1 - z0) * e + self.lift * math.sin(math.pi * u)), a0 + (a1 - a0) * u


# ---------------------------------------------------------------- export
def export(rig, body, fbx, blend, actions=CLIPS):
    os.makedirs(os.path.dirname(fbx), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             bake_space_transform=False, object_types={'MESH', 'ARMATURE'}, mesh_smooth_type='FACE',
                             use_mesh_modifiers=False, add_leaf_bones=False, primary_bone_axis='Y',
                             secondary_bone_axis='X', use_armature_deform_only=True, bake_anim=True,
                             bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_step=1.0,
                             bake_anim_simplify_factor=0.0, path_mode='STRIP')
    os.makedirs(os.path.dirname(blend), exist_ok=True)
    blocks = {rig, body, rig.data, body.data} | {bpy.data.actions[n] for n in actions if n in bpy.data.actions}
    bpy.data.libraries.write(blend, blocks, fake_user=True)
