"""DiceSiege efekt sesleri (31, Design Session #31).

Kaynak: Kenney ses paketleri (CC0) — ArtSource/Audio/Kenney/*.zip. Sentez katmanları sfxlib'de.
Çıktı: Assets/_Project/Audio/SFX/<Grup>/<Ad>_<nn>.wav (mono 44.1 kHz 16 bit) + SFX/manifest.tsv.
Unity: menü "DiceSiege/Audio/Rebuild Sound Bank" manifestten SoundBank'i doldurur.

Kullanım:  python build_sfx.py <proje_kökü> [--only Ad1,Ad2] [--out başka_klasör]
Aynı girdiyle aynı çıktı (sabit tohum). Düzeyler: etkin RMS hedefi (dBFS) + tepe −1 dBFS.
"""
import os
import sys

import numpy as np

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
SFX_DIR = OUT or os.path.join(ROOT, "Assets", "_Project", "Audio", "SFX")

C, I, IF, U, S, D = "casino-audio", "impact-sounds", "interface-sounds", "ui-audio", "sci-fi-sounds", "digital-audio"

# düzey hedefleri (etkin RMS, dBFS)
UI, SOFT, DICE, HIT, FACE, BIG = -27, -24, -21, -21, -18, -15

MANIFEST = []   # (id, group, files, volume, pmin, pmax, maxVoices, steal, cooldown, priority, chan, note)


def emit(sid, folder, variants, target, *, vol=1.0, pitch=(0.96, 1.04), voices=3, steal=False, cooldown=0.03, prio=128,
         chan="Sfx", note="", fout=25.0, also=()):
    """variants: ham sesler listesi. Hepsi aynı hedefe getirilir, yazılır, manifeste eklenir. also: aynı kliplerle başka kimlikler."""
    if ONLY and sid not in ONLY:
        return
    files = []
    for k, x in enumerate(variants):
        y = L.finish(x, target, fout_ms=fout)
        rel = f"{folder}/{sid}_{k:02d}.wav"
        L.write(os.path.join(SFX_DIR, rel), y)
        files.append(rel)
    for s in (sid,) + tuple(also):
        MANIFEST.append((s, files, vol, pitch[0], pitch[1], voices, steal, cooldown, prio, chan, note))
    print(f"{sid:<16} {len(files)} × {np.mean([len(L.finish(v, target)) for v in variants]) / L.SR:.2f}s  {note}")


def fam(pack, prefix, n=None, key=None, reverse=False):
    names = L.family(pack, prefix)
    xs = [(nm, K(pack, nm)) for nm in names]
    if key == "short":
        xs.sort(key=lambda t: len(L.trim(t[1])), reverse=reverse)
    elif key == "long":
        xs.sort(key=lambda t: -len(L.trim(t[1])))
    elif key == "soft":
        xs.sort(key=lambda t: L.active_rms(t[1]))
    if n:
        xs = xs[:n]
    return [x for _, x in xs]


# ================================================================ zar çarpmaları: masa atışlarından tek tek

def dice_hits(prefix):
    hits = []
    for nm in L.family(C, prefix):
        x = K(C, nm)
        e = L.envelope(x, 1.5)
        thr = e.max() * L.undb(-26)
        # yerel tepeler: en az 45 ms arayla
        min_gap = int(0.045 * L.SR)
        cand = []
        i = 0
        while i < len(e):
            if e[i] > thr:
                j = i + int(0.03 * L.SR)   # 30 ms içindeki en yüksek (önündeki küçük ön vuruşu atla)
                k = i + int(np.argmax(e[i:j]))
                cand.append(k)
                i = k + min_gap
            else:
                i += 1
        for c in cand:
            a = max(0, c - int(0.0025 * L.SR))
            seg = x[a: a + int(0.16 * L.SR)].copy()
            nxt = [d for d in cand if d > c]
            if nxt:
                seg = seg[: max(1, nxt[0] - a - int(0.003 * L.SR))]
            if len(seg) < int(0.03 * L.SR):
                continue
            hits.append((L.db(L.peak(seg)), nm, L.fade(seg, 0.5, 30)))
    hits.sort(key=lambda t: -t[0])
    return hits


# ================================================================ tok gövde (31, düzeltme: "çok ince geliyor … biraz daha tok")

def at(x, d):
    """Etkin RMS'i d dBFS'e getirir: mix() katmanlarının göreli dB'si kaynağın ham düzeyinden bağımsız olsun."""
    r = L.active_rms(x)
    return x * (L.undb(d) / r) if r > 0 else x


def old_thud(length, f0, f1, click, seed):
    """31'den önceki Sfx.cs MakeThud'un aynısı (eski 'güm'): frekans f0→f1 doğrusal, zarf exp(−5t) (t = 0..1) + 2 ms giriş,
    başta exp(−60t) sönen gürültü tıkı. Gürültü yerel tohumla: ortak üreteci kaydırıp başka sesleri değiştirmesin."""
    n = int(length * L.SR)
    i = np.arange(n)
    t = i / n
    ph = 2 * np.pi * np.cumsum(f0 + (f1 - f0) * t) / L.SR
    e = np.exp(-5 * t) * np.clip(i / (0.002 * L.SR), 0, 1)
    nz = np.random.default_rng(seed).uniform(-1, 1, n) * click * np.exp(-60 * t)
    return ((np.sin(ph) * 0.9 + nz) * e).astype(np.float32)


def thud_hit(thud, tex, tex_db, tex_len, lpf=3000):
    """Eski güm ana katman; Kenney dokusu tex_len saniyeye kısaltılmış, tizi lpf'de yumuşatılmış, tex_db altında.
    Güme doyurma (tanh): 3. harmonik (~200–450 Hz) telefon hoparlöründe de duyulur (150 Hz'in kendisini veremez)."""
    t = L.lp(L.fade(L.cut(L.trim(tex, -48, 0.5), 0, tex_len), 0.5, 30), lpf, 2)
    return L.mix((at(L.saturate(thud, 2.5), -20), 0, 0), (at(t, -20), 0, tex_db))


def tok(h, body_db, ratio=0.85, lpf=3000, f0=130, f1=70, dur=0.07):
    """Zar vuruşu: perde ×ratio (kalın), tizi yumuşak alçak geçiren (lpf), altında kısa gövde (f0→f1, dur) body_db'de.
    Gövde vuruşun tepesine oturur; hafif doyurma telefon hoparlörü için (thud_hit'teki gibi)."""
    y = L.lp(L.pitch(h, ratio), lpf, 2)
    on = int(np.argmax(np.abs(y[: int(0.02 * L.SR)])))
    b = L.sine_sweep(f0, f1, dur) * L.expdecay(dur, dur * 0.8) * np.clip(np.arange(int(dur * L.SR)) / (0.001 * L.SR), 0, 1)
    b = L.saturate(b.astype(np.float32), 1.5)
    return L.mix((at(y, -20), 0, 0), (at(b, -20), max(0, on - int(0.001 * L.SR)) / L.SR, body_db))


def main():
    L.seed(31)
    hits = dice_hits("die-throw")        # tek zar: yere çarpma setleri
    multi = dice_hits("dice-throw")      # zar seti: zar ↔ zar
    print("zar vuruşları:", len(hits), [f"{p:.0f}dB {nm}" for p, nm, _ in hits], "| set:", len(multi))
    hard = [h for p, _, h in hits if p >= -9][:6]
    med = [h for p, _, h in hits if -18 <= p < -9][:6]
    med += [L.lp(h, 4500) for h in hard[:max(0, 5 - len(med))]]   # orta yetmezse: sert vuruşların boğuklaşmış hâli
    light = [h for p, _, h in hits if p < -18][:6] or [h for p, _, h in hits][-5:]
    sharp = [h for p, _, h in multi][:4]

    # ------------------------------------------------------------ ZAR
    # 31 düzeltme ("çok ince"): hepsi tok() ile — perde ×0.85, tiz 3 kHz üstü yumuşak, altında 130→70 Hz gövde
    hard_t = [tok(h, 0) for h in hard]
    emit("DieHitHard", "Dice", hard_t, DICE, voices=4, cooldown=0.025, prio=110,
         note="Casino die/dice-throw: sert tek vuruşlar; perde ×0.85, 3 kHz yumuşak, 130→70 Hz gövde 0 dB")
    emit("DieHitMedium", "Dice", [tok(h, -2) for h in med], DICE - 4, voices=4, cooldown=0.025, prio=120,
         note="Casino die/dice-throw: orta vuruşlar; perde ×0.85, 3 kHz yumuşak, gövde −2 dB")
    emit("DieHitLight", "Dice", [tok(h, -4) for h in light], DICE - 9, voices=4, cooldown=0.02, prio=140,
         note="Casino die/dice-throw: hafif vuruşlar; perde ×0.85, 3 kHz yumuşak, gövde −4 dB")
    emit("DieDie", "Dice", [tok(L.cut(h, 0, 0.1), -3, ratio=1.12 * 0.85, dur=0.05) for h in (sharp or hard)[:4]], DICE - 3, voices=3, prio=130,
         note="zar ↔ zar, kısa; perde ×0.95, 3 kHz yumuşak, kısa gövde −3 dB")
    walls = fam(I, "impactMetal_light")
    emit("DieWall", "Dice", [L.mix((at(hard_t[k % len(hard_t)], -20), 0, 0), (at(L.lp(L.cut(walls[k], 0, 0.25), 2500), -20), 0.004, -12)) for k in range(4)],
         DICE, voices=3, prio=120, note="tok zar vuruşu + Impact impactMetal_light −12 dB (2.5 kHz alçak geçiren, istasyon duvarı)")
    throws = []
    for k in range(3):
        L.seed(100 + k)
        w = L.whoosh(0.2, 500, 2600 + 300 * k, q=0.9, attack=0.55)
        throws.append(L.mix((w, 0, 0), (L.hp(L.cut(K(U, f"click{k + 1}"), 0, 0.05), 1500), 0.0, -8)))
    emit("DieThrow", "Dice", throws, SOFT, voices=2, cooldown=0.05, prio=120, note="sentez: yükselen süzülmüş gürültü + UI click")
    # Steady kayma döngüsü
    L.seed(7)
    g = L.noise(2.4, "pink")
    grains = np.zeros_like(g)
    pos = 0
    while pos < len(g):
        ln = int(L.SR * np.random.default_rng(pos).uniform(0.008, 0.025))
        grains[pos:pos + ln] = np.random.default_rng(pos + 1).uniform(0.4, 1.0)
        pos += ln
    slide = L.bp(g * L.lp(grains.astype(np.float32), 60, 2), 700, 3800, 2)
    slide = L.loop_crossfade(slide / L.peak(slide), 0.3)
    if not ONLY or "DieSlide" in ONLY:
        y = slide * (L.undb(-24) / L.active_rms(slide))
        L.write(os.path.join(SFX_DIR, "Dice/DieSlide_00.wav"), y)
        MANIFEST.append(("DieSlide", ["Dice/DieSlide_00.wav"], 1.0, 1.0, 1.0, 1, False, 0.0, 150, "Sfx", "sentez döngü: taneli süzülmüş gürültü (kayma)"))
    res = []
    for k, f in enumerate((1318.5, 1396.9, 1174.7)):
        L.seed(200 + k)
        res.append(L.mix((L.hp(K(IF, "tick_002"), 800), 0, 0), (L.bell(f, 0.45, 0.32), 0.006, -9)))
    emit("DieResult", "Dice", res, SOFT, voices=3, cooldown=0.04, prio=90, note="Interface tick_002 + sentez çan (yüze göre perde kodda)")
    emit("DieReturn", "Dice", [L.lp(K(C, n), 4500) for n in ("chip-lay-1", "chip-lay-3", "chip-lay-2")], UI, voices=2,
         cooldown=0.06, prio=180, note="Casino chip-lay, alçak geçiren")

    # ------------------------------------------------------------ BUFF
    pups = fam(D, "powerUp", key="short")
    emit("BuffPower", "Buff", pups[:3], FACE - 2, voices=2, prio=80, note="Digital powerUp (en kısa 3)", also=("Pickup",))
    emit("BuffSticky", "Buff", [L.mix((x, 0, 0), (L.cut(K(S, "slime_000"), 0, 0.22), 0.01, -8)) for x in fam(I, "impactSoft_medium", 3)],
         FACE - 2, voices=2, prio=80, note="Impact impactSoft_medium + Sci-fi slime")
    emit("BuffEcho", "Buff", [L.echo(L.trim(x), (0.12, 0.24), (-6, -12)) for x in pups[:2]], FACE - 2, voices=2, prio=80,
         note="Digital powerUp + iki yankı")
    emit("BuffHeavy", "Buff", [L.pitch(L.mix((a, 0, 0), (b, 0, -4)), 0.9) for a, b in zip(fam(I, "impactPunch_heavy", 3), fam(I, "impactMetal_heavy", 3))],
         FACE - 2, voices=2, prio=80, note="Impact punch_heavy + metal_heavy, perde 0.9")

    # ------------------------------------------------------------ YÜZLER
    crunch_short = fam(S, "explosionCrunch", key="short")
    crunch_long = fam(S, "explosionCrunch", key="long")
    lowx = [K(S, "lowFrequency_explosion_000"), K(S, "lowFrequency_explosion_001")]

    def plasma(k):
        L.seed(300 + k)
        fw = L.sweep_filter(L.noise(0.45, "pink"), 3200, 260, "bandpass", 0.8) * L.adsr(int(0.45 * L.SR), a=0.004, d=0.44, s=0, r=0)
        sub = L.thump(140, 45, 0.4, 0.28, 0.0)
        return L.mix((L.cut(crunch_short[k], 0, 0.9), 0, 0), (L.cut(lowx[0], 0, 0.6), 0, -5), (fw, 0, -4), (sub, 0, -6))
    emit("PlasmaBlast", "Faces", [plasma(k) for k in range(3)], FACE, voices=3, prio=70,
         note="Sci-fi explosionCrunch + lowFrequency_explosion + sentez plazma süpürmesi + alt bas", also=("Boom",))

    def chainz(k):
        L.seed(320 + k)
        z = L.cut(K(D, f"zap{1 + k % 2}"), 0, 0.45)
        return L.mix((z, 0, 0), (L.crackle(0.35, 600, 2000, 9000), 0, -6), (L.cut(K(IF, f"glitch_00{1 + k}"), 0, 0.04), 0, -4))
    emit("ChainLightning", "Faces", [chainz(k) for k in range(3)], FACE, voices=2, prio=70,
         note="Digital zap + sentez ark çıtırtısı + Interface glitch", also=("Zap",))
    ch = []
    for k in range(4):
        L.seed(340 + k)
        ch.append(L.mix((L.cut(K(IF, f"glitch_00{1 + k}"), 0, 0.05), 0, 0), (L.crackle(0.07, 900, 2500, 9000), 0, -3)))
    emit("ChainHit", "Faces", ch, HIT - 1, voices=3, cooldown=0.04, prio=110, note="Interface glitch + kısa çıtırtı")

    def shock(k):
        L.seed(360 + k)
        out = L.whoosh(0.5, 1400, 220, q=0.7, attack=0.08)
        return L.mix((L.thump(120, 38, 0.4, 0.3, 0.2), 0, 0), (out, 0, -5), (fam(I, "impactPunch_heavy")[k], 0, -6))
    emit("Shockwave", "Faces", [shock(k) for k in range(3)], FACE, voices=2, prio=70,
         note="sentez alt bas darbesi + dışa açılan süpürme + Impact punch_heavy", also=("Whoosh",))

    def cryo(k):
        L.seed(380 + k)
        return L.mix((fam(I, "impactGlass_light")[k], 0, 0), (fam(I, "impactGlass_medium")[k], 0.01, -5),
                     (L.shimmer(2600 + 200 * k, 0.7, 0.6, 12), 0.02, -12), (L.whoosh(0.3, 3000, 900, 1.0, 0.1), 0, -12))
    emit("CryoNova", "Faces", [cryo(k) for k in range(3)], FACE, voices=2, prio=70,
         note="Impact impactGlass_light/medium + sentez buz ışıltısı + süpürme", also=("Frost",))

    def glacier(k):
        L.seed(400 + k)
        return L.mix((fam(I, "impactGlass_heavy")[k], 0, 0), (L.crackle(0.9, 140, 900, 6000), 0.05, -6), (L.thump(90, 40, 0.3, 0.25, 0), 0, -9))
    emit("Glacier", "Faces", [glacier(k) for k in range(3)], FACE, voices=2, prio=70,
         note="Impact impactGlass_heavy + sentez yayılan buz çatırtısı + gümleme")
    ff = fam(S, "forceField")

    def shield(k):
        L.seed(420 + k)
        rise = L.sine_sweep(380, 820, 0.5) * L.adsr(int(0.5 * L.SR), a=0.05, d=0.45, s=0, r=0)
        return L.mix((ff[k], 0, 0), (rise.astype(np.float32), 0, -12))
    emit("ShieldFace", "Faces", [shield(k) for k in range(3)], FACE - 1, voices=2, prio=70,
         note="Sci-fi forceField + sentez yükselen ton", also=("ShieldUp",))
    emit("TurretDeploy", "Faces", [L.mix((m, 0, 0), (L.cut(p, 0, 0.3), 0.05, -5)) for m, p in zip(fam(I, "impactMetal_medium", 2), fam(D, "phaserUp", 2, key="short"))],
         FACE - 2, voices=2, prio=90, note="Impact impactMetal_medium + Digital phaserUp")
    emit("TurretShot", "Faces", fam(S, "laserSmall"), SOFT, voices=3, cooldown=0.05, prio=150,
         note="Sci-fi laserSmall (5)", also=("Shot",))

    def acid(k):
        L.seed(440 + k)
        h = L.hp(L.noise(0.6), 3000) * L.adsr(int(0.6 * L.SR), a=0.02, d=0.58, s=0, r=0) * (0.6 + 0.4 * np.sin(2 * np.pi * 9 * L.tvec(0.6)))
        return L.mix((L.cut(K(S, "slime_000"), 0, 0.5), 0, 0), (h.astype(np.float32), 0.03, -7))
    emit("AcidCloud", "Faces", [acid(k) for k in range(2)], FACE - 1, voices=2, prio=80, note="Sci-fi slime_000 + sentez tıslama", also=("Hiss",))

    def vortex(k):
        L.seed(460 + k)
        n = L.noise(0.9, "pink")
        t = L.tvec(0.9)
        out = np.zeros_like(n)
        blk = 256
        for i in range(0, len(n), blk):
            f = 600 + 500 * np.sin(2 * np.pi * 3.2 * t[i]) + 900 * t[i]
            sos = L.signal.butter(2, [max(80, f * 0.7), f * 1.4], btype="bandpass", fs=L.SR, output="sos")
            out[i:i + blk] = L.signal.sosfilt(sos, n[i:i + blk])
        out *= L.adsr(len(out), a=0.15, d=0.75, s=0, r=0)
        return L.mix((out.astype(np.float32), 0, 0), (fam(D, "phaseJump")[k], 0.05, -9))
    emit("Vortex", "Faces", [vortex(k) for k in range(2)], FACE - 1, voices=2, prio=80, note="sentez dönen süpürme + Digital phaseJump")
    L.seed(480)
    fuse = L.hp(L.noise(0.25), 4000) * L.adsr(int(0.25 * L.SR), a=0.01, d=0.24, s=0, r=0)
    emit("BombPlace", "Faces", [L.mix((m, 0, 0), (fuse.astype(np.float32), 0.04, -9)) for m in fam(I, "impactMetal_light", 2)],
         FACE - 3, voices=2, prio=90, note="Impact impactMetal_light + sentez fitil tıslaması")
    emit("BombTick", "Faces", [K(IF, "tick_001")], UI + 1, voices=4, cooldown=0.05, prio=170, note="Interface tick_001", also=("Tick",))
    emit("BombExplode", "Faces", [L.mix((L.cut(crunch_long[k], 0, 1.4), 0, 0), (L.cut(lowx[1], 0, 1.4), 0, -3)) for k in range(2)],
         BIG, voices=2, prio=60, note="Sci-fi explosionCrunch (uzun) + lowFrequency_explosion_001", fout=180)
    emit("Twin", "Faces", [L.mix((K(IF, f"pluck_00{1 + k}"), 0, 0), (light[k % len(light)], 0.03, -3)) for k in range(2)],
         FACE - 3, voices=2, prio=90, note="Interface pluck + hafif zar vuruşu", also=("Pop",))

    def bless(k):
        L.seed(500 + k)
        bright = fam(D, "powerUp", key="long")[k]
        return L.mix((L.cut(bright, 0, 0.6), 0, -4), (L.chord([1046.5, 1318.5, 1568.0, 2093.0], 1.0, 0.8, 0.045), 0.02, 0))
    emit("Blessing", "Faces", [bless(k) for k in range(2)], FACE - 1, voices=2, prio=80, note="Digital powerUp + sentez majör akor çanları", also=("Bless",), fout=120)
    emit("Gold", "Faces", [L.mix((x, 0, 0), (L.bell(2093, 0.4, 0.3, metal=True), 0.01, -10)) for x in fam(C, "chips-stack", 3)],
         FACE - 3, voices=3, prio=90, note="Casino chips-stack + sentez metal 'tın'")

    def erupt(k):
        L.seed(520 + k)
        rumble = L.lp(L.noise(0.9, "brown"), 220) * L.adsr(int(0.9 * L.SR), a=0.03, d=0.87, s=0, r=0)
        return L.mix((L.cut(lowx[0], 0, 1.0), 0, 0), (L.cut(crunch_short[k + 1], 0, 0.7), 0.02, -4), (rumble.astype(np.float32), 0, -4))
    emit("Eruption", "Faces", [erupt(k) for k in range(2)], BIG, voices=2, prio=70, note="Sci-fi lowFrequency_explosion + explosionCrunch + gürleme", fout=150)

    def levit(k):
        L.seed(540 + k)
        return L.mix((L.whoosh(0.7, 300, 2600, 1.0, 0.7), 0, 0), (L.cut(fam(D, "phaserUp", key="short")[k + 2], 0, 0.5), 0.1, -6),
                     (L.pitch(ff[k + 2], 1.5), 0.05, -10))
    emit("Levitate", "Faces", [levit(k) for k in range(2)], FACE - 1, voices=2, prio=80, note="sentez yükselen süpürme + Digital phaserUp + forceField (perde ×1.5)")

    def gale(k):
        L.seed(560 + k)
        n = L.noise(1.0, "pink")
        t = L.tvec(1.0)
        g = L.sweep_filter(n, 450 + 80 * k, 1300, "bandpass", 0.9) * (0.65 + 0.35 * np.sin(2 * np.pi * 2.3 * t)) * L.adsr(len(n), a=0.25, d=0.75, s=0, r=0)
        return g.astype(np.float32)
    emit("Gale", "Faces", [gale(k) for k in range(2)], FACE - 2, voices=2, prio=80, note="sentez rüzgâr esintisi (LFO'lu süzülen gürültü)", fout=120)

    def blank(k):
        L.seed(580 + k)
        return L.mix((L.cut(K(IF, f"glitch_00{3 + k}"), 0, 0.05), 0, 0), (L.cut(K(D, "zap2"), 0, 0.25), 0.01, -4), (L.crackle(0.2, 500, 2000, 8000), 0, -6))
    emit("BlankSpark", "Faces", [blank(k) for k in range(2)], FACE - 1, voices=2, prio=80, note="Interface glitch + Digital zap + çıtırtı")

    # ------------------------------------------------------------ DÜŞMANLAR
    pm = fam(I, "impactPunch_medium")
    gl = fam(I, "impactGeneric_light")
    # 31 düzeltme ("eski hali gibi tok"): ana katman 31 öncesinin MakeThud gümü, Kenney vuruşu üstte kısık doku
    hit_tex = [L.mix((L.cut(pm[k], 0, 0.16), 0, 0), (gl[k], 0, -5)) for k in range(5)]
    emit("Hit", "Enemies", [thud_hit(old_thud(0.09, 150 * (1 + 0.03 * (k - 2)), 70, 0.25, 3100 + k), hit_tex[k], -12, 0.11) for k in range(5)],
         HIT, voices=4, cooldown=0.03, prio=110,
         note="eski güm (0.09 sn, 150→70 Hz) + Impact impactPunch_medium/impactGeneric_light −12 dB (0.11 sn, 3 kHz): zar düşmana çarpar")
    ph, mh = fam(I, "impactPunch_heavy"), fam(I, "impactMetal_heavy")
    kill_tex = [L.mix((L.cut(ph[k], 0, 0.3), 0, 0), (mh[k], 0.004, -3)) for k in range(5)]
    emit("Kill", "Enemies", [thud_hit(old_thud(0.16, 120 * (1 + 0.03 * (k - 2)), 45, 0.35, 3200 + k), kill_tex[k], -10, 0.2) for k in range(5)],
         HIT + 2, voices=3, cooldown=0.03, prio=100,
         note="eski güm (0.16 sn, 120→45 Hz) + Impact impactPunch_heavy/impactMetal_heavy −10 dB (0.2 sn, 3 kHz): öldüren vuruş")
    deaths = []
    for k in range(4):
        L.seed(600 + k)
        deaths.append(L.mix((L.lp(L.cut(crunch_short[k % len(crunch_short)], 0, 0.25), 2500), 0, 0), (L.cut(fam(I, "impactMetal_light")[k], 0, 0.15), 0.03, -10)))
    emit("EnemyDeath", "Enemies", deaths, HIT - 2, voices=4, cooldown=0.03, prio=140, note="Sci-fi explosionCrunch (kısa, alçak geçiren) + metal kırıntı", also=("Poof",))
    emit("EnemyDeathBig", "Enemies", [L.mix((L.cut(crunch_short[k], 0, 0.6), 0, 0), (L.cut(lowx[0], 0, 0.5), 0, -6)) for k in range(2)],
         FACE, voices=2, prio=80, note="Sci-fi explosionCrunch + lowFrequency_explosion")
    emit("ShieldBlock", "Enemies", [L.cut(x, 0, 0.35) for x in fam(I, "impactPlate_medium", 4)], HIT, voices=3, cooldown=0.04, prio=110,
         note="Impact impactPlate_medium: ön kalkana çarpma (çınlayan plaka)")
    emit("CrystalShieldBreak", "Enemies", fam(I, "impactGlass_heavy", 4), HIT + 1, voices=3, prio=100, note="Impact impactGlass_heavy")
    emit("WardenShield", "Enemies", [L.cut(L.pitch(ff[k], 1.4), 0, 0.5) for k in range(2)], SOFT, voices=2, cooldown=0.2, prio=150,
         note="Sci-fi forceField (perde ×1.4, kısa)")
    emit("Split", "Enemies", [L.mix((x, 0, 0), (L.cut(crunch_short[k], 0, 0.15), 0, -5)) for k, x in enumerate(fam(I, "impactGlass_medium", 3))],
         HIT, voices=3, prio=110, note="Impact impactGlass_medium + kısa ezilme")
    emit("CourierShot", "Enemies", fam(S, "laserRetro"), SOFT, voices=3, cooldown=0.05, prio=140, note="Sci-fi laserRetro (5)")
    emit("CourierImpact", "Enemies", [L.cut(x, 0, 0.2) for x in fam(I, "impactMetal_light", 4)], SOFT - 1, voices=3, cooldown=0.04, prio=150,
         note="Impact impactMetal_light (kısa)")
    emit("HoundBlast", "Enemies", [L.pitch(L.cut(x, 0, 0.8), 1.1) for x in crunch_short[:2]], FACE + 1, voices=2, prio=70, note="Sci-fi explosionCrunch (perde ×1.1)")
    emit("EnemyWarp", "Enemies", [L.lp(x, 3500) for x in fam(D, "phaseJump")], -31, voices=2, cooldown=0.15, prio=220,
         note="Digital phaseJump (alçak geçiren, çok kısık)")
    emit("EliteWarp", "Enemies", [L.pitch(x, 0.72) for x in fam(D, "phaseJump", 2)], -24, voices=1, cooldown=0.3, prio=120, note="Digital phaseJump (perde ×0.72)")
    tf = K(S, "thrusterFire_001")
    emit("VentEruption", "Enemies", [L.mix((L.cut(lowx[0], 0, 0.8), 0, 0), (L.fade(L.cut(tf, 1.0 + k, 0.6), 30, 250), 0, -2)) for k in range(2)],
         FACE - 2, voices=2, prio=100, note="Sci-fi lowFrequency_explosion + thrusterFire", fout=150)

    # ------------------------------------------------------------ BARİKAT / CORE
    emit("BarrierHit", "Core", [L.lp(L.cut(x, 0, 0.25), 1500) for x in fam(S, "impactMetal")], -27, voices=3, cooldown=0.06, prio=200,
         note="Sci-fi impactMetal (alçak gümleme, kısık)")
    emit("ShieldAbsorb", "Core", [L.mix((x, 0, 0), (L.cut(ff[k], 0, 0.25), 0, -8)) for k, x in enumerate(fam(I, "impactGlass_light", 3))],
         -25, voices=2, cooldown=0.08, prio=170, note="Impact impactGlass_light + forceField")

    def corehit(k):
        L.seed(620 + k)
        al = L.mix((L.beep(880, 0.05), 0, 0), (L.beep(880, 0.05), 0.09, 0))
        return L.mix((fam(I, "impactSoft_heavy")[k], 0, 0), (al, 0.02, -9))
    emit("CoreHit", "Core", [corehit(k) for k in range(2)], FACE - 2, voices=1, cooldown=0.4, prio=60, note="Impact impactSoft_heavy + sentez alarm sinyali")
    L.seed(640)
    beat = L.mix((L.thump(70, 45, 0.12, 0.09, 0.05), 0, 0), (L.thump(66, 42, 0.12, 0.09, 0.05), 0.17, -3))
    emit("CoreLow", "Core", [beat], -22, voices=1, cooldown=0.85, prio=60, note="sentez kalp atışı (çift gümleme)")
    emit("CoreDown", "Core", [L.mix((lowx[1], 0, 0), (L.cut(crunch_long[0], 0, 1.4), 0, -3))], BIG, voices=1, prio=20,
         note="Sci-fi lowFrequency_explosion_001 + explosionCrunch", fout=300)
    emit("ContinueRevive", "Core", [L.mix((fam(D, "powerUp", key="long")[0], 0, 0), (ff[1], 0.05, -6))], FACE, voices=1, prio=30,
         note="Digital powerUp + forceField", fout=120)

    # ------------------------------------------------------------ BOSS
    eng = K(S, "spaceEngineLow_000")
    seg = L.pitch(L.cut(eng, 0.5, 1.7), 0.85)
    seg = L.fade(seg * np.linspace(0.05, 1, len(seg)) ** 1.5, 1, 60)
    hitat = len(seg) / L.SR - 0.06
    arrive = L.mix((seg, 0, -3), (lowx[0], hitat, 3), (fam(I, "impactMining")[0], hitat, -4))
    emit("BossArrive", "Boss", [arrive], BIG, voices=1, prio=20, note="Sci-fi spaceEngineLow (yükselen) + lowFrequency_explosion", fout=250)
    emit("BossPhase", "Boss", [L.mix((x, 0, 0), (L.cut(lowx[0], 0, 0.5), 0, -6)) for x in fam(I, "impactMining", 3)], BIG, voices=1, prio=30,
         note="Impact impactMining + lowFrequency_explosion", fout=120)
    debris = fam(I, "impactMetal_light")
    death = L.mix((crunch_long[0], 0, 0), (lowx[1], 0, -2), (debris[0], 0.35, -8), (debris[2], 0.55, -10), (debris[4], 0.85, -12))
    emit("BossDeath", "Boss", [death], BIG + 1, voices=1, prio=10, note="Sci-fi explosionCrunch + lowFrequency_explosion_001 + dağılan metal", fout=400)
    trash = fam(D, "spaceTrash")
    plates = fam(I, "impactPlate_light")
    emit("BossShed", "Boss", [L.mix((L.cut(trash[k], 0, 0.8), 0, -3), (plates[k], 0.05, 0), (plates[k + 2], 0.22, -3)) for k in range(2)],
         FACE, voices=1, prio=40, note="Digital spaceTrash + Impact impactPlate_light")
    emit("BossFreeze", "Boss", [L.mix((x, 0, 0), (L.shimmer(2400, 0.8, 0.7, 10), 0.03, -10)) for x in fam(I, "impactGlass_heavy", 2)],
         FACE, voices=1, prio=40, note="Impact impactGlass_heavy + sentez buz ışıltısı")
    emit("BossSwallow", "Boss", [L.mix((L.pitch(x, 0.6), 0, 0), (L.cut(K(S, "slime_000"), 0, 0.3), 0.05, -9)) for x in fam(I, "impactSoft_heavy", 2)],
         FACE, voices=1, prio=40, note="Impact impactSoft_heavy (perde ×0.6, yutkunma) + slime")

    def spit(k):
        L.seed(660 + k)
        return L.mix((L.whoosh(0.3, 300, 1800, 0.9, 0.4), 0, -3), (L.cut(crunch_short[k], 0, 0.5), 0.2, 0))
    emit("BossSpit", "Boss", [spit(k) for k in range(2)], FACE, voices=1, prio=40, note="sentez süpürme + explosionCrunch")
    emit("BossShell", "Boss", [L.mix((L.pitch(ff[k], 0.8), 0, 0), (L.shimmer(3000, 0.8, 0.7, 14), 0.05, -9)) for k in range(2)],
         FACE - 1, voices=1, prio=40, note="Sci-fi forceField (perde ×0.8) + cam ışıltısı")
    gh = fam(I, "impactGlass_heavy")
    emit("BossShellBreak", "Boss", [L.mix((gh[k], 0, 0), (gh[k + 2], 0.06, -2), (L.cut(crunch_short[k], 0, 0.3), 0, -6)) for k in range(2)],
         FACE + 1, voices=1, prio=30, note="Impact impactGlass_heavy × 2 + ezilme")

    def steal(k):
        L.seed(680 + k)
        return L.mix((L.whoosh(0.35, 500, 2400, 0.9, 0.5), 0, -2), (fam(C, "chips-handle")[k], 0.1, 0))
    emit("BossSteal", "Boss", [steal(k) for k in range(2)], FACE, voices=1, prio=40, note="sentez süpürme + Casino chips-handle (kumarbaz)")

    # ------------------------------------------------------------ AKIŞ (müzikal olanlar 4. adımda: Jingles)
    emit("IntroCard", "Flow", [fam(IF, "maximize", key="soft")[0]], UI - 1, voices=1, prio=60, chan="Ui", note="Interface maximize (en yumuşak)")
    emit("CountTick", "Flow", [K(IF, "tick_002")], SOFT, voices=1, cooldown=0.2, prio=60, chan="Ui", note="Interface tick_002")
    glass = fam(IF, "glass", key="long")
    emit("Star", "Flow", [glass[0]], FACE - 2, voices=3, cooldown=0.05, prio=50, chan="Ui", note="Interface glass (en uzun): perde yıldızda kod")
    emit("CrystalTick", "Flow", [L.cut(K(IF, "tick_004"), 0, 0.05)], -29, voices=2, cooldown=0.03, prio=200, chan="Ui", note="Interface tick_004")
    confs = fam(IF, "confirmation")
    emit("CrystalTotal", "Flow", [L.mix((confs[0], 0, 0), (glass[1], 0.02, -8))], SOFT + 2, voices=1, prio=50, chan="Ui", note="Interface confirmation + glass")
    emit("Unlock", "Flow", [L.mix((L.cut(fam(D, "powerUp", key="long")[1], 0, 0.7), 0, -3), (L.chord([784, 988, 1175, 1568], 1.0, 0.8, 0.05), 0.04, 0))],
         FACE - 1, voices=1, prio=40, chan="Ui", note="Digital powerUp + sentez akor", fout=150)

    def alarm(pulses, k=0):
        L.seed(700 + k)
        one = (L.sine_sweep(560, 920, 0.32, "lin") * L.adsr(int(0.32 * L.SR), a=0.02, d=0.0, s=1, r=0.06)).astype(np.float32)
        one = L.mix((one, 0, 0), (L.pitch(one, 1.5), 0, -10))
        return L.mix(*[(one, i * 0.42, 0) for i in range(pulses)])
    emit("BigWave", "Flow", [alarm(1)], FACE - 2, voices=1, prio=40, note="sentez alarm (tek)")
    emit("FinalAssault", "Flow", [alarm(2, 1)], FACE - 1, voices=1, prio=30, note="sentez alarm (iki)")

    # ------------------------------------------------------------ DRAFT / DÜKKAN
    emit("DraftOpen", "Draft", [K(C, "card-fan-1"), K(C, "card-fan-2")], SOFT, voices=1, prio=60, chan="Ui", note="Casino card-fan")
    emit("CardPick", "Draft", fam(C, "card-slide", 4, key="short"), UI + 1, voices=2, cooldown=0.04, prio=70, chan="Ui", note="Casino card-slide (kısa 4)")
    emit("CardPlace", "Draft", fam(C, "card-place"), SOFT + 2, voices=2, prio=50, chan="Ui", note="Casino card-place: 'şak'")

    def merge(k):
        L.seed(720 + k)
        arp = L.mix(*[(L.bell(f, 0.4, 0.35), i * 0.055, -2 * i) for i, f in enumerate((1046.5, 1318.5, 1568.0, 2093.0))])
        return L.mix((fam(C, "card-place")[k], 0, 0), (arp, 0.03, -4))
    emit("CardMerge", "Draft", [merge(k) for k in range(2)], FACE - 2, voices=1, prio=40, chan="Ui", note="Casino card-place + sentez yükselen çanlar")
    errs = fam(IF, "error", key="soft")
    emit("Invalid", "Draft", errs[:2], UI + 2, voices=1, cooldown=0.15, prio=60, chan="Ui", note="Interface error (en yumuşak 2)")
    emit("Undo", "Draft", fam(C, "card-shove", 3), UI + 2, voices=1, prio=60, chan="Ui", note="Casino card-shove")
    emit("Confirm", "Draft", confs[1:3], SOFT, voices=1, prio=50, chan="Ui", note="Interface confirmation")
    emit("Skip", "Draft", [fam(IF, "minimize", key="soft")[0]], UI, voices=1, prio=60, chan="Ui", note="Interface minimize")
    emit("ShopOpen", "Draft", [L.lp(x, 8000) for x in fam(S, "doorOpen", 2)], SOFT, voices=1, prio=60, chan="Ui", note="Sci-fi doorOpen (hava kilidi)")
    emit("Buy", "Draft", [L.mix((x, 0, 0), (confs[0], 0.03, -6)) for x in fam(C, "chips-stack", 3)], SOFT + 2, voices=2, prio=50, chan="Ui",
         note="Casino chips-stack + Interface confirmation: dükkanda alım")
    emit("NotEnough", "Draft", errs[2:4] or errs[:2], UI + 2, voices=1, cooldown=0.2, prio=60, chan="Ui", note="Interface error")
    emit("Coin", "Draft", [L.cut(K(C, n), 0, 0.12) for n in ("chip-lay-1", "chip-lay-2", "chips-collide-2")], -29, voices=3, cooldown=0.03, prio=200,
         note="Casino chip-lay / chips-collide: scrap kazanma")

    # ------------------------------------------------------------ ARAYÜZ
    emit("UiClick", "UI", [K(U, f"click{k}") for k in (1, 3, 4)], UI, voices=2, cooldown=0.04, prio=40, chan="Ui", note="UI Audio click")
    emit("UiBack", "UI", fam(IF, "back", 2), UI, voices=1, cooldown=0.05, prio=40, chan="Ui", note="Interface back")
    emit("UiTab", "UI", [x for x in fam(U, "switch", 3, key="short")], UI, voices=1, cooldown=0.05, prio=40, chan="Ui", note="UI Audio switch (kısa)")
    emit("UiOpen", "UI", [fam(IF, "maximize", key="soft")[1]], UI - 3, voices=1, cooldown=0.1, prio=80, chan="Ui", note="Interface maximize (çok kısık)")
    emit("UiClose", "UI", [fam(IF, "minimize", key="soft")[1]], UI - 3, voices=1, cooldown=0.1, prio=80, chan="Ui", note="Interface minimize (çok kısık)")
    emit("MarketBuy", "UI", [L.mix((confs[k], 0, 0), (glass[1 + k], 0.02, -6)) for k in range(2)], SOFT + 2, voices=1, prio=40, chan="Ui",
         note="Interface confirmation + glass (kristal)")
    emit("Locked", "UI", [errs[0]], UI + 2, voices=1, cooldown=0.2, prio=60, chan="Ui", note="Interface error")
    emit("HangarBuy", "UI", [L.mix((L.cut(fam(D, "phaserUp", key="short")[0], 0, 0.4), 0, 0), (confs[2], 0.12, -4))], SOFT + 2, voices=1, prio=40, chan="Ui",
         note="Digital phaserUp + Interface confirmation (Flux)")
    emit("Equip", "UI", [L.mix((fam(C, "card-place")[1], 0, 0), (L.cut(fam(I, "impactMetal_light")[1], 0, 0.15), 0.01, -10))], SOFT, voices=1, prio=50, chan="Ui",
         note="Casino card-place + metal tık")
    emit("DailyClaim", "UI", [L.mix((confs[3], 0, 0), (glass[2], 0.03, -6), (fam(C, "chips-stack")[0], 0.06, -8))], SOFT + 3, voices=1, prio=40, chan="Ui",
         note="Interface confirmation + glass + chips")
    emit("ChestOpen", "UI", [L.mix((L.lp(fam(S, "doorOpen")[0], 8000), 0, -2), (L.cut(fam(D, "powerUp", key="long")[2], 0, 0.8), 0.15, 0))], FACE - 1, voices=1, prio=40,
         chan="Ui", note="Sci-fi doorOpen + Digital powerUp", fout=120)
    emit("Select", "UI", fam(IF, "select", 3, key="short"), UI, voices=1, cooldown=0.05, prio=50, chan="Ui", note="Interface select (kısa)")
    emit("Callout", "UI", [K(IF, "pluck_001")], UI - 2, voices=1, cooldown=0.3, prio=90, chan="Ui", note="Interface pluck")

    # ------------------------------------------------------------ 38: 35'in yeni görsellerinin sesleri (hepsi kendi tohumuyla, en sonda:
    # öncekilerin çıktısı değişmesin)
    def bubbles(dur, count, seed, f=(110, 330)):
        """Lav kabarcıkları: kısa yukarı kayan 'blup'lar, sona doğru sıklaşır."""
        rng = np.random.default_rng(seed)
        out = np.zeros(int(dur * L.SR), dtype=np.float32)
        for i in range(count):
            t0 = dur * (1 - (1 - rng.uniform(0, 1)) ** 1.6)   # sona doğru sık
            ln = rng.uniform(0.035, 0.075)
            f0 = rng.uniform(*f)
            b = (L.sine_sweep(f0, f0 * rng.uniform(1.8, 2.6), ln) * L.expdecay(ln, ln * 0.9)).astype(np.float32)
            a = int(t0 * L.SR)
            n = min(len(b), len(out) - a)
            if n > 0:
                out[a:a + n] += b[:n] * rng.uniform(0.4, 1.0)
        return out

    def erupt_warn(k):
        L.seed(740 + k)
        d = 0.9
        rumble = L.saturate(L.lp(L.noise(d, "brown"), 200) * 3, 1.8) * L.adsr(int(d * L.SR), a=0.78, d=0.0, s=1, r=0.12, curve=0.7)
        crack = L.crackle(0.8, 50, 250, 2200, decay=False) * np.linspace(0.3, 1, int(0.8 * L.SR)).astype(np.float32)
        return L.mix((rumble.astype(np.float32), 0, -4), (bubbles(d, 16, 7400 + k, (170, 420)), 0, 0), (crack, 0.05, -6))
    emit("EruptionWarn", "Faces", [erupt_warn(k) for k in range(2)], FACE - 4, voices=2, prio=90,
         note="38 (Eruption'ın kızarması, 0.8 sn): lav kabarcıkları + yükselen sentez gürleme −4 dB + yer çatırtısı −6 dB", fout=80)

    def hover(k):
        L.seed(760 + k)
        d = 0.4
        tone = L.sine_sweep(420 * (1 + 0.06 * k), 760 * (1 + 0.06 * k), d) * (0.75 + 0.25 * np.sin(2 * np.pi * 14 * L.tvec(d)))
        tone = tone * L.adsr(int(d * L.SR), a=0.06, d=d - 0.06, s=0, r=0)
        air = L.whoosh(d, 900, 3200, 1.0, 0.35)
        return L.mix((tone.astype(np.float32), 0, -2), (air, 0, -4), (L.cut(L.pitch(ff[k], 1.8), 0, d), 0, -10))
    emit("LevitateHover", "Faces", [hover(k) for k in range(3)], UI - 2, voices=2, cooldown=0.06, prio=190,
         note="38 (havadaki her düşman, kısık): yükselen titreşimli ton + hava süpürmesi + forceField (perde ×1.8)")

    def land(k):
        L.seed(780 + k)
        dust = L.bp(L.noise(0.3, "pink"), 300, 2400, 2) * L.adsr(int(0.3 * L.SR), a=0.005, d=0.29, s=0, r=0, curve=1.2)
        return L.mix((L.saturate(L.thump(95 + 8 * k, 45, 0.2, 0.13, 0.12), 2.5), 0, -3), (dust.astype(np.float32), 0, 0),
                     (L.lp(fam(I, "impactSoft_medium")[k], 2200), 0, -6))
    emit("LevitateLand", "Faces", [land(k) for k in range(3)], HIT - 6, voices=3, cooldown=0.04, prio=160,
         note="38 (Levitate'te iniş): toz pufu + doyurulmuş sentez gümleme −3 dB + Impact impactSoft_medium (2.2 kHz) −6 dB")

    def glacier_area(k):
        L.seed(800 + k)
        d = 2.0
        cold = L.sweep_filter(L.noise(d, "pink"), 6500, 2600, "bandpass", 0.9) * L.adsr(int(d * L.SR), a=0.3, d=d - 0.3, s=0, r=0, curve=1.3)
        rng = np.random.default_rng(8000 + k)
        tinks = L.mix(*[(L.bell(rng.uniform(2600, 4600), 0.3, 0.22), rng.uniform(0.15, 1.4), -rng.uniform(4, 12)) for _ in range(6)])
        creak = L.crackle(1.2, 40, 300, 2500)
        return L.mix((cold.astype(np.float32), 0, 0), (tinks, 0, -8), (creak, 0.1, -14))
    emit("GlacierArea", "Faces", [glacier_area(k) for k in range(2)], SOFT - 2, voices=1, cooldown=0.3, prio=150,
         note="38 (Glacier yaması kurulunca): soğuk hava (süzülen gürültü) + buz çınlamaları + hafif çatırtı", fout=300)

    def gale_area(k):
        L.seed(820 + k)
        d = 2.4
        t = L.tvec(d)
        wind = L.sweep_filter(L.noise(d, "pink"), 380 + 40 * k, 950, "bandpass", 0.8)
        gust = 0.6 + 0.4 * np.sin(2 * np.pi * (1.1 + 0.2 * k) * t + 1.0 * k)
        wind = wind * gust * L.adsr(int(d * L.SR), a=0.45, d=0.0, s=1, r=1.2, curve=1.4)
        whistle = np.sin(2 * np.pi * np.cumsum(1150 + 60 * np.sin(2 * np.pi * 0.9 * t)) / L.SR) * L.adsr(int(d * L.SR), a=0.7, d=0, s=1, r=1.3)
        return L.mix((wind.astype(np.float32), 0, 0), (whistle.astype(np.float32), 0, -22))
    emit("GaleArea", "Faces", [gale_area(k) for k in range(2)], SOFT - 2, voices=1, cooldown=0.3, prio=150,
         note="38 (Gale koridoru açılınca): esen rüzgâr (süzülen gürültü, esinti) + hafif ıslık", fout=400)

    def thunder(k):
        L.seed(840 + k)
        d = 2.6
        rng = np.random.default_rng(8400 + k)
        n = int(d * L.SR)
        t = L.tvec(d)
        rollenv = np.zeros(n, dtype=np.float32)
        for j in range(4):   # yuvarlanan gürleme: art arda sönen kabarışlar
            c = 0.08 + j * rng.uniform(0.25, 0.45)
            rollenv += (rng.uniform(0.5, 1.0) * np.exp(-((t - c) / 0.18) ** 2 * (t < c)) * np.exp(-np.clip(t - c, 0, None) / 0.5)).astype(np.float32)
        roll = L.saturate(L.lp(L.noise(d, "brown"), 320) * 3, 3.5) * rollenv
        mid = L.bp(L.noise(d, "pink"), 180, 800, 2) * rollenv   # telefon hoparlörü 300 Hz altını veremez: gürlemenin orta bandı
        crack = L.hp(L.noise(0.25), 1200) * L.adsr(int(0.25 * L.SR), a=0.002, d=0.24, s=0, r=0, curve=0.6)
        boom = L.pitch(L.lp(lowx[k % 2], 500), 0.75)
        return L.mix((at(roll.astype(np.float32), -20), 0, 0), (at(mid.astype(np.float32), -20), 0, -6), (crack.astype(np.float32), 0, -14), (L.crackle(0.9, 90, 400, 3000), 0, -8), (boom, 0.02, -5))
    emit("StormThunder", "Env", [thunder(k) for k in range(3)], SOFT + 1, voices=2, cooldown=0.4, prio=170,
         note="38 (Storm Giant'ın şimşekleri): uzak gök gürültüsü: sentez yuvarlanan gürleme (doyurulmuş) + orta bant 180–800 Hz −6 dB + çatırtı −8 dB + lowFrequency_explosion (×0.75) −5 dB", fout=500)

    # ------------------------------------------------------------ manifest
    if not ONLY:
        path = os.path.join(SFX_DIR, "manifest.tsv")
        with open(path, "w", encoding="utf-8") as f:
            f.write("# id\tvolume\tpitchMin\tpitchMax\tmaxVoices\tstealOldest\tcooldown\tpriority\tgroup\tclips\tnote\n")
            for sid, files, vol, p0, p1, voices, steal, cd, prio, chan, note in MANIFEST:
                f.write(f"{sid}\t{vol:.2f}\t{p0:.3f}\t{p1:.3f}\t{voices}\t{int(steal)}\t{cd:.3f}\t{prio}\t{chan}\t{','.join(files)}\t{note}\n")
        print("manifest:", len(MANIFEST), "kimlik")


if __name__ == "__main__":
    main()
