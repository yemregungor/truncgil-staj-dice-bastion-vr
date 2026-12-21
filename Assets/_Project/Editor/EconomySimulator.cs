using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Economy;
using DiceSiege.Run;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// Ekonomi simülatörü (14, Design Session #12, karar 10; GDD 15 çıkış kriteri: "3 günlük simüle oyuncu yolculuğu
    /// ekonomide tıkanmıyor"). Gerçek config'leri okur (EconomyConfig, meta düğümleri, kampanya) ve N oyuncuyu
    /// gün gün oynatır: günde birkaç koşu, seviye seçimi, kazanma ve yıldız olasılığı beceri + meta gücüne göre,
    /// kristal gerçek formülle (CrystalRewards), meta alımı iki politikayla (en ucuz önce / 3. zar için biriktir).
    /// 24: arenalar yerine kampanyanın seviyeleri (zorluk = seviyenin zorluk değeri × taban, gezegen başına artış; ilk geçiş kristali).
    /// 75 (2.1): Hazard basamakları silindi; kampanya bitince en çok kristal getiren seviye tekrar oynanır. Yıldız sandıkları ve Flux yok: yeni yapıya tam uyarlama Ekonomi +
    /// Monetizasyon Design Session'ında.
    /// Çıktı: gün tablosu + GDD tempo hedefleriyle karşılaştırma (ilk 3 gün her gün ≥ 1 alım, 30. günde ağacın ~%60'ı).
    /// Rapor penceresinde ve Temp/EconomySim.md'de.
    /// <para>28 (Design Session #28): Market zar başına + katmanlı (MarketRules; düğümler sahnedeki MetaSystem'den), zarlar boss
    /// ödülü (3. / 4. zar politikası kalktı), gezegenin kristal çarpanı. Yeni bölüm <b>Market path</b>: beklenen oyuncunun ana yolu
    /// (her seviye 1 zafer 2★ + ilk geçiş + yarım dalgada 1 kayıp, sandıklar), her seviye sonunda en ucuzdan alım: K5'in ölçütleri
    /// (her seviyede ≥ 1 alım, boss'ta katmanın ~%75'i).</para>
    /// Oyuncu modelinin sayıları (beceri eğrisi, zorluk, meta'nın güce katkısı) varsayım: raporda yazılı, bot koşularıyla
    /// ve ileride telemetriyle ayarlanır. Menü: DiceSiege → Economy Sim.
    /// <para>75 (3.5, 2.0): dalga kristali seviyenin ağırlığıyla (LevelConfig.CrystalWaveWeight); Level 1 = eğitim (hep 3★);
    /// Market'teki yüz seviyeleri (64) kataloğa ve alımlara girdi (açılan yüz, katman tavanı, EconomyConfig fiyatları); zorluk
    /// seviyenin can ve hız ölçeğini de sayar; ikinci politika "Bot-like" (BalanceCampaign.BuyMeta'nın değer / fiyat ağırlıkları);
    /// rapora ilk denemede kazanma (gezegen başına, botlarla karşılaştırma için) ve kampanya sonu kristal akışı eklendi.
    /// Oyuncu modeli 23.11 Ortalama botuna (c37, ilk deneme gezegen başına Home 100 / Frost 75 / Volcanic 75 / Crystal 75 / Storm 50)
    /// ızgara aramasıyla oturtuldu: skillStart 0.65, levelBase 0.45, planetStep 0.35, speedWeight 0 (Bot-like, 60 oyuncu; uyum
    /// 94 / 92 / 83 / 60 / 50; botun gezegen başına n = 8, ±15 puan gürültü).</para>
    /// </summary>
    public class EconomySimulator : EditorWindow
    {
        public enum Policy { Cheapest, BotLike }

        [Serializable]
        public class Settings
        {
            public int players = 300;
            public int days = 30;
            public int firstDayRuns = 4;
            public int runsPerDay = 3;
            public int seed = 1;
            [Tooltip("Acemi becerisi (ilk koşu) ve tavanı; koşu başına öğrenme hızı (koşu sayısı sabiti).")]
            public float skillStart = 0.65f, skillMax = 1f, skillRuns = 6f;   // 75 (3.5): 0.35 → 0.65 (bot kalibrasyonu)
            [Tooltip("24: seviye zorluğu = taban × seviyenin zorluk değeri × (1 + gezegen sırası × artış).")]
            public float levelBase = 0.45f, planetStep = 0.35f;   // 75 (3.5): 0.55 / 0.15 → 0.45 / 0.35 (bot kalibrasyonu)
            [Tooltip("Kazanma olasılığının dikliği (güç/zorluk = 1'de %50).")]
            public float steepness = 6f;
            [Tooltip("Koşudan koşuya güç gürültüsü (standart sapma).")]
            public float noise = 0.08f;
            [Tooltip("Deneme: meta fiyatları bu çarpanla (yalnız simülasyonda; varlıklar değişmez).")]
            public float priceScale = 1f;
            [Tooltip("75 (3.5): zorluğa seviyenin can ölçeği (üs) ve düşman hızı (gezegen × seviye, üs) katkısı.")]
            public float hpWeight = 1f, speedWeight = 0f;   // 75 (3.5): hız katkısı bot verisine uymadı (en iyi uyum 0), kanca duruyor
            [Tooltip("75 (3.5): Market'te yüz seviyesi başına güç (varsayım).")]
            public float facePower = 0.004f;
        }

        // Meta'nın güce katkısı (varsayım): etki değeri başına (ör. can +10 → 10 × 0.002 = +%2 güç)
        private static readonly Dictionary<MetaEffect, float> PowerPerValue = new Dictionary<MetaEffect, float>
        {
            { MetaEffect.CastleHp, 0.002f }, { MetaEffect.WaveRepair, 0.008f }, { MetaEffect.StartShield, 0.002f },
            { MetaEffect.ReturnTime, 0.25f }, { MetaEffect.ImpactDamage, 0.008f }, { MetaEffect.ExtraDie, 0.15f },
            { MetaEffect.GoldGain, 0.15f }, { MetaEffect.DraftCard, 0.04f }, { MetaEffect.FreeShopCard, 0.02f },
            { MetaEffect.CrystalGain, 0f }, { MetaEffect.StartGold, 0.0005f },
            // 28: zar başına (değer bütün zarların toplamı; zar sayısına bölünür → ortalama zar)
            { MetaEffect.DieImpact, 0.008f }, { MetaEffect.DieReturn, 0.25f }, { MetaEffect.DiePower, 0.25f }, { MetaEffect.DieSteady, 0.3f }
        };

        private Settings _settings = new Settings();
        private Vector2 _scroll;
        private string _report = "";

        [MenuItem("DiceSiege/Economy Sim")]
        private static void Open() => GetWindow<EconomySimulator>("Economy Sim");

        private void OnGUI()
        {
            var s = _settings;
            s.players = EditorGUILayout.IntField("Players", s.players);
            s.days = EditorGUILayout.IntField("Days", s.days);
            s.firstDayRuns = EditorGUILayout.IntField("Runs on day 1", s.firstDayRuns);
            s.runsPerDay = EditorGUILayout.IntField("Runs per day", s.runsPerDay);
            s.seed = EditorGUILayout.IntField("Seed", s.seed);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Player model (assumptions)", EditorStyles.boldLabel);
            s.skillStart = EditorGUILayout.FloatField("Skill start", s.skillStart);
            s.skillMax = EditorGUILayout.FloatField("Skill max", s.skillMax);
            s.skillRuns = EditorGUILayout.FloatField("Skill runs", s.skillRuns);
            s.levelBase = EditorGUILayout.FloatField("Level difficulty base", s.levelBase);
            s.planetStep = EditorGUILayout.FloatField("Planet step", s.planetStep);
            s.priceScale = EditorGUILayout.FloatField("Price scale (sim only)", s.priceScale);
            if (GUILayout.Button("Run", GUILayout.Height(28))) _report = RunReport(s, true);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.TextArea(_report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        // ------------------------------------------------------------------ veri

        private class Data
        {
            public EconomyConfig Economy;
            public List<MetaNodeConfig> Nodes;
            // 24: kampanyanın seviyeleri sırayla; gezegen sırası ve gezegen içi sıra
            public List<LevelConfig> Levels = new List<LevelConfig>();
            public List<int> PlanetOf = new List<int>(), IndexInPlanet = new List<int>();
            public List<int> BossOf = new List<int>();   // gezegenin boss seviyesinin Levels'taki sırası
            public CampaignConfig Campaign;
            public int MaxTier = 1;
            public int TreeLevels, TreeCost;   // 4 zarla
            public float PriceScale = 1f;
            // 75 (3.5): Market'teki yüz seviyeleri (64); açan seviyenin Levels'taki sırası (−1: baştan açık)
            public List<FaceConfig> Faces = new List<FaceConfig>();
            public List<int> FaceUnlock = new List<int>();
            public int FaceTreeLevels, FaceTreeCost;
        }

        private static Data Load(float priceScale)
        {
            var d = new Data
            {
                Economy = LoadFirst<EconomyConfig>(),
                Nodes = SceneNodes()
            };
            var campaign = LoadFirst<CampaignConfig>();
            d.Campaign = campaign;
            if (campaign != null)
                for (int p = 0; p < campaign.PlanetCount; p++)
                {
                    var pl = campaign.Planet(p);
                    if (pl == null || pl.LevelCount == 0) continue;
                    int first = d.Levels.Count;
                    for (int i = 0; i < pl.LevelCount; i++)
                    {
                        var lv = pl.Level(i);
                        if (lv == null) continue;
                        d.Levels.Add(lv);
                        d.PlanetOf.Add(p);
                        d.IndexInPlanet.Add(i);
                    }
                    int boss = d.Levels.Count - 1;
                    for (int k = first; k < d.Levels.Count; k++) d.BossOf.Add(boss);
                }
            foreach (var n in d.Nodes)
            {
                int copies = n.perDie ? 4 : 1;
                d.TreeLevels += n.MaxLevel * copies;
                for (int l = 1; l <= n.MaxLevel; l++) d.TreeCost += Scaled(n.PriceFor(l), priceScale) * copies;
                d.MaxTier = Mathf.Max(d.MaxTier, n.MaxLevel + n.unlockTier - 1);
            }
            d.PriceScale = priceScale;
            // 75 (3.5): yüzler (DraftConfig havuzu, Blank hariç), açan seviye ve fiyatlar
            var draft = LoadFirst<DraftConfig>();
            if (draft != null && draft.pool != null && d.Economy != null)
                foreach (var f in draft.pool)
                {
                    if (f == null || f is BlankFace || d.Faces.Contains(f)) continue;
                    d.Faces.Add(f);
                    int at = -1;
                    for (int i = 0; i < d.Levels.Count && at < 0; i++)
                        if (d.Levels[i].unlockFaces != null && Array.IndexOf(d.Levels[i].unlockFaces, f) >= 0) at = i;
                    d.FaceUnlock.Add(at);
                    for (int l = 1; l < f.MaxLevel; l++)
                    {
                        int pr = d.Economy.FaceUpgradePrice(l);
                        if (pr < 0) break;
                        d.FaceTreeLevels++;
                        d.FaceTreeCost += Scaled(pr, priceScale);
                    }
                }
            d.TreeLevels += d.FaceTreeLevels;
            d.TreeCost += d.FaceTreeCost;
            return d;
        }

        /// <summary>28: Market düğümleri sahnedeki MetaSystem'den (Market'ten çıkan eski varlıklar sayılmasın); yoksa hepsi.</summary>
        private static List<MetaNodeConfig> SceneNodes()
        {
            var list = new List<MetaNodeConfig>();
            var meta = UnityEngine.Object.FindFirstObjectByType<MetaSystem>();
            if (meta != null)
            {
                var prop = new SerializedObject(meta).FindProperty("nodes");
                if (prop != null)
                    for (int i = 0; i < prop.arraySize; i++)
                        if (prop.GetArrayElementAtIndex(i).objectReferenceValue is MetaNodeConfig n && !list.Contains(n)) list.Add(n);
            }
            if (list.Count == 0) list = LoadAll<MetaNodeConfig>();
            return list.OrderBy(n => n.perDie ? 0 : 1).ThenBy(n => n.branch).ThenBy(n => n.order).ToList();
        }

        private static int Scaled(int price, float scale) => price < 0 ? price : Mathf.RoundToInt(price * Mathf.Max(0.01f, scale));

        private static T LoadFirst<T>() where T : UnityEngine.Object =>
            LoadAll<T>().FirstOrDefault();

        private static List<T> LoadAll<T>() where T : UnityEngine.Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name)
                .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a => a != null).ToList();

        // ------------------------------------------------------------------ oyuncu

        private class LevelState { public int Wins, BestStars; }

        private class Player
        {
            public System.Random Rng;
            public int Runs, Crystals, Earned, Spent;
            /// <summary>28: Market seviyeleri, anahtar MetaNodeConfig.Key(zar).</summary>
            public readonly Dictionary<string, int> Levels = new Dictionary<string, int>();
            public LevelState[] LevelStates;
            public int Dice = 2, Tier = 1;
            public int[] Floors = new int[4];
            public int[] BuysPerDay, EarnedPerDay, SpentCum, MarketTierPerDay;
            /// <summary>75 (3.5): yüzün Market seviyesi (yoksa 1).</summary>
            public readonly Dictionary<FaceConfig, int> FaceLevels = new Dictionary<FaceConfig, int>();
            /// <summary>75 (3.5): seviyenin ilk denemesi kazanıldı mı (−1: oynanmadı).</summary>
            public int[] FirstTry;
            public int Losses;

            public int FaceLevel(FaceConfig f) => FaceLevels.TryGetValue(f, out int l) ? l : 1;

            public int Level(MetaNodeConfig n, int die) =>
                Mathf.Max(Levels.TryGetValue(n.Key(die), out int l) ? l : 0, n.perDie && die >= 0 && die < Floors.Length ? Mathf.Min(Floors[die], n.MaxLevel) : 0);
        }

        private struct Outcome { public bool Win; public int Waves, Stars; }

        /// <summary>Simülasyonu çalıştırır, raporu döner (ve dosyaya yazar).</summary>
        public static string RunReport(Settings s, bool writeFile)
        {
            var data = Load(s.priceScale);
            if (data.Economy == null || data.Nodes.Count == 0 || data.Levels.Count == 0)
                return "Missing data (EconomyConfig, MetaNodeConfig, CampaignConfig).";
            var sb = new StringBuilder();
            var inv = CultureInfo.InvariantCulture;
            sb.AppendLine("# Economy Sim — " + DateTime.Now.ToString("dd.MM.yyyy HH:mm", inv));
            sb.AppendLine();
            sb.AppendLine(string.Format(inv, "{0} players × {1} days · runs/day: {2} (day 1: {3}) · levels: {4} · meta: {5} nodes + {6} faces, {7} levels, {8} crystals (faces {9} levels, {10} crystals)",
                s.players, s.days, s.runsPerDay, s.firstDayRuns, data.Levels.Count, data.Nodes.Count, data.Faces.Count, data.TreeLevels, data.TreeCost,
                data.FaceTreeLevels, data.FaceTreeCost));
            if (!Mathf.Approximately(s.priceScale, 1f))
                sb.AppendLine(string.Format(inv, "**Price scale ×{0:0.##} (simulation only)**", s.priceScale));
            sb.AppendLine(string.Format(inv, "Model: skill {0:0.##} → {1:0.##} (runs const {2:0.#}); difficulty {3:0.##} × level difficulty × hpScale^{7:0.##} × speed^{8:0.##} × (1 + {4:0.##} × planet); P(win) = logistic((power/difficulty − 1) × {5:0.#}), noise {6:0.##}; face level power {9:0.###}; Level 1 = tutorial (3★)",
                s.skillStart, s.skillMax, s.skillRuns, s.levelBase, s.planetStep, s.steepness, s.noise, s.hpWeight, s.speedWeight, s.facePower));
            sb.AppendLine();
            AppendMarketPath(sb, data);
            foreach (Policy pol in Enum.GetValues(typeof(Policy)))
                AppendPolicy(sb, data, s, pol);
            string text = sb.ToString();
            if (writeFile)
            {
                try { File.WriteAllText(Path.Combine("Temp", "EconomySim.md"), text, new UTF8Encoding(false)); }
                catch (Exception e) { Debug.LogWarning("[SIM] write failed: " + e.Message); }
            }
            return text;
        }

        private static void AppendPolicy(StringBuilder sb, Data data, Settings s, Policy pol)
        {
            var inv = CultureInfo.InvariantCulture;
            var players = new List<Player>(s.players);
            for (int i = 0; i < s.players; i++) players.Add(Simulate(data, s, pol, s.seed * 7919 + i));

            sb.AppendLine(pol == Policy.Cheapest ? "## Days: cheapest first" : "## Days: bot-like (value / price, BalanceCampaign weights)");
            sb.AppendLine();
            sb.AppendLine("| Day | Crystals earned (median) | Buys (avg) | ≥1 buy (%) | Tree spent (median %) | Market tier (median) |");
            sb.AppendLine("|---|---|---|---|---|---|");
            int[] show = { 1, 2, 3, 4, 5, 7, 10, 14, 21, 30 };
            foreach (int day in show)
            {
                if (day > s.days) break;
                int d = day - 1;
                sb.AppendLine(string.Format(inv, "| {0} | {1} | {2:0.0} | {3:0} | {4:0} | {5:0} |",
                    day,
                    Median(players.Select(p => p.EarnedPerDay[d])),
                    players.Average(p => p.BuysPerDay[d]),
                    100.0 * players.Count(p => p.BuysPerDay[d] > 0) / players.Count,
                    Median(players.Select(p => p.SpentCum[d] * 100 / Mathf.Max(1, data.TreeCost))),
                    Median(players.Select(p => p.MarketTierPerDay[d]))));
            }
            sb.AppendLine();

            // hedefler
            bool firstDays = true;
            for (int d = 0; d < Mathf.Min(3, s.days); d++)
                if (players.Count(p => p.BuysPerDay[d] > 0) < players.Count * 0.9f) firstDays = false;
            int last = s.days - 1;
            int tree30 = Median(players.Select(p => p.SpentCum[last] * 100 / Mathf.Max(1, data.TreeCost)));
            float perRunEarly = (float)players.Average(p => (p.EarnedPerDay[0] + (s.days > 1 ? p.EarnedPerDay[1] : 0) + (s.days > 2 ? p.EarnedPerDay[2] : 0))
                                                          / (float)(s.firstDayRuns + 2 * s.runsPerDay));
            sb.AppendLine("**GDD tempo targets**");
            sb.AppendLine(string.Format(inv, "- Days 1–3, every day ≥ 1 purchase (≥ 90% of players): **{0}**", firstDays ? "yes" : "no"));
            sb.AppendLine(string.Format(inv, "- Day {0} tree ~60%: median **{1}%** of crystals spent (levels {2}/{3})",
                s.days, tree30, Median(players.Select(p => p.Levels.Values.Sum())), data.TreeLevels));
            sb.AppendLine(string.Format(inv, "- Early crystals per run (days 1–3, GDD 60–120): **{0:0}**", perRunEarly));
            sb.AppendLine();
            AppendFirstTry(sb, data, players);
        }

        /// <summary>
        /// 75 (3.5): ilk denemede kazanma oranı (gezegen başına) ve kampanya kristal akışı; botların kampanyasıyla (BalanceCampaign,
        /// Docs/Balance/runs) karşılaştırmak için. Bot değerleri raporda değil denge75.md'de.
        /// </summary>
        private static void AppendFirstTry(StringBuilder sb, Data data, List<Player> players)
        {
            var inv = CultureInfo.InvariantCulture;
            var c = data.Campaign;
            sb.AppendLine("**First attempt win rate (players who reached the level)**");
            sb.AppendLine();
            sb.AppendLine("| Planet | Levels | First try (%) | Normal levels (%) | Boss (%) |");
            sb.AppendLine("|---|---|---|---|---|");
            int all = 0, allWin = 0;
            int planets = data.PlanetOf.Count > 0 ? data.PlanetOf.Max() + 1 : 0;
            for (int pl = 0; pl < planets; pl++)
            {
                int n = 0, w = 0, nn = 0, nw = 0, bn = 0, bw = 0;
                string range = "";
                for (int i = 0; i < data.Levels.Count; i++)
                {
                    if (data.PlanetOf[i] != pl || i == 0) continue;   // Level 1 = eğitim
                    range = range.Length == 0 ? "L" + (i + 1) : range.Split('–')[0] + "–" + (i + 1);
                    bool boss = data.BossOf[i] == i;
                    foreach (var p in players)
                    {
                        if (p.FirstTry[i] < 0) continue;
                        n++; w += p.FirstTry[i];
                        if (boss) { bn++; bw += p.FirstTry[i]; } else { nn++; nw += p.FirstTry[i]; }
                    }
                }
                if (pl > 0) { all += n; allWin += w; }
                string name = c != null && c.Planet(pl) != null ? c.Planet(pl).displayName : "P" + pl;
                sb.AppendLine(string.Format(inv, "| {0} | {1} | {2} | {3} | {4} |", name, range,
                    n > 0 ? (100f * w / n).ToString("0", inv) : "—", nn > 0 ? (100f * nw / nn).ToString("0", inv) : "—",
                    bn > 0 ? (100f * bw / bn).ToString("0", inv) : "—"));
            }
            int done = players.Count(p => p.LevelStates[data.Levels.Count - 1].BestStars > 0);
            sb.AppendLine();
            sb.AppendLine(string.Format(inv, "- First try after planet 1 (L9+): **{0}%** (bots 23.11: Average 69%, Developer 84%, Expert 100%)",
                all > 0 ? (100f * allWin / all).ToString("0", inv) : "—"));
            sb.AppendLine(string.Format(inv, "- Finished the campaign: {0}% of players · median losses per player {1}", 100 * done / Mathf.Max(1, players.Count),
                Median(players.Select(p => p.Losses))));
            sb.AppendLine(string.Format(inv, "- Crystals earned (median, whole period): {0} · balance at the end: median {1}, p90 {2} · spent share of the catalog: {3}%",
                Median(players.Select(p => p.Earned)), Median(players.Select(p => p.Crystals)), Percentile(players.Select(p => p.Crystals).ToList(), 0.9f),
                Median(players.Select(p => p.Spent * 100 / Mathf.Max(1, data.TreeCost)))));
            sb.AppendLine();
        }

        private static Player Simulate(Data data, Settings s, Policy pol, int seed)
        {
            var p = new Player
            {
                Rng = new System.Random(seed),
                LevelStates = new LevelState[data.Levels.Count],
                BuysPerDay = new int[s.days], EarnedPerDay = new int[s.days], SpentCum = new int[s.days],
                MarketTierPerDay = new int[s.days],
                FirstTry = Enumerable.Repeat(-1, data.Levels.Count).ToArray()
            };
            for (int i = 0; i < p.LevelStates.Length; i++) p.LevelStates[i] = new LevelState();

            for (int day = 0; day < s.days; day++)
            {
                int runs = day == 0 ? s.firstDayRuns : s.runsPerDay;
                for (int r = 0; r < runs; r++)
                {
                    int li = Choose(data, s, p);
                    var lv = data.Levels[li];
                    var st = p.LevelStates[li];
                    float x = Ratio(data, s, p, li) + Gauss(p.Rng) * s.noise;
                    var o = li == 0 ? new Outcome { Win = true, Waves = Mathf.Max(1, lv.WaveCount), Stars = 3 }   // 75: Level 1 = eğitim
                                    : Play(s, p.Rng, lv, x);
                    if (p.FirstTry[li] < 0 && st.BestStars <= 0 && st.Wins == 0) p.FirstTry[li] = o.Win ? 1 : 0;
                    if (!o.Win) p.Losses++;
                    int newStars = o.Win ? Mathf.Max(0, o.Stars - st.BestStars) : 0;
                    bool firstClear = o.Win && st.BestStars <= 0;
                    var reward = CrystalRewards.Compute(data.Economy, o.Win, o.Waves, newStars,
                        1f + Total(p, data, MetaEffect.CrystalGain), firstClear ? lv.firstClearCrystals : 0, PlanetScale(data, li), lv.CrystalWaveWeight);
                    if (o.Win)
                    {
                        st.Wins++;
                        st.BestStars = Mathf.Max(st.BestStars, o.Stars);
                        if (firstClear) UpdateMarket(data, p);   // 28: boss → katman, zar
                    }
                    p.Runs++;
                    p.Crystals += reward.Total;
                    p.Earned += reward.Total;
                    p.EarnedPerDay[day] += reward.Total;
                    p.BuysPerDay[day] += Buy(data, p, pol, day + 1);
                }
                p.SpentCum[day] = p.Spent;
                p.MarketTierPerDay[day] = p.Tier;
            }
            return p;
        }

        // ------------------------------------------------------------------ model

        private static float Skill(Settings s, int runs) =>
            s.skillStart + (s.skillMax - s.skillStart) * (1f - Mathf.Exp(-runs / Mathf.Max(0.1f, s.skillRuns)));

        private static float Total(Player p, Data data, MetaEffect e)
        {
            float t = 0f;
            foreach (var n in data.Nodes)
            {
                if (n.effect != e) continue;
                if (!n.perDie) { t += n.valuePerLevel * p.Level(n, -1); continue; }
                float sum = 0f;
                for (int z = 0; z < p.Dice; z++) sum += n.valuePerLevel * p.Level(n, z);
                t += sum / Mathf.Max(1, p.Dice);   // ortalama zar
            }
            return t;
        }

        private static float PlanetScale(Data data, int level)
        {
            var pl = data.Campaign != null ? data.Campaign.Planet(data.PlanetOf[level]) : null;
            return pl != null ? pl.CrystalScale : 1f;
        }

        /// <summary>28: boss'u geçilen gezegenler → katman; boss ödülü zarlar → zar sayısı ve taban seviyeleri (K4).</summary>
        private static void UpdateMarket(Data data, Player p)
        {
            int tier = 1, dice = 2;
            for (int i = 0; i < data.Levels.Count; i++)
            {
                if (data.BossOf[i] != i) continue;   // gezegenin son seviyesi
                if (p.LevelStates[i].BestStars <= 0) break;
                tier++;
                var pl = data.Campaign != null ? data.Campaign.Planet(data.PlanetOf[i]) : null;
                int reward = pl != null ? pl.bossDiceReward : 0;
                for (int k = 0; k < reward && dice < p.Floors.Length; k++)
                {
                    if (dice >= p.Dice) p.Floors[dice] = Mathf.Clamp(data.PlanetOf[i] + 1, 0, data.MaxTier - 1);
                    dice++;
                }
            }
            p.Tier = Mathf.Clamp(tier, 1, data.MaxTier);
            p.Dice = dice;
        }

        private static float MetaPower(Player p, Data data, Settings s)
        {
            float m = 1f;
            foreach (var kv in PowerPerValue) m += Total(p, data, kv.Key) * kv.Value;
            foreach (var kv in p.FaceLevels) m += (kv.Value - 1) * s.facePower;   // 75 (3.5): yüz seviyeleri (varsayım)
            return m;
        }

        /// <summary>75 (3.5): zorluk = taban × bütçe × can ölçeği^hpWeight × hız (gezegen × seviye)^speedWeight × gezegen artışı.</summary>
        private static float Difficulty(Data data, Settings s, int level)
        {
            var lv = data.Levels[level];
            var pl = data.Campaign != null ? data.Campaign.Planet(data.PlanetOf[level]) : null;
            float speed = lv.EnemySpeedScale * (pl != null ? pl.EnemySpeedScale : 1f);
            return s.levelBase * Mathf.Max(0.1f, lv.difficulty) * Mathf.Pow(lv.EnemyHpScale, s.hpWeight) * Mathf.Pow(speed, s.speedWeight) *
                   (1f + s.planetStep * data.PlanetOf[level]);
        }

        /// <summary>Güç / zorluk (gürültüsüz).</summary>
        private static float Ratio(Data data, Settings s, Player p, int level) =>
            Skill(s, p.Runs) * MetaPower(p, data, s) / Difficulty(data, s, level);

        private static float WinChance(Settings s, float x) => 1f / (1f + Mathf.Exp(-(x - 1f) * s.steepness));

        private static Outcome Play(Settings s, System.Random rng, LevelConfig a, float x)
        {
            int total = Mathf.Max(1, a.WaveCount);
            var o = new Outcome { Win = rng.NextDouble() < WinChance(s, x) };
            if (o.Win)
            {
                o.Waves = total;
                float hp = Mathf.Clamp01(0.35f + (x - 1f) * 1.6f + Gauss(rng) * 0.12f);
                o.Stars = a.StarsFor(hp);
            }
            else
                o.Waves = Mathf.Clamp(Mathf.RoundToInt(total * (0.3f + 0.6f * x) + Gauss(rng)), 1, total - 1);
            return o;
        }

        /// <summary>
        /// Seviye seçimi (24): ilerleme önce (sıradaki geçilmemiş seviye, sonra 3 yıldız), sonra beklenen kristali en yüksek seviye
        /// (75 / 2.1: eskiden Hazard basamakları; silindi). Açılma Progression'daki gibi: Level n, Level n−1 geçilince.
        /// </summary>
        private static int Choose(Data data, Settings s, Player p)
        {
            int n = data.Levels.Count;
            for (int i = 0; i < n; i++)
            {
                if (i > 0 && p.LevelStates[i - 1].BestStars <= 0) break;   // kilitli
                if (p.LevelStates[i].BestStars <= 0) return i;
            }
            for (int i = 0; i < n; i++)
            {
                if (i > 0 && p.LevelStates[i - 1].BestStars <= 0) break;
                if (p.LevelStates[i].BestStars < 3) return i;
            }
            int level = n - 1;
            float best = -1f;
            for (int i = 0; i < n; i++)
            {
                float x = Ratio(data, s, p, i);
                float w = WinChance(s, x);
                int waves = data.Levels[i].WaveCount;
                float ww = data.Levels[i].CrystalWaveWeight;
                var win = CrystalRewards.Compute(data.Economy, true, waves, 0, 1f, 0, PlanetScale(data, i), ww);
                var lose = CrystalRewards.Compute(data.Economy, false, Mathf.RoundToInt(waves * (0.3f + 0.6f * Mathf.Min(1f, x))), 0, 1f, 0, PlanetScale(data, i), ww);
                float e = w * win.Total + (1f - w) * lose.Total;
                if (e > best) { best = e; level = i; }
            }
            return level;
        }

        /// <summary>
        /// Market alımı (her koşudan sonra; 28: katman tavanı, zar başına; 75 (3.5): yüz seviyeleri de). Cheapest: en ucuz önce.
        /// BotLike: BalanceCampaign.BuyMeta gibi ağırlık × 200 / fiyat (yüzlerde başlangıç dizilimi 1.3, ötekiler 0.15; gürültüsüz).
        /// Döner: alınan seviye sayısı.
        /// </summary>
        private static int Buy(Data data, Player p, Policy pol, int day)
        {
            int bought = 0;
            while (true)
            {
                MetaNodeConfig pick = null;
                FaceConfig pickFace = null;
                int pickDie = -1;
                int price = 0;
                float best = float.MinValue;
                foreach (var n in data.Nodes)
                {
                    if (pol == Policy.BotLike && n.effect == MetaEffect.ExtraDie) continue;   // bot gibi
                    if (n.requires != null && p.Level(n.requires, -1) < 1) continue;
                    int cap = n.CapAt(p.Tier);
                    for (int z = 0; z < (n.perDie ? p.Dice : 1); z++)
                    {
                        int die = n.perDie ? z : -1;
                        int lv = p.Level(n, die);
                        if (lv >= cap) continue;
                        int pr = Scaled(n.PriceFor(lv + 1), data.PriceScale);
                        if (pr < 0 || pr > p.Crystals) continue;
                        float v = pol == Policy.Cheapest ? -pr : BotWeight(n.effect) * 200f / Mathf.Max(1, pr);
                        if (v > best) { best = v; pick = n; pickFace = null; pickDie = die; price = pr; }
                    }
                }
                int faceCap = data.Economy != null ? data.Economy.FaceLevelCap(p.Tier) : 1;
                for (int i = 0; i < data.Faces.Count; i++)
                {
                    var f = data.Faces[i];
                    int at = data.FaceUnlock[i];
                    if (at >= 0 && p.LevelStates[at].BestStars <= 0) continue;   // açılmadı
                    int lv = p.FaceLevel(f);
                    if (lv >= Mathf.Min(faceCap, f.MaxLevel)) continue;
                    int pr = Scaled(data.Economy.FaceUpgradePrice(lv), data.PriceScale);
                    if (pr < 0 || pr > p.Crystals) continue;
                    float v = pol == Policy.Cheapest ? -pr : (StarterFaces.Contains(f.id) ? 1.3f : 0.15f) * 200f / Mathf.Max(1, pr);
                    if (v > best) { best = v; pick = null; pickFace = f; price = pr; }
                }
                if (pick == null && pickFace == null) return bought;
                p.Crystals -= price;
                p.Spent += price;
                if (pickFace != null) p.FaceLevels[pickFace] = p.FaceLevel(pickFace) + 1;
                else p.Levels[pick.Key(pickDie)] = p.Level(pick, pickDie) + 1;
                bought++;
            }
        }

        /// <summary>75 (3.5): BalanceCampaign.Weight'in kopyası (Ortalama / Geliştirici; Usta'da CrystalGain 0.7).</summary>
        private static float BotWeight(MetaEffect e)
        {
            switch (e)
            {
                case MetaEffect.DieImpact: return 1f;
                case MetaEffect.DiePower: return 1f;
                case MetaEffect.DieReturn: return 0.8f;
                case MetaEffect.CastleHp: return 0.8f;
                case MetaEffect.DraftCard: return 0.9f;
                case MetaEffect.FreeShopCard: return 0.7f;
                case MetaEffect.WaveRepair: return 0.6f;
                case MetaEffect.StartShield: return 0.5f;
                case MetaEffect.DieSteady: return 0.45f;
                case MetaEffect.StartGold: return 0.4f;
                case MetaEffect.GoldGain: return 0.4f;
                default: return 0.3f;
            }
        }

        private static readonly HashSet<string> StarterFaces = new HashSet<string> { "fireball", "chain_lightning", "shockwave", "shield", "frost_nova" };

        // ------------------------------------------------------------------ 28: Market path (beklenen oyuncunun ana yolu)

        /// <summary>
        /// 28 (K5): beklenen oyuncunun ana yolu (BotProfiles'ın modeli: her seviye 1 zafer 2★ + ilk geçiş + yarım dalgada 1 kayıp;
        /// gezegen sandıkları 2★ × geçilen seviye), her seviye sonunda en ucuzdan alım. Ölçütler: her seviyede ≥ 1 alım (katman
        /// bitmediyse), gezegen sonunda (boss geçilince, yeni katman açılmadan) alınabilenlerin ~%75'i.
        /// </summary>
        private static void AppendMarketPath(StringBuilder sb, Data data)
        {
            var inv = CultureInfo.InvariantCulture;
            var p = new Player { LevelStates = new LevelState[data.Levels.Count] };
            for (int i = 0; i < p.LevelStates.Length; i++) p.LevelStates[i] = new LevelState();
            var c = data.Campaign;
            sb.AppendLine("## Market path (expected player)");
            sb.AppendLine();
            sb.AppendLine("| Planet | Tier | Dice | Crystals earned | Buys per level | Bought / open at boss | Left |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            bool everyLevel = true;
            var coverage = new List<int>();
            int start = 0;
            var buys = new List<int>();
            int earnedPlanet = 0;
            for (int i = 0; i < data.Levels.Count; i++)
            {
                var lv = data.Levels[i];
                float ps = PlanetScale(data, i);
                int waves = Mathf.Max(1, lv.WaveCount);
                float cm = 1f + Total(p, data, MetaEffect.CrystalGain);
                float ww = lv.CrystalWaveWeight;   // 75 (3.5)
                int gain = i == 0
                    ? CrystalRewards.Compute(data.Economy, true, waves, 3, cm, lv.firstClearCrystals, ps, ww).Total   // 75: Level 1 = eğitim (3★, kayıp yok)
                    : CrystalRewards.Compute(data.Economy, true, waves, 2, cm, lv.firstClearCrystals, ps, ww).Total
                      + CrystalRewards.Compute(data.Economy, false, waves / 2, 0, cm, 0, ps, ww).Total;
                p.LevelStates[i].BestStars = i == 0 ? 3 : 2;
                // sandıklar: gezegende 2★ × geçilen seviye
                if (c != null && c.starChests != null)
                {
                    int planet = data.PlanetOf[i];
                    int stars = 2 * (data.IndexInPlanet[i] + 1), before = 2 * data.IndexInPlanet[i];
                    for (int k = 0; k < c.starChests.Length; k++)
                        if (c.starChests[k] != null && stars >= c.starChests[k].stars && before < c.starChests[k].stars)
                            gain += Progression.ChestCrystals(c, planet, k);
                }
                p.Crystals += gain;
                earnedPlanet += gain;
                int b = Buy(data, p, Policy.Cheapest, 0);
                buys.Add(b);
                OpenStock(data, p, out int rem, out int total);
                if (b == 0 && rem > 0) everyLevel = false;
                if (data.BossOf[i] == i)
                {
                    int pct = total > 0 ? 100 * (total - rem) / total : 100;
                    coverage.Add(pct);
                    sb.AppendLine(string.Format(inv, "| {0} | {1} | {2} | {3} | {4} | {5}/{6} = {7}% | {8} |",
                        c != null && c.Planet(data.PlanetOf[i]) != null ? c.Planet(data.PlanetOf[i]).displayName : "P" + data.PlanetOf[i],
                        p.Tier, p.Dice, earnedPlanet, string.Join(" ", buys), total - rem, total, pct, p.Crystals));
                    buys.Clear();
                    earnedPlanet = 0;
                    UpdateMarket(data, p);
                }
                start++;
            }
            sb.AppendLine();
            sb.AppendLine(string.Format(inv, "- Every level ≥ 1 purchase while the tier is open: **{0}**", everyLevel ? "yes" : "no"));
            sb.AppendLine(string.Format(inv, "- Bought at each boss (target ~75%): **{0}**", string.Join(" / ", coverage.Select(x => x + "%"))));
            sb.AppendLine(string.Format(inv, "- Market total (4 dice): {0} levels, {1} crystals", data.TreeLevels, data.TreeCost));
            sb.AppendLine();
        }

        /// <summary>Açık katmanlarda kalan ve toplam alınabilir seviye sayısı (zar tabanları hariç).</summary>
        private static void OpenStock(Data data, Player p, out int remaining, out int total)
        {
            remaining = total = 0;
            foreach (var n in data.Nodes)
            {
                int cap = n.CapAt(p.Tier);
                for (int z = 0; z < (n.perDie ? p.Dice : 1); z++)
                {
                    int die = n.perDie ? z : -1;
                    int floor = n.perDie ? Mathf.Min(p.Floors[z], cap) : 0;
                    total += Mathf.Max(0, cap - floor);
                    remaining += Mathf.Max(0, cap - Mathf.Max(floor, p.Level(n, die)));
                }
            }
            // 75 (3.5): açılmış yüzlerin açık katmandaki seviyeleri
            int faceCap = data.Economy != null ? data.Economy.FaceLevelCap(p.Tier) : 1;
            for (int i = 0; i < data.Faces.Count; i++)
            {
                int at = data.FaceUnlock[i];
                if (at >= 0 && p.LevelStates[at].BestStars <= 0) continue;
                int cap = Mathf.Min(faceCap, data.Faces[i].MaxLevel);
                total += Mathf.Max(0, cap - 1);
                remaining += Mathf.Max(0, cap - p.FaceLevel(data.Faces[i]));
            }
        }

        // ------------------------------------------------------------------ yardımcı

        private static float Gauss(System.Random rng)
        {
            double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
        }

        private static int Median(IEnumerable<int> values) => Percentile(values.ToList(), 0.5f);

        private static int Percentile(List<int> values, float q)
        {
            if (values.Count == 0) return 0;
            var sorted = values.OrderBy(v => v).ToList();
            return sorted[Mathf.Clamp(Mathf.RoundToInt(q * (sorted.Count - 1)), 0, sorted.Count - 1)];
        }
    }
}
