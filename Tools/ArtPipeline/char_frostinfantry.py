"""Frost Infantry (25, Design Session #25 K4: Frost Moon's variant of a swarm unit). The Infantry of char_infantry.py
(same rig, same plates, same four clips) in ice colours with glowing ice crystals grown on the helmet, the shoulder
pads and the back. Built by Claude without a concept (the developer was away); the plan approved on 03.10.2026:
"Frost Infantry = Infantry'nin buz renkli + buz parçalı hali".
Colours: plates pale ice teal (Teal 11-14; the Infantry is Hull white, the Shield Tank Steel 10-12), joints navy (Void), the swarm's violet
visor, crest and blade stay (enemy identity, 18); crystals SignalGlow (glowing pale cyan).
Game numbers (FrostInfantry.asset): as the Infantry, freezeResistance 0.5 (freezes for half the time).
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds.
Writes FrostInfantry.fbx (Unity) and FrostInfantry.blend (ArtSource)."""
import importlib, math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector
import char_infantry as ci
importlib.reload(ci)

ROOT = r"C:\Dev\DiceSiege"
ci.NAME = ci.SCENE = "FrostInfantry"
ci.OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\FrostInfantry\FrostInfantry.fbx")
ci.OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\FrostInfantry\FrostInfantry.blend")

ci.HELMET = ("Teal", 14)
ci.PLATE = ("Teal", 13)
ci.PLATE_LO = ("Teal", 11)
ci.JOINT = ("Void", 10)
ci.CORE = ("Void", 6)
ci.GRIP = ("Void", 12)
CRYSTAL = ("SignalGlow", 11)
CRYSTAL_HI = ("SignalGlow", 13)

_head, _torso, _arms = ci.head, ci.torso, ci.arms


def crystal(B, base, d, h, r, col, bone):
    """Three-sided ice crystal: base centre, direction (world), height, base radius."""
    m = ci.frame(base, d, (1, 0, 0) if abs(Vector(d).normalized().x) < 0.9 else (0, 1, 0))
    ring = [(r * math.cos(2 * math.pi * j / 3 + 0.3), r * math.sin(2 * math.pi * j / 3 + 0.3), 0.0) for j in range(3)]
    B.loft(m, [ring, [(0, 0, h)]], col, bone)


def head(B):
    _head(B)
    # a crown of three crystals on the helmet, leaning back (the camera sees them from the front, above)
    crystal(B, (0.0, 0.06, 1.60), (0, 0.45, 1), 0.24, 0.055, CRYSTAL_HI, "head")
    crystal(B, (0.10, 0.10, 1.57), (0.5, 0.5, 1), 0.17, 0.045, CRYSTAL, "head")
    crystal(B, (-0.10, 0.10, 1.57), (-0.5, 0.5, 1), 0.17, 0.045, CRYSTAL, "head")


def torso(B):
    _torso(B)
    # two crystals on the back of the chest
    crystal(B, (0.10, 0.15, 1.12), (0.3, 1, 0.9), 0.20, 0.05, CRYSTAL, "spine")
    crystal(B, (-0.08, 0.15, 1.02), (-0.3, 1, 0.7), 0.16, 0.045, CRYSTAL_HI, "spine")


def arms(B):
    _arms(B)
    # crystals on the shoulder pads, pointing up and out
    for side, s in (("L", 1), ("R", -1)):
        ub = "upperarm." + side
        crystal(B, (s * 0.40, 0.03, 1.19), (s * 0.5, 0.25, 1), 0.20, 0.05, CRYSTAL_HI, ub)
        crystal(B, (s * 0.47, -0.05, 1.15), (s * 0.9, -0.2, 0.8), 0.13, 0.04, CRYSTAL, ub)


ci.head, ci.torso, ci.arms = head, torso, arms

if __name__ == "__main__":
    _rig, _body, _report = ci.build()
    if not globals().get("NO_EXPORT"):
        ci.export(_rig, _body)
    print("\n".join(_report))
