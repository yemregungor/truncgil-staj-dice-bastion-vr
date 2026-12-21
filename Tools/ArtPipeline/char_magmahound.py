"""Magma Hound (25, Volcanic World's native enemy). Modelled by Claude in Blender without a concept (the developer leaves
the order of work to Claude: "yine sendeyiz"); if he does not like it, it is rebuilt from a Nano Banana Pro concept.
A lean four-legged lava beast: ash-grey basalt plates (Iron) along the back with glowing magma seams between them
(AmberGlow), a long wedge head with a jaw, the swarm's two violet glowing eyes (18), a tail ending in a glowing ember.
Game numbers (MagmaHound.asset): radius 0.4, height 0.8, fast (2.2 m/s), fireproof (lava vents do not burn it),
explodes when killed close to the barrier (Core damage): kill it early.
Rig: root, hips (the body; pivot at the hind legs), neck, head, tail, 4 legs x (upper, lower) = 13 bones, every part rigid
on one bone. Legs are built straight down (rest) and posed by two-bone IK in the side plane: the front elbows bend back,
the hind knees bend forward. 38: a paw bone under each lower leg undoes the leg's pitch (17 bones): the paw stays level,
flat on the ground when planted, and planted paws aim at the ankle's bind height (ANKLE); before, the paw rode the
shin and aimed 2 cm low: it sank up to 5 cm. Clips (30 fps): Walk 10 f loop (trot: diagonal pairs, planted paws move back at 2.2 m/s),
Attack 30 f loop (lunge and bite), Hit 12 f, Death 36 f (legs give, falls on its side).
Built in Blender space (Z up, facing -Y, its left is +X). Unity receives it facing +z.
35 (Faz 1 açıkları, madde 11; developer: "Ekleyelim"): infected by the swarm (18: native life the swarm has taken over, violet
machine parts): a dark implant bolted on the shoulder plates with a violet core, a metal plate with a violet light bolted on
the left brow, a short antenna with a violet tip behind the head. Same rig, clips and game numbers.
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds."""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector, Quaternion
import char_common as cc
from char_common import rect, circle, frame, IDENT, merged

ROOT = r"C:\Dev\DiceSiege"
NAME = "MagmaHound"
OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\MagmaHound\MagmaHound.fbx")
OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\MagmaHound\MagmaHound.blend")
SCENE = NAME
FPS = 30
VAT_LIMIT = 2048
SPEED = 2.2

# ash / basalt greys, light enough to read on the dark volcanic floor (first try in Void / Gunmetal 3-7 was almost black:
# enemies must stay >= 2.2 : 1 against a floor <= 0.10, 18)
PLATE = ("Iron", 11)         # back plates
PLATE_HI = ("Iron", 13)
BODY = ("Iron", 8)           # flanks, belly
LIMB = ("Iron", 7)
PAW = ("Gunmetal", 4)
SEAM = ("AmberGlow", 8)      # glowing magma between the plates
EMBER = ("AmberGlow", 11)    # tail tip
JAW = ("Gunmetal", 4)
TEETH = ("Iron", 13)
EYE = ("VioletGlow", 11)
MECH = ("Gunmetal", 7)       # 35: the swarm's machine parts
MECH_HI = ("Gunmetal", 10)
VGLOW = ("VioletGlow", 11)
VGLOW_HI = ("VioletGlow", 13)

HIP_Z = 0.52                 # leg roots height (bind pose)
UPPER, LOWER = 0.24, 0.26    # leg bone lengths
FRONT_Y, HIND_Y, LEG_X = -0.28, 0.26, 0.14
SOLE = 0.03
ANKLE = HIP_Z - UPPER - LOWER + SOLE   # 38: ankle height in the bind pose (0.05; the paw reaches 0.05 below it): planted
                                       # paws aim here (they aimed at SOLE, 2 cm low: the paws sank into the floor)


def leg_root(front, s):
    return (s * LEG_X, FRONT_Y if front else HIND_Y, HIP_Z)


BONES = [("root", (0, 0, 0), (0, 0, 0.2), None),
         ("hips", (0, HIND_Y, 0.56), (0, FRONT_Y, 0.56), "root"),
         ("neck", (0, -0.36, 0.60), (0, -0.50, 0.70), "hips"),
         ("head", (0, -0.50, 0.70), (0, -0.80, 0.66), "neck"),
         ("tail", (0, 0.36, 0.60), (0, 0.72, 0.50), "hips")]
LEGS = []
for _front, _tag in ((True, "F"), (False, "H")):
    for _side, _s in (("L", 1), ("R", -1)):
        _x, _y, _z = leg_root(_front, _s)
        _u, _l = "uleg.%s%s" % (_tag, _side), "lleg.%s%s" % (_tag, _side)
        BONES += [(_u, (_x, _y, _z), (_x, _y, _z - UPPER), "hips"),
                  (_l, (_x, _y, _z - UPPER), (_x, _y, _z - UPPER - LOWER + SOLE), _u),
                  ("paw.%s%s" % (_tag, _side), (_x, _y, ANKLE), (_x, _y, ANKLE - 0.04), _l)]   # 38: the paw stays level
        LEGS.append((_tag, _side, _front, _s))


# ---------------------------------------------------------------- parts
def body(B):
    hb = "hips"
    M = frame((0, 0, 0.56), (0, -1, 0), (1, 0, 0))   # local z forward (-Y), local y = world -Z
    # torso: narrow waist, deep chest
    B.loft(M, [rect(0.20, 0.20, 0.05, -0.40, dy=0.0), rect(0.28, 0.26, 0.07, -0.26), rect(0.24, 0.22, 0.06, -0.02, dy=0.02),
               rect(0.32, 0.32, 0.08, 0.20, dy=0.04), rect(0.30, 0.30, 0.08, 0.36, dy=0.02),
               rect(0.20, 0.20, 0.05, 0.42)], BODY, hb)
    # back plates: overlapping shields from the hips to the shoulders, magma glowing between them
    for k, (y, w, h, d) in enumerate(((0.30, 0.22, 0.05, 0.14), (0.14, 0.24, 0.06, 0.15), (-0.03, 0.26, 0.06, 0.16),
                                      (-0.20, 0.30, 0.07, 0.17), (-0.34, 0.26, 0.06, 0.12))):
        z = 0.56 + (0.13 if y > 0 else 0.16 if y > -0.25 else 0.15)
        B.box((0, y, z), (w, d, h), PLATE if k % 2 == 0 else PLATE_HI, hb, ch=0.02)
        if k < 4:
            B.box((0, y - d / 2 - 0.006, z - 0.012), (w * 0.8, 0.018, h * 0.7), SEAM, hb)
    # magma spine ridge spikes
    for y in (0.22, 0.05, -0.12, -0.28):
        m = frame((0, y, 0.56 + 0.18), (0, 0.4, 1), (1, 0, 0))
        B.loft(m, [rect(0.05, 0.05, 0.0, 0.0), [(0, 0, 0.09)]], SEAM, hb)


def head(B):
    nb, hd = "neck", "head"
    B.loft(frame((0, -0.36, 0.60), (0, -0.14, 0.10), (1, 0, 0)), [rect(0.16, 0.16, 0.04, 0.0), rect(0.13, 0.13, 0.03, 0.17)],
           BODY, nb)
    M = frame((0, -0.50, 0.70), (0, -1, -0.12), (1, 0, 0))
    # skull: wide behind the eyes, long snout
    B.loft(M, [rect(0.20, 0.18, 0.05, -0.02), rect(0.22, 0.17, 0.05, 0.08), rect(0.15, 0.12, 0.04, 0.20, dy=0.02),
               rect(0.10, 0.08, 0.025, 0.31, dy=0.03)], PLATE, hd)
    # brow plates (basalt), eyes (violet, looking forward and up)
    for s in (1, -1):
        B.box((s * 0.07, -0.56, 0.79), (0.07, 0.10, 0.03), PLATE_HI, hd, ch=0.01)
        e = frame((s * 0.085, -0.60, 0.755), (s * 0.35, -0.6, 0.72), (1, 0, 0))
        B.loft(e, [rect(0.05, 0.035, 0.0, 0.0), rect(0.045, 0.03, 0.0, 0.02)], EYE, hd)
    # lower jaw with a glowing throat and pale teeth
    J = frame((0, -0.54, 0.62), (0, -1, -0.25), (1, 0, 0))
    B.loft(J, [rect(0.14, 0.06, 0.02, 0.0), rect(0.09, 0.05, 0.015, 0.24)], JAW, hd)
    B.box((0, -0.62, 0.64), (0.08, 0.10, 0.02), SEAM, hd)
    for s in (1, -1):
        for y in (-0.66, -0.74):
            B.loft(frame((s * 0.035, y, 0.66), (0, 0, -1), (1, 0, 0)), [rect(0.02, 0.02, 0.0, 0.0), [(0, 0, 0.04)]], TEETH, hd)
    # ears: two swept-back basalt spikes
    for s in (1, -1):
        B.loft(frame((s * 0.08, -0.48, 0.78), (s * 0.3, 0.8, 0.5), (1, 0, 0)), [rect(0.05, 0.03, 0.0, 0.0), [(0, 0, 0.13)]],
               PLATE_HI, hd)


def tail(B):
    tb = "tail"
    M = frame((0, 0.36, 0.60), (0, 0.36, -0.10), (1, 0, 0))
    B.loft(M, [rect(0.09, 0.09, 0.02, 0.0), rect(0.06, 0.06, 0.015, 0.22), rect(0.04, 0.04, 0.01, 0.34)], BODY, tb)
    B.loft(M, [rect(0.06, 0.06, 0.0, 0.32), rect(0.07, 0.07, 0.0, 0.37), [(0, 0, 0.46)]], EMBER, tb)


def legs(B):
    for tag, side, front, s in LEGS:
        u, l = "uleg.%s%s" % (tag, side), "lleg.%s%s" % (tag, side)
        x, y, z = leg_root(front, s)
        top, knee, paw = Vector((x, y, z)), Vector((x, y, z - UPPER)), Vector((x, y, z - UPPER - LOWER + SOLE))
        B.loft(frame(knee, top - knee), [rect(0.07, 0.09, 0.02, -0.02), rect(0.10, 0.12, 0.03, UPPER + 0.03)], LIMB, u)
        # 38: the shin starts at the ankle (was 4 cm up the shin: a gap above the paw)
        B.loft(frame(paw, knee - paw), [rect(0.05, 0.06, 0.01, 0.0), rect(0.07, 0.08, 0.015, LOWER - 0.01)], LIMB, l)
        # paw: a small wedge with two claws
        B.loft(IDENT, [rect(0.08, 0.11, 0.02, 0.0, dx=x, dy=y - 0.02), rect(0.06, 0.07, 0.015, 0.05, dx=x, dy=y - 0.01)], PAW,
               "paw.%s%s" % (tag, side))   # 38: on its own bone, kept level (was on the shin: the tilted paw sank 5 cm)
        if front:
            B.box((x + s * 0.0, y - 0.03, z - UPPER * 0.35), (0.11, 0.06, 0.10), PLATE, u, ch=0.015)   # shoulder plate


def infected(B):
    """35: the swarm's machine parts (violet = the enemy side, 17 K4)."""
    # implant on the shoulder plates (plate 4: y -0.20, top ~0.755) with a violet core
    B.box((0, -0.19, 0.775), (0.17, 0.13, 0.04), MECH_HI, "hips")
    B.box((0, -0.19, 0.80), (0.08, 0.07, 0.03), VGLOW_HI, "hips")
    # metal plate bolted on the left brow (its left is +X) with a violet light
    B.box((0.07, -0.555, 0.815), (0.085, 0.115, 0.02), MECH, "head")
    B.box((0.07, -0.53, 0.83), (0.035, 0.035, 0.015), VGLOW, "head")
    # antenna behind the head, leaning back
    a = frame((-0.05, -0.50, 0.80), (-0.15, 0.7, 1), (1, 0, 0))
    B.loft(a, [rect(0.03, 0.03, 0.0, 0.0), [(0, 0, 0.17)]], MECH, "head")
    B.loft(a, [rect(0.04, 0.04, 0.0, 0.15), [(0, 0, 0.22)]], VGLOW, "head")


# ---------------------------------------------------------------- posing
def leg_pose(tag, side, front, hip, paw, pitch=0.0):
    """Two-bone IK in the side plane. hip, paw: (y, z). Front elbows bend back, hind knees bend forward. pitch: the hips'
    pitch (deg, about +X) the leg hangs from; the upper leg undoes it (38: it was ignored, so a pitched body sank the paws)."""
    fy, dn = -(paw[0] - hip[0]), hip[1] - paw[1]
    d = min(math.hypot(fy, dn), UPPER + LOWER - SOLE - 1e-4)
    L1, L2 = UPPER, LOWER - SOLE
    phi = math.atan2(fy, dn)
    beta = math.acos(max(-1.0, min(1.0, (L1 * L1 + d * d - L2 * L2) / (2 * L1 * d))))
    kint = math.acos(max(-1.0, min(1.0, (L1 * L1 + L2 * L2 - d * d) / (2 * L1 * L2))))
    if front:
        a, k = phi - beta, -(math.pi - kint)       # elbow back
    else:
        a, k = phi + beta, (math.pi - kint)        # knee forward
    # 38: the paw bone undoes the leg's pitch, so the paw stays parallel to the body (flat on the ground when planted)
    return {"uleg.%s%s" % (tag, side): (-math.degrees(a) - pitch, 0, 0), "lleg.%s%s" % (tag, side): (math.degrees(k), 0, 0),
            "paw.%s%s" % (tag, side): (math.degrees(a) - math.degrees(k), 0, 0)}


HIPS_HEAD = (HIND_Y, 0.56)    # the hips bone's head (y, z) in the bind pose: its pitch pivot


def stance(hip_z=0.44, shift=0.0, paws=None, pitch=0.0):
    """All four legs; paws: dict (tag, side) -> (dy from the rest y, z). pitch: the hips' pitch (deg); 38: the leg roots are
    taken where the pitched body puts them (a front root moves ~1 cm per degree), and the hips key is set here."""
    p = {}
    t = math.radians(pitch)
    hy, hz = HIPS_HEAD[0] + shift, HIPS_HEAD[1] + hip_z - HIP_Z
    for tag, side, front, s in LEGS:
        y0 = (FRONT_Y if front else HIND_Y)
        ry, rz = y0 - HIPS_HEAD[0], HIP_Z - HIPS_HEAD[1]                 # root relative to the pivot (bind)
        root = (hy + ry * math.cos(t) - rz * math.sin(t), hz + ry * math.sin(t) + rz * math.cos(t))
        dy, pz = (paws or {}).get((tag, side), (0.0, ANKLE))
        p.update(leg_pose(tag, side, front, root, (y0 + dy, pz), pitch))
    p["_hips"] = (0, shift, hip_z - HIP_Z)
    p["hips"] = (pitch, 0, 0)
    return p


NEUTRAL = merged(stance(), {"neck": (-8, 0, 0), "head": (6, 0, 0), "tail": (-10, 0, 0)})
WALK_F = 10                  # a quick trot: 14 frames needed a 0.51 m stride, more than the legs reach
DIAG = {("F", "L"): 0.0, ("H", "R"): 0.0, ("F", "R"): 0.5, ("H", "L"): 0.5}


def walk_keys():
    stride = SPEED * (WALK_F / 2) / FPS          # planted paw travel per half cycle
    keys = []
    for f in range(WALK_F + 1):
        paws = {}
        for tag, side, front, s in LEGS:
            ph = (f / WALK_F + DIAG[(tag, side)]) % 1.0
            if ph < 0.5:
                dy, z = -stride / 2 + stride * (ph / 0.5), ANKLE
            else:
                u = (ph - 0.5) / 0.5
                dy = stride / 2 - stride * (0.5 - 0.5 * math.cos(math.pi * u))
                z = ANKLE + 0.10 * math.sin(math.pi * u)
            paws[(tag, side)] = (dy, z)
        ph2 = 2 * math.pi * f / WALK_F
        hz = 0.44 + 0.015 * math.cos(2 * ph2)
        pitch = 1.5 * math.sin(2 * ph2)
        p = stance(hz, 0.0, paws, pitch)
        p["hips"] = (pitch, 0, 3 * math.sin(ph2))
        p["neck"] = (-8 - 3 * math.sin(2 * ph2), 0, -2 * math.sin(ph2))
        p["head"] = (6, 0, 0)
        p["tail"] = (-10 + 6 * math.sin(2 * ph2), 0, 12 * math.sin(ph2))
        keys.append((f, p))
    return keys


def attack_keys():
    """30 f loop: crouch, lunge forward with the head down, snap the jaw (head pitch), recover."""
    crouch = stance(0.38, 0.04, {("F", "L"): (-0.04, ANKLE), ("F", "R"): (-0.04, ANKLE)}, -6)
    lunge_paws = {("F", "L"): (-0.16, ANKLE), ("F", "R"): (-0.12, ANKLE), ("H", "L"): (0.06, ANKLE), ("H", "R"): (0.04, ANKLE)}
    lunge, lunge6 = stance(0.45, -0.12, lunge_paws, 8), stance(0.45, -0.12, lunge_paws, 6)
    k = [(0, merged(NEUTRAL, {})),
         (7, merged(crouch, {"hips": (-6, 0, 0), "neck": (-18, 0, 0), "head": (-8, 0, 0), "tail": (-25, 0, 0)})),
         (12, merged(lunge, {"hips": (8, 0, 0), "neck": (10, 0, 0), "head": (22, 0, 0), "tail": (5, 0, 0)})),
         (15, merged(lunge6, {"hips": (6, 0, 0), "neck": (6, 0, 0), "head": (6, 0, 0), "tail": (0, 0, 0)})),
         (22, merged(stance(0.43, -0.03, None, 2), {"hips": (2, 0, 0), "neck": (-4, 0, 0), "head": (8, 0, 0), "tail": (-6, 0, 0)})),
         (30, merged(NEUTRAL, {}))]
    return k


def hit_keys():
    k = [(0, {}),
         (2, merged(stance(0.42, 0.06, None, -10), {"hips": (-10, 0, 6), "neck": (-22, 0, 0), "head": (-12, 0, 0), "tail": (10, 0, 15)})),
         (5, merged(stance(0.43, 0.02, None, -4), {"hips": (-4, 0, 2), "neck": (-12, 0, 0), "tail": (-4, 0, 5)})),
         (12, {})]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


def death_keys():
    """Legs give way, the hound drops and rolls onto its side, legs stiff, tail limp."""
    low = stance(0.30, 0.0, {(t, s): (0.02, ANKLE) for t, s, _f, _s in LEGS})
    low6 = stance(0.30, 0.0, {(t, s): (0.02, ANKLE) for t, s, _f, _s in LEGS}, 6)
    flat = stance(0.40, 0.0, {(t, s): (0.10 if t == "F" else -0.10, 0.20) for t, s, _f, _s in LEGS})
    k = [(0, {}),
         (3, merged(stance(0.42, 0.04, None, -8), {"hips": (-8, 0, 0), "neck": (-25, 0, 0), "head": (-15, 0, 0), "tail": (20, 0, 0)})),
         (9, merged(low6, {"hips": (6, 0, 0), "neck": (10, 0, 0), "head": (10, 0, 0), "tail": (-5, 0, 0)})),
         (15, merged(low, {"root": (0, 50, 0), "_hips": (0, 0, -0.18), "neck": (15, 0, 10), "head": (10, 0, 0), "tail": (-20, 0, 10)})),
         (20, merged(flat, {"root": (0, 86, 0), "_hips": (0, 0, -0.26), "neck": (10, 0, 15), "head": (5, 0, 10), "tail": (-25, 0, 15)})),
         (24, merged(flat, {"root": (0, 80, 0), "_hips": (0, 0, -0.25), "neck": (12, 0, 14), "head": (6, 0, 10), "tail": (-25, 0, 15)})),
         (36, merged(flat, {"root": (0, 88, 0), "_hips": (0, 0, -0.26), "neck": (12, 0, 16), "head": (6, 0, 12), "tail": (-28, 0, 18)}))]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


def make_clip(rig, body, name, frames, loop, keys, report):
    rig.animation_data_create()
    rig.animation_data.action = None
    lows = []
    for f, pose in keys:
        cc.apply_pose(rig, pose, 0.0)
        bpy.context.view_layer.update()
        lows.append(cc.min_z(body))
    report.append("%s: lowest point %+.3f .. %+.3f" % (name, min(lows), max(lows)))
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data.action = act
    prev = {}
    for f, pose in keys:
        cc.apply_pose(rig, pose, 0.0)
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


def paw_slide(rig):
    sc = bpy.context.scene
    rig.animation_data.action = bpy.data.actions["Walk"]
    pts = []
    for f in range(0, WALK_F // 2 + 1):
        sc.frame_set(f)
        pts.append((rig.matrix_world @ rig.pose.bones["lleg.FL"].tail).copy())
    d = pts[-1] - pts[0]
    return "paw FL over the stance: dy %+.3f m (clip %.3f m), z %.3f..%.3f" % (
        d.y, SPEED * (WALK_F / 2) / FPS, min(p.z for p in pts), max(p.z for p in pts))


def build():
    scene = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    bpy.context.window.scene = scene
    scene.render.fps = FPS
    cc.clear_old((NAME, NAME + "_Rig"))
    rig = cc.build_rig(scene, NAME + "_Rig", BONES)
    B = cc.Body(BONES)
    body(B)
    head(B)
    tail(B)
    legs(B)
    infected(B)   # 35
    flat = B.flat_verts()
    ob = B.to_object(NAME, scene, rig, BONES)
    report = ["%s: flat vertices %d / %d, triangles %d" % (NAME, flat, VAT_LIMIT, sum(len(p.vertices) - 2 for p in ob.data.polygons))]
    make_clip(rig, ob, "Walk", WALK_F, True, walk_keys(), report)
    make_clip(rig, ob, "Attack", 30, True, attack_keys(), report)
    make_clip(rig, ob, "Hit", 12, False, hit_keys(), report)
    make_clip(rig, ob, "Death", 36, False, death_keys(), report)
    report.append(paw_slide(rig))
    rig.animation_data.action = bpy.data.actions["Walk"]
    scene.frame_start, scene.frame_end = 0, WALK_F
    return rig, ob, report


if __name__ == "__main__":
    _rig, _body, _report = build()
    if not globals().get("NO_EXPORT"):
        cc.export(_rig, _body, OUT_FBX, OUT_BLEND)
    print("\n".join(_report))
