"""DiceSiege gezegen ortam sesleri (38). Her gezegene bir dikişsiz stereo döngü.

Kaynak: sentez (numpy) + birkaç Kenney sesi (CC0, ArtSource/Audio/Kenney/*.zip; sfxlib üzerinden).
Çıktı: Assets/_Project/Audio/Ambient/Amb_<Gezegen>.ogg (stereo 44.1 kHz, Vorbis). Unity'de PlanetConfig.ambient'e bağlanır;
MusicPlayer koşu sürerken efekt düzeyiyle çalar.

Dikişsiz döngü: her şey döngü boyunda (N örnek) dairesel kurulur:
  - gürültü yatakları FFT'de şekillendirilir (dairesel süzgeç → kendiliğinden periyodik),
  - LFO'lar döngüde tam sayı devir yapar, tonların frekansı 1/L Hz'in katına yuvarlanır,
  - olaylar (tıkırtı, kabarcık, çınlama) sona taşarsa başa sarar.
Doğrusal olmayan işlemler (doyurma) yalnız örnek örnek: periyodikliği bozmaz. IIR süzgeç yalnız olayların kendisinde.

Kullanım:  python ambience.py <proje_kökü> [--only home_moon,frost_moon] [--out başka_klasör]
Aynı girdiyle aynı ses (sabit tohum; çözülen PCM aynı, ogg kabının seri numarası her yazışta değişir). Düzey: RMS −24 dBFS, tepe ≤ −3 dBFS.
"""
import os
import sys

import numpy as np
import soundfile as sf

import sfxlib as L
from sfxlib import kenney as K

ROOT = sys.argv[1] if len(sys.argv) > 1 and not sys.argv[1].startswith("--") else os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ONLY = None
OUT = None
for i, a in enumerate(sys.argv):
    if a == "--only":
        ONLY = set(sys.argv[i + 1].split(","))
    if a == "--out":
        OUT = sys.argv[i + 1]
L.KENNEY_DIR = os.path.join(ROOT, "ArtSource", "Audio", "Kenney")
AMB_DIR = OUT or os.path.join(ROOT, "Assets", "_Project", "Audio", "Ambient")

SR = L.SR
LOOP = 32.0                 # sn
N = int(LOOP * SR)
TARGET_RMS = -24.0          # dBFS (MusicPlayer.ambientVolume ve efekt kaydırıcısıyla çarpılır)
PEAK = -3.0                 # dBFS
t = np.arange(N) / SR
I, S, IF = "impact-sounds", "sci-fi-sounds", "interface-sounds"


# ---------------------------------------------------------------- dairesel yapı taşları

def shaped(rng, mag):
    """Periyodik gürültü: beyaz gürültünün spektrumu mag(f) ile şekillenir (dairesel). Tepe 1'e getirilir."""
    X = np.fft.rfft(rng.standard_normal(N))
    f = np.fft.rfftfreq(N, 1 / SR)
    y = np.fft.irfft(X * mag(f), N)
    return (y / (np.max(np.abs(y)) + 1e-12)).astype(np.float32)


def band(lo, hi, slope=2.0):
    """Yumuşak bant geçiren genlik eğrisi (Butterworth benzeri, slope = derece)."""
    def m(f):
        f = np.maximum(f, 1e-3)
        return 1 / np.sqrt(1 + (lo / f) ** (2 * slope)) / np.sqrt(1 + (f / hi) ** (2 * slope))
    return m


def peaks(centers, width, tilt=0.0):
    """Dar tepeler (Gauss, Hz cinsinden genişlik): 'şarkı söyleyen' gürültü."""
    def m(f):
        out = np.zeros_like(f)
        for k, c in enumerate(centers):
            out += np.exp(-0.5 * ((f - c) / width) ** 2) * (1 - tilt) ** k
        return out
    return m


def lfo(cycles, phase=0.0, lo=0.0, hi=1.0, shape=1.0):
    """Döngüde tam `cycles` devir yapan yavaş dalga (lo..hi). shape > 1: tepeler sivrilir (esinti)."""
    v = 0.5 + 0.5 * np.sin(2 * np.pi * cycles * t / LOOP + phase)
    return (lo + (hi - lo) * v ** shape).astype(np.float32)


def qf(f):
    """Frekansı 1/L Hz'in katına yuvarlar: ton döngüde tam devir yapsın."""
    return round(f * LOOP) / LOOP


def tone(f, phase=0.0):
    return np.sin(2 * np.pi * qf(f) * t + phase).astype(np.float32)


def place(buf, x, at, gain=1.0):
    """Olayı buf'a ekler; sona taşan kısım başa sarar."""
    a = int(at * SR) % N
    n = len(x)
    end = a + n
    if end <= N:
        buf[a:end] += x * gain
    else:
        k = N - a
        buf[a:] += x[:k] * gain
        rest = x[k:]
        while len(rest) > 0:          # olay döngüden uzunsa (olmamalı) yine sarar
            m = min(len(rest), N)
            buf[:m] += rest[:m] * gain
            rest = rest[m:]


def pan(x, p):
    """Sabit güçte kaydırma: p −1 (sol) .. +1 (sağ)."""
    a = (p + 1) * np.pi / 4
    return x * np.cos(a), x * np.sin(a)


def stereo_bed(rng, mag, width=0.6):
    """Stereo gürültü yatağı: ortak + kanala özel (width: ayrışma)."""
    c = shaped(rng, mag)
    l, r = shaped(rng, mag), shaped(rng, mag)
    a, b = np.sqrt(1 - width), np.sqrt(width)
    return a * c + b * l, a * c + b * r


def scatter(rng, count, lo=0.0, hi=LOOP, min_gap=0.0):
    """count tane rastgele zaman (döngü içinde), aralarında en az min_gap."""
    out = []
    tries = 0
    while len(out) < count and tries < count * 200:
        tries += 1
        x = rng.uniform(lo, hi)
        if all(min(abs(x - y), LOOP - abs(x - y)) >= min_gap for y in out):
            out.append(x)
    return sorted(out)


def norm(l, r, rms_db=TARGET_RMS, peak_db=PEAK):
    """Stereo: iki kanalın ortak RMS'i hedefe, tepe sınırın altına (yumuşak tanh)."""
    rms = np.sqrt(np.mean(np.concatenate([l, r]) ** 2))
    g = L.undb(rms_db) / max(rms, 1e-12)
    l, r = l * g, r * g
    lim = L.undb(peak_db)
    p = max(np.max(np.abs(l)), np.max(np.abs(r)))
    if p > lim:
        l, r = lim * np.tanh(l / lim), lim * np.tanh(r / lim)
    return l.astype(np.float32), r.astype(np.float32)


def verb(x, rng, t60=0.9, wet=0.35, tone=2500):
    """Kısa yankı (olaylar için; sfxlib.reverb'ün uzunluk hatası olmadan)."""
    n = int(SR * t60)
    ir = rng.standard_normal(n) * np.exp(-6.9 * np.arange(n) / n)
    ir = L.lp(ir.astype(np.float32), tone, 2)
    ir /= np.sqrt(np.sum(ir ** 2)) + 1e-9
    from scipy.signal import fftconvolve
    w = fftconvolve(x, ir)
    dry = np.concatenate([x, np.zeros(len(w) - len(x), dtype=np.float32)])
    return (dry * (1 - wet) + w * wet * 0.7).astype(np.float32)


def at_db(x, d):
    r = np.sqrt(np.mean(x ** 2))
    return x * (L.undb(d) / r) if r > 0 else x


# ---------------------------------------------------------------- gezegenler

def home_moon():
    """Üs: alçak elektrik uğultusu (yavaş vuruşlu), havalandırma hışırtısı, uzakta ara sıra metal tıkırtısı."""
    rng = np.random.default_rng(3801)
    L.seed(3801)
    hum = np.zeros(N, dtype=np.float32)
    for k, (h, a) in enumerate(((1, 1.0), (2, 0.55), (3, 0.42), (4, 0.25), (6, 0.16), (8, 0.08))):
        hum += a * tone(60 * h, rng.uniform(0, 6.28)) + 0.6 * a * tone(60 * h + 0.25 * h, rng.uniform(0, 6.28))   # yavaş vuruş
    hum = L.saturate(hum / np.max(np.abs(hum)), 1.6) * lfo(2, 0.0, 0.8, 1.0)
    air_l, air_r = stereo_bed(rng, band(250, 1600), 0.7)
    air_mod = lfo(3, 1.2, 0.6, 1.0)
    hiss_l, hiss_r = stereo_bed(rng, band(3000, 9000), 0.8)
    l = at_db(hum, -30) + at_db(air_l * air_mod, -31) + at_db(hiss_l, -44)
    r = at_db(hum, -30) + at_db(air_r * air_mod, -31) + at_db(hiss_r, -44)
    # uzak metal tıkırtıları: alçak geçiren, yankılı
    metals = L.family(I, "impactMetal_light")
    for j, when in enumerate(scatter(rng, 4, min_gap=6.0)):
        x = verb(L.lp(L.trim(K(I, metals[j % len(metals)])), 1400, 2), rng)
        el, er = pan(x, rng.uniform(-0.8, 0.8))
        place(l, el.astype(np.float32), when, L.undb(-27) / max(L.peak(x), 1e-9))
        place(r, er.astype(np.float32), when, L.undb(-27) / max(L.peak(x), 1e-9))
    return l, r


def frost_moon():
    """Buz ay: soğuk rüzgâr (iki bant, yavaş kabarışlar), uzak buz çatırtısı, seyrek çınlama."""
    rng = np.random.default_rng(3802)
    L.seed(3802)
    lo_l, lo_r = stereo_bed(rng, band(120, 420), 0.5)
    mid_l, mid_r = stereo_bed(rng, band(500, 1900), 0.7)
    hi_l, hi_r = stereo_bed(rng, band(2200, 6500), 0.8)
    g1 = lfo(4, 0.3, 0.35, 1.0, 1.8)
    g2 = lfo(5, 2.1, 0.25, 1.0, 2.2)
    g3 = lfo(7, 4.0, 0.3, 1.0, 1.5)
    l = at_db(lo_l, -34) + at_db(mid_l * g1, -29) + at_db(hi_l * g2, -33)
    r = at_db(lo_r, -34) + at_db(mid_r * g3, -29) + at_db(hi_r * g1, -33)
    # buz çatırtısı (kısa çıtırtı demeti) ve çınlama
    for when in scatter(rng, 5, min_gap=4.0):
        x = L.lp(L.crackle(rng.uniform(0.25, 0.5), 160, 300, 3500), 3000, 2)
        x = L.fade(x, 2, 60)
        el, er = pan(x, rng.uniform(-0.9, 0.9))
        place(l, el, when, L.undb(-30))
        place(r, er, when, L.undb(-30))
    for when in scatter(rng, 7, min_gap=2.5):
        x = L.bell(rng.uniform(2800, 5200), 0.9, 0.7)
        el, er = pan(x, rng.uniform(-0.9, 0.9))
        place(l, el, when, L.undb(-36))
        place(r, er, when, L.undb(-36))
    return l, r


def volcanic_world():
    """Volkan: derin gürleme (+ telefon için orta bant), lav kabarcıkları, kor çıtırtısı."""
    rng = np.random.default_rng(3803)
    L.seed(3803)
    deep = shaped(rng, band(25, 160, 2))
    deep = L.saturate(deep * 2.5, 2.0) * lfo(3, 0.0, 0.6, 1.0)
    mid_l, mid_r = stereo_bed(rng, band(180, 700), 0.5)
    mmod = lfo(5, 1.0, 0.5, 1.0, 1.4)
    l = at_db(deep, -28) + at_db(mid_l * mmod, -31)
    r = at_db(deep, -28) + at_db(mid_r * mmod, -31)
    # kabarcıklar: kümeler halinde
    for c in scatter(rng, 16, min_gap=1.2):
        p = rng.uniform(-0.8, 0.8)
        for k in range(rng.integers(2, 6)):
            ln = rng.uniform(0.04, 0.09)
            f0 = rng.uniform(140, 380)
            b = (L.sine_sweep(f0, f0 * rng.uniform(1.8, 2.8), ln) * L.expdecay(ln, ln * 0.9)).astype(np.float32)
            b = L.saturate(b, 1.5)
            el, er = pan(b, np.clip(p + rng.uniform(-0.15, 0.15), -1, 1))
            when = c + k * rng.uniform(0.07, 0.2)
            gn = L.undb(-27 - rng.uniform(0, 6))
            place(l, el, when, gn)
            place(r, er, when, gn)
    # korlar: seyrek çıtırtı
    em_l = np.zeros(N, dtype=np.float32)
    em_r = np.zeros(N, dtype=np.float32)
    for when in scatter(rng, 40):
        x = L.bp(rng.standard_normal(int(0.004 * SR)).astype(np.float32), 1500, 6000, 2) * np.hanning(int(0.004 * SR)).astype(np.float32)
        el, er = pan(x, rng.uniform(-1, 1))
        gn = rng.uniform(0.3, 1.0)
        place(em_l, el.astype(np.float32), when, gn)
        place(em_r, er.astype(np.float32), when, gn)
    m = max(np.max(np.abs(em_l)), np.max(np.abs(em_r)), 1e-9)
    l += em_l / m * L.undb(-30)
    r += em_r / m * L.undb(-30)
    return l, r


def crystal_rock():
    """Kristal kaya: 'şarkı söyleyen' tepeli gürültü (tepeler geniş ve uyumsuz oranlarda: belirgin perde yok, müzikle çatışmasın),
    hafif hava, seyrek uzun çınlamalar (beşli dizi)."""
    rng = np.random.default_rng(3804)
    L.seed(3804)
    sing_a = peaks((1310, 1925, 2740, 3610), 35.0, 0.3)   # oranlar 1 : 1.47 : 2.09 : 2.76 (metal çubuk gibi, armonik değil)
    sing_b = peaks((1540, 2265, 3220), 35.0, 0.3)
    a_l, a_r = stereo_bed(rng, sing_a, 0.8)
    b_l, b_r = stereo_bed(rng, sing_b, 0.8)
    xa, xb = lfo(2, 0.0, 0.2, 1.0, 1.5), lfo(2, np.pi, 0.2, 1.0, 1.5)
    air_l, air_r = stereo_bed(rng, band(400, 2500), 0.7)
    sub = shaped(rng, band(40, 140))
    l = at_db(a_l * xa, -33) + at_db(b_l * xb, -33) + at_db(air_l * lfo(3, 0.5, 0.5, 1.0), -35) + at_db(sub, -36)
    r = at_db(a_r * xa, -33) + at_db(b_r * xb, -33) + at_db(air_r * lfo(3, 2.5, 0.5, 1.0), -35) + at_db(sub, -36)
    pent = (1046.5, 1174.7, 1318.5, 1568.0, 1760.0, 2093.0)   # beşli dizi: hangi akorun üstüne düşse sert durmaz
    for when in scatter(rng, 8, min_gap=3.0):
        x = L.bell(pent[rng.integers(0, len(pent))], 2.2, 1.8)
        el, er = pan(x, rng.uniform(-0.9, 0.9))
        place(l, el, when, L.undb(-33))
        place(r, er, when, L.undb(-33))
    return l, r


def storm_giant():
    """Gaz devi: sert rüzgâr (uluyan dar bantlar arasında geçiş + esintiler), alçak gürleme. Gök gürültüsü ayrı (StormFlashes)."""
    rng = np.random.default_rng(3805)
    L.seed(3805)
    howl = []
    for k, c in enumerate((480, 640, 860)):
        hl, hr = stereo_bed(rng, peaks((c, c * 2.01), 22.0, 0.6), 0.6)
        howl.append((hl, hr))
    w = [lfo(3, 0.0, 0.0, 1.0, 2.0), lfo(3, 2.09, 0.0, 1.0, 2.0), lfo(3, 4.19, 0.0, 1.0, 2.0)]   # uluma perdesi bant bant kayar
    gust = lfo(6, 0.7, 0.35, 1.0, 2.5) * lfo(11, 1.9, 0.75, 1.0)
    body_l, body_r = stereo_bed(rng, band(250, 1400), 0.7)
    hi_l, hi_r = stereo_bed(rng, band(1800, 6000), 0.8)
    low = shaped(rng, band(30, 200))
    l = at_db(low, -32) + at_db(body_l * gust, -27) + at_db(hi_l * lfo(6, 1.3, 0.2, 1.0, 2.5), -34)
    r = at_db(low, -32) + at_db(body_r * gust, -27) + at_db(hi_r * lfo(6, 0.4, 0.2, 1.0, 2.5), -34)
    for (hl, hr), wk in zip(howl, w):
        l += at_db(hl * wk * gust, -33)
        r += at_db(hr * wk * gust, -33)
    return l, r


PLANETS = (("home_moon", "Amb_HomeMoon", home_moon), ("frost_moon", "Amb_FrostMoon", frost_moon),
           ("volcanic_world", "Amb_VolcanicWorld", volcanic_world), ("crystal_rock", "Amb_CrystalRock", crystal_rock),
           ("storm_giant", "Amb_StormGiant", storm_giant))


def main():
    os.makedirs(AMB_DIR, exist_ok=True)
    for pid, name, fn in PLANETS:
        if ONLY and pid not in ONLY:
            continue
        l, r = fn()
        l, r = norm(np.asarray(l, dtype=np.float64), np.asarray(r, dtype=np.float64))
        y = np.stack([l, r], axis=1)
        path = os.path.join(AMB_DIR, name + ".ogg")
        sf.write(path, np.clip(y, -1, 1), SR, format="OGG", subtype="VORBIS", compression_level=0.35)
        seam = max(abs(float(l[0] - l[-1])), abs(float(r[0] - r[-1])))
        print(f"{name:<18} {LOOP:.0f} s  rms {L.db(np.sqrt(np.mean(y ** 2))):.1f}  peak {L.db(np.max(np.abs(y))):.1f}  "
              f"dikiş farkı {seam:.4f}  {os.path.getsize(path) // 1024} KB")


if __name__ == "__main__":
    main()
