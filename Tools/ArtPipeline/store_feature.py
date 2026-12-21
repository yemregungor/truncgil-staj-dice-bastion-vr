"""Öne çıkan görsel 1024 × 500 (37, Adım 5): solda logo, sağda oynanıştan kesit (yazısız, dilden bağımsız)."""
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFilter
sys.path.insert(0, '/home/claude/icon'); sys.argv = [sys.argv[0], '/home/claude/icon/die_icon_2048.png', '/home/claude/icon/final']
import logo as LG
W, H = 1024, 500
S = 2  # çalışma ölçeği
bg = LG.boot_background(W * S, H * S, seed=57).convert('RGBA')
# oynanış kesiti (efektler + zarlar)
raw = Image.open('/home/claude/store/raw/en/02_effect_multi_12.png').convert('RGBA')
cx, cy = 560, 1150; cw, ch = 820, 640
crop = raw.crop((cx - cw // 2, cy - ch // 2, cx + cw // 2, cy + ch // 2))
gw, gh = int(660 * S), int(H * S)
crop = crop.resize((gw, int(crop.height * gw / crop.width)), Image.LANCZOS)
top = (crop.height - gh) // 2; crop = crop.crop((0, top, gw, top + gh))
# soldan yumuşak geçiş + üst / alt kararma
m = np.ones((gh, gw), np.float32)
x = np.linspace(0, 1, gw)[None, :]; m *= np.clip((x - 0.0) / 0.38, 0, 1) ** 1.4
y = np.linspace(0, 1, gh)[:, None]; m *= np.clip(np.minimum(y, 1 - y) / 0.12, 0, 1) ** 0.8
a = Image.fromarray((m * 255).astype(np.uint8))
crop.putalpha(a)
bg.alpha_composite(crop, (W * S - gw, 0))
# logonun arkasında kehribar ışıma
gl = Image.new('L', (W * S, H * S), 0); ImageDraw.Draw(gl).ellipse([60 * S, 40 * S, 500 * S, 460 * S], fill=170)
gl = gl.filter(ImageFilter.GaussianBlur(70 * S)); g = Image.new('RGBA', (W * S, H * S), (255, 150, 40, 255)); g.putalpha(gl.point(lambda v: v * 6 // 10)); bg.alpha_composite(g)
lg = Image.open('/home/claude/icon/final/Logo_DiceBastion.png').convert('RGBA')
lh = int(430 * S); lw = int(lg.width * lh / lg.height)
lg = lg.resize((lw, lh), Image.LANCZOS)
lx = int(290 * S - lw / 2); ly = int((H * S - lh) / 2)
sh = Image.new('RGBA', lg.size, (0, 0, 0, 255)); sh.putalpha(lg.split()[3].filter(ImageFilter.GaussianBlur(14 * S)).point(lambda v: v * 6 // 10))
bg.alpha_composite(sh, (lx, ly + 8 * S)); bg.alpha_composite(lg, (lx, ly))
out = bg.convert('RGB').resize((W, H), Image.LANCZOS)
out.save('/home/claude/store/out/feature_graphic_1024x500.png', optimize=True)
print(out.size, out.mode)
