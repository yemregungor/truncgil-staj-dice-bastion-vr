"""Flying Courier enemy (19). Modelled by Claude in Blender from the developer's concept
(ArtSource/Enemies/FlyingCourier/FlyingCourier_Concept.png, 3/4 view: wide flat oval dome of radial armour plates
round a raised octagon, a short nose with a violet visor slit, two horizontal gunmetal thruster pods with violet rings
at both ends and a violet plate on top, under the hull a beige cargo box in gunmetal straps with a glowing amber band).
No Meshy. Colours are Claude's (the developer: "renkleri falan ayarlayabilirsin"); PLATE / CARGO select them.
Of four plate colours tried next to the Infantry (white), Raider (copper) and Tank (steel blue) at the game angle
(white, gold, lavender, olive) Claude chose lavender (Violet 12): violet is the swarm's colour and the amber cargo band
(scrap = the player's colour) stands out against it; white read as the Infantry, gold blended with the amber band and the
player's amber parts, olive was muddy (and the crates' colour).
The developer asked for a shooter ("uzaktan vursa ... ateş ediyormuş gibi"): short gun barrels come out of the front of
the thruster pods, each with a muzzle flash on its own bone (scaled to ~0 except on the shot frames; baked into the VAT).
Whether the Courier attacks from range is decided after the model; the Attack clip (alternating shots) also works
point-blank at the barricade.
Changes from the concept, for the 50 deg game camera: the hull and pods sit 0.10 m higher over the cargo, on a gunmetal
harness, so the box and its amber band show under the front edge of the dome; the whole drone is 1.35 m wide with the
pods (game radius 0.45). The harness leaves with the box when it breaks off.
Game numbers (FlyingCourier.asset): flies, hoverHeight 1.45 (bottom of the body), height 0.9, speed 1.3 m/s, 25 HP,
bonus scrap on death.
Rig: root, body (hull), thruster.L / .R (pods + barrels), flash.L / .R (muzzle flashes), cargo (box, straps, clamps).
The cargo is parented to the root (not the body) so it can break off in Death; in the other clips it is carried: its
pose is computed from the body's (carry()).
Clips (30 fps): Walk 36 f loop (flight: bob, sway, nose a little down), Attack 60 f loop (left shot at f3, right at f33,
with recoil; matches the game's shots, 2 per 2 s),
Hit 12 f, Death 36 f (jolt, falls spinning, the cargo breaks off on impact, the drone ends tilted on the ground).
Run inside Blender: runpy.run_path(path, run_name="__main__"); init_globals={"NO_EXPORT": True} only builds,
{"PLATE": ("Teal", 9)} sets the plate colour."""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceSiege\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector, Matrix, Euler, Quaternion
import char_common as cc
from char_common import rect, circle, frame, IDENT

ROOT = r"C:\Dev\DiceSiege"
OUT_FBX = os.path.join(ROOT, r"Assets\_Project\Models\Enemies\FlyingCourier\FlyingCourier.fbx")
OUT_BLEND = os.path.join(ROOT, r"ArtSource\Enemies\FlyingCourier\FlyingCourier.blend")
NAME = "FlyingCourier"
SCENE = "FlyingCourier"
FPS = 30
VAT_LIMIT = 2048

PLATE = globals().get("PLATE", ("Violet", 12))    # dome plates, nose (lavender, Claude's choice; see the docstring)
CARGO = globals().get("CARGO", ("Iron", 9))       # cargo box (concept: beige)
GAP = ("Gunmetal", 3)                             # dark layer under the plates (the gaps between them)
CORE = ("Gunmetal", 4)                            # belly, clamps, barrels
JOINT = ("Gunmetal", 6)                           # pods, pylons, cross bar
STRAP = ("Gunmetal", 5)
DARK = ("Gunmetal", 2)                            # visor frame, pod cores
ACCENT = ("Violet", 7)                            # plates on top of the pods
GLOW = ("VioletGlow", 10)                         # pod rings
EYE = ("VioletGlow", 11)                          # visor, muzzles
FLASH = ("VioletGlow", 13)
BAND = ("AmberGlow", 9)                           # cargo band: the player's colour = scrap inside

HOVER = 1.45                                      # bottom of the cargo box in the hover pose
DZ = 0.10                                         # hull and pods raised over the cargo (it shows under the nose)
UP = Matrix.Translation((0, 0, DZ))
POD_X, POD_Y, POD_Z, POD_R = 0.56, 0.02, 1.98 + DZ, 0.115
POD_FRONT, POD_LEN = -0.22, 0.48
MUZZLE_Y = POD_FRONT - 0.17
CARGO_HEAD = (0.0, -0.03, 1.89 + DZ)

BONES = [("root", (0, 0, 0), (0, 0, 0.2), None),
         ("body", (0, 0, 1.95 + DZ), (0, 0, 2.15 + DZ), "root"),
         ("thruster.L", (POD_X, POD_Y, POD_Z), (POD_X, POD_Y + 0.2, POD_Z), "body"),
         ("thruster.R", (-POD_X, POD_Y, POD_Z), (-POD_X, POD_Y + 0.2, POD_Z), "body"),
         ("flash.L", (POD_X, MUZZLE_Y, POD_Z), (POD_X, MUZZLE_Y - 0.1, POD_Z), "thruster.L"),
         ("flash.R", (-POD_X, MUZZLE_Y, POD_Z), (-POD_X, MUZZLE_Y - 0.1, POD_Z), "thruster.R"),
         ("cargo", CARGO_HEAD, (0.0, -0.03, 1.73), "root")]
HEAD = {name: Vector(h) for name, h, _t, _p in BONES}
BODY_PARTS = ("body", "thruster.L", "thruster.R", "flash.L", "flash.R")


def oval(rx, ry, z, seg=16, dy=0.0):
    return [(rx * math.cos(2 * math.pi * (j + 0.5) / seg), ry * math.sin(2 * math.pi * (j + 0.5) / seg) + dy, z)
            for j in range(seg)]


# ---------------------------------------------------------------- parts
def hull(B):
    b = "body"
    B.loft(UP, [oval(0.27, 0.23, 1.89, 12), oval(0.40, 0.35, 1.95, 12)], CORE, b, cap1=False)        # belly
    B.loft(UP, [oval(0.43, 0.38, 1.95, 12), oval(0.43, 0.38, 2.02, 12), oval(0.20, 0.18, 2.20, 12)], GAP, b)
    B.loft(UP, [rect(0.30, 0.22, 0.04, 1.70, dy=-0.03), rect(0.22, 0.18, 0.03, 1.895, dy=-0.03)], CORE, "cargo")   # harness (leaves with the box)
    # radial plates: 8 sectors, a little gap between them shows the dark layer
    rin, rout = (0.20, 0.18), (0.445, 0.395)
    stations = ((1.0, 2.045, 0.065), (0.55, 2.155, 0.04), (0.0, 2.215, 0.04))     # (s, top, thickness)
    half = math.radians(22.5 - 1.8)
    for k in range(8):
        th = -math.pi / 2 + k * math.pi / 4
        rings = []
        for s, top, t in stations:
            rx = rin[0] + (rout[0] - rin[0]) * s
            ry = rin[1] + (rout[1] - rin[1]) * s
            if k == 0:                                                              # the nose plate reaches further
                ry *= 1.0 + 0.10 * s
            a, c = th - half, th + half
            pa = (rx * math.cos(a), ry * math.sin(a))
            pc = (rx * math.cos(c), ry * math.sin(c))
            rings.append([(pa[0], pa[1], top), (pc[0], pc[1], top), (pc[0], pc[1], top - t), (pa[0], pa[1], top - t)])
        B.loft(UP, rings, PLATE, b)
    B.loft(UP, [circle(0.19, 2.19, 8), circle(0.19, 2.235, 8), circle(0.17, 2.255, 8)], PLATE, b)  # top octagon
    # nose with the visor slit
    B.loft(UP, [rect(0.30, 0.10, 0.03, 1.94, dy=-0.40), rect(0.26, 0.08, 0.03, 2.02, dy=-0.405)], PLATE, b)
    B.box((0, -0.452, 1.985), (0.21, 0.012, 0.060), DARK, b, M=UP)
    B.box((0, -0.457, 1.985), (0.17, 0.012, 0.036), EYE, b, M=UP)


def pods(B):
    for side, s in (("L", 1), ("R", -1)):
        tb, fb = "thruster." + side, "flash." + side
        x = s * POD_X
        M = frame((x, POD_FRONT, POD_Z), (0, 1, 0), (1, 0, 0))                     # local z: front -> back
        B.loft(M, [circle(0.105, 0.0, 8), circle(POD_R, 0.03, 8), circle(POD_R, POD_LEN - 0.04, 8),
                   circle(0.10, POD_LEN, 8)], JOINT, tb)                                                   # pod
        for z0 in (0.07, POD_LEN - 0.11):                                                                 # rings
            B.loft(M, [circle(POD_R + 0.007, z0, 8), circle(POD_R + 0.007, z0 + 0.03, 8)], GLOW, tb,
                   cap0=False, cap1=False)
        B.loft(M, [circle(0.085, -0.008, 8), circle(0.085, 0.0, 8)], GLOW, tb, cap1=False)                 # intake
        B.loft(M, [circle(0.050, -0.014, 8), circle(0.050, -0.008, 8)], DARK, tb, cap1=False)
        B.loft(M, [circle(0.085, POD_LEN, 8), circle(0.085, POD_LEN + 0.008, 8)], GLOW, tb, cap0=False)  # exhaust
        B.box((x, POD_Y + 0.02, POD_Z + POD_R + 0.012), (0.07, 0.17, 0.03), ACCENT, tb)                  # top plate
        B.box((s * 0.43, POD_Y, POD_Z), (0.12, 0.16, 0.07), JOINT, tb)                                    # pylon
        B.loft(M, [circle(0.038, -0.15, 6), circle(0.038, -0.014, 6)], CORE, tb)                         # barrel
        B.loft(M, [circle(0.048, -0.17, 6), circle(0.048, -0.15, 6)], EYE, tb)                           # muzzle
        # muzzle flash: a forward spike and a cross, on its own bone
        F = frame((x, MUZZLE_Y, POD_Z), (0, -1, 0), (1, 0, 0))                     # local z: forward
        B.loft(F, [circle(0.06, 0.0, 6), [(0, 0, 0.24)]], FLASH, fb)
        B.box((0, 0, 0.02), (0.26, 0.035, 0.03), FLASH, fb, M=F)
        B.box((0, 0, 0.02), (0.035, 0.26, 0.03), FLASH, fb, M=F)


def cargo(B):
    c = "cargo"
    y0 = -0.03
    B.loft(IDENT, [rect(0.40, 0.34, 0.035, HOVER, dy=y0), rect(0.40, 0.34, 0.035, 1.56, dy=y0)], CARGO, c)
    B.loft(IDENT, [rect(0.385, 0.325, 0.03, 1.56, dy=y0), rect(0.385, 0.325, 0.03, 1.62, dy=y0)], BAND, c,
           cap0=False, cap1=False)
    B.loft(IDENT, [rect(0.40, 0.34, 0.035, 1.62, dy=y0), rect(0.40, 0.34, 0.035, 1.73, dy=y0)], CARGO, c)
    t, w = 0.014, 0.07
    yf, yb, zb, zt = y0 - 0.17 - t / 2, y0 + 0.17 + t / 2, HOVER - t / 2, 1.73 + t / 2
    for sx in (0.10, -0.10):
        rings = []
        for (y, z), (sy, sz) in (((yf, zb), (-1, -1)), ((yf, zt), (-1, 1)), ((yb, zt), (1, 1)), ((yb, zb), (1, -1))):
            o = (y + sy * t / 2, z + sz * t / 2)
            i = (y - sy * t / 2, z - sz * t / 2)
            rings.append([(sx - w / 2, o[0], o[1]), (sx + w / 2, o[0], o[1]), (sx + w / 2, i[0], i[1]),
                          (sx - w / 2, i[0], i[1])])
        B.loft(IDENT, rings, STRAP, c, close=True)                             # strap round the box
        B.box((sx, y0, 1.775), (0.07, 0.11, 0.09), STRAP, c)                  # clamp arm into the harness


# ---------------------------------------------------------------- posing
def W(xyz):
    return Euler([math.radians(a) for a in xyz], 'XYZ').to_matrix()


def carry(body_rot=(0, 0, 0), body_t=(0, 0, 0), swing=(0, 0, 0), hang=0.0):
    """Cargo pose that follows the body (the cargo is parented to the root). swing: extra rotation in the body's frame;
    hang (0..1): how much the box stays upright against the body's pitch / roll."""
    Wb = W(body_rot)
    up = Euler((math.radians(-body_rot[0] * hang), math.radians(-body_rot[1] * hang), 0), 'XYZ').to_matrix()
    Wc = Wb @ up @ W(swing)
    hb = HEAD["body"]
    head = hb + Vector(body_t) + Wb @ (HEAD["cargo"] - hb)
    return {"cargo": Wc, "@cargo": tuple(head - HEAD["cargo"])}


def pose_of(body_rot=(0, 0, 0), body_t=(0, 0, 0), pods_=((0, 0, 0), (0, 0, 0)), recoil=(0.0, 0.0),
            flash=(0.0, 0.0), swing=(0, 0, 0), hang=0.6, cargo=None):
    p = {"body": body_rot, "@body": body_t,
         "thruster.L": pods_[0], "thruster.R": pods_[1],
         "@thruster.L": (0, recoil[0], 0), "@thruster.R": (0, recoil[1], 0),
         "%flash.L": max(flash[0], 0.001), "%flash.R": max(flash[1], 0.001)}
    p.update(cargo if cargo is not None else carry(body_rot, body_t, swing, hang))
    return p


def apply(rig, pose, lift=0.0):
    for pb in rig.pose.bones:
        r = pose.get(pb.name, (0, 0, 0))
        Wr = r if isinstance(r, Matrix) else W(r)
        R = cc.REST[pb.name]
        pb.rotation_quaternion = (R.inverted() @ Wr @ R).to_quaternion()
        pb.location = R.inverted() @ Vector(pose.get("@" + pb.name, (0, 0, 0)))
        sc = pose.get("%" + pb.name, 1.0)
        pb.scale = (sc, sc, sc)
    rig.pose.bones["root"].location = cc.local_vec("root", (0, 0, lift))


def zrange(body, groups=None):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = body.evaluated_get(dg)
    me = ev.to_mesh()
    idx = None if groups is None else {body.vertex_groups[g].index for g in groups}
    zs = [v.co.z for v in me.vertices if idx is None or any(g.group in idx for g in v.groups)]
    ev.to_mesh_clear()
    return min(zs), max(zs)


def settle(rig, body, pose, parts):
    """Puts the body group and / or the cargo on the floor (lowest point at 0) by moving their translations."""
    pose = dict(pose)
    for _ in range(2):
        apply(rig, pose)
        bpy.context.view_layer.update()
        if "carried" in parts:                                  # the whole drone down until the box touches
            lo, _hi = zrange(body, ("cargo",))
            for k in ("@body", "@cargo"):
                t = pose[k]
                pose[k] = (t[0], t[1], t[2] - lo)
            continue
        if "body" in parts:
            lo, _hi = zrange(body, BODY_PARTS)
            t = pose["@body"]
            pose["@body"] = (t[0], t[1], t[2] - lo)
        if "cargo" in parts:
            lo, _hi = zrange(body, ("cargo",))
            t = pose["@cargo"]
            pose["@cargo"] = (t[0], t[1], t[2] - lo)
    return pose


def make_clip(rig, body, name, frames, loop, keys, report, settle_parts=None):
    """keys: [(frame, pose)] or [(frame, pose, parts_to_settle)]. Every bone keyed (rotation, location, scale)."""
    rig.animation_data_create()
    rig.animation_data.action = None
    solved = []
    for k in keys:
        f, pose = k[0], dict(k[1])
        bounce = pose.pop("_bounce", 0.0)
        if len(k) > 2 and k[2]:
            pose = settle(rig, body, pose, k[2])
        if bounce:
            t = pose["@body"]
            pose["@body"] = (t[0], t[1], t[2] + bounce)
        solved.append((f, pose))
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data.action = act
    prev = {}
    for f, pose in solved:
        apply(rig, pose)
        for pb in rig.pose.bones:
            q = pb.rotation_quaternion.copy()
            if pb.name in prev and prev[pb.name].dot(q) < 0:
                q = Quaternion((-q.w, -q.x, -q.y, -q.z))
                pb.rotation_quaternion = q
            prev[pb.name] = q
            for path in ("rotation_quaternion", "location", "scale"):
                pb.keyframe_insert(path, frame=f, group=pb.name)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    act.use_cyclic = loop
    if loop:
        for fc in cc.action_fcurves(act):
            fc.modifiers.new('CYCLES')
            fc.update()
    return act


def check_clip(scene, rig, body, name, frames, report):
    """Lowest / highest point on every frame (interpolated frames too)."""
    rig.animation_data.action = bpy.data.actions[name]
    lows, highs = [], []
    for f in range(frames + 1):
        scene.frame_set(f)
        lo, hi = zrange(body)
        lows.append(lo)
        highs.append(hi)
    fl = min(range(len(lows)), key=lambda i: lows[i])
    report.append("%s: lowest %.3f (f%d), highest %.3f, end low %.3f high %.3f" %
                  (name, lows[fl], fl, max(highs), lows[-1], highs[-1]))
    return lows, highs


# ---------------------------------------------------------------- clips
NOSE = 6.0          # cruise: nose down a little
POD = 8.0           # pods tilt a little more


def walk_keys():
    """36 f (1.2 s): two bobs per cycle, one sway; the box hangs nearly upright and lags."""
    keys = []
    n = 36
    for f in range(n + 1):
        ph = 2 * math.pi * (f % n) / n
        rot = (NOSE + 1.5 * math.sin(2 * ph), 4.0 * math.sin(ph), 2.0 * math.sin(ph - 0.6))
        t = (0.02 * math.sin(ph - 0.5), 0.0, 0.035 * math.sin(2 * ph))
        pod = (POD + 3.0 * math.sin(2 * ph + 1.0), 0, 0)
        keys.append((f, pose_of(rot, t, (pod, pod), swing=(2.5 * math.sin(2 * ph - 0.9), -1.5 * math.sin(ph - 0.8), 0),
                               hang=0.7)))
    return keys


NEUTRAL = pose_of((NOSE, 0, 0), (0, 0, 0), ((POD, 0, 0), (POD, 0, 0)), hang=0.7)


def attack_keys():
    """60 f loop (2 s): aim down; the left gun fires at f3, the right at f33 (the game fires its shots at the same
    moments: 0.1 s and 1.1 s into the siege, every 2 s); each pod kicks back and up."""
    aim = 11.0

    def shot(lk=0.0, rk=0.0, lf=0.0, rf=0.0, roll=0.0, back=0.0):
        rot = (aim - 2.0 * (lk + rk), roll, 0)
        return pose_of(rot, (0, back, 0.0), ((POD - 14 * lk, 0, 0), (POD - 14 * rk, 0, 0)),
                       recoil=(0.07 * lk, 0.07 * rk), flash=(lf, rf), hang=0.7)

    def idle(f, ph):
        """Small hover drift between the shots (aim held)."""
        p = pose_of((aim + 1.0 * math.sin(ph), 2.0 * math.sin(ph), 0), (0.0, 0.0, 0.02 * math.sin(2 * ph)),
                    ((POD, 0, 0), (POD, 0, 0)), hang=0.7)
        return (f, p)

    k = [(0, shot()), (2, shot()),
         (3, shot(lk=1.0, lf=1.0, roll=-2.5, back=0.02)), (4, shot(lk=0.9, lf=1.25, roll=-2.5, back=0.025)),
         (6, shot(lk=0.5, roll=-1.0, back=0.015)), (11, shot()),
         idle(21, math.pi / 2),
         (32, shot()),
         (33, shot(rk=1.0, rf=1.0, roll=2.5, back=0.02)), (34, shot(rk=0.9, rf=1.25, roll=2.5, back=0.025)),
         (36, shot(rk=0.5, roll=1.0, back=0.015)), (41, shot()),
         idle(51, -math.pi / 2),
         (60, shot())]
    return k


def hit_keys():
    return [(0, NEUTRAL),
            (2, pose_of((-14, 8, 4), (0, 0.08, 0.04), ((POD - 12, 0, 0), (POD - 6, 0, 0)), swing=(16, -6, 0), hang=0.7)),
            (6, pose_of((NOSE + 5, -3, -1), (0, 0.02, -0.015), ((POD + 4, 0, 0), (POD + 4, 0, 0)), swing=(-8, 3, 0),
                        hang=0.7)),
            (12, NEUTRAL)]


BOX_C = Vector((0.0, -0.03, 1.59))      # cargo box centre in the rest pose


def box_at(crot, cxy):
    """Cargo translation that puts the box centre over (x, y) with world rotation crot (z is settled later)."""
    Wc = W(crot)
    p0 = HEAD["cargo"]
    c = Vector((cxy[0], cxy[1], BOX_C.z))
    return tuple(c - p0 - Wc @ (BOX_C - p0))


def death_keys():
    """Jolt, falls spinning (yaw), the box hits the floor first, breaks off and tips over forward; the drone comes
    down beside it tilted on one pod, bounces once, lies still. Third item: what settle() puts on the floor."""
    def fall(f, rot, t, pods_=((POD, 0, 0), (POD, 0, 0)), swing=(0, 0, 0), mode=None):
        return (f, pose_of(rot, t, pods_, swing=swing, hang=0.3), mode)

    def apart(f, rot, t, crot, cxy, pods_, bounce=0.0):
        p = pose_of(rot, t, pods_, cargo={"cargo": W(crot), "@cargo": box_at(crot, cxy)})
        if bounce:
            p["_bounce"] = bounce
        return (f, p, ("body", "cargo"))

    broken = ((20, 0, 18), (-8, 0, -10))                     # pods knocked askew

    def lerp(a, b, u):
        return tuple(x + (y - x) * u for x, y in zip(a, b))

    def falling(f):
        """f3 -> f16: drops like a stone (z ~ u^2, about twice gravity), spinning up and tilting; pods sputter."""
        u = (f - 3) / 13.0
        rot = lerp((-16, 12, 6), (15, 22, 108), u ** 0.8)
        t = (0.0, 0.06 + (0.03 - 0.06) * u, 0.03 - 1.45 * u * u)
        pl = lerp((-10, 0, 0), (55, 0, 0), min(1.0, 1.6 * u))
        pr = lerp((POD + 10, 0, 0), (-15, 0, 0), u)
        return (f, pose_of(rot, t, (pl, pr), hang=0.3), None)

    return [
        (0, NEUTRAL, None),
        fall(3, (-16, 12, 6), (0, 0.06, 0.03), ((-10, 0, 0), (POD + 10, 0, 0)), swing=(14, 0, 0)),
    ] + [falling(f) for f in range(4, 16)] + [
        fall(16, (15, 22, 108), (0, 0.03, -1.1), ((55, 0, 0), (-15, 0, 0)), mode=("carried",)),
        apart(18, (16, 21, 118), (0.08, 0.05, -1.3), (12, 3, 109), (-0.01, -0.04), broken, bounce=0.07),
        apart(19, (16, 20, 124), (0.16, 0.08, -1.3), (24, 4, 110), (-0.02, -0.08), broken),
        apart(22, (10, 13, 132), (0.26, 0.15, -1.3), (58, 4, 114), (-0.04, -0.20), broken, bounce=0.06),
        apart(26, (13, 17, 138), (0.30, 0.18, -1.3), (90, 4, 116), (-0.05, -0.30), broken),
        apart(30, (12, 15, 139), (0.30, 0.18, -1.3), (86, 4, 116), (-0.05, -0.30), broken),
        apart(36, (12, 15, 139), (0.30, 0.18, -1.3), (86, 4, 116), (-0.05, -0.30), broken),
    ]


# ---------------------------------------------------------------- main
def build():
    scene = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    bpy.context.window.scene = scene
    scene.render.fps = FPS
    cc.clear_old((NAME, NAME + "_Rig"))
    rig = cc.build_rig(scene, NAME + "_Rig", BONES)
    B = cc.Body(BONES)
    hull(B)
    pods(B)
    cargo(B)
    flat = B.flat_verts()
    body = B.to_object(NAME, scene, rig, BONES)
    report = ["flat vertices %d / %d, triangles %d, plate %s, cargo %s" %
              (flat, VAT_LIMIT, sum(len(p.vertices) - 2 for p in body.data.polygons), PLATE, CARGO)]
    make_clip(rig, body, "Walk", 36, True, walk_keys(), report)
    make_clip(rig, body, "Attack", 60, True, attack_keys(), report)
    make_clip(rig, body, "Hit", 12, False, hit_keys(), report)
    dk = death_keys()
    make_clip(rig, body, "Death", 36, False, dk, report)
    for name, n in (("Walk", 36), ("Attack", 60), ("Hit", 12), ("Death", 36)):
        check_clip(scene, rig, body, name, n, report)
    rig.animation_data.action = bpy.data.actions["Walk"]
    scene.frame_start, scene.frame_end = 0, 36
    scene.frame_set(0)
    return rig, body, report


if __name__ == "__main__":
    _rig, _body, _report = build()
    if not globals().get("NO_EXPORT"):
        cc.export(_rig, _body, OUT_FBX, OUT_BLEND)
    print("\n".join(_report))
