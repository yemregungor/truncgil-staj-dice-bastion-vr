"""The Gambler (26, Storm Giant's boss and the campaign's final boss; GDD 5.1's "Kumarbaz"). Built by Claude in Blender
without a concept (the developer left the bosses' look to Claude: "Ben bossların görünüşünü falan sana bırakıyorum ...
eğer beğenmezsem hepsini cila aşamasında hallederiz").
A three-metre storm-giant croupier: the body of the Scrap Golem (char_scrapgolem.py: same rig, same five clips; nothing
else is shared) dressed as a showman: a long pale storm-grey tailcoat with gold cuffs and a flared skirt, a violet
waistcoat, a big casino chip on the chest (gold rim, violet centre, white marks), a white collar and copper bow tie, a
shadowed storm-blue face with the swarm's violet eyes and a gold grin under a black top hat with a gold band and a
playing card tucked in it, two big white dice floating over the shoulders, a fan of playing cards behind the head (the
silhouette from above), white gloves, dark trousers, white spats.
In the game it wears the Gale Walker's wind shield (airborne dice are blown off it; rolling dice still hit) and at every
threshold it steals a die from the hand (StealDieAction): the die spins over its hat until a die hits it (won back) or
until it throws it at the barricade. The golem's shed bones (plate.A / B / C) carry the dice and the card fan here and are
never hidden. Clips: Walk 48 f, Attack 36 f (slam at f30 = 1.0 s), Hit 14 f, Roar 45 f, Death 54 f.
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds."""
import importlib, math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector
import char_scrapgolem as sg
importlib.reload(sg)
from char_common import rect, circle, frame, IDENT

ROOT = r"C:\Dev\DiceSiege"
sg.NAME = sg.SCENE = "TheGambler"
sg.OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\TheGambler\TheGambler.fbx")
sg.OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\TheGambler\TheGambler.blend")

COAT = ("Hull", 10)
COAT_HI = ("Hull", 12)
COAT_LO = ("Hull", 8)
VEST = ("Violet", 8)
GOLD = ("Gold", 8)
GOLD_LO = ("Gold", 5)
WHITE = ("Neutral", 14)
GLOVE = ("Neutral", 13)
PIP = ("Void", 3)
HAT = ("Gunmetal", 3)
FACE = ("Steel", 5)
EYE = ("VioletGlow", 11)
TIE = ("Copper", 7)
CHIP = ("Violet", 10)
TROUSER = ("Gunmetal", 5)
SHOE = ("Void", 4)
JOINTS = sg.JOINTS
THIGH, SHIN = sg.THIGH, sg.SHIN


def torso(B):
    hb, sb, cb = "hips", "spine", "chest"
    # tailcoat skirt: flares down to the knees (the legs swing inside / below it)
    B.loft(IDENT, [rect(0.90, 0.66, 0.16, 1.30), rect(1.08, 0.80, 0.20, 1.00), rect(1.30, 0.96, 0.24, 0.62)], COAT, hb,
           cap1=False)
    B.loft(IDENT, [rect(1.31, 0.97, 0.24, 0.62), rect(1.33, 0.99, 0.24, 0.56)], GOLD_LO, hb, cap0=False, cap1=False)   # hem
    B.loft(IDENT, [rect(0.74, 0.56, 0.14, 1.22), rect(0.88, 0.64, 0.16, 1.50, dy=-0.02),
                   rect(0.96, 0.70, 0.17, 1.76, dy=-0.04)], VEST, sb)                                   # waistcoat
    for z in (1.34, 1.48, 1.62):                                                                       # gold buttons
        B.box((0, -0.36 - (z - 1.22) * 0.12, z), (0.07, 0.04, 0.07), GOLD, sb)
    # coat chest, open at the front over the waistcoat (lapels)
    B.loft(IDENT, [rect(1.20, 0.88, 0.22, 1.70, dy=-0.04), rect(1.76, 1.10, 0.32, 2.02, dy=-0.08),
                   rect(1.86, 1.16, 0.34, 2.40, dy=-0.06), rect(1.46, 0.98, 0.28, 2.64, dy=0.0)], COAT, cb)
    for s in (1, -1):
        B.box((s * 0.34, -0.66, 2.16), (0.22, 0.04, 0.80), COAT_HI, cb)                               # lapels
    # casino chip on the chest
    F = frame((0, -0.66, 2.16), (0, -1, 0.06), (1, 0, 0))
    B.loft(F, [circle(0.30, -0.02, 12), circle(0.30, 0.07, 12)], GOLD, cb)
    B.loft(F, [circle(0.22, 0.06, 12), circle(0.22, 0.09, 12)], CHIP, cb, cap0=False)
    for k in range(6):                                                                                  # edge marks
        a = 2 * math.pi * k / 6
        B.box((0.26 * math.cos(a), 0.26 * math.sin(a), 0.075), (0.07, 0.07, 0.03), WHITE, cb, M=F)
    B.box((0, -0.10, 2.66), (0.66, 0.44, 0.14), WHITE, cb)                                              # shirt collar
    B.box((0, -0.50, 2.56), (0.30, 0.08, 0.12), TIE, cb)                                                # bow tie


def head(B):
    hb = "head"
    B.loft(IDENT, [rect(0.44, 0.38, 0.08, 2.34, dy=-0.50), rect(0.50, 0.42, 0.09, 2.52, dy=-0.51),
                   rect(0.46, 0.38, 0.08, 2.66, dy=-0.50)], FACE, hb)
    for s in (1, -1):
        B.box((s * 0.11, -0.725, 2.56), (0.11, 0.04, 0.05), EYE, hb)                                   # eyes
    B.box((0, -0.72, 2.43), (0.26, 0.04, 0.05), GOLD, hb)                                               # grin
    # top hat: brim, crown, gold band, a card in the band
    B.loft(frame((0, -0.50, 0)), [circle(0.40, 2.64, 12), circle(0.40, 2.69, 12)], HAT, hb)
    B.loft(frame((0, -0.50, 0)), [circle(0.25, 2.68, 12), circle(0.27, 3.12, 12)], HAT, hb)
    B.loft(frame((0, -0.50, 0)), [circle(0.265, 2.72, 12), circle(0.27, 2.80, 12)], GOLD, hb, cap0=False, cap1=False)
    B.box((0.18, -0.64, 2.86), (0.16, 0.02, 0.22), WHITE, hb)                                           # card in the band
    B.box((0.18, -0.652, 2.88), (0.05, 0.01, 0.06), TIE, hb)


def die(B, bone, c, size, yaw, tilt):
    """A white die with dark pips on its top, front and outer faces."""
    M = frame(c, (math.sin(math.radians(tilt)), 0, math.cos(math.radians(tilt))),
              (math.cos(math.radians(yaw)), math.sin(math.radians(yaw)), 0))
    h = size / 2
    B.box((0, 0, 0), (size, size, size), WHITE, bone, ch=size * 0.12, M=M)
    p = size * 0.11
    for x, y in ((-0.26, -0.26), (0.26, 0.26), (-0.26, 0.26), (0.26, -0.26), (0, 0)):              # five on top
        B.box((x * size, y * size, h + 0.006), (p, p, 0.02), PIP, bone, M=M)
    for x, z in ((-0.24, 0.24), (0.24, -0.24)):                                                        # two in front
        B.box((x * size, -h - 0.006, z * size), (p, 0.02, p), PIP, bone, M=M)
    for y, z in ((-0.25, 0.25), (0, 0), (0.25, -0.25)):                                                # three outside
        B.box((h + 0.006, y * size, z * size), (0.02, p, p), PIP, bone, M=M)
        B.box((-h - 0.006, y * size, z * size), (0.02, p, p), PIP, bone, M=M)


def shoulder_die(B, bone, s, col, dk, hi):
    """Replaces the golem's containers (colours ignored): an epaulette and a big die floating over it."""
    c = Vector((s * 0.98, 0.04, 2.58))
    B.loft(frame(c), [rect(0.70, 0.74, 0.18, 0.0), rect(0.66, 0.70, 0.16, 0.12)], COAT_HI, bone)
    for k in range(5):                                                                                 # gold fringe
        B.box(tuple(c + Vector((s * 0.34, -0.28 + k * 0.14, -0.06))), (0.04, 0.05, 0.16), GOLD, bone)
    die(B, bone, c + Vector((s * 0.06, 0.0, 0.62)), 0.58, 20 * s, -12 * s)


def back_rack(B):
    """A fan of five playing cards behind the head."""
    pb = "plate.C"
    base = Vector((0, 0.52, 2.30))
    for k in range(5):
        a = math.radians(-50 + k * 25)
        d = Vector((math.sin(a), 0.25, math.cos(a))).normalized()
        M = frame(base + d * 0.05, d, (math.cos(a), 0, -math.sin(a)))
        B.box((0, 0, 0.42), (0.40, 0.03, 0.62), WHITE, pb, M=M)
        B.box((0, 0.018, 0.56), (0.10, 0.01, 0.12), TIE if k % 2 == 0 else PIP, pb, M=M)
        B.box((0, 0.018, 0.30), (0.08, 0.01, 0.08), TIE if k % 2 == 0 else PIP, pb, M=M)
    B.box(tuple(base + Vector((0, 0.02, 0.02))), (0.30, 0.20, 0.20), GOLD_LO, pb)                       # clasp


def arms(B):
    for side, s in (("L", 1), ("R", -1)):
        ub, fb = "upperarm." + side, "forearm." + side
        ua, uj = JOINTS[ub]
        fa, fw = JOINTS[fb]
        B.disc(tuple(ua), (1, 0, 0), 0.26, 0.30, COAT_LO, ub)
        L0 = (uj - ua).length
        B.loft(frame(ua, uj - ua), [rect(0.34, 0.34, 0.08, 0.10), rect(0.36, 0.36, 0.09, L0 * 0.55),
                                    rect(0.30, 0.30, 0.08, L0 - 0.05)], COAT, ub)
        B.disc(tuple(uj), (1, 0, 0), 0.19, 0.30, COAT_LO, fb)
        fr = frame(fw, fa - fw)
        L = (fa - fw).length
        B.loft(fr, [rect(0.40, 0.40, 0.08, 0.02), rect(0.44, 0.44, 0.09, L * 0.50), rect(0.38, 0.38, 0.08, L - 0.04)],
               COAT, fb)
        B.loft(fr, [rect(0.46, 0.46, 0.09, 0.02), rect(0.46, 0.46, 0.09, 0.16)], GOLD, fb)              # cuff
        fist = frame(fw, fw - fa)
        B.loft(fist, [rect(0.46, 0.44, 0.10, -0.04), rect(0.56, 0.52, 0.12, 0.20), rect(0.48, 0.46, 0.10, 0.42)], GLOVE,
               fb)
        for k in range(4):                                                                             # glove seams
            B.box((-0.18 + k * 0.12, 0.27, 0.32), (0.03, 0.02, 0.16), COAT_LO, fb, M=fist)


def legs(B):
    for side, s in (("L", 1), ("R", -1)):
        tb, shb, ftb = "thigh." + side, "shin." + side, "foot." + side
        ta, tk = JOINTS[tb]
        sa, sk = JOINTS[shb]
        B.loft(frame(tk, ta - tk), [rect(0.30, 0.34, 0.08, 0.05), rect(0.36, 0.40, 0.09, THIGH - 0.02)], TROUSER, tb)
        B.disc(tuple(tk), (1, 0, 0), 0.14, 0.28, TROUSER, shb)
        B.loft(frame(sk, sa - sk), [rect(0.34, 0.36, 0.08, 0.04), rect(0.30, 0.32, 0.07, SHIN - 0.04)], TROUSER, shb)
        B.loft(IDENT, [rect(0.40, 0.70, 0.12, 0.0, dx=sk.x, dy=-0.14), rect(0.40, 0.70, 0.12, 0.12, dx=sk.x, dy=-0.14)],
               SHOE, ftb)
        B.loft(IDENT, [rect(0.38, 0.44, 0.10, 0.12, dx=sk.x, dy=-0.04), rect(0.34, 0.38, 0.08, 0.26, dx=sk.x, dy=-0.02)],
               WHITE, ftb)                                                                            # spats


sg.torso, sg.head, sg.container, sg.back_rack, sg.arms, sg.legs = torso, head, shoulder_die, back_rack, arms, legs

if __name__ == "__main__":
    _rig, _body, _report = sg.build()
    if not globals().get("NO_EXPORT"):
        sg.cc.export(_rig, _body, sg.OUT_FBX, sg.OUT_BLEND, sg.CLIPS)
    print("\n".join(_report[:1] + [l for l in _report if l.startswith("Death")]))
