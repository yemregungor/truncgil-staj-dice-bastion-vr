"""33: koddaki Loc.T / Loc.F / Text şablonlarının tr_table.py'de karşılığı var mı (eksik anahtar listesi). Kullanım: python check_keys.py [proje kökü]"""
import re, glob, importlib.util, sys, os
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "..", "..")
spec = importlib.util.spec_from_file_location("t", os.path.join(HERE, "tr_table.py")); t = importlib.util.module_from_spec(spec); spec.loader.exec_module(t)
table = {}
for _, pairs in t.SECTIONS:
    for en, tr in pairs: table.setdefault(en, tr)
def unescape(s): return bytes(s, 'utf-8').decode('unicode_escape').encode('latin-1').decode('utf-8') if '\\' in s else s
LIT = re.compile(r'"((?:[^"\\]|\\.)*)"')
missing = {}; used = set()
for f in glob.glob(os.path.join(ROOT, 'Assets', '_Project', 'Scripts', '**', '*.cs'), recursive=True):
    src = open(f, encoding='utf-8').read()
    for m in re.finditer(r'\bLoc\.(T|F|TU)\(|\bText\(', src):
        i = m.end(); depth = 1; j = i; instr = False
        while j < len(src) and depth > 0:
            c = src[j]
            if instr:
                if c == '\\': j += 2; continue
                if c == '"': instr = False
            else:
                if c == '"': instr = True
                elif c == '(': depth += 1
                elif c == ')': depth -= 1
            j += 1
        arg = src[i:j-1]
        # only first argument for F/Text (format) -- but ternaries inside first arg: split at top-level comma
        d = 0; k = 0; instr = False; cut = len(arg)
        while k < len(arg):
            c = arg[k]
            if instr:
                if c == '\\': k += 2; continue
                if c == '"': instr = False
            else:
                if c == '"': instr = True
                elif c in '([{': d += 1
                elif c in ')]}': d -= 1
                elif c == ',' and d == 0: cut = k; break
            k += 1
        first = arg[:cut]
        for lm in LIT.finditer(first):
            s = lm.group(1).replace('\\n', '\n').replace('\\"', '"').replace('\\\\', '\\')
            if not re.search(r'[A-Za-z]', s): continue
            used.add(s)
            if s not in table: missing.setdefault(s, []).append(os.path.relpath(f, ROOT))
# arrays fed through Loc.T(var)
for arr in [("FACE","UPGRADE","ITEM","REPAIR"), ("REPAIR","FACE","POWER"), ("DICE","CORE")]:
    for s in arr:
        used.add(s)
        if s not in table: missing.setdefault(s, []).append('array')
print("used keys:", len(used), "missing:", len(missing))
for k, v in missing.items(): print("  MISSING %r  (%s)" % (k, ', '.join(sorted(set(v)))))
