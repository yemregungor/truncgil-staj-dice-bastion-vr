"""Shield Tank enemy (19). Modelled by Claude in Blender from the developer's concept
(ArtSource/Enemies/ShieldTank/ShieldTank_Concept.png, 3/4 view: very wide barrel chest; small head with two violet eyes
sunk in a raised collar ring; huge rounded shoulder pads; gunmetal joints; big gauntlet forearms and fists; thick
legs with knee pads and flat feet; a tall tower shield with chamfered corners, a violet rim, a glowing inner rim line
and a glowing slit near the top, held on its left side).
No Meshy. The developer left the colours to Claude ("renklerini ayarlarsin kendine göre"): of four tries next to the
Infantry and the Raider (white, steel blue, olive, lavender) Claude chose steel blue (Steel 10; white read as the
Infantry, lavender swallowed the violet shield rim, olive clashed with the violet), shield face Steel 12.
Game numbers (ShieldTank.asset): radius 0.7, height 1.5, speed 0.5 m/s, front shield (projectile damage -50 % in a
120 deg front arc), knockback resistance 0.75. Elite: scale 1.3, speed 0.45.
The shield stands in front of the left half of the body, facing forward (it shows the front-shield rule); the left
forearm points forward in the bind pose and holds it. Bind pose otherwise upright; legs by IK in every clip.
Clips (30 fps): Walk 36 f loop (heavy stomp at 0.5 m/s), Attack 30 f loop (shield bash), Hit 12 f, Death 36 f
(knees give, falls forward onto the shield).
34: Death had the shield's lower edge up to 19 cm under the floor for frames 11-17 (0.2 s; between keys 10 and 18,
make_clip grounds only the keys). In-between keys at 12 / 14 / 16: body linear from key 10 to key 18, the shield arm
swings aside earlier (yaw -85): deepest point -1.1 cm, the feet stay down from frame 14.
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds,
{"PLATE": ("Steel", 10)} sets the plate colour."""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector
import char_common as cc
from char_common import rect, circle, frame, IDENT, merged, leg_ik, Gait

ROOT = r"C:\Dev\DiceSiege"
OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\ShieldTank\ShieldTank.fbx")
OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\ShieldTank\ShieldTank.blend")
NAME = "ShieldTank"
SCENE = "ShieldTank"
FPS = 30
VAT_LIMIT = 2048

PLATE = globals().get("PLATE", ("Steel", 10))     # chest, collar, head, pads, forearms, legs
FACE = globals().get("FACE", ("Steel", 12))       # shield face, lighter than the body: the shield reads first
JOINT = ("Gunmetal", 6)                           # upper arms, elbows, knees, pad trims
CORE = ("Gunmetal", 4)                            # abdomen, crotch, soles, cuffs, fist, shield mount
DARK = ("Gunmetal", 3)                            # visor band
RIM = ("Violet", 7)                               # shield back and rim
GLOW = ("VioletGlow", 10)                         # shield inner rim line and slit
EYE = ("VioletGlow", 11)

# ---------------------------------------------------------------- rig (bind pose: upright, left forearm forward)
BONES = [("root", (0, 0, 0), (0, 0, 0.2), None),
         ("hips", (0, 0, 0.62), (0, 0, 0.74), "root"),
         ("spine", (0, 0, 0.74), (0, 0, 1.25), "hips"),
         ("head", (0, 0, 1.27), (0, 0, 1.45), "spine"),
         ("upperarm.L", (0.56, 0, 1.22), (0.62, 0.02, 0.92), "spine"),
         ("forearm.L", (0.62, 0.02, 0.92), (0.52, -0.30, 0.86), "upperarm.L"),     # holds the shield
         ("upperarm.R", (-0.56, 0, 1.22), (-0.62, 0, 0.92), "spine"),
         ("forearm.R", (-0.62, 0, 0.92), (-0.64, 0, 0.56), "upperarm.R")]
for _side, _s in (("L", 1), ("R", -1)):
    BONES += [("thigh." + _side, (_s * 0.20, 0, 0.62), (_s * 0.23, 0, 0.34), "hips"),
              ("shin." + _side, (_s * 0.23, 0, 0.34), (_s * 0.25, 0, 0.10), "thigh." + _side),
              ("foot." + _side, (_s * 0.25, 0, 0.10), (_s * 0.25, -0.15, 0.03), "shin." + _side)]
JOINTS = {name: (Vector(h), Vector(t)) for name, h, t, _p in BONES}
THIGH = (JOINTS["thigh.L"][0] - JOINTS["thigh.L"][1]).length
SHIN = (JOINTS["shin.L"][0] - JOINTS["shin.L"][1]).length
HIP_Z = 0.62
SOLE, HEEL, TOE = 0.10, 0.11, 0.25


def sloped(ring, z_front, z_back, d):
    """Ring with its height running from z_front (front, -y) to z_back (back, +y) over depth d."""
    return [(x, y, z_front + (z_back - z_front) * (y + d / 2) / d) for x, y, _z in ring]


# ---------------------------------------------------------------- parts
def torso(B):
    sb, hb = "spine", "hips"
    B.loft(IDENT, [rect(0.62, 0.46, 0.10, 0.80), rect(0.86, 0.60, 0.16, 0.98, dy=-0.02),
                   rect(0.92, 0.62, 0.18, 1.18, dy=-0.02), rect(0.74, 0.50, 0.14, 1.30)], PLATE, sb)     # barrel chest
    B.loft(IDENT, [rect(0.46, 0.34, 0.06, 0.70), rect(0.56, 0.40, 0.08, 0.84)], CORE, sb)                # abdomen
    # collar ring around the head: a tube, low at the front (the eyes show), high at the back
    B.loft(IDENT, [rect(0.52, 0.46, 0.13, 1.22), sloped(rect(0.52, 0.46, 0.13), 1.34, 1.50, 0.46),
                   sloped(rect(0.36, 0.30, 0.09), 1.36, 1.48, 0.30), rect(0.36, 0.30, 0.09, 1.24)],
           PLATE, sb, close=True)
    B.loft(IDENT, [rect(0.40, 0.30, 0.06, 0.54), rect(0.50, 0.36, 0.07, 0.72)], PLATE, hb)              # pelvis
    B.box((0, 0, 0.50), (0.24, 0.22, 0.10), CORE, hb)                                                    # crotch
    B.box((0, -0.20, 0.53), (0.20, 0.06, 0.18), PLATE, hb)                                               # front flap


def head(B):
    hb = "head"
    B.loft(IDENT, [rect(0.20, 0.20, 0.05, 1.27), rect(0.24, 0.24, 0.06, 1.40, dy=-0.01),
                   rect(0.18, 0.18, 0.05, 1.47)], PLATE, hb)
    B.box((0, -0.124, 1.385), (0.18, 0.02, 0.05), DARK, hb)                                              # visor band
    for s in (1, -1):
        B.box((s * 0.045, -0.13, 1.39), (0.055, 0.02, 0.024), EYE, hb)


def arm_parts(B):
    for side, s in (("L", 1), ("R", -1)):
        ub, fb = "upperarm." + side, "forearm." + side
        ua, uj = JOINTS[ub]
        fa, fw = JOINTS[fb]
        c, sn = math.cos(math.radians(12)), math.sin(math.radians(12))
        pad = frame((s * 0.60, 0, 1.24), (0, 1, 0), (c, 0, -s * sn))                    # local y = down
        B.loft(pad, [rect(0.34, 0.30, 0.10, -0.20, dy=0.02), rect(0.42, 0.38, 0.12, 0.0),
                     rect(0.36, 0.32, 0.10, 0.18, dy=0.01)], PLATE, ub)
        B.box((s * 0.61, -0.01, 1.04), (0.34, 0.32, 0.06), JOINT, ub)                   # pad trim
        B.loft(frame(ua, uj - ua), [circle(0.09, 0.03, 6), circle(0.09, 0.27, 6)], JOINT, ub)
        B.disc(tuple(uj), (1, 0, 0), 0.10, 0.17, JOINT, fb)                             # elbow
        fr = frame(fw, fa - fw)                                                          # from the wrist up
        B.loft(fr, [rect(0.30, 0.30, 0.09, 0.0), rect(0.27, 0.27, 0.08, 0.30)], PLATE, fb)   # gauntlet
        B.loft(fr, [rect(0.31, 0.31, 0, -0.04), rect(0.31, 0.31, 0, 0.02)], CORE, fb)          # cuff
        if side == "R":
            B.loft(fr, [rect(0.16, 0.18, 0, -0.20), rect(0.18, 0.20, 0, -0.04)], CORE, fb)     # fist
        else:
            B.box((0.50, -0.39, 0.86), (0.12, 0.14, 0.14), CORE, fb)                          # shield mount
            sh = frame((0.34, -0.49, 0.74), (0, -1, 0), (1, 0, 0))                           # local z = front, y = up
            B.loft(sh, [rect(0.80, 1.10, 0.12, -0.04), rect(0.80, 1.10, 0.12, 0.04)], RIM, fb)  # bottom 0.19: clear
            B.loft(sh, [rect(0.70, 1.00, 0.10, 0.04), rect(0.70, 1.00, 0.10, 0.052)], GLOW, fb, cap0=False)  # of the floor
            B.loft(sh, [rect(0.64, 0.94, 0.09, 0.052), rect(0.64, 0.94, 0.09, 0.072)], FACE, fb, cap0=False)  # when leaning
            B.box((0, 0.34, 0.078), (0.40, 0.06, 0.012), GLOW, fb, M=sh)                      # slit


def legs(B):
    for side, s in (("L", 1), ("R", -1)):
        tb, shb, ftb = "thigh." + side, "shin." + side, "foot." + side
        ta, tk = JOINTS[tb]
        sa, sk = JOINTS[shb]
        B.loft(frame(tk, ta - tk), [rect(0.20, 0.22, 0.05, 0.04), rect(0.24, 0.26, 0.06, 0.27)], PLATE, tb)
        B.disc(tuple(tk), (1, 0, 0), 0.075, 0.15, JOINT, shb)                           # knee
        B.box(tuple(tk + Vector((0, -0.13, 0.03))), (0.17, 0.06, 0.15), PLATE, shb)     # knee pad
        B.loft(frame(sk, sa - sk), [rect(0.24, 0.28, 0.06, 0.02, dy=-0.02), rect(0.20, 0.24, 0.05, 0.22)], PLATE, shb)
        B.loft(IDENT, [rect(0.30, 0.36, 0.06, 0.0, dx=sk.x, dy=-0.07), rect(0.30, 0.36, 0.06, 0.05, dx=sk.x, dy=-0.07)],
               CORE, ftb)                                                                 # sole
        B.loft(IDENT, [rect(0.26, 0.30, 0, 0.05, dx=sk.x, dy=-0.06), rect(0.20, 0.20, 0, 0.11, dx=sk.x, dy=-0.03)],
               PLATE, ftb)                                                                # foot top


# ---------------------------------------------------------------- poses
STAND = 0.565       # hip joint height when standing (bind 0.62): knees a little bent


def stand(hip=STAND, hy=0.0, l_ankle=(0.0, SOLE), r_ankle=(0.0, SOLE)):
    return merged(leg_ik("L", (hy, hip), l_ankle, 0, THIGH, SHIN), leg_ik("R", (hy, hip), r_ankle, 0, THIGH, SHIN),
                  {"_hips": (0, hy, hip - HIP_Z)})


NEUTRAL = merged(stand(), {"spine": (6, 0, 0), "head": (-4, 0, 0), "upperarm.R": (-5, 4, 0), "forearm.R": (-15, 0, 0)})

WALK = Gait(speed=0.5, frames=36, stance=22, lift=0.08, heel=HEEL, toe=TOE, sole=SOLE, strike=5, roll=12, fps=FPS)


def walk_keys():
    """Heavy stomp, 36 f (1.2 s): left foot lands at f0, right at f18; body sways over the planted foot; the shield
    arm stays still."""
    keys = []
    n = WALK.frames
    for f in range(0, n + 1):
        g = f % n
        ph = 2 * math.pi * g / n
        hip = STAND - 0.012 - 0.015 * math.cos(2 * ph)          # low at each landing
        la, lp = WALK.path(g)
        ra, rp = WALK.path(g + n / 2)
        up = {
            "_hips": (0.035 * math.sin(ph), 0, hip - HIP_Z),
            "spine": (8 + 1.5 * math.sin(2 * ph), 3 * math.sin(ph), 4 * math.cos(ph)),
            "head": (-6, -2 * math.sin(ph), -2 * math.cos(ph)),
            "upperarm.R": (-(2 + 10 * math.cos(ph - 0.4)), 4, 0),
            "forearm.R": (-(15 + 4 * math.cos(ph - 0.7)), 0, 0),
            "upperarm.L": (-1.5 * math.cos(ph), 0, 0),
        }
        legs_ = merged(leg_ik("L", (0, hip), la, lp, THIGH, SHIN), leg_ik("R", (0, hip), ra, rp, THIGH, SHIN))
        roll = math.degrees(math.asin(up["_hips"][0] / (hip - SOLE)))      # legs lean against the sway: feet stay put
        for side in ("L", "R"):
            x, _y, z = legs_["thigh." + side]
            legs_["thigh." + side] = (x, roll, z)
            x, _y, z = legs_["foot." + side]
            legs_["foot." + side] = (x, -roll, z)                            # and the soles stay flat
        keys.append((f, merged(legs_, up)))
    return keys


def attack_keys():
    """30 f loop: draw the shield back, lunge and bash it into the barricade, hold, recover."""
    feet = dict(l_ankle=(-0.10, SOLE), r_ankle=(0.12, SOLE))
    k = [
        (0, stand(0.55, 0.0, **feet), {"spine": (8, 0, 0), "head": (-4, 0, 0), "upperarm.L": (0, 0, 0),
                                       "upperarm.R": (-5, 6, 0), "forearm.R": (-20, 0, 0)}),
        (8, stand(0.545, 0.06, **feet), {"spine": (-6, 0, -6), "head": (4, 0, 4), "upperarm.L": (14, 0, 0),
                                         "upperarm.R": (-15, 8, 0), "forearm.R": (-30, 0, 0)}),
        (13, stand(0.53, -0.10, **feet), {"spine": (20, 0, 5), "head": (-14, 0, -3), "upperarm.L": (-32, 0, 0),
                                          "upperarm.R": (12, 12, 0), "forearm.R": (-15, 0, 0)}),
        (17, stand(0.53, -0.11, **feet), {"spine": (21, 0, 5), "head": (-15, 0, -3), "upperarm.L": (-34, 0, 0),
                                          "upperarm.R": (14, 12, 0), "forearm.R": (-15, 0, 0)}),
        (23, stand(0.545, -0.04, **feet), {"spine": (13, 0, 2), "head": (-8, 0, 0), "upperarm.L": (-10, 0, 0),
                                           "upperarm.R": (0, 8, 0), "forearm.R": (-18, 0, 0)}),
    ]
    keys = [(f, merged(legs_, up)) for f, legs_, up in k]
    keys.append((30, keys[0][1]))
    return keys


def hit_keys():
    k = [
        (0, {}),
        (2, {"root": (-4, 0, 0), "spine": (1, 0, 3), "head": (-14, 0, 0), "upperarm.R": (12, 14, 0),
             "forearm.R": (-35, 0, 0), "upperarm.L": (8, 0, 0)}),
        (5, {"root": (-2, 0, 0), "spine": (4, 0, 1), "head": (-8, 0, 0)}),
        (12, {}),
    ]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


def lerp_pose(a, b, t):
    """34: pose between a and b (Euler degrees / "_hips" offset per bone, linear)."""
    return {n: tuple(x + (y - x) * t for x, y in zip(a.get(n, (0, 0, 0)), b.get(n, (0, 0, 0)))) for n in set(a) | set(b)}


def death_keys():
    """Jolt, knees give, falls forward onto the shield, small bounce, still."""
    deep = stand(0.46)          # not deeper: the shield would reach the floor first
    flat = stand(0.60)
    k = [
        (0, {}),
        (4, {"spine": (-8, 0, 6), "head": (-15, 0, 8), "upperarm.R": (10, 20, 0)}),
        (10, merged(deep, {"spine": (14, 0, 0), "head": (-8, 0, 0), "upperarm.L": (-22, -10, 0),
                           "upperarm.R": (-10, 10, 0)})),                                   # the shield sags, then drops aside
        (18, merged(deep, {"root": (45, 0, 0), "spine": (20, 0, 0), "head": (-15, 0, 0), "upperarm.L": (0, -70, 0),
                           "upperarm.R": (-40, 25, 0)})),
        (23, merged(flat, {"root": (85, 0, 0), "spine": (8, 0, 0), "head": (-25, 0, 10), "upperarm.L": (0, -80, 0),
                           "upperarm.R": (0, 60, 0), "forearm.R": (0, 0, 0)})),
        (27, merged(flat, {"root": (79, 0, 0), "spine": (10, 0, 0), "head": (-22, 0, 10), "upperarm.L": (0, -82, 0),
                           "upperarm.R": (0, 64, 0), "forearm.R": (0, 0, 0)})),
        (32, merged(flat, {"root": (86, 0, 0), "spine": (8, 0, 0), "head": (-25, 0, 14), "upperarm.L": (0, -84, 0),
                           "upperarm.R": (0, 66, 0), "forearm.R": (0, 0, 0)})),
        (36, merged(flat, {"root": (86, 0, 0), "spine": (8, 0, 0), "head": (-26, 0, 15), "upperarm.L": (0, -84, 0),
                           "upperarm.R": (0, 66, 0), "forearm.R": (0, 0, 0)})),
    ]
    keys = [(f, merged(NEUTRAL, p)) for f, p in k]
    # 34: in-between keys so the shield does not cut through the floor while he tips over (see the docstring)
    a, b = dict(keys)[10], dict(keys)[18]
    for f, arm in ((12, (-25, -50, 0)), (14, (-15, -85, 0)), (16, (-5, -85, 0))):
        p = lerp_pose(a, b, (f - 10) / 8.0)
        p["upperarm.L"] = arm
        keys.append((f, p))
    keys.sort(key=lambda kv: kv[0])
    return keys


# ---------------------------------------------------------------- main
def build():
    scene = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    bpy.context.window.scene = scene
    scene.render.fps = FPS
    cc.clear_old((NAME, NAME + "_Rig"))
    rig = cc.build_rig(scene, NAME + "_Rig", BONES)
    B = cc.Body(BONES)
    torso(B)
    head(B)
    arm_parts(B)
    legs(B)
    flat = B.flat_verts()
    body = B.to_object(NAME, scene, rig, BONES)
    report = ["flat vertices %d / %d, triangles %d, plate %s" %
              (flat, VAT_LIMIT, sum(len(p.vertices) - 2 for p in body.data.polygons), PLATE)]
    cc.make_clip(rig, body, "Walk", WALK.frames, True, walk_keys(), report, ground=False)
    cc.make_clip(rig, body, "Attack", 30, True, attack_keys(), report, ground=False)
    cc.make_clip(rig, body, "Hit", 12, False, hit_keys(), report)
    cc.make_clip(rig, body, "Death", 36, False, death_keys(), report)
    rig.animation_data.action = bpy.data.actions["Walk"]
    scene.frame_start, scene.frame_end = 0, WALK.frames
    return rig, body, report


if __name__ == "__main__":
    _rig, _body, _report = build()
    if not globals().get("NO_EXPORT"):
        cc.export(_rig, _body, OUT_FBX, OUT_BLEND)
    print("\n".join(_report))
