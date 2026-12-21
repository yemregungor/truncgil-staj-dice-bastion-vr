"""75 (2.0, Design Session #3): gökten inen şeylerin modelleri, oyunun diliyle. Geliştirici: "o düşen şeylerin modellerini de
yenileyelim oyunla alakası yok gibi duruyor" · "modelleri de oyuna göre yapalım" · (2. tur) "O değiştir dediğim modelleri de
halledelim oyunun görsel diline onlar da uysun".
v2 (efektler 2. tur): Çekirdek / barikatla aynı dil: açık gri Hull gövde + koyu Gunmetal bantlar + kehribar (Amber) işaretler;
koyu zeminde okunur (v1 koyu gövdeliydi, sahada kayboluyordu). Parlayan kısımlar daha kalın.
Her model iki malzeme: M_Palette (palet UV'leri, gövde) + M_Sky_Glow (yüzün rengini alan parlayan kısım; Unity'de SkyStrikes
renk verir). Pivot ortada, burun aşağıda (-y); Unity koordinatları (blender_common.Builder).
  SkyPod   — iniş kapsülü (Turret, Twin): sekizgen gövde, 3 kapak (ayrı nesneler "Petal0..2", menteşe altta; Unity'de yere
             oturunca dışa açılır), içte parlayan çekirdek + taret namlusu, kehribar bant, itici.
  SkyBomb  — Fusion Bomb: yerdeki bombayla aynı dil (koyu gövde, sarı-siyah tehlike bandı, sarı kapak) + kuyruk kanatları.
  SkyShard — Cryo Nova: buz kristali kümesi (Steel / Teal), içte parlayan çekirdek.
  SkyDart  — Overdrive'ın kinetik vuruşu: açık gri tungsten çubuk, kehribar kanatlar, kalın parlak halkalar.
  Mothership (yalnız gölge dokusu için; FBX'e çıkmaz): kama gövde, kanatlar, motor kapsülleri. render_shadow() üstten
             ortografik siluet → VFX/Textures/T_Fx_ShipShadow.png.
MCP: runpy.run_path(<bu dosya>, run_name="__main__")  ·  headless: blender -b -P prop_skystrikes.py -- <out_dir>"""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Dev\DiceBastion\Tools\ArtPipeline"
sys.path.insert(0, HERE)
import bpy
from mathutils import Matrix, Vector
from blender_common import Builder, export_fbx, tri_count, P

ROOT = r"C:\Dev\DiceBastion"
OUT_DIR = os.path.join(ROOT, r"Assets\_Project\Models\Sky")
SHADOW_PNG = os.path.join(ROOT, r"Assets\_Project\VFX\Textures\T_Fx_ShipShadow.png")
GLOW_MAT = "M_Sky_Glow"


def join(name, body, glow):
    """Gövde + parlayan kısım tek nesne (malzeme 0 M_Palette, 1 M_Sky_Glow)."""
    a = body.to_object()
    b = glow.to_object(material=GLOW_MAT)
    bpy.ops.object.select_all(action='DESELECT')
    a.select_set(True)
    b.select_set(True)
    bpy.context.view_layer.objects.active = a
    bpy.ops.object.join()
    a.name = name
    a.data.name = name
    return a


def set_origin(ob, unity_point):
    """Nesnenin pivotunu Unity koordinatlarındaki noktaya taşır (geometri yerinde kalır)."""
    pb = P(*unity_point)
    ob.data.transform(Matrix.Translation(-pb))
    ob.location = pb


def remove(name):
    old = bpy.data.objects.get(name)
    if old:
        for c in list(old.children):
            bpy.data.objects.remove(c, do_unlink=True)
        bpy.data.objects.remove(old, do_unlink=True)


def pod():
    b, g = Builder("SkyPod_b"), Builder("SkyPod_g")
    b.cyl((0, 0.02, 0), 0.30, 0.62, "Gunmetal", 4, segments=8)                     # iç gövde (kapakların altında koyu)
    b.cyl((0, -0.44, 0), 0.10, 0.30, "Hull", 7, segments=8, radius_top=0.32)        # burun (aşağı), açık gri
    b.cyl((0, -0.30, 0), 0.335, 0.08, "Amber", 11, segments=8)                     # kehribar bant (Çekirdekteki sarı)
    b.cyl((0, 0.40, 0), 0.33, 0.10, "Hull", 9, segments=8)                         # üst bilezik
    b.cyl((0, 0.50, 0), 0.28, 0.10, "Gunmetal", 5, segments=8, radius_top=0.18)    # itici gövdesi
    b.cyl((0, 0.30, 0), 0.05, 0.44, "Gunmetal", 3, segments=6)                      # taret namlusu (kapaklar açılınca)
    b.box((0, 0.18, 0), (0.22, 0.14, 0.22), "Hull", 6, bevel=0.02)                  # taret başı
    for k in range(3):                                                              # üstte kanatçıklar
        a = k * 120.0 + 60.0
        x, z = 0.36 * math.cos(math.radians(a)), 0.36 * math.sin(math.radians(a))
        b.box((x, 0.47, z), (0.16, 0.22, 0.05), "Amber", 10, bevel=0.01, rot_y_deg=-a)
    g.cyl((0, 0.02, 0), 0.22, 0.42, "AmberGlow", 12, segments=8)                    # iç çekirdek (kapaklar açılınca parlar)
    g.cyl((0, 0.57, 0), 0.17, 0.06, "AmberGlow", 13, segments=8)                    # itici alevi
    g.cyl((0, -0.61, 0), 0.07, 0.05, "AmberGlow", 13, segments=6)                   # burun ışığı
    g.cyl((0, 0.40, 0), 0.338, 0.035, "AmberGlow", 12, segments=8)                  # bilezikteki şerit
    root = join("SkyPod", b, g)
    petals = []
    for k in range(3):                                                              # kapaklar: menteşe altta (y -0.24)
        a = k * 120.0
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        pb, pg = Builder("Petal%d_b" % k), Builder("Petal%d_g" % k)
        r = 0.335
        pb.box((r * ca, 0.08, r * sa), (0.05, 0.56, 0.34), "Hull", 10, bevel=0.012, rot_y_deg=-a)        # kapak (açık gri)
        pb.box(((r + 0.03) * ca, 0.08, (r + 0.03) * sa), (0.02, 0.5, 0.08), "Amber", 11, bevel=0, rot_y_deg=-a)  # kehribar şerit
        pg.box(((r - 0.03) * ca, 0.08, (r - 0.03) * sa), (0.02, 0.44, 0.22), "AmberGlow", 12, bevel=0, rot_y_deg=-a)  # iç yüz
        ob = join("Petal%d" % k, pb, pg)
        set_origin(ob, (r * ca, -0.2, r * sa))                                       # menteşe
        ob.parent = root
        petals.append(ob)
    return root, petals


def bomb():
    b, g = Builder("SkyBomb_b"), Builder("SkyBomb_g")
    rings = 7
    for i in range(rings):                                                          # küre (enlem halkaları)
        y0 = -0.3 + 0.6 * i / rings
        y1 = -0.3 + 0.6 * (i + 1) / rings
        r0 = math.sqrt(max(0.0, 0.09 - y0 * y0))
        r1 = math.sqrt(max(0.0, 0.09 - y1 * y1))
        b.cyl((0, (y0 + y1) / 2, 0), max(r0, 0.02), y1 - y0, "Gunmetal", 3, segments=12, radius_top=max(r1, 0.02))
    for k in range(12):                                                             # tehlike bandı (sarı / siyah)
        a = k * 30.0 + 15.0
        x, z = 0.305 * math.cos(math.radians(a)), 0.305 * math.sin(math.radians(a))
        b.box((x, 0.0, z), (0.035, 0.1, 0.16), "Gold", 12 if k % 2 == 0 else 1, bevel=0, rot_y_deg=-a)
    b.cyl((0, 0.31, 0), 0.11, 0.06, "Gold", 12, segments=8)                         # kapak
    b.cyl((0, 0.42, 0), 0.05, 0.18, "Hull", 6, segments=6)                          # kuyruk
    for k in range(4):                                                              # kuyruk kanatları
        a = k * 90.0
        x, z = 0.13 * math.cos(math.radians(a)), 0.13 * math.sin(math.radians(a))
        b.box((x, 0.47, z), (0.22, 0.22, 0.03), "Hull", 9, bevel=0.01, rot_y_deg=-a)
    b.cyl((0, 0.56, 0), 0.18, 0.035, "Amber", 11, segments=8)                       # kanat halkası
    g.cyl((0, 0.36, 0), 0.05, 0.06, "AmberGlow", 13, segments=6)                    # fitil ışığı
    g.cyl((0, -0.13, 0), 0.285, 0.04, "AmberGlow", 12, segments=12)                 # alt şerit
    g.cyl((0, 0.13, 0), 0.285, 0.04, "AmberGlow", 12, segments=12)                  # üst şerit
    return join("SkyBomb", b, g)


def shard():
    b, g = Builder("SkyShard_b"), Builder("SkyShard_g")
    b.cyl((0, -0.12, 0), 0.02, 0.5, "Steel", 11, segments=6, radius_top=0.17)      # alt sivri
    b.cyl((0, 0.26, 0), 0.17, 0.28, "Steel", 10, segments=6, radius_top=0.04)       # üst sivri
    for k in range(5):
        a = k * 72.0
        tilt = 28.0
        x, z = 0.14 * math.cos(math.radians(a)), 0.14 * math.sin(math.radians(a))
        rx = tilt * math.sin(math.radians(a))
        rz = -tilt * math.cos(math.radians(a))
        b.cyl((x, 0.1, z), 0.09, 0.42, "Teal", 9 + (k % 3), segments=6, radius_top=0.0, rot_x_deg=rx, rot_z_deg=rz)
    g.cyl((0, 0.08, 0), 0.11, 0.38, "SignalGlow", 13, segments=6, radius_top=0.07)  # parlayan çekirdek
    return join("SkyShard", b, g)


def dart():
    b, g = Builder("SkyDart_b"), Builder("SkyDart_g")
    b.cyl((0, 0.05, 0), 0.1, 0.9, "Hull", 9, segments=8)                           # çubuk (açık gri)
    b.cyl((0, -0.53, 0), 0.0, 0.26, "Hull", 12, segments=8, radius_top=0.1)        # uç
    b.cyl((0, 0.42, 0), 0.12, 0.1, "Gunmetal", 4, segments=8)                       # kuyruk bileziği
    for k in range(4):
        a = k * 90.0 + 45.0
        x, z = 0.15 * math.cos(math.radians(a)), 0.15 * math.sin(math.radians(a))
        b.box((x, 0.38, z), (0.2, 0.3, 0.03), "Amber", 11, bevel=0.01, rot_y_deg=-a)
    for y in (-0.24, -0.02, 0.2):
        g.cyl((0, y, 0), 0.106, 0.06, "AmberGlow", 12, segments=8)                 # halkalar (kalın)
    g.cyl((0, 0.53, 0), 0.09, 0.06, "AmberGlow", 13, segments=8)                   # itici
    return join("SkyDart", b, g)


def mothership():
    """Ana gemi (yalnız gölge dokusu): burun +z, kama gövde, iki kanat, motor kapsülleri, sırt kulesi. ~16 m boy."""
    b = Builder("Mothership")
    b.box((0, 0, 0), (3.2, 0.8, 9.0), "Hull", 8, bevel=0.1)                          # ana gövde
    b.box((0, 0, 5.6), (2.0, 0.6, 2.4), "Hull", 8, bevel=0.1, rot_y_deg=0)           # burun bölümü
    b.box((0, 0, 7.4), (1.0, 0.4, 1.6), "Hull", 8, bevel=0.05)                       # burun ucu
    for s in (-1, 1):
        b.box((s * 3.6, 0, -1.2), (4.4, 0.3, 3.4), "Hull", 8, bevel=0.05, rot_y_deg=s * -18)   # kanatlar (geriye açılı)
        b.box((s * 6.0, 0, -2.6), (1.0, 0.5, 3.0), "Hull", 8, bevel=0.05)           # kanat ucu kapsülleri
        b.box((s * 1.4, 0, -5.4), (1.0, 0.6, 2.4), "Hull", 8, bevel=0.05)           # motorlar
        b.box((s * 1.0, 0, 2.6), (0.6, 0.4, 2.6), "Hull", 8, bevel=0.05, rot_y_deg=s * 8)  # yan sırtlar
    b.box((0, 0.5, -1.0), (1.2, 0.6, 2.2), "Hull", 8, bevel=0.05)                    # kule
    return b.to_object()


def render_shadow(path=SHADOW_PNG, size=512):
    """Ana geminin üstten siluetini çizer: beyaz zeminde değil saydam zeminde beyaz (Unity'de koyu boyanır), sert kenar."""
    remove("Mothership")
    ship = mothership()
    scene = bpy.context.scene
    old = (scene.render.engine, scene.render.resolution_x, scene.render.resolution_y, scene.render.film_transparent,
           scene.camera, scene.render.filepath, scene.render.image_settings.color_mode)
    cam_data = bpy.data.cameras.new("ShadowCam")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = 17.0
    cam = bpy.data.objects.new("ShadowCam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (0, 0, 20)          # Blender üstü (Unity y yukarı = Blender z)
    cam.rotation_euler = (0, 0, math.pi)   # dokunun üstü (v 1) = burun (Unity +z): gölge burnu önde geçer
    hidden = []
    for o in scene.objects:
        if o not in (ship, cam) and not o.hide_render:
            o.hide_render = True
            hidden.append(o)
    try:
        scene.render.engine = 'BLENDER_WORKBENCH'
        scene.display.shading.light = 'FLAT'
        scene.display.shading.color_type = 'SINGLE'
        scene.display.shading.single_color = (1, 1, 1)
        scene.view_settings.view_transform = 'Standard'
        scene.render.resolution_x = size
        scene.render.resolution_y = size
        scene.render.film_transparent = True
        scene.render.image_settings.color_mode = 'RGBA'
        scene.camera = cam
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
    finally:
        (scene.render.engine, scene.render.resolution_x, scene.render.resolution_y, scene.render.film_transparent,
         scene.camera, scene.render.filepath, scene.render.image_settings.color_mode) = old
        for o in hidden:
            o.hide_render = False
        bpy.data.objects.remove(cam, do_unlink=True)
        bpy.data.cameras.remove(cam_data)
    return ship


BUILDERS = {"SkyPod": pod, "SkyBomb": bomb, "SkyShard": shard, "SkyDart": dart}


def run(out_dir=OUT_DIR, export=True, shadow=True):
    os.makedirs(out_dir, exist_ok=True)
    made = []
    for name, fn in BUILDERS.items():
        remove(name)
        res = fn()
        objs = [res[0]] + res[1] if isinstance(res, tuple) else [res]
        made.append(objs[0])
        if export:
            path = os.path.join(out_dir, name + ".fbx")
            export_fbx(path, objs)
            print("%s tris=%d -> %s" % (name, tri_count(objs), path))
    if shadow:
        render_shadow()
        print("shadow -> " + SHADOW_PNG)
    return made


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else OUT_DIR
    run(out)
