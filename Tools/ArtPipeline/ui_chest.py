"""75 (4.9) sandık görselleri, v2: İKMAL KAPSÜLÜ. Geliştirici: "Farklı bir sandık modeli olsun ayrıca oyunun görsel diline pek
uymuyor gibi geldi" (v1 klasik hazine sandığıydı; yedeği Docs/Backup/chest49_2026-11-24/).
Oyunun dili: ana gemiden inen kapsül (SkyPod, gökten inen taret kapsülü) ve Çekirdek / barikat: altıgen gövde, açık gri Hull
kapaklar, koyu Gunmetal çerçeve ve kapaklar, kehribar (Amber) şeritler, AmberGlow ışıklar; ön kapakta kehribar zar beşlisi.
Açılış SkyPod gibi: üç kapak (her biri iki altıgen yüz) alttaki menteşeden dışa açılır, içte parlayan çekirdek.
Yumuşak ışık (oyundaki gibi güneş + ortam), palet dokusu en yakın komşu (Materials/Palette/T_Palette.png, alfa CHANNEL_PACKED).
Çıktı 512 x 512 saydam, aynı kamera / çerçeve: UI/Sprites/T_UI_Chest_Closed.png, _Half.png (kapaklar 40°), _Open.png (78°).
Ayrı sahnede ("ChestUI") kurulur ve sonunda silinir. MCP: runpy.run_path(<bu dosya>, run_name="__main__")"""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceBastion\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Matrix
from blender_common import Builder, P

ROOT = r"C:\Dev\DiceBastion"
PALETTE_PNG = os.path.join(ROOT, r"Assets\_Project\Materials\Palette\T_Palette.png")
OUT = os.path.join(ROOT, r"Assets\_Project\UI\Sprites")
SIZE = 512
R = 0.46                          # altıgen yarıçapı (köşe)
AP = R * math.cos(math.radians(30))   # kenar orta uzaklığı
Y0, Y1 = 0.17, 0.77               # kapakların alt / üst kenarı
FACES = [k * 60.0 for k in range(6)]  # yüz ortalarının açıları (Unity, x'ten z'ye); -60 = kameraya bakan
FRONT = 300.0


def polar(r, a, y):
    return (r * math.cos(math.radians(a)), y, r * math.sin(math.radians(a)))


def hexring(b, y0, y1, r_out, col, bevel=0.015):
    """Altıgen halka / kapak: yüz başına bir kutu (köşeler hafif taşar, bevel kapatır)."""
    side = 2.0 * r_out * math.tan(math.radians(30)) + 0.02
    for a in FACES:
        c = polar(r_out - 0.04, a, (y0 + y1) / 2)
        b.box(c, (0.08, y1 - y0, side), *col, bevel=bevel, rot_y_deg=-a)


def body():
    b, g = Builder("PodBody"), Builder("PodBodyGlow")
    # taban: koyu altıgen plaka + kehribar ayaklar
    hexring(b, 0.0, 0.13, R + 0.08, ("Gunmetal", 4), bevel=0.02)
    b.cyl((0, 0.065, 0), R + 0.02, 0.13, "Gunmetal", 3, segments=12)
    for a in (FRONT - 30.0, FRONT + 90.0, FRONT + 210.0):
        b.box(polar(R + 0.1, a, 0.05), (0.18, 0.1, 0.12), "Amber", 10, bevel=0.015, rot_y_deg=-a)
    b.cyl((0, Y0 - 0.02, 0), R - 0.02, 0.04, "Gunmetal", 5, segments=12)               # alt bilezik
    # iç çerçeve: kapak aralarında koyu dikmeler, içte çekirdek
    for a in (FRONT - 30.0, FRONT + 90.0, FRONT + 210.0):      # kapak sınırları (köşeler)
        b.box(polar(R - 0.03, a, (Y0 + Y1) / 2), (0.09, Y1 - Y0, 0.09), "Gunmetal", 5, bevel=0.02, rot_y_deg=-a)
    for k in range(6):                                                                  # çekirdek kafesi: 6 koyu çubuk
        a = FRONT + 60.0 * k
        b.box(polar(0.30, a, (Y0 + Y1) / 2), (0.05, Y1 - Y0, 0.05), "Gunmetal", 3, bevel=0.01, rot_y_deg=-a)
    for y in (Y0 + 0.08, Y1 - 0.06):
        b.cyl((0, y, 0), 0.31, 0.04, "Gunmetal", 3, segments=12)                       # kafes halkaları
    g.cyl((0, (Y0 + Y1) / 2, 0), 0.27, Y1 - Y0 - 0.04, "AmberGlow", 13, segments=12)    # parlayan çekirdek
    # üst kapak
    b.cyl((0, Y1 + 0.03, 0), R + 0.01, 0.06, "Amber", 11, segments=12)                  # kehribar bilezik
    hexring(b, Y1 + 0.06, Y1 + 0.17, R + 0.03, ("Gunmetal", 5))
    b.cyl((0, Y1 + 0.115, 0), R - 0.02, 0.11, "Gunmetal", 4, segments=12)
    b.cyl((0, Y1 + 0.22, 0), 0.34, 0.1, "Hull", 9, segments=6, radius_top=0.22)         # kubbe
    b.cyl((0, Y1 + 0.285, 0), 0.16, 0.04, "Gunmetal", 3, segments=6)
    g.cyl((0, Y1 + 0.31, 0), 0.1, 0.03, "AmberGlow", 13, segments=6)                    # tepe ışığı
    side = 2.0 * (R + 0.03) * math.tan(math.radians(30))
    for a in FACES:                                                                     # kapak şeridi (yüz başına)
        g.box(polar(R + 0.035, a, Y1 + 0.115), (0.012, 0.03, side * 0.6), "AmberGlow", 12, bevel=0, rot_y_deg=-a)
    return b.to_object(), g.to_object(material="M_ChestGlow")


def petal(k):
    """k. kapak: iki altıgen yüz (FRONT-30+120k ve +60 merkezli), menteşe alt kenarda."""
    b, g = Builder("Petal%d" % k), Builder("Petal%dGlow" % k)
    side = 2.0 * R * math.sin(math.radians(30)) - 0.035
    mids = [FRONT + 120.0 * k + d for d in (0.0, 60.0)]
    for a in mids:
        h = Y1 - Y0
        b.box(polar(AP, a, (Y0 + Y1) / 2), (0.05, h, side), "Hull", 9, bevel=0.012, rot_y_deg=-a)                 # kapak
        b.box(polar(AP + 0.03, a, Y0 + 0.05), (0.02, 0.05, side - 0.02), "Gunmetal", 4, bevel=0, rot_y_deg=-a)    # alt kenar
        b.box(polar(AP + 0.03, a, Y1 - 0.05), (0.02, 0.05, side - 0.02), "Gunmetal", 4, bevel=0, rot_y_deg=-a)    # üst kenar
        g.box(polar(AP - 0.03, a, (Y0 + Y1) / 2), (0.01, h - 0.08, side - 0.06), "AmberGlow", 12, bevel=0, rot_y_deg=-a)  # iç yüz
        if abs(((a - FRONT) + 180.0) % 360.0 - 180.0) < 1.0:
            # ön yüz: kehribar zar beşlisi (oyunun adı ve zarı)
            for dx, dy in ((-0.1, 0.1), (0.1, 0.1), (0.0, 0.0), (-0.1, -0.1), (0.1, -0.1)):
                px = polar(AP + 0.035, a, (Y0 + Y1) / 2 + dy)
                t = (-math.sin(math.radians(a)), 0.0, math.cos(math.radians(a)))
                c = (px[0] + t[0] * dx, px[1], px[2] + t[2] * dx)
                g.box(c, (0.02, 0.07, 0.07), "AmberGlow", 13, bevel=0.008, rot_y_deg=-a)
            b.box(polar(AP + 0.03, a, (Y0 + Y1) / 2), (0.015, 0.33, 0.33), "Gunmetal", 3, bevel=0.03, rot_y_deg=-a)
        else:
            b.box(polar(AP + 0.03, a, (Y0 + Y1) / 2), (0.02, h - 0.14, 0.07), "Amber", 10, bevel=0, rot_y_deg=-a)   # kehribar şerit
    return b.to_object(), g.to_object(material="M_ChestGlow")


def open_petal(objs, k, deg):
    """Kapak k'yı alt menteşesinden dışa açar (deg: 0 kapalı)."""
    mid = FRONT + 120.0 * k + 30.0
    hinge_r = AP * math.cos(math.radians(30))
    pivot = P(*polar(hinge_r + 0.02, mid, Y0))
    tangent = P(-math.sin(math.radians(mid)), 0.0, math.cos(math.radians(mid))) - P(0, 0, 0)
    m = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(deg), 4, tangent.normalized()) @ Matrix.Translation(-pivot)
    for o in objs:
        o.data.transform(m)


def palette_mat():
    m = bpy.data.materials.get("M_PodPalette") or bpy.data.materials.new("M_PodPalette")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(PALETTE_PNG, check_existing=True)
    tex.image.alpha_mode = 'CHANNEL_PACKED'
    tex.interpolation = 'Closest'
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.62
    for key in ("Specular IOR Level", "Specular"):
        if key in bsdf.inputs:
            bsdf.inputs[key].default_value = 0.25
            break
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
    return m


def glow_mat():
    m = bpy.data.materials.get("M_ChestGlow") or bpy.data.materials.new("M_ChestGlow")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (1.0, 0.36, 0.03, 1)  # AmberGlow (turuncu kehribar)
    em.inputs["Strength"].default_value = 1.5
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    return m


def setup(sc):
    r = sc.render
    r.engine = 'BLENDER_EEVEE'
    r.resolution_x = r.resolution_y = SIZE
    r.film_transparent = True
    r.image_settings.file_format = 'PNG'
    r.image_settings.color_mode = 'RGBA'
    sc.view_settings.view_transform = 'Standard'
    cd = bpy.data.cameras.new("ChestCam")
    cd.type = 'ORTHO'
    cd.ortho_scale = 2.15
    cam = bpy.data.objects.new("ChestCam", cd)
    sc.collection.objects.link(cam)
    target = P(0.0, 0.62, 0.0)
    cam.location = P(1.45, 2.05, -2.55)
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.camera = cam
    ld = bpy.data.lights.new("ChestKey", 'SUN')
    ld.energy = 3.2
    ld.angle = math.radians(8)
    key = bpy.data.objects.new("ChestKey", ld)
    sc.collection.objects.link(key)
    src = P(-1.4, 2.8, -1.2)
    key.rotation_euler = (P(0, 0, 0) - src).to_track_quat('-Z', 'Y').to_euler()
    w = bpy.data.worlds.new("ChestWorld")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.30, 0.33, 0.45, 1)   # ortam (oyunun lacivert gölgesi)
    bg.inputs[1].default_value = 0.9
    sc.world = w


def main():
    win = bpy.context.window
    prev = win.scene
    sc = bpy.data.scenes.new("ChestUI")
    win.scene = sc
    try:
        palette_mat(); glow_mat()
        setup(sc)
        objs = list(body())
        petals = [petal(k) for k in range(3)]
        for o in objs + [p for pair in petals for p in pair]:
            if o.data.materials and o.data.materials[0].name == "M_Palette":
                o.data.materials[0] = bpy.data.materials["M_PodPalette"]
            for poly in o.data.polygons:
                poly.use_smooth = False
        os.makedirs(OUT, exist_ok=True)
        done = 0.0
        for name, deg in (("Closed", 0.0), ("Half", 40.0), ("Open", 78.0)):
            for k, pair in enumerate(petals):
                open_petal(pair, k, deg - done)
            done = deg
            sc.render.filepath = os.path.join(OUT, "T_UI_Chest_%s.png" % name)
            bpy.ops.render.render(write_still=True)
            print("[chest] " + sc.render.filepath)
    finally:
        win.scene = prev
        for o in list(sc.objects):
            data = o.data
            bpy.data.objects.remove(o, do_unlink=True)
            if data is not None and data.users == 0:
                if isinstance(data, bpy.types.Mesh): bpy.data.meshes.remove(data)
                elif isinstance(data, bpy.types.Camera): bpy.data.cameras.remove(data)
                elif isinstance(data, bpy.types.Light): bpy.data.lights.remove(data)
        if sc.world: bpy.data.worlds.remove(sc.world)
        bpy.data.scenes.remove(sc)


if __name__ == "__main__":
    main()
