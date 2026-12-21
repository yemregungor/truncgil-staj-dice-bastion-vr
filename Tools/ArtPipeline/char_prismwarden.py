"""Prism Warden (25, Crystal Rock's native enemy). Modelled by Claude in Blender without a concept (the developer approved
the plan, "6 adımı uygulayabilirsin"); if he does not like it, it is rebuilt from a Nano Banana Pro concept.
A living crystal prism that hovers (low gravity) instead of walking: a tall hexagonal crystal core in pale lavender with a
glowing cyan band (the shield power it gives away), the swarm's violet eye (18), a crown of crystal spikes and three crystal
shards orbiting it. Game numbers (PrismWarden.asset): radius 0.45, height 1.4, slow (0.7 m/s), every 4 s it gives a 12
point crystal shield to the other enemies within 3 m (EnemyManager), so it must be broken first.
Rig: root, hips (the core; bobs), crown, 3 shards (orbit around the core) = 6 bones, every part rigid on one bone.
Clips (30 fps): Walk 30 f loop (hover bob, shards orbit 120 degrees, crown turns back), Attack 30 f loop (gathers, then
pulses: shards flare out), Hit 12 f (jolts back), Death 36 f (shards fall away, the core drops and tips over on the floor).
No feet: nothing slides, the walk clip plays at 1 x for any speed.
Built in Blender space (Z up, facing -Y, its left is +X). Unity receives it facing +z.
35 (Faz 1 açıkları, madde 11; developer: "Ekleyelim"): infected by the swarm (18: native life the swarm has taken over, violet
machine parts): a dark machine cage around the crystal core (two clamp bands joined by three struts, the eye left free)
with violet lights on the clamps. Same rig, clips and game numbers.
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds."""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Quaternion
import char_common as cc
from char_common import rect, circle, frame, IDENT, merged

ROOT = r"C:\Dev\DiceSiege"
NAME = "PrismWarden"
OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\PrismWarden\PrismWarden.fbx")
OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\PrismWarden\PrismWarden.blend")
SCENE = NAME
FPS = 30
VAT_LIMIT = 2048

CORE_LO = ("Violet", 11)      # pale lavender crystal (the swarm's family), light enough on a dark floor
CORE = ("Violet", 12)
CORE_HI = ("Violet", 14)
BAND = ("SignalGlow", 11)     # the shield power (cyan, like the shields it gives)
EYE = ("VioletGlow", 11)
SHARD = ("Violet", 13)
SHARD_TIP = ("SignalGlow", 9)
MECH = ("Gunmetal", 7)       # 35: the swarm's machine parts
MECH_HI = ("Gunmetal", 10)
VGLOW = ("VioletGlow", 12)

CORE_Z = 0.66                 # shard orbit height
ORBIT = 0.42
SHARD_ANGLES = [math.radians(a) for a in (30, 150, 270)]

BONES = [("root", (0, 0, 0), (0, 0, 0.2), None),
         ("hips", (0, 0, 0.62), (0, 0, 1.02), "root"),
         ("crown", (0, 0, 1.02), (0, 0, 1.30), "hips")]
for _k, _a in enumerate(SHARD_ANGLES):
    BONES.append(("shard.%d" % _k, (0, 0, CORE_Z), (ORBIT * math.cos(_a), ORBIT * math.sin(_a), CORE_Z), "hips"))


def tri(r, z, rot=0.3):
    return [(r * math.cos(2 * math.pi * j / 3 + rot), r * math.sin(2 * math.pi * j / 3 + rot), z) for j in range(3)]


# ---------------------------------------------------------------- parts
def core(B):
    hb = "hips"
    # downward tip (it hovers: the lowest point is ~0.3 m above the floor)
    B.loft(frame((0, 0, 0.46), (0, 0, -1), (1, 0, 0)), [circle(0.20, 0.0, 6), [(0, 0, 0.16)]], CORE_LO, hb)
    # body in two tones, the glowing band between them, and the top tip
    B.loft(IDENT, [circle(0.20, 0.46, 6), circle(0.25, 0.67, 6)], CORE, hb)
    B.loft(IDENT, [circle(0.258, 0.665, 6), circle(0.258, 0.735, 6)], BAND, hb)
    B.loft(IDENT, [circle(0.25, 0.73, 6), circle(0.21, 0.94, 6)], CORE_HI, hb)
    B.loft(IDENT, [circle(0.21, 0.94, 6), [(0, 0, 1.10)]], CORE, hb)
    # the swarm's eye on the front
    B.disc((0, -0.236, 0.84), (0, -1, 0), 0.055, 0.03, EYE, hb)


def crown(B):
    cb = "crown"
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.5
        x, y = 0.10 * math.cos(a), 0.10 * math.sin(a)
        B.loft(frame((x, y, 1.02), (x * 1.6, y * 1.6, 1), (1, 0, 0)), [tri(0.045, 0.0), [(0, 0, 0.26)]], CORE_HI, cb)
    B.loft(frame((0, 0, 1.06), (0, 0, 1), (1, 0, 0)), [tri(0.04, 0.0), [(0, 0, 0.20)]], BAND, cb)


def shards(B):
    for k, a in enumerate(SHARD_ANGLES):
        sb = "shard.%d" % k
        x, y = ORBIT * math.cos(a), ORBIT * math.sin(a)
        B.loft(frame((x, y, CORE_Z), (0, 0, 1), (1, 0, 0)), [rect(0.11, 0.11, 0.0, 0.0), [(0, 0, 0.24)]], SHARD, sb)
        B.loft(frame((x, y, CORE_Z), (0, 0, -1), (1, 0, 0)), [rect(0.11, 0.11, 0.0, 0.0), [(0, 0, 0.17)]], SHARD_TIP, sb)


def infected(B):
    """35: a dark machine cage clamped around the core: two bands (below the cyan band and below the eye's top), three
    struts between them (at the back and the two front corners: the eye at the front stays free), violet lights."""
    hb = "hips"
    for z0, z1, r in ((0.53, 0.58, 0.240), (0.885, 0.93, 0.232)):
        B.loft(IDENT, [circle(r, z0, 6), circle(r, z1, 6)], MECH, hb)
    for k, a in enumerate((90, 210, 330)):
        t = math.radians(a)
        c, s = math.cos(t), math.sin(t)
        m = frame((0.262 * c, 0.262 * s, 0.73), (0, 0, 1), (c, s, 0))
        B.box((0, 0, 0), (0.035, 0.05, 0.36), MECH_HI, hb, M=m)
        for z in (0.555, 0.907):
            lm = frame((0.252 * math.cos(t + math.pi / 3), 0.252 * math.sin(t + math.pi / 3), z), (0, 0, 1),
                       (math.cos(t + math.pi / 3), math.sin(t + math.pi / 3), 0))
            B.box((0, 0, 0), (0.025, 0.06, 0.03), VGLOW, hb, M=lm)


# ---------------------------------------------------------------- posing
def flare(deg, spin=0.0):
    """Shards tilt outward by deg (rotation about the horizontal axis normal to each shard's radius) and orbit by spin."""
    p = {}
    for k, a in enumerate(SHARD_ANGLES):
        ax, ay = -math.sin(a), math.cos(a)        # up x radial
        p["shard.%d" % k] = (deg * ax, deg * ay, spin)
    return p


def walk_keys():
    keys = []
    for f in range(0, 31, 3):
        u = f / 30.0
        bob = 0.04 * math.sin(2 * math.pi * u)
        p = merged(flare(6 + 4 * math.sin(2 * math.pi * u), 120.0 * u))
        p["hips"] = (5 + 2 * math.sin(2 * math.pi * u), 0, 0)
        p["_hips"] = (0, 0, bob)
        p["crown"] = (0, 0, -120.0 * u)
        keys.append((f, p))
    return keys


def attack_keys():
    gather = merged(flare(-12, 20), {"hips": (8, 0, 0), "_hips": (0, 0, -0.05), "crown": (0, 0, 20)})
    pulse = merged(flare(38, 60), {"hips": (-6, 0, 0), "_hips": (0, 0, 0.08), "crown": (0, 0, 80)})
    settle = merged(flare(14, 100), {"hips": (3, 0, 0), "_hips": (0, 0, 0.02), "crown": (0, 0, 110)})
    return [(0, merged(flare(6, 0), {"hips": (5, 0, 0)})), (8, gather), (14, pulse), (18, pulse), (24, settle),
            (30, merged(flare(6, 120), {"hips": (5, 0, 0), "crown": (0, 0, 120)}))]


def hit_keys():
    base = merged(flare(6, 0), {"hips": (5, 0, 0)})
    return [(0, base), (2, merged(flare(-10, -15), {"hips": (-16, 0, 6), "_hips": (0, 0.06, 0.03), "crown": (0, 0, -20)})),
            (5, merged(flare(2, -5), {"hips": (-6, 0, 2), "_hips": (0, 0.02, 0.01)})), (12, base)]


def death_keys():
    """Shards fall away (flare past horizontal), the core drops to the floor and tips over toward the castle."""
    base = merged(flare(6, 0), {"hips": (5, 0, 0)})
    return [(0, base, False),
            (4, merged(flare(-15, 10), {"hips": (-12, 0, 0), "_hips": (0, 0, 0.06), "crown": (0, 0, 30)}), False),
            (12, merged(flare(70, 25), {"hips": (10, 0, 0), "_hips": (0, 0, -0.10), "crown": (0, 0, 45)}), False),
            (20, merged(flare(105, 30), {"hips": (55, 0, 8), "_hips": (0, 0, -0.30), "crown": (20, 0, 45)}), True),
            (26, merged(flare(110, 30), {"hips": (78, 0, 10), "_hips": (0, 0, -0.32), "crown": (30, 0, 45)}), True),
            (36, merged(flare(112, 30), {"hips": (82, 0, 10), "_hips": (0, 0, -0.33), "crown": (32, 0, 45)}), True)]


def make_clip(rig, body, name, frames, loop, keys, report):
    """keys: [(frame, pose)] or [(frame, pose, floor)]: floor = True puts that pose's lowest point on the floor (death)."""
    rig.animation_data_create()
    rig.animation_data.action = None
    solved, lows = [], []
    for k in keys:
        f, pose = k[0], k[1]
        floor = k[2] if len(k) > 2 else False
        cc.apply_pose(rig, pose, 0.0)
        bpy.context.view_layer.update()
        low = cc.min_z(body)
        dz = -low if floor else 0.0
        lows.append(low + dz)
        solved.append((f, pose, dz))
    report.append("%s: lowest point %+.3f .. %+.3f" % (name, min(lows), max(lows)))
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data.action = act
    prev = {}
    for f, pose, dz in solved:
        cc.apply_pose(rig, pose, dz)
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
        for fc in cc.action_fcurves(act):
            fc.modifiers.new('CYCLES')
            fc.update()
    return act


def build():
    scene = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    bpy.context.window.scene = scene
    scene.render.fps = FPS
    cc.clear_old((NAME, NAME + "_Rig"))
    rig = cc.build_rig(scene, NAME + "_Rig", BONES)
    B = cc.Body(BONES)
    core(B)
    crown(B)
    shards(B)
    infected(B)   # 35
    flat = B.flat_verts()
    ob = B.to_object(NAME, scene, rig, BONES)
    report = ["%s: flat vertices %d / %d, triangles %d" % (NAME, flat, VAT_LIMIT, sum(len(p.vertices) - 2 for p in ob.data.polygons))]
    make_clip(rig, ob, "Walk", 30, True, walk_keys(), report)
    make_clip(rig, ob, "Attack", 30, True, attack_keys(), report)
    make_clip(rig, ob, "Hit", 12, False, hit_keys(), report)
    make_clip(rig, ob, "Death", 36, False, death_keys(), report)
    rig.animation_data.action = bpy.data.actions["Walk"]
    scene.frame_start, scene.frame_end = 0, 30
    return rig, ob, report


if __name__ == "__main__":
    _rig, _body, _report = build()
    if not globals().get("NO_EXPORT"):
        cc.export(_rig, _body, OUT_FBX, OUT_BLEND)
    print("\n".join(_report))
