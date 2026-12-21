"""Storm Courier (25, Storm Giant's variant of a swarm unit; Design Session #25 K4). The Flying Courier of char_courier.py
(same rig, hull, pods, cargo and four clips) rebuilt for the storm: pale storm-blue dome plates (Steel 13; the Courier is
lavender), cyan glowing pod rings and intakes (SignalGlow: charged, like the Gale Walker's vents) and a glowing lightning
rod spike on top (the Courier has 2004 of the 2048 VAT vertices: a first try with tail fins and a boxed rod had 2148); the swarm's violet visor and muzzles stay (enemy identity, 18), the amber
cargo band stays (scrap inside: the player's colour).
Game numbers (StormCourier.asset): as the Flying Courier, windSpeedMultiplier 1.5 (it rides the wind: 1.5 x faster inside a
wind lane). Built by Claude without a concept (the developer approved the plan: "Tamamdır uygulayabilirsin").
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds.
Writes StormCourier.fbx (Unity) and StormCourier.blend (ArtSource)."""
import importlib, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
import char_courier as co
importlib.reload(co)

ROOT = r"C:\Dev\DiceSiege"
co.NAME = co.SCENE = "StormCourier"
co.OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\StormCourier\StormCourier.fbx")
co.OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\StormCourier\StormCourier.blend")

co.PLATE = ("Steel", 13)
co.ACCENT = ("Steel", 8)
co.GLOW = ("SignalGlow", 9)
ROD_TIP = ("SignalGlow", 12)

_hull = co.hull


def hull(B):
    _hull(B)
    # lightning rod: one glowing four-sided spike on the top octagon (16 vertices)
    B.loft(co.IDENT, [co.rect(0.07, 0.07, 0.0, 2.25 + co.DZ, dy=0.04), [(0, 0.04, 2.55 + co.DZ)]], ROD_TIP, "body", cap1=False)


co.hull = hull

if __name__ == "__main__":
    _rig, _body, _report = co.build()
    if not globals().get("NO_EXPORT"):
        co.cc.export(_rig, _body, co.OUT_FBX, co.OUT_BLEND)
    print("\n".join(_report[:1]))
