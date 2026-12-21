"""Gale Walker (25, Storm Giant's native enemy; Design Session #25 K4). Built by Claude without a concept (the developer
approved the plan: "Tamamdır uygulayabilirsin"); if he does not like it, it is rebuilt from a Nano Banana Pro concept.
A heavy storm trooper with a turbine on its back: the Infantry's rig and four clips (char_infantry.py), but dark storm-grey
armour (Gunmetal 12-15; the Infantry is Hull white, the Shield Tank Steel blue), no shield and no blade (it fights with
the wind): a chest intake and fan vents on both forearms glowing cyan, and a big ducted rotor lying flat behind the
shoulders on a backpack boom, spinning in every clip. From the camera above (seen from the front, 50 degrees down) a flat
rotor reads best (a first try tilted 30 degrees back read as a thin halo over the head); a pale ring behind the body, the
same ring the game draws
on the floor around it (EnemyShieldView: its wind shield; GaleWalker.asset windShieldRadius: flying dice are blown away,
dice rolling low are not).
Rig: the Infantry's 14 bones + "rotor" (child of spine, along the rotor's axis). Clips: the Infantry's keys, the rotor
turned on every key (Walk / Attack one turn per loop, Hit half a turn, Death slowing to a stop).
35 (Faz 1 açıkları, madde 11): the natives are infected by the swarm (violet machine parts); the Gale Walker is already an
armoured trooper on the Infantry's body (violet visor and crest) and has 20 vertices to spare: only the rotor hub turns
violet (seen from above: a violet core in the pale ring).
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds.
Writes GaleWalker.fbx (Unity) and GaleWalker.blend (ArtSource)."""
import importlib, math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Quaternion, Vector
import char_infantry as ci
importlib.reload(ci)

ROOT = r"C:\Dev\DiceSiege"
ci.NAME = ci.SCENE = "GaleWalker"
ci.OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\GaleWalker\GaleWalker.fbx")
ci.OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\GaleWalker\GaleWalker.blend")

ci.HELMET = ("Gunmetal", 15)     # first try 13 / 12 / 10: 1.97-2.04 : 1 on the floor (rule >= 2.2)
ci.PLATE = ("Gunmetal", 14)
ci.PLATE_LO = ("Gunmetal", 12)
ci.JOINT = ("Void", 9)
ci.CORE = ("Void", 6)
ci.GRIP = ("Gunmetal", 8)
VENT = ("SignalGlow", 7)
FAN_RING = ("Hull", 12)
FAN_BLADE = ("Hull", 10)
FAN_HUB = ("VioletGlow", 11)    # 35: the swarm's machine core (was SignalGlow 10; vents stay cyan: the wind)

# rotor: flat, behind the shoulders, on a boom from the backpack (just above the shoulder pads, clear of the head)
ROTOR_AXIS = Vector((0.0, 0.0, 1.0))
ROTOR_BASE = Vector((0.0, 0.66, 1.18))
ROTOR_HUB = ROTOR_BASE + ROTOR_AXIS * 0.12
ROTOR_R = 0.42
ci.BONES.append(("rotor", tuple(ROTOR_BASE), tuple(ROTOR_BASE + ROTOR_AXIS * 0.25), "spine"))
ci.JOINTS["rotor"] = (ROTOR_BASE.copy(), ROTOR_BASE + ROTOR_AXIS * 0.25)

_torso, _make_clip = ci.torso, ci.make_clip


def disc(B, centre, normal, r, depth, col, bone, seg=6, xhint=(1, 0, 0)):
    m = ci.frame(centre, normal, xhint)
    B.loft(m, [ci.circle(r, 0.0, seg), ci.circle(r, depth, seg)], col, bone)


def torso(B):
    _torso(B)
    sb = "spine"
    disc(B, (0, -0.205, 1.00), (0, -1, 0), 0.11, 0.02, ci.CORE, sb, xhint=(1, 0, 0))     # chest intake
    disc(B, (0, -0.222, 1.00), (0, -1, 0), 0.065, 0.012, VENT, sb, xhint=(1, 0, 0))
    B.box((0, 0.24, 1.00), (0.40, 0.20, 0.36), ci.PLATE_LO, sb, ch=0.04)                   # backpack
    B.box((0, 0.50, 1.22), (0.10, 0.34, 0.08), ci.JOINT, sb)                              # rotor boom


def arms(B):
    """The Infantry's arms without shield and blade: both forearms end in a fist and carry a glowing fan vent."""
    for side, s in (("L", 1), ("R", -1)):
        ub, fb = "upperarm." + side, "forearm." + side
        ua, uj = ci.JOINTS[ub]
        fa, fw = ci.JOINTS[fb]
        pad = ci.frame((s * 0.37, 0.0, 1.11), (0, 1, 0), (1, 0, 0))
        B.loft(pad, [ci.rect(0.28, 0.18, 0.07, -0.17), ci.rect(0.33, 0.23, 0.08, 0.15)], ci.PLATE, ub)
        B.box((s * 0.375, -0.01, 0.99), (0.26, 0.29, 0.045), ci.JOINT, ub)
        B.loft(ci.frame(ua, uj - ua), [ci.circle(0.075, 0.02, 6), ci.circle(0.075, 0.26, 6)], ci.JOINT, ub)
        B.box(tuple(uj), (0.13, 0.15, 0.11), ci.JOINT, fb)
        fr = ci.frame(fw, fa - fw)
        B.loft(fr, [ci.rect(0.22, 0.23, 0.05, 0.01), ci.rect(0.17, 0.18, 0.04, 0.22)], ci.PLATE, fb)
        B.loft(fr, [ci.rect(0.11, 0.13, 0.03, -0.12), ci.rect(0.13, 0.15, 0.03, -0.005)], ci.GRIP, fb)   # fist
        # fan vent on the outer side of the forearm
        mid = (Vector(fa) + Vector(fw)) * 0.5
        disc(B, tuple(mid + Vector((s * 0.115, 0, 0))), (s, 0, 0), 0.085, 0.02, VENT, fb, xhint=(0, 0, 1))


def rotor(B):
    rb = "rotor"
    m = ci.frame(tuple(ROTOR_HUB), tuple(ROTOR_AXIS), (1, 0, 0))
    # duct: a flat ring (from above a pale ring), the hub glowing
    B.loft(m, [ci.circle(ROTOR_R, 0.02, 12), ci.circle(ROTOR_R - 0.09, 0.02, 12)], FAN_RING, rb, cap0=False, cap1=False)
    B.loft(m, [ci.circle(0.075, -0.04, 6), ci.circle(0.075, 0.05, 6)], FAN_HUB, rb)
    e1 = Vector((1, 0, 0))
    e2 = ROTOR_AXIS.cross(e1).normalized()
    for k in range(3):
        a = 2 * math.pi * k / 3
        d = e1 * math.cos(a) + e2 * math.sin(a)
        bm = ci.frame(tuple(ROTOR_HUB + d * 0.21), tuple(ROTOR_AXIS), tuple(d))
        B.box((0, 0, 0), (0.28, 0.13, 0.02), FAN_BLADE, rb, M=bm)


def build_body(scene, rig):
    B = ci.Body()
    ci.head(B)
    torso(B)
    arms(B)
    ci.legs(B)
    rotor(B)
    flat = B.flat_verts()
    me = bpy.data.meshes.new(ci.NAME)
    B.bm.to_mesh(me)
    B.bm.free()
    for p in me.polygons:
        p.use_smooth = False
    body = bpy.data.objects.new(ci.NAME, me)
    scene.collection.objects.link(body)
    for name, *_ in ci.BONES:
        body.vertex_groups.new(name=name)
    me.materials.append(bpy.data.materials.get("M_Palette") or bpy.data.materials.new("M_Palette"))
    body.parent = rig
    mod = body.modifiers.new("Armature", 'ARMATURE')
    mod.object = rig
    return body, flat


def spin_euler(deg):
    q = Quaternion(ROTOR_AXIS, math.radians(deg))
    return tuple(math.degrees(a) for a in q.to_euler('XYZ'))


def make_clip(rig, body, name, frames, loop, keys, report):
    """The Infantry's keys with the rotor turned: Walk / Attack one turn per loop, Hit half a turn, Death slows to a stop."""
    out = []
    for f, pose in keys:
        u = f / float(frames)
        if name == "Death":
            deg = 270.0 * (1 - (1 - u) ** 2)
        elif name == "Hit":
            deg = 180.0 * u
        else:
            deg = 360.0 * u
        p = dict(pose)
        p["rotor"] = spin_euler(deg)
        out.append((f, p))
    return _make_clip(rig, body, name, frames, loop, out, report)


ci.build_body, ci.make_clip = build_body, make_clip

if __name__ == "__main__":
    _rig, _body, _report = ci.build()
    if not globals().get("NO_EXPORT"):
        ci.export(_rig, _body)
    print("\n".join(r for r in _report if "flat" in r or "vert" in r.lower()) or "\n".join(_report[:3]))
