using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DiceSiege.Data;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 51: zorluk modelinin raporu ve testleri (MCP'den de çağrılır). Yalnız editör. Oyuna hiçbir şey yazmaz: çıktılar
    /// Docs/Balance/ altına (CSV) ve dönen metne.
    /// </summary>
    public static class DifficultyReport
    {
        public const string TablePath = "Docs/Balance/difficulty_table.csv";

        public static string ProjectPath(string rel) => Path.Combine(Directory.GetParent(Application.dataPath).FullName, rel);

        /// <summary>40 seviye × profiller. Z yalnız hedef profilde (zPprofile). CSV'ye yazar, özet döner.</summary>
        public static string RunAll(int seeds = 16, string zProfile = "avg", string csvPath = TablePath, int from = 1, int to = 0)
        {
            var g = DmGame.Load(out string err);
            if (g == null) return "HATA: " + err;
            var set = DmProfileSet.Load();
            if (set == null || set.profiles.Count == 0) return "HATA: " + DmProfileSet.DefaultPath + " yok.";
            if (to <= 0 || to > g.Total) to = g.Total;
            var rows = new List<DmLevelResult>();
            var sb = new StringBuilder();
            var t0 = DateTime.Now;
            try
            {
                for (int n = from; n <= to; n++)
                {
                    foreach (var p in set.profiles)
                    {
                        if (EditorUtility.DisplayCancelableProgressBar("Zorluk modeli", "L" + n + " · " + p.name,
                                (n - from) / (float)Mathf.Max(1, to - from + 1))) return "İptal edildi.";
                        rows.Add(DmEval.Full(g, set, p, n, seeds, null, p.name == zProfile));
                    }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            var csv = new StringBuilder();
            csv.AppendLine(DmEval.CsvHeader);
            foreach (var r in rows) csv.AppendLine(DmEval.CsvRow(g, r));
            if (!string.IsNullOrEmpty(csvPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ProjectPath(csvPath)));
                File.WriteAllText(ProjectPath(csvPath), csv.ToString());
            }
            sb.AppendLine("seeds " + seeds + " · " + (DateTime.Now - t0).TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " sn · " + csvPath);
            foreach (var grp in rows.GroupBy(r => r.Number))
            {
                var z = grp.FirstOrDefault(r => r.Profile == zProfile);
                sb.Append("L").Append(grp.Key).Append(" Z ").Append(z != null ? (z.ZBelow ? "<" : z.ZAbove ? ">" : "") + DmEval.F(z.Z) : "—");
                foreach (var r in grp) sb.Append(" | ").Append(r.Profile).Append(" core ").Append(DmEval.F(r.Core)).Append(" loss ").Append(DmEval.F(r.LossRate, "0.00"));
                sb.AppendLine();
            }
            return sb.ToString();
        }

        /// <summary>
        /// Adım 1 testi: modelin dalga planı (DmWavePlan) oyunun WaveSpawner'ıyla (BuildQueue + PlanSpread, özel metotlar
        /// yansımayla) aynı tohumdan birebir aynı mı. Play modunda çalışır (geçici, pasif bir WaveSpawner; sahneye bir şey yazılmaz).
        /// </summary>
        public static string PlanTest(int[] levels, int seeds = 5)
        {
            if (!EditorApplication.isPlaying) return "HATA: Play modunda çalıştırın (geçici WaveSpawner sahneyi kirletmesin).";
            var g = DmGame.Load(out string err);
            if (g == null) return "HATA: " + err;
            var src = UnityEngine.Object.FindFirstObjectByType<WaveSpawner>(FindObjectsInactive.Include);
            var go = new GameObject("DM_PlanTest");
            go.SetActive(false);
            var ws = go.AddComponent<WaveSpawner>();
            EditorUtility.CopySerialized(src, ws);
            var T = typeof(WaveSpawner);
            const BindingFlags bf = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var fLevel = T.GetField("level", bf);
            var fFlow = T.GetField("flow", bf);
            var fRecipe = T.GetField("_recipe", bf);
            var setCur = T.GetProperty("CurrentWave", bf).GetSetMethod(true);
            var mBuild = T.GetMethod("BuildQueue", bf);
            var mSpread = T.GetMethod("PlanSpread", bf);
            var fQueue = T.GetField("_queue", bf);
            var fElites = T.GetField("_elites", bf);
            var fGroups = T.GetField("_groups", bf);
            var fEliteTimes = T.GetField("_eliteTimes", bf);
            var fDur = T.GetField("_waveDuration", bf);
            var sb = new StringBuilder();
            int compared = 0, mismatch = 0, enemies = 0;
            try
            {
                foreach (int n in levels)
                {
                    var level = g.Level(n);
                    var planet = g.Planet(n);
                    var m = g.Modifiers(n);
                    ws.SetModifiers(m.WaveBudget, m.PrepTime, m.EliteCount, m.FinalBudget);
                    fLevel.SetValue(ws, level);
                    fFlow.SetValue(ws, planet.flow);
                    var waves = DmWavePlan.WavesOf(level);
                    int lvMis = 0, lvEnemies = 0;
                    for (int wi = 0; wi < waves.Count; wi++)
                    {
                        var wv = waves[wi];
                        setCur.Invoke(ws, new object[] { wi + 1 });
                        fRecipe.SetValue(ws, wv.recipe);
                        for (int s = 1; s <= seeds; s++)
                        {
                            int seed = n * 10007 + wi * 101 + s;
                            UnityEngine.Random.InitState(seed);
                            mBuild.Invoke(ws, new object[] { wv.recipe, level.RosterFor(wi + 1) });
                            var gameQueue = ((Queue<EnemyConfig>)fQueue.GetValue(ws)).Select(e => e != null ? e.name : "null").ToList();
                            var eliteList = (List<EnemyConfig>)fElites.GetValue(ws);
                            var gameBoss = new List<string>();
                            if (wv.recipe.kind == WaveKind.Boss) { gameBoss.AddRange(eliteList.Select(e => e.name)); eliteList.Clear(); }
                            var gameElites = eliteList.Select(e => e.name).ToList();
                            mSpread.Invoke(ws, null);
                            var groups = new List<string>();
                            foreach (var o in (System.Collections.IList)fGroups.GetValue(ws))
                            {
                                var ot = o.GetType();
                                groups.Add(((float)ot.GetField("time").GetValue(o)).ToString("0.0000", CultureInfo.InvariantCulture) + ":" +
                                           ot.GetField("count").GetValue(o) + ":" + ot.GetField("crowd").GetValue(o));
                            }
                            var eliteTimes = ((List<float>)fEliteTimes.GetValue(ws)).Select(x => x.ToString("0.0000", CultureInfo.InvariantCulture)).ToList();
                            float dur = (float)fDur.GetValue(ws);

                            UnityEngine.Random.InitState(seed);
                            var plan = DmWavePlan.Build(g, n, wv.recipe, wv.roster, wv.final, new DmUnityRng(), m);
                            var mq = plan.Queue.Select(e => e != null ? e.name : "null").ToList();
                            var mg = plan.Groups.Select(x => x.time.ToString("0.0000", CultureInfo.InvariantCulture) + ":" + x.count + ":" + x.crowd).ToList();
                            var me = plan.EliteTimes.Select(x => x.ToString("0.0000", CultureInfo.InvariantCulture)).ToList();
                            bool ok = gameQueue.SequenceEqual(mq) && gameElites.SequenceEqual(plan.Elites.Select(e => e.name)) &&
                                      gameBoss.SequenceEqual(plan.BossNow.Select(e => e.name)) && groups.SequenceEqual(mg) &&
                                      eliteTimes.SequenceEqual(me) && Mathf.Abs(dur - plan.Duration) < 1e-4f;
                            compared++;
                            lvEnemies += gameQueue.Count + gameElites.Count + gameBoss.Count;
                            if (!ok)
                            {
                                mismatch++;
                                lvMis++;
                                if (lvMis <= 2)
                                    sb.AppendLine("  FARK L" + n + " dalga " + (wi + 1) + " tohum " + s + ": oyun " + gameQueue.Count + " düşman, " +
                                                  groups.Count + " grup, " + dur.ToString("0.00") + " sn · model " + mq.Count + ", " + mg.Count + ", " +
                                                  plan.Duration.ToString("0.00"));
                            }
                        }
                    }
                    enemies += lvEnemies;
                    sb.AppendLine("L" + n + ": " + waves.Count + " dalga × " + seeds + " tohum, " + lvEnemies + " düşman, fark " + lvMis);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
            sb.Insert(0, "Plan testi: " + compared + " dalga planı, " + enemies + " düşman karşılaştırıldı, fark " + mismatch + "\n");
            return sb.ToString();
        }

        /// <summary>Bir seviyenin dalgalarının beklenen bileşimi (N plan çekilişinin ortalaması): dalga → (düşman → adet).</summary>
        public static List<Dictionary<EnemyConfig, float>> ExpectedComposition(DmGame g, int number, int draws = 200, DmEdit edit = null)
        {
            var level = g.Level(number);
            var m = g.Modifiers(number);
            var waves = DmWavePlan.WavesOf(level);
            var list = new List<Dictionary<EnemyConfig, float>>();
            for (int wi = 0; wi < waves.Count; wi++)
            {
                var d = new Dictionary<EnemyConfig, float>();
                for (int s = 0; s < draws; s++)
                {
                    var rng = new DmSysRng(7919 * (wi + 1) + s);
                    var plan = DmWavePlan.Build(g, number, waves[wi].recipe, waves[wi].roster, waves[wi].final, rng, m, edit != null ? edit.difficulty : 1f);
                    foreach (var e in plan.Queue.Concat(plan.Elites).Concat(plan.BossNow))
                    {
                        d.TryGetValue(e, out float c);
                        d[e] = c + 1f / draws;
                    }
                }
                if (edit != null)
                    foreach (var dl in edit.deltas)
                        if (dl.wave == wi + 1 && dl.enemy != null)
                        {
                            d.TryGetValue(dl.enemy, out float c);
                            d[dl.enemy] = Mathf.Max(0f, c + dl.count);
                        }
                list.Add(d);
            }
            return list;
        }
    }

    /// <summary>
    /// 51: uzun hesaplar editörü kilitlemesin diye adım adım (EditorApplication.update; her adımda ~1 sn iş). Sonuç bellekte ve CSV'de.
    /// MCP'den: DifficultyJob.StartTable(...) → DifficultyJob.Status.
    /// </summary>
    public static class DifficultyJob
    {
        private static readonly Queue<Func<DmLevelResult>> Units = new Queue<Func<DmLevelResult>>();
        public static readonly List<DmLevelResult> Results = new List<DmLevelResult>();
        private static int _total;
        private static string _name, _csv;
        private static DmGame _g;
        private static DateTime _t0;
        private static double _secs;
        private static bool _hooked;

        public static bool Running => Units.Count > 0;
        public static int Done => _total - Units.Count;
        public static int Total => _total;
        public static DmGame Game => _g;

        public static string Status => _name == null ? "boş" :
            Running ? _name + ": " + Done + "/" + _total + " (" + (DateTime.Now - _t0).TotalSeconds.ToString("0") + " sn)" :
            _name + ": bitti, " + Results.Count + " sonuç, " + _secs.ToString("0") + " sn" + (_csv != null ? " → " + _csv : "");

        /// <summary>Tablo: seviyeler × profiller; Z yalnız zProfile'da. withZ false: yalnız Core / kale hasarı (hızlı).</summary>
        public static string StartTable(int seeds = 24, string zProfile = "avg", string csv = DifficultyReport.TablePath, int from = 1, int to = 0,
            string onlyProfile = null, bool withZ = true)
        {
            if (Running) return "Zaten çalışıyor: " + Status;
            var g = DmGame.Load(out string err);
            if (g == null) return "HATA: " + err;
            var set = DmProfileSet.Load();
            if (set == null || set.profiles.Count == 0) return "HATA: " + DmProfileSet.DefaultPath + " yok.";
            if (to <= 0 || to > g.Total) to = g.Total;
            Results.Clear();
            _g = g;
            _name = "tablo L" + from + "–" + to + " × " + seeds + " tohum";
            _csv = csv;
            for (int n = from; n <= to; n++)
                foreach (var p in set.profiles)
                {
                    if (onlyProfile != null && p.name != onlyProfile) continue;
                    int nn = n;
                    var pp = p;
                    bool z = withZ && p.name == zProfile;
                    Units.Enqueue(() => DmEval.Full(g, set, pp, nn, seeds, null, z));
                }
            _total = Units.Count;
            _t0 = DateTime.Now;
            if (!_hooked) { EditorApplication.update += Tick; _hooked = true; }
            return "Başladı: " + _name + ", " + _total + " iş.";
        }

        public static void Cancel()
        {
            Units.Clear();
            _secs = (DateTime.Now - _t0).TotalSeconds;
        }

        private static void Tick()
        {
            if (Units.Count == 0) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (Units.Count > 0 && sw.ElapsedMilliseconds < 1000) Results.Add(Units.Dequeue()());
            if (Units.Count > 0) return;
            _secs = (DateTime.Now - _t0).TotalSeconds;
            if (!string.IsNullOrEmpty(_csv))
            {
                var sb = new StringBuilder();
                sb.AppendLine(DmEval.CsvHeader);
                foreach (var r in Results) sb.AppendLine(DmEval.CsvRow(_g, r));
                Directory.CreateDirectory(Path.GetDirectoryName(DifficultyReport.ProjectPath(_csv)));
                File.WriteAllText(DifficultyReport.ProjectPath(_csv), sb.ToString());
            }
            Debug.Log("[DM] " + Status);
        }
    }

    /// <summary>
    /// 51: zorluk modeli penceresi. Menü: DiceSiege → Difficulty Model.
    /// Tablo: 40 seviyenin zorluk sayısı (Z, ortalama oyuncu) ve üç profilin tahmini Core'u.
    /// Ne olur: seviye seç → dalgalar ve beklenen bileşim; düşman ekle / çıkar, can / hız / bütçe çarpanı → yeni Z ve fark.
    /// Oyuna hiçbir şey yazmaz.
    /// </summary>
    public class DifficultyWindow : EditorWindow
    {
        private DmGame _g;
        private DmProfileSet _set;
        private string _error;
        private int _tab;
        private int _seeds = 24;
        private Vector2 _scroll;

        // tablo
        private readonly Dictionary<(int, string), DmLevelResult> _table = new Dictionary<(int, string), DmLevelResult>();

        // ne olur
        private int _level = 1;
        private DmEdit _edit = new DmEdit();
        private DmLevelResult _base, _now;
        private DmEval.ZBase _zb;
        private readonly Dictionary<string, DmLevelResult> _baseOther = new Dictionary<string, DmLevelResult>();
        private readonly Dictionary<string, DmLevelResult> _nowOther = new Dictionary<string, DmLevelResult>();
        private List<Dictionary<EnemyConfig, float>> _comp;
        private int _addWave = 1, _addEnemy, _addCount = 1;
        private string _sweep = "";
        private List<EnemyConfig> _allEnemies = new List<EnemyConfig>();

        [MenuItem("DiceSiege/Difficulty Model")]
        private static void Open() => GetWindow<DifficultyWindow>("Difficulty Model");

        private void Reload()
        {
            _g = DmGame.Load(out _error);
            _set = DmProfileSet.Load();
            if (_set == null && _error == null) _error = DmProfileSet.DefaultPath + " yok.";
            _allEnemies = AssetDatabase.FindAssets("t:EnemyConfig").Select(x => AssetDatabase.LoadAssetAtPath<EnemyConfig>(AssetDatabase.GUIDToAssetPath(x)))
                .Where(e => e != null && !e.isBoss).OrderBy(e => e.name).ToList();
            _base = _now = null;
            _comp = null;
        }

        private void OnGUI()
        {
            if (_g == null || _set == null)
            {
                if (GUILayout.Button("Yükle (Main sahnesi açık olmalı)")) Reload();
                if (!string.IsNullOrEmpty(_error)) EditorGUILayout.HelpBox(_error, MessageType.Error);
                return;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                _tab = GUILayout.Toolbar(_tab, new[] { "Tablo", "Ne olur" }, GUILayout.Width(220));
                GUILayout.FlexibleSpace();
                int ns = Mathf.Clamp(EditorGUILayout.IntField("Tohum", _seeds, GUILayout.Width(160)), 2, 128);
                if (ns != _seeds) { _seeds = ns; _base = _now = null; _zb = null; }
                if (GUILayout.Button("Yeniden yükle", GUILayout.Width(110))) Reload();
            }
            EditorGUILayout.LabelField("Profiller: " + (_set.source ?? "") + (_set.errorMargin > 0f ? " · kale hasarının bota göre hatası ±" +
                (_set.errorMargin * 100f).ToString("0") + " puan (seviye başına, ortalama)" : ""), EditorStyles.miniLabel);
            if (_tab == 0) DrawTable(); else DrawWhatIf();
        }

        // ------------------------------------------------------------------ tablo

        private void DrawTable()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(DifficultyJob.Running))
                    if (GUILayout.Button("Hesapla (40 seviye, CSV'ye de yazar)", GUILayout.Width(250))) Debug.Log("[DM] " + DifficultyJob.StartTable(_seeds));
                if (DifficultyJob.Running && GUILayout.Button("Durdur", GUILayout.Width(70))) DifficultyJob.Cancel();
                GUILayout.Label(DifficultyJob.Status, EditorStyles.miniLabel);
            }
            if (DifficultyJob.Running) Repaint();
            _table.Clear();
            foreach (var r in DifficultyJob.Results) _table[(r.Number, r.Profile)] = r;
            EditorGUILayout.HelpBox("Z (gereken güç): bu seviyede kalenin yalnız yarısını kaybetmek için ortalama oyuncunun atış hızının kaçı gerekir. " +
                                    "1 = ortalama oyuncu kalenin tam yarısını kaybeder; küçük = kolay, büyük = zor. Core: profillerin tahmini kalan kalesi.",
                MessageType.None);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            var head = new GUIStyle(EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Seviye", head, GUILayout.Width(210));
                GUILayout.Label("Z", head, GUILayout.Width(50));
                foreach (var p in _set.profiles) GUILayout.Label("Core " + p.name, head, GUILayout.Width(80));
                GUILayout.Label("Kayıp", head, GUILayout.Width(50));
                GUILayout.Label("Kale hasarı (ort.)", head);
            }
            for (int n = 1; n <= _g.Total; n++)
            {
                var l = _g.Level(n);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("L" + n + " · " + _g.Planet(n).displayName + " · " + l.featureName + (l.kind != LevelKind.Normal ? " (" + l.kind + ")" : ""),
                        GUILayout.Width(210));
                    _table.TryGetValue((n, "avg"), out var a);
                    GUILayout.Label(a != null ? (a.ZBelow ? "<" : a.ZAbove ? ">" : "") + DmEval.F(a.Z) : "—", GUILayout.Width(50));
                    foreach (var p in _set.profiles)
                    {
                        _table.TryGetValue((n, p.name), out var r);
                        GUILayout.Label(r != null ? (r.Core * 100f).ToString("0") + "%" : "—", GUILayout.Width(80));
                    }
                    GUILayout.Label(a != null ? (a.LossRate * 100f).ToString("0") + "%" : "—", GUILayout.Width(50));
                    GUILayout.Label(a != null ? a.TopSources(3) : "");
                    if (GUILayout.Button("Ne olur", GUILayout.Width(60))) { _level = n; _tab = 1; _edit = new DmEdit(); _base = _now = null; _zb = null; _comp = null; _sweep = ""; }
                }
            }
            EditorGUILayout.EndScrollView();
        }

        // ------------------------------------------------------------------ ne olur

        private void DrawWhatIf()
        {
            var names = Enumerable.Range(1, _g.Total).Select(n => "L" + n + " · " + _g.Planet(n).displayName + " · " + _g.Level(n).featureName).ToArray();
            int nl = EditorGUILayout.Popup("Seviye", _level - 1, names) + 1;
            if (nl != _level) { _level = nl; _edit = new DmEdit(); _base = _now = null; _zb = null; _comp = null; _sweep = ""; }
            var level = _g.Level(_level);
            var waves = DmWavePlan.WavesOf(level);
            if (_comp == null) _comp = DifficultyReport.ExpectedComposition(_g, _level, 200, _edit);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("Seviye çarpanları (yalnız modelde)", EditorStyles.boldLabel);
            _edit.difficulty = EditorGUILayout.Slider("Bütçe (zorluk değeri) ×", _edit.difficulty, 0.5f, 2f);
            _edit.hp = EditorGUILayout.Slider("Bütün düşmanların canı ×", _edit.hp, 0.5f, 2f);
            _edit.speed = EditorGUILayout.Slider("Bütün düşmanların hızı ×", _edit.speed, 0.5f, 1.5f);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Düşman türü çarpanları", EditorStyles.boldLabel);
            var inLevel = _comp.SelectMany(d => d.Keys).Distinct().OrderBy(e => e.name).ToList();
            foreach (var e in inLevel)
            {
                var sc = _edit.scales.FirstOrDefault(x => x.enemy == e);
                float h = sc != null ? sc.hp : 1f, s = sc != null ? sc.speed : 1f;
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(e.name + " (" + DmGame.GroupOf(e) + ", can " + (_g.BaseHp(e, _g.Planet(_level)) * _g.Modifiers(_level).EnemyHp * level.EnemyHpScale).ToString("0") + ")",
                        GUILayout.Width(250));
                    h = EditorGUILayout.FloatField("can ×", h, GUILayout.Width(120));
                    s = EditorGUILayout.FloatField("hız ×", s, GUILayout.Width(120));
                }
                if (!Mathf.Approximately(h, 1f) || !Mathf.Approximately(s, 1f))
                {
                    if (sc == null) { sc = new DmEdit.EnemyScale { enemy = e }; _edit.scales.Add(sc); }
                    sc.hp = Mathf.Max(0.1f, h);
                    sc.speed = Mathf.Max(0.1f, s);
                }
                else if (sc != null) _edit.scales.Remove(sc);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Dalgalar (beklenen bileşim, 200 çekilişin ortalaması; elitler ve boss dahil)", EditorStyles.boldLabel);
            for (int wi = 0; wi < waves.Count; wi++)
            {
                var wv = waves[wi];
                string comp = string.Join(", ", _comp[wi].OrderByDescending(kv => kv.Value).Select(kv => kv.Key.name + " " + kv.Value.ToString("0.#", CultureInfo.InvariantCulture)));
                string castle = _base != null && wi < _base.WaveCastle.Length ? " · kale −" + (_base.WaveCastle[wi] * 100f).ToString("0") + "%" +
                                (_now != null && wi < _now.WaveCastle.Length ? " → −" + (_now.WaveCastle[wi] * 100f).ToString("0") + "%" : "") : "";
                EditorGUILayout.LabelField("Dalga " + (wi + 1) + " (bölüm " + wv.section + "." + wv.index + ", " + wv.recipe.kind + ", bütçe " + wv.recipe.budget.ToString("0") + ")" + castle,
                    comp, EditorStyles.wordWrappedLabel);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Düşman ekle / çıkar", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                _addWave = EditorGUILayout.IntSlider("Dalga", _addWave, 1, waves.Count);
                _addEnemy = EditorGUILayout.Popup(_addEnemy, _allEnemies.Select(e => e.name).ToArray(), GUILayout.Width(150));
                _addCount = EditorGUILayout.IntField(_addCount, GUILayout.Width(40));
                if (GUILayout.Button("Ekle", GUILayout.Width(50)) && _addCount != 0 && _addEnemy < _allEnemies.Count)
                {
                    _edit.deltas.Add(new DmEdit.WaveDelta { wave = _addWave, enemy = _allEnemies[_addEnemy], count = _addCount });
                    _comp = null;
                }
                if (GUILayout.Button("Tara −3…+6", GUILayout.Width(90)) && _addEnemy < _allEnemies.Count) Sweep(_addWave, _allEnemies[_addEnemy]);
            }
            for (int i = 0; i < _edit.deltas.Count; i++)
            {
                var d = _edit.deltas[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("Dalga " + d.wave + ": " + (d.count > 0 ? "+" : "") + d.count + " " + (d.enemy != null ? d.enemy.name : "?"), GUILayout.Width(300));
                    if (GUILayout.Button("Kaldır", GUILayout.Width(60))) { _edit.deltas.RemoveAt(i); _comp = null; break; }
                }
            }
            if (!string.IsNullOrEmpty(_sweep)) EditorGUILayout.HelpBox(_sweep, MessageType.None);

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Hesapla", GUILayout.Width(120))) Compute();
                if (GUILayout.Button("Sıfırla", GUILayout.Width(80))) { _edit = new DmEdit(); _now = null; _nowOther.Clear(); _comp = null; _sweep = ""; }
                if (GUILayout.Button("Özeti kopyala", GUILayout.Width(110))) EditorGUIUtility.systemCopyBuffer = Summary();
            }
            if (_base != null) EditorGUILayout.HelpBox(Summary(), MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        private void Compute()
        {
            var avg = _set.Profile("avg");
            try
            {
                EnsureBase();
                _now = null;
                _nowOther.Clear();
                if (!_edit.IsEmpty)
                {
                    EditorUtility.DisplayProgressBar("Zorluk modeli", "L" + _level + " · değişiklikle", 0.6f);
                    _now = DmEval.Run(_g, _set, avg, _level, _seeds, 1f, _edit);
                    _now.Z = DmEval.ZEdit(_g, _set, avg, _level, _zb, _edit);
                    foreach (var p in _set.profiles) if (p != avg) _nowOther[p.name] = DmEval.Run(_g, _set, p, _level, _seeds, 1f, _edit);
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        /// <summary>Oyundaki hali: Z (ikiye bölme) + eşli karşılaştırma tabanı (4 kat tohum) + üç profilin sonucu.</summary>
        private void EnsureBase()
        {
            if (_base != null && _zb != null) return;
            var avg = _set.Profile("avg");
            EditorUtility.DisplayProgressBar("Zorluk modeli", "L" + _level + " · oyundaki hali", 0.1f);
            _base = DmEval.Run(_g, _set, avg, _level, _seeds);
            _zb = DmEval.Base(_g, _set, avg, _level, _seeds, _seeds * 4);
            _base.Z = _zb.Z;
            _base.ZBelow = _zb.Below;
            _base.ZAbove = _zb.Above;
            _baseOther.Clear();
            foreach (var p in _set.profiles) if (p != avg) _baseOther[p.name] = DmEval.Run(_g, _set, p, _level, _seeds);
        }

        private void Sweep(int wave, EnemyConfig e)
        {
            var avg = _set.Profile("avg");
            var sb = new StringBuilder("Tarama: dalga " + wave + ", " + e.name + " (öteki değişiklikler dahil; oyundaki hale göre)\n");
            try
            {
                EnsureBase();
                for (int k = -3; k <= 6; k++)
                {
                    EditorUtility.DisplayProgressBar("Tarama", e.name + " " + k, (k + 3) / 10f);
                    var ed = _edit.Clone();
                    if (k != 0) ed.deltas.Add(new DmEdit.WaveDelta { wave = wave, enemy = e, count = k });
                    float z = ed.IsEmpty ? _zb.Z : DmEval.ZEdit(_g, _set, avg, _level, _zb, ed);
                    var r = DmEval.Run(_g, _set, avg, _level, _seeds, 1f, ed);
                    sb.AppendLine((k > 0 ? "+" : "") + k + ": Z " + DmEval.F(z) + " (" + ((z / _zb.Z - 1f) * 100f).ToString("+0;-0;0") + "%) · Core " +
                                  (r.Core * 100f).ToString("0") + "% · kayıp " + (r.LossRate * 100f).ToString("0") + "%");
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            _sweep = sb.ToString();
        }

        private string Summary()
        {
            if (_base == null) return "";
            var sb = new StringBuilder();
            var l = _g.Level(_level);
            sb.AppendLine("L" + _level + " " + l.featureName + " · " + _seeds + " tohum");
            sb.AppendLine("Oyundaki hali: Z " + DmEval.F(_base.Z) + " · Core (ort.) " + (_base.Core * 100f).ToString("0") + "% · kayıp " +
                          (_base.LossRate * 100f).ToString("0") + "% · " + _base.TopSources(3));
            foreach (var kv in _baseOther) sb.AppendLine("   " + kv.Key + ": Core " + (kv.Value.Core * 100f).ToString("0") + "% · kayıp " + (kv.Value.LossRate * 100f).ToString("0") + "%");
            if (_base.HasBoss)
                sb.AppendLine("   boss: kalan can " + (_base.BossHpLeft * 100f).ToString("0") + "% · darbe " + _base.BossStrikes.ToString("0.0") +
                              " · öldürme " + (_base.BossKillRate * 100f).ToString("0") + "%");
            if (_now != null)
            {
                float dz = _now.Z - _base.Z;
                sb.AppendLine("Değişiklikle: Z " + DmEval.F(_now.Z) + " (" + (dz >= 0 ? "+" : "") + dz.ToString("0.00", CultureInfo.InvariantCulture) + ", " +
                              (dz / Mathf.Max(0.01f, _base.Z) * 100f).ToString("+0;-0") + "%) · Core " + (_now.Core * 100f).ToString("0") + "% · kayıp " +
                              (_now.LossRate * 100f).ToString("0") + "% · " + _now.TopSources(3));
                foreach (var kv in _nowOther) sb.AppendLine("   " + kv.Key + ": Core " + (kv.Value.Core * 100f).ToString("0") + "% · kayıp " + (kv.Value.LossRate * 100f).ToString("0") + "%");
                sb.Append("Değişiklikler: bütçe ×" + _edit.difficulty.ToString("0.00") + ", can ×" + _edit.hp.ToString("0.00") + ", hız ×" + _edit.speed.ToString("0.00"));
                foreach (var s in _edit.scales) sb.Append("; " + s.enemy.name + " can ×" + s.hp.ToString("0.00") + " hız ×" + s.speed.ToString("0.00"));
                foreach (var d in _edit.deltas) sb.Append("; dalga " + d.wave + " " + (d.count > 0 ? "+" : "") + d.count + " " + d.enemy.name);
                sb.AppendLine();
                sb.AppendLine("Not: karşılaştırma aynı tohumlarla (fark, mutlak değerlerden daha güvenilir). Z'nin tohum gürültüsü birkaç %; " +
                              "mutlak kale hasarının bota göre hatası ±" + (_set.errorMargin * 100f).ToString("0") + " puan.");
            }
            return sb.ToString();
        }
    }
}
