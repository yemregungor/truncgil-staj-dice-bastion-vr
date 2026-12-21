"""DiceSiege müziği ve jingle'ları (31, Adım 4): kodla beste, stereo 44.1 kHz.

Çıktı:
  Assets/_Project/Audio/Music/Music_Menu.ogg        menü (84 BPM, F majör / D minör, sakin)
  Assets/_Project/Audio/Music/Music_GameBase.ogg    oyun tabanı (112 BPM, D minör)
  Assets/_Project/Audio/Music/Music_GameDrums.ogg   oyunun davul katmanı (tabanla aynı uzunluk, örnek örneğe)
  Assets/_Project/Audio/Music/Music_Boss.ogg        boss (132 BPM, D frig)
  Assets/_Project/Audio/Jingles/<Ad>_00.wav         WaveStart, WaveClear, Victory, Defeat + Jingles/manifest.tsv

Döngüler dikişsiz: parça döngü uzunluğu + kuyrukla çizilir, kuyruk (yankı, sönen notalar) başa eklenir.
Unity: müzik Streaming + Vorbis, jingle'lar Compressed In Memory + Vorbis (Editor/AudioImportRules).
Kullanım: python compose.py <proje kökü> [--only menu,game,boss,jingles] [--preview dir]
"""
import argparse
import os

import numpy as np
import soundfile as sf
from scipy import signal

SR = 44100
rng = np.random.default_rng(31)


# ================================================================ temel

def mtof(m):
    return 440.0 * 2.0 ** ((m - 69) / 12.0)


def db(x):
    return 20 * np.log10(max(float(x), 1e-12))


def undb(d):
    return 10 ** (d / 20.0)


def _sos(kind, f, order):
    f = min(max(f, 20.0), SR * 0.45)
    return signal.butter(order, f, btype=kind, fs=SR, output="sos")


def lp(x, f, order=2):
    return signal.sosfilt(_sos("lowpass", f, order), x, axis=0)


def hp(x, f, order=2):
    return signal.sosfilt(_sos("highpass", f, order), x, axis=0)


def bp(x, lo, hi, order=2):
    return signal.sosfilt(signal.butter(order, [lo, min(hi, SR * 0.45)], btype="bandpass", fs=SR, output="sos"), x, axis=0)


def _blep(t, dt):
    y = np.zeros_like(t)
    a = t < dt
    x = t[a] / dt
    y[a] = x + x - x * x - 1.0
    b = t > 1.0 - dt
    x = (t[b] - 1.0) / dt
    y[b] = x * x + x + x + 1.0
    return y


def saw(f, n, ph=None):
    """Bant sınırlı testere (polyBLEP)."""
    dt = f / SR
    p0 = rng.random() if ph is None else ph
    t = (p0 + dt * np.arange(n)) % 1.0
    return 2.0 * t - 1.0 - _blep(t, dt)


def square(f, n, ph=None):
    p0 = rng.random() if ph is None else ph
    return saw(f, n, p0) - saw(f, n, (p0 + 0.5) % 1.0)


def sine(f, n, ph=None):
    p0 = rng.random() if ph is None else ph
    return np.sin(2 * np.pi * (p0 + f * np.arange(n) / SR))


def noise(n):
    return rng.standard_normal(n)


def env_adsr(dur, a=0.01, d=0.2, s=0.7, r=0.3):
    """Kapı süresi dur (sn) + bırakma r. Atak doğrusal, düşüş ve bırakma üstel."""
    ng, nr = max(1, int(dur * SR)), max(1, int(r * SR))
    na = max(1, int(a * SR))
    t = np.arange(ng)
    tau = max(1.0, d * SR / 4.6)
    eg = np.where(t < na, t / na, s + (1 - s) * np.exp(-(t - na) / tau))
    last = eg[-1]
    er = last * np.exp(-np.arange(nr) / (nr / 6.9))
    return np.concatenate([eg, er])


def fit(e, n):
    """Zarfı n örneğe getir (kısa kalırsa sıfırla doldur)."""
    return e[:n] if len(e) >= n else np.concatenate([e, np.zeros(n - len(e))])


def env_perc(n, t60, a=0.002):
    na = max(1, int(a * SR))
    e = np.exp(-6.9 * np.arange(n) / (t60 * SR))
    e[:na] *= np.arange(na) / na
    return e


def soft_clip(x, drive=1.0):
    return np.tanh(x * drive) / np.tanh(drive)


# ================================================================ çalgılar (mono)

def pad(m, dur, bright=1600, a=0.5, r=1.4, cents=9, voices=3):
    f = mtof(m)
    n = int((dur + r) * SR)
    v = np.zeros(n)
    for k in range(voices):
        c = (k - (voices - 1) / 2) * cents
        v += saw(f * 2 ** (c / 1200), n)
    v = lp(v / voices, bright, 2)
    v += 0.25 * sine(f, n)
    return v * fit(env_adsr(dur, a, 0.8, 0.8, r), n)


def pluck(m, dur=0.2, bright=3800, t60=0.45, wave="saw"):
    f = mtof(m)
    n = int((dur + t60) * SR)
    o = saw(f, n) if wave == "saw" else square(f, n) * 0.7
    t = np.arange(n)
    fast = np.exp(-t / (SR * 0.035))
    x = lp(o, bright, 2) * fast * 0.7 + lp(o, bright * 0.22, 2) * 0.6
    return x * env_perc(n, t60, 0.002)


def bass(m, dur, cut=520, drive=1.6, sub=0.7):
    f = mtof(m)
    n = int((dur + 0.06) * SR)
    o = 0.55 * saw(f, n) + sub * sine(f, n)
    t = np.arange(n)
    x = lp(o, cut, 2) + lp(o, cut * 3.5, 2) * np.exp(-t / (SR * 0.05)) * 0.5
    x = soft_clip(x * 0.8, drive)
    return x * fit(env_adsr(dur, 0.003, 0.12, 0.75, 0.05), n)


def bell(m, t60=1.4, partials=((1, 1.0), (2.0, 0.35), (3.0, 0.18), (4.07, 0.09), (5.43, 0.05))):
    f = mtof(m)
    n = int(t60 * 1.2 * SR)
    x = np.zeros(n)
    for k, (p, g) in enumerate(partials):
        x += g * sine(f * p, n) * env_perc(n, t60 / (1 + 0.6 * k), 0.003)
    return x


def brass(m, dur, r=0.25, bright=2600, cents=6):
    f = mtof(m)
    n = int((dur + r) * SR)
    o = (saw(f * 2 ** (cents / 1200), n) + saw(f * 2 ** (-cents / 1200), n)) * 0.5
    t = np.arange(n)
    open_ = 1 - np.exp(-t / (SR * 0.07))
    x = lp(o, bright * 0.3, 2) * (1 - open_) + lp(o, bright, 2) * open_
    return x * fit(env_adsr(dur, 0.03, 0.3, 0.85, r), n)


def lead(m, dur, r=0.12, bright=3200, vib=5.0):
    f = mtof(m)
    n = int((dur + r) * SR)
    t = np.arange(n) / SR
    ph = np.cumsum(f * (1 + 0.004 * np.sin(2 * np.pi * vib * t) * np.clip(t / 0.3, 0, 1))) / SR
    o = np.sign(np.sin(2 * np.pi * ph)) * 0.6 + 0.4 * (2 * (ph % 1) - 1)
    return lp(o, bright, 2) * fit(env_adsr(dur, 0.01, 0.2, 0.7, r), n)


# --- davullar

def kick(t60=0.32, f0=150, f1=44, click=0.25):
    n = int(t60 * 1.3 * SR)
    t = np.arange(n) / SR
    f = f1 + (f0 - f1) * np.exp(-t / 0.035)
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * env_perc(n, t60, 0.001)
    c = hp(noise(n), 2500) * np.exp(-t / 0.004) * click
    return soft_clip(x + c, 1.4)


def snare(t60=0.18, tone=190):
    n = int(0.45 * SR)
    t = np.arange(n) / SR
    nz = bp(noise(n), 1200, 9000) * env_perc(n, t60, 0.001)
    tn = sine(tone, n) * env_perc(n, 0.07, 0.001) * 0.7
    return nz * 0.8 + tn


def clap():
    n = int(0.4 * SR)
    x = np.zeros(n)
    for k, off in enumerate((0.0, 0.011, 0.022)):
        i = int(off * SR)
        m = int(0.012 * SR)
        x[i:i + m] += bp(noise(m), 900, 5000) * np.linspace(1, 0.2, m)
    tail = bp(noise(n), 900, 5000) * env_perc(n, 0.16, 0.001) * 0.6
    tail[: int(0.022 * SR)] = 0
    return x + tail


def hat(t60=0.05, lo=7000):
    n = int(max(t60 * 1.5, 0.05) * SR)
    return hp(noise(n), lo, 2) * env_perc(n, t60, 0.0008) * 0.6


def shaker():
    n = int(0.08 * SR)
    t = np.arange(n)
    e = np.minimum(t / (SR * 0.012), 1.0) * np.exp(-t / (SR * 0.02))
    return bp(noise(n), 5000, 12000) * e * 0.5


def tom(f0=160, f1=95, t60=0.35):
    n = int(t60 * 1.3 * SR)
    t = np.arange(n) / SR
    f = f1 + (f0 - f1) * np.exp(-t / 0.06)
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * env_perc(n, t60, 0.001)


def crash(t60=1.8):
    n = int(t60 * 1.2 * SR)
    x = hp(noise(n), 3500, 2) * 0.5
    for p in (3150, 4430, 5670, 7120):
        x += 0.08 * square(p, n) * 0.3
    return hp(x, 3000) * env_perc(n, t60, 0.002)


def riser(dur, f0=300, f1=6000):
    n = int(dur * SR)
    x = noise(n)
    out = np.zeros(n)
    blocks = 64
    edges = np.linspace(0, n, blocks + 1).astype(int)
    zi = None
    for b in range(blocks):
        fc = f0 * (f1 / f0) ** (b / blocks)
        sos = signal.butter(2, [fc * 0.7, min(fc * 1.4, SR * 0.45)], btype="bandpass", fs=SR, output="sos")
        if zi is None:
            zi = np.zeros((sos.shape[0], 2))
        out[edges[b]:edges[b + 1]], zi = signal.sosfilt(sos, x[edges[b]:edges[b + 1]], zi=zi)
    return out * np.linspace(0, 1, n) ** 2


def boom(t60=1.2):
    n = int(t60 * 1.3 * SR)
    t = np.arange(n) / SR
    f = 32 + 60 * np.exp(-t / 0.08)
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * env_perc(n, t60, 0.002)


# ================================================================ efektler ve düzen

def make_ir(t60=2.2, tone=5200, predelay=0.012, seed=7):
    r = np.random.default_rng(seed)
    n = int(t60 * 1.1 * SR)
    t = np.arange(n) / SR
    e = np.exp(-6.9 * t / t60)
    ir = np.stack([lp(r.standard_normal(n), tone, 2) * e, lp(r.standard_normal(n), tone, 2) * e], axis=1)
    pd = int(predelay * SR)
    ir = np.concatenate([np.zeros((pd, 2)), ir])
    ir /= np.sqrt(np.sum(ir ** 2, axis=0, keepdims=True)) + 1e-9
    return ir


def pan2(x, pan):
    a = (pan + 1) * np.pi / 4
    return np.stack([x * np.cos(a), x * np.sin(a)], axis=1)


class Song:
    """Saniye cinsinden yerleştirme; dry / reverb / ping-pong yankı veriyolları; döngüde kuyruk başa sarılır."""

    def __init__(self, bpm, bars, tail=7.0, beats_per_bar=4):
        self.bpm = bpm
        self.beat = 60.0 / bpm
        self.bar = self.beat * beats_per_bar
        self.L = int(round(bars * self.bar * SR))
        self.N = self.L + int(tail * SR)
        self.dry = np.zeros((self.N, 2))
        self.verb = np.zeros((self.N, 2))
        self.dly = np.zeros((self.N, 2))

    def t(self, bar, beat=0.0):
        return bar * self.bar + beat * self.beat

    def add(self, sig, t, pan=0.0, gain=1.0, rev=0.0, dly=0.0, jitter=0.0):
        if jitter:
            t += rng.uniform(-jitter, jitter)
        i = int(round(t * SR))
        if i >= self.N or i < 0:
            return
        s = pan2(np.asarray(sig) * gain, pan) if np.ndim(sig) == 1 else np.asarray(sig) * gain
        m = min(len(s), self.N - i)
        self.dry[i:i + m] += s[:m]
        if rev:
            self.verb[i:i + m] += s[:m] * rev
        if dly:
            self.dly[i:i + m] += s[:m] * dly

    def render(self, ir, delay_beats=0.75, fb=0.42, loop=True, rev_gain=0.55):
        out = self.dry.copy()
        if np.any(self.verb):
            w = np.stack([signal.fftconvolve(self.verb[:, c], ir[:, c])[: self.N] for c in range(2)], axis=1)
            out += w * rev_gain
        if np.any(self.dly):
            d = int(round(delay_beats * self.beat * SR))
            mono = self.dly.mean(axis=1)
            acc = np.zeros((self.N, 2))
            g = 1.0
            for k in range(1, 9):
                g *= fb
                off = d * k
                if off >= self.N:
                    break
                ch = k % 2   # sol / sağ sırayla
                acc[off:, ch] += lp(mono[: self.N - off], 4200, 1) * g
            out += acc
        if loop:
            tail = out[self.L:]
            out = out[: self.L].copy()
            out[: len(tail)] += tail
        return out


def master(x, target_rms_db, peak_db=-1.0, gain=None):
    """30 Hz alçak kesici, RMS hedefi (ya da verilen kazanç), yumuşak tepe sınırlayıcı. (sinyal, kazanç) döner."""
    x = hp(x, 30, 2)
    if gain is None:
        r = np.sqrt(np.mean(x ** 2))
        gain = undb(target_rms_db) / max(r, 1e-9)
    x = x * gain
    lim = undb(peak_db)
    thr = lim * 0.7
    a = np.abs(x)
    over = a > thr
    x[over] = np.sign(x[over]) * (thr + (lim - thr) * np.tanh((a[over] - thr) / (lim - thr)))
    return x, gain


def seam(x):
    """Döngü dikişinde sıçrama: son → ilk örnek farkı / tipik ardışık fark (≈1 iyi)."""
    d = np.abs(x[0] - x[-1]).max()
    typ = np.percentile(np.abs(np.diff(x, axis=0)), 99)
    return d / max(typ, 1e-9)


# ================================================================ armoni yardımcıları

def tones(chord, octave=0):
    return [m + 12 * octave for m in chord]


# ================================================================ parçalar

GAME_BPM, GAME_BARS = 112, 16
# D minör: i – VI – III – VII ; ikinci yarı iv – VI – i – VII ; son: i – VI – III – V (A7, başa çeker)
GAME_CHORDS = (
    [("Dm", [57, 62, 65, 69], 38), ("Bb", [58, 62, 65, 69], 34), ("F", [57, 60, 64, 65], 41), ("C", [55, 60, 64, 67], 36)] * 2
    + [("Gm", [58, 62, 65, 67], 43), ("Bb", [58, 62, 65, 69], 34), ("Dm", [57, 62, 65, 69], 38), ("C", [55, 60, 64, 67], 36)]
    + [("Dm", [57, 62, 65, 69], 38), ("Bb", [58, 62, 65, 69], 34), ("F", [57, 60, 64, 65], 41), ("A7", [57, 61, 64, 67], 33)]
)


def compose_game():
    s = Song(GAME_BPM, GAME_BARS)
    d = Song(GAME_BPM, GAME_BARS)
    b = s.beat
    for i, (name, ch, root) in enumerate(GAME_CHORDS):
        t0 = s.t(i)
        # pad: akor, iki yanda ayrı dizi (genişlik)
        for m in ch:
            s.add(pad(m, s.bar * 0.98, bright=1500, a=0.35, r=1.2), t0, pan=-0.45, gain=0.075, rev=0.5)
            s.add(pad(m, s.bar * 0.98, bright=1500, a=0.35, r=1.2), t0, pan=0.45, gain=0.075, rev=0.5)
        # bas: sekizlik, vuruşta kök, arada oktav / beşli
        pat = [0, 0, 12, 0, 0, 12, 0, 7] if i % 4 != 3 else [0, 0, 12, 0, 12, 7, 12, 10]
        for k, iv in enumerate(pat):
            vel = 1.0 if k % 2 == 0 else 0.8
            s.add(bass(root + iv, b * 0.42), t0 + k * b / 2, gain=0.30 * vel)
        # arp: onaltılık, akorun üst oktavı; ikinci yarıda yukarı-aşağı
        up = tones(ch, 1)
        seq = up + up[::-1] if i >= 8 else up * 2
        for k in range(16):
            m = seq[k % len(seq)]
            vel = 1.0 if k % 4 == 0 else 0.72
            s.add(pluck(m, 0.08, bright=3600, t60=0.32), t0 + k * b / 4, pan=0.25 * np.sin(k * 0.8), gain=0.085 * vel,
                  rev=0.25, dly=0.35, jitter=0.002)
        # tabanın hafif ritmi: ara sekizlikte kapalı hi-hat + onaltılık shaker
        for k in range(4):
            s.add(hat(0.045), t0 + (k + 0.5) * b, pan=0.3, gain=0.18, jitter=0.003)
        for k in range(16):
            if k % 2:
                s.add(shaker(), t0 + k * b / 4, pan=-0.35, gain=0.10 * (1.0 if k % 4 == 2 else 0.7), jitter=0.003)
        # son dörtlükte çan motifi
        if i >= 12:
            motif = {12: [(0, 74), (1.5, 77), (3, 81)], 13: [(0, 79), (2, 77)], 14: [(0, 76), (1.5, 77), (3, 81)], 15: [(0, 79), (2, 76)]}[i]
            for beat, m in motif:
                s.add(bell(m, 1.3), t0 + beat * b, pan=0.1, gain=0.11, rev=0.45, dly=0.25)

        # --- davul katmanı
        for k in range(4):
            d.add(kick(), t0 + k * b, gain=0.62)
        for k in (1, 3):
            d.add(snare(), t0 + k * b, pan=0.05, gain=0.30, rev=0.18)
            d.add(clap(), t0 + k * b, pan=-0.05, gain=0.22, rev=0.25)
        for k in range(4):
            d.add(hat(0.22, 6500), t0 + (k + 0.5) * b, pan=-0.25, gain=0.16)
        for k in range(16):
            d.add(hat(0.03), t0 + k * b / 4, pan=0.4, gain=0.09 * (1.0 if k % 2 == 0 else 0.6), jitter=0.002)
        if i in (7, 15):   # dolgu: son vuruşta tomlar
            for k, (f0, f1) in enumerate(((190, 120), (160, 100), (130, 80), (110, 65))):
                d.add(tom(f0, f1), t0 + 3 * b + k * b / 4, pan=0.5 - k * 0.33, gain=0.32, rev=0.2)
        if i in (0, 8):
            d.add(crash(), t0, pan=0.2, gain=0.22, rev=0.3)
            d.add(boom(), t0, gain=0.35)
    ir = make_ir(2.0)
    return s.render(ir), d.render(ir), s


MENU_BPM, MENU_BARS = 84, 16
MENU_CHORDS = (
    [("Fmaj7", [57, 60, 64, 65], 41), ("Am7", [55, 60, 64, 69], 45), ("Dm7", [57, 60, 62, 65], 38), ("Bbmaj7", [57, 58, 62, 65], 34)] * 3
    + [("Fmaj7", [57, 60, 64, 65], 41), ("Am7", [55, 60, 64, 69], 45), ("Gm7", [58, 62, 65, 67], 43), ("Csus", [55, 60, 65, 67], 36)]
)


def compose_menu():
    s = Song(MENU_BPM, MENU_BARS)
    b = s.beat
    # pentatonik melodi (F majör): seyrek çan; bar → [(vuruş, nota)]
    melody = {1: [(0, 76), (2, 77)], 3: [(0, 74), (2.5, 72)], 5: [(0, 81), (1.5, 79), (3, 77)], 7: [(0, 74)],
              9: [(0, 76), (2, 79)], 11: [(0, 77), (2, 76), (3, 74)], 13: [(0, 72), (2, 76)], 15: [(0, 74), (2, 72)]}
    for i, (name, ch, root) in enumerate(MENU_CHORDS):
        t0 = s.t(i)
        for m in ch:
            s.add(pad(m, s.bar, bright=1100, a=1.1, r=2.2, cents=11), t0, pan=-0.5, gain=0.08, rev=0.7)
            s.add(pad(m, s.bar, bright=1100, a=1.1, r=2.2, cents=11), t0, pan=0.5, gain=0.08, rev=0.7)
        s.add(bass(root, s.bar * 0.9, cut=300, drive=1.1, sub=0.9), t0, gain=0.20)
        up = tones(ch, 1)
        for k in range(8):
            m = up[[0, 2, 1, 3, 2, 1, 3, 2][k]]
            s.add(pluck(m, 0.1, bright=2400, t60=0.6, wave="square"), t0 + k * b / 2, pan=0.35 * np.sin(k), gain=0.06,
                  rev=0.4, dly=0.45, jitter=0.003)
        for k in range(8):
            s.add(shaker(), t0 + k * b / 2 + b / 4, pan=0.3, gain=0.05 * (1.0 if k % 2 else 0.6), jitter=0.004)
        s.add(kick(0.25, 90, 40, 0.0), t0, gain=0.22)
        for beat, m in melody.get(i, []):
            s.add(bell(m, 2.2), t0 + beat * b, pan=-0.15, gain=0.10, rev=0.6, dly=0.35)
    return s.render(make_ir(3.2, tone=4200, seed=11), delay_beats=1.5, fb=0.5), s


BOSS_BPM, BOSS_BARS = 132, 16
# D frig: Dm – Eb gerilimi; ortada C, sonda Bb → A (başa çeker)
BOSS_PROG = [("Dm", 38, [57, 62, 65]), ("Dm", 38, [57, 62, 65]), ("Eb", 39, [58, 63, 67]), ("Dm", 38, [57, 62, 65]),
             ("Dm", 38, [57, 62, 65]), ("Dm", 38, [57, 62, 65]), ("C", 36, [55, 60, 64]), ("Eb", 39, [58, 63, 67]),
             ("Bb", 34, [58, 62, 65]), ("C", 36, [55, 60, 64]), ("Dm", 38, [57, 62, 65]), ("Eb", 39, [58, 63, 67]),
             ("Dm", 38, [57, 62, 65]), ("Bb", 34, [58, 62, 65]), ("Eb", 39, [58, 63, 67]), ("A", 33, [57, 61, 64])]


def compose_boss():
    s = Song(BOSS_BPM, BOSS_BARS)
    b = s.beat
    duck = np.ones(s.N)   # kick'e bağlı pompalama (pad + bas)
    kick_len = int(0.22 * SR)
    curve = 1 - 0.55 * np.exp(-np.arange(kick_len) / (SR * 0.05))
    for i in range(BOSS_BARS):
        for k in range(4):
            j = int(round(s.t(i, k) * SR))
            m = min(kick_len, s.N - j)
            duck[j:j + m] = np.minimum(duck[j:j + m], curve[:m])
    pumped = Song(BOSS_BPM, BOSS_BARS)
    for i, (name, root, ch) in enumerate(BOSS_PROG):
        t0 = s.t(i)
        # bas: onaltılık pompalayan testere
        for k in range(16):
            iv = 12 if k in (3, 11) else (0 if k % 4 else 0)
            pumped.add(bass(root + iv, b * 0.2, cut=700, drive=2.4, sub=0.6), t0 + k * b / 4, gain=0.26 * (1.0 if k % 4 == 0 else 0.8))
        # pad
        for m in ch:
            pumped.add(pad(m - 12, s.bar, bright=900, a=0.08, r=0.6, cents=14), t0, pan=-0.4, gain=0.07, rev=0.3)
            pumped.add(pad(m - 12, s.bar, bright=900, a=0.08, r=0.6, cents=14), t0, pan=0.4, gain=0.07, rev=0.3)
        # vuruş arası akor darbeleri (stab)
        for j, k in enumerate((0.5, 1.5, 2.5, 3.25, 3.75)):
            for m in ch:
                s.add(brass(m + 12, b * 0.18, r=0.08, bright=3400), t0 + k * b, pan=0.3 if j % 2 else -0.3, gain=0.07, rev=0.2)
        # alarm melodisi (yarım ses gerilimi), ikinci yarıda
        if i >= 8 and i % 2 == 0:
            for k, m in enumerate((74, 75, 74, 72)):
                s.add(lead(m, b * 0.9), t0 + k * b, pan=0.0, gain=0.07, rev=0.25, dly=0.2)
        # davullar
        for k in range(4):
            s.add(kick(0.3, 170, 46, 0.35), t0 + k * b, gain=0.66)
        for k in (1, 3):
            s.add(snare(0.22, 210), t0 + k * b, gain=0.36, rev=0.2)
            s.add(clap(), t0 + k * b, gain=0.26, rev=0.25)
        for k in range(16):
            s.add(hat(0.04 if k % 2 else 0.12, 7000), t0 + k * b / 4, pan=0.35, gain=0.11 * (1.0 if k % 2 == 0 else 0.7), jitter=0.002)
        if i % 2 == 1:
            for k, (f0, f1) in enumerate(((150, 90), (150, 90), (120, 70))):
                s.add(tom(f0, f1, 0.3), t0 + 3 * b + (0.5 + k * 0.25) * b, pan=-0.3 + 0.3 * k, gain=0.26)
        if i in (0, 8):
            s.add(crash(2.0), t0, pan=-0.2, gain=0.24, rev=0.3)
            s.add(boom(1.6), t0, gain=0.45)
        if i in (6, 14):
            s.add(riser(2 * s.bar), t0, pan=0.0, gain=0.10, rev=0.3)
    ir = make_ir(1.6, tone=5000, seed=3)
    pumped.dry *= duck[:, None]
    pumped.verb *= duck[:, None]
    a = s.render(ir, delay_beats=0.75)
    p = pumped.render(ir)
    return a + p, s


# ================================================================ jingle'lar

def oneshot(length, tail=3.0):
    s = Song(60, 1)
    s.L = int(length * SR)
    s.N = s.L + int(tail * SR)
    s.dry = np.zeros((s.N, 2))
    s.verb = np.zeros((s.N, 2))
    s.dly = np.zeros((s.N, 2))
    return s


def trim_tail(x, thr_db=-60):
    a = np.abs(x).max(axis=1)
    idx = np.where(a > undb(thr_db))[0]
    end = (idx[-1] + int(0.05 * SR)) if len(idx) else len(x)
    x = x[:end].copy()
    n = min(int(0.08 * SR), len(x))
    x[-n:] *= np.linspace(1, 0, n)[:, None]
    return x


def compose_jingles():
    out = {}
    ir = make_ir(1.8, tone=5200, seed=21)

    # WaveStart: tom ikilisi + Dm akor darbesi, filtre açılır
    s = oneshot(1.2)
    s.add(tom(170, 110, 0.25), 0.0, pan=-0.3, gain=0.5)
    s.add(tom(140, 90, 0.3), 0.12, pan=0.3, gain=0.5)
    s.add(kick(0.3, 160, 45, 0.3), 0.24, gain=0.7)
    for m in (62, 65, 69, 74):
        s.add(brass(m, 0.32, r=0.35, bright=3800), 0.24, pan=(m - 68) / 12, gain=0.16, rev=0.35)
    s.add(crash(1.0), 0.24, gain=0.18, rev=0.2)
    out["WaveStart"] = trim_tail(s.render(ir, loop=False))

    # WaveClear: F majör yükselen arp + çan, yumuşak pad
    s = oneshot(1.4)
    for k, m in enumerate((65, 69, 72, 77, 81)):
        s.add(pluck(m, 0.1, bright=4200, t60=0.6), k * 0.075, pan=-0.4 + 0.2 * k, gain=0.16, rev=0.35, dly=0.2)
    s.add(bell(84, 1.4), 0.38, gain=0.14, rev=0.5)
    for m in (57, 60, 65):
        s.add(pad(m, 0.7, bright=1800, a=0.15, r=0.7), 0.0, gain=0.07, rev=0.4)
    out["WaveClear"] = trim_tail(s.render(ir, delay_beats=0.2, fb=0.35, loop=False))

    # Victory: Bb → C → D majör (pikardi), bakır + timpani gibi tom + çan melodisi + zil
    s = oneshot(3.4)
    seq = [(0.0, 0.3, [58, 62, 65], 34), (0.32, 0.3, [60, 64, 67], 36), (0.64, 2.2, [62, 66, 69, 74], 38)]
    for t, dur, ch, root in seq:
        for m in ch:
            s.add(brass(m, dur, r=0.6, bright=3000), t, pan=(m - 66) / 14, gain=0.12, rev=0.4)
        if dur > 1.0:   # son akorun basi uzun bırakmayla söner
            s.add(pad(root, dur, bright=420, a=0.01, r=0.9, cents=4, voices=2), t, gain=0.30)
        else:
            s.add(bass(root, dur, cut=400, drive=1.3), t, gain=0.28)
        s.add(tom(120, 70, 0.5), t, gain=0.4, rev=0.2)
    s.add(crash(2.2), 0.64, gain=0.22, rev=0.3)
    s.add(kick(0.4, 140, 42, 0.2), 0.64, gain=0.6)
    for k, m in enumerate((74, 78, 81, 86)):
        s.add(bell(m, 1.6), 0.7 + k * 0.12, pan=-0.3 + 0.2 * k, gain=0.10, rev=0.5)
    for k, m in enumerate((74, 78, 81, 78, 81, 86)):
        s.add(pluck(m, 0.06, bright=5000, t60=0.3), 1.3 + k * 0.08, pan=0.4 * np.sin(k), gain=0.07, rev=0.4)
    out["Victory"] = trim_tail(s.render(ir, loop=False))

    # Defeat: Dm → Bb/D → Gm/D → A, ağır, filtre kapanır; başta derin gümleme
    s = oneshot(3.2)
    s.add(boom(1.8), 0.0, gain=0.6)
    seq = [(0.0, 0.6, [57, 62, 65]), (0.62, 0.6, [58, 62, 65]), (1.24, 0.6, [58, 62, 67]), (1.86, 1.2, [57, 61, 64])]
    for k, (t, dur, ch) in enumerate(seq):
        for m in ch:
            s.add(brass(m - 12, dur, r=0.9, bright=1800 - 300 * k), t, pan=(m - 62) / 14, gain=0.12, rev=0.5)
        if k == 3:
            s.add(pad(33, dur, bright=300, a=0.01, r=1.2, cents=4, voices=2), t, gain=0.30)
        else:
            s.add(bass(38, dur, cut=250, drive=1.2), t, gain=0.26)
    for k, m in enumerate((69, 67, 65, 64)):
        s.add(bell(m, 1.2), 0.1 + k * 0.62, pan=0.2, gain=0.07, rev=0.6)
    out["Defeat"] = trim_tail(s.render(ir, loop=False))
    return out


# ================================================================ çıktı

def write_ogg(path, x, level=0.1):
    """Vorbis, yüksek kalite (compression_level 0 = en iyi); Unity içe aktarırken yeniden kodlar (q 0.6)."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    sf.write(path, np.clip(x, -1, 1).astype(np.float32), SR, format="OGG", subtype="VORBIS", compression_level=level)


def write_wav(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    sf.write(path, np.clip(x, -1, 1), SR, subtype="PCM_16")


def stats(name, x):
    r = np.sqrt(np.mean(x ** 2))
    pk = np.abs(x).max()
    lr = np.corrcoef(x[:, 0], x[:, 1])[0, 1]
    print(f"{name:<18} {len(x) / SR:6.2f} sn  RMS {db(r):6.1f} dBFS  tepe {db(pk):5.1f}  L/R ilinti {lr:4.2f}")
    return {"seconds": len(x) / SR, "rms": db(r), "peak": db(pk), "corr": lr}


def preview(path, x, title):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    m = x.mean(axis=1)
    fig, ax = plt.subplots(2, 1, figsize=(12, 5), sharex=True)
    t = np.arange(len(m)) / SR
    ax[0].plot(t[::20], m[::20], lw=0.3)
    ax[0].set_ylim(-1, 1)
    ax[0].set_title(title)
    ax[1].specgram(m, NFFT=2048, Fs=SR, noverlap=1024, cmap="magma", vmin=-120)
    ax[1].set_ylim(0, 8000)
    fig.tight_layout()
    fig.savefig(path, dpi=80)
    plt.close(fig)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    ap.add_argument("--only", default="menu,game,boss,jingles")
    ap.add_argument("--preview", default=None)
    a = ap.parse_args()
    only = set(a.only.split(","))
    music = os.path.join(a.root, "Assets/_Project/Audio/Music")
    jing = os.path.join(a.root, "Assets/_Project/Audio/Jingles")

    if "game" in only:
        base, drums, s = compose_game()
        base_m, g = master(base, -18.0)
        drums_m, _ = master(drums, 0, gain=g)
        both = base_m + drums_m
        if np.abs(both).max() > undb(-1.0):   # ikisi birlikteyken de tepe −1 dBFS'i aşmasın
            k = undb(-1.0) / np.abs(both).max()
            base_m *= k
            drums_m *= k
        stats("GameBase", base_m)
        stats("GameDrums", drums_m)
        stats("Game (ikisi)", base_m + drums_m)
        print(f"  döngü {GAME_BARS} ölçü × {GAME_BPM} BPM = {s.L} örnek; dikiş base {seam(base_m):.2f} drums {seam(drums_m):.2f}")
        write_ogg(os.path.join(music, "Music_GameBase.ogg"), base_m)
        write_ogg(os.path.join(music, "Music_GameDrums.ogg"), drums_m)
        if a.preview:
            preview(os.path.join(a.preview, "game_base.png"), base_m, "GameBase")
            preview(os.path.join(a.preview, "game_both.png"), base_m + drums_m, "GameBase + Drums")
    if "menu" in only:
        x, s = compose_menu()
        x, _ = master(x, -20.0)
        stats("Menu", x)
        print(f"  döngü {MENU_BARS} ölçü × {MENU_BPM} BPM = {s.L} örnek; dikiş {seam(x):.2f}")
        write_ogg(os.path.join(music, "Music_Menu.ogg"), x)
        if a.preview:
            preview(os.path.join(a.preview, "menu.png"), x, "Menu")
    if "boss" in only:
        x, s = compose_boss()
        x, _ = master(x, -17.0)
        stats("Boss", x)
        print(f"  döngü {BOSS_BARS} ölçü × {BOSS_BPM} BPM = {s.L} örnek; dikiş {seam(x):.2f}")
        write_ogg(os.path.join(music, "Music_Boss.ogg"), x)
        if a.preview:
            preview(os.path.join(a.preview, "boss.png"), x, "Boss")
    if "jingles" in only:
        js = compose_jingles()
        rows = []
        spec = {   # kimlik: (RMS hedefi, düzey, kanal, öncelik, bekleme, not)
            "WaveStart": (-20.0, 0.85, "Sfx", 40, 0.5, "beste: tom ikilisi + Dm akor darbesi"),
            "WaveClear": (-21.0, 0.80, "Sfx", 50, 0.5, "beste: F majör yükselen arp + çan"),
            "Victory": (-18.0, 1.00, "Music", 10, 1.0, "beste: Bb → C → D majör fanfar"),
            "Defeat": (-18.0, 1.00, "Music", 10, 1.0, "beste: Dm → Bb → Gm → A, kapanan filtre"),
        }
        for sid, x in js.items():
            target, vol, chan, prio, cd, note = spec[sid]
            x, _ = master(x, target)
            stats(sid, x)
            rel = f"{sid}_00.wav"
            write_wav(os.path.join(jing, rel), x)
            rows.append(f"{sid}\t{vol:.2f}\t1.000\t1.000\t1\t1\t{cd:.3f}\t{prio}\t{chan}\t{rel}\t{note}\n")
            if a.preview:
                preview(os.path.join(a.preview, f"j_{sid}.png"), x, sid)
        os.makedirs(jing, exist_ok=True)
        with open(os.path.join(jing, "manifest.tsv"), "w", encoding="utf-8") as f:
            f.write("# id\tvolume\tpitchMin\tpitchMax\tmaxVoices\tstealOldest\tcooldown\tpriority\tgroup\tclips\tnote\n")
            f.writelines(rows)


if __name__ == "__main__":
    main()
