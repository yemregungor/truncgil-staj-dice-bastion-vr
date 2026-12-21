"""DiceSiege ses işleme yardımcıları (31). Mono float32, 44.1 kHz.

Kaynak: Kenney ses paketleri (CC0) ArtSource/Audio/Kenney/*.zip içinden doğrudan okunur.
Sentez: gürültü, süpürme, çan, çıtırtı, gümleme vb. — hepsi numpy / scipy.
"""
import io
import os
import zipfile

import numpy as np
import soundfile as sf
from scipy import signal

SR = 44100
_rng = np.random.default_rng(31)
_cache = {}
KENNEY_DIR = None


def seed(n):
    global _rng
    _rng = np.random.default_rng(n)


# ---------------------------------------------------------------- kaynaklar

def _zip_for(pack):
    return os.path.join(KENNEY_DIR, f"kenney_{pack}.zip")


def kenney(pack, name):
    """Kenney paketinden bir ses (ör. kenney('impact-sounds', 'impactMetal_light_002')). Mono, 44.1 kHz."""
    key = (pack, name)
    if key in _cache:
        return _cache[key].copy()
    with zipfile.ZipFile(_zip_for(pack)) as z:
        cands = [n for n in z.namelist() if n.endswith(name + ".ogg") and "/Audio/" in "/" + n]
        if not cands:
            raise FileNotFoundError(f"{pack}/{name}")
        cands.sort(key=len)
        data, sr = sf.read(io.BytesIO(z.read(cands[0])), always_2d=True)
    x = data.mean(axis=1).astype(np.float32)
    if sr != SR:
        x = signal.resample_poly(x, SR, sr).astype(np.float32)
    _cache[key] = x
    return x.copy()


def family(pack, prefix):
    """Paketteki bir ailenin bütün adları (sıralı), ör. family('impact-sounds', 'impactPunch_heavy')."""
    with zipfile.ZipFile(_zip_for(pack)) as z:
        names = []
        for n in z.namelist():
            if not n.endswith(".ogg") or "/Audio/" not in "/" + n:
                continue
            base = n.split("/")[-1][:-4]
            if base.startswith(prefix):
                names.append(base)
    return sorted(set(names))


# ---------------------------------------------------------------- temel işlemler

def db(x):
    return 20 * np.log10(max(float(x), 1e-12))


def undb(d):
    return 10 ** (d / 20)


def peak(x):
    return float(np.max(np.abs(x))) if len(x) else 0.0


def envelope(x, ms=5):
    k = max(1, int(SR * ms / 1000))
    return np.convolve(np.abs(x), np.ones(k) / k, mode="same")


def active_rms(x, rel_db=-30):
    """Etkin kısmın (zarf tepeden rel_db içinde) RMS'i."""
    e = envelope(x)
    m = e > e.max() * undb(rel_db)
    if not m.any():
        return 0.0
    return float(np.sqrt(np.mean(x[m] ** 2)))


def trim(x, thr_db=-48, pre_ms=1.5, post_ms=10):
    if len(x) == 0:
        return x
    e = envelope(x, 2)
    thr = e.max() * undb(thr_db)
    idx = np.where(e > thr)[0]
    if len(idx) == 0:
        return x
    a = max(0, idx[0] - int(SR * pre_ms / 1000))
    b = min(len(x), idx[-1] + int(SR * post_ms / 1000))
    return x[a:b]


def cut(x, start=0.0, dur=None):
    a = int(start * SR)
    b = len(x) if dur is None else min(len(x), a + int(dur * SR))
    return x[a:b].copy()


def fade(x, fin_ms=1.0, fout_ms=25.0):
    x = x.copy()
    n_in = min(len(x), int(SR * fin_ms / 1000))
    n_out = min(len(x), int(SR * fout_ms / 1000))
    if n_in > 0:
        x[:n_in] *= np.linspace(0, 1, n_in) ** 2
    if n_out > 0:
        x[-n_out:] *= np.linspace(1, 0, n_out) ** 2
    return x


def gain(x, d):
    return x * undb(d)


def pitch(x, ratio):
    """Perde (ve hız) değişimi: ratio > 1 yukarı / kısa."""
    if abs(ratio - 1) < 1e-4:
        return x.copy()
    from fractions import Fraction
    f = Fraction(ratio).limit_denominator(200)
    return signal.resample_poly(x, f.denominator, f.numerator).astype(np.float32)


def _sos(kind, f, order=4):
    return signal.butter(order, f, btype=kind, fs=SR, output="sos")


def lp(x, f, order=4):
    return signal.sosfilt(_sos("lowpass", min(f, SR / 2 - 100), order), x).astype(np.float32)


def hp(x, f, order=4):
    return signal.sosfilt(_sos("highpass", f, order), x).astype(np.float32)


def bp(x, lo, hi, order=3):
    return signal.sosfilt(_sos("bandpass", [lo, min(hi, SR / 2 - 100)], order), x).astype(np.float32)


def sweep_filter(x, f0, f1, kind="bandpass", q=1.2, block=256):
    """Zamanla değişen filtre (blok blok): f0 → f1 (log). Süpürme / rüzgâr için."""
    out = np.zeros_like(x)
    n = len(x)
    zi = None
    for i in range(0, n, block):
        t = i / max(1, n - 1)
        f = f0 * (f1 / f0) ** t
        if kind == "bandpass":
            lo, hi = f / (1 + 1 / (2 * q)), f * (1 + 1 / (2 * q))
            sos = signal.butter(2, [max(20, lo), min(hi, SR / 2 - 200)], btype="bandpass", fs=SR, output="sos")
        else:
            sos = signal.butter(2, min(f, SR / 2 - 200), btype=kind, fs=SR, output="sos")
        if zi is None or zi.shape[0] != sos.shape[0]:
            zi = signal.sosfilt_zi(sos) * 0
        out[i:i + block], zi = signal.sosfilt(sos, x[i:i + block], zi=zi)
    return out.astype(np.float32)


def mix(*layers, length=None):
    """layers: (x, offset_sn, gain_db) üçlüleri."""
    end = 0
    for x, off, g in layers:
        end = max(end, int(off * SR) + len(x))
    if length:
        end = int(length * SR)
    out = np.zeros(end, dtype=np.float32)
    for x, off, g in layers:
        a = int(off * SR)
        b = min(end, a + len(x))
        if b > a:
            out[a:b] += x[: b - a] * undb(g)
    return out


def saturate(x, drive=1.5):
    return (np.tanh(x * drive) / np.tanh(drive)).astype(np.float32)


def reverb(x, t60=0.5, wet=0.15, tone=4000):
    n = int(SR * t60)
    ir = _rng.standard_normal(n).astype(np.float32) * np.exp(-6.9 * np.arange(n) / n).astype(np.float32)
    ir = lp(ir, tone, 2)
    ir /= np.sqrt(np.sum(ir ** 2)) + 1e-9
    w = signal.fftconvolve(x, ir)[: len(x) + n].astype(np.float32)
    dry = np.concatenate([x, np.zeros(n, dtype=np.float32)])
    return dry * (1 - wet) + w * wet * 0.7


def echo(x, delays=(0.12, 0.24), gains_db=(-6, -12)):
    layers = [(x, 0, 0)] + [(x, d, g) for d, g in zip(delays, gains_db)]
    return mix(*layers)


# ---------------------------------------------------------------- sentez

def tvec(dur):
    return np.arange(int(dur * SR)) / SR


def noise(dur, color="white"):
    n = _rng.standard_normal(int(dur * SR)).astype(np.float32)
    if color == "pink":
        n = signal.lfilter([0.049922035, -0.095993537, 0.050612699, -0.004408786], [1, -2.494956002, 2.017265875, -0.522189400], n)
    elif color == "brown":
        n = np.cumsum(n)
        n = hp(n - n.mean(), 20, 2)
    n = n / (np.max(np.abs(n)) + 1e-9)
    return n.astype(np.float32)


def adsr(n_or_dur, a=0.005, d=0.1, s=0.0, r=0.1, curve=2.0):
    n = n_or_dur if isinstance(n_or_dur, int) else int(n_or_dur * SR)
    na, nd, nr = int(a * SR), int(d * SR), int(r * SR)
    ns = max(0, n - na - nd - nr)
    e = np.concatenate([
        np.linspace(0, 1, max(1, na)) ** (1 / curve),
        1 - (1 - s) * (np.linspace(0, 1, max(1, nd)) ** (1 / curve)),
        np.full(ns, s),
        s * (1 - np.linspace(0, 1, max(1, nr)) ** (1 / curve)),
    ])
    return e[:n].astype(np.float32) if len(e) >= n else np.pad(e, (0, n - len(e))).astype(np.float32)


def expdecay(dur, t60):
    t = tvec(dur)
    return np.exp(-6.9 * t / max(1e-3, t60)).astype(np.float32)


def sine_sweep(f0, f1, dur, curve="exp"):
    t = tvec(dur)
    if curve == "exp":
        f = f0 * (f1 / f0) ** (t / dur)
    else:
        f = f0 + (f1 - f0) * t / dur
    ph = 2 * np.pi * np.cumsum(f) / SR
    return np.sin(ph).astype(np.float32)


def thump(f0=110, f1=40, dur=0.35, t60=0.25, click=0.3):
    x = sine_sweep(f0, f1, dur) * expdecay(dur, t60)
    c = noise(0.01) * click
    x[: len(c)] += c * np.linspace(1, 0, len(c))
    return x.astype(np.float32)


def bell(freq, dur=0.6, t60=0.5, partials=((1, 1.0), (2.0, 0.45), (3.01, 0.25), (4.2, 0.12), (5.4, 0.08)), metal=False):
    t = tvec(dur)
    x = np.zeros_like(t)
    if metal:
        partials = ((1, 1.0), (2.76, 0.5), (5.40, 0.25), (8.93, 0.12))
    for k, (m, a) in enumerate(partials):
        x += a * np.sin(2 * np.pi * freq * m * t + _rng.uniform(0, 6.28)) * np.exp(-6.9 * t * (1 + 0.6 * k) / t60)
    x *= adsr(len(t), a=0.002, d=0.0, s=1.0, r=0.0)
    return (x / (np.max(np.abs(x)) + 1e-9)).astype(np.float32)


def chord(freqs, dur=0.9, t60=0.8, stagger=0.04, metal=False):
    layers = [(bell(f, dur, t60, metal=metal), i * stagger, -3 * i) for i, f in enumerate(freqs)]
    return mix(*layers)


def crackle(dur, density=400, lo=1500, hi=8000, decay=True):
    n = int(dur * SR)
    x = np.zeros(n, dtype=np.float32)
    count = int(density * dur)
    pos = _rng.integers(0, n, count)
    amp = _rng.uniform(0.2, 1.0, count)
    if decay:
        amp *= np.exp(-3 * pos / n)
    x[pos] = amp * _rng.choice([-1, 1], count)
    x = bp(x, lo, hi, 2)
    return (x / (np.max(np.abs(x)) + 1e-9)).astype(np.float32)


def whoosh(dur=0.4, f0=400, f1=2500, q=1.0, attack=0.3, color="pink"):
    n = noise(dur, color)
    x = sweep_filter(n, f0, f1, "bandpass", q)
    a = max(0.01, attack * dur)
    env = adsr(len(x), a=a, d=dur - a, s=0, r=0, curve=1.5)
    x = x * env
    return (x / (np.max(np.abs(x)) + 1e-9)).astype(np.float32)


def shimmer(base=2600, dur=0.7, t60=0.6, trem=12.0, count=4):
    t = tvec(dur)
    x = np.zeros_like(t)
    for i in range(count):
        f = base * (1 + 0.27 * i) * _rng.uniform(0.98, 1.02)
        x += np.sin(2 * np.pi * f * t + _rng.uniform(0, 6.28)) * (0.5 + 0.5 * np.sin(2 * np.pi * trem * (1 + 0.1 * i) * t))
    x *= np.exp(-6.9 * t / t60) * adsr(len(t), a=0.01, d=0, s=1, r=0)
    return (x / (np.max(np.abs(x)) + 1e-9)).astype(np.float32)


def beep(freq, dur, square=True):
    t = tvec(dur)
    x = np.sign(np.sin(2 * np.pi * freq * t)) if square else np.sin(2 * np.pi * freq * t)
    x = lp(x.astype(np.float32), 4000, 2)
    return (x * adsr(len(t), a=0.003, d=0, s=1, r=0.01)).astype(np.float32)


# ---------------------------------------------------------------- düzey ve çıktı

def finish(x, target_rms_db, peak_db=-1.0, fin_ms=1.0, fout_ms=25.0, trim_db=-55):
    """Kes, fade, etkin RMS'i hedefe getir, tepeyi sınırla (yumuşak)."""
    x = np.nan_to_num(np.asarray(x, dtype=np.float32))
    x = trim(x, trim_db)
    x = fade(x, fin_ms, fout_ms)
    r = active_rms(x)
    if r > 0:
        x = x * (undb(target_rms_db) / r)
    p = peak(x)
    lim = undb(peak_db)
    if p > lim:
        # yumuşak sınırlayıcı: tepe sınırın 2 katından fazlaysa önce kıs (RMS hedefin altına iner), sonra tanh
        if p > 2 * lim:
            x = x * (2 * lim / p)
        x = lim * np.tanh(x / lim)
    return x.astype(np.float32)


def write(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    sf.write(path, np.clip(x, -1, 1), SR, subtype="PCM_16")


def loop_crossfade(x, xf=0.25):
    """Döngü: sonun xf saniyesi başa çapraz geçişle eklenir (dikişsiz)."""
    n = int(xf * SR)
    a, b = x[:n], x[-n:]
    w = np.linspace(0, 1, n)
    head = a * w + b * (1 - w)
    return np.concatenate([head, x[n:-n]]).astype(np.float32)
