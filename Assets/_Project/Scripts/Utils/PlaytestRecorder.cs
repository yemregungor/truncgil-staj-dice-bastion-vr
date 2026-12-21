#if UNITY_EDITOR || DS_PLAYTEST_RECORD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DiceSiege.Combat;
using DiceSiege.Data;
using DiceSiege.Dice;
using DiceSiege.Economy;
using DiceSiege.Enemies;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DiceSiege.Utils
{
    /// <summary>
    /// 41: telefon kayıtçısı (yalnız test build'inde: DS_PLAYTEST_RECORD tanımıyla derlenir ve kendiliğinden çalışır; yayın build'inde
    /// dosya boş derlenir). Editörde derlenir ama yalnız <see cref="EditorEnabled"/> açıkken çalışır (test). Oyunun olaylarını satır
    /// satır JSON olarak Application.persistentDataPath/playtest_log.jsonl dosyasına ekler (oturumlar arasında sürer): oturum, koşu
    /// başı (seviye, zar, Market, kristal), her atış (zar, güç, Steady, üstteki yüz), zarın sonucu (yüz, isabet, öldürme), dalga
    /// başı / sonu (Core, sahadaki düşman, altın, dalgadaki öldürme ve kaleye hasar türlere göre), dükkan, draft, Market, koşu sonu
    /// (sonuç, Core, yıldız, süre, kristal, altın). Android'de dosya: Android/data/com.yemregames.dicebastion/files/.
    /// </summary>
    public sealed class PlaytestRecorder : MonoBehaviour
    {
        public const string FileName = "playtest_log.jsonl";
#if UNITY_EDITOR
        /// <summary>Editörde çalışsın mı (test).</summary>
        public static bool EditorEnabled
        {
            get => UnityEditor.SessionState.GetBool("ds_playtest_record", false);
            set => UnityEditor.SessionState.SetBool("ds_playtest_record", value);
        }
#endif

        private static PlaytestRecorder _instance;
        private StreamWriter _w;
        private RunController _run;
        private DieThrower _thrower;
        private DieImpactSystem _impact;
        private EnemyManager _em;
        private Castle _castle;
        private WaveSpawner _waves;
        private RunWallet _wallet;
        private ShopController _shop;
        private DraftController _draft;
        private MetaSystem _meta;
        private readonly List<DieBody> _bound = new List<DieBody>();
        private readonly Dictionary<string, int> _killsWave = new Dictionary<string, int>();
        private readonly Dictionary<string, float> _castleWave = new Dictionary<string, float>();
        private float _runStart;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
#if !DS_PLAYTEST_RECORD
#if UNITY_EDITOR
            if (!EditorEnabled) return;
#else
            return;
#endif
#endif
            if (_instance != null) return;
            var go = new GameObject("PlaytestRecorder");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<PlaytestRecorder>();
        }

        private void Awake()
        {
            try
            {
                var path = Path.Combine(Application.persistentDataPath, FileName);
                _w = new StreamWriter(path, true, new UTF8Encoding(false)) { AutoFlush = true };
                Write("session", "\"version\":\"" + Application.version + "\",\"device\":\"" + Esc(SystemInfo.deviceModel) + "\",\"screen\":\"" +
                                 Screen.width + "x" + Screen.height + "\",\"dpi\":" + F(Screen.dpi) + ",\"local\":\"" + DateTime.Now.ToString("o") + "\"");
            }
            catch (Exception ex) { Debug.LogWarning("[REC] " + ex.Message); }
            SceneManager.sceneLoaded += OnScene;
            Hook();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnScene;
            Unhook();
            if (_w != null) { _w.Dispose(); _w = null; }
        }

        private void OnApplicationPause(bool paused) { if (paused && _w != null) _w.Flush(); }

        private void OnScene(Scene s, LoadSceneMode m) => Hook();

        private void Hook()
        {
            var run = FindFirstObjectByType<RunController>();
            if (run == null || run == _run) return;
            Unhook();
            _run = run;
            _thrower = FindFirstObjectByType<DieThrower>();
            _impact = FindFirstObjectByType<DieImpactSystem>();
            _em = FindFirstObjectByType<EnemyManager>();
            _castle = FindFirstObjectByType<Castle>();
            _waves = FindFirstObjectByType<WaveSpawner>();
            _wallet = FindFirstObjectByType<RunWallet>();
            _shop = FindFirstObjectByType<ShopController>();
            _draft = FindFirstObjectByType<DraftController>();
            _meta = FindFirstObjectByType<MetaSystem>();
            _run.LevelStarted += OnLevelStarted;
            _run.LevelEnded += OnLevelEnded;
            if (_waves != null) { _waves.WaveStarted += OnWaveStarted; _waves.WaveCleared += OnWaveCleared; }
            if (_em != null) _em.Killed += OnKilled;
            if (_castle != null) _castle.Damaged += OnCastle;
            if (_shop != null) _shop.Bought += OnShop;
            if (_draft != null) _draft.Applied += OnDraft;
            if (_meta != null) _meta.Bought += OnMeta;
            BindDice();
        }

        private void Unhook()
        {
            if (_run != null) { _run.LevelStarted -= OnLevelStarted; _run.LevelEnded -= OnLevelEnded; }
            if (_waves != null) { _waves.WaveStarted -= OnWaveStarted; _waves.WaveCleared -= OnWaveCleared; }
            if (_em != null) _em.Killed -= OnKilled;
            if (_castle != null) _castle.Damaged -= OnCastle;
            if (_shop != null) _shop.Bought -= OnShop;
            if (_draft != null) _draft.Applied -= OnDraft;
            if (_meta != null) _meta.Bought -= OnMeta;
            foreach (var d in _bound) if (d != null) { d.Launched -= OnLaunched; d.Locked -= OnLocked; }
            _bound.Clear();
            _run = null;
        }

        private void BindDice()
        {
            if (_thrower == null || _thrower.Dice == null) return;
            foreach (var d in _thrower.Dice)
            {
                if (d == null || _bound.Contains(d)) continue;
                d.Launched += OnLaunched;
                d.Locked += OnLocked;
                _bound.Add(d);
            }
        }

        // ------------------------------------------------------------------ olaylar

        private void OnLevelStarted(LevelRef r, int tier)
        {
            BindDice();
            _runStart = Time.time;
            _killsWave.Clear();
            _castleWave.Clear();
            int metaLv = 0;
            if (_run.Progress != null && _run.Progress.meta != null) foreach (var m in _run.Progress.meta) if (m != null) metaLv += m.level;
            Write("run_start", "\"level\":" + _run.LevelNumber + ",\"feature\":\"" + Esc(_run.Level != null ? _run.Level.featureName : "") + "\",\"tier\":" + tier +
                               ",\"dice\":" + (_thrower != null ? _thrower.Count : 0) + ",\"meta\":" + metaLv + ",\"crystals\":" + _run.Crystals +
                               ",\"coreMax\":" + F(_castle != null ? _castle.MaxHp : 0f) + ",\"coreStart\":" + F(_castle != null ? _castle.Hp : 0f));
        }

        private void OnLevelEnded(RunResult r)
        {
            Write("run_end", "\"level\":" + r.Number + ",\"win\":" + (r.Victory ? "true" : "false") + ",\"core\":" + F(r.HpFraction) + ",\"stars\":" + r.Stars +
                             ",\"wave\":" + r.Wave + ",\"waves\":" + r.TotalWaves + ",\"sec\":" + F(r.Seconds) + ",\"kills\":" + r.Kills +
                             ",\"crystals\":" + r.Crystals.Total + ",\"goldEarned\":" + (_wallet != null ? _wallet.Earned : 0) + ",\"goldSpent\":" + (_wallet != null ? _wallet.Spent : 0) +
                             ",\"continues\":" + r.Continues);
        }

        private void OnWaveStarted(int wave)
        {
            _killsWave.Clear();
            _castleWave.Clear();
            Write("wave_start", "\"wave\":" + wave + ",\"core\":" + F(CoreFrac()) + ",\"gold\":" + (_wallet != null ? _wallet.Gold : 0));
        }

        private void OnWaveCleared(int wave)
        {
            Write("wave_clear", "\"wave\":" + wave + ",\"core\":" + F(CoreFrac()) + ",\"gold\":" + (_wallet != null ? _wallet.Gold : 0) +
                                ",\"alive\":" + (_em != null ? _em.ActiveCount : 0) + ",\"kills\":{" + Dict(_killsWave) + "},\"coreDmg\":{" + Dict(_castleWave) + "}");
        }

        private void OnKilled(Enemy e)
        {
            if (e == null || e.Config == null) return;
            string n = e.Config.name;
            _killsWave[n] = (_killsWave.TryGetValue(n, out int k) ? k : 0) + 1;
        }

        private void OnCastle(Castle c, float amount)
        {
            if (_em == null) return;
            int n = 0;
            foreach (var e in _em.Active) if (e != null && e.IsAlive && e.State == EnemyState.Sieging) n++;
            if (n == 0) { Add("other", amount); return; }
            foreach (var e in _em.Active) if (e != null && e.IsAlive && e.State == EnemyState.Sieging) Add(e.Config.name, amount / n);
        }

        private void Add(string k, float v) => _castleWave[k] = (_castleWave.TryGetValue(k, out float o) ? o : 0f) + v;

        private void OnLaunched(DieBody d)
        {
            int i = _thrower != null ? _thrower.IndexOf(d) : -1;
            var faces = i >= 0 ? _thrower.FacesAt(i) : null;
            var top = faces != null ? faces.Face(d.TopFaceIndex()) : null;
            Vector3 p = d.Body != null ? d.Body.position : Vector3.zero;
            Write("throw", "\"die\":" + i + ",\"power\":" + F(d.Power) + ",\"steady\":" + (d.IsSteady ? "true" : "false") + ",\"top\":\"" + Esc(top != null ? top.name : "") +
                           "\",\"x\":" + F(p.x) + ",\"z\":" + F(p.z) + ",\"t\":" + F(Time.time - _runStart));
        }

        private void OnLocked(DieBody d, int face)
        {
            int i = _thrower != null ? _thrower.IndexOf(d) : -1;
            var faces = i >= 0 ? _thrower.FacesAt(i) : null;
            var f = faces != null ? faces.Face(face) : null;
            Vector3 p = d.Body != null ? d.Body.position : Vector3.zero;
            Write("die_result", "\"die\":" + i + ",\"face\":\"" + Esc(f != null ? f.name : "") + "\",\"hits\":" + (_impact != null ? _impact.HitsOf(d) : 0) +
                                ",\"kills\":" + (_impact != null ? _impact.KillsOf(d) : 0) + ",\"x\":" + F(p.x) + ",\"z\":" + F(p.z) + ",\"t\":" + F(Time.time - _runStart));
        }

        private void OnShop(ShopController s, ShopItem item) =>
            Write("shop", "\"item\":\"" + item + "\",\"gold\":" + (_wallet != null ? _wallet.Gold : 0) + ",\"wave\":" + s.Wave);

        private void OnDraft(DraftController d, DraftPlacement p) =>
            Write("draft", "\"place\":\"" + p.Kind + "\",\"die\":" + p.Die + ",\"slot\":" + p.Slot + ",\"wave\":" + d.Wave +
                           ",\"face\":\"" + Esc(p.After.face != null ? p.After.face.name : "") + "\",\"lv\":" + p.After.level);

        private void OnMeta(MetaNodeConfig n, int die) =>
            Write("meta", "\"node\":\"" + Esc(n != null ? n.id : "") + "\",\"die\":" + die + ",\"crystals\":" + (_run != null ? _run.Crystals : 0));

        // ------------------------------------------------------------------ yazma

        private float CoreFrac() => _castle != null && _castle.MaxHp > 0f ? _castle.Hp / _castle.MaxHp : 0f;

        private void Write(string ev, string body)
        {
            if (_w == null) return;
            try { _w.WriteLine("{\"ev\":\"" + ev + "\",\"rt\":" + F(Time.realtimeSinceStartup) + (string.IsNullOrEmpty(body) ? "" : "," + body) + "}"); }
            catch (Exception ex) { Debug.LogWarning("[REC] " + ex.Message); }
        }

        private static string F(float v) => v.ToString("0.###", Inv);
        private static string Esc(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("\\", "/").Replace("\"", "'");

        private static string Dict<T>(Dictionary<string, T> d)
        {
            var sb = new StringBuilder();
            foreach (var kv in d)
            {
                if (sb.Length > 0) sb.Append(',');
                sb.Append('"').Append(Esc(kv.Key)).Append("\":").Append(Convert.ToSingle(kv.Value).ToString("0.#", Inv));
            }
            return sb.ToString();
        }
    }
}
#endif
