"""Raider enemy (19). Modelled by Claude in Blender from the developer's concept (ArtSource/Enemies/Raider/Raider_Front.png:
a lean, hunched robot; small wedge head with one round violet eye; big light chest and shoulder plates; gunmetal limbs
with violet joint discs; forearms ending in long blades with a glowing violet edge; crouched legs, pointed feet).
No Meshy (developer: "meshy olmadan deneyelim"); no side view was available, depth and hunch are Claude's.
Changes from the concept: the eye sits on the face (in the 3/4 image it is on the side of the turned head) so the game
camera sees it; the blades are shorter (0.46 m instead of ~0.8, they reached the floor) and swept back.
Plate colour: the developer wanted it different from the Infantry's white (from above both were one white mass);
of four tries next to the Infantry (white, lavender, steel blue, copper) he chose copper (Copper 11).
Bind pose upright (spine and legs straight); the hunch and the crouch are in every animation.
Game numbers (Raider.asset): radius 0.35, height 1.3, speed 1.8 m/s (zigzag) -> Walk is a run cycle at 1.8 m/s.
Clips (30 fps): Walk 16 f loop (run with short flight phases, legs by IK), Attack 30 f loop (alternating slashes),
Hit 12 f, Death 36 f (falls forward, toward the castle).
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds,
{"PLATE": ("Steel", 11)} changes the plate colour."""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector
import char_common as cc
from char_common import rect, circle, frame, IDENT, merged, leg, leg_ik, Gait

ROOT = r"C:\Dev\DiceSiege"
OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\Raider\Raider.fbx")
OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\Raider\Raider.blend")
NAME = "Raider"
SCENE = "Raider"
FPS = 30
VAT_LIMIT = 2048

PLATE = globals().get("PLATE", ("Copper", 11))   # head shell, chest, shoulder pads (developer chose D, copper)
JOINT = ("Violet", 6)                              # joint discs, belt
COLLAR = ("Violet", 7)
LIMB = ("Gunmetal", 7)                             # forearms, thighs
LIMB_DK = ("Gunmetal", 5)                          # upper arms, shins, abdomen, knee guards
CORE = ("Gunmetal", 4)                             # crotch, feet, wrist collars, spurs
DARK = ("Gunmetal", 3)                             # neck, eye rim, chest split
BLADE = ("Gunmetal", 8)
EDGE = ("VioletGlow", 10)
EYE = ("VioletGlow", 11)

# ---------------------------------------------------------------- rig (bind pose upright)
L_ARM = (((0.26, 0.0, 1.03), (0.30, 0.0, 0.86)), ((0.30, 0.0, 0.86), (0.33, 0.0, 0.56)))
L_LEG = (((0.11, 0.0, 0.69), (0.14, 0.0, 0.37)), ((0.14, 0.0, 0.37), (0.17, 0.0, 0.07)),
         ((0.17, 0.0, 0.07), (0.17, -0.12, 0.02)))                       # splayed: feet wide like the concept


def mx(p, s):
    return (p[0] * s, p[1], p[2])


BONES = [("root", (0, 0, 0), (0, 0, 0.2), None),
         ("hips", (0, 0, 0.69), (0, 0, 0.80), "root"),
         ("spine", (0, 0, 0.80), (0, 0, 1.10), "hips"),
         ("head", (0, 0, 1.12), (0, 0, 1.40), "spine")]
for _side, _s in (("L", 1), ("R", -1)):
    (_ua, _ub), (_fa, _fb) = L_ARM
    BONES += [("upperarm." + _side, mx(_ua, _s), mx(_ub, _s), "spine"),
              ("forearm." + _side, mx(_fa, _s), mx(_fb, _s), "upperarm." + _side)]
    (_ta, _tb), (_sa, _sb), (_ka, _kb) = L_LEG
    BONES += [("thigh." + _side, mx(_ta, _s), mx(_tb, _s), "hips"),
              ("shin." + _side, mx(_sa, _s), mx(_sb, _s), "thigh." + _side),
              ("foot." + _side, mx(_ka, _s), mx(_kb, _s), "shin." + _side)]
JOINTS = {name: (Vector(h), Vector(t)) for name, h, t, _p in BONES}
THIGH = (Vector(L_LEG[0][0]) - Vector(L_LEG[0][1])).length
SHIN = (Vector(L_LEG[1][0]) - Vector(L_LEG[1][1])).length
HIP_Z = L_LEG[0][0][2]
SOLE, HEEL, TOE = 0.07, 0.05, 0.17


# ---------------------------------------------------------------- parts
def head(B):
    hb = "head"
    # wedge hood: vertical face (1.20-1.30), a lip jutting over the eye (1.34), sloping to the back of the top
    B.loft(IDENT, [rect(0.12, 0.14, 0.03, 1.15, dy=0.02), rect(0.20, 0.27, 0.06, 1.20),
                   rect(0.21, 0.28, 0.06, 1.30, dy=-0.005), rect(0.24, 0.34, 0.07, 1.34, dy=-0.03),
                   rect(0.14, 0.22, 0.04, 1.42, dy=0.03)], PLATE, hb)
    eye = frame((0, -0.145, 1.255), (0, -1, 0), (1, 0, 0))
    B.loft(eye, [circle(0.058, -0.01), circle(0.058, 0.02)], DARK, hb)                   # rim
    B.loft(eye, [circle(0.045, 0.015), circle(0.045, 0.032)], EYE, hb)                    # eye
    B.box((0, 0, 1.12), (0.08, 0.08, 0.10), DARK, hb)                                    # neck


def torso(B):
    sb, hb = "spine", "hips"
    B.loft(IDENT, [rect(0.28, 0.20, 0.06, 0.90), rect(0.36, 0.24, 0.08, 1.00, dy=-0.01),
                   rect(0.30, 0.20, 0.07, 1.10)], PLATE, sb)                             # chest
    B.box((0, -0.132, 1.0), (0.018, 0.012, 0.16), DARK, sb)                              # split between the plates
    B.box((0, 0, 1.115), (0.15, 0.12, 0.03), COLLAR, sb)
    B.loft(IDENT, [rect(0.13, 0.10, 0.02, 0.74), rect(0.17, 0.12, 0.03, 0.88)], LIMB_DK, sb)   # abdomen
    B.loft(IDENT, [rect(0.22, 0.15, 0.04, 0.66), rect(0.25, 0.16, 0.04, 0.75)], JOINT, hb)     # belt
    B.loft(IDENT, [rect(0.09, 0.09, 0, 0.56), rect(0.17, 0.13, 0, 0.67)], CORE, hb)            # crotch


def arm_parts(B):
    for side, s in (("L", 1), ("R", -1)):
        ub, fb = "upperarm." + side, "forearm." + side
        ua, uj = JOINTS[ub]
        fa, fw = JOINTS[fb]
        c, sn = math.cos(math.radians(18)), math.sin(math.radians(18))
        pad = frame((s * 0.27, 0.0, 1.07), (0, 1, 0), (c, 0, -s * sn))                    # outer side lower
        B.loft(pad, [rect(0.17, 0.09, 0.035, -0.12, dy=0.01), rect(0.21, 0.12, 0.045, 0.0),
                     rect(0.18, 0.10, 0.04, 0.11, dy=0.005)], PLATE, ub)                 # local y = down
        B.loft(frame(ua, uj - ua), [circle(0.042, 0.03, 6), circle(0.042, 0.17, 6)], LIMB_DK, ub)   # upper arm
        B.disc(tuple(uj), (1, 0, 0), 0.05, 0.075, JOINT, fb)                             # elbow
        fr = frame(fw, fa - fw)                                                          # from the wrist up
        B.loft(fr, [rect(0.09, 0.10, 0.02, 0.0), rect(0.075, 0.09, 0.02, 0.29)], LIMB, fb)
        B.loft(fr, [rect(0.10, 0.11, 0.02, -0.04), rect(0.10, 0.11, 0.02, 0.01)], CORE, fb)  # wrist collar
        d = Vector((s * 0.22, 0.55, -0.80)).normalized()                                 # out, back, down
        bl = frame(Vector(fw) + Vector((0, 0, -0.03)), d, (s, 0, 0))                    # local +x = outer edge
        B.loft(bl, [rect(0.05, 0.022, 0, 0.0), rect(0.08, 0.024, 0, 0.06), rect(0.07, 0.02, 0, 0.37),
                    [(-0.02, 0, 0.46)]], BLADE, fb)
        B.box((0.042, 0, 0.225), (0.012, 0.026, 0.33), EDGE, fb, M=bl)                  # glowing outer edge


def legs(B):
    for side, s in (("L", 1), ("R", -1)):
        tb, shb, ftb = "thigh." + side, "shin." + side, "foot." + side
        ta, tk = JOINTS[tb]
        sa, sk = JOINTS[shb]
        B.disc((s * 0.11, 0, 0.67), (1, 0, 0), 0.048, 0.07, JOINT, tb)                    # hip
        B.loft(frame(tk, ta - tk), [rect(0.075, 0.085, 0.02, 0.04), rect(0.095, 0.11, 0.025, 0.29)], LIMB, tb)
        B.disc(tuple(tk), (1, 0, 0), 0.048, 0.085, JOINT, shb)                           # knee
        B.box(tuple(tk + Vector((0, -0.055, 0.025))), (0.065, 0.03, 0.11), LIMB_DK, shb)  # knee guard
        B.loft(frame(sk, sa - sk), [rect(0.065, 0.075, 0.02, 0.03), rect(0.08, 0.10, 0.02, 0.27)], LIMB_DK, shb)
        B.box(tuple(sa + (sk - sa) * 0.25 + Vector((0, 0.065, 0))), (0.03, 0.05, 0.12), CORE, shb)   # rear spur
        B.disc(tuple(sk), (1, 0, 0), 0.033, 0.06, JOINT, ftb)                            # ankle
        B.loft(IDENT, [rect(0.085, 0.22, 0.035, 0.0, dx=sk.x, dy=-0.06),
                       rect(0.06, 0.13, 0.025, 0.06, dx=sk.x, dy=-0.03)], CORE, ftb)      # pointed foot


# ---------------------------------------------------------------- poses
HUNCH = 30          # spine forward lean (deg), every clip
CROUCH = 0.57       # hip joint height when standing (bind pose 0.69)


def stand(hip=CROUCH, l_ankle=(0.0, SOLE), r_ankle=(0.0, SOLE)):
    return merged(leg_ik("L", (0, hip), l_ankle, 0, THIGH, SHIN), leg_ik("R", (0, hip), r_ankle, 0, THIGH, SHIN),
                  {"_hips": (0, 0, hip - HIP_Z)})


def arm(side, net, out, fore, spine_x):
    """Arm pose by its angle in the world: net = forward (-) / back (+) swing from hanging straight down, measured
    after the spine's lean (a forward lean alone swings hanging arms back by the same angle); out = sideways (deg,
    + away from the body); fore = forearm bend (- = forward)."""
    s = 1 if side == "L" else -1
    return {"upperarm." + side: (net - spine_x, -s * out, 0), "forearm." + side: (fore, 0, 0)}


def arms(l, r, spine_x):
    return merged(arm("L", *l, spine_x), arm("R", *r, spine_x))


LOOK = -HUNCH - 10   # head against the hunch: the face (and the eye) points 10 deg up, toward the game camera
RELAXED = (25, 14, -15)                    # blades trailing back and down, tips off the floor
NEUTRAL = merged(stand(), arms(RELAXED, RELAXED, HUNCH), {"spine": (HUNCH, 0, 0), "head": (LOOK, 0, 0)})

RUN = Gait(speed=1.8, frames=16, stance=6, lift=0.13, heel=HEEL, toe=TOE, sole=SOLE, strike=6, roll=20, fps=FPS)


def walk_keys():
    """Run, 16 f: left foot lands at f0, right at f8; flight f6-8 and f14-16. Every frame keyed."""
    keys = []
    n = RUN.frames
    for f in range(0, n + 1):
        g = f % n
        ph = 2 * math.pi * g / n
        hip = CROUCH - 0.025 * math.cos(2 * math.pi * (g - 3) / (n / 2))     # low at mid-stance, high in flight
        la, lp = RUN.path(g)
        ra, rp = RUN.path(g + n / 2)
        sx = HUNCH + 4 + 2 * math.sin(2 * ph)
        up = merged({
            "_hips": (0.01 * math.sin(ph), 0, hip - HIP_Z),
            "spine": (sx, -2 * math.sin(ph), 6 * math.cos(ph)),
            "head": (LOOK - 6, 0, -3 * math.cos(ph)),
        }, arms((28 + 10 * math.cos(ph - 0.4), 12, -(15 + 5 * math.cos(ph - 0.7))),
                (28 - 10 * math.cos(ph - 0.4), 12, -(15 - 5 * math.cos(ph - 0.7))), sx))
        keys.append((f, merged(leg_ik("L", (0, hip), la, lp, THIGH, SHIN),
                               leg_ik("R", (0, hip), ra, rp, THIGH, SHIN), up)))
    return keys


def attack_keys():
    """30 f loop: guard with both blades raised in front; the right blade winds up over the shoulder and slashes
    across, then the left one."""
    base = merged(stand(0.55, (-0.12, SOLE), (0.10, SOLE)), {"head": (LOOK - 5, 0, 0)})
    guard, wind, cut = (-50, 20, -60), (-150, 45, -40), (-45, -10, -20)
    k = [(0, guard, guard, (HUNCH + 5, 0, 0)),
         (5, guard, wind, (HUNCH, 0, -15)),
         (9, guard, cut, (HUNCH + 10, 0, 15)),
         (12, guard, guard, (HUNCH + 6, 0, 5)),
         (17, wind, guard, (HUNCH, 0, 15)),
         (21, cut, guard, (HUNCH + 10, 0, -15)),
         (25, guard, guard, (HUNCH + 6, 0, -4))]
    keys = [(f, merged(base, arms(l, r, sp[0]), {"spine": sp})) for f, l, r, sp in k]
    keys.append((30, keys[0][1]))
    return keys


def hit_keys():
    flung = (20, 35, -50)
    k = [
        (0, {}),
        (2, merged({"root": (-8, 0, 0), "spine": (HUNCH - 14, 0, 5), "head": (-HUNCH - 15, 0, 0)},
                   arms(flung, flung, HUNCH - 14))),
        (5, merged({"root": (-4, 0, 0), "spine": (HUNCH - 6, 0, 2), "head": (-HUNCH - 5, 0, 0)},
                   arms(RELAXED, RELAXED, HUNCH - 6))),
        (12, {}),
    ]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


def death_keys():
    """Jolt back, knees give, topple forward onto the face (toward the castle), small bounce, arms spread, legs out."""
    deep = stand(0.40, (0.03, SOLE), (0.03, SOLE))
    flat = stand(0.66, (0.02, SOLE), (0.02, SOLE))
    spread = lambda a: {"upperarm.L": (0, -a, 0), "upperarm.R": (0, a, 0), "forearm.L": (0, 0, 0),
                        "forearm.R": (0, 0, 0)}
    k = [
        (0, {}),
        (3, merged({"root": (-5, 0, 0), "spine": (HUNCH - 15, 0, 8), "head": (-HUNCH - 15, 0, 10)},
                   arms((0, 40, -20), (0, 40, -20), HUNCH - 15))),
        (8, merged(deep, {"spine": (HUNCH + 15, 0, 0), "head": (-15, 0, 0)},
                   arms((35, 20, -10), (35, 20, -10), HUNCH + 15))),
        (14, merged(deep, {"root": (45, 0, 0), "spine": (HUNCH + 10, 0, 0), "head": (-30, 0, 0)},
                    arms((0, 60, -30), (0, 60, -30), HUNCH + 10))),
        (19, merged(flat, {"root": (88, 0, 0), "spine": (10, 0, 0), "head": (-35, 0, 15)}, spread(80))),
        (23, merged(flat, {"root": (80, 0, 0), "spine": (14, 0, 0), "head": (-30, 0, 12)}, spread(84))),
        (28, merged(flat, {"root": (90, 0, 0), "spine": (8, 0, 0), "head": (-35, 0, 18)}, spread(86))),
        (36, merged(flat, {"root": (90, 0, 0), "spine": (8, 0, 0), "head": (-36, 0, 20)}, spread(86))),
    ]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


# ---------------------------------------------------------------- main
def build():
    scene = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    bpy.context.window.scene = scene
    scene.render.fps = FPS
    cc.clear_old((NAME, NAME + "_Rig"))
    rig = cc.build_rig(scene, NAME + "_Rig", BONES)
    B = cc.Body(BONES)
    head(B)
    torso(B)
    arm_parts(B)
    legs(B)
    flat = B.flat_verts()
    body = B.to_object(NAME, scene, rig, BONES)
    report = ["flat vertices %d / %d, triangles %d, plate %s" %
              (flat, VAT_LIMIT, sum(len(p.vertices) - 2 for p in body.data.polygons), PLATE)]
    cc.make_clip(rig, body, "Walk", RUN.frames, True, walk_keys(), report, ground=False)
    cc.make_clip(rig, body, "Attack", 30, True, attack_keys(), report, ground=False)
    cc.make_clip(rig, body, "Hit", 12, False, hit_keys(), report)
    cc.make_clip(rig, body, "Death", 36, False, death_keys(), report)
    rig.animation_data.action = bpy.data.actions["Walk"]
    scene.frame_start, scene.frame_end = 0, RUN.frames
    return rig, body, report


if __name__ == "__main__":
    _rig, _body, _report = build()
    if not globals().get("NO_EXPORT"):
        cc.export(_rig, _body, OUT_FBX, OUT_BLEND)
    print("\n".join(_report))
