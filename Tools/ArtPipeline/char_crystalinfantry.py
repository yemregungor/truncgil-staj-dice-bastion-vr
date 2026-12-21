"""Crystal Infantry (25, Design Session #25 K4: Crystal Rock's variant of a swarm unit). The Infantry of char_infantry.py
(same rig, same plates, same four clips) grown over with crystal: pale lavender plates, glowing violet crystal clusters on
the helmet, the shoulders and the back. In the game it spawns with its own crystal shield (CrystalInfantry.asset:
spawnShield 10; EnemyShieldView draws the shell), so the cyan shell, not the model, says "shielded".
Built by Claude without a concept (the developer approved the plan: "6 adımı uygulayabilirsin").
Colours: plates pale lavender (Violet 12-14; the Infantry is Hull white, the Frost Infantry Teal), joints Void, the swarm's
violet visor, crest and blade stay (enemy identity, 18); crystals VioletGlow (the Frost Infantry's are cyan SignalGlow).
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds.
Writes CrystalInfantry.fbx (Unity) and CrystalInfantry.blend (ArtSource)."""
import importlib, math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector
import char_infantry as ci
importlib.reload(ci)

ROOT = r"C:\Dev\DiceSiege"
ci.NAME = ci.SCENE = "CrystalInfantry"
ci.OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\CrystalInfantry\CrystalInfantry.fbx")
ci.OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\CrystalInfantry\CrystalInfantry.blend")

ci.HELMET = ("Violet", 14)
ci.PLATE = ("Violet", 13)
ci.PLATE_LO = ("Violet", 11)
ci.JOINT = ("Void", 10)
ci.CORE = ("Void", 6)
ci.GRIP = ("Void", 12)
CRYSTAL = ("VioletGlow", 10)
CRYSTAL_HI = ("VioletGlow", 13)

_head, _torso, _arms = ci.head, ci.torso, ci.arms


def crystal(B, base, d, h, r, col, bone, sides=4):
    """Crystal: base centre, direction (world), height, base radius."""
    m = ci.frame(base, d, (1, 0, 0) if abs(Vector(d).normalized().x) < 0.9 else (0, 1, 0))
    ring = [(r * math.cos(2 * math.pi * j / sides + 0.4), r * math.sin(2 * math.pi * j / sides + 0.4), 0.0) for j in range(sides)]
    B.loft(m, [ring, [(0, 0, h)]], col, bone)


def head(B):
    _head(B)
    # a cluster of four crystals on the helmet, leaning back
    crystal(B, (0.0, 0.07, 1.60), (0, 0.5, 1), 0.27, 0.06, CRYSTAL_HI, "head")
    crystal(B, (0.09, 0.11, 1.57), (0.6, 0.5, 1), 0.18, 0.045, CRYSTAL, "head")
    crystal(B, (-0.09, 0.11, 1.57), (-0.6, 0.5, 1), 0.18, 0.045, CRYSTAL, "head")
    crystal(B, (0.0, 0.14, 1.52), (0, 1, 0.5), 0.15, 0.04, CRYSTAL, "head", sides=3)


def torso(B):
    _torso(B)
    # a crystal growth on the back: three crystals fanning up and back
    crystal(B, (0.0, 0.16, 1.10), (0, 0.7, 1), 0.28, 0.065, CRYSTAL_HI, "spine")
    crystal(B, (0.10, 0.15, 1.04), (0.5, 0.8, 0.8), 0.20, 0.05, CRYSTAL, "spine")
    crystal(B, (-0.10, 0.15, 1.04), (-0.5, 0.8, 0.8), 0.20, 0.05, CRYSTAL, "spine")


def arms(B):
    _arms(B)
    for side, s in (("L", 1), ("R", -1)):
        ub = "upperarm." + side
        crystal(B, (s * 0.40, 0.04, 1.19), (s * 0.4, 0.3, 1), 0.22, 0.055, CRYSTAL_HI, ub)
        crystal(B, (s * 0.47, -0.04, 1.15), (s * 0.9, -0.2, 0.8), 0.14, 0.04, CRYSTAL, ub, sides=3)


ci.head, ci.torso, ci.arms = head, torso, arms

if __name__ == "__main__":
    _rig, _body, _report = ci.build()
    if not globals().get("NO_EXPORT"):
        ci.export(_rig, _body)
    print("\n".join(_report))
