"""71 (1.2, madde 4): çeviri tablosu üretici + denetleyici.
Kullanım: python build_lang.py <KOD> <dil_kaynak.txt> <Loc_TR.txt> <keys.json> <çıktı Loc_<KOD>.txt>
Kaynak biçimi: "index<TAB>metin" (index = keys.json sırası; \\n kaçışlı). Bölüm başlıkları Loc_TR.txt'den alınır.
Denetim: {n} yer tutucuları ve \\n sayısı İngilizce anahtarla aynı olmalı; sekme / boş metin yok; atlanan index'ler raporlanır."""
import sys, json, re

code, src, trpath, keypath, outpath = sys.argv[1:6]
keys = json.load(open(keypath, encoding="utf-8"))
idx_of = {en: i for i, (en, _) in enumerate(keys)}
tr = {}
errors, warns = [], []
for ln, line in enumerate(open(src, encoding="utf-8").read().split("\n"), 1):
    if not line.strip() or line.startswith("#"):
        continue
    if "\t" not in line:
        errors.append("satır %d: sekme yok" % ln); continue
    i, text = line.split("\t", 1)
    i = int(i)
    if "\t" in text: errors.append("index %d: fazladan sekme" % i)
    if not text.strip(): errors.append("index %d: boş" % i)
    if i in tr: errors.append("index %d: iki kez" % i)
    if not 0 <= i < len(keys): errors.append("index %d: aralık dışı" % i); continue
    tr[i] = text

ph = re.compile(r"\{\d+[^}]*\}")
for i, text in tr.items():
    en = keys[i][0]
    if sorted(ph.findall(en)) != sorted(ph.findall(text)):
        errors.append("index %d: yer tutucu %s ≠ %s  | %s" % (i, ph.findall(en), ph.findall(text), en[:60]))
    if en.count("\\n") != text.count("\\n"):
        errors.append("index %d: \\n %d ≠ %d  | %s" % (i, en.count("\\n"), text.count("\\n"), en[:60]))
    if text.rstrip() != text or text.lstrip() != text:
        warns.append("index %d: baş/son boşluk" % i)

missing = [i for i in range(len(keys)) if i not in tr]
names = {"ID": "Endonezce", "RU": "Rusça", "PT_BR": "Portekizce (Brezilya)", "ES": "İspanyolca", "DE": "Almanca"}
out = ["# DiceSiege — %s tablo (71, 1.2 madde 4). Satır: İngilizce<TAB>%s; \\n = satır sonu." % (names.get(code, code), code),
       "# Bu dosya Tools/Localization/tr_%s.txt'den üretilir (build_lang.py); elle düzenlenirse kaynak da güncellenmeli." % code.lower(),
       "# Tabloda olmayan anahtar İngilizce görünür."]
n = 0
started = False
for line in open(trpath, encoding="utf-8").read().split("\n"):
    if line.startswith("# ") and "\t" not in line:
        if not started:  # dosya başlığı satırlarını atla (ilk boş satıra kadar)
            continue
        out.append(""); out.append(line); continue
    if not line.strip():
        started = True; continue
    if "\t" not in line: continue
    en = line.split("\t", 1)[0]
    i = idx_of.get(en)
    if i is None: errors.append("TR satırı keys.json'da yok: %s" % en[:60]); continue
    if i in tr:
        out.append(en + "\t" + tr[i]); n += 1

print("%s: %d satır yazıldı / %d anahtar; eksik index: %s" % (code, n, len(keys), missing))
for w in warns: print("UYARI", w)
for e in errors: print("HATA", e)
if errors: sys.exit(1)
open(outpath, "w", encoding="utf-8", newline="\n").write("\n".join(out) + "\n")
print("yazıldı:", outpath)
