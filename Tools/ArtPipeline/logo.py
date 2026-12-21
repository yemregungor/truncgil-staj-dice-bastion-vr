"""Dice Bastion logosu (arma + yazı) ve yükleme ekranı taslağı (37, Adım 4)."""
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
sys.argv = [sys.argv[0], 'die_icon_2048.png', 'final']
import app_icon as A
F = '/mnt/user-data/uploads/DiceSiege/Assets/_Project/UI/Fonts/ChakraPetch-Bold.ttf'

def wordmark(text, size, spacing=0.04, top=(255, 214, 110), bot=(230, 130, 20), outline=(34, 16, 6), ow=0.07):
    f = ImageFont.truetype(F, size)
    # harf aralıklı yazı maskesi
    widths = [f.getlength(c) for c in text]; sp = size * spacing
    W = int(sum(widths) + sp * (len(text) - 1) + size); H = int(size * 1.5)
    m = Image.new('L', (W, H), 0); d = ImageDraw.Draw(m); x = size / 2
    for c, w in zip(text, widths):
        d.text((x, size * 0.15), c, font=f, fill=255); x += w + sp
    bb = m.getbbox(); pad = int(size * ow) + 4
    m = m.crop((bb[0] - pad, bb[1] - pad, bb[2] + pad, bb[3] + pad))
    mm = np.array(m) > 127
    from scipy import ndimage
    d_out = ndimage.distance_transform_edt(~mm); d_in = ndimage.distance_transform_edt(mm)
    h, w = mm.shape
    t = np.linspace(0, 1, h)[:, None]
    col = np.array(top)[None, None, :] * (1 - t[..., None]) + np.array(bot)[None, None, :] * t[..., None]
    col = np.broadcast_to(col, (h, w, 3)).copy()
    # üst kenarda ince parlak çizgi (kabartma hissi)
    gy = np.gradient(ndimage.gaussian_filter(d_in.clip(0, size * 0.05), 1.5))[0]
    col += np.clip(gy, 0, None)[..., None] * 140
    a_fill = np.clip(d_in / 1.2, 0, 1) * mm
    a_out = np.clip((size * ow - d_out) / 1.5, 0, 1) * (~mm)
    rgb = col * a_fill[..., None] + np.array(outline)[None, None, :] * a_out[..., None]
    alpha = np.maximum(a_fill, a_out)
    rgb = np.where(alpha[..., None] > 0, rgb / np.maximum(alpha[..., None], 1e-6), 0)
    img = Image.fromarray(np.dstack([np.clip(rgb, 0, 255), alpha * 255]).astype(np.uint8), 'RGBA')
    return img

def logo(width=1600):
    S = 2048
    cr, pts = A.crest(S, 0.5, 0.5, 1.0)
    cr = cr.crop(cr.getbbox())
    w1 = wordmark('DICE', 260, spacing=0.30, top=(255, 236, 190), bot=(255, 196, 90))
    w2 = wordmark('BASTION', 420, spacing=0.05)
    cw = int(w2.width * 0.62); cr = cr.resize((cw, int(cr.height * cw / cr.width)), Image.LANCZOS)
    W = max(cr.width, w2.width) + 40; H = cr.height + w1.height + w2.height - 40
    out = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    out.alpha_composite(cr, ((W - cr.width) // 2, 0))
    y = cr.height - int(w1.height * 0.35)
    out.alpha_composite(w1, ((W - w1.width) // 2, y)); y += w1.height - int(w2.height * 0.12)
    out.alpha_composite(w2, ((W - w2.width) // 2, y))
    out = out.crop(out.getbbox())
    return out.resize((width, int(out.height * width / out.width)), Image.LANCZOS)

def loading_mock(W=1080, H=2400, progress=0.62):
    S = 2400
    bg = A.background(S, seed=23).crop(((S - int(S * W / H)) // 2, 0, (S + int(S * W / H)) // 2, S)).resize((W, H), Image.LANCZOS)
    lg = logo(int(W * 0.78))
    bg.alpha_composite(lg, ((W - lg.width) // 2, int(H * 0.42 - lg.height / 2)))
    d = ImageDraw.Draw(bg)
    bw, bh = int(W * 0.62), 26; bx = (W - bw) // 2; by = int(H * 0.82)
    d.rounded_rectangle([bx - 6, by - 6, bx + bw + 6, by + bh + 6], radius=8, fill=(20, 18, 36, 230), outline=(120, 90, 40, 255), width=3)
    fw = int(bw * progress)
    g = Image.new('RGBA', (fw, bh)); gd = ImageDraw.Draw(g)
    for x in range(fw): gd.line([x, 0, x, bh], fill=(255, int(150 + 60 * x / max(fw, 1)), 40, 255))
    bg.alpha_composite(g, (bx, by))
    glow = Image.new('L', (W, H), 0); ImageDraw.Draw(glow).rectangle([bx, by, bx + fw, by + bh], fill=200)
    glow = glow.filter(ImageFilter.GaussianBlur(14)); gl = Image.new('RGBA', (W, H), (255, 160, 40, 255)); gl.putalpha(glow.point(lambda v: v // 2))
    bg.alpha_composite(gl)
    return bg

if __name__ == '__main__':
    lg = logo(1600); lg.save('final/Logo_DiceBastion.png', optimize=True)
    m = loading_mock(); m.convert('RGB').save('final/loading_mock.png')
    print(lg.size)

def boot_background(W=1080, H=2400, seed=23):
    import random
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    xx /= W; yy /= H
    # en-boy oranını hesaba kat: merkez logonun yeri (0.5, 0.42)
    dx = (xx - 0.5) * W / H; dy = yy - 0.42
    d = np.clip(np.hypot(dx, dy) / 0.62, 0, 1)
    inner = np.array([70, 34, 125.]); outer = np.array([9, 11, 30.])
    img = inner[None, None, :] * (1 - d[..., None]) + outer[None, None, :] * d[..., None]
    for (bx, by, br, col, a) in [(0.1, 0.12, 0.18, (90, 60, 200), 0.22), (0.9, 0.85, 0.2, (170, 70, 220), 0.22)]:
        g = np.exp(-((((xx - bx) * W / H) ** 2 + (yy - by) ** 2) / (2 * (br * 0.6) ** 2))) * a
        img = img * (1 - g[..., None]) + np.array(col)[None, None, :] * g[..., None]
    im = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).convert('RGBA')
    rnd = random.Random(seed); dr = ImageDraw.Draw(im)
    for _ in range(170):
        x, y = rnd.uniform(0, W), rnd.uniform(0, H); r = rnd.choice([1, 1.2, 1.5, 1.5, 2, 2.6])
        dr.ellipse([x - r, y - r, x + r, y + r], fill=(235, 230, 255, rnd.randint(60, 200)))
    return im.convert('RGB')

def boot_assets(out='final/'):
    boot_background().save(out + 'T_BootBackground.png', optimize=True)
    lg = Image.open(out + 'Logo_DiceBastion.png'); lg = lg.resize((1024, int(lg.height * 1024 / lg.width)), Image.LANCZOS)
    lg.save(out + 'T_BootLogo.png', optimize=True)
    print('boot assets', lg.size)
