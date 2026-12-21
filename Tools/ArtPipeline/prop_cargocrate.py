"""Kit 7 (18): Cargo Crate for the top deck. Modelled by Claude in Blender from the developer's concept
(ArtSource/Environment/Props/CargoCrate/CargoCrate_Concept.png: gunmetal edge frame with heavy chamfered corner
blocks, painted side panels, latches in the middle of the front edges, a raised slatted lid, a small round amber
indicator light on the top front edge). The developer left the method to Claude ("bu karar sana kalmış"):
all boxes, so Blender, no Meshy credit.
Change from the concept: the crates are seen mostly from above (the one nearest the back wall shows only its top),
so the lid is a raised painted panel with three low gunmetal ribs instead of the concept's gunmetal grate (its
tall slats hid the gaps at the game camera's angle); otherwise the crates read as plain gunmetal from above. One model, three palette colour variants (the placeholders' Olive 6, Teal 5, Copper 6),
one FBX each. Size 1.2 x 0.875 x 1.0 m, pivot bottom centre, front (camera side) = -z.
Coordinates are Unity space via blender_common.Builder (x right, y up, z forward).
Run inside Blender (MCP: runpy.run_path) or headless: blender -b -P prop_cargocrate.py -- <out_dir>"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from blender_common import Builder, export_fbx, tri_count

ROOT = r"C:\Dev\DiceSiege"
OUT_DIR = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Props\CargoCrate")
VARIANTS = {"Teal": ("Teal", 5), "Olive": ("Olive", 6), "Copper": ("Copper", 6)}

BEAM = ("Gunmetal", 5)
CORNER = ("Gunmetal", 6)
LATCH = ("Gunmetal", 6)
SLAT = ("Gunmetal", 5)
RING = ("Gunmetal", 3)
LIGHT = ("AmberGlow", 9)

W, H, D = 1.2, 0.8, 1.0
T = 0.12                      # edge beam thickness
C = 0.26                      # corner block size


def box(b, x0, x1, y0, y1, z0, z1, col, bevel=0.0):
    b.box(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), *col, bevel=bevel)


def build(variant="Teal"):
    paint = VARIANTS[variant]
    b = Builder("CargoCrate_" + variant)
    hx, hz = W / 2, D / 2
    bx, bz = hx - 0.03, hz - 0.03                       # beams' outer faces (corner blocks stand 3 cm proud)
    box(b, -bx + 0.08, bx - 0.08, 0.04, H - 0.04, -bz + 0.08, bz - 0.08, paint)          # painted body (recessed panels)
    for sx in (-1, 1):
        for sz in (-1, 1):
            x0, x1 = sorted((sx * bx, sx * (bx - T)))
            z0, z1 = sorted((sz * bz, sz * (bz - T)))
            box(b, x0, x1, 0, H, z0, z1, BEAM)                                          # vertical edges
            cx0, cx1 = sorted((sx * hx, sx * (hx - C)))
            cz0, cz1 = sorted((sz * hz, sz * (hz - C)))
            for y0 in (0.0, H - C):
                box(b, cx0, cx1, y0, y0 + C, cz0, cz1, CORNER, bevel=0.07)              # corner blocks
    for y0 in (0.0, H - T):
        for sz in (-1, 1):
            z0, z1 = sorted((sz * bz, sz * (bz - T)))
            box(b, -bx, bx, y0, y0 + T, z0, z1, BEAM)                                   # edges along x
        for sx in (-1, 1):
            x0, x1 = sorted((sx * bx, sx * (bx - T)))
            box(b, x0, x1, y0, y0 + T, -bz, bz, BEAM)                                   # edges along z
    for sz in (-1, 1):                                                                  # latches, front and back
        z0, z1 = sorted((sz * (bz + 0.02), sz * (bz - T)))
        box(b, -0.12, 0.12, H - 0.22, H, z0, z1, LATCH)
        box(b, -0.12, 0.12, 0.0, 0.2, z0, z1, LATCH)
    # lid: painted plate flush with the top edges, a raised painted lid on it with three low gunmetal ribs
    # (the concept's tall slats hid the colour: at the game camera's 50 degrees they covered the gaps)
    lx, lz = 0.4, 0.3
    box(b, -bx + T, bx - T, H - 0.06, H, -bz + T, bz - T, paint)
    box(b, -lx, lx, H, H + 0.05, -lz, lz, paint, bevel=0.02)
    for z in (-0.15, 0.0, 0.15):
        box(b, -lx + 0.06, lx - 0.06, H + 0.05, H + 0.075, z - 0.025, z + 0.025, SLAT)
    # indicator light on the top front edge, left
    b.cyl((-0.26, H + 0.01, -bz + T / 2), 0.065, 0.02, *RING, segments=8)
    b.cyl((-0.26, H + 0.03, -bz + T / 2), 0.045, 0.03, *LIGHT, segments=8)
    ob = b.to_object()
    ob.name = "CargoCrate_" + variant
    return ob


if __name__ == "__main__":
    out_dir = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT_DIR
    os.makedirs(out_dir, exist_ok=True)
    for v in VARIANTS:
        old = bpy.data.objects.get("CargoCrate_" + v)
        if old:
            bpy.data.objects.remove(old, do_unlink=True)
        ob = build(v)
        path = os.path.join(out_dir, "CargoCrate_%s.fbx" % v)
        export_fbx(path, [ob])
        print("CargoCrate_%s tris=%d -> %s" % (v, tri_count([ob]), path))
