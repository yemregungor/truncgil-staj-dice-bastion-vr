"""Infantry enemy (19). Modelled by Claude in Blender from the developer's concept (ArtSource/Enemies/Infantry/
Infantry_Front.png, _Left.png, _Back.png): light armour plates, gunmetal joints, a violet crest stripe, a glowing violet
T-visor, a glowing violet blade in place of the right hand, a round shield with a violet rim on the left forearm.
Proportions follow the developer's Meshy model (Infantry_Meshy.blend, 1.0 m tall; x1.6 here).
Why rebuilt instead of using the Meshy mesh (developer: "sen hallet"): the Meshy mesh is 3117 triangles in 52 parts,
9293 vertices when flat shaded = 4.5x the VAT limit (2048 vertices, VatBaker); decimating it to fit crumpled the plates,
and Meshy had lost the blade and the shield. Built from plates it stays under the limit and paints cleanly.
Rig: 14 bones, every part rigid on one bone. Animations keyed here: Walk 24 f loop, Attack 30 f loop, Hit 12 f,
Death 36 f (30 fps). Poses are written as rotations about the character's axes (x: +X = its left, y: +Y = back,
z: up) and converted to bone space; the feet (and the body in Death) are put on the floor by measuring the posed mesh.
Built in Blender space (Z up, facing -Y) like char_placeholder.py; Unity receives it facing +z.
Run inside Blender (MCP: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds).
Writes Infantry.fbx (Unity) and Infantry.blend (ArtSource)."""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy, bmesh
from mathutils import Matrix, Vector, Euler, Quaternion
from blender_common import swatch_uv

ROOT = r"C:\Dev\DiceSiege"
OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\Infantry\Infantry.fbx")
OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\Infantry\Infantry.blend")
NAME = "Infantry"
SCENE = "Infantry"
FPS = 30
VAT_LIMIT = 2048

HELMET = ("Hull", 12)
PLATE = ("Hull", 11)
PLATE_LO = ("Hull", 10)
JOINT = ("Gunmetal", 6)
CORE = ("Gunmetal", 4)
GRIP = ("Gunmetal", 7)          # fist, feet, ear discs
ACCENT = ("Violet", 9)          # crest stripe, shield rim
VISOR = ("VioletGlow", 10)
BLADE = ("VioletGlow", 11)

# ---------------------------------------------------------------- rig
L_ARM = (((0.37, 0.0, 1.07), (0.41, 0.0, 0.80)), ((0.41, 0.0, 0.80), (0.44, 0.0, 0.54)))
L_LEG = (((0.14, 0.0, 0.64), (0.16, 0.0, 0.35)), ((0.16, 0.0, 0.35), (0.17, 0.0, 0.09)),
         ((0.17, 0.0, 0.09), (0.17, -0.14, 0.03)))


def mx(p, s):
    return (p[0] * s, p[1], p[2])


BONES = [("root", (0, 0, 0), (0, 0, 0.2), None),
         ("hips", (0, 0, 0.64), (0, 0, 0.80), "root"),
         ("spine", (0, 0, 0.80), (0, 0, 1.16), "hips"),
         ("head", (0, 0, 1.18), (0, 0, 1.58), "spine")]
for _side, _s in (("L", 1), ("R", -1)):
    (_ua, _ub), (_fa, _fb) = L_ARM
    BONES += [("upperarm." + _side, mx(_ua, _s), mx(_ub, _s), "spine"),
              ("forearm." + _side, mx(_fa, _s), mx(_fb, _s), "upperarm." + _side)]
    (_ta, _tb), (_sa, _sb), (_ka, _kb) = L_LEG
    BONES += [("thigh." + _side, mx(_ta, _s), mx(_tb, _s), "hips"),
              ("shin." + _side, mx(_sa, _s), mx(_sb, _s), "thigh." + _side),
              ("foot." + _side, mx(_ka, _s), mx(_kb, _s), "shin." + _side)]
JOINTS = {name: (Vector(h), Vector(t)) for name, h, t, _p in BONES}


# ---------------------------------------------------------------- geometry helpers (Blender space)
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


def diamond(w, t, z):
    return [(w / 2, 0, z), (0, t / 2, z), (-w / 2, 0, z), (0, -t / 2, z)]


def frame(origin, zdir=(0, 0, 1), xhint=(1, 0, 0)):
    """4x4 placing local coords: local Z along zdir, local X as close as possible to xhint."""
    z = Vector(zdir).normalized()
    x = Vector(xhint)
    x = (x - x.dot(z) * z).normalized()
    y = z.cross(x)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


IDENT = Matrix.Identity(4)


class Body:
    """One bmesh for the whole character; every part is painted with one palette swatch and bound to one bone."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.dl = self.bm.verts.layers.deform.verify()
        self.bone_index = {b[0]: i for i, b in enumerate(BONES)}

    def loft(self, M, rings, col, bone, cap0=True, cap1=True):
        """Rings of local points (same count; a single point makes a tip), joined side by side, placed by M."""
        bm = self.bm
        vr = [[bm.verts.new(M @ Vector(p)) for p in ring] for ring in rings]
        faces = []
        for a, b in zip(vr, vr[1:]):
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

    def flat_verts(self):
        return sum(len(f.verts) for f in self.bm.faces)


# ---------------------------------------------------------------- parts
def head(B):
    hb = "head"
    B.loft(IDENT, [rect(0.30, 0.34, 0.07, 1.24, dy=-0.02), rect(0.40, 0.44, 0.10, 1.33, dy=-0.03),
                   rect(0.42, 0.46, 0.11, 1.52, dy=-0.02), rect(0.32, 0.36, 0.08, 1.63)], HELMET, hb)
    B.box((0, -0.01, 1.215), (0.20, 0.20, 0.13), CORE, hb)                              # neck
    # T-visor: front bar, two bars wrapping the chamfers, a notch under the middle; dark frame behind the bars
    B.box((0, -0.255, 1.43), (0.20, 0.02, 0.05), VISOR, hb)
    B.box((0, -0.252, 1.425), (0.21, 0.02, 0.08), CORE, hb)
    for s in (1, -1):
        m = frame((s * 0.156, -0.201, 1.43), (0, 0, 1), (0.707, s * 0.707, 0))
        B.box((0, 0, 0), (0.13, 0.02, 0.05), VISOR, hb, M=m)
        B.box((0, 0.003, -0.005), (0.14, 0.02, 0.08), CORE, hb, M=m)
    B.box((0, -0.255, 1.39), (0.06, 0.02, 0.04), VISOR, hb)
    # crest stripe: forehead, slope, top, back slope
    B.box((0, -0.258, 1.49), (0.09, 0.016, 0.06), ACCENT, hb)
    B.box((0, 0, 0), (0.09, 0.016, 0.13), ACCENT, hb, M=frame((0, -0.2218, 1.5793), (0, 0.07, 0.11)))
    B.box((0, 0.0, 1.638), (0.09, 0.30, 0.016), ACCENT, hb)
    B.box((0, 0, 0), (0.09, 0.016, 0.114), ACCENT, hb, M=frame((0, 0.2027, 1.5771), (0, -0.03, 0.11)))
    for s in (1, -1):                                                                    # ear discs
        B.loft(frame((s * 0.20, -0.03, 1.42), (s, 0, 0), (0, 0, 1)), [circle(0.075, -0.01), circle(0.075, 0.035)],
               GRIP, hb)


def torso(B):
    sb = "spine"
    B.loft(IDENT, [rect(0.40, 0.28, 0.06, 0.84), rect(0.56, 0.38, 0.09, 1.00, dy=-0.02),
                   rect(0.50, 0.32, 0.08, 1.20)], PLATE, sb)                             # chest
    B.loft(IDENT, [rect(0.30, 0.22, 0.04, 0.70), rect(0.34, 0.25, 0.05, 0.86)], CORE, sb)  # abdomen
    hb = "hips"
    B.loft(IDENT, [rect(0.40, 0.28, 0.06, 0.64), rect(0.42, 0.30, 0.06, 0.75)], PLATE_LO, hb)  # belt
    B.box((0, 0, 0.60), (0.28, 0.22, 0.10), CORE, hb)                                    # pelvis
    B.loft(IDENT, [rect(0.12, 0.04, 0, 0.50, dy=-0.12), rect(0.16, 0.05, 0, 0.70, dy=-0.15)], PLATE, hb)  # front flap


def arms(B):
    for side, s in (("L", 1), ("R", -1)):
        ub, fb = "upperarm." + side, "forearm." + side
        ua, uj = JOINTS[ub]
        fa, fw = JOINTS[fb]
        pad = frame((s * 0.37, 0.0, 1.11), (0, 1, 0), (1, 0, 0))                         # local y = world -z
        B.loft(pad, [rect(0.26, 0.17, 0.06, -0.17), rect(0.30, 0.21, 0.07, 0.15)], PLATE, ub)
        B.box((s * 0.375, -0.01, 0.99), (0.25, 0.28, 0.045), JOINT, ub)                   # pad trim
        B.loft(frame(ua, uj - ua), [circle(0.07, 0.02, 6), circle(0.07, 0.26, 6)], JOINT, ub)   # upper arm
        B.box(tuple(uj), (0.13, 0.15, 0.11), JOINT, fb)                                  # elbow
        fr = frame(fw, fa - fw)                                                          # forearm frame from the wrist up
        B.loft(fr, [rect(0.20, 0.21, 0.05, 0.01), rect(0.16, 0.17, 0.04, 0.22)], PLATE, fb)
        if side == "L":
            B.loft(fr, [rect(0.10, 0.12, 0.03, -0.12), rect(0.12, 0.14, 0.03, -0.005)], GRIP, fb)   # fist
            # round shield on the outer side, facing out and forward
            sh = frame((0.555, -0.04, 0.66), (0.8, -0.6, 0.0), (0, 0, 1))
            B.loft(sh, [circle(0.25, -0.03, 10), circle(0.25, 0.005, 10)], ACCENT, fb)
            B.loft(sh, [circle(0.19, 0.0, 10), circle(0.19, 0.022, 10)], PLATE, fb, cap0=False)
            B.loft(sh, [circle(0.085, 0.02, 10), [(0, 0, 0.07)]], HELMET, fb, cap0=False)
        else:
            B.loft(fr, [rect(0.13, 0.14, 0.03, -0.06), rect(0.15, 0.16, 0.03, 0.01)], JOINT, fb)    # blade emitter
            d = Vector((-0.53, -0.18, -0.83)).normalized()
            bl = frame((-0.45, -0.01, 0.49), d, (1, 0, 0))
            B.loft(bl, [diamond(0.05, 0.03, 0.0), diamond(0.11, 0.04, 0.08), diamond(0.09, 0.035, 0.36),
                        [(0, 0, 0.46)]], BLADE, fb)


def legs(B):
    for side, s in (("L", 1), ("R", -1)):
        tb, shb, ftb = "thigh." + side, "shin." + side, "foot." + side
        ta, tk = JOINTS[tb]
        sa, sk = JOINTS[shb]
        B.box((s * 0.14, 0, 0.62), (0.13, 0.15, 0.10), JOINT, tb)                        # hip joint
        B.loft(frame(tk, ta - tk), [rect(0.16, 0.19, 0.04, 0.05), rect(0.18, 0.21, 0.05, 0.24)], PLATE, tb)
        B.box(tuple(tk), (0.12, 0.14, 0.10), JOINT, shb)                                 # knee
        B.box((s * 0.16, -0.095, 0.36), (0.12, 0.05, 0.12), PLATE, shb, ch=0.02)         # knee pad
        B.loft(frame(sk, sa - sk), [rect(0.19, 0.25, 0.05, 0.02, dy=-0.02), rect(0.16, 0.19, 0.04, 0.23, dy=-0.005)],
               PLATE, shb)                                                               # shin
        B.loft(IDENT, [rect(0.16, 0.28, 0.03, 0.0, dx=s * 0.17, dy=-0.05),
                       rect(0.14, 0.22, 0.03, 0.10, dx=s * 0.17, dy=-0.03)], GRIP, ftb)   # foot


# ---------------------------------------------------------------- build
def clear_old():
    for n in (NAME, NAME + "_Rig"):
        ob = bpy.data.objects.get(n)
        if ob:
            data = ob.data
            bpy.data.objects.remove(ob, do_unlink=True)
            if data and data.users == 0:
                (bpy.data.meshes if isinstance(data, bpy.types.Mesh) else bpy.data.armatures).remove(data)
    for a in list(bpy.data.actions):
        if a.name.split(".")[0] in ("Walk", "Attack", "Hit", "Death"):
            bpy.data.actions.remove(a)


def build_rig(scene):
    arm = bpy.data.armatures.new(NAME + "_Rig")
    rig = bpy.data.objects.new(NAME + "_Rig", arm)
    scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    for name, h, t, parent in BONES:
        eb = arm.edit_bones.new(name)
        eb.head, eb.tail, eb.roll = Vector(h), Vector(t), 0.0
        if parent:
            eb.parent = arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    for pb in rig.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    return rig


def build_body(scene, rig):
    B = Body()
    head(B)
    torso(B)
    arms(B)
    legs(B)
    flat = B.flat_verts()
    me = bpy.data.meshes.new(NAME)
    B.bm.to_mesh(me)
    B.bm.free()
    for p in me.polygons:
        p.use_smooth = False
    body = bpy.data.objects.new(NAME, me)
    scene.collection.objects.link(body)
    for name, *_ in BONES:
        body.vertex_groups.new(name=name)
    me.materials.append(bpy.data.materials.get("M_Palette") or bpy.data.materials.new("M_Palette"))
    body.parent = rig
    mod = body.modifiers.new("Armature", 'ARMATURE')
    mod.object = rig
    return body, flat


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


def make_clip(rig, body, name, frames, loop, keys, report):
    """keys: [(frame, pose)]. Each pose is measured first (no action, so nothing overrides it), lifted so the
    lowest point of the mesh touches the floor, then all bones are keyed."""
    rig.animation_data_create()
    rig.animation_data.action = None
    solved = []
    for f, pose in keys:
        apply_pose(rig, pose, 0.0)
        bpy.context.view_layer.update()
        dz = -min_z(body)
        feet = (min_z(body, "foot.L") + dz, min_z(body, "foot.R") + dz)
        ankle = rig.pose.bones["foot.L"].head
        solved.append((f, pose, dz))
        report.append("%s f%02d lift %+.3f feet L %.3f R %.3f  ankle.L y %+.3f" % (name, f, dz, feet[0], feet[1], ankle.y))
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


# neutral standing pose (Hit / Death start from it)
ARMS_REST = {"upperarm.R": (-6, 6, 0), "forearm.R": (-20, 0, 0), "upperarm.L": (-14, -10, 0), "forearm.L": (-58, 0, 0)}
NEUTRAL = merged(leg("L", 2, 4, 0), leg("R", 2, 4, 0), ARMS_REST, {"spine": (6, 0, 0), "head": (-4, 0, 0)})


# walk: feet follow set paths and the legs are solved to them (two-bone IK in the side plane), so the planted foot
# moves back at exactly WALK_SPEED (= Infantry moveSpeed; EnemyVat.walkSpeed stays 1) and the hips can bob.
WALK_SPEED = 1.0            # m/s
WALK_FRAMES = 24
STANCE = 14                 # frames a foot is on the floor (both feet down for 2 frames after each landing)
LIFT = 0.10                 # swing foot height
HEEL, TOE, SOLE = 0.09, 0.19, 0.09      # foot: heel behind / toe in front of the ankle, sole below it
THIGH = (Vector(L_LEG[0][0]) - Vector(L_LEG[0][1])).length
SHIN = (Vector(L_LEG[1][0]) - Vector(L_LEG[1][1])).length
HIP_Z = L_LEG[0][0][2]


def leg_ik(side, hip, ankle, pitch):
    """hip, ankle: (y, z); the knee bends forward. Returns the leg() rotations."""
    fy, dn = -(ankle[0] - hip[0]), hip[1] - ankle[1]
    d = min(math.hypot(fy, dn), THIGH + SHIN - 1e-4)
    phi = math.atan2(fy, dn)
    beta = math.acos(max(-1.0, min(1.0, (THIGH ** 2 + d * d - SHIN ** 2) / (2 * THIGH * d))))
    kint = math.acos(max(-1.0, min(1.0, (THIGH ** 2 + SHIN ** 2 - d * d) / (2 * THIGH * SHIN))))
    return leg(side, math.degrees(phi + beta), math.degrees(math.pi - kint), pitch)


def stance_ankle(p):
    """Ankle (y, z) and foot pitch while planted, p = 0..STANCE frames after landing."""
    s = WALK_SPEED * STANCE / FPS
    y = -s / 2 + WALK_SPEED * p / FPS                 # where the ankle is when the foot is flat
    if p < 2:                                         # heel strike, rolling onto the sole
        a = math.radians(8 * (1 - p / 2))
        hy = y + HEEL
        return (hy - HEEL * math.cos(a) + SOLE * math.sin(a), HEEL * math.sin(a) + SOLE * math.cos(a)), -math.degrees(a)
    if p > STANCE - 3:                                # heel lifts, rolling over the toe
        b = math.radians(25 * (p - (STANCE - 3)) / 3)
        ty = y - TOE
        return (ty + TOE * math.cos(b) - SOLE * math.sin(b), TOE * math.sin(b) + SOLE * math.cos(b)), math.degrees(b)
    return (y, SOLE), 0.0


def foot_path(p):
    p %= WALK_FRAMES
    if p <= STANCE:
        return stance_ankle(p)
    u = (p - STANCE) / (WALK_FRAMES - STANCE)
    (y0, z0), a0 = stance_ankle(STANCE)
    (y1, z1), a1 = stance_ankle(0)
    e = 0.5 - 0.5 * math.cos(math.pi * u)
    return (y0 + (y1 - y0) * e, z0 + (z1 - z0) * e + LIFT * math.sin(math.pi * u)), a0 + (a1 - a0) * u


def walk_keys():
    """24 f: left foot lands at f0, right at f12. Keyed on every frame; upper body on sines. The hips bone only
    bobs and sways (turning it would swing the planted feet); the chest does the turning."""
    keys = []
    for f in range(0, WALK_FRAMES + 1):
        g = f % WALK_FRAMES
        ph = 2 * math.pi * g / WALK_FRAMES
        hip = HIP_Z - 0.045 - 0.02 * math.cos(2 * ph)          # low at each landing, high between
        la, lp = foot_path(g)
        ra, rp = foot_path(g + WALK_FRAMES / 2)
        up = {
            "_hips": (0.012 * math.sin(ph), 0, hip - HIP_Z),
            "spine": (6, -1.5 * math.sin(ph), 5 * math.cos(ph)),
            "head": (-4, 0, -2 * math.cos(ph)),
            "upperarm.R": (-(5 + 17 * math.cos(ph - 0.35)), 6, 0),
            "forearm.R": (-(20 + 6 * math.cos(ph - 0.6)), 0, 0),
            "upperarm.L": (-(14 - 5 * math.cos(ph - 0.35)), -10, 0),
            "forearm.L": (-(58 + 3 * math.cos(ph - 0.6)), 0, 0),
        }
        keys.append((f, merged(leg_ik("L", (0, hip), la, lp), leg_ik("R", (0, hip), ra, rp), up)))
    return keys


def attack_keys():
    """30 f loop: guard, wind the blade up and out, chop down across the front, hold, recover."""
    stance = merged(leg("L", 14, 12, 0), leg("R", -8, 4, 0), {"hips": (0, 0, -6)})
    shield = {"upperarm.L": (-22, -12, 0), "forearm.L": (-62, 0, 0)}
    k = [
        (0, {"spine": (8, 0, 0), "head": (-6, 0, 0), "upperarm.R": (-25, 8, 0), "forearm.R": (-45, 0, 0)}),
        (5, {"spine": (2, 0, -10), "head": (-6, 0, 5), "upperarm.R": (-80, 25, 0), "forearm.R": (-60, 0, 0)}),
        (9, {"spine": (-6, 2, -18), "head": (-10, 0, 8), "upperarm.R": (-130, 38, 0), "forearm.R": (-50, 0, 0),
             "upperarm.L": (-28, -12, 0)}),
        (12, {"spine": (18, -2, 16), "head": (6, 0, -6), "upperarm.R": (-38, -6, 0), "forearm.R": (-6, 0, 0),
              "upperarm.L": (-12, -14, 0), "hips": (0, 0, 2)}),
        (14, {"spine": (22, -2, 18), "head": (8, 0, -8), "upperarm.R": (-30, -8, 0), "forearm.R": (-2, 0, 0),
              "upperarm.L": (-12, -14, 0), "hips": (0, 0, 2)}),
        (19, {"spine": (18, -1, 14), "head": (4, 0, -6), "upperarm.R": (-32, -4, 0), "forearm.R": (-10, 0, 0),
              "upperarm.L": (-16, -13, 0), "hips": (0, 0, 0)}),
        (25, {"spine": (12, 0, 5), "head": (-2, 0, -2), "upperarm.R": (-28, 4, 0), "forearm.R": (-32, 0, 0)}),
    ]
    keys = [(f, merged(stance, shield, p)) for f, p in k]
    keys.append((30, keys[0][1]))
    return keys


def hit_keys():
    """12 f: recoil backward from the feet, head snaps back, arms fly out, return."""
    k = [
        (0, {}),
        (2, {"root": (-7, 0, 0), "spine": (-16, 0, 4), "head": (-22, 0, 0), "upperarm.R": (8, 16, 0),
             "forearm.R": (-40, 0, 0), "upperarm.L": (-2, -18, 0), "forearm.L": (-72, 0, 0),
             **leg("L", 4, 10, 0), **leg("R", 4, 10, 0)}),
        (5, {"root": (-4, 0, 0), "spine": (-8, 0, 2), "head": (-8, 0, 0), "upperarm.R": (0, 10, 0),
             "forearm.R": (-30, 0, 0)}),
        (12, {}),
    ]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


def death_keys():
    """36 f: hit, knees buckle, topple onto the back (away from the castle), bounce, arms flung out, still."""
    k = [
        (0, {}),
        (3, {"root": (-4, 0, 0), "spine": (-20, 0, 6), "head": (-28, 0, 10), "upperarm.R": (10, 30, 0),
             "forearm.R": (-50, 0, 0), "upperarm.L": (0, -30, 0), "forearm.L": (-80, 0, 0),
             **leg("L", 2, 10, 0), **leg("R", 2, 10, 0)}),
        (8, {"root": (-12, 0, 0), "spine": (-12, 0, 4), "head": (-10, 0, 0), "upperarm.R": (-40, 45, 0),
             "forearm.R": (-40, 0, 0), "upperarm.L": (-50, -45, 0), "forearm.L": (-70, 0, 0),
             **leg("L", 25, 45, 0), **leg("R", 22, 42, 0)}),
        (15, {"root": (-55, 0, 0), "spine": (-10, 0, 0), "head": (-5, 0, 0), "upperarm.R": (-100, 50, 0),
              "forearm.R": (-30, 0, 0), "upperarm.L": (-100, -50, 0), "forearm.L": (-40, 0, 0),
              **leg("L", 30, 40, 0), **leg("R", 26, 38, 0)}),
        (20, {"root": (-88, 0, 0), "spine": (-4, 0, 0), "head": (15, 0, 0), "upperarm.R": (-140, 55, 0),
              "forearm.R": (-20, 0, 0), "upperarm.L": (-135, -55, 0), "forearm.L": (-30, 0, 0),
              **leg("L", 35, 30, 10), **leg("R", 30, 28, 10)}),
        (24, {"root": (-82, 0, 0), "spine": (-6, 0, 0), "head": (8, 0, 4), "upperarm.R": (-45, 75, 0),
              "forearm.R": (-5, 0, 0), "upperarm.L": (-50, -70, 0), "forearm.L": (-30, 0, 0),
              **leg("L", 28, 22, 15), **leg("R", 24, 20, 15)}),
        (29, {"root": (-90, 0, 0), "spine": (-4, 0, 0), "head": (-5, 0, 10), "upperarm.R": (12, 84, 0),
              "forearm.R": (4, 0, 0), "upperarm.L": (10, -80, 0), "forearm.L": (-30, 0, 0),
              **leg("L", 20, 18, 20), **leg("R", 16, 16, 20)}),
        (36, {"root": (-90, 0, 0), "spine": (-4, 0, 0), "head": (-8, 0, 14), "upperarm.R": (14, 86, 0),
              "forearm.R": (6, 0, 0), "upperarm.L": (12, -82, 0), "forearm.L": (-32, 0, 0),
              **leg("L", 18, 16, 22), **leg("R", 14, 14, 22)}),
    ]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


# ---------------------------------------------------------------- main
def build():
    scene = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    bpy.context.window.scene = scene
    scene.render.fps = FPS
    clear_old()
    rig = build_rig(scene)
    body, flat = build_body(scene, rig)
    REST.clear()
    REST.update({b.name: b.matrix_local.to_3x3() for b in rig.data.bones})
    report = ["flat vertices %d / %d, triangles %d" % (flat, VAT_LIMIT, sum(len(p.vertices) - 2 for p in body.data.polygons))]
    make_clip(rig, body, "Walk", 24, True, walk_keys(), report)
    make_clip(rig, body, "Attack", 30, True, attack_keys(), report)
    make_clip(rig, body, "Hit", 12, False, hit_keys(), report)
    make_clip(rig, body, "Death", 36, False, death_keys(), report)
    rig.animation_data.action = bpy.data.actions["Walk"]
    scene.frame_start, scene.frame_end = 0, 24
    return rig, body, report


def export(rig, body):
    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             bake_space_transform=False, object_types={'MESH', 'ARMATURE'}, mesh_smooth_type='FACE',
                             use_mesh_modifiers=False, add_leaf_bones=False, primary_bone_axis='Y',
                             secondary_bone_axis='X', use_armature_deform_only=True, bake_anim=True,
                             bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_step=1.0,
                             bake_anim_simplify_factor=0.0, path_mode='STRIP')
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    blocks = {rig, body, rig.data, body.data} | {bpy.data.actions[n] for n in ("Walk", "Attack", "Hit", "Death")}
    bpy.data.libraries.write(OUT_BLEND, blocks, fake_user=True)


if __name__ == "__main__":
    _rig, _body, _report = build()
    if not globals().get("NO_EXPORT"):
        export(_rig, _body)
    print("\n".join(_report))
