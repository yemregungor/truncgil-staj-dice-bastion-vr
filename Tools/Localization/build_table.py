"""33: tr_table.py -> Assets/_Project/Resources/Localization/Loc_TR.txt (TSV). Kullanım: python build_table.py tr_table.py <çıktı>"""
import sys, importlib.util
spec = importlib.util.spec_from_file_location("t", sys.argv[1]); t = importlib.util.module_from_spec(spec); spec.loader.exec_module(t)
out = ["# DiceSiege — Türkçe tablo (33, Design Session #33, K6). Satır: İngilizce<TAB>Türkçe; \\n = satır sonu.",
       "# Bu dosya Tools/Localization/tr_table.py'den üretilir (build_table.py); elle düzenlenirse kaynak da güncellenmeli.",
       "# 48 (15): özel isimler de çevrilir (33'ün K7'si geri alındı; yalnız Boss kalır)."]
seen = {}
def esc(s): return s.replace("\t", "\\t").replace("\n", "\\n")
n = 0
for name, pairs in t.SECTIONS:
    out.append("")
    out.append("# " + name)
    for en, tr in pairs:
        if en in seen:
            if seen[en] != tr: raise SystemExit("conflict: %r -> %r / %r" % (en, seen[en], tr))
            continue
        seen[en] = tr
        out.append(esc(en) + "\t" + esc(tr))
        n += 1
open(sys.argv[2], "w", encoding="utf-8", newline="\n").write("\n".join(out) + "\n")
print(n, "rows")
