"""Dice Bastion app icon (37, Adım 3, fikir B · Kale arması).
Girdi: Unity önizleme sahnesinde çekilmiş zar (die_icon_2048.png, saydam). Çıktı: mağaza ikonu + Android uyarlanır katmanlar.
python3 app_icon.py <die_png> <out_dir>
"""
import sys, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

DIE = sys.argv[1] if len(sys.argv) > 1 else 'die_icon_2048.png'
OUT = (sys.argv[2] if len(sys.argv) > 2 else 'final').rstrip('/') + '/'

AMBER_TOP = np.array([255, 200, 84]); AMBER_BOT = np.array([226, 128, 18]); AMBER_HOT = (255, 226, 150)
OUTLINE = (34, 16, 6)

def crest_poly(S, cx, cy, k):
    """Mazgallı kalkan; birim karede (0..1) tanımlı, (0.5, 0.5) etrafında k ile ölçeklenip (cx, cy)'ye taşınır."""
    hw, top, side_end, bt = 0.38, 0.07, 0.50, 0.95
    raw = []
    xl, xr = 0.5 - hw, 0.5 + hw
    mh = 0.075; n = 5; w = (xr - xl) / n
    for i in range(n):
        x0 = xl + i * w; x1 = x0 + w
        y = top if i % 2 == 0 else top + mh
        raw += [(x0, y), (x1, y)]
    raw.append((xr, side_end))
    p2 = (0.5, bt)
    for side in (1, -1):
        p0 = (xr, side_end) if side == 1 else (xl, side_end)
        p1 = (xr - 0.02, bt - 0.16) if side == 1 else (xl + 0.02, bt - 0.16)
        rng = range(1, 31) if side == 1 else range(29, -1, -1)
        for kk in rng:
            u = kk / 30
            raw.append(((1-u)**2*p0[0] + 2*(1-u)*u*p1[0] + u*u*p2[0], (1-u)**2*p0[1] + 2*(1-u)*u*p1[1] + u*u*p2[1]))
    return [((cx + (x - 0.5) * k) * S, (cy + (y - 0.5) * k) * S) for x, y in raw]

def poly_mask(S, pts):
    m = Image.new('L', (S, S), 0); ImageDraw.Draw(m).polygon(pts, fill=255); return np.array(m) > 127

def background(S, seed=7):
    yy, xx = np.mgrid[0:S, 0:S] / S
    d = np.clip(np.hypot(xx - 0.5, yy - 0.42) / 0.8, 0, 1)
    inner = np.array([70, 34, 125.]); outer = np.array([9, 11, 30.])
    img = inner[None, None, :] * (1 - d[..., None]) + outer[None, None, :] * d[..., None]
    for (bx, by, br, col, a) in [(0.15, 0.2, 0.22, (90, 60, 200), 0.24), (0.85, 0.8, 0.22, (170, 70, 220), 0.24)]:
        g = np.exp(-(((xx - bx) ** 2 + (yy - by) ** 2) / (2 * (br * 0.6) ** 2))) * a
        img = img * (1 - g[..., None]) + np.array(col)[None, None, :] * g[..., None]
    im = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).convert('RGBA')
    rnd = random.Random(seed); dr = ImageDraw.Draw(im)
    for _ in range(110):
        x, y = rnd.uniform(0, S), rnd.uniform(0, S); r = rnd.choice([1, 1.5, 1.5, 2, 2.5, 3.5]) * S / 1024
        dr.ellipse([x - r, y - r, x + r, y + r], fill=(235, 230, 255, rnd.randint(60, 200)))
    return im

def crest(S, cx=0.5, cy=0.5, k=1.0, die_path=DIE):
    """Saydam katman: ışıma + dış çizgi + kenar (eğimli) + panel + zar."""
    pts = crest_poly(S, cx, cy, k)
    m = poly_mask(S, pts)
    d_in = ndimage.distance_transform_edt(m)
    d_out = ndimage.distance_transform_edt(~m)
    RIM = 0.058 * S * k
    rgba = np.zeros((S, S, 4), np.float32)
    # ışıma (kalkanın arkasında kehribar)
    glow = ndimage.gaussian_filter(m.astype(np.float32), 0.05 * S * k)
    rgba[..., :3] = np.array([255, 150, 30.]); rgba[..., 3] = glow * 0.55 * 255
    # dış koyu çizgi (küçük boyda silüeti ayırır)
    OL = 0.011 * S * k
    ol = np.clip((OL - d_out) / 1.5, 0, 1) * (~m)
    a = ol
    rgba[..., :3] = rgba[..., :3] * (1 - a[..., None]) + np.array(OUTLINE)[None, None, :] * a[..., None]
    rgba[..., 3] = np.maximum(rgba[..., 3], a * 255)
    # kenar: yuvarlak profil, sol üstten ışık
    t = np.clip(d_in / RIM, 0, 1)
    h = np.where(d_in < RIM, np.sin(np.pi * t), 0) * RIM * 0.55
    gy, gx = np.gradient(ndimage.gaussian_filter(h, 1.2))
    nx, ny, nz = -gx, -gy, np.ones_like(h)
    nl = np.sqrt(nx ** 2 + ny ** 2 + nz ** 2); nx, ny, nz = nx / nl, ny / nl, nz / nl
    L = np.array([-0.45, -0.6, 0.66]); L = L / np.linalg.norm(L)
    diff = np.clip(nx * L[0] + ny * L[1] + nz * L[2], 0, 1)
    Hh = L + np.array([0, 0, 1.]); Hh = Hh / np.linalg.norm(Hh)
    spec = np.clip(nx * Hh[0] + ny * Hh[1] + nz * Hh[2], 0, 1) ** 40
    yy = np.mgrid[0:S, 0:S][0] / S
    vt = np.clip((yy - (cy - 0.45 * k)) / (0.9 * k), 0, 1)[..., None]
    base = AMBER_TOP[None, None, :] * (1 - vt) + AMBER_BOT[None, None, :] * vt
    rim_col = base * (0.45 + 0.75 * diff[..., None]) + 255 * 0.55 * spec[..., None]
    rim_a = (m & (d_in < RIM)).astype(np.float32)
    # kenar dış hattını yumuşat
    rim_a *= np.clip(d_in / 1.2, 0, 1)
    # panel: mor merkez → koyu lacivert, kenarın altında gölge
    PM = m & (d_in >= RIM)
    yy2, xx2 = np.mgrid[0:S, 0:S] / S
    pd = np.clip(np.hypot(xx2 - cx, yy2 - (cy - 0.03 * k)) / (0.42 * k), 0, 1)[..., None]
    panel = np.array([92, 58, 168.])[None, None, :] * (1 - pd) + np.array([22, 24, 44.])[None, None, :] * pd
    dp = d_in - RIM
    shade = 1 - 0.55 * np.exp(-np.clip(dp, 0, None) / (0.03 * S * k))
    panel = panel * shade[..., None]
    # panel dikişleri (istasyon plakaları)
    for fy in (0.36, 0.62):
        yl = (cy + (fy - 0.5) * k) * S
        band = np.exp(-((np.mgrid[0:S, 0:S][0] - yl) ** 2) / (2 * (0.0025 * S * k) ** 2))
        panel = panel * (1 - 0.35 * band[..., None])
    # kenarın içinde kehribar ışık şeridi
    strip = np.exp(-((dp - 0.022 * S * k) ** 2) / (2 * (0.004 * S * k) ** 2)) * PM
    strip_g = ndimage.gaussian_filter(strip, 0.006 * S * k) * 2.2
    panel = panel + np.array([255, 170, 50.])[None, None, :] * np.clip(strip + strip_g, 0, 1)[..., None] * 0.9
    # birleştir
    col = rgba[..., :3]
    pa = PM.astype(np.float32)
    col = col * (1 - pa[..., None]) + panel * pa[..., None]
    col = col * (1 - rim_a[..., None]) + rim_col * rim_a[..., None]
    alpha = np.maximum(rgba[..., 3] / 255, np.maximum(pa, rim_a))
    out = Image.fromarray(np.dstack([np.clip(col, 0, 255), alpha * 255]).astype(np.uint8), 'RGBA')
    # zar: gölgesi panelde, kendisi ortada
    die = Image.open(die_path).convert('RGBA'); die = die.crop(die.split()[3].getbbox())
    dw = int(0.62 * k * S); dh = int(die.height * dw / die.width)
    die = die.resize((dw, dh), Image.LANCZOS)
    pos = (int(cx * S - dw / 2), int((cy + 0.0 * k) * S - dh / 2))
    sh = Image.new('L', (S, S), 0); sh.paste(die.split()[3], (pos[0], pos[1] + int(0.035 * S * k)))
    sh = sh.filter(ImageFilter.GaussianBlur(0.02 * S * k))
    sh = Image.fromarray((np.array(sh) * 0.6 * m).astype(np.uint8))
    shadow = Image.new('RGBA', (S, S), (6, 3, 18, 255)); shadow.putalpha(sh)
    out.alpha_composite(shadow)
    # zarın arkasında mor ışıma
    out.alpha_composite(die, pos)
    return out, pts

def save(img, path, size, mode='RGBA'):
    img.resize((size, size), Image.LANCZOS).convert(mode).save(path, optimize=True)

if __name__ == '__main__':
    import os; os.makedirs(OUT, exist_ok=True)
    S = 2048
    # mağaza / varsayılan ikon
    bg = background(S)
    cr, _ = crest(S, 0.5, 0.5, 1.0)
    full = bg.copy(); full.alpha_composite(cr)
    save(full, OUT + 'AppIcon_1024.png', 1024, 'RGB')
    save(full, OUT + 'icon_512.png', 512, 'RGBA')
    # Android uyarlanır: 108 dp katman, görünen 72 dp, güvenli çember 66 dp (yarıçap 0.3056)
    k = 0.585
    fg, _ = crest(S, 0.5, 0.5, k)
    save(fg, OUT + 'AppIcon_Adaptive_Foreground.png', 432, 'RGBA')
    save(background(S, seed=11), OUT + 'AppIcon_Adaptive_Background.png', 432, 'RGB')
    # yuvarlak (eski başlatıcılar): tam ikonu çembere al
    rnd = full.resize((512, 512), Image.LANCZOS)
    cm = Image.new('L', (2048, 2048), 0); ImageDraw.Draw(cm).ellipse([0, 0, 2047, 2047], fill=255); cm = cm.resize((512, 512), Image.LANCZOS)
    r_img = Image.new('RGBA', (512, 512), (0, 0, 0, 0)); r_img.paste(rnd, (0, 0), cm)
    # çemberde köşeler kesilmesin diye kalkanı küçült
    small = background(S, seed=11); small.alpha_composite(crest(S, 0.5, 0.5, 0.80)[0])
    small = small.resize((512, 512), Image.LANCZOS)
    r_img = Image.new('RGBA', (512, 512), (0, 0, 0, 0)); r_img.paste(small, (0, 0), cm)
    r_img.save(OUT + 'AppIcon_Round.png', optimize=True)
    lm = Image.new('L', (2048, 2048), 0); ImageDraw.Draw(lm).rounded_rectangle([0, 0, 2047, 2047], radius=int(2048 * 0.18), fill=255); lm = lm.resize((512, 512), Image.LANCZOS)
    full512 = full.resize((512, 512), Image.LANCZOS); l_img = Image.new('RGBA', (512, 512), (0, 0, 0, 0)); l_img.paste(full512, (0, 0), lm)
    l_img.save(OUT + 'AppIcon_Legacy.png', optimize=True)
    print('done')
