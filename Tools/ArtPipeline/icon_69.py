"""Dice Bastion 1.1 simge taslakları (69, Adım 1).
Girdi: Unity önizleme sahnesinde çekilmiş saydam katmanlar (dieA, dieC, robA1, robA2, robB; 2048 px).
Çıktı: icon_A / icon_B / icon_C (1024 px) + karşılaştırma panoları.
python3 icon_69.py <girdi_klasörü> <çıktı_klasörü>
"""
import sys, os, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageChops
from scipy import ndimage

IN = (sys.argv[1] if len(sys.argv) > 1 else '.').rstrip('/') + '/'
OUT = (sys.argv[2] if len(sys.argv) > 2 else 'out').rstrip('/') + '/'
S = 2048
AMBER = (255, 176, 40)
AMBER_HOT = (255, 236, 170)


def load(name):
    im = Image.open(IN + name + '.png').convert('RGBA')
    return im.crop(im.split()[3].getbbox())


def fit(im, w):
    return im.resize((int(w), int(im.height * w / im.width)), Image.LANCZOS)


def radial(c_in, c_out, cx, cy, r, gamma=1.0):
    yy, xx = np.mgrid[0:S, 0:S] / S
    d = np.clip(np.hypot(xx - cx, yy - cy) / r, 0, 1) ** gamma
    img = np.array(c_in, float)[None, None] * (1 - d[..., None]) + np.array(c_out, float)[None, None] * d[..., None]
    return Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).convert('RGBA')


def glow(cx, cy, r, col, a):
    yy, xx = np.mgrid[0:S, 0:S] / S
    g = np.exp(-(((xx - cx) ** 2 + (yy - cy) ** 2) / (2 * r * r))) * a
    lay = np.zeros((S, S, 4), np.float32); lay[..., :3] = col; lay[..., 3] = g * 255
    return Image.fromarray(lay.astype(np.uint8), 'RGBA')


def outline(im, px, col=(14, 10, 26)):
    """Saydam katmanın çevresine koyu çizgi (küçük boyda siluet)."""
    a = np.array(im.split()[3]) > 40
    d = ndimage.distance_transform_edt(~a)
    ring = np.clip((px - d) / 1.5, 0, 1) * (~a)
    lay = np.zeros((im.height, im.width, 4), np.uint8)
    lay[..., :3] = col; lay[..., 3] = (ring * 255).astype(np.uint8)
    o = Image.fromarray(lay, 'RGBA'); o.alpha_composite(im); return o


def pad(im, p):
    o = Image.new('RGBA', (im.width + 2 * p, im.height + 2 * p), (0, 0, 0, 0)); o.alpha_composite(im, (p, p)); return o


def stars(img, n, seed, alpha=(60, 200)):
    rnd = random.Random(seed); dr = ImageDraw.Draw(img)
    for _ in range(n):
        x, y = rnd.uniform(0, S), rnd.uniform(0, S); r = rnd.choice([1.5, 2, 2.5, 3.5, 4.5])
        dr.ellipse([x - r, y - r, x + r, y + r], fill=(235, 235, 255, rnd.randint(*alpha)))


def speed_lines(img, ang_deg, region, n, seed, col=(255, 255, 255), a=(40, 120), w=(4, 10), length=(0.12, 0.3)):
    rnd = random.Random(seed)
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dr = ImageDraw.Draw(lay)
    dx, dy = math.cos(math.radians(ang_deg)), math.sin(math.radians(ang_deg))
    x0, y0, x1, y1 = region
    for _ in range(n):
        x, y = rnd.uniform(x0, x1) * S, rnd.uniform(y0, y1) * S; L = rnd.uniform(*length) * S
        dr.line([x, y, x + dx * L, y + dy * L], fill=col + (rnd.randint(*a),), width=int(rnd.uniform(*w)))
    img.alpha_composite(lay.filter(ImageFilter.GaussianBlur(1.2)))


def shards(img, cx, cy, n, seed, rmin, rmax, size, cols):
    rnd = random.Random(seed); dr = ImageDraw.Draw(img)
    for _ in range(n):
        ang = rnd.uniform(math.pi * 1.05, math.pi * 1.95)  # yukarı yarım
        r = rnd.uniform(rmin, rmax) * S
        x, y = cx * S + math.cos(ang) * r, cy * S + math.sin(ang) * r * 0.7
        s = rnd.uniform(*size) * S; rot = rnd.uniform(0, math.pi)
        pts = [(x + math.cos(rot + k * 2.1 + rnd.uniform(-0.3, 0.3)) * s * rnd.uniform(0.5, 1),
                y + math.sin(rot + k * 2.1 + rnd.uniform(-0.3, 0.3)) * s * rnd.uniform(0.5, 1)) for k in range(3)]
        dr.polygon(pts, fill=rnd.choice(cols), outline=(14, 10, 26, 255))


def ring(img, cx, cy, rx, ry, w, col, a):
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dr = ImageDraw.Draw(lay)
    for k in range(6):
        ww = w * (1 + k * 0.9); aa = int(a * (0.55 ** k))
        dr.ellipse([cx * S - rx * S, cy * S - ry * S, cx * S + rx * S, cy * S + ry * S], outline=col + (aa,), width=int(ww))
    img.alpha_composite(lay.filter(ImageFilter.GaussianBlur(3)))


# ------------------------------------------------------------------ A · Çarpma anı
def burst(img, cx, cy, r_out, r_in, n, seed, col, a=255):
    rnd = random.Random(seed); pts = []
    for k in range(n * 2):
        ang = math.pi * k / n + rnd.uniform(-0.08, 0.08)
        r = (r_out * rnd.uniform(0.75, 1.15) if k % 2 == 0 else r_in * rnd.uniform(0.85, 1.1)) * S
        pts.append((cx * S + math.cos(ang) * r, cy * S + math.sin(ang) * r * 0.62))
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); ImageDraw.Draw(lay).polygon(pts, fill=col + (a,))
    img.alpha_composite(lay)


def icon_A():
    img = radial((40, 120, 235), (8, 18, 70), 0.5, 0.55, 0.95, 0.9)
    stars(img, 70, 3, (40, 140))
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dr = ImageDraw.Draw(lay)
    dr.ellipse([-0.4 * S, 0.84 * S, 1.4 * S, 1.9 * S], fill=(10, 12, 36, 255))
    img.alpha_composite(lay)
    img.alpha_composite(glow(0.5, 0.78, 0.25, (255, 140, 20), 0.9))
    burst(img, 0.5, 0.79, 0.40, 0.17, 11, 2, (255, 150, 30))
    burst(img, 0.5, 0.79, 0.27, 0.12, 9, 4, (255, 215, 90))
    burst(img, 0.5, 0.79, 0.14, 0.07, 7, 6, (255, 248, 220))
    ring(img, 0.5, 0.80, 0.46, 0.09, 9, (255, 230, 150), 200)
    r1 = outline(fit(load('robA1'), 0.36 * S).rotate(38, expand=True, resample=Image.BICUBIC), 8)
    r2 = outline(fit(load('robA2'), 0.36 * S).rotate(-25, expand=True, resample=Image.BICUBIC), 8)
    img.alpha_composite(r1, (int(-0.04 * S), int(0.50 * S)))
    img.alpha_composite(r2.transpose(Image.FLIP_LEFT_RIGHT), (int(0.66 * S), int(0.47 * S)))
    shards(img, 0.5, 0.80, 30, 5, 0.12, 0.45, (0.014, 0.034), [(255, 200, 90, 255), (255, 240, 200, 255), (225, 220, 205, 255), (160, 90, 220, 255)])
    speed_lines(img, 65, (0.05, -0.08, 0.6, 0.25), 20, 8, a=(60, 150))
    die = outline(pad(fit(load('dieA'), 0.58 * S), 30), 12)
    img.alpha_composite(die, (int(0.5 * S - die.width / 2), int(0.42 * S - die.height / 2)))
    return img


# ------------------------------------------------------------------ B · Panikleyen robot
def icon_B():
    img = radial((255, 150, 45), (110, 18, 30), 0.25, 0.15, 1.1, 0.8)
    stars(img, 40, 9, (30, 90))
    rob = load('robB')
    # yalnız baş ve omuzlar: kırp
    rob = rob.crop((0, 0, rob.width, int(rob.height * 0.62)))
    rob = outline(fit(rob, 1.05 * S), 10)
    img.alpha_composite(rob, (int(0.62 * S - rob.width / 2), int(1.0 * S - rob.height)))
    img.alpha_composite(glow(0.25, 0.22, 0.30, (30, 8, 26), 0.5))
    speed_lines(img, 42, (-0.15, -0.2, 0.3, 0.2), 16, 4, a=(70, 170), w=(6, 14))
    img.alpha_composite(glow(0.25, 0.25, 0.16, (255, 235, 160), 0.75))
    die = outline(pad(fit(load('dieA'), 0.52 * S), 30), 12)
    img.alpha_composite(die, (int(-0.02 * S), int(-0.02 * S)))
    return img


# ------------------------------------------------------------------ D · Zardan kaçan robot (Blender pozu)
def icon_D():
    img = radial((70, 200, 235), (12, 40, 110), 0.62, 0.32, 1.0, 0.85)
    stars(img, 30, 12, (30, 90))
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dr = ImageDraw.Draw(lay)
    dr.ellipse([-0.5 * S, 0.80 * S, 1.5 * S, 2.0 * S], fill=(16, 26, 60, 255))
    img.alpha_composite(lay)
    # zarın gölgesi robotun ayaklarının altında büyüyor
    sh = Image.new('L', (S, S), 0); ImageDraw.Draw(sh).ellipse([0.18 * S, 0.80 * S, 0.92 * S, 0.95 * S], fill=170)
    sh = sh.filter(ImageFilter.GaussianBlur(30)); shadow = Image.new('RGBA', (S, S), (4, 6, 20, 255)); shadow.putalpha(sh); img.alpha_composite(shadow)
    rob = outline(fit(load('robD'), 0.66 * S), 10)
    img.alpha_composite(rob, (int(-0.04 * S), int(0.95 * S - rob.height)))
    # toz bulutları (ayak)
    rnd = random.Random(3); dr = ImageDraw.Draw(img)
    for _ in range(9):
        x = rnd.uniform(0.28, 0.48) * S; y = rnd.uniform(0.86, 0.92) * S; r = rnd.uniform(0.02, 0.045) * S
        dr.ellipse([x - r, y - r, x + r, y + r], fill=(235, 240, 255, 200), outline=(14, 10, 26, 255), width=6)
    speed_lines(img, 150, (0.55, 0.05, 1.05, 0.5), 16, 21, a=(70, 160), w=(6, 12))
    img.alpha_composite(glow(0.78, 0.2, 0.15, (255, 230, 150), 0.6))
    die = outline(pad(fit(load('dieA'), 0.50 * S), 30), 12)
    img.alpha_composite(die, (int(0.53 * S), int(-0.07 * S)))
    return img


# ------------------------------------------------------------------ D2 · Kaçan robot sağ altta, zar sol üstte
def icon_D2():
    img = radial((80, 205, 240), (12, 40, 110), 0.3, 0.25, 1.05, 0.85)
    stars(img, 30, 12, (30, 90))
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dr = ImageDraw.Draw(lay)
    dr.ellipse([-0.5 * S, 0.84 * S, 1.5 * S, 2.0 * S], fill=(16, 26, 60, 255))
    img.alpha_composite(lay)
    # zarın gölgesi: robotun arkasına yaklaşıyor
    sh = Image.new('L', (S, S), 0); ImageDraw.Draw(sh).ellipse([0.10 * S, 0.83 * S, 0.70 * S, 0.97 * S], fill=190)
    sh = sh.filter(ImageFilter.GaussianBlur(35)); shadow = Image.new('RGBA', (S, S), (4, 6, 20, 255)); shadow.putalpha(sh); img.alpha_composite(shadow)
    # hız çizgileri: zar sol üstten sağ alta geliyor
    speed_lines(img, 40, (-0.15, -0.2, 0.25, 0.25), 18, 41, a=(80, 180), w=(7, 14), length=(0.15, 0.32))
    img.alpha_composite(glow(0.24, 0.22, 0.16, (255, 235, 160), 0.7))
    die = outline(pad(fit(load('dieA'), 0.54 * S), 30), 12)
    img.alpha_composite(die, (int(-0.04 * S), int(-0.05 * S)))
    rob = outline(fit(load('robD2'), 0.60 * S), 10)
    rx, ry = int(0.37 * S), int(0.97 * S - rob.height)
    # toz: robotun arkasında (solunda)
    rnd = random.Random(5); d2 = ImageDraw.Draw(img)
    for _ in range(8):
        x = rnd.uniform(0.36, 0.56) * S; y = rnd.uniform(0.84, 0.92) * S; r = rnd.uniform(0.022, 0.05) * S
        d2.ellipse([x - r, y - r, x + r, y + r], fill=(235, 240, 255, 210), outline=(14, 10, 26, 255), width=6)
    img.alpha_composite(rob, (rx, ry))
    # panik çizgileri başın yanında
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dl = ImageDraw.Draw(lay)
    hx, hy = rx + 0.70 * rob.width, ry + 0.22 * rob.height
    for (dx0, dy0, dx1, dy1) in [(-0.10, -0.10, -0.15, -0.16), (-0.13, -0.02, -0.20, -0.04), (-0.02, -0.14, -0.04, -0.21)]:
        dl.line([hx + dx0 * S, hy + dy0 * S, hx + dx1 * S, hy + dy1 * S], fill=(255, 255, 255, 255), width=18)
    img.alpha_composite(outline(lay, 6))
    return img


def dust(img, x0, x1, y0, y1, n, seed, rmin=0.02, rmax=0.05):
    """Koşu tozu: yumuşak, yarı saydam, sağa doğru küçülen bulutlar (çizgisiz)."""
    rnd = random.Random(seed); lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(lay)
    for i in range(n):
        t = rnd.random(); x = (x0 + (x1 - x0) * t) * S; y = rnd.uniform(y0, y1) * S
        r = (rmax - (rmax - rmin) * t) * S * rnd.uniform(0.8, 1.2)
        d.ellipse([x - r, y - r * 0.8, x + r, y + r * 0.8], fill=(205, 215, 240, int(140 + 60 * (1 - t))))
    img.alpha_composite(lay.filter(ImageFilter.GaussianBlur(6)))


def panic(img, hx, hy, k=1.0):
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dl = ImageDraw.Draw(lay)
    for (dx0, dy0, dx1, dy1) in [(-0.10, -0.10, -0.15, -0.16), (-0.13, -0.02, -0.20, -0.04), (-0.02, -0.14, -0.04, -0.21)]:
        dl.line([hx + dx0 * S * k, hy + dy0 * S * k, hx + dx1 * S * k, hy + dy1 * S * k], fill=(255, 255, 255, 255), width=int(18 * k))
    img.alpha_composite(outline(lay, 6))


def sky_ground(img_cols=((80, 205, 240), (12, 40, 110)), cx=0.3, cy=0.25):
    img = radial(img_cols[0], img_cols[1], cx, cy, 1.05, 0.85)
    stars(img, 30, 12, (30, 90))
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dr = ImageDraw.Draw(lay)
    dr.ellipse([-0.5 * S, 0.84 * S, 1.5 * S, 2.0 * S], fill=(16, 26, 60, 255))
    img.alpha_composite(lay)
    return img


def die_shadow(img, box, a=190):
    sh = Image.new('L', (S, S), 0); ImageDraw.Draw(sh).ellipse([v * S for v in box], fill=a)
    sh = sh.filter(ImageFilter.GaussianBlur(35)); shadow = Image.new('RGBA', (S, S), (4, 6, 20, 255)); shadow.putalpha(sh); img.alpha_composite(shadow)


def die_incoming(img, w=0.54, pos=(-0.04, -0.05)):
    speed_lines(img, 40, (-0.15, -0.2, 0.25, 0.25), 18, 41, a=(80, 180), w=(7, 14), length=(0.15, 0.32))
    img.alpha_composite(glow(pos[0] + w * 0.5, pos[1] + w * 0.5, w * 0.3, (255, 235, 160), 0.7))
    die = outline(pad(fit(load('dieA'), w * S), 30), 12)
    img.alpha_composite(die, (int(pos[0] * S), int(pos[1] * S)))


# ------------------------------------------------------------------ D2b · tek robot, toz düzeltildi
def icon_D2b():
    img = sky_ground()
    die_shadow(img, (0.12, 0.83, 0.72, 0.97))
    die_incoming(img, 0.52, (-0.03, -0.05))
    rob = outline(fit(load('robD2'), 0.64 * S), 10)
    rx, ry = int(0.30 * S), int(0.975 * S - rob.height)
    dust(img, 0.14, 0.46, 0.86, 0.93, 14, 5)
    img.alpha_composite(rob, (rx, ry))
    panic(img, rx + 0.70 * rob.width, ry + 0.22 * rob.height)
    return img


def d2_variant(bg_cols, cxy, rob_w, rob_xy, die_w, die_xy, shadow_box, warm=False, stars_n=30):
    img = radial(bg_cols[0], bg_cols[1], cxy[0], cxy[1], 1.05, 0.85)
    stars(img, stars_n, 12, (30, 90))
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dr = ImageDraw.Draw(lay)
    dr.ellipse([-0.5 * S, 0.86 * S, 1.5 * S, 2.0 * S], fill=bg_cols[2] + (255,))
    img.alpha_composite(lay)
    die_shadow(img, shadow_box, 200)
    die_incoming(img, die_w, die_xy)
    rob = outline(fit(load('robD2'), rob_w * S), 10)
    rx, ry = int(rob_xy[0] * S), int(rob_xy[1] * S - rob.height)
    if warm:  # zarın sıcak ışığı robotun arkasına vuruyor
        img.alpha_composite(glow(rob_xy[0] + 0.15, rob_xy[1] - 0.45, 0.2, (255, 170, 60), 0.35))
    dust(img, rob_xy[0] - 0.16, rob_xy[0] + 0.16, rob_xy[1] - 0.10, rob_xy[1] - 0.03, 12, 5)
    img.alpha_composite(rob, (rx, ry))
    panic(img, rx + 0.70 * rob.width, ry + 0.22 * rob.height, rob_w / 0.66)
    return img


def icon_D2_v2():  # sıcak tehlike zemini
    return d2_variant(((255, 170, 60), (150, 30, 40), (60, 14, 30)), (0.25, 0.2), 0.64, (0.30, 0.975), 0.52, (-0.03, -0.05), (0.08, 0.84, 0.68, 0.98))


def icon_D2_v3():  # yakın kadraj: robot ve zar daha büyük, kenardan taşıyor
    return d2_variant(((90, 215, 245), (14, 50, 120), (16, 26, 60)), (0.3, 0.25), 0.80, (0.30, 1.04), 0.64, (-0.12, -0.14), (0.05, 0.86, 0.80, 1.02))


def icon_D2_v4():  # gece: koyu zemin, zar parlıyor, robota sıcak ışık
    return d2_variant(((70, 60, 160), (10, 8, 36), (8, 8, 26)), (0.22, 0.2), 0.64, (0.30, 0.975), 0.54, (-0.03, -0.05), (0.08, 0.84, 0.68, 0.98), warm=True, stars_n=90)


def icon_D2_v5():  # Gece+: koyu temada kenarları kaybolmayan gece
    img = radial((150, 110, 240), (40, 28, 105), 0.22, 0.18, 1.15, 0.75)
    stars(img, 110, 12, (60, 200))
    # ufuk: biraz açık zemin + ince parlak kenar çizgisi
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dr = ImageDraw.Draw(lay)
    box = [-0.5 * S, 0.86 * S, 1.5 * S, 2.0 * S]
    dr.ellipse(box, fill=(38, 30, 92, 255))
    img.alpha_composite(lay)
    rim = Image.new('RGBA', (S, S), (0, 0, 0, 0)); ImageDraw.Draw(rim).ellipse(box, outline=(150, 200, 255, 220), width=14)
    img.alpha_composite(rim.filter(ImageFilter.GaussianBlur(5)))
    img.alpha_composite(rim.filter(ImageFilter.GaussianBlur(1)))
    die_shadow(img, (0.08, 0.84, 0.68, 0.98), 190)
    img.alpha_composite(glow(0.22, 0.22, 0.30, (255, 170, 70), 0.45))
    die_incoming(img, 0.54, (-0.03, -0.05))
    rob = outline(fit(load('robD2'), 0.64 * S), 10)
    rx, ry = int(0.30 * S), int(0.975 * S - rob.height)
    img.alpha_composite(glow(0.45, 0.5, 0.22, (255, 170, 60), 0.30))
    dust(img, 0.14, 0.46, 0.86, 0.93, 12, 5)
    img.alpha_composite(rob, (rx, ry))
    panic(img, rx + 0.70 * rob.width, ry + 0.22 * rob.height, 0.97)
    # kenarlarda hafif açık mor ışıma: koyu temada sınır kaybolmasın
    yy, xx = np.mgrid[0:S, 0:S] / S
    e = np.minimum(np.minimum(xx, 1 - xx), np.minimum(yy, 1 - yy))
    a = np.clip(1 - e / 0.07, 0, 1) ** 2 * 0.45
    edge = np.zeros((S, S, 4), np.uint8); edge[..., :3] = (120, 100, 220); edge[..., 3] = (a * 255).astype(np.uint8)
    img.alpha_composite(Image.fromarray(edge, 'RGBA'))
    return img


# ------------------------------------------------------------------ FINAL (Gece+): katmanlı
def final_bg(edge=True, k=1.0):
    T = lambda v: 0.5 + (v - 0.5) * k
    img = radial((150, 110, 240), (40, 28, 105), T(0.22), T(0.18), 1.15 * k, 0.75)
    stars(img, 110, 12, (60, 200))
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dr = ImageDraw.Draw(lay)
    box = [T(-0.5) * S, T(0.86) * S, T(1.5) * S, T(2.0) * S]
    if k < 1: box[0], box[2], box[3] = -0.6 * S, 1.6 * S, 2.2 * S  # ufuk tuvalin dışına kadar uzasın
    dr.ellipse(box, fill=(38, 30, 92, 255)); img.alpha_composite(lay)
    rim = Image.new('RGBA', (S, S), (0, 0, 0, 0)); ImageDraw.Draw(rim).ellipse(box, outline=(150, 200, 255, 220), width=int(14 * max(k, 0.6)))
    img.alpha_composite(rim.filter(ImageFilter.GaussianBlur(5))); img.alpha_composite(rim.filter(ImageFilter.GaussianBlur(1)))
    die_shadow(img, (T(0.08), T(0.84), T(0.68), T(0.98)), 190)
    img.alpha_composite(glow(T(0.22), T(0.22), 0.30 * k, (255, 170, 70), 0.45))
    img.alpha_composite(glow(T(0.45), T(0.5), 0.22 * k, (255, 170, 60), 0.30))
    if edge:
        yy, xx = np.mgrid[0:S, 0:S] / S
        e = np.minimum(np.minimum(xx, 1 - xx), np.minimum(yy, 1 - yy))
        a = np.clip(1 - e / 0.07, 0, 1) ** 2 * 0.45
        ed = np.zeros((S, S, 4), np.uint8); ed[..., :3] = (120, 100, 220); ed[..., 3] = (a * 255).astype(np.uint8)
        img.alpha_composite(Image.fromarray(ed, 'RGBA'))
    return img


def final_fg():
    img = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    die_incoming(img, 0.54, (-0.03, -0.05))
    rob = outline(fit(load('robD2'), 0.64 * S), 10)
    rx, ry = int(0.30 * S), int(0.975 * S - rob.height)
    dust(img, 0.14, 0.46, 0.86, 0.93, 12, 5)
    img.alpha_composite(rob, (rx, ry))
    panic(img, rx + 0.70 * rob.width, ry + 0.22 * rob.height, 0.97)
    return img


def build_final(out):
    bg = final_bg(True); fg = final_fg()
    full = bg.copy(); full.alpha_composite(fg)
    full.convert('RGB').resize((1024, 1024), Image.LANCZOS).save(out + 'AppIcon_1024.png', optimize=True)
    full.resize((512, 512), Image.LANCZOS).save(out + 'icon_512.png', optimize=True)  # 32-bit PNG (RGBA)
    # Android uyarlanır: 108 dp tuval, görünen 72 dp (0.667), güvenli çember 66 dp
    k = 0.60
    ext = final_bg(False, k)
    ext.convert('RGB').resize((432, 432), Image.LANCZOS).save(out + 'AppIcon_Adaptive_Background.png', optimize=True)
    fgA = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    small = fg.resize((int(S * k), int(S * k)), Image.LANCZOS)
    fgA.alpha_composite(small, ((S - small.width) // 2, (S - small.height) // 2))
    fgA.resize((432, 432), Image.LANCZOS).save(out + 'AppIcon_Adaptive_Foreground.png', optimize=True)
    # önizleme: maskeler (çember, yuvarlak kare) — ön + arka birleşik, görünen alan
    comb = ext.copy(); comb.alpha_composite(fgA)
    vis = comb.crop((int(S * (1 - 0.667) / 2), int(S * (1 - 0.667) / 2), int(S * (1 + 0.667) / 2), int(S * (1 + 0.667) / 2))).resize((512, 512), Image.LANCZOS)
    prev = Image.new('RGBA', (512 * 3 + 40, 512), (24, 26, 32, 255))
    for i, (kind, r) in enumerate((('circle', 0), ('squircle', 0.3), ('square', 0.12))):
        mk = Image.new('L', (2048, 2048), 0); d = ImageDraw.Draw(mk)
        if kind == 'circle': d.ellipse([0, 0, 2047, 2047], fill=255)
        else: d.rounded_rectangle([0, 0, 2047, 2047], radius=int(2048 * r), fill=255)
        mk = mk.resize((512, 512), Image.LANCZOS); t = Image.new('RGBA', (512, 512), (0, 0, 0, 0)); t.paste(vis, (0, 0), mk)
        prev.alpha_composite(t, (i * 532, 0))
    prev.convert('RGB').save(out + 'adaptive_preview.png')
    # eski başlatıcılar: yuvarlak ve köşeli
    cm = Image.new('L', (2048, 2048), 0); ImageDraw.Draw(cm).ellipse([0, 0, 2047, 2047], fill=255); cm = cm.resize((512, 512), Image.LANCZOS)
    r_img = Image.new('RGBA', (512, 512), (0, 0, 0, 0)); r_img.paste(vis, (0, 0), cm); r_img.save(out + 'AppIcon_Round.png', optimize=True)
    lm = Image.new('L', (2048, 2048), 0); ImageDraw.Draw(lm).rounded_rectangle([0, 0, 2047, 2047], radius=int(2048 * 0.18), fill=255); lm = lm.resize((512, 512), Image.LANCZOS)
    f512 = full.resize((512, 512), Image.LANCZOS); l_img = Image.new('RGBA', (512, 512), (0, 0, 0, 0)); l_img.paste(f512, (0, 0), lm); l_img.save(out + 'AppIcon_Legacy.png', optimize=True)


# ------------------------------------------------------------------ D3 · üçü birden kaçıyor
def icon_D3():
    img = sky_ground()
    die_shadow(img, (0.05, 0.82, 0.80, 0.98))
    die_incoming(img, 0.46, (-0.04, -0.06))
    cou = outline(fit(load('courierD'), 0.30 * S).rotate(-8, expand=True, resample=Image.BICUBIC), 8)
    img.alpha_composite(cou, (int(0.66 * S), int(0.06 * S)))
    rai = outline(fit(load('raiderD'), 0.36 * S), 8)
    dust(img, 0.12, 0.32, 0.80, 0.86, 9, 7, 0.015, 0.035)
    img.alpha_composite(rai, (int(0.24 * S), int(0.88 * S - rai.height)))
    rob = outline(fit(load('robD2'), 0.58 * S), 10)
    rx, ry = int(0.42 * S), int(0.985 * S - rob.height)
    dust(img, 0.30, 0.58, 0.88, 0.95, 12, 5)
    img.alpha_composite(rob, (rx, ry))
    panic(img, rx + 0.70 * rob.width, ry + 0.22 * rob.height, 0.9)
    return img


# ------------------------------------------------------------------ AD · karma: zar arkada yere çakılıyor, robot önde kaçıyor
def icon_AD():
    img = radial((40, 120, 235), (8, 18, 70), 0.35, 0.5, 1.0, 0.9)
    stars(img, 60, 3, (40, 140))
    lay = Image.new('RGBA', (S, S), (0, 0, 0, 0)); dr = ImageDraw.Draw(lay)
    dr.ellipse([-0.5 * S, 0.80 * S, 1.5 * S, 2.0 * S], fill=(10, 12, 36, 255))
    img.alpha_composite(lay)
    cx, cy = 0.30, 0.76
    img.alpha_composite(glow(cx, cy, 0.24, (255, 140, 20), 0.9))
    burst(img, cx, cy, 0.38, 0.16, 11, 2, (255, 150, 30))
    burst(img, cx, cy, 0.25, 0.11, 9, 4, (255, 215, 90))
    burst(img, cx, cy, 0.13, 0.06, 7, 6, (255, 248, 220))
    ring(img, cx, cy + 0.01, 0.44, 0.08, 9, (255, 230, 150), 200)
    shards(img, cx, cy, 26, 5, 0.10, 0.40, (0.014, 0.032), [(255, 200, 90, 255), (255, 240, 200, 255), (225, 220, 205, 255), (160, 90, 220, 255)])
    speed_lines(img, 70, (0.0, -0.1, 0.45, 0.2), 16, 8, a=(60, 150))
    die = outline(pad(fit(load('dieA'), 0.52 * S), 30), 12)
    img.alpha_composite(die, (int(cx * S - die.width / 2), int(0.44 * S - die.height / 2)))
    rob = outline(fit(load('robD2'), 0.56 * S), 10)
    rx, ry = int(0.47 * S), int(0.985 * S - rob.height)
    dust(img, 0.36, 0.6, 0.88, 0.95, 10, 9)
    img.alpha_composite(rob, (rx, ry))
    panic(img, rx + 0.70 * rob.width, ry + 0.22 * rob.height, 0.9)
    return img


# ------------------------------------------------------------------ E · The Gambler (boss)
def icon_E():
    img = radial((150, 70, 210), (30, 10, 50), 0.5, 0.35, 0.9, 0.85)
    img.alpha_composite(glow(0.5, 0.36, 0.25, (255, 190, 60), 0.45))
    stars(img, 60, 14, (40, 150))
    g = load('bossGamblerBust')
    g = outline(fit(g, 1.08 * S), 12)
    img.alpha_composite(g, (int(0.5 * S - g.width / 2), int(1.0 * S - g.height + 0.02 * S)))
    die = outline(pad(fit(load('dieA'), 0.42 * S), 30), 12)
    img.alpha_composite(glow(0.2, 0.78, 0.12, (255, 230, 150), 0.6))
    img.alpha_composite(die, (int(-0.02 * S), int(0.56 * S)))
    return img


# ------------------------------------------------------------------ F · Cinder Colossus + zar
def icon_F():
    img = radial((255, 120, 30), (40, 8, 12), 0.5, 0.55, 0.9, 0.8)
    stars(img, 30, 15, (30, 90))
    c = outline(fit(load('bossCinderBust'), 1.12 * S), 12)
    img.alpha_composite(c, (int(0.5 * S - c.width / 2), int(1.0 * S - c.height + 0.05 * S)))
    speed_lines(img, 55, (-0.1, -0.15, 0.4, 0.25), 16, 31, a=(70, 170), w=(6, 14))
    img.alpha_composite(glow(0.2, 0.17, 0.13, (255, 240, 180), 0.75))
    die = outline(pad(fit(load('dieA'), 0.40 * S), 30), 12)
    img.alpha_composite(die, (int(-0.04 * S), int(-0.06 * S)))
    return img


# ------------------------------------------------------------------ C · Armanın canlısı
def icon_C():
    import app_icon as ai
    bg = radial((70, 110, 240), (10, 14, 60), 0.5, 0.42, 0.85, 0.9)
    stars(bg, 90, 7)
    cr, _ = ai.crest(S, 0.5, 0.515, 1.07, die_path=IN + 'dieC.png')
    bg.alpha_composite(cr)
    return bg


def rounded(im, size, r=0.2):
    im = im.resize((size, size), Image.LANCZOS)
    m = Image.new('L', (size * 4, size * 4), 0); ImageDraw.Draw(m).rounded_rectangle([0, 0, size * 4 - 1, size * 4 - 1], radius=int(size * 4 * r), fill=255)
    m = m.resize((size, size), Image.LANCZOS)
    o = Image.new('RGBA', (size, size), (0, 0, 0, 0)); o.paste(im, (0, 0), m); return o


def boards(icons):
    names = list(icons.keys())
    from PIL import ImageFont
    try:
        F = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', 30)
        f = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf', 22)
    except Exception:
        F = f = ImageFont.load_default()
    # 1) büyük + gerçek boylar, koyu ve açık zemin
    W, H = 1800, 360 * len(names)
    bd = Image.new('RGBA', (W, H), (255, 255, 255, 255)); dr = ImageDraw.Draw(bd)
    for i, n in enumerate(names):
        y = i * 360
        dr.rectangle([0, y, 900, y + 360], fill=(24, 26, 32)); dr.rectangle([900, y, W, y + 360], fill=(242, 242, 245))
        bd.alpha_composite(rounded(icons[n], 300), (30, y + 30))
        dr.text((345, y + 30), n, font=F, fill=(255, 255, 255))
        x = 345
        for s in (144, 96, 64, 48):
            bd.alpha_composite(rounded(icons[n], s), (x, y + 300 - s)); bd.alpha_composite(rounded(icons[n], s), (x + 900, y + 300 - s)); x += s + 30
    bd.convert('RGB').save(OUT + 'board_sizes.png')
    # 2) sahte keşfetme satırı: renkli yer tutucular arasında, 64 px (telefonda ~48–60 dp)
    rnd = random.Random(2)
    rows = []
    for n in names:
        row = Image.new('RGBA', (900, 150), (255, 255, 255, 255)); d = ImageDraw.Draw(row)
        pos = rnd.randint(1, 4)
        for k in range(6):
            x = 20 + k * 145
            if k == pos:
                row.alpha_composite(rounded(icons[n], 110), (x, 10))
            else:
                c1 = tuple(rnd.randint(40, 255) for _ in range(3)); c2 = tuple(rnd.randint(0, 200) for _ in range(3))
                tile = Image.new('RGBA', (440, 440), c1 + (255,)); td = ImageDraw.Draw(tile)
                td.ellipse([rnd.randint(40, 160), rnd.randint(40, 160), rnd.randint(260, 400), rnd.randint(260, 400)], fill=c2 + (255,))
                td.rectangle([rnd.randint(0, 200), rnd.randint(250, 350), rnd.randint(250, 440), 440], fill=tuple(rnd.randint(0, 255) for _ in range(3)) + (255,))
                row.alpha_composite(rounded(tile, 110), (x, 10))
            d.rounded_rectangle([x, 126, x + 90, 136], 4, fill=(200, 200, 205))
        rows.append((n, row))
    g = Image.new('RGBA', (1000, 175 * len(rows)), (255, 255, 255, 255)); gd = ImageDraw.Draw(g)
    for i, (n, row) in enumerate(rows):
        gd.text((10, i * 175 + 60), n[:1], font=F, fill=(40, 40, 40)); g.alpha_composite(row, (60, i * 175 + 10))
    g.convert('RGB').save(OUT + 'board_row.png')


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    if len(sys.argv) > 3 and sys.argv[3] == 'final':
        build_final(OUT); print('final done'); sys.exit(0)
    built = {}
    old = Image.open(IN + 'old.png').convert('RGBA').resize((S, S), Image.LANCZOS)
    for name, fn in (('A', icon_A), ('B', icon_B), ('C', icon_C), ('D', icon_D), ('D2', icon_D2), ('D2b', icon_D2b), ('D3', icon_D3), ('D2_v2', icon_D2_v2), ('D2_v3', icon_D2_v3), ('D2_v4', icon_D2_v4), ('D2_v5', icon_D2_v5), ('AD', icon_AD), ('E', icon_E), ('F', icon_F)):
        im = fn(); im.convert('RGB').resize((1024, 1024), Image.LANCZOS).save(OUT + 'icon_%s.png' % name); built[name] = im
        print(name, 'ok')
    icons = {'0 Mevcut': old, 'A Carpma': built['A'], 'AD Karma': built['AD'], 'D2-1 Mavi': built['D2b'], 'D2-2 Sicak': built['D2_v2'], 'D2-3 Yakin': built['D2_v3'], 'D2-4 Gece': built['D2_v4'], 'D2-5 Gece+': built['D2_v5']}
    boards(icons)
    print('done')
