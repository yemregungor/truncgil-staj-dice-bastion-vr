"""22 (Design Session #22, K1 "A · Engine projeksiyonu"): sahadaki görsellerin dokuları ve ikonları.
Dil: sert kenarlı, düz şekiller; ikonlar 20'deki yüz ikonları gibi beyaz + koyu dış çizgi.
- T_Fx_Line: prosedürel çizgi / dolgu ağları için kenar yumuşatma şeridi (v ekseninde: 0 ve 1 kenar, ortası dolu).
  Ağlar (buff pad'i, süre halkası, el yuvası, kılavuz, efekt halkası) bu dokuyla çizilir: köşeler sert, kenar 1–2 piksel yumuşak.
- UI/Icons/Buffs/T_Buff_*: buff ikonları (K2): ×2, ×3, Echo (iki yay), Heavy (bowling topu), Sticky (çapa). Saydam zemin.
- UI/Icons/Items/T_Item_*: eşya ikonları (K3): camgöbeği (Teal 9 → 7) kesik köşeli karo + beyaz sembol.
- VFX/Textures/T_Fx_Soft|Dot|Glint|Ring|Shard|Smoke (Adım 6): parçacık dokuları sert kenarlı: basamaklı altıgen parlama,
  dolu altıgen, dört kollu sert yıldız, çift halka, uçurtma kıymık, petek hücresi (eski yumuşak lekelerin yerine).
- 34: VFX/Textures/T_Fx_Hazard: Fusion Bomb gövdesinin sarı / siyah uyarı şeridi (döşenir); T_Fx_Spiral: Vortex'in
  zemindeki sarmal kolları.
- 35: T_Fx_DashRing (Levitate: havadakinin altında dönen kesik halka), T_Fx_Crack (Eruption: yerde çatlak parlaması),
  T_Fx_Facet (Glacier: buz kristali ağının düz yüz tonları).
Pillow (+ numpy). 4x çizip küçültür. ui_sprites.py ile aynı klasörde çalışır.
Kullanım: python fx_sprites.py [Assets/_Project klasörü]"""
import math, os, sys
from PIL import Image, ImageDraw, ImageFont
import ui_sprites as U

SS = U.SS
OL = U.OUTLINE + (255,)
W = (255, 255, 255, 255)
TEAL_HI = (92, 183, 190)    # palet Teal 9
TEAL_LO = (63, 156, 168)    # Teal 7
_HERE = os.path.dirname(os.path.abspath(__file__))
FONT = next((f for f in (os.path.join(_HERE, "ChakraPetch-Bold.ttf"),
                         os.path.join(_HERE, "..", "..", "Assets", "_Project", "UI", "Fonts", "ChakraPetch-Bold.ttf"))
             if os.path.exists(f)), "ChakraPetch-Bold.ttf")


# ------------------------------------------------------------------ çizgi dokusu

def line_strip(w=4, h=64, edge=0.07):
    """v ekseninde profil: kenarlarda kısa rampa (≈ 2 piksel / 64), ortası tam beyaz. Dolgular v=0.5'i örnekler."""
    im = Image.new("RGBA", (w, h), (255, 255, 255, 0))
    px = im.load()
    for y in range(h):
        v = (y + 0.5) / h
        d = min(v, 1 - v)
        a = max(0.0, min(1.0, d / edge))
        a = a * a * (3 - 2 * a)
        for x in range(w):
            px[x, y] = (255, 255, 255, int(round(a * 255)))
    return im


# ------------------------------------------------------------------ çizim yardımcıları (64 birimlik kutu)

def P(pts, s):
    return [(x * s, y * s) for x, y in pts]


def dual_line(d, pts, s, w=4.0, ow=2.4):
    """Koyu dış çizgi + beyaz çizgi (uçlar yuvarlak)."""
    for col, ww in ((OL, w + ow * 2), (W, w)):
        d.line(P(pts, s), fill=col, width=int(ww * s), joint="curve")
        for x, y in (pts[0], pts[-1]):
            r = ww * s / 2
            d.ellipse((x * s - r, y * s - r, x * s + r, y * s + r), fill=col)


def dual_arc(d, cx, cy, r, a0, a1, s, w=5.0, ow=2.4):
    for col, ww in ((OL, w + ow * 2), (W, w)):
        box = ((cx - r) * s, (cy - r) * s, (cx + r) * s, (cy + r) * s)
        d.arc(box, a0, a1, fill=col, width=int(ww * s))
        for a in (a0, a1):
            x = cx + r * math.cos(math.radians(a)) - 0 ; y = cy + r * math.sin(math.radians(a))
            rr = ww * s / 2
            # arc genişliği içe doğru çizilir: uç noktayı çizginin ortasına kaydır
            k = (r - ww / 2) / r
            x = cx + (x - cx) * k; y = cy + (y - cy) * k
            d.ellipse((x * s - rr, y * s - rr, x * s + rr, y * s + rr), fill=col)


def dual_circle(d, cx, cy, r, s, ow=2.4, fill=W):
    d.ellipse(((cx - r - ow) * s, (cy - r - ow) * s, (cx + r + ow) * s, (cy + r + ow) * s), fill=OL)
    d.ellipse(((cx - r) * s, (cy - r) * s, (cx + r) * s, (cy + r) * s), fill=fill)


def dual_poly(d, pts, s, ow=2.4):
    U.stroke_poly(d, pts, s, ow=ow / 0.62)


def glyph_text(d, text, s, size=34, y=33):
    f = ImageFont.truetype(FONT, int(size * s))
    d.text((32 * s, y * s), text, font=f, fill=W, anchor="mm", stroke_width=int(2.6 * s), stroke_fill=OL)


# ------------------------------------------------------------------ buff ikonları

def bf_double(d, s): glyph_text(d, "×2", s)
def bf_triple(d, s): glyph_text(d, "×3", s)


def bf_echo(d, s):
    # iki yankı yayı + kaynak noktası (yüz etkisi aynı yerde ikinci kez)
    dual_arc(d, 22, 32, 14, -70, 70, s, w=5)
    dual_arc(d, 22, 32, 25, -60, 60, s, w=5)
    dual_circle(d, 18, 32, 5.5, s)


def bf_heavy(d, s):
    # bowling topu (çarpma ve savurma büyür)
    dual_circle(d, 32, 33, 21, s)
    for x, y in ((25, 24), (34, 22), (31, 31)):
        d.ellipse(((x - 3.2) * s, (y - 3.2) * s, (x + 3.2) * s, (y + 3.2) * s), fill=OL)


def bf_sticky(d, s):
    # çapa (zar düştüğü yerde kalır)
    dual_line(d, [(32, 14), (32, 52)], s, w=5)
    dual_line(d, [(22, 22), (42, 22)], s, w=5)
    dual_arc(d, 32, 34, 18, 20, 160, s, w=5)
    dual_circle(d, 32, 10, 5, s)


BUFF_ICONS = {
    "UI/Icons/Buffs/T_Buff_Double": bf_double,
    "UI/Icons/Buffs/T_Buff_Triple": bf_triple,
    "UI/Icons/Buffs/T_Buff_Echo": bf_echo,
    "UI/Icons/Buffs/T_Buff_Heavy": bf_heavy,
    "UI/Icons/Buffs/T_Buff_Sticky": bf_sticky,
}


# ------------------------------------------------------------------ eşya ikonları (karo + sembol)

def it_lucky_echo(d, s):
    # arkada yankı (çerçeve), önde zar yüzü + yıldız: sonuç %20 ile ikinci kez
    d.rounded_rectangle((19 * s, 13 * s, 47 * s, 41 * s), radius=4 * s, outline=OL, width=int(6.5 * s))
    d.rounded_rectangle((19 * s, 13 * s, 47 * s, 41 * s), radius=4 * s, outline=W, width=int(2.6 * s))
    d.rounded_rectangle((11 * s, 21 * s, 41 * s, 51 * s), radius=5 * s, fill=OL)
    d.rounded_rectangle((13.4 * s, 23.4 * s, 38.6 * s, 48.6 * s), radius=4 * s, fill=W)
    for x, y in ((19.5, 29.5), (32.5, 42.5), (26, 36)):
        d.ellipse(((x - 2.8) * s, (y - 2.8) * s, (x + 2.8) * s, (y + 2.8) * s), fill=OL)
    star = []
    for i in range(8):
        r = 9 if i % 2 == 0 else 3.4
        a = math.radians(i * 45 - 90)
        star.append((50 + r * math.cos(a), 46 + r * math.sin(a)))
    dual_poly(d, star, s, ow=2.0)


def it_magnet(d, s):
    # nal mıknatıs (buff alma mesafesi)
    for col, w in ((OL, 17), (W, 11)):
        d.arc((14 * s, 14 * s, 50 * s, 50 * s), 0, 180, fill=col, width=int(w * s))
        d.line(P([(14 + w / 2 - (17 - w) * 0, 32), (14 + w / 2, 12)], s), fill=col, width=int(w * s))
        d.line(P([(50 - w / 2, 32), (50 - w / 2, 12)], s), fill=col, width=int(w * s))
    for x in (17, 39):
        d.rectangle((x * s, 8 * s, (x + 8) * s, 16 * s), fill=OL)
        d.rectangle(((x + 1.6) * s, 9.6 * s, (x + 6.4) * s, 14.4 * s), fill=(255, 255, 255, 255))
        d.rectangle(((x + 1.6) * s, 12.8 * s, (x + 6.4) * s, 14.4 * s), fill=OL)


def it_steady_grip(d, s):
    # nişangah (Steady eşiği büyür)
    for col, w in ((OL, 10), (W, 4.6)):
        d.ellipse((17 * s, 17 * s, 47 * s, 47 * s), outline=col, width=int(w * s))
    dual_line(d, [(32, 6), (32, 20)], s, w=4.6)
    dual_line(d, [(32, 44), (32, 58)], s, w=4.6)
    dual_line(d, [(6, 32), (20, 32)], s, w=4.6)
    dual_line(d, [(44, 32), (58, 32)], s, w=4.6)
    dual_circle(d, 32, 32, 4, s)


def it_weighted(d, s):
    # ağırlık bloğu + tutamak (çarpma ve savurma ×1.5)
    for col, w in ((OL, 9), (W, 4)):
        d.arc((22 * s, 9 * s, 42 * s, 29 * s), 180, 360, fill=col, width=int(w * s))
    dual_poly(d, [(14, 52), (19, 22), (45, 22), (50, 52)], s, ow=2.6)
    d.line(P([(20, 42), (44, 42)], s), fill=OL, width=int(2.4 * s))


def it_blank_spark(d, s):
    # boş yüz + kıvılcım (Blank düşünce kıvılcım hasarı)
    d.rounded_rectangle((8 * s, 14 * s, 42 * s, 48 * s), radius=5 * s, fill=OL)
    d.rounded_rectangle((10.6 * s, 16.6 * s, 39.4 * s, 45.4 * s), radius=4 * s, fill=(200, 205, 212, 255))
    star = []
    for i in range(8):
        r = 16 if i % 2 == 0 else 5.5
        a = math.radians(i * 45 - 90)
        star.append((44 + r * math.cos(a), 42 + r * math.sin(a)))
    dual_poly(d, star, s, ow=2.4)


ITEM_ICONS = {
    "UI/Icons/Items/T_Item_LuckyEcho": it_lucky_echo,
    "UI/Icons/Items/T_Item_Magnet": it_magnet,
    "UI/Icons/Items/T_Item_SteadyGrip": it_steady_grip,
    "UI/Icons/Items/T_Item_Weighted": it_weighted,
    "UI/Icons/Items/T_Item_BlankSpark": it_blank_spark,
}


def item_tile(draw_fn, size=256):
    """Kesik köşeli camgöbeği karo (koyu dış çizgi, üstte ince açık çizgi) + ortada sembol."""
    im = U.canvas(size, size)
    W0 = size * SS
    m = 6 * SS * size / 128
    c = 22 * SS * size / 128
    pts = U.chamfer_poly(W0 - 2 * m, W0 - 2 * m, c)
    pts = [(x + m, y + m) for x, y in pts]
    d = ImageDraw.Draw(im)
    d.polygon(pts, fill=OL)
    inset = 5 * SS * size / 128
    inner = U.chamfer_poly(W0 - 2 * m - 2 * inset, W0 - 2 * m - 2 * inset, c - inset * 0.6)
    inner = [(x + m + inset, y + m + inset) for x, y in inner]
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).polygon(inner, fill=255)
    g = U.vgrad(size, size, TEAL_HI + (255,), TEAL_LO + (255,))
    im.paste(g, (0, 0), mask)
    # üst kenarda ince parlak çizgi (UI karolarıyla aynı)
    hl = Image.new("L", im.size, 0)
    hd = ImageDraw.Draw(hl)
    hd.polygon(inner, fill=255)
    hd.rectangle((0, inner[0][1] + 3 * SS * size / 128, W0, W0), fill=0)
    im.paste(Image.new("RGBA", im.size, (255, 255, 255, 80)), (0, 0), hl)
    # sembol: 64 birimlik kutu, karonun ortasında %70
    gl = U.canvas(size, size)
    gd = ImageDraw.Draw(gl)
    s = size * SS / 64.0 * 0.72
    draw_fn(gd, s)
    off = int(size * SS * 0.14)
    im.alpha_composite(gl, (off, off))
    return U.down(im, size, size)


def buff_icon(draw_fn, size=256):
    im = U.canvas(size, size)
    draw_fn(ImageDraw.Draw(im), size * SS / 64.0)
    return U.down(im, size, size)


# ------------------------------------------------------------------ 22 Adım 6: parçacık dokuları (sert kenarlı)
# Aynı dosya adları (VFX/Textures/T_Fx_*): FxPrefabBuilder'ın malzemeleri ve prefab'ları değişmeden yeni dile geçer.
# Beyaz; renk parçacığın başlangıç renginden / yüz renginden gelir.

def _hex(cx, cy, r, rot=90.0):
    return [(cx + r * math.cos(math.radians(rot + 60 * i)), cy + r * math.sin(math.radians(rot + 60 * i))) for i in range(6)]


def fx_soft(size=128):
    """Basamaklı altıgen parlama: dış altıgen α 0.28, orta 0.6, çekirdek dolu (yumuşak leke yerine sert katmanlar)."""
    im = U.canvas(size, size)
    d = ImageDraw.Draw(im)
    c = size * SS / 2
    for r, a in ((0.96, 70), (0.72, 150), (0.44, 255)):
        d.polygon(_hex(c, c, r * c), fill=(255, 255, 255, a))
    return U.down(im, size, size)


def fx_dot(size=64):
    """Dolu altıgen (kıvılcım, kabarcık, pul)."""
    im = U.canvas(size, size)
    c = size * SS / 2
    ImageDraw.Draw(im).polygon(_hex(c, c, 0.9 * c), fill=W)
    return U.down(im, size, size)


def fx_glint(size=128):
    """Dört kollu sert yıldız: ince uzun baklavalar + ortada küçük baklava."""
    im = U.canvas(size, size)
    d = ImageDraw.Draw(im)
    c = size * SS / 2
    L, w = 0.96 * c, 0.1 * c
    d.polygon([(c - L, c), (c, c - w), (c + L, c), (c, c + w)], fill=W)
    d.polygon([(c, c - L), (c + w, c), (c, c + L), (c - w, c)], fill=W)
    k = 0.26 * c
    d.polygon([(c - k, c), (c, c - k), (c + k, c), (c, c + k)], fill=W)
    return U.down(im, size, size)


def fx_ring(size=256):
    """Keskin halka bandı (dış) + ince iç halka: çift halka."""
    im = U.canvas(size, size)
    d = ImageDraw.Draw(im)
    c = size * SS / 2
    def band(r0, r1, a):
        d.ellipse((c - r1, c - r1, c + r1, c + r1), fill=(255, 255, 255, a))
        d.ellipse((c - r0, c - r0, c + r0, c + r0), fill=(0, 0, 0, 0))
    band(0.86 * c, 0.97 * c, 255)
    d2 = Image.new("RGBA", im.size, (0, 0, 0, 0))
    dd = ImageDraw.Draw(d2)
    r1, r0 = 0.78 * c, 0.75 * c
    dd.ellipse((c - r1, c - r1, c + r1, c + r1), fill=(255, 255, 255, 170))
    dd.ellipse((c - r0, c - r0, c + r0, c + r0), fill=(0, 0, 0, 0))
    im.alpha_composite(d2)
    return U.down(im, size, size)


def fx_shard(size=64):
    """Uçurtma kıymık: üstü uzun sivri, altı kısa (sert kenar)."""
    im = U.canvas(size, size)
    c = size * SS / 2
    ImageDraw.Draw(im).polygon([(c, 0.04 * c), (c + 0.36 * c, 1.3 * c), (c, 1.96 * c), (c - 0.36 * c, 1.3 * c)], fill=W)
    return U.down(im, size, size)


def fx_smoke(size=128):
    """Petek hücresi (saydam karışım): dolu kenar bandı + yarı saydam iç; duman yerine sert altıgen hücreler."""
    im = U.canvas(size, size)
    d = ImageDraw.Draw(im)
    c = size * SS / 2
    d.polygon(_hex(c, c, 0.92 * c, 0), fill=(255, 255, 255, 255))
    d.polygon(_hex(c, c, 0.74 * c, 0), fill=(255, 255, 255, 120))
    return U.down(im, size, size)


def fx_hazard(size=128):
    """34: Fusion Bomb gövdesindeki uyarı şeridi: 45° sarı / siyah çizgiler, her iki eksende döşenir (bir periyot / doku).
    Opak, renkli (boyanmaz); FxPrefabBuilder bombanın kuşağında u ekseninde tekrar ettirir."""
    S = size * SS
    im = Image.new("RGBA", (S, S), (28, 28, 32, 255))
    d = ImageDraw.Draw(im)
    h = S // 2
    for k in (-S, 0, S):
        d.polygon([(k, 0), (k + h, 0), (k + h + S, S), (k + S, S)], fill=(250, 196, 18, 255))
    return U.down(im, size, size)


def fx_spiral(size=256):
    """34: Vortex'in zemindeki sarmal kolları: üç sert kenarlı, dışa doğru incelen kol (logaritmik sarmal gibi, ~130°
    kıvrım) + ortada altıgen. Kolların dış yarısı α 150, iç yarısı dolu (basamaklı, A dili). Beyaz; renk yüzden."""
    im = U.canvas(size, size)
    d = ImageDraw.Draw(im)
    c = size * SS / 2
    R = 0.96 * c
    for k in range(3):
        th0 = math.radians(k * 120.0)
        for (t0, t1, a) in ((0.0, 0.55, 255), (0.5, 1.0, 150)):
            left, right = [], []
            n = 24
            for i in range(n + 1):
                t = t0 + (t1 - t0) * i / n
                r = (0.14 + 0.86 * t) * R
                th = th0 + 2.3 * t
                w = (0.12 * (1.0 - 0.75 * t)) * R
                cx, cy = c + r * math.cos(th), c + r * math.sin(th)
                nx, ny = -math.sin(th), math.cos(th)
                left.append((cx + nx * w, cy + ny * w))
                right.append((cx - nx * w, cy - ny * w))
            d.polygon(left + right[::-1], fill=(255, 255, 255, a))
    d.polygon(_hex(c, c, 0.16 * c), fill=(255, 255, 255, 255))
    return U.down(im, size, size)


def fx_dashring(size=256):
    """35: Levitate'in havadaki düşmanın altında dönen kesik halkası: 6 sert kenarlı yay (40° dolu, 20° boşluk), iç yanda
    ince ikinci bant. 60°'de bir kendini tekrar eder (FxPrefabBuilder üst üste binen halkaları bu açıyla hizalar). Beyaz."""
    im = U.canvas(size, size)
    d = ImageDraw.Draw(im)
    c = size * SS / 2
    def arc_band(r0, r1, a0, a1, alpha):
        pts_o, pts_i = [], []
        n = 16
        for i in range(n + 1):
            a = math.radians(a0 + (a1 - a0) * i / n)
            pts_o.append((c + r1 * math.cos(a), c + r1 * math.sin(a)))
            pts_i.append((c + r0 * math.cos(a), c + r0 * math.sin(a)))
        d.polygon(pts_o + pts_i[::-1], fill=(255, 255, 255, alpha))
    for k in range(6):
        a0 = k * 60.0
        arc_band(0.80 * c, 0.97 * c, a0, a0 + 40.0, 255)
        arc_band(0.70 * c, 0.75 * c, a0 + 45.0, a0 + 55.0, 200)
    return U.down(im, size, size)


def fx_crack(size=256):
    """35: Eruption'ın yerdeki çatlak parlaması: merkezden dışa 7 kırık çizgi (her biri 3–4 kırılmalı, uca doğru incelir) +
    bazılarında yan dal; ortada dolu altıgen. Sert kenar, beyaz (renk efektten). Sabit tohum: hep aynı desen."""
    import random
    rnd = random.Random(35)
    im = U.canvas(size, size)
    d = ImageDraw.Draw(im)
    c = size * SS / 2
    R = 0.95 * c
    def crack(x, y, ang, length, w0, segs):
        pts = [(x, y)]
        for i in range(segs):
            ang += rnd.uniform(-0.45, 0.45)
            step = length / segs
            x, y = x + step * math.cos(ang), y + step * math.sin(ang)
            pts.append((x, y))
        for i in range(len(pts) - 1):
            t0, t1 = i / (len(pts) - 1), (i + 1) / (len(pts) - 1)
            wa, wb = w0 * (1.0 - 0.85 * t0), w0 * (1.0 - 0.85 * t1)
            (ax, ay), (bx, by) = pts[i], pts[i + 1]
            dx, dy = bx - ax, by - ay
            L = math.hypot(dx, dy) or 1.0
            nx, ny = -dy / L, dx / L
            d.polygon([(ax + nx * wa, ay + ny * wa), (bx + nx * wb, by + ny * wb), (bx - nx * wb, by - ny * wb), (ax - nx * wa, ay - ny * wa)], fill=W)
            d.ellipse((bx - wb, by - wb, bx + wb, by + wb), fill=W)
        return pts
    for k in range(7):
        ang = k * (2 * math.pi / 7) + rnd.uniform(-0.25, 0.25)
        pts = crack(c, c, ang, R * rnd.uniform(0.75, 0.98), 0.045 * c, 4)
        if k % 2 == 0:
            bx, by = pts[2]
            crack(bx, by, ang + rnd.choice((-1, 1)) * rnd.uniform(0.6, 0.9), R * 0.3, 0.025 * c, 2)
    d.polygon(_hex(c, c, 0.14 * c), fill=W)
    return U.down(im, size, size)


def fx_facet(w=64, h=16):
    """35: buz kristali ağının yüz tonları (FxPrefabBuilder'ın Mesh_IceSpike'ı): 4 dikey bant, gri 255 / 214 / 168 / 122.
    Ağın her yüzü ışığa göre bir bandın ortasını örnekler: sert, düz yüzlü gölgeleme (ışıksız shader'la). Opak."""
    im = Image.new("RGBA", (w, h), (255, 255, 255, 255))
    d = ImageDraw.Draw(im)
    for k, g in enumerate((255, 214, 168, 122)):
        d.rectangle((k * w // 4, 0, (k + 1) * w // 4 - 1, h - 1), fill=(g, g, g, 255))
    return im


FX_TEXTURES = {
    "VFX/Textures/T_Fx_Soft": fx_soft,
    "VFX/Textures/T_Fx_Dot": fx_dot,
    "VFX/Textures/T_Fx_Glint": fx_glint,
    "VFX/Textures/T_Fx_Ring": fx_ring,
    "VFX/Textures/T_Fx_Shard": fx_shard,
    "VFX/Textures/T_Fx_Smoke": fx_smoke,
    "VFX/Textures/T_Fx_Hazard": fx_hazard,   # 34
    "VFX/Textures/T_Fx_Spiral": fx_spiral,   # 34
    "VFX/Textures/T_Fx_DashRing": fx_dashring,   # 35
    "VFX/Textures/T_Fx_Crack": fx_crack,   # 35
    "VFX/Textures/T_Fx_Facet": fx_facet,   # 35
}


if __name__ == "__main__":
    root = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Project")
    out = []
    p = os.path.join(root, "VFX", "Textures", "T_Fx_Line.png")
    os.makedirs(os.path.dirname(p), exist_ok=True)
    line_strip().save(p, optimize=True); out.append(p)
    for name, fn in BUFF_ICONS.items():
        p = os.path.join(root, name + ".png"); os.makedirs(os.path.dirname(p), exist_ok=True)
        buff_icon(fn).save(p, optimize=True); out.append(p)
    for name, fn in ITEM_ICONS.items():
        p = os.path.join(root, name + ".png"); os.makedirs(os.path.dirname(p), exist_ok=True)
        item_tile(fn).save(p, optimize=True); out.append(p)
    for name, fn in FX_TEXTURES.items():
        p = os.path.join(root, name + ".png"); os.makedirs(os.path.dirname(p), exist_ok=True)
        fn().save(p, optimize=True); out.append(p)
    for p in out: print(p)
