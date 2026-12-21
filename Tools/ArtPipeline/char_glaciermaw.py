"""Glacier Maw (26, Frost Moon's boss). Built by Claude in Blender without a concept (the developer left the bosses' look to
Claude: "Ben bossların görünüşünü falan sana bırakıyorum ... eğer beğenmezsem hepsini cila aşamasında hallederiz").
A huge four-legged ice beast, all mouth: a deep steel-blue body with pale ice armour plates on the flanks, a ridge of
glowing cyan ice crystals along the back (Frost Moon's ice; from the game camera the boss reads as a blue hulk with a
glowing crystal crown), a massive head whose lower jaw hangs open over icicle teeth with frost glowing in the throat,
two pale tusks curving up from the jaw, the swarm's violet eyes (enemy identity, 18), pillar legs with ice cuffs and
clawed pads. Different from the Shardback (a low six-legged beetle): tall, heavy, mammoth-like.
Freeze-proof (EnemyConfig.freezeResistance 1); lays ice patches ahead of itself while it walks (IcePatchAction) and at each
threshold its frost breath freezes a die in the player's hand (FreezeDieAction; the Roar clip is the breath).
SKELETAL (16, K3): rig root, hips (the body; pivot at the hind legs), neck, head, jaw, 4 legs x (upper, lower) = 13 bones,
every part rigid on one bone. Legs by two-bone IK in the side plane (front elbows bend back, hind knees forward).
Clips (30 fps): Walk 48 f loop (four-beat walk at 0.45 m/s; the game scales the playback with the real speed),
Attack 36 f (rears up, slams the front paws down at f30 = 1.0 s with the maw open), Hit 14 f, Roar 45 f (head up, maw
wide open: the frost breath), Death 54 f (legs give, rolls onto its side).
Built in Blender space (Z up, facing -Y, its left is +X). Unity receives it facing +z.
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds."""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector, Quaternion
import char_common as cc
from char_common import rect, circle, frame, IDENT, merged

ROOT = r"C:\Dev\DiceSiege"
NAME = "GlacierMaw"
SCENE = NAME
OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\GlacierMaw\GlacierMaw.fbx")
OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\GlacierMaw\GlacierMaw.blend")
FPS = 30
CLIPS = ("Walk", "Attack", "Hit", "Roar", "Death")
SPEED = 0.45

BODY = ("Steel", 11)           # first try Steel 9: 1.95 : 1 on the Frost Moon floor (rule >= 2.2)
BODY_DK = ("Steel", 9)
PLATE = ("Steel", 14)          # ice armour
CRYSTAL = ("SignalGlow", 9)    # glowing ice crystals
CRYSTAL_BASE = ("Steel", 12)
BELLY = ("Void", 7)
LEG = ("Steel", 10)
PAD = ("Void", 5)
CLAW = ("Hull", 13)
TUSK = ("Hull", 13)
TEETH = ("Hull", 14)
MAW = ("Violet", 3)
FROST = ("SignalGlow", 12)     # frost in the throat
EYE = ("VioletGlow", 11)

HIP_Z = 1.35
UPPER, LOWER = 0.62, 0.66
FRONT_Y, HIND_Y, LEG_X = -0.80, 0.80, 0.66
SOLE = 0.12

BONES = [("root", (0, 0, 0), (0, 0, 0.3), None),
         ("hips", (0, HIND_Y, 1.55), (0, FRONT_Y, 1.60), "root"),
         ("neck", (0, -1.00, 1.70), (0, -1.30, 1.72), "hips"),
         ("head", (0, -1.30, 1.72), (0, -1.95, 1.60), "neck"),
         ("jaw", (0, -1.32, 1.45), (0, -1.95, 1.22), "head")]
LEGS = []
for _front, _tag in ((True, "F"), (False, "H")):
    for _side, _s in (("L", 1), ("R", -1)):
        _x, _y = _s * LEG_X, FRONT_Y if _front else HIND_Y
        _u, _l = "uleg.%s%s" % (_tag, _side), "lleg.%s%s" % (_tag, _side)
        BONES += [(_u, (_x, _y, HIP_Z), (_x, _y, HIP_Z - UPPER), "hips"),
                  (_l, (_x, _y, HIP_Z - UPPER), (_x, _y, HIP_Z - UPPER - LOWER + SOLE), _u)]
        LEGS.append((_tag, _side, _front, _s))


# ---------------------------------------------------------------- parts
def crystal(B, base, h, w, lean, bone):
    """A faceted ice crystal: collar, glowing shaft, point; leaning (dx, dy) per metre of height."""
    m = frame(base, (lean[0], lean[1], 1.0), (1, 0, 0))
    B.loft(m, [rect(w * 1.25, w * 1.25, w * 0.35, -0.05), rect(w * 1.25, w * 1.25, w * 0.35, 0.06)], CRYSTAL_BASE, bone)
    B.loft(m, [rect(w, w, w * 0.3, 0.04), rect(w * 0.92, w * 0.92, w * 0.28, h * 0.72), [(0, 0, h)]], CRYSTAL, bone)


def body(B):
    hb = "hips"
    M = frame((0, 0, 1.55), (0, -1, 0), (1, 0, 0))      # local z forward (-Y), local y = up
    B.loft(M, [rect(1.00, 0.80, 0.20, -1.15, dy=0.05), rect(1.45, 1.10, 0.30, -0.80, dy=0.05),
               rect(1.55, 1.15, 0.32, 0.0, dy=0.05), rect(1.66, 1.26, 0.34, 0.70, dy=0.12),
               rect(1.30, 1.00, 0.28, 1.05, dy=0.08), rect(0.90, 0.70, 0.20, 1.25)], BODY, hb)
    B.box((0, 0.0, 1.02), (1.10, 1.90, 0.12), BELLY, hb, ch=0.1)                                     # belly
    for s in (1, -1):                                                                                # flank ice plates
        B.box((s * 0.80, -0.55, 1.66), (0.12, 0.72, 0.62), PLATE, hb, ch=0.05)
        B.box((s * 0.77, 0.32, 1.60), (0.12, 0.70, 0.56), PLATE, hb, ch=0.05)
        B.box((s * 0.70, 0.95, 1.55), (0.10, 0.36, 0.42), PLATE, hb, ch=0.04)
    B.box((0, -0.75, 2.17), (0.70, 0.60, 0.10), PLATE, hb, ch=0.06)                                   # hump plate
    for y, x, h, w in ((-0.80, 0.0, 0.85, 0.20), (-0.50, 0.30, 0.60, 0.16), (-0.50, -0.30, 0.60, 0.16),
                       (-0.18, 0.0, 0.75, 0.18), (0.14, 0.30, 0.50, 0.14), (0.14, -0.30, 0.50, 0.14),
                       (0.45, 0.0, 0.58, 0.15), (0.76, 0.20, 0.38, 0.12), (0.76, -0.20, 0.38, 0.12)):
        top = 2.20 if y < -0.3 else 2.12 if y < 0.3 else 2.0
        crystal(B, (x, y, top - 0.06), h, w, (x * 0.6, 0.35), hb)


def head(B):
    nb, hd, jb = "neck", "head", "jaw"
    B.loft(frame((0, -0.95, 1.70), (0, -1, 0.05), (1, 0, 0)), [rect(1.00, 0.92, 0.24, 0.0), rect(0.90, 0.80, 0.22, 0.40)],
           BODY, nb)
    H = frame((0, -1.28, 1.72), (0, -1, -0.20), (1, 0, 0))            # local z forward-down, local y ~ up
    B.loft(H, [rect(0.96, 0.78, 0.20, -0.04, dy=0.04), rect(1.02, 0.74, 0.22, 0.24, dy=0.08),
               rect(0.86, 0.56, 0.16, 0.52, dy=0.04), rect(0.62, 0.36, 0.10, 0.70, dy=0.0)], BODY, hd)
    B.box((0, 0.36, 0.18), (1.04, 0.10, 0.34), PLATE, hd, M=H, ch=0.04)                              # brow plate
    B.box((0, 0.27, 0.52), (0.62, 0.08, 0.30), PLATE, hd, M=H, ch=0.03)                              # snout plate
    for s in (1, -1):
        B.box((s * 0.36, 0.20, 0.20), (0.10, 0.07, 0.14), EYE, hd, M=H)                              # eyes
    B.box((0, -0.24, 0.34), (0.74, 0.10, 0.52), MAW, hd, M=H)                                         # roof of the maw
    B.box((0, -0.18, 0.10), (0.40, 0.14, 0.18), FROST, hd, M=H)                                       # frost in the throat
    for k in range(5):                                                                                # upper icicles
        x = -0.30 + k * 0.15
        p = H @ Vector((x, -0.28, 0.58 - abs(x) * 0.5))
        B.loft(frame(p, (0, -0.2, -1)), [rect(0.07, 0.07, 0.0, 0.0), [(0, 0, 0.20 if k % 2 == 0 else 0.15)]], TEETH, hd)
    J = frame((0, -1.32, 1.45), (0, -1, -0.38), (1, 0, 0))
    B.loft(J, [rect(0.86, 0.26, 0.08, 0.0), rect(0.80, 0.24, 0.08, 0.40), rect(0.56, 0.20, 0.06, 0.64)], BODY_DK, jb)
    B.box((0, 0.10, 0.34), (0.66, 0.04, 0.50), MAW, jb, M=J)                                          # tongue / floor
    for k in range(4):                                                                                # lower icicles
        x = -0.24 + k * 0.16
        p = J @ Vector((x, 0.12, 0.56 - abs(x) * 0.4))
        B.loft(frame(p, (0, 0.2, 1)), [rect(0.06, 0.06, 0.0, 0.0), [(0, 0, 0.14)]], TEETH, jb)
    for s in (1, -1):                                                                                 # tusks
        p = J @ Vector((s * 0.36, 0.06, 0.46))
        t1 = frame(p, (s * 0.35, -0.55, 0.75), (1, 0, 0))
        B.loft(t1, [rect(0.13, 0.13, 0.04, 0.0), rect(0.10, 0.10, 0.03, 0.34)], TUSK, jb)
        p2 = t1 @ Vector((0, 0, 0.34))
        B.loft(frame(p2, (s * 0.15, -0.15, 1.0), (1, 0, 0)), [rect(0.10, 0.10, 0.03, 0.0), [(0, 0, 0.32)]], TUSK, jb)


def legs(B):
    for tag, side, front, s in LEGS:
        u, l = "uleg.%s%s" % (tag, side), "lleg.%s%s" % (tag, side)
        x, y = s * LEG_X, FRONT_Y if front else HIND_Y
        top, knee, paw = Vector((x, y, HIP_Z)), Vector((x, y, HIP_Z - UPPER)), Vector((x, y, HIP_Z - UPPER - LOWER + SOLE))
        B.loft(frame(knee, top - knee), [rect(0.42, 0.46, 0.10, -0.06), rect(0.52, 0.56, 0.12, UPPER + 0.10)], LEG, u)
        B.disc(tuple(knee), (1, 0, 0), 0.20, 0.44, BODY_DK, l)                                         # knee
        B.loft(frame(knee + Vector((0, 0, -0.02)), (0, 0, -1)), [rect(0.50, 0.54, 0.10, 0.0), rect(0.50, 0.54, 0.10, 0.14)],
               PLATE, l)                                                                               # ice cuff
        B.loft(frame(paw, knee - paw), [rect(0.38, 0.42, 0.08, 0.04), rect(0.44, 0.48, 0.10, LOWER - SOLE - 0.06)], LEG, l)
        z0 = paw.z - SOLE                                                                              # sole of the pad
        B.loft(IDENT, [rect(0.56, 0.62, 0.12, z0, dx=x, dy=y - 0.04), rect(0.50, 0.54, 0.10, z0 + SOLE + 0.04, dx=x, dy=y - 0.02)],
               PAD, l)                                                                                 # pad
        for k in (-1, 0, 1):                                                                           # claws
            B.loft(frame((x + k * 0.16, y - 0.32, z0 + 0.05), (0, -1, -0.15), (1, 0, 0)),
                   [rect(0.08, 0.08, 0.0, 0.0), [(0, 0, 0.14)]], CLAW, l)
        if front:
            B.box((x + s * 0.06, y - 0.05, HIP_Z - 0.12), (0.18, 0.62, 0.40), PLATE, u, ch=0.04)       # shoulder plate


# ---------------------------------------------------------------- posing
def leg_pose(tag, side, front, hip, paw, extra=0.0):
    """Two-bone IK in the side plane (hip, paw: (y, z)); extra: added to the upper leg (hips pitch compensation)."""
    L1, L2 = UPPER, LOWER - SOLE
    fy, dn = -(paw[0] - hip[0]), hip[1] - paw[1]
    d = min(math.hypot(fy, dn), L1 + L2 - 1e-4)
    phi = math.atan2(fy, dn)
    beta = math.acos(max(-1.0, min(1.0, (L1 * L1 + d * d - L2 * L2) / (2 * L1 * d))))
    kint = math.acos(max(-1.0, min(1.0, (L1 * L1 + L2 * L2 - d * d) / (2 * L1 * L2))))
    if front:
        a, k = phi - beta, -(math.pi - kint)
    else:
        a, k = phi + beta, (math.pi - kint)
    return {"uleg.%s%s" % (tag, side): (-math.degrees(a) + extra, 0, 0), "lleg.%s%s" % (tag, side): (math.degrees(k), 0, 0)}


def stance(hip_z=1.28, shift=0.0, paws=None, only=None, pitch=0.0):
    """All (or `only` the front F / hind H) legs by IK. hip_z: leg root height before the body pitch; pitch: the body's
    x rotation (deg, - = nose up) about its pivot at the hind end; the leg roots move with it and the upper legs are
    compensated, so the paws land where asked. paws: (tag, side) -> (dy from the rest y, z)."""
    p = {}
    py, pz = HIND_Y + shift, 1.55 + hip_z - HIP_Z               # pivot (hips bone head) after the body offset
    c, sn = math.cos(math.radians(pitch)), math.sin(math.radians(pitch))
    for tag, side, front, s in LEGS:
        if only and tag not in only:
            continue
        y0 = FRONT_Y if front else HIND_Y
        oy, oz = y0 - HIND_Y, HIP_Z - 1.55
        root = (py + oy * c - oz * sn, pz + oy * sn + oz * c)
        dy, z = (paws or {}).get((tag, side), (0.0, SOLE))
        p.update(leg_pose(tag, side, front, root, (y0 + dy, z), -pitch))
    p["_hips"] = (0, shift, hip_z - HIP_Z)
    p["hips"] = (pitch, 0, 0)
    return p


NEUTRAL = merged(stance(), {"neck": (-4, 0, 0), "head": (4, 0, 0), "jaw": (6, 0, 0)})
WALK_F = 48
DUTY = 0.75
PHASE = {("H", "L"): 0.0, ("F", "L"): 0.25, ("H", "R"): 0.5, ("F", "R"): 0.75}


def walk_keys():
    travel = SPEED * WALK_F / FPS * DUTY          # planted paw travel
    keys = []
    for f in range(WALK_F + 1):
        paws = {}
        for tag, side, front, s in LEGS:
            ph = (f / WALK_F - PHASE[(tag, side)]) % 1.0
            if ph < DUTY:
                dy, z = -travel / 2 + travel * (ph / DUTY), SOLE
            else:
                u = (ph - DUTY) / (1 - DUTY)
                dy = travel / 2 - travel * (0.5 - 0.5 * math.cos(math.pi * u))
                z = SOLE + 0.16 * math.sin(math.pi * u)
            paws[(tag, side)] = (dy, z)
        ph2 = 2 * math.pi * f / WALK_F
        pitch = 1.2 * math.sin(2 * ph2)
        p = stance(1.27 + 0.02 * math.cos(2 * ph2), 0.0, paws, pitch=pitch)
        p["hips"] = (pitch, 0, 2.5 * math.sin(ph2))
        p["neck"] = (-4 - 2.5 * math.sin(2 * ph2 + 0.6), 0, -3 * math.sin(ph2))
        p["head"] = (4, 0, 2 * math.sin(ph2))
        p["jaw"] = (6 + 3 * math.sin(2 * ph2), 0, 0)
        keys.append((f, p))
    return keys


def attack_keys():
    """36 f: crouch, rear up on the hind legs (f22), hold, slam the front paws down with the maw open (f30), hold."""
    rear = -26.0
    tuck = {"uleg.FL": (-62, 0, 0), "lleg.FL": (95, 0, 0), "uleg.FR": (-58, 0, 0), "lleg.FR": (90, 0, 0)}
    slam_paws = {("F", "L"): (-0.30, SOLE), ("F", "R"): (-0.26, SOLE), ("H", "L"): (0.05, SOLE), ("H", "R"): (0.05, SOLE)}
    k = [(0, merged(NEUTRAL, {})),
         (10, merged(stance(1.18, 0.05, pitch=6), {"neck": (8, 0, 0), "head": (8, 0, 0), "jaw": (4, 0, 0)})),
         (22, merged(stance(1.24, 0.10, only=("H",), pitch=rear), tuck,
                     {"neck": (-12, 0, 0), "head": (-14, 0, 0), "jaw": (26, 0, 0)})),
         (25, merged(stance(1.25, 0.11, only=("H",), pitch=rear - 2), tuck,
                     {"neck": (-14, 0, 0), "head": (-16, 0, 0), "jaw": (28, 0, 0)})),
         (30, merged(stance(1.20, -0.12, slam_paws, pitch=8), {"neck": (8, 0, 0), "head": (4, 0, 0), "jaw": (24, 0, 0)})),
         (36, merged(stance(1.21, -0.10, slam_paws, pitch=6), {"neck": (6, 0, 0), "head": (4, 0, 0), "jaw": (16, 0, 0)}))]
    return k


def hit_keys():
    k = [(0, {}),
         (3, merged(stance(1.24, 0.12, pitch=-7), {"neck": (-16, 0, 0), "head": (-14, 0, 0), "jaw": (22, 0, 0)})),
         (7, merged(stance(1.26, 0.05, pitch=-3), {"neck": (-8, 0, 0), "jaw": (12, 0, 0)})),
         (14, {})]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


def roar_keys():
    """45 f (the threshold stagger, 1.5 s: the frost breath): head up, maw wide open, shakes, settles."""
    up = merged(stance(1.24, 0.08, pitch=-8), {"neck": (-30, 0, 0), "head": (-16, 0, 0), "jaw": (38, 0, 0)})
    k = [(0, {}),
         (8, merged(stance(1.20, -0.04, pitch=4), {"neck": (10, 0, 0), "head": (6, 0, 0), "jaw": (10, 0, 0)})),
         (16, up)]
    for i, f in enumerate(range(19, 37, 3)):
        sh = 5 if i % 2 == 0 else -5
        p = dict(up)
        p["neck"] = (-30, 0, sh)
        p["head"] = (-16, 0, -sh)
        k.append((f, p))
    k += [(41, merged(stance(1.26, 0.02), {"neck": (-8, 0, 0), "head": (2, 0, 0), "jaw": (12, 0, 0)})), (45, {})]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


def death_keys():
    low = stance(0.95, 0.0, {(t, s): (0.02, SOLE) for t, s, _f, _s in LEGS})
    side = {"uleg.FL": (-20, 0, 0), "lleg.FL": (-10, 0, 0), "uleg.FR": (-25, 0, 0), "lleg.FR": (-12, 0, 0),
            "uleg.HL": (25, 0, 0), "lleg.HL": (10, 0, 0), "uleg.HR": (20, 0, 0), "lleg.HR": (14, 0, 0)}
    k = [(0, {}),
         (5, merged(stance(1.24, 0.06, pitch=-8), {"neck": (-26, 0, 0), "head": (-14, 0, 0), "jaw": (34, 0, 0)})),
         (16, merged(low, {"neck": (12, 0, 0), "head": (10, 0, 0), "jaw": (20, 0, 0)})),
         (28, merged(low, side, {"root": (0, 45, 0), "neck": (14, 0, 8), "head": (10, 0, 0), "jaw": (26, 0, 0)})),
         (38, merged(side, {"root": (0, 84, 0), "_hips": (0, 0, -0.10), "neck": (12, 0, 14), "head": (8, 0, 10),
                            "jaw": (30, 0, 0)})),
         (44, merged(side, {"root": (0, 79, 0), "_hips": (0, 0, -0.10), "neck": (13, 0, 12), "head": (8, 0, 9),
                            "jaw": (30, 0, 0)})),
         (54, merged(side, {"root": (0, 86, 0), "_hips": (0, 0, -0.10), "neck": (14, 0, 15), "head": (9, 0, 12),
                            "jaw": (32, 0, 0)}))]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


def make_clip(rig, body, name, frames, loop, keys, report, ground=False):
    """Like char_magmahound.make_clip; ground=True lifts each key so its lowest point touches the floor."""
    rig.animation_data_create()
    rig.animation_data.action = None
    solved = []
    for f, pose in keys:
        cc.apply_pose(rig, pose, 0.0)
        bpy.context.view_layer.update()
        low = cc.min_z(body)
        solved.append((f, pose, -low if ground else 0.0, low))
    report.append("%s: lowest point %+.3f .. %+.3f%s" % (name, min(s[3] for s in solved), max(s[3] for s in solved),
                                                          " (lifted to the floor)" if ground else ""))
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data.action = act
    prev = {}
    for f, pose, dz, _low in solved:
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
    cc.clear_old((NAME, NAME + "_Rig"), CLIPS)
    rig = cc.build_rig(scene, NAME + "_Rig", BONES)
    B = cc.Body(BONES)
    body(B)
    head(B)
    legs(B)
    flat = B.flat_verts()
    ob = B.to_object(NAME, scene, rig, BONES)
    report = ["%s: flat vertices %d, triangles %d (skeletal)" % (NAME, flat, sum(len(p.vertices) - 2 for p in ob.data.polygons))]
    make_clip(rig, ob, "Walk", WALK_F, True, walk_keys(), report)
    make_clip(rig, ob, "Attack", 36, False, attack_keys(), report)
    make_clip(rig, ob, "Hit", 14, False, hit_keys(), report)
    make_clip(rig, ob, "Roar", 45, False, roar_keys(), report)
    make_clip(rig, ob, "Death", 54, False, death_keys(), report, ground=True)
    rig.animation_data.action = bpy.data.actions["Walk"]
    scene.frame_start, scene.frame_end = 0, WALK_F
    return rig, ob, report


if __name__ == "__main__":
    _rig, _body, _report = build()
    if not globals().get("NO_EXPORT"):
        cc.export(_rig, _body, OUT_FBX, OUT_BLEND, CLIPS)
    print("\n".join(_report))
