#!/usr/bin/env python3
"""Dice Bastion — çok parçalı dikey tanıtım videosu (67, Video 1 v2).

config.json: {"out": ..., "segments": [ {src, a, b, slow?, zoom?, flash?, captions[], fingers?, events?, card?}, ... ]}
Zamanlar kaynak saniyesi. Her parça kare kare PIL ile işlenir (yavaşlatma = kare tekrarı, yakınlaşma, beyaz
parlama, yazılar, parmak işareti, bitiş kartı); ses aynı aralıktan, yavaşlatılan kısım atempo ile.
Sonra parçalar uç uca eklenir, ses -14 LUFS'e getirilir.
"""
import json, math, os, subprocess, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

W, H, FPS = 1080, 1920, 60
HERE = sys.path[0]
BOLD = f"{HERE}/ChakraPetch-Bold.ttf"
SEMI = f"{HERE}/ChakraPetch-SemiBold.ttf"
YELLOW = (255, 196, 64, 255)
INK = (10, 12, 28, 255)


def ease(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


_font_cache = {}
_vig = None
def font(path, size):
    k = (path, size)
    if k not in _font_cache:
        _font_cache[k] = ImageFont.truetype(path, size)
    return _font_cache[k]


def draw_caption(img, c, alpha, pop):
    """c: {text, y, size, style: box|big|tag}"""
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    style = c.get("style", "box")
    size = int(c.get("size", 74) * (1.0 + 0.18 * (1 - pop)))
    f = font(BOLD, size)
    text = c["text"]
    l, t, r, b = d.textbbox((0, 0), text, font=f, stroke_width=0)
    tw, th = r - l, b - t
    cx, y = W / 2, c.get("y", 300)
    if style == "box":
        pad = (34, 18)
        d.rounded_rectangle([cx - tw / 2 - pad[0], y, cx + tw / 2 + pad[0], y + th + 2 * pad[1]], radius=22,
                            fill=(10, 12, 28, 205), outline=YELLOW, width=4)
        d.text((cx - tw / 2 - l, y + pad[1] - t), text, font=f, fill=(255, 255, 255, 255))
    elif style == "big":
        col = tuple(c.get("color", YELLOW))
        d.text((cx - tw / 2 - l, y - t), text, font=f, fill=col, stroke_width=max(6, size // 12), stroke_fill=INK)
    elif style == "white":
        d.text((cx - tw / 2 - l, y - t), text, font=f, fill=(255, 255, 255, 255), stroke_width=max(5, size // 14), stroke_fill=INK)
    if alpha < 1:
        layer.putalpha(layer.getchannel("A").point(lambda v: int(v * alpha)))
    return Image.alpha_composite(img, layer)


def finger(d, x0, y0, x1, y1, u, alpha, tap=False):
    a = int(255 * max(0.0, min(1.0, alpha)))
    x = x0 + (x1 - x0) * ease(u)
    y = y0 + (y1 - y0) * ease(u)
    for k in range(10):
        uu = ease(u) * k / 10
        tx, ty = x0 + (x1 - x0) * uu, y0 + (y1 - y0) * uu
        r = 10 + 16 * k / 10
        d.ellipse([tx - r, ty - r, tx + r, ty + r], fill=(255, 255, 255, int(a * 0.25 * k / 10)))
    R = 46 if not tap else 46 - 10 * math.sin(min(u, 1) * math.pi)
    d.ellipse([x - R, y - R, x + R, y + R], fill=(255, 255, 255, int(a * 0.55)), outline=(255, 255, 255, a), width=6)


def end_card(lines):
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    icon = Image.open(f"{HERE}/icon.png").convert("RGBA").resize((320, 320), Image.LANCZOS)
    mask = Image.new("L", (320, 320), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, 319, 319], radius=68, fill=255)
    iy = 470
    img.paste(icon, ((W - 320) // 2, iy), mask)
    y = iy + 360
    for txt, path, size, col, gap in lines:
        f = font(path, size)
        l, t, r, b = d.textbbox((0, 0), txt, font=f)
        d.text(((W - (r - l)) / 2 - l, y - t), txt, font=f, fill=tuple(col), stroke_width=3, stroke_fill=INK)
        y += (b - t) + gap
    return img


def build_cta_button(img, text, y, k):
    d = ImageDraw.Draw(img)
    f = font(BOLD, 64)
    l, t, r, b = d.textbbox((0, 0), text, font=f)
    tw, th = r - l, b - t
    s = 1.0 + 0.04 * math.sin(k * math.pi * 2)
    bw, bh = (tw + 120) * s, (th + 60) * s
    x0, y0 = (W - bw) / 2, y
    d.rounded_rectangle([x0, y0, x0 + bw, y0 + bh], radius=36, fill=YELLOW, outline=INK, width=5)
    d.text(((W - tw) / 2 - l, y0 + (bh - th) / 2 - t), text, font=f, fill=INK)


def time_map(seg):
    """Çıktı karelerini kaynak zamanına eşler (yavaşlatma dahil). Döner: [(src_t, out_t)]."""
    a, b = seg["a"], seg["b"]
    slow = seg.get("slow")  # [s0, s1, factor]
    out = []
    t = a
    ot = 0.0
    step = 1.0 / FPS
    while t < b - 1e-6:
        out.append((t, ot))
        f = 1.0
        if slow and slow[0] <= t < slow[1]:
            f = slow[2]
        t += step * f
        ot += step
    return out


def render_segment(seg, idx, workdir):
    src = seg["src"]
    tm = time_map(seg)
    # kaynak kareleri a..b aralığında oku
    a, b = seg["a"], seg["b"]
    n_src = int(math.ceil((b - a) * FPS)) + 2
    dec = subprocess.Popen(["ffmpeg", "-v", "error", "-ss", f"{a:.4f}", "-i", src, "-frames:v", str(n_src),
                            "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], stdout=subprocess.PIPE)
    frames = []
    fs = W * H * 3
    while True:
        raw = dec.stdout.read(fs)
        if len(raw) < fs:
            break
        frames.append(raw)
    dec.wait()
    vout = f"{workdir}/seg{idx:02d}_v.mp4"
    enc = subprocess.Popen(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}",
                            "-r", str(FPS), "-i", "-", "-c:v", "libx264", "-preset", "medium", "-crf", "17",
                            "-pix_fmt", "yuv420p", vout], stdin=subprocess.PIPE)
    events = json.load(open(seg["events"])) if seg.get("events") else []
    card = None
    if seg.get("card"):
        card = end_card(seg["card"]["lines"])
    for (st, ot) in tm:
        fi = min(len(frames) - 1, int(round((st - a) * FPS)))
        img = Image.frombytes("RGB", (W, H), frames[fi]).convert("RGBA")
        # yakınlaşma (punch-in)
        z = seg.get("zoom")
        if z:
            zt, peak = z[0], z[1]
            cx, cy = z[2] if len(z) > 2 else (W / 2, H / 2)
            if st >= zt:
                k = (st - zt)
                s = 1 + (peak - 1) * (ease(k / 0.12) if k < 0.12 else 1 - ease((k - 0.12) / 0.7))
                if s > 1.001:
                    nw, nh = int(W * s), int(H * s)
                    big = img.resize((nw, nh), Image.BILINEAR)
                    x0 = int(min(max(cx * s - W / 2, 0), nw - W))
                    y0 = int(min(max(cy * s - H / 2, 0), nh - H))
                    img = big.crop((x0, y0, x0 + W, y0 + H))
        # parmak
        over = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(over)
        for e in events:
            te, lead = e["t"], 0.22
            if te - lead <= st <= te + 0.18:
                x0, y0 = e["vx"] * W, (1 - e["vy"]) * H
                x1, y1 = e["tx"] * W, (1 - e["ty"]) * H
                dx, dy = x1 - x0, y1 - y0
                L = math.hypot(dx, dy) or 1
                x1, y1 = x0 + dx / L * 260, y0 + dy / L * 260
                u = (st - (te - lead)) / lead
                al = 1.0 if st <= te else 1 - (st - te) / 0.18
                finger(d, x0, y0, x1, y1, min(u, 1.0), al)
        for fg in seg.get("fingers", []):
            if fg["t0"] - 0.12 <= st <= fg["t1"] + 0.2:
                u = (st - fg["t0"]) / max(0.01, fg["t1"] - fg["t0"])
                al = ease((st - (fg["t0"] - 0.12)) / 0.12) if st < fg["t0"] else (1.0 if st <= fg["t1"] else 1 - (st - fg["t1"]) / 0.2)
                finger(d, fg["x0"], fg["y0"], fg["x1"], fg["y1"], max(0.0, min(u, 1.0)), al, tap=fg.get("tap", False))
        img = Image.alpha_composite(img, over)
        # tehlike: kırmızı kenar nabzı (çıktı zamanı)
        vg = seg.get("vignette")
        if vg and vg[0] <= ot <= vg[1]:
            global _vig
            if _vig is None:
                yy, xx = [v for v in __import__("numpy").mgrid[0:H, 0:W]]
                np = __import__("numpy")
                dx = np.minimum(xx, W - 1 - xx) / (W * 0.22)
                dy = np.minimum(yy, H - 1 - yy) / (H * 0.16)
                m = np.clip(1 - np.minimum(dx, dy), 0, 1) ** 1.6
                _vig = Image.fromarray((m * 255).astype("uint8"), "L")
            k = (ot - vg[0])
            puls = 0.55 + 0.45 * math.sin(k * math.pi * 2 * 1.6)
            fade = min(1.0, (vg[1] - ot) / 0.15)
            va = max(0.0, puls * fade) * (vg[2] if len(vg) > 2 else 0.75)
            lay = Image.new("RGBA", (W, H), (230, 30, 40, 255))
            lay.putalpha(_vig.point(lambda v: int(v * va)))
            img = Image.alpha_composite(img, lay)
        # parlama
        for ft in seg.get("flash", []):
            k = (st - ft) / 0.12
            if 0 <= k <= 1:
                fl = Image.new("RGBA", (W, H), (255, 255, 255, int(110 * (1 - k))))
                img = Image.alpha_composite(img, fl)
        # bitiş kartı
        if card is not None and ot >= seg["card"].get("t0", 0.0):
            k = ease((ot - seg["card"].get("t0", 0.0)) / 0.35)
            blur = img.filter(ImageFilter.GaussianBlur(16 * k))
            img = Image.alpha_composite(blur, Image.new("RGBA", (W, H), (8, 10, 24, int(190 * k))))
            c = card.copy()
            c.putalpha(c.getchannel("A").point(lambda v: int(v * k)))
            img = Image.alpha_composite(img, c)
            if seg["card"].get("button"):
                build_cta_button(img, seg["card"]["button"], seg["card"].get("button_y", 1330), (ot - seg["card"].get("t0", 0.0)) / 0.8)
        # yazılar (çıktı zamanına göre)
        for c in seg.get("captions", []):
            t0, t1 = c.get("t0", 0), c.get("t1", 1e9)
            if t0 <= ot <= t1:
                pop = ease((ot - t0) / 0.14)
                al = min(ease((ot - t0) / 0.1), ease((t1 - ot) / 0.12) if t1 < 1e8 else 1.0)
                img = draw_caption(img, c, al, pop)
        enc.stdin.write(img.convert("RGB").tobytes())
    enc.stdin.close()
    enc.wait()
    dur = len(tm) / FPS
    # ses
    aout = f"{workdir}/seg{idx:02d}_a.wav"
    slow = seg.get("slow")
    if slow:
        s0, s1, f = max(a, slow[0]), min(b, slow[1]), slow[2]
        fc = (f"[0:a]atrim={a}:{s0},asetpts=PTS-STARTPTS[p0];"
              f"[0:a]atrim={s0}:{s1},asetpts=PTS-STARTPTS,atempo={f}[p1];"
              f"[0:a]atrim={s1}:{b},asetpts=PTS-STARTPTS[p2];[p0][p1][p2]concat=n=3:v=0:a=1[ac]")
        cmd = ["ffmpeg", "-v", "error", "-y", "-i", src, "-filter_complex", fc, "-map", "[ac]"]
    else:
        cmd = ["ffmpeg", "-v", "error", "-y", "-ss", f"{a:.4f}", "-t", f"{b - a:.4f}", "-i", src]
    cmd += ["-af", f"apad,atrim=0:{dur:.4f},afade=t=in:d=0.04,afade=t=out:st={max(0, dur - 0.06):.4f}:d=0.06",
            "-ar", "48000", "-ac", "2", aout] if not slow else []
    if slow:
        # filter_complex ile -af birleşmez: ikinci geçiş
        tmp = aout.replace(".wav", "_raw.wav")
        subprocess.run(cmd + ["-ar", "48000", "-ac", "2", tmp], check=True)
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", tmp, "-af",
                        f"apad,atrim=0:{dur:.4f},afade=t=in:d=0.04,afade=t=out:st={max(0, dur - 0.06):.4f}:d=0.06",
                        aout], check=True)
    else:
        subprocess.run(cmd, check=True)
    seg_out = f"{workdir}/seg{idx:02d}.mp4"
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", vout, "-i", aout, "-c:v", "copy", "-c:a", "pcm_s16le",
                    "-shortest", seg_out.replace(".mp4", ".mov")], check=True)
    return seg_out.replace(".mp4", ".mov"), dur


def main(cfg_path):
    cfg = json.load(open(cfg_path))
    work = cfg.get("work", f"{HERE}/work")
    os.makedirs(work, exist_ok=True)
    parts = []
    seg_durs = []
    only = cfg.get("reuse", [])          # yeniden işlenmeyecek parça numaraları (önceki çıktı kullanılır)
    for i, seg in enumerate(cfg["segments"]):
        mov = f"{work}/seg{i:02d}.mov"
        if i in only and os.path.exists(mov):
            d = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", mov],
                                     capture_output=True, text=True).stdout.strip())
            p = mov
        else:
            p, d = render_segment(seg, i, work)
        # gerçek video süresi (ses / zaman eşlemesi birkaç kare uzun olabilir; geçiş ofsetleri buna göre)
        vd = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=duration",
                             "-of", "csv=p=0", p], capture_output=True, text=True).stdout.strip()
        try:
            d = min(d, float(vd))
        except ValueError:
            pass
        parts.append(p)
        seg_durs.append(d)
        print(f"seg {i}: {d:.2f}s")
    out = cfg["out"]
    trans = cfg.get("transitions", [])   # parça i ile i+1 arası: {"type": xfade adı, "dur": sn}
    durs = [d for d in seg_durs]
    inputs = []
    for p in parts:
        inputs += ["-i", p]
    fc = []
    vlast, alast = "[0:v]", "[0:a]"
    acc = durs[0]
    for i in range(1, len(parts)):
        tr = trans[i - 1] if i - 1 < len(trans) else {"type": "fade", "dur": 0.25}
        td = tr["dur"]
        off = acc - td
        fc.append(f"{vlast}[{i}:v]xfade=transition={tr['type']}:duration={td}:offset={off:.4f}[v{i}]")
        fc.append(f"{alast}[{i}:a]acrossfade=d={td}:c1=tri:c2=tri[a{i}]")
        vlast, alast = f"[v{i}]", f"[a{i}]"
        acc = acc + durs[i] - td
    total = acc
    fc.append(f"{alast}loudnorm=I=-14:TP=-1.0:LRA=11,afade=t=out:st={total - 0.7:.3f}:d=0.7[aout]")
    subprocess.run(["ffmpeg", "-v", "error", "-y", *inputs, "-filter_complex", ";".join(fc),
                    "-map", vlast, "-map", "[aout]",
                    "-c:v", "libx264", "-preset", "slow", "-crf", "18", "-pix_fmt", "yuv420p", "-profile:v", "high", "-r", str(FPS),
                    "-level:v", "4.2", "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709", "-color_range", "tv",
                    "-c:a", "aac", "-b:a", "192k", "-ar", "48000", "-movflags", "+faststart", out], check=True)   # 67: telefonda oynatma (96 kHz ses + seviye 5.0 açılmıyordu)
    print("ok", out, f"{total:.2f}s")


if __name__ == "__main__":
    main(sys.argv[1])
