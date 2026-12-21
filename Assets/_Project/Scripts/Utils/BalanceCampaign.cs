#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Dice;
using DiceSiege.Economy;
using DiceSiege.Enemies;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Utils
{
    /// <summary>
    /// 41: denge senaryosu (yalnız Play'de; varlıklara dokunmaz). Seviyenin düşman canı = oyunun canı × Planet[gezegen] ×
    /// W[gezegendeki sıra] (7: boss seviyesi); hız × Speed[gezegen]; kaleye kuşatma hasarı × Siege; koşu kristali × Crystal.
    /// Metin: "ad|w=1,1.05,…|p=1,1,…|s=1,…|g=1|c=1".
    /// </summary>
    public sealed class BalanceScenario
    {
        public string Name = "base";
        public float[] W = { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };
        public float[] Planet = { 1f, 1f, 1f, 1f, 1f };
        public float[] Speed = { 1f, 1f, 1f, 1f, 1f };
        public float Siege = 1f;
        public float Crystal = 1f;
        /// <summary>Koşu altını (Scrap) çarpanı ve dükkan fiyat çarpanı.</summary>
        public float Gold = 1f, Shop = 1f;
        /// <summary>Seviyeye özel ek can çarpanı (global numara → çarpan): "L=3:0.85,12:0.8".</summary>
        public readonly Dictionary<int, float> Level = new Dictionary<int, float>();

        public static BalanceScenario Parse(string s)
        {
            var sc = new BalanceScenario();
            if (string.IsNullOrEmpty(s)) return sc;
            var parts = s.Split('|');
            sc.Name = parts[0].Trim();
            for (int i = 1; i < parts.Length; i++)
            {
                var kv = parts[i].Split('=');
                if (kv.Length != 2) continue;
                if (kv[0].Trim() == "L")
                {
                    foreach (var item in kv[1].Split(','))
                    {
                        var lm = item.Split(':');
                        if (lm.Length == 2) sc.Level[int.Parse(lm[0].Trim(), CultureInfo.InvariantCulture)] = float.Parse(lm[1].Trim(), CultureInfo.InvariantCulture);
                    }
                    continue;
                }
                var vals = kv[1].Split(',').Select(v => float.Parse(v.Trim(), CultureInfo.InvariantCulture)).ToArray();
                switch (kv[0].Trim())
                {
                    case "w": Copy(vals, sc.W); break;
                    case "p": Copy(vals, sc.Planet); break;
                    case "s": Copy(vals, sc.Speed); break;
                    case "g": sc.Siege = vals[0]; break;
                    case "c": sc.Crystal = vals[0]; break;
                    case "m": sc.Gold = vals[0]; break;
                    case "sp": sc.Shop = vals[0]; break;
                }
            }
            return sc;
        }

        private static void Copy(float[] src, float[] dst)
        {
            for (int i = 0; i < dst.Length; i++) dst[i] = i < src.Length ? src[i] : src[src.Length - 1];
        }

        public float HpFor(LevelRef r, int number = 0) => Planet[Mathf.Clamp(r.planet, 0, Planet.Length - 1)] * W[Mathf.Clamp(r.level, 0, W.Length - 1)]
                                                          * (number > 0 && Level.TryGetValue(number, out float m) ? m : 1f);
        public float SpeedFor(LevelRef r) => Speed[Mathf.Clamp(r.planet, 0, Speed.Length - 1)];

        public override string ToString() => Name + "|w=" + Join(W) + "|p=" + Join(Planet) + "|s=" + Join(Speed) + "|g=" +
                                             Siege.ToString("0.###", CultureInfo.InvariantCulture) + "|c=" + Crystal.ToString("0.###", CultureInfo.InvariantCulture) +
                                             "|m=" + Gold.ToString("0.###", CultureInfo.InvariantCulture) + "|sp=" + Shop.ToString("0.###", CultureInfo.InvariantCulture) +
                                             (Level.Count > 0 ? "|L=" + string.Join(",", Level.OrderBy(kv => kv.Key).Select(kv => kv.Key + ":" + kv.Value.ToString("0.###", CultureInfo.InvariantCulture))) : "");

        private static string Join(float[] a) => string.Join(",", a.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// 41 (yalnız editör): botla kampanya. Boş kayıttan (ya da kaydedilmiş bir ara kayıttan) seviyeleri sırayla oynar: kaybedince
    /// tekrar (en çok maxAttempts; sonra "WALL": seviye geçilmiş sayılır, devam), her koşudan sonra Market'ten alır (beceriye göre),
    /// yıldız sandıklarını açar. Her deneme bir satır: sonuç, Core, süre, atış, isabet / öldürme, kaleye hasar (kaynak), altın
    /// (kaynak, harcama), dükkan, draft, kristal, Market, zar, boss. Senaryo (BalanceScenario) yalnız Play'de uygulanır. Sonuç
    /// Docs/Balance/runs/&lt;ad&gt;.csv; her zaferden sonra ara kayıt Docs/Balance/runs/snap/&lt;ad&gt;_Lnn.json. Gerçek kayıtla çalışmaz.
    /// </summary>
    public sealed class BalanceCampaign : MonoBehaviour
    {
        /// <summary>75 (3.1, ısı): parça süresi (gerçek dk; 0 sınırsız). Dolunca sıradaki seviyeye geçmeden durur ("part"); devam
        /// ara kayıttan (snapshot) yeni bir Begin ile.</summary>
        public static float PartMinutes = 0f;
        /// <summary>75 (3.1): tekrarda öğrenme: n. denemede k × AttemptLearn^(n−1) (en az k × AttemptFloor). 1: öğrenme yok.</summary>
        public static float AttemptLearn = 0.93f, AttemptFloor = 0.75f;
        /// <summary>75 (3.1): kare sınırı (Serin profil; eskiden −1 = sınırsız, bilgisayarı ısıtıyordu).</summary>
        public static int FrameCap = 30;

        public static BalanceCampaign Current { get; private set; }
        public static string Status { get; private set; } = "idle";
        public static string LastCsv { get; private set; }

        private string _name, _snapshot;
        private BalanceTier _tier;
        private float _k = 1f, _speed = 8f, _maxDelta = 0.15f, _oldMaxDelta;
        private int _from = 1, _to = 40, _maxAttempts = 6, _seed = 1, _oldTarget;
        private BalanceScenario _sc = new BalanceScenario();

        private RunController _run;
        private MetaSystem _meta;
        private EnemyManager _em;
        private Castle _castle;
        private WaveSpawner _waves;
        private RunWallet _wallet;
        private LevelDirector _dir;
        private DieThrower _thrower;
        private ShopController _shop;
        private BalanceBot _bot;

        private int _level, _attempt, _state;   // 0 sıradaki, 1 koşu, 2 bitti
        private float _endedAt = -1f, _startReal, _batchReal;
        private string _csv, _snapDir;
        private int _runs, _wins, _walls;
        private int _metaSpentRun;

        // koşu ölçümleri
        private readonly Dictionary<int, int> _hits = new Dictionary<int, int>();
        private readonly Dictionary<string, float> _hitsByType = new Dictionary<string, float>();
        private readonly Dictionary<string, int> _killsByType = new Dictionary<string, int>();
        private readonly Dictionary<string, float> _castleBy = new Dictionary<string, float>();
        private readonly float[] _dmgType = new float[3];
        private readonly int[] _gold = new int[6];
        private readonly StringBuilder _coreByWave = new StringBuilder();
        private readonly List<float> _killTimes = new List<float>();
        private int _dmgEvents, _killed, _crowd3, _maxAlive;
        private float _dmgSum, _castleDmg, _siegeSec, _aliveSum, _aliveTime;

        public static string Begin(string name, string tier, float k, int from, int to, int maxAttempts, float speed, float maxDelta,
            string scenario, int seed, string snapshot = null, bool legacySeparation = false)
        {
            if (!Application.isPlaying) return "not playing";
            if (SaveSystem.ActiveFile == SaveSystem.DefaultFile) return "refused: active save is the real progress file";
            if (Current != null) return "busy: " + Status;
            if (!Enum.TryParse(tier, true, out BalanceTier t)) return "bad tier";
            var go = new GameObject("BalanceCampaign");
            var c = go.AddComponent<BalanceCampaign>();
            c._name = name;
            c._tier = t;
            c._k = k;
            c._from = Mathf.Max(1, from);
            c._to = to;
            c._maxAttempts = Mathf.Max(1, maxAttempts);
            c._speed = speed;
            c._maxDelta = maxDelta;
            c._sc = BalanceScenario.Parse(scenario);
            c._seed = seed;
            c._snapshot = snapshot;
            EnemyManager.LegacySeparationForTest = legacySeparation;
            Current = c;
            DiceSiege.UI.PrivacyScreen.SkipForAutomation();   // 46 (Adım 4): yaş / rıza ekranı botları durdurmasın
            return "started " + name + " " + t + " L" + c._from + "-" + to + " " + c._sc;
        }

        public static string Stop()
        {
            if (Current == null) return "idle";
            Current.Finish("stopped");
            return Status;
        }

        private void Start()
        {
            _run = FindFirstObjectByType<RunController>();
            _meta = FindFirstObjectByType<MetaSystem>();
            _em = FindFirstObjectByType<EnemyManager>();
            _castle = FindFirstObjectByType<Castle>();
            _waves = FindFirstObjectByType<WaveSpawner>();
            _wallet = FindFirstObjectByType<RunWallet>();
            _dir = FindFirstObjectByType<LevelDirector>();
            _thrower = FindFirstObjectByType<DieThrower>();
            _shop = FindFirstObjectByType<ShopController>();
            _run.OfferContinueEnabled = false;
            foreach (var b in FindObjectsByType<DebugAutoPlayer>(FindObjectsSortMode.None)) Destroy(b);
            foreach (var b in FindObjectsByType<BalanceBot>(FindObjectsSortMode.None)) Destroy(b);
            _bot = gameObject.AddComponent<BalanceBot>();
            _bot.skill = BalanceSkill.For(_tier, _k);
            _bot.speed = _speed;

            _em.Damaged += OnDamaged;
            _em.DamagedBy += OnDamagedBy;
            _em.Killed += OnKilled;
            _castle.Damaged += OnCastle;
            _wallet.Gained += OnGold;
            _waves.WaveCleared += OnWaveCleared;
            _dir.LevelLoaded += OnLevelLoaded;
            _run.StateChanged += OnState;

            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "Balance", "runs"));
            _snapDir = Path.Combine(root, "snap");
            Directory.CreateDirectory(_snapDir);
            _csv = Path.Combine(root, _name + ".csv");
            LastCsv = _csv;
            File.WriteAllText(_csv, "name,tier,k,scenario,level,planet,idx,kind,feature,attempt,result,core,stars,wave,waves,seconds,real,kills,throws,kpt," +
                                    "hitsPerKill,dmgPerHit,impactShare,castleDmg,castleTop,siegeSec,maxAlive,avgAlive,crowd3,goldEarned,goldKill,goldWave,goldFace," +
                                    "goldSpent,shopRepair,shopFace,shopPower,draftFace,draftMerge,draftUpgrade,draftItem,draftRepair,draftSkip,crystalsRun,crystalsBal," +
                                    "metaSpent,metaLevels,dice,bossHpLeft,bossMax,bossStrikes,flyerArcs,steady,aimErr,enemyHpMult,coreByWave,hitsByType,killsByType," +
                                    "kEff,odFired,odAimed,odWaits,bestCombo,doubles\n",
                new UTF8Encoding(false));

            // kayıt: boş (FTUE görülmüş) ya da ara kayıt
            ProgressData data = null;
            if (!string.IsNullOrEmpty(_snapshot))
            {
                string p = Path.Combine(_snapDir, _snapshot);
                if (File.Exists(p)) data = JsonUtility.FromJson<ProgressData>(File.ReadAllText(p));
            }
            if (data == null)
            {
                data = new ProgressData();
                data.totals.runs = 1;
            }
            MarkFtue(data);
            // 75 (2.0): Level 1 = eğitim (TrainingSystem). Kampanya ölçümü eğitimi oynamaz: boş kayıtta L1 eğitimdeki gibi geçilmiş
            // sayılır (3★, eğitimin ölçülen kristali 169) ve ölçüm L2'den başlar.
            data.MarkFtue(TrainingSystem.TrainingDone);
            var l1 = _run.Campaign.Level(_run.Campaign.FromNumber(1));
            if (string.IsNullOrEmpty(_snapshot) && l1 != null && _from <= 1)
            {
                var lp = data.GetLevel(l1.id);
                lp.bestStars = 3; lp.wins = 1; lp.plays = 1;
                data.crystals += 169;
                _from = 2;
            }
            SaveSystem.Save(data, SaveSystem.ActiveFile);
            _run.ReloadProgress();
            if (_meta != null) _meta.Apply();

            _oldMaxDelta = Time.maximumDeltaTime;
            _oldTarget = Application.targetFrameRate;
            Time.maximumDeltaTime = _maxDelta;
            Application.targetFrameRate = FrameCap;   // 75: Serin profil (−1 sınırsız ısıtıyordu)
            Application.runInBackground = true;
            UnityEngine.Random.InitState(_seed);
            _level = _from;
            _attempt = 0;
            _batchReal = Time.realtimeSinceStartup;
            Status = _name + ": starting";
        }

        private void MarkFtue(ProgressData d)
        {
            foreach (var f in typeof(FtueSystem).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                if (f.IsLiteral && f.FieldType == typeof(string))
                {
                    string v = (string)f.GetRawConstantValue();
                    if (!v.EndsWith(":")) d.MarkFtue(v);
                }
            foreach (var g in UnityEditor.AssetDatabase.FindAssets("t:EnemyConfig"))
            {
                var e = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyConfig>(UnityEditor.AssetDatabase.GUIDToAssetPath(g));
                if (e != null) d.MarkFtue(FtueSystem.TipEnemyPrefix + e.id);
            }
            var c = _run.Campaign;
            for (int p = 0; p < c.PlanetCount; p++) if (c.Planet(p) != null) d.MarkFtue(FtueSystem.TipPlanetPrefix + c.Planet(p).id);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_em != null) { _em.Damaged -= OnDamaged; _em.DamagedBy -= OnDamagedBy; _em.Killed -= OnKilled; }
            if (_castle != null) _castle.Damaged -= OnCastle;
            if (_wallet != null) _wallet.Gained -= OnGold;
            if (_waves != null) _waves.WaveCleared -= OnWaveCleared;
            if (_dir != null) _dir.LevelLoaded -= OnLevelLoaded;
            if (_run != null) _run.StateChanged -= OnState;
        }

        // ------------------------------------------------------------------ senaryo

        private void OnLevelLoaded(LevelConfig lv)
        {
            var r = _dir.Ref;
            float hp = _sc.HpFor(r, _dir.Number), sp = _sc.SpeedFor(r);
            _em.SetModifiers(_em.SpeedMultiplier * sp, _em.HpMultiplier * hp);
            _em.SiegeDamageScale = _sc.Siege;
            if (_wallet != null) _wallet.RuleMultiplier *= _sc.Gold;
            if (_shop != null) _shop.PriceMultiplier *= _sc.Shop;
        }

        // ------------------------------------------------------------------ ölçüm olayları

        private bool Live => _state == 1 && _run.State == RunState.Playing;

        private void OnDamaged(Enemy e, float amount)
        {
            if (!Live || e == null) return;
            int id = e.GetInstanceID();
            _hits[id] = (_hits.TryGetValue(id, out int h) ? h : 0) + 1;
            _dmgEvents++;
            _dmgSum += amount;
        }

        private void OnDamagedBy(Enemy e, float amount, DamageType type)
        {
            if (!Live) return;
            int i = (int)type;
            if (i >= 0 && i < _dmgType.Length) _dmgType[i] += amount;
        }

        private void OnKilled(Enemy e)
        {
            if (!Live || e == null) return;
            int id = e.GetInstanceID();
            string n = e.Config.name;
            _hitsByType[n] = (_hitsByType.TryGetValue(n, out float hv) ? hv : 0f) + (_hits.TryGetValue(id, out int h) ? h : 0);
            _killsByType[n] = (_killsByType.TryGetValue(n, out int kv) ? kv : 0) + 1;
            _hits.Remove(id);
            _killed++;
            float now = Time.time;
            _killTimes.Add(now);
            while (_killTimes.Count > 0 && now - _killTimes[0] > 0.4f) _killTimes.RemoveAt(0);
            if (_killTimes.Count == 3) _crowd3++;
        }

        private void OnCastle(Castle c, float amount)
        {
            if (!Live) return;
            _castleDmg += amount;
            int n = 0;
            foreach (var e in _em.Active) if (e != null && e.IsAlive && e.State == EnemyState.Sieging) n++;
            if (n == 0) { Add(_castleBy, "other", amount); return; }
            foreach (var e in _em.Active)
                if (e != null && e.IsAlive && e.State == EnemyState.Sieging) Add(_castleBy, e.Config.name, amount / n);
        }

        private static void Add(Dictionary<string, float> d, string k, float v) => d[k] = (d.TryGetValue(k, out float o) ? o : 0f) + v;

        private void OnGold(GoldGain g)
        {
            if (!Live) return;
            int i = (int)g.Source;
            if (i >= 0 && i < _gold.Length) _gold[i] += g.Amount;
        }

        private void OnWaveCleared(int wave)
        {
            if (!Live) return;
            if (_coreByWave.Length > 0) _coreByWave.Append('/');
            _coreByWave.Append(Mathf.RoundToInt(_castle.Hp / Mathf.Max(1f, _castle.MaxHp) * 100f));
        }

        private void OnState(RunState s)
        {
            if (s == RunState.Playing && _state == 1) ResetMetrics();
        }

        private void ResetMetrics()
        {
            _hits.Clear();
            _hitsByType.Clear();
            _killsByType.Clear();
            _castleBy.Clear();
            Array.Clear(_dmgType, 0, _dmgType.Length);
            Array.Clear(_gold, 0, _gold.Length);
            _coreByWave.Length = 0;
            _killTimes.Clear();
            _dmgEvents = _killed = _crowd3 = _maxAlive = 0;
            _dmgSum = _castleDmg = _siegeSec = _aliveSum = _aliveTime = 0f;
            _bot.ResetRun();
        }

        // ------------------------------------------------------------------ akış

        private void Update()
        {
            if (_run == null || _state == 2) return;
            if (_state == 0) { Next(); return; }
            if (_run.State == RunState.Playing)
            {
                if (!_run.IsPaused && Time.deltaTime > 0f)
                {
                    int alive = _em.ActiveCount, sieging = 0;
                    foreach (var e in _em.Active) if (e != null && e.IsAlive && e.State == EnemyState.Sieging) sieging++;
                    _siegeSec += sieging * Time.deltaTime;
                    if (alive > _maxAlive) _maxAlive = alive;
                    if (_waves.Phase != WavePhase.Countdown) { _aliveSum += alive * Time.deltaTime; _aliveTime += Time.deltaTime; }
                }
                if (_run.Seconds > 1500f) { Write("TIMEOUT", default); _run.ToMenu(); AfterRun(false); }
                return;
            }
            if (_run.State == RunState.Victory || _run.State == RunState.Defeated)
            {
                if (_endedAt < 0f) _endedAt = Time.unscaledTime;
                if (Time.unscaledTime - _endedAt < 0.3f) return;
                _endedAt = -1f;
                var r = _run.LastResult;
                if (_sc.Crystal != 1f && r.Crystals.Total > 0)
                {
                    int delta = Mathf.RoundToInt(r.Crystals.Total * (_sc.Crystal - 1f));
                    _run.Progress.crystals = Mathf.Max(0, _run.Progress.crystals + delta);
                    _run.SaveNow();
                }
                _metaSpentRun = BuyMeta();
                ClaimChests();
                Write(r.Victory ? "WIN" : "LOSS", r);
                AfterRun(r.Victory);
            }
        }

        private void AfterRun(bool won)
        {
            _runs++;
            if (won)
            {
                _wins++;
                SaveSnap();
                _level++;
                _attempt = 0;
            }
            else
            {
                _attempt++;
                if (_attempt >= _maxAttempts)
                {
                    // duvar: seviye geçilmiş sayılır (ölçüm sonraki seviyelerle sürsün)
                    var lv = _run.Campaign.Level(_run.Campaign.FromNumber(_level));
                    if (lv != null)
                    {
                        var p = _run.Progress.GetLevel(lv.id);
                        p.wins = Mathf.Max(1, p.wins);
                        p.bestStars = Mathf.Max(1, p.bestStars);
                        _run.SaveNow();
                    }
                    _walls++;
                    WriteWall();
                    SaveSnap();
                    _level++;
                    _attempt = 0;
                }
            }
            _state = 0;
        }

        private void Next()
        {
            if (_level > _to || _level > _run.Campaign.TotalLevels) { Finish("done"); return; }
            if (PartMinutes > 0f && (Time.realtimeSinceStartup - _batchReal) / 60f >= PartMinutes) { Finish("part (next L" + _level + ")"); return; }   // 75: ısı
            _bot.skill = BalanceSkill.For(_tier, KEff);   // 75: tekrarda öğrenme
            var r = _run.Campaign.FromNumber(_level);
            if (_meta != null) _meta.Apply();
            if (!_run.Play(r))
            {
                Status = _name + ": LOCKED L" + _level;
                Finish("locked L" + _level);
                return;
            }
            _state = 1;
            ResetMetrics();
            _startReal = Time.realtimeSinceStartup;
            Status = string.Format(CultureInfo.InvariantCulture, "{0}: L{1} try {2} (runs {3}, wins {4}, walls {5}, {6:0.0} min)", _name, _level, _attempt + 1,
                _runs, _wins, _walls, (Time.realtimeSinceStartup - _batchReal) / 60f);
        }

        /// <summary>75: bu denemenin k'si (tekrarda öğrenme; küçük k daha iyi oyuncu).</summary>
        private float KEff => _k * Mathf.Max(AttemptFloor, Mathf.Pow(AttemptLearn, _attempt));

        private void SaveSnap()
        {
            try { File.WriteAllText(Path.Combine(_snapDir, _name + "_L" + _level.ToString("00") + ".json"), JsonUtility.ToJson(_run.Progress), new UTF8Encoding(false)); }
            catch (Exception ex) { Debug.LogWarning("[BAL] snap " + ex.Message); }
        }

        // ------------------------------------------------------------------ Market ve sandık

        private float Weight(MetaEffect e)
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
                case MetaEffect.CrystalGain: return _tier == BalanceTier.Expert ? 0.7f : 0.3f;
                default: return 0.3f;
            }
        }

        /// <summary>Kristali Market'e harcar (beceriye göre: Yeni oyuncu rastgele, diğerleri değer / fiyat). Harcananı döner.</summary>
        private int BuyMeta()
        {
            if (_meta == null) return 0;
            int spent = 0;
            var noise = _bot.skill.ChoiceNoise;
            for (int guard = 0; guard < 200; guard++)
            {
                MetaNodeConfig pick = null;
                int pickDie = -1;
                float best = float.MinValue;
                int dice = _meta.DiceCount;
                foreach (var n in _meta.Nodes)
                {
                    if (n == null || n.effect == MetaEffect.ExtraDie) continue;
                    for (int z = 0; z < (n.perDie ? dice : 1); z++)
                    {
                        int die = n.perDie ? z : -1;
                        if (_meta.Check(n, die) != MetaBlock.None) continue;
                        int price = _meta.Price(n, die);
                        float v = _tier == BalanceTier.Novice ? UnityEngine.Random.value : Weight(n.effect) * 200f / Mathf.Max(1, price) + UnityEngine.Random.value * noise;
                        if (v > best) { best = v; pick = n; pickDie = die; }
                    }
                }
                // 64: yüz seviyeleri de Market'te. Başlangıç dizilimindeki yüzlere odaklanır (insan gibi); öbürleri ancak kristal artınca
                Data.Faces.FaceConfig pickFace = null;
                if (_meta.Faces != null)
                    foreach (var f in _meta.Faces)
                    {
                        if (f == null || _meta.CheckFace(f) != MetaBlock.None) continue;
                        int fp = _meta.FacePrice(f);
                        float w = _tier == BalanceTier.Novice ? 1f : (StarterFaces.Contains(f.id) ? 1.3f : 0.15f);
                        float v = _tier == BalanceTier.Novice ? UnityEngine.Random.value : w * 200f / Mathf.Max(1, fp) + UnityEngine.Random.value * noise;
                        if (v > best) { best = v; pickFace = f; }
                    }
                if (pickFace != null)
                {
                    int fpr = _meta.FacePrice(pickFace);
                    if (!_meta.BuyFace(pickFace)) break;
                    spent += fpr;
                    continue;
                }
                if (pick == null) break;
                int pr = _meta.Price(pick, pickDie);
                if (!_meta.Buy(pick, pickDie)) break;
                spent += pr;
            }
            return spent;
        }

        /// <summary>64: botun önce yükselttiği yüzler (başlangıç dizilimleri).</summary>
        private static readonly HashSet<string> StarterFaces = new HashSet<string> { "fireball", "chain_lightning", "shockwave", "shield", "frost_nova" };

        private void ClaimChests()
        {
            var c = _run.Campaign;
            for (int p = 0; p < c.PlanetCount; p++)
                for (int g = 0; g < 5 && Progression.ChestsClaimable(c, _run.Progress, p) > 0; g++)
                    _run.ClaimChest(p);
        }

        private int MetaLevels()
        {
            int s = 0;
            if (_run.Progress.meta != null) foreach (var m in _run.Progress.meta) if (m != null) s += m.level;
            return s;
        }

        // ------------------------------------------------------------------ yazma

        private void Write(string result, RunResult r)
        {
            var inv = CultureInfo.InvariantCulture;
            var c = _run.Campaign;
            var lr = c.FromNumber(_level);
            var lv = c.Level(lr);
            Enemy boss = null;
            foreach (var e in _em.Active) if (e != null && e.Config.boss != null) boss = e;
            float bossMax = lv != null && lv.kind == LevelKind.Boss && c.Planet(lr.planet) != null ? BossMax(c.Planet(lr.planet)) * _em.HpMultiplier : 0f;
            float killsAll = _killsByType.Values.Sum();
            float hitsAll = _hitsByType.Values.Sum();
            float dmgAll = _dmgType.Sum();
            string castleTop = string.Join(";", _castleBy.OrderByDescending(kv => kv.Value).Take(4).Select(kv => kv.Key + ":" + kv.Value.ToString("0", inv)));
            string hbt = string.Join(";", _hitsByType.Where(kv => _killsByType.ContainsKey(kv.Key)).OrderBy(kv => kv.Key)
                .Select(kv => kv.Key + ":" + (kv.Value / Mathf.Max(1, _killsByType[kv.Key])).ToString("0.0", inv)));
            string kbt = string.Join(";", _killsByType.OrderBy(kv => kv.Key).Select(kv => kv.Key + ":" + kv.Value.ToString(inv)));
            var line = string.Join(",", new[]
            {
                _name, _tier.ToString(), _k.ToString("0.00", inv), "\"" + _sc.Name + "\"", _level.ToString(inv), lr.planet.ToString(inv), (lr.level + 1).ToString(inv),
                lv != null ? lv.kind.ToString() : "?", lv != null ? lv.featureName.Replace(",", " ") : "?", (_attempt + 1).ToString(inv), result,
                (r.HpFraction * 100f).ToString("0", inv), r.Stars.ToString(inv), r.Wave.ToString(inv), r.TotalWaves.ToString(inv), r.Seconds.ToString("0", inv),
                (Time.realtimeSinceStartup - _startReal).ToString("0", inv), r.Kills.ToString(inv), _bot.Throws.ToString(inv),
                (_bot.Throws > 0 ? r.Kills / (float)_bot.Throws : 0f).ToString("0.00", inv),
                (killsAll > 0 ? hitsAll / killsAll : 0f).ToString("0.00", inv), (_dmgEvents > 0 ? _dmgSum / _dmgEvents : 0f).ToString("0.0", inv),
                (dmgAll > 0 ? _dmgType[(int)DamageType.Impact] / dmgAll : 0f).ToString("0.00", inv), _castleDmg.ToString("0", inv), castleTop,
                _siegeSec.ToString("0", inv), _maxAlive.ToString(inv), (_aliveTime > 0 ? _aliveSum / _aliveTime : 0f).ToString("0.0", inv), _crowd3.ToString(inv),
                _wallet.Earned.ToString(inv), _gold[(int)GoldSource.Kill].ToString(inv), _gold[(int)GoldSource.WaveBonus].ToString(inv),
                _gold[(int)GoldSource.GoldFace].ToString(inv), _wallet.Spent.ToString(inv),
                _bot.ShopRepair.ToString(inv), _bot.ShopFace.ToString(inv), _bot.ShopPower.ToString(inv),
                _bot.DraftFace.ToString(inv), _bot.DraftMerge.ToString(inv), _bot.DraftUpgrade.ToString(inv), _bot.DraftItem.ToString(inv),
                _bot.DraftRepair.ToString(inv), _bot.DraftSkip.ToString(inv),
                r.Crystals.Total.ToString(inv), _run.Progress.crystals.ToString(inv), _metaSpentRun.ToString(inv), MetaLevels().ToString(inv),
                (_meta != null ? _meta.DiceCount : 2).ToString(inv),
                boss != null ? boss.Hp.ToString("0", inv) : (lv != null && lv.kind == LevelKind.Boss && result == "WIN" ? "0" : ""),
                bossMax.ToString("0", inv), boss != null ? boss.BossStrikes.ToString(inv) : "",
                _bot.FlyerArcs.ToString(inv), _bot.SteadyThrows.ToString(inv), (_bot.Throws > 0 ? _bot.AimErrSum / _bot.Throws : 0f).ToString("0.00", inv),
                _sc.HpFor(lr, _level).ToString("0.000", inv), _coreByWave.ToString(), hbt, kbt,
                KEff.ToString("0.000", inv), Od != null ? Od.Fired.ToString(inv) : "", _bot.OdAimed.ToString(inv), _bot.OdWaits.ToString(inv),
                Od != null ? Od.BestCombo.ToString(inv) : "", Od != null ? Od.DoublesCount.ToString(inv) : ""
            });
            File.AppendAllText(_csv, line + "\n", new UTF8Encoding(false));
            Status = string.Format(inv, "{0}: L{1} try {2} {3} core {4:0}% ({5:0}s real; runs {6}, wins {7}, walls {8})", _name, _level, _attempt + 1, result,
                r.HpFraction * 100f, Time.realtimeSinceStartup - _startReal, _runs + 1, _wins + (result == "WIN" ? 1 : 0), _walls);
        }

        private static OverdriveSystem Od => OverdriveSystem.Main;

        private static float BossMax(PlanetConfig p)
        {
            if (p.enemyHp != null)
                foreach (var o in p.enemyHp) if (o != null && o.enemy != null && o.enemy.boss != null) return o.hp;
            return 0f;
        }

        private void WriteWall()
        {
            var c = _run.Campaign;
            var lr = c.FromNumber(_level);
            var lv = c.Level(lr);
            File.AppendAllText(_csv, string.Join(",", new[]
            {
                _name, _tier.ToString(), _k.ToString("0.00", CultureInfo.InvariantCulture), "\"" + _sc.Name + "\"", _level.ToString(), lr.planet.ToString(),
                (lr.level + 1).ToString(), lv != null ? lv.kind.ToString() : "?", lv != null ? lv.featureName.Replace(",", " ") : "?", _maxAttempts.ToString(), "WALL"
            }) + "\n", new UTF8Encoding(false));
        }

        private void Finish(string how)
        {
            _state = 2;
            Time.maximumDeltaTime = _oldMaxDelta;
            Application.targetFrameRate = _oldTarget;
            Time.timeScale = 1f;
            EnemyManager.LegacySeparationForTest = false;
            if (_em != null) _em.SiegeDamageScale = 1f;
            Status = string.Format(CultureInfo.InvariantCulture, "{0}: {1} (runs {2}, wins {3}, walls {4}, {5:0.0} min)", _name, how, _runs, _wins, _walls,
                (Time.realtimeSinceStartup - _batchReal) / 60f);
            if (_bot != null) Destroy(_bot);
            if (_run != null && _run.State != RunState.Menu) _run.ToMenu();
            Current = null;
            Destroy(gameObject);
        }
    }
}
#endif
