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
using DiceSiege.Economy;
using DiceSiege.Enemies;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Utils
{
    /// <summary>
    /// Yalnız editör (27, Adım 3): toplu bot ölçümü. Play modunda koddan başlatılır (Begin): seviye listesi × oyuncu profili
    /// (BotProfiles) × bot becerisi (BotSkill) × koşu sayısı. Her koşudan önce profilin kaydı test dosyasına yazılır ve okunur,
    /// seviye normal versiyonda başlar, bot oynar (DebugAutoPlayer, advance kapalı, tekrar yok). Oyunu kendisi yürütür (MCP ile
    /// kare kare adımlama gerekmez). Sonuç her koşudan sonra Temp/BotRuns/&lt;ad&gt;.csv'ye eklenir, bitince &lt;ad&gt;.md özeti.
    /// Gerçek kayıtla (progress.json) çalışmayı reddeder: önce SaveSystem.UseTestFile.
    /// </summary>
    public sealed class BotBatchRunner : MonoBehaviour
    {
        public struct Job
        {
            public int Level;
            public BotProfileKind Profile;
            public BotSkill Skill;
            public int Run;
            /// <summary>28: profilin kurulduğu seviye (0: otomatik).</summary>
            public int ProfileLevel;
            /// <summary>39: Human becerisinde oyuncunun becerisi (z) ve tohumu.</summary>
            public float Z;
            public int Seed;
        }

        private struct Row
        {
            public Job Job;
            public bool Win;
            public float Core;
            public int Stars;
            public float Seconds;
            public string Cause;
        }

        public static BotBatchRunner Current { get; private set; }
        /// <summary>Kısa durum (MCP ile yoklamak için).</summary>
        public static string Status { get; private set; } = "idle";
        public static string LastCsv { get; private set; }

        private readonly List<Job> _jobs = new List<Job>();
        private readonly List<Row> _rows = new List<Row>();
        private string _name, _csv, _md;
        private float _speed = 6f, _maxDelta = 0.1f, _oldMaxDelta;
        private int _oldTarget;
        private int _index = -1;
        private int _state;   // 0 sıradaki, 1 koşu sürüyor, 2 bitti
        private float _startReal, _batchStartReal;
        private string _profileText = "";
        private int _dice;
        private RunController _run;
        private MetaSystem _meta;
        private DebugAutoPlayer _bot;
        private EnemyManager _enemies;
        private Castle _castle;
        private WaveSpawner _waves;
        // tanı (Adım 6): hasar türleri, kaleye hasar verenler, dalga sonlarında Core, sahadaki en çok düşman
        private readonly float[] _dmgByType = new float[3];
        private readonly Dictionary<string, float> _castleDmg = new Dictionary<string, float>();
        private readonly StringBuilder _coreByWave = new StringBuilder();
        private int _maxAlive;
        // 39: kalabalık vuruşlar (0.4 sn içinde ≥ 3 ölüm), dalga süreleri, sahadaki ortalama düşman
        private float _aimScale = 1f;
        private readonly List<float> _killTimes = new List<float>();
        private int _crowd3, _crowd5;
        private float _waveStart = -1f;
        private readonly StringBuilder _waveSecs = new StringBuilder();
        private float _aliveSum, _aliveTime;

        /// <summary>
        /// Toplu ölçümü başlatır. levels: global seviye numaraları; profiles / skills: virgülle ("Expected,Floor", "Good,Mid").
        /// speed: oyun hızı; maxDelta: kare başına en çok oyun zamanı (Time.maximumDeltaTime).
        /// </summary>
        /// <param name="profileLevel">28: profilin seviyesi (0: otomatik).</param>
        /// <param name="zs">39: Human becerisinde oyuncuların becerisi (z, virgülle; boş: "0"). Her z × koşu ayrı oyuncu (tohumlu).</param>
        /// <param name="aimScale">39: Human'ın halka hatası çarpanı (kalibrasyon).</param>
        public static string Begin(string name, int[] levels, string profiles, string skills, int runs, float speed = 6f, float maxDelta = 0.1f,
            int profileLevel = 0, string zs = null, float aimScale = 1f)   // 75 (2.1): Hazard basamağı (tier) silindi
        {
            if (!Application.isPlaying) return "not playing";
            if (SaveSystem.ActiveFile == SaveSystem.DefaultFile) return "refused: active save is the real progress file";
            if (Current != null) return "busy: " + Status;
            var kinds = Parse<BotProfileKind>(profiles);
            var sk = Parse<BotSkill>(skills);
            if (levels == null || levels.Length == 0 || kinds.Count == 0 || sk.Count == 0 || runs < 1) return "nothing to run";

            var go = new GameObject("BotBatch");
            var r = go.AddComponent<BotBatchRunner>();
            r._name = name;
            r._speed = speed;
            r._maxDelta = maxDelta;
            r._aimScale = aimScale;
            var zList = new List<float>();
            if (!string.IsNullOrEmpty(zs))
                foreach (var part in zs.Split(','))
                    if (float.TryParse(part.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float zv)) zList.Add(zv);
            if (zList.Count == 0) zList.Add(0f);
            foreach (int lv in levels)
                foreach (var k in kinds)
                    foreach (var s in sk)
                    {
                        int zCount = s == BotSkill.Human ? zList.Count : 1;
                        for (int zi = 0; zi < zCount; zi++)
                            for (int i = 1; i <= runs; i++)
                                r._jobs.Add(new Job
                                {
                                    Level = lv, Profile = k, Skill = s, Run = i, ProfileLevel = Mathf.Max(0, profileLevel),
                                    Z = s == BotSkill.Human ? zList[zi] : 0f, Seed = lv * 1000 + i * 37 + zi * 7 + 1
                                });
                    }
            Current = r;
            return "started " + name + ": " + r._jobs.Count + " runs";
        }

        /// <summary>Çalışan ölçümü durdurur (yazılanlar kalır).</summary>
        public static string Stop()
        {
            if (Current == null) return "idle";
            Current.Finish("stopped");
            return Status;
        }

        private static List<T> Parse<T>(string csv) where T : struct
        {
            var list = new List<T>();
            if (string.IsNullOrEmpty(csv)) return list;
            foreach (var part in csv.Split(','))
                if (Enum.TryParse(part.Trim(), true, out T v)) list.Add(v);
            return list;
        }

        private void Start()
        {
            _run = FindFirstObjectByType<RunController>();
            if (_run != null) _run.OfferContinueEnabled = false;   // 28: Devam Et penceresi botu dondurmasın (ölçüm Devam Et'siz)
            _meta = FindFirstObjectByType<MetaSystem>();
            _enemies = FindFirstObjectByType<EnemyManager>();
            _castle = FindFirstObjectByType<Castle>();
            _waves = FindFirstObjectByType<WaveSpawner>();
            if (_enemies != null) _enemies.DamagedBy += OnEnemyDamaged;
            if (_enemies != null) _enemies.Killed += OnKilled;
            if (_castle != null) _castle.Damaged += OnCastleDamaged;
            if (_waves != null) _waves.WaveCleared += OnWaveCleared;
            if (_waves != null) _waves.WaveStarted += OnWaveStarted;
            foreach (var b in FindObjectsByType<DebugAutoPlayer>(FindObjectsSortMode.None)) Destroy(b);   // tek bot
            _bot = gameObject.AddComponent<DebugAutoPlayer>();
            _bot.advance = false;
            _bot.maxRetries = 0;
            _bot.speed = _speed;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "BotRuns"));
            Directory.CreateDirectory(dir);
            _csv = Path.Combine(dir, _name + ".csv");
            _md = Path.Combine(dir, _name + ".md");
            LastCsv = _csv;
            File.WriteAllText(_csv, "level,planet,index,kind,feature,profile,skill,run,dice,result,core,stars,wave,waves,seconds,kills,throws," +
                                    "flyerShots,shieldShots,bossHp,bossMax,bossStrikes,cause,realSeconds,profileText,dmgArea,dmgImpact,dmgProjectile,maxAlive,coreByWave,castleDamageBy," +
                                    "z,aimErr,flyArc,flyNaive,steady,wild,lapses,crowd3,crowd5,killsPerThrow,avgAlive,waveSeconds,knowledge,persona\n", new UTF8Encoding(false));
            _oldMaxDelta = Time.maximumDeltaTime;
            _oldTarget = Application.targetFrameRate;
            Time.maximumDeltaTime = _maxDelta;
            Application.targetFrameRate = -1;
            // editör arka plandayken (ekran kilitli) Play kare ilerletmiyordu (Adım 6): ölçüm boyunca arka planda da çalışsın
            Application.runInBackground = true;
            _batchStartReal = Time.realtimeSinceStartup;
            Status = _name + ": 0/" + _jobs.Count;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_enemies != null) _enemies.DamagedBy -= OnEnemyDamaged;
            if (_enemies != null) _enemies.Killed -= OnKilled;
            if (_castle != null) _castle.Damaged -= OnCastleDamaged;
            if (_waves != null) _waves.WaveCleared -= OnWaveCleared;
            if (_waves != null) _waves.WaveStarted -= OnWaveStarted;
        }

        private void ResetDiagnostics()
        {
            Array.Clear(_dmgByType, 0, _dmgByType.Length);
            _castleDmg.Clear();
            _coreByWave.Length = 0;
            _maxAlive = 0;
            _killTimes.Clear();
            _crowd3 = _crowd5 = 0;
            _waveStart = -1f;
            _waveSecs.Length = 0;
            _aliveSum = _aliveTime = 0f;
        }

        /// <summary>39: 0.4 sn (oyun zamanı) içinde 3 / 5 ölüm = kalabalık vuruş (eşiği geçtiği an bir kez sayılır).</summary>
        private void OnKilled(Enemy e)
        {
            if (_state != 1) return;
            float now = Time.time;
            _killTimes.Add(now);
            while (_killTimes.Count > 0 && now - _killTimes[0] > 0.4f) _killTimes.RemoveAt(0);
            if (_killTimes.Count == 3) _crowd3++;
            if (_killTimes.Count == 5) _crowd5++;
        }

        private void OnWaveStarted(int wave)
        {
            if (_state != 1) return;
            _waveStart = Time.time;
        }

        private void OnEnemyDamaged(Enemy e, float amount, DamageType type)
        {
            if (_state != 1) return;
            int i = (int)type;
            if (i >= 0 && i < _dmgByType.Length) _dmgByType[i] += amount;
        }

        /// <summary>Kaleye hasar: o an kuşatan düşmanların türlerine eşit bölünür (kaynağı olay vermiyor; yaklaşık).</summary>
        private void OnCastleDamaged(Castle c, float amount)
        {
            if (_state != 1 || _enemies == null) return;
            int n = 0;
            foreach (var e in _enemies.Active) if (e != null && e.IsAlive && e.State == EnemyState.Sieging) n++;
            if (n == 0) { Add("other", amount); return; }
            foreach (var e in _enemies.Active)
                if (e != null && e.IsAlive && e.State == EnemyState.Sieging) Add(e.Config.name, amount / n);
        }

        private void Add(string key, float v) => _castleDmg[key] = (_castleDmg.TryGetValue(key, out float o) ? o : 0f) + v;

        private void OnWaveCleared(int wave)
        {
            if (_state != 1 || _castle == null) return;
            if (_coreByWave.Length > 0) _coreByWave.Append('/');
            _coreByWave.Append(Mathf.RoundToInt(_castle.Hp / Mathf.Max(1f, _castle.MaxHp) * 100f));
            if (_waveStart >= 0f)
            {
                if (_waveSecs.Length > 0) _waveSecs.Append('/');
                _waveSecs.Append(Mathf.RoundToInt(Time.time - _waveStart));
                _waveStart = -1f;
            }
        }

        private void Update()
        {
            if (_run == null || _state == 2) return;
            if (_state == 0) { Next(); return; }
            // koşu sürüyor
            if (_enemies != null && _enemies.ActiveCount > _maxAlive) _maxAlive = _enemies.ActiveCount;
            if (_enemies != null && _run.State == RunState.Playing && !_run.IsPaused && Time.deltaTime > 0f && _waves != null && _waves.Phase != WavePhase.Countdown)
            {
                _aliveSum += _enemies.ActiveCount * Time.deltaTime;
                _aliveTime += Time.deltaTime;
            }
            if (_bot.Done) { Collect(); _state = 0; return; }
            if (_run.State == RunState.Playing && _run.Seconds > 1500f)
            {
                Write(_jobs[_index], "TIMEOUT", null);
                _run.ToMenu();
                _state = 0;
            }
        }

        private void Next()
        {
            _index++;
            if (_index >= _jobs.Count) { Finish("done"); return; }
            var job = _jobs[_index];
            var c = _run.Campaign;
            var r = c != null ? c.FromNumber(job.Level) : LevelRef.None;
            int profileLevel = job.ProfileLevel > 0 ? job.ProfileLevel : job.Level;
            var data = BotProfiles.Build(c, _run.Economy, _meta != null ? _meta.Nodes : null, profileLevel, job.Profile, out _profileText, out _dice);
            SaveSystem.Save(data, SaveSystem.ActiveFile);
            _run.ReloadProgress();
            if (_meta != null) _meta.Apply();
            _bot.skill = job.Skill;
            _bot.speed = _speed;
            _bot.persona = job.Skill == BotSkill.Human ? HumanPersona.FromZ(job.Z, job.Seed, _aimScale) : null;
            if (job.Skill == BotSkill.Human) UnityEngine.Random.InitState(job.Seed);
            _bot.Rearm();
            if (!r.IsValid || !_run.Play(r))
            {
                Write(job, "LOCKED", null);
                return;   // _state 0 kalır: sıradaki
            }
            _startReal = Time.realtimeSinceStartup;
            ResetDiagnostics();
            _state = 1;
            Status = string.Format(CultureInfo.InvariantCulture, "{0}: {1}/{2} running L{3} {4} {5} #{6}", _name, _index + 1, _jobs.Count,
                job.Level, job.Profile, job.Skill, job.Run);
        }

        private void Collect()
        {
            var job = _jobs[_index];
            var res = _run.LastResult;
            Write(job, res.Victory ? "WIN" : "LOSS", res);
        }

        private void Write(Job job, string result, RunResult? rr)
        {
            var inv = CultureInfo.InvariantCulture;
            var c = _run.Campaign;
            var lr = c != null ? c.FromNumber(job.Level) : LevelRef.None;
            var lv = c != null ? c.Level(lr) : null;
            var res = rr ?? default;
            var boss = _bot.Boss;
            string cause = "";
            if (result == "LOSS") cause = boss != null && boss.BossStrikes >= 3 ? "strikes" : "core";
            float bossHp = boss != null ? (boss.IsAlive ? boss.Hp : 0f) : -1f;
            float real = Time.realtimeSinceStartup - _startReal;
            var line = string.Join(",", new[]
            {
                job.Level.ToString(inv), lr.planet.ToString(inv), (lr.level + 1).ToString(inv), lv != null ? lv.kind.ToString() : "?",
                lv != null ? lv.featureName.Replace(",", " ") : "?", job.Profile.ToString(), job.Skill.ToString(), job.Run.ToString(inv),
                _dice.ToString(inv), result, (res.HpFraction * 100f).ToString("0", inv), res.Stars.ToString(inv), res.Wave.ToString(inv),
                res.TotalWaves.ToString(inv), res.Seconds.ToString("0", inv), res.Kills.ToString(inv), _bot.Throws.ToString(inv),
                _bot.FlyerShots.ToString(inv), _bot.ShieldShots.ToString(inv), bossHp.ToString("0", inv), _bot.BossMaxHp.ToString("0", inv),
                boss != null ? boss.BossStrikes.ToString(inv) : "", cause, real.ToString("0", inv), "\"" + _profileText.Replace("\"", "'") + "\"",
                _dmgByType[(int)DamageType.Area].ToString("0", inv), _dmgByType[(int)DamageType.Impact].ToString("0", inv),
                _dmgByType[(int)DamageType.Projectile].ToString("0", inv), _maxAlive.ToString(inv), _coreByWave.ToString(),
                string.Join(";", _castleDmg.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + ":" + kv.Value.ToString("0", inv))),
                // 39
                job.Z.ToString("0.00", inv), _bot.AimErrMean.ToString("0.00", inv), _bot.HumanFlyerArc.ToString(inv), _bot.HumanFlyerNaive.ToString(inv),
                _bot.SteadyThrows.ToString(inv), _bot.WildThrows.ToString(inv), _bot.Lapses.ToString(inv), _crowd3.ToString(inv), _crowd5.ToString(inv),
                (_bot.Throws > 0 ? res.Kills / (float)_bot.Throws : 0f).ToString("0.00", inv),
                (_aliveTime > 0f ? _aliveSum / _aliveTime : 0f).ToString("0.0", inv), _waveSecs.ToString(),
                "\"" + (job.Skill == BotSkill.Human ? _bot.KnowledgeText : "") + "\"",
                "\"" + (job.Skill == BotSkill.Human && _bot.persona != null ? _bot.persona.Describe() : "") + "\""
            });
            File.AppendAllText(_csv, line + "\n", new UTF8Encoding(false));
            _rows.Add(new Row { Job = job, Win = result == "WIN", Core = res.HpFraction * 100f, Stars = res.Stars, Seconds = res.Seconds, Cause = cause });
            Status = string.Format(inv, "{0}: {1}/{2} last L{3} {4} {5} {6} core {7:0}% ({8:0}s real)", _name, _index + 1, _jobs.Count,
                job.Level, job.Profile, job.Skill, result, res.HpFraction * 100f, real);
        }

        private void Finish(string how)
        {
            _state = 2;
            Time.maximumDeltaTime = _oldMaxDelta;
            Application.targetFrameRate = _oldTarget;
            // runInBackground açık kalır (Play bitince sıfırlanır): sıradaki ölçüm de arka planda başlayabilsin
            Time.timeScale = 1f;
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("# Bot batch " + _name + " (" + how + ", " + _rows.Count + " runs, " +
                          ((Time.realtimeSinceStartup - _batchStartReal) / 60f).ToString("0.0", inv) + " min)");
            sb.AppendLine();
            sb.AppendLine("| L | Profile | Skill | z | Win | Core % (mean) | Stars (mean) | Seconds (mean) | Losses by strikes |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (var g in _rows.GroupBy(r => new { r.Job.Level, r.Job.Profile, r.Job.Skill, r.Job.Z }))
            {
                var list = g.ToList();
                sb.AppendLine(string.Format(inv, "| {0} | {1} | {2} | {3:0.00} | {4}/{5} | {6:0} | {7:0.0} | {8:0} | {9} |", g.Key.Level,
                    g.Key.Profile, g.Key.Skill, g.Key.Z, list.Count(x => x.Win), list.Count, list.Average(x => x.Core), list.Average(x => x.Stars),
                    list.Average(x => x.Seconds), list.Count(x => x.Cause == "strikes")));
            }
            File.WriteAllText(_md, sb.ToString(), new UTF8Encoding(false));
            Status = _name + ": " + how + " (" + _rows.Count + "/" + _jobs.Count + ")";
            if (_bot != null) Destroy(_bot);
            if (_run != null && _run.State != RunState.Menu) _run.ToMenu();
            Current = null;
            Destroy(gameObject);
        }
    }
}
#endif
