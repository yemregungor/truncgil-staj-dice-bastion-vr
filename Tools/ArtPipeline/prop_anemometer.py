"""Anemometer for the Storm Giant outpost (35, Faz 1 açıkları, madde 7: "karakolda rüzgâr gülü / anten"; developer
approved the list: "Ekleyelim önerilerini de uygulayabilirsin"). Two small weather masts on the Engine Reactor's
shoulders (bottom corners of the screen: on screen at every aspect, away from the play field), so the storm reads
around the player's own base too: a steel mast, a wind vane pointing downwind (the floor's scour direction, 24 deg),
a short radio antenna with a glowing tip, and a three-cup rotor that spins (Unity: Spinner on the rotor child).
Two objects in one FBX: "Anemometer" (static, pivot at the foot) and "Anemometer_Rotor" (pivot at the hub; the prefab
puts it at ROTOR_Y). Palette as the storm kit: Gunmetal steel, Hull cups (light: read from above), SignalGlow tips.
Made by Claude without a concept. Unity coordinates via blender_common.Builder.
Run inside Blender (MCP: runpy.run_path(path, run_name="__main__")); init_globals={"NO_EXPORT": True} only builds."""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from blender_common import Builder, export_fbx, tri_count

ROOT = r"C:\Dev\DiceSiege"
OUT = os.path.join(ROOT, r"Assets\_Project\Models\Environment\Props\Storm\Anemometer.fbx")
ROTOR_Y = 1.02               # hub height above the foot (Unity y)
WIND_YAW = 24.0              # downwind, degrees from +x towards +z (env_storm_surface.py)


def mast():
    b = Builder("Anemometer")
    b.box((0.0, 0.03, 0.0), (0.22, 0.06, 0.22), "Gunmetal", 4, bevel=0.015)                 # foot plate
    b.box((0.0, 0.50, 0.0), (0.06, 0.92, 0.06), "Gunmetal", 7, bevel=0.01)                  # mast
    b.cyl((0.0, ROTOR_Y - 0.06, 0.0), 0.045, 0.06, "Gunmetal", 5, segments=6)               # bearing under the rotor
    # wind vane: an arm through the mast pointing downwind, a fin at the tail, a small counterweight at the nose
    yaw = -WIND_YAW          # Unity rot_y is clockwise seen from above; +x towards +z is a negative yaw
    dx, dz = math.cos(math.radians(WIND_YAW)), math.sin(math.radians(WIND_YAW))
    b.box((0.0, 0.80, 0.0), (0.50, 0.025, 0.025), "Gunmetal", 6, bevel=0.0, rot_y_deg=yaw)
    b.box((dx * 0.24, 0.83, dz * 0.24), (0.14, 0.10, 0.012), "Hull", 12, bevel=0.0, rot_y_deg=yaw)
    b.box((-dx * 0.24, 0.80, -dz * 0.24), (0.05, 0.05, 0.05), "Gunmetal", 4, bevel=0.01, rot_y_deg=yaw)
    # radio antenna beside the mast, glowing tip
    b.box((0.08, 0.40, -0.05), (0.06, 0.06, 0.06), "Gunmetal", 5, bevel=0.01)
    b.box((0.08, 0.80, -0.05), (0.02, 0.76, 0.02), "Gunmetal", 8, bevel=0.0)
    b.cyl((0.08, 1.22, -0.05), 0.03, 0.08, "SignalGlow", 11, segments=6, radius_top=0.0)
    ob = b.to_object()
    ob.name = "Anemometer"
    return ob


def rotor():
    b = Builder("Anemometer_Rotor")
    b.cyl((0.0, 0.0, 0.0), 0.05, 0.06, "Gunmetal", 6, segments=6)                        # hub
    b.cyl((0.0, 0.05, 0.0), 0.02, 0.05, "SignalGlow", 10, segments=6, radius_top=0.0)     # glowing cap
    for k in range(3):
        a = 120.0 * k
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        b.box((c * 0.13, 0.0, s * 0.13), (0.24, 0.018, 0.018), "Gunmetal", 7, bevel=0.0, rot_y_deg=-a)
        # cup: a short open-faced box turned sideways (its mouth along the spin), light so it reads from above
        b.box((c * 0.26, 0.0, s * 0.26), (0.08, 0.07, 0.08), "Hull", 13, bevel=0.015, rot_y_deg=-a + 45.0)
    ob = b.to_object()
    ob.name = "Anemometer_Rotor"
    return ob


if __name__ == "__main__":
    for n in ("Anemometer", "Anemometer_Rotor"):
        old = bpy.data.objects.get(n)
        if old:
            bpy.data.objects.remove(old, do_unlink=True)
    m, r = mast(), rotor()
    print("Anemometer tris=%d, rotor tris=%d" % (tri_count([m]), tri_count([r])))
    if not globals().get("NO_EXPORT"):
        os.makedirs(os.path.dirname(OUT), exist_ok=True)
        export_fbx(OUT, [m, r])
        print("-> " + OUT)
