"""Molten Raider (25, Volcanic World's variant of a swarm unit). The Raider of char_raider.py (same rig, plates and four
clips) cooled from lava: basalt-grey plates with glowing magma cracks, dark limbs, blades glowing like molten metal;
the swarm's violet joints and eye stay (enemy identity, 18). Built by Claude without a concept.
Game numbers (MoltenRaider.asset): as the Raider, fireResistance 1 (lava vents do not burn it).
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds.
Writes MoltenRaider.fbx (Unity) and MoltenRaider.blend (ArtSource)."""
import importlib, math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Matrix
import char_raider as cr
importlib.reload(cr)
from char_common import frame

ROOT = r"C:\Dev\DiceSiege"
cr.NAME = cr.SCENE = "MoltenRaider"
cr.OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\MoltenRaider\MoltenRaider.fbx")
cr.OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\MoltenRaider\MoltenRaider.blend")

cr.PLATE = ("Iron", 9)            # cooled basalt grey (the Raider's is Copper 11); with the Magma Hound's Iron plates
cr.LIMB = ("Iron", 6)             # and amber glow, "dark rock + ember" reads as lava-proof (both have fireResistance 1)
cr.LIMB_DK = ("Iron", 4)
cr.CORE = ("Iron", 3)
cr.DARK = ("Gunmetal", 3)
cr.BLADE = ("AmberGlow", 6)       # molten blades
cr.EDGE = ("AmberGlow", 10)
CRACK = ("AmberGlow", 8)

_head, _torso, _arm_parts = cr.head, cr.torso, cr.arm_parts


def chest_front(z):
    """y of the Raider's chest plate front at height z (rings: 0.90 -> -0.10, 1.00 -> -0.13 (dy -0.01), 1.10 -> -0.10)."""
    return -0.10 - 0.3 * (z - 0.90) if z <= 1.0 else -0.13 + 0.3 * (z - 1.0)


def head(B):
    _head(B)
    B.box((0, 0.02, 1.42), (0.025, 0.16, 0.016), CRACK, "head")                     # crack over the hood


def torso(B):
    _torso(B)
    # magma cracks across the chest plates (front, seen from the game camera)
    for (x, z, w, rot) in ((0.07, 1.04, 0.10, 20), (-0.08, 0.96, 0.09, -25), (0.04, 0.92, 0.06, 60)):
        m = frame((x, chest_front(z) + 0.002, z), (0, -1, 0), (1, 0, 0)) @ Matrix.Rotation(math.radians(rot), 4, 'Z')
        B.box((0, 0, 0), (w, 0.012, 0.012), CRACK, "spine", M=m)


def arm_parts(B):
    _arm_parts(B)
    for side, s in (("L", 1), ("R", -1)):
        # a zigzag crack on the top of the shoulder pad (pad centre (s 0.27, 0, 1.07), tilted 18 degrees: outer side lower)
        top = Matrix.Translation((s * 0.289, -0.01, 1.127)) @ Matrix.Rotation(math.radians(s * 18), 4, 'Y')
        for (dx, dy, L, ang) in ((-0.025, -0.03, 0.08, 40), (0.025, 0.03, 0.07, -35)):
            m = top @ Matrix.Translation((s * dx, dy, 0)) @ Matrix.Rotation(math.radians(s * ang), 4, 'Z')
            B.box((0, 0, 0), (L, 0.014, 0.012), CRACK, "upperarm." + side, M=m)


cr.head, cr.torso, cr.arm_parts = head, torso, arm_parts

if __name__ == "__main__":
    _rig, _body, _report = cr.build()
    if not globals().get("NO_EXPORT"):
        cr.cc.export(_rig, _body, cr.OUT_FBX, cr.OUT_BLEND)
    print("\n".join(_report))
