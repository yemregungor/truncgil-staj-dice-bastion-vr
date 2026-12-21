"""Scrap Golem (26, Home Moon's boss; GDD 5.1's "Bone Golem" idea moved to the station). Built by Claude in Blender without a
concept (the developer left the bosses' look to Claude: "Ben bossların görünüşünü falan sana bırakıyorum ... eğer
beğenmezsem hepsini cila aşamasında hallederiz").
A hunched three-metre golem the swarm has welded together from the outpost's own scrap: a light hull reactor housing for a
chest with the swarm's violet core glowing behind a grille (enemy identity, 18), a small sensor head with a violet visor
sunk between the shoulders, two cargo containers for shoulders (olive and teal: the station's crate colours), a back rack
of two exhaust stacks and a small dish, pipe upper arms, hull-plated forearms ending in engine-block fists, short
piston legs on crate feet.
The three "shed" parts are each rigid on their own bone (plate.A: left container, plate.B: right container, plate.C:
back rack): at each health threshold the game scales one of them to zero (EnemyAnimator.Shed) and Scrap Crawlers come out
(ShedAction): the golem visibly falls apart, gets smaller and faster.
SKELETAL (16, K3: bosses use bones, not VAT): the FBX keeps the rig and the clips; Unity plays them with an Animator.
Clips (30 fps): Walk 48 f loop (heavy shuffle at 0.45 m/s; the game scales the playback with the real speed),
Attack 36 f (both fists overhead, slam at f30 = 1.0 s: the strike lands when the strike windup ends),
Hit 14 f, Roar 45 f (the threshold stagger: rears up, arms spread, shakes), Death 54 f (buckles, falls forward).
Built in Blender space (Z up, facing -Y, its left is +X). Unity receives it facing +z.
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds."""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector
import char_common as cc
from char_common import rect, circle, frame, IDENT, merged, mirror, leg_ik, Gait

ROOT = r"C:\Dev\DiceSiege"
NAME = "ScrapGolem"
SCENE = NAME
OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\ScrapGolem\ScrapGolem.fbx")
OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\ScrapGolem\ScrapGolem.blend")
FPS = 30
CLIPS = ("Walk", "Attack", "Hit", "Roar", "Death")

HULL = ("Hull", 9)            # chest housing
HULL_HI = ("Hull", 11)        # brow, antenna, dish
PLATE = ("Hull", 10)          # forearm plates, knee pads
FRAME = ("Gunmetal", 4)       # core frame, caps
DARK = ("Gunmetal", 3)
JOINT = ("Gunmetal", 5)
PIPE = ("Gunmetal", 8)        # upper arms
CORE = ("Gunmetal", 6)        # pelvis, abdomen
THIGHC = ("Gunmetal", 7)
SHINC = ("Steel", 8)
HEADC = ("Steel", 9)
FIST = ("Iron", 10)
KNUCKLE = ("Iron", 12)
FOOT = ("Iron", 8)
SOLEC = ("Iron", 6)
OLIVE, OLIVE_DK, OLIVE_HI = ("Olive", 10), ("Olive", 7), ("Olive", 12)
TEAL, TEAL_DK, TEAL_HI = ("Teal", 9), ("Teal", 6), ("Teal", 12)
GLOW = ("VioletGlow", 10)     # chest core
EYE = ("VioletGlow", 11)
STRIP = ("VioletGlow", 9)     # forearm and knee lights

# ---------------------------------------------------------------- rig
BONES = [("root", (0, 0, 0), (0, 0, 0.3), None),
         ("hips", (0, 0, 1.05), (0, 0, 1.25), "root"),
         ("spine", (0, 0, 1.25), (0, -0.05, 1.75), "hips"),
         ("chest", (0, -0.05, 1.75), (0, -0.10, 2.45), "spine"),
         ("head", (0, -0.40, 2.38), (0, -0.52, 2.70), "chest"),
         ("plate.A", (0.98, 0.05, 2.55), (0.98, 0.05, 2.90), "chest"),     # left container
         ("plate.B", (-0.98, 0.05, 2.55), (-0.98, 0.05, 2.90), "chest"),   # right container
         ("plate.C", (0, 0.55, 2.25), (0, 0.70, 2.80), "chest")]           # back rack
for _side, _s in (("L", 1), ("R", -1)):
    BONES += [("upperarm." + _side, (_s * 0.98, 0, 2.35), (_s * 1.18, 0, 1.60), "chest"),
              ("forearm." + _side, (_s * 1.18, 0, 1.60), (_s * 1.22, -0.12, 0.95), "upperarm." + _side),
              ("thigh." + _side, (_s * 0.42, 0, 1.05), (_s * 0.46, 0, 0.62), "hips"),
              ("shin." + _side, (_s * 0.46, 0, 0.62), (_s * 0.48, 0, 0.18), "thigh." + _side),
              ("foot." + _side, (_s * 0.48, 0, 0.18), (_s * 0.48, -0.35, 0.06), "shin." + _side)]
JOINTS = {name: (Vector(h), Vector(t)) for name, h, t, _p in BONES}
THIGH = (JOINTS["thigh.L"][0] - JOINTS["thigh.L"][1]).length
SHIN = (JOINTS["shin.L"][0] - JOINTS["shin.L"][1]).length
HIP_Z = 1.05
SOLE, HEEL, TOE = 0.18, 0.22, 0.36


# ---------------------------------------------------------------- parts
def torso(B):
    hb, sb, cb = "hips", "spine", "chest"
    B.loft(IDENT, [rect(0.80, 0.60, 0.10, 0.90), rect(0.96, 0.70, 0.12, 1.10), rect(0.90, 0.66, 0.11, 1.26)], CORE, hb)
    B.box((0, -0.36, 1.06), (0.46, 0.08, 0.24), PLATE, hb)                                          # front flap
    B.loft(IDENT, [rect(0.72, 0.56, 0.12, 1.22), rect(0.88, 0.66, 0.15, 1.50, dy=-0.02),
                   rect(0.96, 0.70, 0.16, 1.76, dy=-0.04)], CORE, sb)                               # abdomen
    for x in (-0.22, 0.22):                                                                         # belly pipes
        B.loft(frame((x, -0.36, 1.22), (0, -0.15, 1)), [circle(0.06, 0.0, 6), circle(0.06, 0.52, 6)], JOINT, sb)
    B.box((0, -0.38, 1.47), (0.30, 0.06, 0.26), PLATE, sb)
    # reactor housing chest, hunched forward
    B.loft(IDENT, [rect(1.20, 0.90, 0.20, 1.70, dy=-0.05), rect(1.76, 1.16, 0.30, 2.02, dy=-0.10),
                   rect(1.86, 1.22, 0.32, 2.40, dy=-0.08), rect(1.50, 1.02, 0.26, 2.66, dy=0.0)], HULL, cb)
    B.loft(IDENT, [rect(1.80, 1.19, 0.31, 2.13, dy=-0.09), rect(1.80, 1.19, 0.31, 2.22, dy=-0.09)], DARK, cb)  # band
    # core: dark frame, violet glow, grille bars (front face ~y -0.70)
    F = frame((0, -0.66, 2.32), (0, -1, 0.10), (1, 0, 0))          # local z out of the chest, local y up
    B.loft(F, [rect(0.70, 0.62, 0.18, 0.0), rect(0.70, 0.62, 0.18, 0.10)], FRAME, cb)
    B.loft(F, [rect(0.52, 0.46, 0.13, 0.08), rect(0.52, 0.46, 0.13, 0.115)], GLOW, cb, cap0=False)
    for x in (-0.13, 0.0, 0.13):
        B.box((x, 0, 0.13), (0.045, 0.50, 0.03), FRAME, cb, M=F)
    # side vents and the collar behind the head
    for s in (1, -1):
        B.box((s * 0.93, -0.10, 2.05), (0.06, 0.50, 0.30), DARK, cb)
    B.box((0, -0.18, 2.62), (0.80, 0.50, 0.16), JOINT, cb)


def head(B):
    hb = "head"
    B.loft(IDENT, [rect(0.46, 0.38, 0.06, 2.34, dy=-0.50), rect(0.52, 0.42, 0.07, 2.52, dy=-0.51),
                   rect(0.44, 0.34, 0.06, 2.70, dy=-0.50)], HEADC, hb)
    B.box((0, -0.72, 2.53), (0.40, 0.03, 0.075), EYE, hb)                                           # visor
    B.box((0, -0.67, 2.66), (0.58, 0.20, 0.06), HULL_HI, hb)                                         # brow
    for s in (1, -1):                                                                                # antenna stubs
        B.loft(frame((s * 0.16, -0.46, 2.70), (s * 0.15, 0.2, 1)), [circle(0.025, 0.0, 6), circle(0.018, 0.22, 6)],
               HULL_HI, hb)
        B.loft(frame((s * 0.16, -0.46, 2.70), (s * 0.15, 0.2, 1)), [circle(0.04, 0.22, 6), [(0, 0, 0.29)]], EYE, hb)


def container(B, bone, s, col, dk, hi):
    """A cargo container on the shoulder: long axis front-back, ribs on the outer face, a lighter lid."""
    c = Vector((s * 1.00, 0.05, 2.80))
    w, d, h = 0.80, 0.98, 0.58
    B.box(tuple(c), (w, d, h), col, bone, ch=0.03)
    B.box(tuple(c + Vector((0, 0, h / 2 + 0.02))), (w - 0.10, d - 0.10, 0.04), hi, bone)            # lid
    for k in range(4):                                                                               # ribs
        y = -d / 2 + 0.14 + k * (d - 0.28) / 3
        B.box(tuple(c + Vector((s * (w / 2 + 0.015), y, 0))), (0.03, 0.05, h - 0.08), dk, bone)
    for y in (-d / 2 - 0.015, d / 2 + 0.015):                                                        # door frames
        B.box(tuple(c + Vector((0, y, 0))), (w - 0.06, 0.03, h - 0.06), dk, bone)
    B.box(tuple(c + Vector((-s * 0.10, 0, -h / 2 - 0.06))), (0.50, 0.70, 0.10), JOINT, bone)        # mount


def back_rack(B):
    pb = "plate.C"
    for x in (-0.30, 0.30):
        M = frame((x, 0.58, 2.05), (0, 0.15, 1))
        B.loft(M, [circle(0.13, 0.0, 8), circle(0.13, 0.85, 8)], HULL, pb)
        B.loft(M, [circle(0.15, 0.62, 8), circle(0.15, 0.70, 8)], STRIP, pb)
        B.loft(M, [circle(0.16, 0.85, 8), circle(0.16, 0.95, 8)], FRAME, pb)
    D = frame((0, 0.80, 2.62), (0, 0.6, 0.8))                       # small dish, facing up and back
    B.loft(D, [circle(0.06, 0.0, 10), circle(0.10, 0.04, 10), circle(0.34, 0.14, 10), circle(0.36, 0.17, 10)],
           HULL_HI, pb, cap0=True, cap1=False)
    B.loft(D, [circle(0.03, 0.04, 6), [(0, 0, 0.36)]], JOINT, pb)
    B.box((0, 0.55, 2.30), (0.86, 0.16, 0.34), JOINT, pb)                                           # rack frame


def arms(B):
    for side, s in (("L", 1), ("R", -1)):
        ub, fb = "upperarm." + side, "forearm." + side
        ua, uj = JOINTS[ub]
        fa, fw = JOINTS[fb]
        B.disc(tuple(ua), (1, 0, 0), 0.27, 0.30, JOINT, ub)                                          # shoulder
        B.loft(frame(ua, uj - ua), [circle(0.17, 0.10, 8), circle(0.16, (uj - ua).length - 0.05, 8)], PIPE, ub)
        for t in (0.30, 0.50):                                                                       # pipe rings
            B.loft(frame(ua, uj - ua), [circle(0.19, t * 0.75, 8), circle(0.19, t * 0.75 + 0.06, 8)], JOINT, ub)
        B.disc(tuple(uj), (1, 0, 0), 0.20, 0.32, JOINT, fb)                                          # elbow
        fr = frame(fw, fa - fw)                                                                      # wrist -> elbow
        L = (fa - fw).length
        B.loft(fr, [rect(0.44, 0.44, 0.10, 0.02), rect(0.54, 0.52, 0.12, L * 0.50), rect(0.42, 0.42, 0.10, L - 0.04)],
               PLATE, fb)
        B.box((s * 0.25, 0, L * 0.5), (0.03, 0.10, L * 0.55), STRIP, fb, M=fr)                       # light strip
        # engine-block fist below the wrist
        fist = frame(fw, fw - fa)
        B.loft(fist, [rect(0.54, 0.50, 0.08, -0.04), rect(0.62, 0.58, 0.10, 0.20), rect(0.56, 0.52, 0.08, 0.44)], FIST, fb)
        for k in range(4):                                                                           # knuckles
            x = -0.21 + k * 0.14
            B.box((x, -0.20, 0.38), (0.10, 0.12, 0.12), KNUCKLE, fb, M=fist)
        B.box((0, 0.0, 0.47), (0.40, 0.40, 0.04), DARK, fb, M=fist)                                  # flat bottom


def legs(B):
    for side, s in (("L", 1), ("R", -1)):
        tb, shb, ftb = "thigh." + side, "shin." + side, "foot." + side
        ta, tk = JOINTS[tb]
        sa, sk = JOINTS[shb]
        B.disc(tuple(ta), (1, 0, 0), 0.20, 0.30, JOINT, tb)                                          # hip joint
        B.loft(frame(tk, ta - tk), [rect(0.36, 0.40, 0.08, 0.05), rect(0.46, 0.50, 0.10, THIGH - 0.02)], THIGHC, tb)
        B.disc(tuple(tk), (1, 0, 0), 0.15, 0.30, JOINT, shb)                                         # knee
        B.box(tuple(tk + Vector((0, -0.25, 0.04))), (0.32, 0.10, 0.28), PLATE, shb, ch=0.03)         # knee pad
        B.box(tuple(tk + Vector((0, -0.305, 0.04))), (0.16, 0.02, 0.05), STRIP, shb)
        B.loft(frame(sk, sa - sk), [rect(0.44, 0.48, 0.10, 0.04), rect(0.36, 0.40, 0.08, SHIN - 0.04)], SHINC, shb)
        # crate foot
        B.loft(IDENT, [rect(0.50, 0.78, 0.04, 0.0, dx=sk.x, dy=-0.12), rect(0.50, 0.78, 0.04, 0.10, dx=sk.x, dy=-0.12)],
               SOLEC, ftb)
        B.loft(IDENT, [rect(0.44, 0.62, 0.04, 0.10, dx=sk.x, dy=-0.08), rect(0.38, 0.46, 0.04, 0.22, dx=sk.x, dy=-0.04)],
               FOOT, ftb)
        B.box((sk.x, -0.52, 0.06), (0.46, 0.06, 0.08), KNUCKLE, ftb)                                 # toe plate


# ---------------------------------------------------------------- poses
STAND = 1.00


def stand(hip=STAND, hy=0.0, l_ankle=(0.0, SOLE), r_ankle=(0.0, SOLE)):
    return merged(leg_ik("L", (hy, hip), l_ankle, 0, THIGH, SHIN), leg_ik("R", (hy, hip), r_ankle, 0, THIGH, SHIN),
                  {"_hips": (0, hy, hip - HIP_Z)})


UPPER = {"spine": (8, 0, 0), "chest": (6, 0, 0), "head": (-12, 0, 0),
         "upperarm.L": (-6, -4, 0), "forearm.L": (-14, 0, 0), "upperarm.R": (-6, 4, 0), "forearm.R": (-14, 0, 0)}
NEUTRAL = merged(stand(), UPPER)

WALK = Gait(speed=0.45, frames=48, stance=28, lift=0.12, heel=HEEL, toe=TOE, sole=SOLE, strike=5, roll=10, fps=FPS)


def walk_keys():
    """Heavy shuffle: left foot lands at f0, right at f24; the body rolls over the planted foot, the fists swing
    opposite to the legs."""
    keys = []
    n = WALK.frames
    for f in range(0, n + 1):
        g = f % n
        ph = 2 * math.pi * g / n
        hip = STAND - 0.02 - 0.025 * math.cos(2 * ph)
        la, lp = WALK.path(g)
        ra, rp = WALK.path(g + n / 2)
        up = {
            "_hips": (0.06 * math.sin(ph), 0, hip - HIP_Z),
            "spine": (9 + 2 * math.sin(2 * ph), 3 * math.sin(ph), 5 * math.cos(ph)),
            "chest": (6, 2 * math.sin(ph), 3 * math.cos(ph)),
            "head": (-13, -3 * math.sin(ph), -4 * math.cos(ph)),
            "upperarm.L": (-(4 + 14 * math.cos(ph + math.pi)), -4, 0),
            "forearm.L": (-(16 + 6 * math.cos(ph + math.pi - 0.6)), 0, 0),
            "upperarm.R": (-(4 + 14 * math.cos(ph)), 4, 0),
            "forearm.R": (-(16 + 6 * math.cos(ph - 0.6)), 0, 0),
        }
        legs_ = merged(leg_ik("L", (0, hip), la, lp, THIGH, SHIN), leg_ik("R", (0, hip), ra, rp, THIGH, SHIN))
        roll = math.degrees(math.asin(up["_hips"][0] / (hip - SOLE)))
        for side in ("L", "R"):
            x, _y, z = legs_["thigh." + side]
            legs_["thigh." + side] = (x, roll, z)
            x, _y, z = legs_["foot." + side]
            legs_["foot." + side] = (x, -roll, z)
        keys.append((f, merged(legs_, up)))
    return keys


def both(up, fore, out=0.0):
    """Both arms the same: upperarm swing (deg, - = forward / up), forearm bend, spread out sideways."""
    return {"upperarm.L": (up, -out, 0), "forearm.L": (fore, 0, 0), "upperarm.R": (up, out, 0), "forearm.R": (fore, 0, 0)}


def attack_keys():
    """36 f: raise both fists overhead (f20), hold (f24), slam them down in front (f30 = 1.0 s), hold."""
    feet = dict(l_ankle=(-0.14, SOLE), r_ankle=(0.14, SOLE))
    k = [
        (0, stand(1.00, 0.0, **feet), merged(UPPER, {})),
        (8, stand(1.00, 0.04, **feet), merged({"spine": (-2, 0, 0), "chest": (-6, 0, 0), "head": (-14, 0, 0)},
                                              both(-80, -40, 6))),
        (20, stand(1.02, 0.08, **feet), merged({"spine": (-10, 0, 0), "chest": (-14, 0, 0), "head": (-20, 0, 0)},
                                               both(-165, -30, 10))),
        (24, stand(1.02, 0.09, **feet), merged({"spine": (-11, 0, 0), "chest": (-15, 0, 0), "head": (-22, 0, 0)},
                                               both(-168, -32, 10))),
        (30, stand(0.84, -0.12, **feet), merged({"spine": (24, 0, 0), "chest": (22, 0, 0), "head": (6, 0, 0)},
                                                both(-58, -6, 4))),
        (36, stand(0.86, -0.10, **feet), merged({"spine": (22, 0, 0), "chest": (20, 0, 0), "head": (2, 0, 0)},
                                                both(-55, -8, 4))),
    ]
    return [(f, merged(legs_, up)) for f, legs_, up in k]


def hit_keys():
    k = [
        (0, {}),
        (3, {"root": (-5, 0, 0), "spine": (2, 0, 4), "chest": (-10, 0, 3), "head": (-28, 0, 0),
             "upperarm.L": (14, -10, 0), "forearm.L": (-40, 0, 0), "upperarm.R": (10, 8, 0), "forearm.R": (-35, 0, 0)}),
        (7, {"root": (-2, 0, 0), "spine": (6, 0, 1), "chest": (2, 0, 0), "head": (-18, 0, 0)}),
        (14, {}),
    ]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


def roar_keys():
    """45 f (the threshold stagger, 1.5 s): gathers, rears up with the arms spread, shakes, settles."""
    rear = merged({"spine": (-14, 0, 0), "chest": (-18, 0, 0), "head": (-34, 0, 0)}, both(-60, -30, 95))
    k = [(0, {}),
         (8, merged({"spine": (16, 0, 0), "chest": (14, 0, 0), "head": (-4, 0, 0)}, both(-20, -50, 10))),
         (16, rear)]
    for i, f in enumerate(range(19, 37, 3)):
        sh = 6 if i % 2 == 0 else -6
        p = dict(rear)
        p["chest"] = (-18, 0, sh)
        p["head"] = (-34, 0, -sh * 0.8)
        k.append((f, p))
    k += [(40, merged({"spine": (4, 0, 0), "chest": (2, 0, 0), "head": (-14, 0, 0)}, both(-20, -24, 20))),
          (45, {})]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


def death_keys():
    """Jolt, the knees buckle, falls forward onto its fists and chest, a small bounce, still."""
    low = stand(0.80)
    k = [
        (0, {}),
        (6, {"spine": (-8, 0, 6), "chest": (-14, 0, 4), "head": (-30, 0, 8), "upperarm.L": (10, -30, 0),
             "upperarm.R": (6, 24, 0)}),
        (16, merged(low, {"spine": (22, 0, -4), "chest": (14, 0, 0), "head": (-10, 0, 0), "upperarm.L": (-10, -8, 0),
                          "forearm.L": (-30, 0, 0), "upperarm.R": (-16, 6, 0)})),
        (28, merged(low, {"root": (40, 0, 0), "spine": (22, 0, 0), "chest": (10, 0, 0), "head": (-20, 0, 0),
                          "upperarm.L": (-120, -20, 0), "upperarm.R": (-110, 20, 0)})),
        (38, merged(stand(0.95), {"root": (84, 0, 0), "spine": (6, 0, 0), "chest": (4, 0, 0), "head": (-30, 0, 12),
                                  "upperarm.L": (-165, -28, 0), "forearm.L": (-6, 0, 0),
                                  "upperarm.R": (-160, 30, 0), "forearm.R": (-6, 0, 0)})),
        (44, merged(stand(0.95), {"root": (78, 0, 0), "spine": (8, 0, 0), "chest": (4, 0, 0), "head": (-28, 0, 12),
                                  "upperarm.L": (-160, -30, 0), "forearm.L": (-12, 0, 0),
                                  "upperarm.R": (-155, 32, 0), "forearm.R": (-12, 0, 0)})),
        (54, merged(stand(0.95), {"root": (86, 0, 0), "spine": (6, 0, 0), "chest": (4, 0, 0), "head": (-32, 0, 14),
                                  "upperarm.L": (-166, -30, 0), "forearm.L": (-4, 0, 0),
                                  "upperarm.R": (-161, 32, 0), "forearm.R": (-4, 0, 0)})),
    ]
    return [(f, merged(NEUTRAL, p)) for f, p in k]


# ---------------------------------------------------------------- main
def build():
    scene = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    bpy.context.window.scene = scene
    scene.render.fps = FPS
    cc.clear_old((NAME, NAME + "_Rig"), CLIPS)
    rig = cc.build_rig(scene, NAME + "_Rig", BONES)
    B = cc.Body(BONES)
    torso(B)
    head(B)
    container(B, "plate.A", 1, OLIVE, OLIVE_DK, OLIVE_HI)
    container(B, "plate.B", -1, TEAL, TEAL_DK, TEAL_HI)
    back_rack(B)
    arms(B)
    legs(B)
    flat = B.flat_verts()
    body = B.to_object(NAME, scene, rig, BONES)
    report = ["%s: flat vertices %d, triangles %d (skeletal, no VAT limit)" %
              (NAME, flat, sum(len(p.vertices) - 2 for p in body.data.polygons))]
    cc.make_clip(rig, body, "Walk", WALK.frames, True, walk_keys(), report, ground=False)
    cc.make_clip(rig, body, "Attack", 36, False, attack_keys(), report, ground=False)
    cc.make_clip(rig, body, "Hit", 14, False, hit_keys(), report)
    cc.make_clip(rig, body, "Roar", 45, False, roar_keys(), report)
    cc.make_clip(rig, body, "Death", 54, False, death_keys(), report)
    rig.animation_data.action = bpy.data.actions["Walk"]
    scene.frame_start, scene.frame_end = 0, WALK.frames
    return rig, body, report


if __name__ == "__main__":
    _rig, _body, _report = build()
    if not globals().get("NO_EXPORT"):
        cc.export(_rig, _body, OUT_FBX, OUT_BLEND, CLIPS)
    print("\n".join(_report))
