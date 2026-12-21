"""
29 · Haritadaki gezegen görselleri (stil B: pürüzsüz küre, çizgi-film gölgesi).

Ana ekranın yıldız haritasındaki (Planets sekmesi) beş gezegenin görselini Blender'da üretir.
21'deki geçici PIL görsellerinin (ui_sprites.py planet()) yerine geçer.

Çalıştırma (Blender 5.2 LTS, EEVEE):
    blender --background --python Tools/ArtPipeline/ui_planets.py [-- <çıktı klasörü>]
ya da açık Blender'da (DİKKAT: açık sahneyi temizler):
    p = r"C:\\Dev\\DiceSiege\\Tools\\ArtPipeline\\ui_planets.py"; exec(open(p).read(), {"__file__": p, "__name__": "__main__"})

Çıktı (varsayılan): Temp/Preview/Planets29/T_Planet_<Ad>.png, 420 x 420, RGBA, şeffaf arka plan.
Oyuna: aynı adlarla Assets/_Project/UI/Planets/ (Menu.uss .planet--<id> sınıfları; kod değişmez).

Çerçeve ve ışık eski görsellerle aynı: ortografik kamera (ortho 2.15 → R=1 gezegen karenin ~%93'ü),
ışık sol üst önden. Gölge Shader to RGB ile 3 basamak (0.2 / 0.55 / 1.0); ışıyan kısımlar (lav, damar,
karakol ışıkları) ışıktan bağımsız eklenir. Görünüm dönüşümü Standard (renkler palet tonlarında kalsın).
"""
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, Matrix, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(ROOT, "Temp", "Preview", "Planets29")
if "--" in sys.argv and len(sys.argv) > sys.argv.index("--") + 1:
    OUT = sys.argv[sys.argv.index("--") + 1]

SIZE = 420
ORTHO = 2.15
LIGHT_FROM = Vector((-0.75, -0.9, 0.8)).normalized()   # sol üst ön

# 34 (cila, 29'un açığı): haritada gezegenler 96–205 px; 130 px'lik Crystal Rock'ta kristaller seçilmiyordu, parlamalar
# ince ve sönüktü. Parlama (atmosfer kabuğu) güçleri ve Crystal Rock'un kristalleri buradan. Çalıştıran kod globals ile
# değiştirebilir (deneme). 29'un değerleri: HALO Frost 0.45 / Volcanic 0.6 / Crystal 0.35; CRYSTAL R 0.82, length 1.0,
# thick 0.19, color (90, 215, 210), glow (20, 70, 72), slate (50, 56, 72) / (66, 74, 92) / (84, 94, 114).
# Üç denemeden (Temp/Preview/Planets34/v1–v3) v3: gövde biraz küçük, kristaller uzun ve kalın, açık turkuaz.
HALO = globals().get("HALO", {"FrostMoon": 0.75, "VolcanicWorld": 0.7, "CrystalRock": 0.8})
CRYSTAL = globals().get("CRYSTAL", dict(R=0.74, length=1.3, thick=0.30, color=(140, 245, 236), glow=(40, 110, 112),
                                        slate=((58, 66, 86), (76, 86, 108), (96, 108, 130))))


# ---------------------------------------------------------------- yardımcılar

def s2l(c, a=1.0):
    """sRGB 0-255 → doğrusal RGBA."""
    def f(x):
        x = x / 255.0
        return x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4
    return (f(c[0]), f(c[1]), f(c[2]), a)


def grey(v):
    return (v, v, v, 1.0)


def coll(name):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
    return c


def ramp(nt, stops, interp='CONSTANT'):
    r = nt.nodes.new('ShaderNodeValToRGB')
    cr = r.color_ramp
    cr.interpolation = interp
    while len(cr.elements) > 1:
        cr.elements.remove(cr.elements[-1])
    cr.elements[0].position = stops[0][0]
    cr.elements[0].color = stops[0][1]
    for p, c in stops[1:]:
        cr.elements.new(p).color = c
    return r


def math_n(nt, op, a=None, b=None, c=None):
    m = nt.nodes.new('ShaderNodeMath')
    m.operation = op
    for i, v in enumerate((a, b, c)):
        if v is not None:
            m.inputs[i].default_value = v
    return m


def mix(nt, blend='MIX'):
    m = nt.nodes.new('ShaderNodeMix')
    m.data_type = 'RGBA'
    m.blend_type = blend
    return m


def vmath(nt, op, b=None):
    v = nt.nodes.new('ShaderNodeVectorMath')
    v.operation = op
    if b is not None:
        if op == 'SCALE':
            v.inputs['Scale'].default_value = b
        else:
            v.inputs[1].default_value = b
    return v


def noise(nt, vec, scale, detail, rough=0.5):
    n = nt.nodes.new('ShaderNodeTexNoise')
    n.inputs['Scale'].default_value = scale
    n.inputs['Detail'].default_value = detail
    n.inputs['Roughness'].default_value = rough
    nt.links.new(vec, n.inputs['Vector'])
    return n


def voronoi(nt, vec, feature, scale, randomness=1.0):
    v = nt.nodes.new('ShaderNodeTexVoronoi')
    v.feature = feature
    v.inputs['Scale'].default_value = scale
    v.inputs['Randomness'].default_value = randomness
    nt.links.new(vec, v.inputs['Vector'])
    return v


def warped(nt, obj, scale, amount, detail):
    """Gürültüyle bükülmüş nesne koordinatı (çatlak / damar ağları düz çizgi olmasın)."""
    L = nt.links
    wn = noise(nt, obj, scale, detail)
    sc = vmath(nt, 'SCALE', amount)
    L.new(wn.outputs['Color'], sc.inputs[0])
    va = vmath(nt, 'ADD')
    L.new(obj, va.inputs[0])
    L.new(sc.outputs[0], va.inputs[1])
    return va.outputs[0]


def toon(name, rim_color, rim_amt, levels=(0.2, 0.55, 1.0), cuts=(0.05, 0.55)):
    """Çizgi-film gölgesi: Diffuse → Shader to RGB → 3 basamak × albedo, + kenar ışığı (screen), + ışıma (add).
    Döner: (malzeme, ağaç, albedo girişi, ışıma girişi, nesne koordinatı)."""
    m = bpy.data.materials.new(name)
    nt = m.node_tree
    nt.nodes.clear()
    L = nt.links
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    dif = nt.nodes.new('ShaderNodeBsdfDiffuse')
    dif.inputs['Color'].default_value = (1, 1, 1, 1)
    s2r = nt.nodes.new('ShaderNodeShaderToRGB')
    L.new(dif.outputs[0], s2r.inputs[0])
    tr = ramp(nt, [(0.0, grey(levels[0])), (cuts[0], grey(levels[1])), (cuts[1], grey(levels[2]))])
    L.new(s2r.outputs['Color'], tr.inputs['Fac'])
    shade = mix(nt, 'MULTIPLY')
    shade.inputs['Factor'].default_value = 1.0
    L.new(tr.outputs['Color'], shade.inputs['B'])
    lw = nt.nodes.new('ShaderNodeLayerWeight')
    lw.inputs['Blend'].default_value = 0.5
    rr = ramp(nt, [(0.0, grey(0.0)), (0.62, grey(0.5)), (0.8, grey(1.0))], 'LINEAR')
    L.new(lw.outputs['Facing'], rr.inputs['Fac'])
    rimf = math_n(nt, 'MULTIPLY', None, rim_amt)
    L.new(rr.outputs['Color'], rimf.inputs[0])
    rim = mix(nt, 'SCREEN')
    rim.inputs['B'].default_value = rim_color
    L.new(rimf.outputs[0], rim.inputs['Factor'])
    L.new(shade.outputs['Result'], rim.inputs['A'])
    add = mix(nt, 'ADD')
    add.inputs['Factor'].default_value = 1.0
    add.inputs['B'].default_value = (0, 0, 0, 1)
    L.new(rim.outputs['Result'], add.inputs['A'])
    em = nt.nodes.new('ShaderNodeEmission')
    L.new(add.outputs['Result'], em.inputs['Color'])
    L.new(em.outputs[0], out.inputs[0])
    tc = nt.nodes.new('ShaderNodeTexCoord')
    return m, nt, shade.inputs['A'], add.inputs['B'], tc.outputs['Object']


def sphere(name, collection, radius=1.0):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=96, v_segments=48, radius=radius)
    for f in bm.faces:
        f.smooth = True
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    coll(collection).objects.link(ob)
    return ob


def halo(name, collection, color, planet_r=1.0, strength=0.5, inner=0.5):
    """Atmosfer parlaması: gezegenden %6.5 büyük kabuk; kenarda en parlak, dışa ve içe söner; ışık tarafı güçlü."""
    R = planet_r * 1.065
    ob = sphere(name, collection, R)
    ob.visible_shadow = False
    m = bpy.data.materials.new("M_" + name)
    m.surface_render_method = 'BLENDED'
    nt = m.node_tree
    nt.nodes.clear()
    L = nt.links
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    lw = nt.nodes.new('ShaderNodeLayerWeight')
    lw.inputs['Blend'].default_value = 0.5
    inv = math_n(nt, 'SUBTRACT', 1.0)
    L.new(lw.outputs['Facing'], inv.inputs[1])
    edge = (1 - (planet_r / R) ** 2) ** 0.5          # gezegen kenarının kabuktaki "yüzleşme" değeri
    a = ramp(nt, [(0.0, grey(0.0)), (edge, grey(1.0)), (inner, grey(0.0))], 'EASE')
    L.new(inv.outputs[0], a.inputs['Fac'])
    geo = nt.nodes.new('ShaderNodeNewGeometry')
    dot = vmath(nt, 'DOT_PRODUCT', LIGHT_FROM)
    L.new(geo.outputs['Normal'], dot.inputs[0])
    mr = nt.nodes.new('ShaderNodeMapRange')
    mr.inputs['From Min'].default_value = -0.4
    mr.inputs['From Max'].default_value = 0.8
    mr.inputs['To Min'].default_value = 0.25
    mr.inputs['To Max'].default_value = 1.0
    L.new(dot.outputs['Value'], mr.inputs['Value'])
    al = math_n(nt, 'MULTIPLY')
    L.new(a.outputs['Color'], al.inputs[0])
    L.new(mr.outputs['Result'], al.inputs[1])
    al2 = math_n(nt, 'MULTIPLY', None, strength)
    L.new(al.outputs[0], al2.inputs[0])
    em = nt.nodes.new('ShaderNodeEmission')
    em.inputs['Color'].default_value = color
    tr = nt.nodes.new('ShaderNodeBsdfTransparent')
    ms = nt.nodes.new('ShaderNodeMixShader')
    L.new(al2.outputs[0], ms.inputs[0])
    L.new(tr.outputs[0], ms.inputs[1])
    L.new(em.outputs[0], ms.inputs[2])
    L.new(ms.outputs[0], out.inputs[0])
    ob.data.materials.append(m)
    return ob


# ---------------------------------------------------------------- sahne

def setup_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for blocks in (bpy.data.meshes, bpy.data.materials, bpy.data.lights, bpy.data.cameras):
        for b in list(blocks):
            blocks.remove(b)
    sc = bpy.context.scene
    r = sc.render
    r.engine = 'BLENDER_EEVEE'
    r.resolution_x = r.resolution_y = SIZE
    r.resolution_percentage = 100
    r.film_transparent = True
    r.image_settings.file_format = 'PNG'
    r.image_settings.color_mode = 'RGBA'
    sc.view_settings.view_transform = 'Standard'
    sc.view_settings.look = 'None'
    sc.view_settings.exposure = 0
    sc.view_settings.gamma = 1
    cd = bpy.data.cameras.new("PlanetCam")
    cd.type = 'ORTHO'
    cd.ortho_scale = ORTHO
    cam = bpy.data.objects.new("PlanetCam", cd)
    sc.collection.objects.link(cam)
    cam.location = (0, -10, 0)
    cam.rotation_euler = (math.radians(90), 0, 0)
    sc.camera = cam
    ld = bpy.data.lights.new("Key", 'SUN')
    ld.energy = 4.0
    ld.angle = math.radians(2)
    key = bpy.data.objects.new("Key", ld)
    sc.collection.objects.link(key)
    key.rotation_euler = (-LIGHT_FROM).to_track_quat('-Z', 'Y').to_euler()
    w = sc.world or bpy.data.worlds.new("World")
    sc.world = w
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (0.02, 0.025, 0.045, 1)
    bg.inputs[1].default_value = 1.0


# ---------------------------------------------------------------- gezegenler

def home_moon():
    """Gri regolit, iki tonlu denizler, kraterler (koyu taban, sol üstte gölge hilali, sağ altta aydınlık kenar),
    karakolun amber ışıkları."""
    C = "HomeMoon"
    ob = sphere("P_HomeMoon", C)
    m, nt, alb, add, obj = toon("M_P_HomeMoon", s2l((150, 170, 210)), 0.10)
    L = nt.links
    nz = noise(nt, obj, 1.4, 2.0)
    mr = ramp(nt, [(0.0, s2l((100, 100, 104))), (0.5, s2l((132, 131, 129)))])
    L.new(nz.outputs['Fac'], mr.inputs['Fac'])
    cur = mr.outputs['Color']

    def q(scale, rmin, rspan, offset):
        vin = obj
        if offset is not None:
            va = vmath(nt, 'ADD', offset)
            L.new(obj, va.inputs[0])
            vin = va.outputs[0]
        vo = voronoi(nt, vin, 'F1', scale, 0.85)
        sep = nt.nodes.new('ShaderNodeSeparateColor')
        L.new(vo.outputs['Color'], sep.inputs[0])
        rad = math_n(nt, 'MULTIPLY_ADD', None, rspan, rmin)
        L.new(sep.outputs[0], rad.inputs[0])
        qq = math_n(nt, 'DIVIDE')
        L.new(vo.outputs['Distance'], qq.inputs[0])
        L.new(rad.outputs[0], qq.inputs[1])
        return qq.outputs[0], sep.outputs[1]

    def craters(cur, scale, rmin, rspan, keep, sh):
        qa, g = q(scale, rmin, rspan, None)
        qb, _ = q(scale, rmin, rspan, (-sh, 0.0, sh))       # ışığa doğru kaymış ikinci örnek
        pres = math_n(nt, 'GREATER_THAN', None, keep)
        L.new(g, pres.inputs[0])
        inside = math_n(nt, 'LESS_THAN', None, 1.0)
        L.new(qa, inside.inputs[0])
        inside2 = math_n(nt, 'LESS_THAN', None, 1.0)
        L.new(qb, inside2.inputs[0])
        rim = math_n(nt, 'LESS_THAN', None, 1.22)
        L.new(qa, rim.inputs[0])
        lit = math_n(nt, 'SUBTRACT')
        L.new(rim.outputs[0], lit.inputs[0])
        L.new(inside.outputs[0], lit.inputs[1])
        litR = math_n(nt, 'MULTIPLY')
        L.new(lit.outputs[0], litR.inputs[0])
        L.new(inside2.outputs[0], litR.inputs[1])
        shadow = math_n(nt, 'SUBTRACT')
        L.new(inside.outputs[0], shadow.inputs[0])
        L.new(inside2.outputs[0], shadow.inputs[1])
        sh0 = math_n(nt, 'MAXIMUM', None, 0.0)
        L.new(shadow.outputs[0], sh0.inputs[0])
        out = cur
        for fac, col in ((inside, (88, 88, 94)), (sh0, (58, 58, 66)), (litR, (172, 170, 166))):
            f = math_n(nt, 'MULTIPLY')
            L.new(fac.outputs[0], f.inputs[0])
            L.new(pres.outputs[0], f.inputs[1])
            mx = mix(nt)
            L.new(f.outputs[0], mx.inputs['Factor'])
            L.new(out, mx.inputs['A'])
            mx.inputs['B'].default_value = s2l(col)
            out = mx.outputs['Result']
        return out

    cur = craters(cur, 2.6, 0.13, 0.20, 0.35, 0.045)
    cur = craters(cur, 6.0, 0.09, 0.15, 0.55, 0.022)
    L.new(cur, alb)
    # karakol ışıkları (sol, ışıklı tarafta)
    lights = [(-0.5286, -0.8357, -0.1490), (-0.4763, -0.8687, -0.1356), (-0.5028, -0.8410, -0.1998),
              (-0.4417, -0.8771, -0.1889), (-0.5531, -0.8053, -0.2134)]
    acc = None
    for p in lights:
        d = vmath(nt, 'DISTANCE', p)
        L.new(obj, d.inputs[0])
        if acc is None:
            acc = d.outputs['Value']
        else:
            mn = math_n(nt, 'MINIMUM')
            L.new(acc, mn.inputs[0])
            L.new(d.outputs['Value'], mn.inputs[1])
            acc = mn.outputs[0]
    lr = ramp(nt, [(0.0, s2l((255, 214, 120))), (0.016, s2l((255, 170, 50))), (0.03, s2l((90, 50, 10))),
                   (0.055, (0, 0, 0, 1))], 'LINEAR')
    L.new(acc, lr.inputs['Fac'])
    L.new(lr.outputs['Color'], add)
    ob.data.materials.append(m)
    return C


def frost_moon():
    """Kar + koyu kaya alanları (kuzey daha karlı), dalgalı kenarlı kutup başlığı, karda buz mavisi yarıklar
    (hafif ışıyan), soğuk atmosfer parlaması."""
    C = "FrostMoon"
    ob = sphere("P_FrostMoon", C)
    m, nt, alb, add, obj = toon("M_P_FrostMoon", s2l((150, 215, 240)), 0.12)
    L = nt.links
    nz = noise(nt, obj, 1.7, 4.0, 0.55)
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    L.new(obj, sep.inputs[0])
    zb = math_n(nt, 'MULTIPLY_ADD', None, 0.12)
    L.new(sep.outputs['Z'], zb.inputs[0])
    L.new(nz.outputs['Fac'], zb.inputs[2])
    terr = ramp(nt, [(0.0, s2l((46, 54, 70))), (0.36, s2l((66, 76, 96))), (0.42, s2l((176, 200, 220))),
                     (0.58, s2l((214, 230, 240)))])
    L.new(zb.outputs[0], terr.inputs['Fac'])
    w = math_n(nt, 'MULTIPLY_ADD', None, 0.35, -0.17)
    L.new(nz.outputs['Fac'], w.inputs[0])
    zc = math_n(nt, 'ADD')
    L.new(sep.outputs['Z'], zc.inputs[0])
    L.new(w.outputs[0], zc.inputs[1])
    cap = ramp(nt, [(0.0, grey(0.0)), (0.70, grey(0.0)), (0.74, grey(1.0))], 'LINEAR')
    L.new(zc.outputs[0], cap.inputs['Fac'])
    capm = mix(nt)
    L.new(cap.outputs['Color'], capm.inputs['Factor'])
    L.new(terr.outputs['Color'], capm.inputs['A'])
    capm.inputs['B'].default_value = s2l((240, 247, 252))
    vo = voronoi(nt, warped(nt, obj, 3.0, 0.25, 2.0), 'DISTANCE_TO_EDGE', 1.6)
    crk = ramp(nt, [(0.0, grey(1.0)), (0.008, grey(1.0)), (0.017, grey(0.0))], 'LINEAR')
    L.new(vo.outputs['Distance'], crk.inputs['Fac'])
    snowy = ramp(nt, [(0.0, grey(0.0)), (0.40, grey(0.0)), (0.44, grey(1.0))], 'LINEAR')
    L.new(zb.outputs[0], snowy.inputs['Fac'])
    cf = math_n(nt, 'MULTIPLY')
    L.new(crk.outputs['Color'], cf.inputs[0])
    L.new(snowy.outputs['Color'], cf.inputs[1])
    icem = mix(nt)
    L.new(cf.outputs[0], icem.inputs['Factor'])
    L.new(capm.outputs['Result'], icem.inputs['A'])
    icem.inputs['B'].default_value = s2l((80, 170, 215))
    L.new(icem.outputs['Result'], alb)
    gl = math_n(nt, 'MULTIPLY', None, 0.25)
    L.new(cf.outputs[0], gl.inputs[0])
    cc = nt.nodes.new('ShaderNodeCombineColor')
    for k in range(3):
        L.new(gl.outputs[0], cc.inputs[k])
    glc = mix(nt, 'MULTIPLY')
    glc.inputs['Factor'].default_value = 1.0
    glc.inputs['B'].default_value = s2l((120, 210, 245))
    L.new(cc.outputs[0], glc.inputs['A'])
    L.new(glc.outputs['Result'], add)
    ob.data.materials.append(m)
    halo("H_FrostMoon", C, s2l((140, 210, 245)), strength=HALO["FrostMoon"])
    return C


def volcanic_world():
    """Bazalt + kül, ince sürekli lav çatlakları (ışıktan bağımsız ışır), çatlak çevresi kor kırmızısı,
    sıcak parlama."""
    C = "VolcanicWorld"
    ob = sphere("P_VolcanicWorld", C)
    m, nt, alb, add, obj = toon("M_P_VolcanicWorld", s2l((255, 120, 50)), 0.10, levels=(0.22, 0.55, 1.0))
    L = nt.links
    nz = noise(nt, obj, 2.0, 3.0)
    br = ramp(nt, [(0.0, s2l((44, 37, 38))), (0.48, s2l((62, 52, 50))), (0.6, s2l((78, 66, 60)))])
    L.new(nz.outputs['Fac'], br.inputs['Fac'])
    vo = voronoi(nt, warped(nt, obj, 2.5, 0.35, 1.0), 'DISTANCE_TO_EDGE', 1.25)
    crk = ramp(nt, [(0.0, grey(1.0)), (0.018, grey(1.0)), (0.034, grey(0.0))], 'LINEAR')
    L.new(vo.outputs['Distance'], crk.inputs['Fac'])
    glow = ramp(nt, [(0.0, grey(1.0)), (0.06, grey(0.0))], 'LINEAR')
    L.new(vo.outputs['Distance'], glow.inputs['Fac'])
    em_alb = mix(nt)
    L.new(glow.outputs['Color'], em_alb.inputs['Factor'])
    L.new(br.outputs['Color'], em_alb.inputs['A'])
    em_alb.inputs['B'].default_value = s2l((120, 40, 22))
    L.new(em_alb.outputs['Result'], alb)
    lv = mix(nt, 'MULTIPLY')
    lv.inputs['Factor'].default_value = 1.0
    L.new(crk.outputs['Color'], lv.inputs['A'])
    lv.inputs['B'].default_value = s2l((255, 128, 24))
    L.new(lv.outputs['Result'], add)
    ob.data.materials.append(m)
    halo("H_VolcanicWorld", C, s2l((255, 110, 40)), strength=HALO["VolcanicWorld"])
    return C


def crystal_prism(bm, base, d, length, rad, twist):
    """Altıgen prizma + sivri uç; tabanı yüzeyin içine gömülü."""
    d = d.normalized()
    rot = d.to_track_quat('Z', 'Y').to_matrix().to_4x4() @ Matrix.Rotation(twist, 4, 'Z')
    angs = [i * math.pi / 3 for i in range(6)]
    ring0 = [Vector((rad * math.cos(a), rad * math.sin(a), -0.12)) for a in angs]
    ring1 = [Vector((rad * math.cos(a), rad * math.sin(a), length * 0.74)) for a in angs]
    T = Matrix.Translation(base) @ rot
    v0 = [bm.verts.new(T @ p) for p in ring0]
    v1 = [bm.verts.new(T @ p) for p in ring1]
    va = bm.verts.new(T @ Vector((0, 0, length)))
    for i in range(6):
        j = (i + 1) % 6
        bm.faces.new((v0[i], v0[j], v1[j], v1[i]))
        bm.faces.new((v1[i], v1[j], va))
    bm.faces.new(list(reversed(v0)))


def crystal_rock():
    """Arduvaz gövde (küçük: kristallere yer), kesik kesik turkuaz damarlar (hafif ışır), siluetten taşan
    turkuaz kristal kümeleri (düz yüzlü), soluk turkuaz parlama."""
    C = "CrystalRock"
    R = CRYSTAL["R"]
    ob = sphere("P_CrystalRock", C, R)
    m, nt, alb, add, obj = toon("M_P_CrystalRock", s2l((110, 220, 215)), 0.12)
    L = nt.links
    nz = noise(nt, obj, 2.2, 3.0)
    sl = ramp(nt, [(0.0, s2l(CRYSTAL["slate"][0])), (0.45, s2l(CRYSTAL["slate"][1])), (0.6, s2l(CRYSTAL["slate"][2]))])
    L.new(nz.outputs['Fac'], sl.inputs['Fac'])
    vo = voronoi(nt, warped(nt, obj, 2.0, 0.45, 2.0), 'DISTANCE_TO_EDGE', 1.5)
    vein = ramp(nt, [(0.0, grey(1.0)), (0.009, grey(1.0)), (0.018, grey(0.0))], 'LINEAR')
    L.new(vo.outputs['Distance'], vein.inputs['Fac'])
    mk = noise(nt, obj, 2.2, 1.0)
    mr = ramp(nt, [(0.0, grey(0.0)), (0.5, grey(0.0)), (0.56, grey(1.0))], 'LINEAR')
    L.new(mk.outputs['Fac'], mr.inputs['Fac'])
    vf = math_n(nt, 'MULTIPLY')
    L.new(vein.outputs['Color'], vf.inputs[0])
    L.new(mr.outputs['Color'], vf.inputs[1])
    vm = mix(nt)
    L.new(vf.outputs[0], vm.inputs['Factor'])
    L.new(sl.outputs['Color'], vm.inputs['A'])
    vm.inputs['B'].default_value = s2l((70, 215, 205))
    L.new(vm.outputs['Result'], alb)
    ve = mix(nt, 'MULTIPLY')
    ve.inputs['Factor'].default_value = 1.0
    L.new(vf.outputs[0], ve.inputs['A'])
    ve.inputs['B'].default_value = s2l((40, 150, 150))
    L.new(ve.outputs['Result'], add)
    ob.data.materials.append(m)
    # kristaller
    cm, cnt, calb, cadd, _ = toon("M_P_Crystal", s2l((200, 255, 250)), 0.2, levels=(0.35, 0.62, 1.0), cuts=(0.05, 0.5))
    calb.default_value = s2l(CRYSTAL["color"])
    cadd.default_value = s2l(CRYSTAL["glow"])
    random.seed(21)
    clusters = [((-0.55, -0.12, 0.82), 4, 0.26), ((0.97, -0.15, 0.12), 3, 0.25), ((0.25, -0.2, -0.95), 3, 0.24),
                ((-0.97, -0.1, -0.3), 2, 0.22), ((0.55, -0.45, 0.7), 2, 0.17), ((-0.25, -0.85, -0.45), 2, 0.14)]
    bm = bmesh.new()
    for d, n, L0 in clusters:
        d = Vector(d).normalized()
        t1 = d.cross(Vector((0, -1, 0)))
        t1 = t1.normalized() if t1.length > 1e-3 else Vector((1, 0, 0))
        t2 = d.cross(t1)
        for k in range(n):
            a = (k - (n - 1) / 2) * 0.55                     # görüntü düzleminde yelpaze
            off = t1 * a * 0.12 + t2 * random.uniform(-0.03, 0.03)
            base = (d + off).normalized() * R
            tilt = (d + t1 * a * 0.6).normalized()
            ln = L0 * CRYSTAL["length"] * (1.0 if abs(a) < 0.3 else random.uniform(0.6, 0.78))
            crystal_prism(bm, base, tilt, ln, ln * CRYSTAL["thick"], random.uniform(0, 1))
    cme = bpy.data.meshes.new("P_Crystals")
    bm.to_mesh(cme)
    bm.free()
    for p in cme.polygons:
        p.use_smooth = False
    cob = bpy.data.objects.new("P_Crystals", cme)
    coll(C).objects.link(cob)
    cme.materials.append(cm)
    halo("H_CrystalRock", C, s2l((90, 215, 210)), planet_r=R, strength=HALO["CrystalRock"])
    return C


def storm_giant():
    """Gaz devi: bükülmüş enlem bantları (koyu fırtına mavisi), açık halkalı fırtına gözü, çapraz halka
    (Cassini aralıklı, yarı saydam dış kenar). Gövde ve halka birlikte eğik (pivot)."""
    C = "StormGiant"
    R = 0.9
    piv = bpy.data.objects.new("P_StormPivot", None)
    coll(C).objects.link(piv)
    piv.rotation_euler = Euler((0.27925, -0.76794, 0.0), 'XYZ')   # 16° öne, 44° çapraz
    body = sphere("P_StormGiant", C, R)
    body.parent = piv
    m, nt, alb, add, obj = toon("M_P_StormGiant", s2l((120, 170, 230)), 0.12)
    L = nt.links
    dn = noise(nt, obj, 2.2, 3.0)
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    L.new(obj, sep.inputs[0])
    zz = math_n(nt, 'MULTIPLY_ADD', None, 0.18)
    L.new(dn.outputs['Fac'], zz.inputs[0])
    L.new(sep.outputs['Z'], zz.inputs[2])
    f1 = math_n(nt, 'MULTIPLY', None, 21.0)
    L.new(zz.outputs[0], f1.inputs[0])
    s1 = math_n(nt, 'SINE')
    L.new(f1.outputs[0], s1.inputs[0])
    f2 = math_n(nt, 'MULTIPLY', None, 7.7)
    L.new(zz.outputs[0], f2.inputs[0])
    s2 = math_n(nt, 'SINE')
    L.new(f2.outputs[0], s2.inputs[0])
    sm = math_n(nt, 'MULTIPLY_ADD', None, 0.35)
    L.new(s1.outputs[0], sm.inputs[0])
    L.new(s2.outputs[0], sm.inputs[2])
    to01 = math_n(nt, 'MULTIPLY_ADD', None, 0.37, 0.5)
    L.new(sm.outputs[0], to01.inputs[0])
    bands = ramp(nt, [(0.0, s2l((24, 42, 76))), (0.3, s2l((36, 64, 108))), (0.55, s2l((54, 94, 146))),
                      (0.78, s2l((96, 146, 192))), (0.92, s2l((156, 196, 226)))])
    L.new(to01.outputs[0], bands.inputs['Fac'])
    # fırtına gözü: gövdenin yerel koordinatında, ışıklı yüzde
    vs = vmath(nt, 'SUBTRACT', (-0.2300, -0.8682, 0.0584))
    L.new(obj, vs.inputs[0])
    vm = vmath(nt, 'MULTIPLY', (1.0, 1.0, 2.3))
    L.new(vs.outputs[0], vm.inputs[0])
    ln = vmath(nt, 'LENGTH')
    L.new(vm.outputs[0], ln.inputs[0])
    ew = math_n(nt, 'MULTIPLY_ADD', None, 0.05)
    L.new(dn.outputs['Fac'], ew.inputs[0])
    L.new(ln.outputs['Value'], ew.inputs[2])
    eye = ramp(nt, [(0.0, s2l((18, 30, 58))), (0.13, s2l((40, 74, 124))), (0.18, s2l((176, 210, 236))),
                    (0.235, s2l((70, 116, 168))), (0.29, (0, 0, 0, 0))])
    L.new(ew.outputs[0], eye.inputs['Fac'])
    em = mix(nt)
    L.new(eye.outputs['Alpha'], em.inputs['Factor'])
    L.new(bands.outputs['Color'], em.inputs['A'])
    L.new(eye.outputs['Color'], em.inputs['B'])
    L.new(em.outputs['Result'], alb)
    body.data.materials.append(m)
    # halka
    RI, RO = 1.22 * R * 0.97, 1.55 * R * 0.97
    me = bpy.data.meshes.new("P_StormRing")
    bm = bmesh.new()
    N = 160
    inner = [bm.verts.new((RI * math.cos(2 * math.pi * i / N), RI * math.sin(2 * math.pi * i / N), 0)) for i in range(N)]
    outer = [bm.verts.new((RO * math.cos(2 * math.pi * i / N), RO * math.sin(2 * math.pi * i / N), 0)) for i in range(N)]
    for i in range(N):
        j = (i + 1) % N
        bm.faces.new((inner[i], inner[j], outer[j], outer[i]))
    for f in bm.faces:
        f.smooth = True
    bm.to_mesh(me)
    bm.free()
    ring = bpy.data.objects.new("P_StormRing", me)
    coll(C).objects.link(ring)
    ring.parent = piv
    rm, rnt, ralb, radd, robj = toon("M_P_StormRing", (0, 0, 0, 1), 0.0, levels=(0.3, 0.6, 1.0))
    RL = rnt.links
    rl = vmath(rnt, 'LENGTH')
    RL.new(robj, rl.inputs[0])
    mr = rnt.nodes.new('ShaderNodeMapRange')
    mr.inputs['From Min'].default_value = RI
    mr.inputs['From Max'].default_value = RO
    RL.new(rl.outputs['Value'], mr.inputs['Value'])
    rc = ramp(rnt, [(0.0, s2l((120, 150, 180))), (0.18, s2l((170, 196, 218))), (0.42, s2l((96, 124, 158))),
                    (0.5, s2l((150, 180, 206))), (0.78, s2l((118, 146, 176))), (0.9, s2l((170, 196, 218)))])
    RL.new(mr.outputs['Result'], rc.inputs['Fac'])
    RL.new(rc.outputs['Color'], ralb)
    ra = ramp(rnt, [(0.0, grey(1.0)), (0.40, grey(1.0)), (0.42, grey(0.15)), (0.47, grey(0.15)), (0.49, grey(1.0)),
                    (0.86, grey(0.85)), (0.88, grey(0.4)), (1.0, grey(0.4))], 'LINEAR')
    RL.new(mr.outputs['Result'], ra.inputs['Fac'])
    out = next(n for n in rnt.nodes if n.type == 'OUTPUT_MATERIAL')
    emn = next(n for n in rnt.nodes if n.type == 'EMISSION')
    tr = rnt.nodes.new('ShaderNodeBsdfTransparent')
    ms = rnt.nodes.new('ShaderNodeMixShader')
    RL.new(ra.outputs['Color'], ms.inputs[0])
    RL.new(tr.outputs[0], ms.inputs[1])
    RL.new(emn.outputs[0], ms.inputs[2])
    RL.new(ms.outputs[0], out.inputs[0])
    rm.surface_render_method = 'BLENDED'
    me.materials.append(rm)
    return C


PLANETS = [home_moon, frost_moon, volcanic_world, crystal_rock, storm_giant]


def main():
    setup_scene()
    names = [build() for build in PLANETS]
    os.makedirs(OUT, exist_ok=True)
    sc = bpy.context.scene
    for n in names:
        for c in names:
            bpy.data.collections[c].hide_render = (c != n)
            bpy.data.collections[c].hide_viewport = (c != n)
        sc.render.filepath = os.path.join(OUT, "T_Planet_" + n + ".png")
        bpy.ops.render.render(write_still=True)
        print("[planets] " + sc.render.filepath)


if __name__ == "__main__":
    main()
