#!/usr/bin/env python3
"""Dice Bastion — kısa dikey tanıtım videosu kurgusu (67).

Ham Unity Recorder kaydını (1080x1920, 60 fps) alır; üstüne:
  - başlık yazısı (Chakra Petch, koyu yarı saydam kutu, TikTok güvenli alanında),
  - dokunma işareti (zar elden fırlatılırken parmak kaydırması),
  - sonda bitiş kartı (ikon + "DICE BASTION" + "Out now on Google Play"),
ekler; sesi oyunun kendi sesiyle bırakır (loudnorm -14 LUFS).

Kullanım: python3 make_clip.py config.json
"""
import json, math, subprocess, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

W, H, FPS = 1080, 1920, 60
HERE = sys.path[0]
BOLD = f"{HERE}/ChakraPetch-Bold.ttf"
SEMI = f"{HERE}/ChakraPetch-SemiBold.ttf"


def ease(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def text_box(draw, cx, y, text, font, pad=(34, 18), fill=(255, 255, 255, 255), box=(10, 12, 28, 200), outline=(255, 196, 64, 255)):
    l, t, r, b = draw.textbbox((0, 0), text, font=font)
    tw, th = r - l, b - t
    x0, y0 = cx - tw / 2 - pad[0], y
    x1, y1 = cx + tw / 2 + pad[0], y + th + 2 * pad[1]
    draw.rounded_rectangle([x0, y0, x1, y1], radius=22, fill=box, outline=outline, width=4)
    draw.text((cx - tw / 2 - l, y + pad[1] - t), text, font=font, fill=fill)
    return y1


def caption_layer(lines, size):
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    font = ImageFont.truetype(BOLD, size)
    y = 300
    for ln in lines:
        y = text_box(d, W / 2, y, ln, font) + 16
    return img


def end_card(icon_path, title, sub, sub2=None):
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    icon = Image.open(icon_path).convert("RGBA").resize((300, 300), Image.LANCZOS)
    mask = Image.new("L", (300, 300), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, 299, 299], radius=64, fill=255)
    iy = 560
    img.paste(icon, ((W - 300) // 2, iy), mask)
    ft = ImageFont.truetype(BOLD, 112)
    fs = ImageFont.truetype(SEMI, 56)
    for txt, f, y, col in [(title, ft, iy + 340, (255, 255, 255, 255)), (sub, fs, iy + 490, (255, 196, 64, 255))] + ([(sub2, fs, iy + 570, (220, 225, 240, 255))] if sub2 else []):
        l, t, r, b = d.textbbox((0, 0), txt, font=f)
        d.text(((W - (r - l)) / 2 - l, y - t), txt, font=f, fill=col, stroke_width=3, stroke_fill=(10, 12, 28, 255))
    return img


def finger(draw, x0, y0, x1, y1, u, alpha):
    # u: 0..1 kaydırma ilerlemesi
    x = x0 + (x1 - x0) * ease(u)
    y = y0 + (y1 - y0) * ease(u)
    a = int(255 * alpha)
    # iz
    steps = 10
    for k in range(steps):
        uu = ease(u) * k / steps
        tx, ty = x0 + (x1 - x0) * uu, y0 + (y1 - y0) * uu
        r = 10 + 16 * k / steps
        draw.ellipse([tx - r, ty - r, tx + r, ty + r], fill=(255, 255, 255, int(a * 0.25 * k / steps)))
    draw.ellipse([x - 46, y - 46, x + 46, y + 46], fill=(255, 255, 255, int(a * 0.55)), outline=(255, 255, 255, a), width=6)


def main(cfg_path):
    cfg = json.load(open(cfg_path))
    src, out = cfg["src"], cfg["out"]
    t_start, t_end = cfg["start"], cfg["end"]          # kaynak saniyeleri
    card_at = cfg.get("card_at", t_end - 1.6)            # bitiş kartının başladığı kaynak saniyesi
    events = json.load(open(cfg["events"])) if cfg.get("events") else []
    cap = caption_layer(cfg["caption"], cfg.get("caption_size", 74))
    card = end_card(f"{HERE}/icon.png", cfg.get("title", "DICE BASTION"), cfg.get("card_sub", "Out now on Google Play"), cfg.get("card_sub2"))
    n = int(round((t_end - t_start) * FPS))
    dec = subprocess.Popen(["ffmpeg", "-v", "error", "-ss", f"{t_start:.3f}", "-i", src, "-frames:v", str(n), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], stdout=subprocess.PIPE)
    enc = subprocess.Popen(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-",
                            "-ss", f"{t_start:.3f}", "-t", f"{t_end - t_start:.3f}", "-i", src,
                            "-map", "0:v", "-map", "1:a", "-c:v", "libx264", "-preset", "slow", "-crf", "18", "-pix_fmt", "yuv420p", "-profile:v", "high",
                            "-af", f"loudnorm=I=-14:TP=-1.0:LRA=11,afade=t=out:st={t_end - t_start - 0.6:.3f}:d=0.6",
                            "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", "-shortest", out], stdin=subprocess.PIPE)
    fsize = W * H * 3
    for i in range(n):
        raw = dec.stdout.read(fsize)
        if len(raw) < fsize:
            break
        t = t_start + i / FPS                     # kaynak zamanı
        frame = Image.frombytes("RGB", (W, H), raw).convert("RGBA")
        # bitiş kartı: arka plan bulanık + koyu
        if t >= card_at:
            k = ease((t - card_at) / 0.35)
            blur = frame.filter(ImageFilter.GaussianBlur(18 * k))
            dark = Image.new("RGBA", (W, H), (8, 10, 24, int(185 * k)))
            frame = Image.alpha_composite(blur, dark)
            c = card.copy()
            c.putalpha(c.getchannel("A").point(lambda v: int(v * k)))
            frame = Image.alpha_composite(frame, c)
        else:
            over = Image.new("RGBA", (W, H), (0, 0, 0, 0))
            d = ImageDraw.Draw(over)
            for e in events:
                te = e["t"] + cfg.get("event_offset", 0.0)
                lead = 0.22
                if te - lead <= t <= te + 0.18:
                    x0, y0 = e["vx"] * W, (1 - e["vy"]) * H
                    x1, y1 = e["tx"] * W, (1 - e["ty"]) * H
                    # parmak ~260 px yol alır, hedef yönünde
                    dx, dy = x1 - x0, y1 - y0
                    L = math.hypot(dx, dy) or 1
                    x1, y1 = x0 + dx / L * 260, y0 + dy / L * 260
                    u = (t - (te - lead)) / lead
                    alpha = 1.0 if t <= te else 1 - (t - te) / 0.18
                    finger(d, x0, y0, x1, y1, min(u, 1.0), max(0.0, alpha))
            frame = Image.alpha_composite(frame, over)
            ca = ease((t - t_start) / 0.25) if cfg.get("caption_fade", True) else 1.0
            c = cap.copy()
            c.putalpha(c.getchannel("A").point(lambda v: int(v * ca)))
            frame = Image.alpha_composite(frame, c)
        enc.stdin.write(frame.convert("RGB").tobytes())
    enc.stdin.close()
    enc.wait()
    dec.wait()
    print("ok", out)


if __name__ == "__main__":
    main(sys.argv[1])
