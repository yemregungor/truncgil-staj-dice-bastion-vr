"""Scrap Crawler (26, Home Moon boss: the Scrap Golem's shed parts). Built by Claude without a concept (the developer left
the bosses' look to Claude: "Ben bossların görünüşünü falan sana bırakıyorum"; if he does not like it, it is redone in
the polish pass).
A scuttling chunk of station scrap: the Magma Hound of char_magmahound.py (same rig, legs, trot and four clips) rebuilt
from outpost parts: light hull plates and copper cargo panels along the back (the station's kit colours), gunmetal frame,
the swarm's violet glow between the plates (enemy identity, 18) instead of magma, a boxy sensor head with a violet visor
slit and two pincers instead of the snout, and a thin antenna with a glowing tip instead of the ember tail.
Game numbers (ScrapCrawler.asset): small (prefab Visual x0.6), fast, low hp; comes out of the Scrap Golem at each
threshold (ShedAction) and when it dies (splitInto).
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds.
Writes ScrapCrawler.fbx (Unity) and ScrapCrawler.blend (ArtSource)."""
import importlib, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
import char_magmahound as mh
importlib.reload(mh)
from char_common import rect, frame
from mathutils import Vector

ROOT = r"C:\Dev\DiceSiege"
mh.NAME = mh.SCENE = "ScrapCrawler"
mh.OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\ScrapCrawler\ScrapCrawler.fbx")
mh.OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\ScrapCrawler\ScrapCrawler.blend")

mh.PLATE = ("Hull", 11)          # hull panels
mh.PLATE_HI = ("Copper", 9)      # cargo panels (the station's crates: olive / teal / copper)
mh.BODY = ("Gunmetal", 9)
mh.LIMB = ("Gunmetal", 8)
mh.PAW = ("Gunmetal", 4)
mh.SEAM = ("VioletGlow", 8)      # the swarm's glow between the plates
mh.EMBER = ("VioletGlow", 11)    # antenna tip
mh.JAW = ("Gunmetal", 5)         # pincers
mh.TEETH = ("Hull", 13)
mh.EYE = ("VioletGlow", 11)      # visor slit
HOUSING = ("Olive", 10)          # sensor head: an olive crate corner


def head(B):
    nb, hd = "neck", "head"
    B.loft(frame((0, -0.36, 0.60), (0, -0.14, 0.10), (1, 0, 0)), [rect(0.16, 0.16, 0.04, 0.0), rect(0.13, 0.13, 0.03, 0.17)],
           mh.BODY, nb)
    M = frame((0, -0.50, 0.70), (0, -1, -0.12), (1, 0, 0))     # local z forward (and a little down), local y = up
    # boxy sensor housing
    B.loft(M, [rect(0.24, 0.20, 0.03, -0.03), rect(0.27, 0.22, 0.04, 0.08), rect(0.23, 0.18, 0.03, 0.21)], HOUSING, hd)
    B.box((0, 0.105, 0.09), (0.20, 0.03, 0.16), mh.PLATE, hd, M=M)                   # lid
    B.box((0, 0.025, 0.215), (0.19, 0.045, 0.02), mh.EYE, hd, M=M)                   # visor slit
    # pincers: two claws from the lower corners, forward and in
    for s in (1, -1):
        c = frame(M @ Vector((s * 0.09, -0.07, 0.17)), (-s * 0.25, -0.9, -0.25), (1, 0, 0))
        B.loft(c, [rect(0.045, 0.04, 0.0, 0.0), rect(0.03, 0.03, 0.0, 0.09), [(0, 0, 0.15)]], mh.JAW, hd)


def tail(B):
    tb = "tail"
    M = frame((0, 0.34, 0.66), (0, 0.25, 0.97), (1, 0, 0))
    B.loft(M, [rect(0.035, 0.035, 0.0, 0.0), rect(0.022, 0.022, 0.0, 0.30)], mh.LIMB, tb)
    B.loft(M, [rect(0.05, 0.05, 0.0, 0.30), rect(0.05, 0.05, 0.0, 0.34), [(0, 0, 0.40)]], mh.EMBER, tb)


mh.head = head
mh.tail = tail

if __name__ == "__main__":
    _rig, _body, _report = mh.build()
    if not globals().get("NO_EXPORT"):
        mh.cc.export(_rig, _body, mh.OUT_FBX, mh.OUT_BLEND)
    print("\n".join(_report[:1]))
