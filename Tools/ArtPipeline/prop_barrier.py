"""Kit 3 (18): front barrier (the siege line in front of the base, 08: "ön barikat"). Modelled by Claude in Blender
from the developer's concept (ArtSource/Environment/Props/Barrier/Barrier_Concept.png): chunky posts with glowing
amber caps, a low heavy rail with a glowing strip on top, same language as the Engine Reactor / Warp Gate
("Sade": gunmetal body, mid-grey panels, AmberGlow 7).
One object for the whole 10 m line (wall to wall): 6 posts at x = -4.6 + 1.84 i (module 1.84 m, as before),
rail from -5.0 to 5.0 so the ends meet the side walls exactly.
Visual only (no collider). Depth kept within +-0.19 m: placed at z 2.2 its back face stays in front of the siege
line (z 2.4) where enemies stop, so sieging enemies do not clip into it. Post top 0.55 m (knee-high).
Coordinates are Unity space via blender_common.Builder (x right, y up, z forward = toward the gate).
Run inside Blender (MCP: runpy.run_path) or headless: blender -b -P prop_barrier.py -- <out.fbx>"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from blender_common import Builder, export_fbx, tri_count

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Props\Barrier\Barrier.fbx")

POSTS = [-4.6 + 1.84 * i for i in range(6)]
HALF = 5.0          # rail ends (inner faces of the side walls)
GLOW = ("AmberGlow", 7)


def build(name="Barrier"):
    b = Builder(name)
    # rail (continuous, posts sit over it; the glow strip is hidden inside the posts)
    b.box((0, 0.02, 0), (2 * HALF, 0.04, 0.24), "Gunmetal", 3, bevel=0)             # foot
    b.box((0, 0.13, 0), (2 * HALF, 0.18, 0.20), "Gunmetal", 5, bevel=0.02)          # body
    b.box((0, 0.235, 0), (2 * HALF, 0.03, 0.22), "Gunmetal", 3, bevel=0.01)         # lip
    b.box((0, 0.254, 0), (2 * HALF, 0.012, 0.06), *GLOW, bevel=0)                   # glowing strip
    for s in (-1, 1):
        b.box((0, 0.12, s * 0.101), (2 * HALF, 0.05, 0.004), "Gunmetal", 3, bevel=0)  # side groove
    for x in POSTS:
        b.box((x, 0.05, 0), (0.60, 0.10, 0.38), "Gunmetal", 4, bevel=0.03)          # plinth
        b.box((x, 0.25, 0), (0.46, 0.34, 0.30), "Gunmetal", 5, bevel=0.035)         # body
        for s in (-1, 1):
            b.box((x, 0.25, s * 0.153), (0.28, 0.20, 0.012), "Deck", 7, bevel=0)     # front / back panel
            b.box((x + s * 0.232, 0.25, 0), (0.012, 0.20, 0.18), "Deck", 7, bevel=0)  # side panel
        b.box((x - 0.13, 0.09, -0.2), (0.14, 0.16, 0.04), "Deck", 6, bevel=0.015)   # front foot (camera side)
        b.box((x, 0.47, 0), (0.50, 0.10, 0.34), "Gunmetal", 6, bevel=0.03)          # cap
        b.box((x, 0.5325, 0), (0.32, 0.025, 0.20), *GLOW, bevel=0)                  # glowing top
    ob = b.to_object()
    ob.name = name
    return ob


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT
    ob = build()
    os.makedirs(os.path.dirname(out), exist_ok=True)
    export_fbx(out, [ob])
    print("Barrier tris=%d -> %s" % (tri_count([ob]), out))
