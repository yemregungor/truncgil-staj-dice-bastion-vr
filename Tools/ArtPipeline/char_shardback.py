"""Shardback (25, Design Session #25 K4: Frost Moon's native enemy) and its Shard (the small piece it splits into).
Modelled by Claude in Blender without a concept (the developer was away: "ben gelene kadar 6 adımı bitir"); if he does not
like it, it is rebuilt from a Nano Banana Pro concept like the others (19).
A low ice beetle: a faceted carapace of pale ice plates (Steel) with a row of glowing ice crystals along the back
(SignalGlow; from above: a pale shell with cyan spikes, unlike the white Infantry, copper Raider, steel-blue Shield Tank
and lavender Courier), a dark navy underside, a dark wedge head with two violet glowing eyes (the swarm's colour, 18) and
two mandibles, six dark legs.
Game numbers (Shardback.asset): radius 0.5, height 0.8, 0.8 m/s, does not freeze, splits into 2 Shards on death.
Shard.asset: the same model at SCALE 0.5, radius 0.28, 1.6 m/s (VAT walkSpeed plays the walk faster).
38 (yayın öncesi temizlik, 25'in notu): the Shard's walk clip was the Shardback's scaled down (0.4 m/s) and played 4x to
reach 1.6 m/s: a frantic leg blur. Now its clip walks at CLIP_SPEED 0.6 m/s (stride x1.5, swing +-24 deg) and the prefab's
walkSpeed is 1.6 / 0.6 = 2.67 (cadence 4 Hz instead of 6). Measured (planted tip travel vs. the clip's ground speed,
closest same-side tips): 0.4 m/s 96 % / 12 cm, 0.6 m/s 91 % / 7.6 cm, 0.8 m/s 85 % / 6.2 cm (the tip slides more).
Rig: root, hips (the body; pivot at the back legs so the front can rear up), head, 6 legs x (femur, tibia) = 15 bones,
every part rigid on one bone. Clips (30 fps): Walk 20 f loop (tripod gait, planted tips move back at 0.8 m/s x SCALE),
Attack 30 f loop (rears up, stabs with the front legs and mandibles), Hit 12 f, Death 36 f (legs give, body drops,
legs curl up).
Built in Blender space (Z up, facing -Y, its left is +X) like the other characters; Unity receives it facing +z.
35 (Faz 1 açıkları, madde 11; developer: "Ekleyelim"): infected by the swarm (18: native life the swarm has taken over, violet
machine parts): a dark machine collar with a violet light strip between head and shell, a hexagonal implant with a violet
core on the front of the carapace, a short antenna with a violet tip at the back. Same rig, clips and game numbers.
Run inside Blender: runpy.run_path(path, run_name="__main__", init_globals={...}); {"NO_EXPORT": True} only builds,
{"SCALE": 0.5, "NAME": "Shard"} builds the Shard."""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector, Quaternion
import char_common as cc
from char_common import rect, circle, frame, IDENT, merged

ROOT = r"C:\Dev\DiceSiege"
NAME = globals().get("NAME", "Shardback")
SCALE = globals().get("SCALE", 1.0)
OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies", NAME, NAME + ".fbx")
OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies", NAME, NAME + ".blend")
SCENE = NAME
FPS = 30
VAT_LIMIT = 2048
SPEED = globals().get("CLIP_SPEED", 0.6 if NAME == "Shard" else 0.8 * SCALE)   # walk clip speed (m/s); the game's speed
                             # comes from moveSpeed / VAT walkSpeed (38: the Shard's own clip speed, see the docstring)

SHELL = ("Steel", 13)        # carapace plates
SHELL_HI = ("Steel", 15)     # top ridge plates
SHELL_LO = ("Steel", 10)     # side skirt
BELLY = ("Void", 6)
HEAD = ("Gunmetal", 4)
JAW = ("Gunmetal", 9)
LEG = ("Gunmetal", 5)
LEG_LO = ("Void", 8)
TIP = ("Steel", 12)
CRYSTAL = ("SignalGlow", 11)
CRYSTAL_HI = ("SignalGlow", 13)
EYE = ("VioletGlow", 11)
MECH = ("Gunmetal", 7)       # 35: the swarm's machine parts
MECH_HI = ("Gunmetal", 10)
VGLOW = ("VioletGlow", 11)
VGLOW_HI = ("VioletGlow", 13)

Z0 = 0.38                    # shell centre height (bind pose)
HIP_Z = 0.32
LEG_Y = (-0.26, 0.0, 0.26)   # leg roots along the body (front, middle, back)
LEG_SPLAY = (-0.16, 0.0, 0.16)


def S(v):
    return tuple(c * SCALE for c in v)


def leg_points(i, s):
    y = LEG_Y[i]
    hip = (s * 0.30, y, HIP_Z)
    knee = (s * 0.55, y + LEG_SPLAY[i] * 0.6, 0.50)
    tip = (s * 0.74, y + LEG_SPLAY[i] * 1.5, 0.0)
    return hip, knee, tip


BONES = [("root", (0, 0, 0), S((0, 0, 0.2)), None),
         ("hips", S((0, 0.26, Z0)), S((0, -0.10, Z0)), "root"),
         ("head", S((0, -0.44, 0.38)), S((0, -0.72, 0.38)), "hips")]
for _i in range(3):
    for _side, _s in (("L", 1), ("R", -1)):
        _h, _k, _t = leg_points(_i, _s)
        BONES += [("femur.%d.%s" % (_i + 1, _side), S(_h), S(_k), "hips"),
                  ("tibia.%d.%s" % (_i + 1, _side), S(_k), S(_t), "femur.%d.%s" % (_i + 1, _side))]


# ---------------------------------------------------------------- parts
def section(w, top, bot, s, n=8, dz=0.0):
    """Cross-section ring of the carapace in a frame whose local z runs along the body (+Y, backward) and whose
    local y is world -Z: an octagon, round on top (height top), flatter below (bot)."""
    pts = []
    for j in range(n):
        a = 2 * math.pi * (j + 0.5) / n
        x, z = w / 2 * math.cos(a), math.sin(a)
        z = (top if z > 0 else bot) * z + dz
        pts.append((x * SCALE, -z * SCALE, s * SCALE))
    return pts


def shell(B):
    hb = "hips"
    M = frame(S((0, 0, Z0)), (0, 1, 0), (1, 0, 0))
    prof = [(-0.42, 0.50, 0.16, 0.08), (-0.28, 0.82, 0.29, 0.13), (-0.05, 0.96, 0.36, 0.15),
            (0.20, 0.92, 0.34, 0.15), (0.42, 0.72, 0.25, 0.12), (0.58, 0.34, 0.11, 0.06)]
    B.loft(M, [section(w, t, b, s) for s, w, t, b in prof], SHELL, hb)
    # skirt: a lower band of darker plates around the sides
    B.loft(M, [section(w * 1.04, 0.05, b * 1.05, s, dz=-0.03) for s, w, t, b in prof[1:5]], SHELL_LO, hb)
    # belly
    B.loft(M, [section(w * 0.80, 0.02, b * 1.25, s, dz=-0.04) for s, w, t, b in prof[:5]], BELLY, hb)
    # ice crystals along the back: a middle row of three tall ones, two side rows of smaller ones
    spikes = [((0, -0.14, 0.33), 0.30, (0, 0.35, 1)), ((0, 0.10, 0.34), 0.36, (0, 0.45, 1)),
              ((0, 0.33, 0.26), 0.26, (0, 0.8, 1)),
              ((0.24, -0.04, 0.27), 0.20, (0.7, 0.3, 1)), ((-0.24, -0.04, 0.27), 0.20, (-0.7, 0.3, 1)),
              ((0.22, 0.22, 0.25), 0.18, (0.7, 0.6, 1)), ((-0.22, 0.22, 0.25), 0.18, (-0.7, 0.6, 1))]
    for k, ((x, y, z), h, d) in enumerate(spikes):
        m = frame(S((x, y, Z0 + z - 0.04)), d, (1, 0, 0))
        r = 0.065 if k < 3 else 0.05
        base = [((r * math.cos(2 * math.pi * j / 4 + 0.4)) * SCALE, (r * math.sin(2 * math.pi * j / 4 + 0.4)) * SCALE, 0.0)
                for j in range(4)]
        mid = [(p[0] * 0.8, p[1] * 0.8, h * 0.55 * SCALE) for p in base]
        B.loft(m, [base, mid, [(0, 0, h * SCALE)]], CRYSTAL if k % 2 else CRYSTAL_HI, hb)


def head(B):
    hd = "head"
    M = frame(S((0, -0.38, 0.38)), (0, -1, 0), (1, 0, 0))     # local z forward (-Y), local y = world -Z
    B.loft(M, [rect(0.48 * SCALE, 0.30 * SCALE, 0.07 * SCALE, 0.0), rect(0.46 * SCALE, 0.30 * SCALE, 0.08 * SCALE, 0.16 * SCALE),
               rect(0.38 * SCALE, 0.24 * SCALE, 0.07 * SCALE, 0.28 * SCALE, dy=0.02 * SCALE),
               rect(0.20 * SCALE, 0.12 * SCALE, 0.04 * SCALE, 0.37 * SCALE, dy=0.05 * SCALE)], HEAD, hd)
    # brow plate (pale, like the shell) over the eyes
    B.box(S((0, -0.52, 0.535)), S((0.42, 0.20, 0.04)), SHELL, hd)
    for s in (1, -1):
        # eyes look forward and up (toward the game camera)
        e = frame(S((s * 0.12, -0.645, 0.47)), (s * 0.25, -0.65, 0.72), (1, 0, 0))
        B.loft(e, [rect(0.11 * SCALE, 0.08 * SCALE, 0.0, 0.0), rect(0.10 * SCALE, 0.07 * SCALE, 0.0, 0.03 * SCALE)], EYE, hd)
        # mandible: from the side of the mouth, forward and inward to a point
        j = frame(S((s * 0.13, -0.70, 0.31)), (-s * 0.35, -1, -0.15), (0, 0, 1))
        B.loft(j, [rect(0.06 * SCALE, 0.05 * SCALE, 0.0, 0.0), rect(0.05 * SCALE, 0.04 * SCALE, 0.0, 0.12 * SCALE),
                   [(0, 0, 0.22 * SCALE)]], JAW, hd)


def legs(B):
    for i in range(3):
        for side, s in (("L", 1), ("R", -1)):
            fb, tb = "femur.%d.%s" % (i + 1, side), "tibia.%d.%s" % (i + 1, side)
            h, k, t = (Vector(S(p)) for p in leg_points(i, s))
            B.loft(frame(h, k - h), [rect(0.075 * SCALE, 0.085 * SCALE, 0.015 * SCALE, -0.04 * SCALE),
                                     rect(0.06 * SCALE, 0.07 * SCALE, 0.012 * SCALE, (k - h).length)], LEG, fb)
            L = (t - k).length
            B.loft(frame(k, t - k), [rect(0.07 * SCALE, 0.07 * SCALE, 0.012 * SCALE, -0.03 * SCALE),
                                     rect(0.05 * SCALE, 0.05 * SCALE, 0.01 * SCALE, L * 0.72)], LEG_LO, tb)
            B.loft(frame(k, t - k), [rect(0.05 * SCALE, 0.05 * SCALE, 0.0, L * 0.70), [(0, 0, L)]], TIP, tb, cap0=False)


def infected(B):
    """35: the swarm's machine parts (violet = the enemy side, 17 K4)."""
    # collar between head and shell (moves with the head), violet strip on top
    B.box(S((0, -0.41, 0.40)), S((0.52, 0.09, 0.30)), MECH, "head", ch=0.03 * SCALE)
    B.box(S((0, -0.41, 0.555)), S((0.30, 0.06, 0.025)), VGLOW, "head")
    # hexagonal implant on the front of the carapace, tilted with the slope, violet core
    m = frame(S((0, -0.27, 0.655)), (0, -0.35, 1), (1, 0, 0))
    B.loft(m, [circle(0.12 * SCALE, 0.0, 6), circle(0.10 * SCALE, 0.045 * SCALE, 6)], MECH_HI, "hips")
    B.loft(m, [circle(0.055 * SCALE, 0.04 * SCALE, 6), [(0, 0, 0.11 * SCALE)]], VGLOW_HI, "hips")
    # antenna at the back, leaning back, violet tip
    a = frame(S((0.10, 0.42, 0.52)), (0.15, 0.6, 1), (1, 0, 0))
    B.loft(a, [rect(0.035 * SCALE, 0.035 * SCALE, 0.0, 0.0), rect(0.025 * SCALE, 0.025 * SCALE, 0.0, 0.22 * SCALE)], MECH, "hips")
    B.loft(a, [rect(0.045 * SCALE, 0.045 * SCALE, 0.0, 0.22 * SCALE), [(0, 0, 0.30 * SCALE)]], VGLOW, "hips")


# ---------------------------------------------------------------- posing
def legpose(i, side, fwd, lift, curl=0.0):
    """fwd: tip swing forward (deg, about the vertical through the hip), lift: femur raised (deg), curl: tibia folded
    under (deg)."""
    s = 1 if side == "L" else -1
    return {"femur.%d.%s" % (i, side): (0, -s * lift, -s * fwd), "tibia.%d.%s" % (i, side): (0, s * curl, 0)}


TRIPOD_A = (("1", "L"), ("2", "R"), ("3", "L"))
WALK_F = 20
SWING = 15.0                 # deg either side: stride per half cycle = 2 * reach * tan(15) ~ 0.27 m (x SCALE)
REACH = 0.44


def walk_amp():
    # half a cycle (WALK_F / 2 frames) must move the planted tip back by SPEED * time
    stride = SPEED * (WALK_F / 2) / FPS
    return math.degrees(math.atan(stride / 2 / (REACH * SCALE)))


def walk_keys():
    amp = walk_amp()
    keys = []
    for f in range(WALK_F + 1):
        p = {}
        for i in (1, 2, 3):
            for side in ("L", "R"):
                inA = (str(i), side) in TRIPOD_A
                ph = ((f / WALK_F) + (0.0 if inA else 0.5)) % 1.0
                if ph < 0.5:                       # stance: tip planted, sweeps back
                    a, lift = amp - 2 * amp * (ph / 0.5), 0.0
                else:                              # swing: forward with a lift
                    u = (ph - 0.5) / 0.5
                    a = -amp + 2 * amp * (0.5 - 0.5 * math.cos(math.pi * u))
                    lift = 16 * math.sin(math.pi * u)
                # the swept angle is about the hip; a front / back leg's rest direction is splayed, the swing adds to it
                p.update(legpose(i, side, a, lift, lift * 0.6))
        ph2 = 2 * math.pi * f / WALK_F
        p["_hips"] = (0, 0, 0.012 * SCALE * math.cos(2 * ph2))
        p["hips"] = (0, 0, 2.5 * math.sin(ph2))
        p["head"] = (0, 0, -3 * math.sin(ph2))
        keys.append((f, p))
    return keys


def neutral():
    p = {}
    for i in (1, 2, 3):
        for side in ("L", "R"):
            p.update(legpose(i, side, 0, 0, 0))
    return p


NEUTRAL = neutral()


def attack_keys():
    """30 f loop: rears up on the back legs, the front legs lift and stab forward with the mandibles."""
    def pose(rear, front_fwd, front_lift, head_x, mid_lift=0.0):
        p = dict(NEUTRAL)
        p["hips"] = (rear, 0, 0)
        p["head"] = (head_x, 0, 0)
        for side in ("L", "R"):
            p.update(legpose(1, side, front_fwd, front_lift, front_lift * 0.4))
            p.update(legpose(2, side, 0, mid_lift, 0))
        return p
    keys = [(0, pose(0, 0, 0, 0)),
            (8, pose(-14, 18, 38, -12, 8)),
            (12, pose(6, 30, 6, 16, 0)),
            (16, pose(4, 22, 2, 10, 0)),
            (22, pose(-4, 8, 12, -4, 2)),
            (30, pose(0, 0, 0, 0))]
    return keys


def hit_keys():
    k = [(0, {}),
         (2, {"_hips": (0, 0.07 * SCALE, 0.03 * SCALE), "hips": (-8, 0, 4), "head": (-12, 0, 0),
              **legpose(1, "L", 8, 14, 10), **legpose(1, "R", 8, 14, 10)}),
         (5, {"_hips": (0, 0.03 * SCALE, 0.01 * SCALE), "hips": (-3, 0, 2), "head": (-4, 0, 0)}),
         (12, {})]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


def death_keys():
    """Shudders, the legs give way and splay out, the body drops onto its belly, the legs curl up."""
    def splay(lift, curl, fwd_scale=1.0):
        p = {}
        for i, f in ((1, 18), (2, 0), (3, -18)):
            for side in ("L", "R"):
                p.update(legpose(i, side, f * fwd_scale, lift, curl))
        return p
    drop = -0.14
    k = [(0, {}),
         (3, {"_hips": (0, 0.03 * SCALE, 0.02 * SCALE), "hips": (-6, 0, 6), "head": (-10, 0, 8), **splay(6, 4)}),
         (8, {"_hips": (0, 0, drop * 0.5 * SCALE), "hips": (4, 4, -4), "head": (8, 0, -6), **splay(18, 10)}),
         (13, {"_hips": (0, 0, drop * SCALE), "hips": (6, -3, 2), "head": (18, 0, 4), **splay(32, 28)}),
         (17, {"_hips": (0, 0, (drop + 0.025) * SCALE), "hips": (4, -2, 1), "head": (14, 0, 4), **splay(38, 46)}),
         (22, {"_hips": (0, 0, drop * SCALE), "hips": (5, -3, 2), "head": (20, 0, 5), **splay(44, 70, 1.2)}),
         (36, {"_hips": (0, 0, drop * SCALE), "hips": (5, -3, 2), "head": (22, 0, 5), **splay(46, 76, 1.2)})]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


def make_clip(rig, body, name, frames, loop, keys, report):
    """char_common.make_clip without the biped foot report; poses keep the tips where they are (ground=False)."""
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


def tip_slide(rig, body):
    """Measured foot sliding: how far the planted tip of leg 2.L moves over its stance vs. the clip's ground speed."""
    sc = bpy.context.scene
    rig.animation_data.action = bpy.data.actions["Walk"]
    pts = []
    for f in range(0, WALK_F // 2 + 1):
        sc.frame_set(f)
        pb = rig.pose.bones["tibia.2.R"]
        pts.append((rig.matrix_world @ pb.tail).copy())
    d = (pts[-1] - pts[0])
    return "tip 2.R over the stance: dy %+.3f m (clip %.3f m), dz max %.3f" % (
        d.y, SPEED * (WALK_F / 2) / FPS, max(abs(p.z) for p in pts))


# ---------------------------------------------------------------- main
def build():
    scene = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    bpy.context.window.scene = scene
    scene.render.fps = FPS
    cc.clear_old((NAME, NAME + "_Rig"))
    rig = cc.build_rig(scene, NAME + "_Rig", BONES)
    B = cc.Body(BONES)
    shell(B)
    head(B)
    legs(B)
    infected(B)   # 35
    flat = B.flat_verts()
    body = B.to_object(NAME, scene, rig, BONES)
    report = ["%s: flat vertices %d / %d, triangles %d, scale %.2f, walk swing %.1f deg" %
              (NAME, flat, VAT_LIMIT, sum(len(p.vertices) - 2 for p in body.data.polygons), SCALE, walk_amp())]
    make_clip(rig, body, "Walk", WALK_F, True, walk_keys(), report)
    make_clip(rig, body, "Attack", 30, True, attack_keys(), report)
    make_clip(rig, body, "Hit", 12, False, hit_keys(), report)
    make_clip(rig, body, "Death", 36, False, death_keys(), report)
    report.append(tip_slide(rig, body))
    rig.animation_data.action = bpy.data.actions["Walk"]
    scene.frame_start, scene.frame_end = 0, WALK_F
    return rig, body, report


if __name__ == "__main__":
    _rig, _body, _report = build()
    if not globals().get("NO_EXPORT"):
        cc.export(_rig, _body, OUT_FBX, OUT_BLEND)
    print("\n".join(_report))
