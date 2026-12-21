"""Prism Titan (26, Crystal Rock's boss). Built by Claude in Blender without a concept (the developer left the bosses' look
to Claude: "Ben bossların görünüşünü falan sana bırakıyorum ... eğer beğenmezsem hepsini cila aşamasında hallederiz").
A three-metre giant of living crystal, the Prism Warden's kind grown huge: the body of the Scrap Golem (char_scrapgolem.py:
same rig, same five clips; nothing else is shared) rebuilt from faceted hexagonal crystal: pale lavender crystal limbs and
chest (the swarm's family, light on Crystal Rock's dark slate floor), dark slate joints, a glowing cyan gem heart in the
chest (the colour of the crystal shell it wears in the game), a pointed prism head with the swarm's violet eye, crystal
clusters on the shoulders and a big cluster of the planet's own teal crystals on its back (the silhouette from above:
spikes), crystal maces for fists, slate block feet.
In the game it wears a crystal shell that only the dice's impact breaks (ShellAction; the shell is EnemyShieldView's
crystal, renewed at every threshold), slower while shelled. The golem's shed bones (plate.A / B / C) carry the shoulder
and back clusters here and are never hidden. Clips: Walk 48 f, Attack 36 f (slam at f30 = 1.0 s), Hit 14 f, Roar 45 f,
Death 54 f.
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
sg.NAME = sg.SCENE = "PrismTitan"
sg.OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\PrismTitan\PrismTitan.fbx")
sg.OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\PrismTitan\PrismTitan.blend")

CRYSTAL = ("Violet", 12)
CRYSTAL_HI = ("Violet", 13)
CRYSTAL_LO = ("Violet", 11)
STONE = ("Gunmetal", 6)
STONE_HI = ("Gunmetal", 8)
TEAL = ("Teal", 8)
TEAL_HI = ("Teal", 10)
TIP = ("SignalGlow", 6)
TIP_HI = ("SignalGlow", 9)
HEART = ("SignalGlow", 11)
EYE = ("VioletGlow", 11)
JOINTS = sg.JOINTS
THIGH, SHIN = sg.THIGH, sg.SHIN


def hexr(rx, ry, z, rot=0.0):
    """Hexagon with half widths rx (x) and ry (y) at height z (a flat face towards -y when rot = 0)."""
    return [(rx * math.cos(math.radians(a + rot)), ry * math.sin(math.radians(a + rot)), z) for a in (0, 60, 120, 180, 240, 300)]


def crystal(B, base, d, r, h, bone, side=TEAL, tip=TIP, tip_frac=0.3):
    """Hexagonal crystal from base along d: body (side colour) then the glowing point."""
    M = frame(base, d, (1, 0, 0) if abs(Vector(d).normalized().x) < 0.9 else (0, 1, 0))
    hb = h * (1.0 - tip_frac)
    B.loft(M, [circle(r, 0.0, 6), circle(r * 0.94, hb, 6)], side, bone)
    B.loft(M, [circle(r * 0.94, hb, 6), [(0, 0, h)]], tip, bone, cap0=False)


def torso(B):
    hb, sb, cb = "hips", "spine", "chest"
    B.loft(IDENT, [hexr(0.44, 0.32, 0.90), hexr(0.52, 0.37, 1.10), hexr(0.48, 0.34, 1.26)], STONE, hb)
    B.loft(IDENT, [hexr(0.38, 0.29, 1.22), hexr(0.46, 0.34, 1.50), hexr(0.50, 0.36, 1.76)], CRYSTAL_LO, sb)
    # faceted crystal chest, hunched forward (dy), wider than deep
    B.loft(frame((0, -0.06, 0)), [hexr(0.62, 0.46, 1.70), hexr(0.94, 0.62, 2.02), hexr(0.98, 0.64, 2.40),
                                  hexr(0.72, 0.50, 2.66)], CRYSTAL, cb)
    # gem heart (cyan, the shell's colour) on the front facet
    F = frame((0, -0.66, 2.20), (0, -1, 0.10), (1, 0, 0))
    ring = lambda s, z: [(0, s * 1.25, z), (s, 0, z), (0, -s * 1.25, z), (-s, 0, z)]
    B.loft(F, [ring(0.26, -0.02), ring(0.24, 0.07), [(0, 0, 0.18)]], HEART, cb)
    B.loft(F, [ring(0.33, -0.04), ring(0.33, 0.03)], STONE, cb)                     # slate setting around the gem
    B.loft(frame((0, -0.18, 0)), [hexr(0.40, 0.26, 2.58), hexr(0.40, 0.26, 2.76)], STONE, cb)   # collar


def head(B):
    hb = "head"
    M = frame((0, -0.50, 0))
    B.loft(M, [circle(0.19, 2.36, 6), circle(0.23, 2.56, 6), circle(0.21, 2.70, 6)], CRYSTAL_HI, hb)
    B.loft(M, [circle(0.21, 2.70, 6), [(0, 0, 3.02)]], CRYSTAL, hb, cap0=False)          # prism point
    B.box((0, -0.735, 2.56), (0.18, 0.05, 0.07), EYE, hb)                                # eye slit (the front is a ridge)
    for s in (1, -1):                                                                   # small side spikes
        crystal(B, (s * 0.18, -0.50, 2.60), (s * 0.9, 0.0, 0.45), 0.05, 0.22, hb, side=CRYSTAL_LO, tip=TIP_HI)


def pauldron(B, bone, s, col, dk, hi):
    """Crystal cluster on a slate base (replaces the golem's containers; the colours are ignored)."""
    c = Vector((s * 0.98, 0.02, 2.56))
    B.loft(frame(c), [hexr(0.42, 0.44, 0.0), hexr(0.46, 0.48, 0.16), hexr(0.36, 0.38, 0.30)], STONE_HI, bone)
    crystal(B, c + Vector((s * 0.08, -0.06, 0.24)), (s * 0.45, -0.1, 1), 0.17, 0.78, bone, side=CRYSTAL, tip=TIP_HI)
    crystal(B, c + Vector((s * 0.22, 0.16, 0.20)), (s * 0.9, 0.3, 0.8), 0.12, 0.52, bone, side=TEAL_HI, tip=TIP)
    crystal(B, c + Vector((-s * 0.10, 0.18, 0.24)), (s * 0.2, 0.5, 1), 0.10, 0.44, bone, side=TEAL, tip=TIP_HI)


def back_rack(B):
    pb = "plate.C"
    B.loft(frame((0, 0.50, 2.02), (0, 0.6, 1)), [hexr(0.46, 0.22, 0.0), hexr(0.40, 0.20, 0.36)], STONE, pb)
    crystal(B, (0.00, 0.62, 2.30), (0.0, 0.45, 1), 0.20, 1.25, pb, side=TEAL_HI, tip=TIP_HI)
    crystal(B, (0.26, 0.58, 2.22), (0.5, 0.5, 1), 0.15, 0.92, pb, side=TEAL, tip=TIP)
    crystal(B, (-0.27, 0.58, 2.20), (-0.55, 0.45, 1), 0.15, 0.86, pb, side=TEAL, tip=TIP)
    crystal(B, (0.12, 0.66, 2.04), (0.3, 0.95, 0.5), 0.11, 0.62, pb, side=TEAL_HI, tip=TIP)
    crystal(B, (-0.14, 0.66, 2.06), (-0.3, 0.95, 0.55), 0.10, 0.56, pb, side=TEAL, tip=TIP_HI)


def arms(B):
    for side, s in (("L", 1), ("R", -1)):
        ub, fb = "upperarm." + side, "forearm." + side
        ua, uj = JOINTS[ub]
        fa, fw = JOINTS[fb]
        B.disc(tuple(ua), (1, 0, 0), 0.25, 0.30, STONE, ub)                                     # shoulder
        L0 = (uj - ua).length
        B.loft(frame(ua, uj - ua), [circle(0.18, 0.10, 6), circle(0.20, L0 * 0.5, 6), circle(0.16, L0 - 0.05, 6)],
               CRYSTAL_LO, ub)
        B.disc(tuple(uj), (1, 0, 0), 0.18, 0.30, STONE, fb)                                     # elbow
        fr = frame(fw, fa - fw)
        L = (fa - fw).length
        B.loft(fr, [circle(0.22, 0.02, 6), circle(0.30, L * 0.5, 6), circle(0.24, L - 0.04, 6)], CRYSTAL, fb)
        crystal(B, fr @ Vector((s * 0.24, 0.0, L * 0.55)), (s * 1.0, 0.2, 0.6), 0.07, 0.34, fb, side=TEAL_HI, tip=TIP)
        crystal(B, fr @ Vector((s * 0.20, 0.10, L * 0.30)), (s * 1.0, 0.4, 0.3), 0.05, 0.24, fb, side=TEAL, tip=TIP_HI)
        # crystal mace below the wrist, pointing down
        fist = frame(fw, fw - fa)
        B.loft(fist, [circle(0.20, -0.04, 6), circle(0.33, 0.18, 6), circle(0.30, 0.30, 6)], STONE_HI, fb)
        B.loft(fist, [circle(0.30, 0.30, 6), [(0, 0, 0.48)]], CRYSTAL_HI, fb, cap0=False)


def legs(B):
    for side, s in (("L", 1), ("R", -1)):
        tb, shb, ftb = "thigh." + side, "shin." + side, "foot." + side
        ta, tk = JOINTS[tb]
        sa, sk = JOINTS[shb]
        B.disc(tuple(ta), (1, 0, 0), 0.20, 0.30, STONE, tb)
        B.loft(frame(tk, ta - tk), [circle(0.20, 0.05, 6), circle(0.25, THIGH - 0.02, 6)], CRYSTAL_LO, tb)
        B.disc(tuple(tk), (1, 0, 0), 0.15, 0.30, STONE, shb)                                    # knee
        crystal(B, tk + Vector((0, -0.16, 0.02)), (0, -0.8, 0.6), 0.08, 0.30, shb, side=TEAL_HI, tip=TIP)
        B.loft(frame(sk, sa - sk), [circle(0.25, 0.04, 6), circle(0.20, SHIN - 0.04, 6)], CRYSTAL, shb)
        # slate block feet
        B.loft(IDENT, [rect(0.50, 0.78, 0.10, 0.0, dx=sk.x, dy=-0.12), rect(0.50, 0.78, 0.10, 0.11, dx=sk.x, dy=-0.12)],
               STONE, ftb)
        B.loft(IDENT, [rect(0.44, 0.62, 0.10, 0.11, dx=sk.x, dy=-0.08), rect(0.36, 0.46, 0.08, 0.23, dx=sk.x, dy=-0.04)],
               STONE_HI, ftb)
        crystal(B, (sk.x, -0.40, 0.10), (0, -1, 0.35), 0.06, 0.20, ftb, side=CRYSTAL, tip=TIP_HI)   # toe shard


sg.torso, sg.head, sg.container, sg.back_rack, sg.arms, sg.legs = torso, head, pauldron, back_rack, arms, legs

if __name__ == "__main__":
    _rig, _body, _report = sg.build()
    if not globals().get("NO_EXPORT"):
        sg.cc.export(_rig, _body, sg.OUT_FBX, sg.OUT_BLEND, sg.CLIPS)
    print("\n".join(_report[:1] + [l for l in _report if l.startswith("Death")]))
