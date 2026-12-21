"""Cinder Colossus (26, Volcanic World's boss; GDD 5.1's "Dice Eater"). Built by Claude in Blender without a concept (the
developer left the bosses' look to Claude: "Ben bossların görünüşünü falan sana bırakıyorum ... eğer beğenmezsem hepsini
cila aşamasında hallederiz").
A three-metre basalt colossus with a furnace for a belly: the body of the Scrap Golem (char_scrapgolem.py: same rig, same
five clips, so the two bosses move alike but nothing else is shared) rebuilt from volcanic rock: light ash-grey basalt
(light enough for the dark volcanic floor, 18) split by glowing magma cracks, a furnace maw in the chest (dark rim, rock
teeth, fire inside: this is where the dice it eats go), a small horned head with the swarm's violet eyes (enemy identity),
boulder pauldrons with rock spikes, two volcanic chimneys glowing on its back, molten knuckles, rock pillar legs.
Fireproof (EnemyConfig.fireResistance 1). While it walks it stomps temporary lava vents into the ground (VentStompAction:
Volcanic World's rule, the vents launch the dice that land on them); at each threshold it eats the dice lying near it
(SwallowDieAction: the die comes back late, or at once when the colossus is hit hard enough: it spits it out).
SKELETAL like the Scrap Golem; the golem's shed bones (plate.A / B / C) carry the pauldrons and the chimneys here but are
never hidden. Clips: Walk 48 f, Attack 36 f (slam at f30 = 1.0 s), Hit 14 f, Roar 45 f, Death 54 f.
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds."""
import importlib, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector
import char_scrapgolem as sg
importlib.reload(sg)
from char_common import rect, circle, frame, IDENT

ROOT = r"C:\Dev\DiceSiege"
sg.NAME = sg.SCENE = "CinderColossus"
sg.OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\CinderColossus\CinderColossus.fbx")
sg.OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\CinderColossus\CinderColossus.blend")

BASALT = ("Iron", 9)
BASALT_HI = ("Iron", 11)
BASALT_LO = ("Iron", 8)
ROCK = ("Iron", 12)            # spikes, horns, teeth
DARK = ("Gunmetal", 3)
CORE = ("Gunmetal", 5)
CRACK = ("AmberGlow", 8)       # magma between the rocks
MAGMA = ("AmberGlow", 11)
FIRE = ("AmberGlow", 10)       # inside the furnace
EYE = ("VioletGlow", 11)
JOINTS = sg.JOINTS
THIGH, SHIN = sg.THIGH, sg.SHIN


def crack(B, M, pts, bone, w=0.07):
    """A glowing magma crack: thin slabs along a polyline of local (x, y) points on the face at local z 0."""
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        dx, dy = x1 - x0, y1 - y0
        L = (dx * dx + dy * dy) ** 0.5
        c = M @ Vector(((x0 + x1) / 2, (y0 + y1) / 2, 0.0))
        d = (M.to_3x3() @ Vector((dx, dy, 0))).normalized()
        n = (M.to_3x3() @ Vector((0, 0, 1))).normalized()
        B.loft(frame(c - d * L / 2, d, n), [rect(w, 0.045, 0.0, 0.0), rect(w, 0.045, 0.0, L)], CRACK, bone)


def torso(B):
    hb, sb, cb = "hips", "spine", "chest"
    B.loft(IDENT, [rect(0.84, 0.62, 0.14, 0.90), rect(1.00, 0.72, 0.16, 1.10), rect(0.92, 0.68, 0.14, 1.26)], BASALT_LO, hb)
    B.loft(IDENT, [rect(0.74, 0.58, 0.14, 1.22), rect(0.90, 0.68, 0.17, 1.50, dy=-0.02),
                   rect(0.98, 0.72, 0.18, 1.76, dy=-0.04)], CORE, sb)
    B.loft(IDENT, [rect(0.96, 0.70, 0.18, 1.40, dy=-0.02), rect(0.96, 0.70, 0.18, 1.46, dy=-0.02)], CRACK, sb)   # seam
    # boulder chest
    B.loft(IDENT, [rect(1.24, 0.94, 0.26, 1.70, dy=-0.05), rect(1.80, 1.22, 0.40, 2.02, dy=-0.10),
                   rect(1.92, 1.28, 0.42, 2.38, dy=-0.08), rect(1.56, 1.06, 0.34, 2.66, dy=0.0)], BASALT, cb)
    F = frame((0, -0.70, 2.16), (0, -1, 0.08), (1, 0, 0))            # furnace maw: local z out, local y up
    B.loft(F, [rect(0.92, 0.74, 0.26, -0.02), rect(0.92, 0.74, 0.26, 0.10)], DARK, cb)
    B.loft(F, [rect(0.66, 0.50, 0.18, 0.08), rect(0.66, 0.50, 0.18, 0.115)], FIRE, cb, cap0=False)
    for y in (0.31, -0.31):                                           # charred lips above and below the fire
        B.box((0, y, 0.15), (0.92, 0.12, 0.10), DARK, cb, M=F)
    for x in (0.40, -0.40):
        B.box((x, 0, 0.15), (0.12, 0.50, 0.10), DARK, cb, M=F)
    for k in range(5):                                                # rock teeth from the lips
        x = -0.26 + k * 0.13
        B.loft(frame(F @ Vector((x, 0.26, 0.17)), F.to_3x3() @ Vector((0, -1, 0.25))),
               [rect(0.08, 0.06, 0.0, 0.0), [(0, 0, 0.16)]], ROCK, cb)
        if k % 2 == 1:
            B.loft(frame(F @ Vector((x, -0.26, 0.17)), F.to_3x3() @ Vector((0, 1, 0.25))),
                   [rect(0.07, 0.06, 0.0, 0.0), [(0, 0, 0.13)]], ROCK, cb)
    for s in (1, -1):                                                 # cracks on the chest's front corners
        C = frame((s * 0.725, -0.51, 2.20), (s, -1, 0), (1, s, 0))   # the 45-degree corner face: local x along it, y up
        crack(B, C, [(-0.16 * s, 0.16), (-0.02 * s, 0.04), (-0.10 * s, -0.06), (0.06 * s, -0.16)], cb)
    B.box((0, -0.18, 2.66), (0.80, 0.52, 0.18), BASALT_LO, cb)       # collar


def head(B):
    hb = "head"
    B.loft(IDENT, [rect(0.46, 0.40, 0.08, 2.34, dy=-0.50), rect(0.54, 0.44, 0.09, 2.52, dy=-0.51),
                   rect(0.42, 0.34, 0.07, 2.70, dy=-0.50)], BASALT_HI, hb)
    for s in (1, -1):
        B.box((s * 0.12, -0.735, 2.53), (0.10, 0.05, 0.06), EYE, hb)                                # eyes
        h1 = frame((s * 0.22, -0.52, 2.66), (s * 0.7, -0.1, 0.7))                                     # horns
        B.loft(h1, [rect(0.12, 0.12, 0.03, 0.0), rect(0.09, 0.09, 0.02, 0.24)], ROCK, hb)
        B.loft(frame(h1 @ Vector((0, 0, 0.24)), (s * 0.2, -0.2, 1.0)), [rect(0.09, 0.09, 0.02, 0.0), [(0, 0, 0.26)]], ROCK, hb)
    B.box((0, -0.72, 2.43), (0.30, 0.05, 0.035), MAGMA, hb)                                            # mouth glow


def pauldron(B, bone, s, col, dk, hi):
    """Boulder pauldron with rock spikes and a crack (replaces the golem's containers; the colours are ignored)."""
    c = Vector((s * 1.00, 0.02, 2.72))
    B.loft(frame(c + Vector((0, 0, -0.30)), (s * 0.25, 0, 1)), [rect(0.86, 0.96, 0.30, 0.0), rect(0.92, 1.02, 0.34, 0.28),
                                                               rect(0.70, 0.80, 0.26, 0.52)], BASALT_HI, bone)
    for dx, dy, h in ((0.15, -0.22, 0.42), (0.05, 0.18, 0.36), (0.32, 0.02, 0.30)):
        B.loft(frame(c + Vector((s * dx, dy, 0.18)), (s * 0.45, dy * 0.6, 1)), [rect(0.16, 0.16, 0.04, 0.0), [(0, 0, h)]], ROCK, bone)
    B.loft(frame(c + Vector((s * 0.49, -0.30, -0.18)), (0, 1, 0.25)), [rect(0.07, 0.045, 0.0, 0.0), rect(0.07, 0.045, 0.0, 0.55)], CRACK, bone)


def back_rack(B):
    pb = "plate.C"
    for x, h in ((-0.32, 0.95), (0.30, 0.78)):
        M = frame((x, 0.56, 2.05), (x * 0.15, 0.22, 1))
        B.loft(M, [rect(0.32, 0.32, 0.08, 0.0), rect(0.26, 0.26, 0.07, h * 0.8), rect(0.30, 0.30, 0.08, h)], BASALT_LO, pb)
        B.loft(M, [rect(0.20, 0.20, 0.05, h - 0.02), rect(0.20, 0.20, 0.05, h + 0.02)], MAGMA, pb, cap0=False)
    B.box((0, 0.55, 2.30), (0.86, 0.18, 0.36), CORE, pb)


def arms(B):
    for side, s in (("L", 1), ("R", -1)):
        ub, fb = "upperarm." + side, "forearm." + side
        ua, uj = JOINTS[ub]
        fa, fw = JOINTS[fb]
        B.disc(tuple(ua), (1, 0, 0), 0.26, 0.30, CRACK, ub)                                            # magma joint
        B.loft(frame(ua, uj - ua), [rect(0.34, 0.34, 0.10, 0.10), rect(0.36, 0.36, 0.11, (uj - ua).length * 0.55),
                                    rect(0.30, 0.30, 0.09, (uj - ua).length - 0.05)], BASALT_LO, ub)
        B.disc(tuple(uj), (1, 0, 0), 0.19, 0.30, CRACK, fb)                                            # elbow
        fr = frame(fw, fa - fw)
        L = (fa - fw).length
        B.loft(fr, [rect(0.46, 0.46, 0.14, 0.02), rect(0.58, 0.56, 0.17, L * 0.50), rect(0.44, 0.44, 0.13, L - 0.04)], BASALT, fb)
        crack(B, frame(fw + (fa - fw) * 0.5 + Vector((s * 0.29, 0, 0)), (s, 0, 0), (0, 0, 1)), [(-0.2, 0.0), (0.0, 0.06), (0.22, -0.02)], fb)
        fist = frame(fw, fw - fa)
        B.loft(fist, [rect(0.56, 0.52, 0.12, -0.04), rect(0.64, 0.60, 0.15, 0.22), rect(0.56, 0.52, 0.12, 0.46)], BASALT_HI, fb)
        for k in range(4):                                                                             # molten knuckles
            B.box((-0.21 + k * 0.14, 0.28, 0.36), (0.10, 0.08, 0.12), MAGMA, fb, M=fist)


def legs(B):
    for side, s in (("L", 1), ("R", -1)):
        tb, shb, ftb = "thigh." + side, "shin." + side, "foot." + side
        ta, tk = JOINTS[tb]
        sa, sk = JOINTS[shb]
        B.disc(tuple(ta), (1, 0, 0), 0.20, 0.30, CRACK, tb)
        B.loft(frame(tk, ta - tk), [rect(0.40, 0.44, 0.12, 0.05), rect(0.50, 0.54, 0.14, THIGH - 0.02)], BASALT_LO, tb)
        B.loft(frame(tk + Vector((0, -0.10, 0.0)), (0, -0.4, 1)), [rect(0.40, 0.30, 0.10, -0.12), rect(0.44, 0.34, 0.12, 0.10),
                                                                  rect(0.30, 0.22, 0.08, 0.20)], BASALT_HI, shb)       # knee boulder
        B.loft(frame(sk, sa - sk), [rect(0.48, 0.52, 0.14, 0.04), rect(0.38, 0.42, 0.11, SHIN - 0.04)], BASALT, shb)
        B.loft(IDENT, [rect(0.54, 0.80, 0.10, 0.0, dx=sk.x, dy=-0.12), rect(0.54, 0.80, 0.10, 0.12, dx=sk.x, dy=-0.12)], CORE, ftb)
        B.loft(IDENT, [rect(0.46, 0.62, 0.10, 0.12, dx=sk.x, dy=-0.08), rect(0.38, 0.46, 0.08, 0.24, dx=sk.x, dy=-0.04)],
               BASALT_LO, ftb)
        B.box((sk.x, -0.53, 0.07), (0.44, 0.06, 0.06), MAGMA, ftb)                                     # glowing toe seam


sg.torso, sg.head, sg.container, sg.back_rack, sg.arms, sg.legs = torso, head, pauldron, back_rack, arms, legs

if __name__ == "__main__":
    _rig, _body, _report = sg.build()
    if not globals().get("NO_EXPORT"):
        sg.cc.export(_rig, _body, sg.OUT_FBX, sg.OUT_BLEND, sg.CLIPS)
    print("\n".join(_report))
