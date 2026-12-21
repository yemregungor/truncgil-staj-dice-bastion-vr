"""Dice Bastion mağaza ekran görüntüleri (66): 37'nin store_screenshots.py düzeni; 7 görüntü, EN + TR; tablet seti yazısız."""
import sys, os, numpy as np
sys.path.insert(0, '/home/claude/store/tools')
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import logo as LG
from scipy import ndimage
F = '/home/claude/store/tools/ChakraPetch-Bold.ttf'
RAW = '/home/claude/store/raw/'; OUT = '/home/claude/store/out/'
W, H = 1080, 1920
SHOTS = ['01_aim', '02_fx', '03_draft', '04_boss', '05_faces', '06_planets', '07_endless']
CAP = {
 'en': ['Throw dice. Crush the horde.', 'Every face is a power', 'Build your dice every wave', 'Topple giant bosses', 'Level up your faces', 'Defend 5 planets', 'Set records in endless mode'],
 'tr': ['Zarı fırlat, sürüyü ez', 'Her yüz bir güç', 'Her dalgada zarını kur', "Dev boss'ları devir", 'Yüzlerini yükselt', '5 gezegeni savun', 'Sonsuz modda rekor kır'],
}

def text_layer(text, size, maxw):
    f = ImageFont.truetype(F, size)
    words = text.split(' ')
    if f.getlength(text) <= maxw or len(words) == 1:
        lines = [text]
    else:
        best = None
        for k in range(1, len(words)):
            a, b = ' '.join(words[:k]), ' '.join(words[k:])
            wmax = max(f.getlength(a), f.getlength(b))
            if best is None or wmax < best[0]: best = (wmax, [a, b])
        lines = best[1]
    lh = int(size * 1.12); pad = int(size * 0.2)
    Wt = int(max(f.getlength(l) for l in lines)) + pad * 2; Ht = lh * len(lines) + pad * 2
    m = Image.new('L', (Wt, Ht), 0); d = ImageDraw.Draw(m)
    for i, l in enumerate(lines):
        d.text(((Wt - f.getlength(l)) / 2, pad + i * lh), l, font=f, fill=255)
    mm = np.array(m) > 127
    d_out = ndimage.distance_transform_edt(~mm); d_in = ndimage.distance_transform_edt(mm)
    h, w = mm.shape
    t = np.linspace(0, 1, h)[:, None, None]
    col = np.array([255, 222, 140.]) * (1 - t) + np.array([246, 152, 32.]) * t
    col = np.broadcast_to(col, (h, w, 3)).copy()
    ow = size * 0.075
    a_fill = np.clip(d_in / 1.2, 0, 1) * mm
    a_out = np.clip((ow - d_out) / 1.5, 0, 1) * (~mm)
    outline = np.array([30, 14, 6.])
    rgb = col * a_fill[..., None] + outline * a_out[..., None]
    alpha = np.maximum(a_fill, a_out)
    rgb = np.where(alpha[..., None] > 0, rgb / np.maximum(alpha[..., None], 1e-6), 0)
    return Image.fromarray(np.dstack([np.clip(rgb, 0, 255), alpha * 255]).astype(np.uint8), 'RGBA'), len(lines)

def rounded_mask(w, h, r):
    m = Image.new('L', (w * 3, h * 3), 0); ImageDraw.Draw(m).rounded_rectangle([0, 0, w * 3 - 1, h * 3 - 1], radius=r * 3, fill=255)
    return m.resize((w, h), Image.LANCZOS)

BG = None
def background():
    global BG
    if BG is None: BG = LG.boot_background(W, H, seed=41).convert('RGBA')
    return BG.copy()

def compose(lang, idx):
    img = background()
    top_h = 300; bottom = 40
    ch = H - top_h - bottom; cw = int(1080 * ch / 1920)
    shot = Image.open(RAW + lang + '/' + SHOTS[idx] + '.png').convert('RGB').resize((cw, ch), Image.LANCZOS)
    x0 = (W - cw) // 2; y0 = top_h; r = 34
    sh = Image.new('L', (W, H), 0); ImageDraw.Draw(sh).rounded_rectangle([x0, y0 + 14, x0 + cw, y0 + ch + 14], radius=r, fill=200)
    sh = sh.filter(ImageFilter.GaussianBlur(26)); s = Image.new('RGBA', (W, H), (0, 0, 0, 255)); s.putalpha(sh); img.alpha_composite(s)
    gl = Image.new('L', (W, H), 0); ImageDraw.Draw(gl).rounded_rectangle([x0 - 6, y0 - 6, x0 + cw + 6, y0 + ch + 6], radius=r + 6, outline=255, width=10)
    gl = gl.filter(ImageFilter.GaussianBlur(16)).point(lambda v: v * 6 // 10); g = Image.new('RGBA', (W, H), (255, 160, 40, 255)); g.putalpha(gl); img.alpha_composite(g)
    card = Image.new('RGBA', (cw, ch)); card.paste(shot, (0, 0)); card.putalpha(rounded_mask(cw, ch, r))
    img.alpha_composite(card, (x0, y0))
    bd = Image.new('RGBA', (W, H), (0, 0, 0, 0)); ImageDraw.Draw(bd).rounded_rectangle([x0, y0, x0 + cw - 1, y0 + ch - 1], radius=r, outline=(255, 184, 64, 255), width=5)
    img.alpha_composite(bd)
    txt = None
    for size in (96, 90, 84, 80):
        if ImageFont.truetype(F, size).getlength(CAP[lang][idx]) <= 960: txt, n = text_layer(CAP[lang][idx], size, 960); break
    if txt is None: txt, n = text_layer(CAP[lang][idx], 88, 960)
    tsh = Image.new('RGBA', txt.size, (0, 0, 0, 255)); tsh.putalpha(txt.split()[3].filter(ImageFilter.GaussianBlur(10)).point(lambda v: v * 7 // 10))
    tx = (W - txt.width) // 2; ty = (top_h - txt.height) // 2 + 4
    img.alpha_composite(tsh, (tx, ty + 6)); img.alpha_composite(txt, (tx, ty))
    return img.convert('RGB')

if __name__ == '__main__':
    for lang, folder in (('en', 'en-US'), ('tr', 'tr-TR')):
        os.makedirs(OUT + folder, exist_ok=True); os.makedirs(OUT + folder + '/tablet', exist_ok=True)
        for i in range(len(SHOTS)):
            compose(lang, i).save(OUT + folder + '/screenshot_%d.png' % (i + 1), optimize=True)
            # tablet: yazısız, 9:16, en az 1080 px (Play: büyük ekranlarda ek metin olmasın)
            Image.open(RAW + lang + '/' + SHOTS[i] + '.png').convert('RGB').save(OUT + folder + '/tablet/tablet_%d.png' % (i + 1), optimize=True)
        print(lang, 'ok')
