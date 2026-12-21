"""75 (2.0, Design Session #3, efektler 2. tur): gökten gelen vuruşların dokuları, fx_sprites.py'nin dilinde (22 · K1 "A · Engine
projeksiyonu": sert kenarlı, basamaklı katmanlar, beyaz; renk efektten). Geliştirici: "Efektleri oyunun görsel pipelineına uydur
… farklı bir oyundaymış gibi görünmesin" · "şu anki görsellerde efektler biraz ucuz görünüyor".
- T_Fx_Beam: ışın / çekici ışın / sütun şeridi (LineRenderer, u boyu, v genişlik): basamaklı enine profil (kenar α 0.3, gövde 0.65,
  çekirdek dolu) + çekirdekte boy boyunca kesik enerji dilimleri (doku kayar → akış). u yönünde döşenir.
- T_Fx_CutRing: nişan / projeksiyon halkası: 3 kalın yay (100°, aralar boş), içte 12 çentikli ince halka, merkeze bakan 3 ok.
  Işın inerken aşağı kayan halkalar, nişan işareti, iniş halkası.
- T_Fx_Burst: vuruş parlaması: 8 sivri kol (uzun / kısa sırayla) + basamaklı altıgen çekirdek (yere yatık ve billboard).
- T_Fx_Scorch: yanık izi (saydam karışım, koyu boyanır): basamaklı altıgen leke (α 255 / 230 / 190) + kırık kenarlı kıymıklar (150).
- T_Fx_Ember: kızgın kenar (katkılı): yanığın üstünde ince kırık halka + kısa çatlaklar (sıcak turuncu, söner).
Yalnız bu dokuları yazar (eski dokulara dokunmaz). Kullanım: python fx_sprites_75.py [Assets/_Project klasörü]"""
import math, os, sys, random
from PIL import Image, ImageDraw
import ui_sprites as U
from fx_sprites import _hex

SS = U.SS
W = (255, 255, 255, 255)


def fx_beam(w=128, h=32):
    """Işın şeridi: v ekseninde basamaklı profil, çekirdekte u boyunca 4 enerji dilimi (eğik kesik uçlu)."""
    S_w, S_h = w * SS, h * SS
    im = Image.new("RGBA", (S_w, S_h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    def band(frac, a):
        y0 = S_h * (0.5 - frac / 2)
        y1 = S_h * (0.5 + frac / 2)
        d.rectangle((0, y0, S_w, y1), fill=(255, 255, 255, a))
    band(0.96, 120)
    band(0.66, 200)
    band(0.30, 230)
    # çekirdekte dilimler: tam beyaz paralelkenarlar (döşenince kesintisiz akış hissi)
    seg = S_w / 4
    y0, y1 = S_h * 0.38, S_h * 0.62
    k = S_h * 0.12
    for i in range(4):
        x0 = i * seg + seg * 0.08
        x1 = x0 + seg * 0.62
        d.polygon([(x0 + k, y0), (x1 + k, y0), (x1 - k, y1), (x0 - k, y1)], fill=W)
    return U.down(im, w, h)


def fx_cutring(size=256):
    """Projeksiyon halkası: 3 kalın yay + çentikli iç halka + merkeze bakan 3 ok."""
    im = U.canvas(size, size)
    d = ImageDraw.Draw(im)
    c = size * SS / 2
    def arc_band(r0, r1, a0, a1, alpha, n=24):
        po, pi = [], []
        for i in range(n + 1):
            a = math.radians(a0 + (a1 - a0) * i / n)
            po.append((c + r1 * math.cos(a), c + r1 * math.sin(a)))
            pi.append((c + r0 * math.cos(a), c + r0 * math.sin(a)))
        d.polygon(po + pi[::-1], fill=(255, 255, 255, alpha))
    for k in range(3):
        a0 = k * 120.0 - 90.0 + 10.0
        arc_band(0.84 * c, 0.97 * c, a0, a0 + 100.0, 255)
    arc_band(0.66 * c, 0.70 * c, 0, 360, 170, 72)
    for k in range(12):   # çentikler
        a = math.radians(k * 30.0)
        r0, r1 = 0.70 * c, 0.78 * c
        nx, ny = -math.sin(a), math.cos(a)
        t = 0.012 * c
        p0 = (c + r0 * math.cos(a), c + r0 * math.sin(a))
        p1 = (c + r1 * math.cos(a), c + r1 * math.sin(a))
        d.polygon([(p0[0] + nx * t, p0[1] + ny * t), (p1[0] + nx * t, p1[1] + ny * t),
                   (p1[0] - nx * t, p1[1] - ny * t), (p0[0] - nx * t, p0[1] - ny * t)], fill=(255, 255, 255, 220))
    for k in range(3):   # merkeze bakan oklar (yayların arasında)
        a = math.radians(k * 120.0 - 90.0 + 10.0 - 10.0)
        tip = 0.50 * c
        base = 0.62 * c
        half = math.radians(7.0)
        d.polygon([(c + tip * math.cos(a), c + tip * math.sin(a)),
                   (c + base * math.cos(a - half), c + base * math.sin(a - half)),
                   (c + base * math.cos(a + half), c + base * math.sin(a + half))], fill=W)
    return U.down(im, size, size)


def fx_burst(size=256):
    """Vuruş parlaması: 8 sivri kol (uzun 0.97 / kısa 0.62) + basamaklı altıgen çekirdek."""
    im = U.canvas(size, size)
    d = ImageDraw.Draw(im)
    c = size * SS / 2
    for k in range(8):
        a = math.radians(k * 45.0 + 22.5)
        L = (0.97 if k % 2 == 0 else 0.62) * c
        wdt = math.radians(9.0 if k % 2 == 0 else 12.0)
        r0 = 0.16 * c
        d.polygon([(c + L * math.cos(a), c + L * math.sin(a)),
                   (c + r0 * math.cos(a - wdt * 2.2), c + r0 * math.sin(a - wdt * 2.2)),
                   (c + r0 * math.cos(a + wdt * 2.2), c + r0 * math.sin(a + wdt * 2.2))], fill=(255, 255, 255, 210))
    for r, a in ((0.46, 110), (0.32, 200), (0.2, 255)):
        d.polygon(_hex(c, c, r * c), fill=(255, 255, 255, a))
    return U.down(im, size, size)


def fx_scorch(size=256):
    """Yanık izi: basamaklı altıgen leke + dışa doğru kırık kenarlı kıymıklar (sabit tohum)."""
    rnd = random.Random(75)
    im = U.canvas(size, size)
    d = ImageDraw.Draw(im)
    c = size * SS / 2
    for k in range(11):   # kıymıklar (en dış, α 70)
        a = k * (2 * math.pi / 11) + rnd.uniform(-0.15, 0.15)
        L = c * rnd.uniform(0.72, 0.96)
        wdt = rnd.uniform(0.10, 0.16)
        r0 = 0.4 * c
        d.polygon([(c + L * math.cos(a), c + L * math.sin(a)),
                   (c + r0 * math.cos(a - wdt), c + r0 * math.sin(a - wdt)),
                   (c + r0 * math.cos(a + wdt), c + r0 * math.sin(a + wdt))], fill=(255, 255, 255, 150))
    for r, a, rot in ((0.62, 190, 0), (0.48, 230, 30), (0.30, 255, 0)):
        d.polygon(_hex(c, c, r * c, rot), fill=(255, 255, 255, a))
    return U.down(im, size, size)


def fx_ember(size=256):
    """Kızgın kenar: kırık ince halka (9 parça) + içe / dışa kısa çatlaklar (sabit tohum)."""
    rnd = random.Random(76)
    im = U.canvas(size, size)
    d = ImageDraw.Draw(im)
    c = size * SS / 2
    n = 9
    for k in range(n):
        a0 = k * 360.0 / n + rnd.uniform(0, 8)
        a1 = a0 + 360.0 / n - rnd.uniform(6, 14)
        r = c * rnd.uniform(0.5, 0.56)
        t = 0.035 * c
        po, pi = [], []
        for i in range(9):
            a = math.radians(a0 + (a1 - a0) * i / 8)
            po.append((c + (r + t) * math.cos(a), c + (r + t) * math.sin(a)))
            pi.append((c + (r - t) * math.cos(a), c + (r - t) * math.sin(a)))
        d.polygon(po + pi[::-1], fill=W)
    for k in range(14):
        a = k * (2 * math.pi / 14) + rnd.uniform(-0.1, 0.1)
        r0 = c * 0.53
        r1 = c * rnd.uniform(0.66, 0.86) if k % 2 == 0 else c * rnd.uniform(0.3, 0.4)
        t = 0.02 * c
        nx, ny = -math.sin(a), math.cos(a)
        p0 = (c + r0 * math.cos(a), c + r0 * math.sin(a))
        p1 = (c + r1 * math.cos(a), c + r1 * math.sin(a))
        d.polygon([(p0[0] + nx * t, p0[1] + ny * t), (p1[0], p1[1]), (p0[0] - nx * t, p0[1] - ny * t)], fill=(255, 255, 255, 220))
    return U.down(im, size, size)


FX_TEXTURES_75 = {
    "VFX/Textures/T_Fx_Beam": fx_beam,
    "VFX/Textures/T_Fx_CutRing": fx_cutring,
    "VFX/Textures/T_Fx_Burst": fx_burst,
    "VFX/Textures/T_Fx_Scorch": fx_scorch,
    "VFX/Textures/T_Fx_Ember": fx_ember,
}


if __name__ == "__main__":
    root = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Project")
    for name, fn in FX_TEXTURES_75.items():
        p = os.path.join(root, name + ".png")
        os.makedirs(os.path.dirname(p), exist_ok=True)
        fn().save(p, optimize=True)
        print(p)
