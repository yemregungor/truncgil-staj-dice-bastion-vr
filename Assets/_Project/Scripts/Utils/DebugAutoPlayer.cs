#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using DiceSiege.Combat;
using DiceSiege.Data.Faces;
using DiceSiege.Dice;
using DiceSiege.Economy;
using DiceSiege.Enemies;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Utils
{
    /// <summary>Botun becerisi (27, Adım 2).</summary>
    public enum BotSkill
    {
        /// <summary>İyi: hareket eden hedefin önüne atar, nişan ve güç kusursuz, atışlar arası 0.5 sn (üst sınır).</summary>
        Good,
        /// <summary>Orta (27'de; düzeltme turunda "İyi" insan): hedefin önüne atmaz, nişanda ±açı ve güçte ± oran dağınıklığı, atışlar arası 1 sn.</summary>
        Mid,
        /// <summary>
        /// 27 düzeltme turu, "Orta" insan (geliştiricinin L11 sonucuyla kalibre): atışlar arası daha uzun, daha çok dağınıklık, önüne
        /// atmaz, uçana yay hesabı yok (yerdeki izdüşümüne atar), menzilden ateş edene ara sıra.
        /// </summary>
        Casual,
        /// <summary>27 düzeltme turu, "Kötü" insan (yeni oyuncu): Casual'dan yavaş ve daha dağınık.</summary>
        Novice,
        /// <summary>
        /// 39: insan modeli (persona): halkayı ekranda mm hatasıyla yerleştirir, bırakırken titrer, görmediğini hedeflemez,
        /// tepki + karar (Hick–Hyman) + sürükleme süresiyle atar, mekanikleri seviyelerle öğrenir; draft / dükkan sezgiyle.
        /// </summary>
        Human
    }

    /// <summary>
    /// Yalnız editör testi (24, Adım 4): seviyeleri kendi kendine oynayan bot. Sahnede yok; test sırasında koddan eklenir.
    /// Her hazır zarı aralıkla en öndeki düşmana atar, draft'ta yüz kartını Blank'e (yoksa yükseltme / eşya / onarım), Supply
    /// Drop'ta Core %60'ın altındaysa onarım, sonra güç; hazırlığın 2. saniyesinde "Start now". Zaferde sıradaki seviyeye geçer,
    /// yenilgide (en çok maxRetries kez) tekrar dener. Sonuçlar Results'ta ve günlükte "[BOT] …". Oyun hızı speed (Time.timeScale;
    /// draft / dükkan kendi 0'ını kullanır).
    /// 27 (Adım 2): nişan kılavuzun uçuş hesabıyla (ThrowGuide.Predict): eski formülün (güç = (mesafe − 3.2) / 10.6) Home Moon'da
    /// bıraktığı ilk değme noktası her gezegende aynı yere düşürülür (düşük yerçekimi, atış hızı, rüzgâr koridorları); uçan
    /// düşmana zarın yayı gövdesinden geçecek güçle (19'daki kusur); rüzgâr kalkanlı düşmana (Gale Walker, The Gambler) zar
    /// kalkanın dışında yere değip içeri yuvarlanacak güçle (eski formülün değme noktası zaten kalkanın dışında). Menzilden
    /// ateş eden düşman (Courier) varsa atışların yarısı ona. İki beceri (BotSkill). Toplu ölçümde BotBatchRunner yeniden kurar
    /// (Rearm) ve sonuçları okur (Throws, Boss*).
    /// </summary>
    public sealed class DebugAutoPlayer : MonoBehaviour
    {
        public static readonly List<string> Results = new List<string>();

        public float speed = 4f;
        public float throwInterval = 0.5f;
        public bool advance = true;
        public int maxRetries = 1;
        public int stopAfterLevel = 8;

        [Header("27: beceri ve nişan")]
        public BotSkill skill = BotSkill.Good;
        [Tooltip("Kılavuzun uçuş hesabıyla nişan (gezegen fiziği, uçan, rüzgâr kalkanı). Kapalı: eski formül.")]
        public bool smartAim = true;
        [Tooltip("Orta: atışlar arası süre (sn, oyun zamanı).")]
        public float midThrowInterval = 1f;
        [Tooltip("Orta: nişan açısının dağınıklığı (derece, standart sapma).")]
        public float midAimNoiseDeg = 3f;
        [Tooltip("Orta: gücün dağınıklığı (oran, standart sapma).")]
        public float midPowerNoise = 0.06f;
        [Tooltip("İyi: hedefin önüne atarken varsayılan uçuş süresi (sn).")]
        public float leadTime = 0.6f;
        [Tooltip("Casual (Orta insan): atışlar arası süre, nişan (derece) ve güç (oran) dağınıklığı, menzilden ateş edene atma olasılığı. " +
                 "Kalibrasyon (27 düzeltme turu): geliştiricinin L11 kaydıyla 9 koşuda ortanca 3. dalgada kayıp (geliştirici: 3. dalga, 64 sn).")]
        public float casualThrowInterval = 2f, casualAimNoiseDeg = 9f, casualPowerNoise = 0.18f, casualRangedChance = 0.2f;
        [Tooltip("Novice (Kötü insan, yeni oyuncu): aynı ayarlar; aynı kayıtla ortanca 2. dalga.")]
        public float noviceThrowInterval = 2.5f, noviceAimNoiseDeg = 12f, novicePowerNoise = 0.24f, noviceRangedChance = 0.1f;

        [Header("39: insan modeli (Human)")]
        [Tooltip("Human becerisinin oyuncusu (BotBatchRunner kurar; boşsa z = 0).")]
        public HumanPersona persona;

        /// <summary>İnsana yakın beceriler (27 düzeltme turu): önüne atmaz, uçana yay hesabı yok, menzilden ateş edene olasılıkla.</summary>
        private bool Human => skill == BotSkill.Casual || skill == BotSkill.Novice;
        private bool Modeled => skill == BotSkill.Human;
        private float Interval => skill == BotSkill.Casual ? casualThrowInterval : skill == BotSkill.Novice ? noviceThrowInterval
            : skill == BotSkill.Mid ? midThrowInterval : throwInterval;
        private float AimNoise => skill == BotSkill.Casual ? casualAimNoiseDeg : skill == BotSkill.Novice ? noviceAimNoiseDeg
            : skill == BotSkill.Mid ? midAimNoiseDeg : 0f;
        private float PowerNoise => skill == BotSkill.Casual ? casualPowerNoise : skill == BotSkill.Novice ? novicePowerNoise
            : skill == BotSkill.Mid ? midPowerNoise : 0f;
        private float RangedChance => skill == BotSkill.Casual ? casualRangedChance : noviceRangedChance;

        private const float MaxSideAngle = 75f;      // DieThrower.maxSideAngleDeg (oyuncuyla aynı sınır)
        private const float ContactRadius = 0.6f;    // ThrowConfig.guideContactRadius
        private const float DieHalf = 0.55f;

        private RunController _run;
        private DieThrower _thrower;
        private ThrowGuide _guide;
        private EnemyManager _enemies;
        private DraftController _draft;
        private ShopController _shop;
        private WaveSpawner _waves;
        private Castle _castle;
        private MethodInfo _throw;
        private float _nextThrow, _endedAt = -1f;
        private int _throws, _retries, _flyerShots, _shieldShots;
        private bool _recorded, _altRanged = true;
        private Enemy _boss;
        private readonly Dictionary<Enemy, Vector3> _lastPos = new Dictionary<Enemy, Vector3>();
        private readonly Dictionary<Enemy, Vector3> _vel = new Dictionary<Enemy, Vector3>();
        private readonly List<Enemy> _dead = new List<Enemy>();

        // 39: insan modeli
        private const float RefPhoneWidthMm = 67f;   // Redmi Note 10 ekran genişliği (kamera genişliğe kilitli: yatay görüntü sabit)
        private const int MaxDice = 8;
        private readonly float[] _prior = new float[HumanKnowledge.Count];
        private readonly float[] _firstSeen = new float[HumanKnowledge.Count];
        private readonly float[] _heldSince = new float[MaxDice];
        private readonly DieState[] _lastDieState = new DieState[MaxDice];
        private readonly List<Enemy> _cands = new List<Enemy>();
        private readonly List<float> _scores = new List<float>();
        private int _hState;          // 0 boşta, 1 karar / sürükleme
        private float _hReleaseAt, _hNextFree;
        private Enemy _hTarget;
        private int _hDie = -1;
        private int _prepWave = -1;
        private float _prepSkipAfter = -1f;
        private Camera _cam;
        private float _aimErrSum;
        private int _aimErrN;

        /// <summary>39: halka yerleştirme hatasının ortalaması (m, zeminde).</summary>
        public float AimErrMean => _aimErrN > 0 ? _aimErrSum / _aimErrN : 0f;
        /// <summary>39: uçana yayla / yerden (bilmeden) atılan atışlar.</summary>
        public int HumanFlyerArc { get; private set; }
        public int HumanFlyerNaive { get; private set; }
        public int SteadyThrows { get; private set; }
        public int WildThrows { get; private set; }
        public int Lapses { get; private set; }
        /// <summary>39: koşu başındaki bilgi (k, mekanik başına).</summary>
        public string KnowledgeText { get; private set; } = "";

        public bool Done { get; private set; }
        /// <summary>Bu koşudaki atış sayısı.</summary>
        public int Throws => _throws;
        /// <summary>Uçan düşmana yay hesabıyla ve rüzgâr kalkanının dışına atılan atışlar (27).</summary>
        public int FlyerShots => _flyerShots;
        public int ShieldShots => _shieldShots;
        /// <summary>Koşuda görülen boss (yoksa null).</summary>
        public Enemy Boss => _boss;
        public float BossMaxHp { get; private set; }

        private void Start()
        {
            _run = FindFirstObjectByType<RunController>();
            _thrower = FindFirstObjectByType<DieThrower>();
            _guide = FindFirstObjectByType<ThrowGuide>();
            _enemies = FindFirstObjectByType<EnemyManager>();
            _draft = FindFirstObjectByType<DraftController>();
            _shop = FindFirstObjectByType<ShopController>();
            _waves = FindFirstObjectByType<WaveSpawner>();
            _castle = FindFirstObjectByType<Castle>();
            _throw = typeof(DieThrower).GetMethod("Throw", BindingFlags.NonPublic | BindingFlags.Instance);
            _run.StateChanged += OnState;
        }

        private void OnDestroy()
        {
            if (_run != null) _run.StateChanged -= OnState;
        }

        /// <summary>27: toplu ölçüm: bir sonraki koşu için sıfırlar (Done kalkar).</summary>
        public void Rearm()
        {
            Done = false;
            _retries = 0;
            _recorded = false;
            _endedAt = -1f;
            ResetRunStats();
        }

        private void ResetRunStats()
        {
            _throws = 0;
            _flyerShots = 0;
            _shieldShots = 0;
            _boss = null;
            BossMaxHp = 0f;
            _lastPos.Clear();
            _vel.Clear();
            _aimErrSum = 0f;
            _aimErrN = 0;
            HumanFlyerArc = HumanFlyerNaive = SteadyThrows = WildThrows = Lapses = 0;
        }

        private void OnState(RunState s)
        {
            if (s == RunState.Playing)
            {
                ResetRunStats();
                _recorded = false;
                _endedAt = -1f;
                if (Modeled) InitHuman();
            }
        }

        // ------------------------------------------------------------------ 39: insan modeli

        private HumanPersona P => persona ?? (persona = HumanPersona.FromZ(0f, 1));

        private void InitHuman()
        {
            var p = HumanKnowledge.PriorExposure(_run.Campaign, _run.LevelNumber);
            for (int i = 0; i < HumanKnowledge.Count; i++)
            {
                _prior[i] = p[i];
                _firstSeen[i] = -1f;
            }
            _firstSeen[(int)HumanMech.General] = Time.time;
            _firstSeen[(int)HumanMech.Crowd] = Time.time;
            if (HumanKnowledge.Has(_run.Level, _run.Planet, HumanMech.Ice)) _firstSeen[(int)HumanMech.Ice] = Time.time;
            if (HumanKnowledge.Has(_run.Level, _run.Planet, HumanMech.Vent)) _firstSeen[(int)HumanMech.Vent] = Time.time;
            _hState = 0;
            _hDie = -1;
            _hTarget = null;
            _hNextFree = Time.time + P.ReactBase;
            _prepWave = -1;
            for (int i = 0; i < MaxDice; i++)
            {
                _heldSince[i] = Time.time;
                _lastDieState[i] = DieState.Held;
            }
            var inv = CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < HumanKnowledge.Count; i++)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(((HumanMech)i).ToString()).Append('=').Append(KPrior((HumanMech)i).ToString("0.00", inv));
            }
            KnowledgeText = sb.ToString();
        }

        /// <summary>Öğrenme: k = 1 − e^(−c/τ); c = önceki seviyelerde görülme + bu koşuda görüldüyse en çok 0.5.</summary>
        private float K(HumanMech m)
        {
            int i = (int)m;
            float c = _prior[i];
            if (_firstSeen[i] >= 0f) c += 0.5f * Mathf.Clamp01((Time.time - _firstSeen[i]) / 90f);
            return 1f - Mathf.Exp(-c / Mathf.Max(0.5f, P.LearnTau));
        }

        private float KPrior(HumanMech m) => 1f - Mathf.Exp(-_prior[(int)m] / Mathf.Max(0.5f, P.LearnTau));

        private void NoteSeen(Enemy e)
        {
            for (int m = (int)HumanMech.Flyer; m <= (int)HumanMech.WindShield; m++)
                if (_firstSeen[m] < 0f && HumanKnowledge.Matches(e.Config, (HumanMech)m)) _firstSeen[m] = Time.time;
        }

        private void HumanPrep()
        {
            if (_waves.Phase != WavePhase.Countdown || _waves.CurrentWave <= 0) return;
            if (_prepWave != _waves.CurrentWave)
            {
                _prepWave = _waves.CurrentWave;
                _prepSkipAfter = Random.value < P.Impatience ? Random.Range(1f, 3f) : -1f;
            }
            if (_prepSkipAfter >= 0f && _waves.Countdown < _waves.PrepDuration - _prepSkipAfter) _waves.SkipCountdown();
        }

        private void HumanTick()
        {
            int n = Mathf.Min(_thrower.Count, MaxDice);
            for (int i = 0; i < n; i++)
            {
                var st = _thrower.Dice[i].State;
                if (st == DieState.Held && _lastDieState[i] != DieState.Held) _heldSince[i] = Time.time;
                _lastDieState[i] = st;
            }
            if (_thrower.InputLocked) { _hState = 0; return; }

            if (_hState == 1)
            {
                if (Time.time < _hReleaseAt) return;
                var die = _hDie >= 0 && _hDie < _thrower.Count ? _thrower.Dice[_hDie] : null;
                if (die == null || die.State != DieState.Held || _thrower.IsFrozen(_hDie)) { _hState = 0; return; }
                if (_hTarget == null || !_hTarget.IsAlive || !Visible(_hTarget))
                {
                    _hTarget = PickHumanTarget(out _);
                    if (_hTarget == null) { _hState = 0; return; }
                    _hReleaseAt = Time.time + 0.2f;   // yeniden nişan
                    return;
                }
                HumanThrow(_hDie, _hTarget);
                _hState = 0;
                _hNextFree = Time.time + P.ReactBase * 0.6f;   // ikinci zar: zaten sahneye bakıyor
                return;
            }

            int best = -1;
            float bestT = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (_thrower.Dice[i].State != DieState.Held || _thrower.IsFrozen(i)) continue;
                float t = _heldSince[i] + P.ReactBase;   // ele dönen zarı fark etmek
                if (t < bestT) { bestT = t; best = i; }
            }
            if (best < 0) return;
            if (Time.time < Mathf.Max(bestT, _hNextFree)) return;
            var target = PickHumanTarget(out int visible);
            if (target == null) { _hNextFree = Time.time + 0.1f; return; }
            float delay = P.HickB * Mathf.Log(visible + 1, 2f) + P.DragTime * Mathf.Exp(0.15f * Gauss());
            if (Random.value < P.LapseP) { delay += Random.Range(0.5f, 1.5f); Lapses++; }
            _hTarget = target;
            _hDie = best;
            _hReleaseAt = Time.time + delay;
            _hState = 1;
        }

        /// <summary>Görünen düşmanlardan softmax ile hedef: barikata yakınlık, kaleye saldırı, menzilli (öğrenme), boss, kalabalık (öğrenme), sıcak baca (öğrenme).</summary>
        private Enemy PickHumanTarget(out int visible)
        {
            _cands.Clear();
            _scores.Clear();
            foreach (var e in _enemies.Active)
            {
                if (e == null || !e.IsAlive || !Visible(e)) continue;
                float z = e.Position.z;
                float s = 2f * (1f - Mathf.Clamp01((z - 2.4f) / 18f));
                if (e.State == EnemyState.Sieging) s += 1.2f;
                if (e.Config.IsRanged && e.State == EnemyState.Sieging) s += 1.5f * K(HumanMech.Ranged);
                if (e.Config.boss != null && !e.Invulnerable) s += 0.8f;
                if (e.Invulnerable) s -= 2f;
                if (LavaVent.HotAt(e.Position)) s -= 1.2f * K(HumanMech.Vent);
                int nb = 0;
                foreach (var o in _enemies.Active)
                {
                    if (o == null || o == e || !o.IsAlive) continue;
                    Vector3 d = o.Position - e.Position;
                    d.y = 0f;
                    if (d.sqrMagnitude < 1.8f * 1.8f) nb++;
                }
                s += 0.3f * Mathf.Min(nb, 5) * K(HumanMech.Crowd);
                _cands.Add(e);
                _scores.Add(s);
            }
            visible = _cands.Count;
            if (visible == 0) return null;
            return _cands[SoftmaxPick(_scores, P.SelectTemp)];
        }

        private static int SoftmaxPick(List<float> scores, float temp)
        {
            float max = float.MinValue;
            foreach (float s in scores) max = Mathf.Max(max, s);
            float t = Mathf.Max(0.05f, temp), sum = 0f;
            for (int i = 0; i < scores.Count; i++) sum += Mathf.Exp((scores[i] - max) / t);
            float r = Random.value * sum;
            for (int i = 0; i < scores.Count; i++)
            {
                r -= Mathf.Exp((scores[i] - max) / t);
                if (r <= 0f) return i;
            }
            return scores.Count - 1;
        }

        /// <summary>Ekranda görünüyor mu: kameranın içinde ve elde / masadaki bir zar ekranda örtmüyor.</summary>
        private bool Visible(Enemy e)
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return true;
            Vector3 mid = e.Position + Vector3.up * (e.Config.hoverHeight + e.Config.height * 0.5f);
            Vector3 sp = _cam.WorldToScreenPoint(mid);
            if (sp.z <= 0f || sp.x < 0f || sp.x > Screen.width || sp.y < 0f || sp.y > Screen.height) return false;
            for (int i = 0; i < _thrower.Count; i++)
            {
                var d = _thrower.Dice[i];
                if (d == null || d.Body == null) continue;
                Vector3 dp = _cam.WorldToScreenPoint(d.Body.position);
                if (dp.z <= 0f || dp.z >= sp.z) continue;
                Vector3 side = _cam.WorldToScreenPoint(d.Body.position + _cam.transform.right * DieHalf);
                float r = Mathf.Abs(side.x - dp.x);
                if (((Vector2)sp - (Vector2)dp).sqrMagnitude < (0.8f * r) * (0.8f * r)) return false;
            }
            return true;
        }

        /// <summary>Zemindeki noktayı ekranda σ piksellik Gauss ile kaydırıp zemine geri izdüşürür.</summary>
        private Vector3 PerturbOnGround(Vector3 p, float sdPx)
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return p;
            Vector3 s = _cam.WorldToScreenPoint(p);
            s.x += Gauss() * sdPx;
            s.y += Gauss() * sdPx;
            var ray = _cam.ScreenPointToRay(s);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return p;
            float t = -ray.origin.y / ray.direction.y;
            if (t <= 0f) return p;
            Vector3 q = ray.origin + ray.direction * t;
            q.y = 0f;
            return q;
        }

        private int NearCount()
        {
            int n = 0;
            foreach (var e in _enemies.Active) if (e != null && e.IsAlive && e.Position.z < 8f) n++;
            return n;
        }

        /// <summary>
        /// İnsanın atışı: hedefin (algı gecikmesi + deneyimle önden pay) önüne, deneyime göre kuyruğu kullanarak halkayı koyar;
        /// halka ekranda mm hatasıyla kayar; bilen Steady / Wild seçer; bırakırken sürükleme vektörü titrer.
        /// </summary>
        private void HumanThrow(int i, Enemy target)
        {
            var die = _thrower.Dice[i];
            Vector3 from = die.Body.position;
            Vector3 flat = new Vector3(from.x, 0f, from.z);
            Vector3 vel = VelocityOf(target);
            float lead = P.LeadMax * K(HumanMech.General);
            Vector3 tp = target.Position - vel * 0.2f + vel * (leadTime * lead);
            tp.y = 0f;
            Vector3 d = tp - flat;
            float dist = d.magnitude;
            if (dist < 0.1f) return;
            Vector3 dir = d / dist;
            float pressure = 1f + Mathf.Min(1f, 0.08f * NearCount());
            float practice = 1f + 0.3f * Mathf.Exp(-_prior[(int)HumanMech.General] / 8f);
            float sdPx = P.AimSdMm * pressure * practice * (1f + 0.35f * vel.magnitude) * (Screen.width / RefPhoneWidthMm);
            float power = 0.5f;

            bool arc = target.Config.isFlying && Random.value < K(HumanMech.Flyer);
            if (arc)
            {
                Vector3 aim = PerturbOnGround(tp, sdPx);
                Vector3 d2 = aim - flat;
                if (d2.sqrMagnitude > 0.01f) dir = d2.normalized;
                if (SolveFlyer(target, from, dir, vel * lead, out power)) HumanFlyerArc++;
                else arc = false;
            }
            if (!arc)
            {
                if (target.Config.isFlying) HumanFlyerNaive++;
                float legacy = Mathf.Clamp((dist - 3.2f) / 10.6f, 0.05f, 1f);
                float expert = RefRange(from.y, legacy);
                float kTail = 0.35f + 0.65f * K(HumanMech.General);
                float want = Mathf.Lerp(dist, expert, kTail);
                if (target.Config.windShieldRadius > 0f && Random.value < K(HumanMech.WindShield)) want = Mathf.Min(want, expert);
                if (Random.value < K(HumanMech.Ice))
                {
                    float tm = SurfaceZone.TailMultiplierAt(tp, false);
                    if (tm > 1.01f) want -= (tm - 1f) * 1.5f;
                }
                want = Mathf.Max(0.5f, want);
                Vector3 c = flat + dir * want;
                Vector3 c2 = PerturbOnGround(c, sdPx);
                _aimErrSum += (c2 - c).magnitude;
                _aimErrN++;
                Vector3 dc = c2 - flat;
                dc.y = 0f;
                float want2 = Mathf.Max(0.3f, dc.magnitude);
                if (dc.sqrMagnitude > 1e-4f) dir = dc / dc.magnitude;
                power = smartAim && _guide != null ? SolveContact(from, ref dir, want2) : Mathf.Clamp((want2 - 1.2f) / 10.6f, 0.05f, 1f);
            }

            // Steady / Wild (deneyim): iyi yüz üstteyken Steady'de tut, Blank üstteyken Wild'a geç
            if (Random.value < 0.8f * K(HumanMech.General))
            {
                var faces = _thrower.FacesAt(i);
                var top = faces != null ? faces.Face(die.TopFaceIndex()) : null;
                bool good = top != null && !(top is BlankFace);
                float lim = _thrower.SteadyLimitOf(i);
                if (good && power > lim && power < lim + 0.1f) power = lim;
                else if (!good && power <= lim && power > lim - 0.12f) power = Mathf.Min(1f, lim + 0.03f);
            }

            // bırakma titremesi: sürükleme vektörü (cm) üzerinde
            var cfg = _thrower.Config;
            float span = Mathf.Max(0.01f, cfg.maxDragCm - cfg.deadZoneCm);
            float t01 = Mathf.Pow(Mathf.Clamp01(power), 1f / Mathf.Max(0.1f, cfg.powerExponent));
            float len = cfg.deadZoneCm + t01 * span;
            float jcm = P.ReleaseJitterMm / 10f;
            float lenJ = Mathf.Max(cfg.deadZoneCm + 0.02f, len + Gauss() * jcm);
            float ang = Mathf.Atan2(Gauss() * jcm, Mathf.Max(0.3f, len)) * Mathf.Rad2Deg;
            dir = Quaternion.Euler(0f, ang, 0f) * dir;
            power = Mathf.Clamp(cfg.EvaluatePower(Mathf.Clamp01((lenJ - cfg.deadZoneCm) / span)), 0.02f, 1f);
            dir = ClampSide(dir);
            if (_thrower.IsSteady(i, power)) SteadyThrows++; else WildThrows++;
            _throw.Invoke(_thrower, new object[] { i, dir, power });
            _throws++;
        }

        private void Update()
        {
            if (Done || _run == null) return;
            if (_run.State == RunState.Playing && !_run.IsPaused)
            {
                if (_draft.IsOpen) { if (Modeled) HumanPickCard(); else PickCard(); return; }
                if (_shop.IsOpen && !_shop.IsPlacing) { if (Modeled) HumanShop(); else Shop(); return; }
                if (Time.timeScale > 0f && !Mathf.Approximately(Time.timeScale, speed)) Time.timeScale = speed;
                TrackEnemies();
                if (Modeled)
                {
                    HumanPrep();
                    HumanTick();
                    return;
                }
                if (_waves.Phase == WavePhase.Countdown && _waves.CurrentWave > 0 && _waves.Countdown < _waves.PrepDuration - 2f)
                    _waves.SkipCountdown();
                if (!_thrower.InputLocked && Time.time >= _nextThrow) ThrowOne();
                return;
            }
            if (_run.State == RunState.Victory || _run.State == RunState.Defeated)
            {
                if (!_recorded) Record();
                if (_endedAt < 0f) _endedAt = Time.unscaledTime;
                if (Time.unscaledTime - _endedAt < 0.5f) return;
                var r = _run.LastResult;
                if (r.Victory)
                {
                    _retries = 0;
                    if (advance && r.Number < stopAfterLevel && _run.HasNextLevel) _run.PlayNext();
                    else Finish();
                }
                else if (_retries < maxRetries) { _retries++; _run.Retry(); }
                else Finish();
            }
        }

        private void Finish()
        {
            Done = true;
            Time.timeScale = 1f;
            Debug.Log("[BOT] done");
        }

        private void Record()
        {
            _recorded = true;
            var r = _run.LastResult;
            string boss = _boss != null ? string.Format(CultureInfo.InvariantCulture, ", boss hp {0:0}/{1:0} strikes {2}",
                _boss.IsAlive ? _boss.Hp : 0f, BossMaxHp, _boss.BossStrikes) : "";
            string line = string.Format(CultureInfo.InvariantCulture,
                "LEVEL {0}{1} {2}: {3}, {4:0}s game, core {5:0}%, stars {6}, wave {7}/{8}, kills {9}, throws {10}, fill {11:0.00}, {12}{13}",
                r.Number, r.Tier > 0 ? " T" + r.Tier : "", r.Level != null ? r.Level.featureName : "?", r.Victory ? "WIN" : "LOSS",
                r.Seconds, r.HpFraction * 100f, r.Stars, r.Wave, r.TotalWaves, r.Kills, _throws, _draft.FillFraction, skill, boss);
            Results.Add(line);
            Debug.Log("[BOT] " + line);
        }

        // ------------------------------------------------------------------ hedef ve nişan

        /// <summary>Düşmanların hızını konum farkından ölçer (oyun zamanı; yumuşatılmış). Boss'u kaydeder.</summary>
        private void TrackEnemies()
        {
            float dt = Time.deltaTime;
            foreach (var e in _enemies.Active)
            {
                if (e == null || !e.IsAlive) continue;
                if (Modeled) NoteSeen(e);
                if (e.Config.boss != null && _boss != e)
                {
                    _boss = e;
                    BossMaxHp = e.Hp;
                }
                Vector3 p = e.Position;
                if (dt > 0f && _lastPos.TryGetValue(e, out var last))
                {
                    Vector3 v = (p - last) / dt;
                    v.y = 0f;
                    if (v.sqrMagnitude > 100f) v = Vector3.zero;   // savrulma / ışınlanma
                    _vel[e] = _vel.TryGetValue(e, out var old) ? Vector3.Lerp(old, v, 0.25f) : v;
                }
                _lastPos[e] = p;
            }
            if (_lastPos.Count > 120)
            {
                _dead.Clear();
                foreach (var kv in _lastPos) if (kv.Key == null || !kv.Key.IsAlive) _dead.Add(kv.Key);
                foreach (var e in _dead) { _lastPos.Remove(e); _vel.Remove(e); }
            }
        }

        private Vector3 VelocityOf(Enemy e)
        {
            if (e == null || e.State != EnemyState.Walking) return Vector3.zero;
            return _vel.TryGetValue(e, out var v) ? v : Vector3.zero;
        }

        private void ThrowOne()
        {
            Enemy target = null, boss = null, ranged = null;
            float bestZ = float.MaxValue, rangedZ = float.MaxValue;
            bool sieging = false;
            foreach (var e in _enemies.Active)
            {
                if (e == null || !e.IsAlive) continue;
                if (e.Config.boss != null) boss = e;
                else if (e.State == EnemyState.Sieging) sieging = true;
                if (e.Position.z < bestZ) { bestZ = e.Position.z; target = e; }
                if (e.Config.IsRanged && e.State == EnemyState.Sieging && e.Position.z < rangedZ) { rangedZ = e.Position.z; ranged = e; }
            }
            if (target == null) return;
            // 26: boss önceliği: boss menzildeyse ve hasar alabiliyorsa, barikata yakın (z < 6) ya da kuşatan bir düşman yokken
            // boss'a atar. Düzeltme (26, Adım 8): kuşatan düşman şartı yoktu: menzilden ateş eden Flying Courier z 8.4'te
            // durduğu için "yakın" sayılmıyordu, bot boss'a atarken Courier Core'u eritiyordu (L24: 8 sn'de %100 → 0)
            if (boss != null && boss != target && !boss.Invulnerable && boss.Position.z < 17f && bestZ > 6f && !sieging) target = boss;
            // 27: menzilden ateş eden düşman (Courier) varsa atışların yarısı ona: en öndekine kilitlenen bot Courier'i ancak
            // yerdekiler bitince vuruyordu (oyuncu tehdide atar)
            if (ranged != null && ranged != target)
            {
                if (Human) { if (Random.value < RangedChance) target = ranged; }   // 27 düzeltme turu: insan ara sıra fark eder
                else
                {
                    if (_altRanged) target = ranged;
                    _altRanged = !_altRanged;
                }
            }
            for (int i = 0; i < _thrower.Count; i++)
            {
                var die = _thrower.Dice[i];
                if (die.State != DieState.Held || _thrower.IsFrozen(i)) continue;   // 26
                Vector3 from = die.Body.position;
                if (!Aim(target, from, out Vector3 dir, out float power)) continue;
                if (skill != BotSkill.Good)
                {
                    dir = Quaternion.Euler(0f, Gauss() * AimNoise, 0f) * dir;
                    power = Mathf.Clamp(power * (1f + Gauss() * PowerNoise), 0.02f, 1f);
                }
                dir = ClampSide(dir);
                _throw.Invoke(_thrower, new object[] { i, dir, power });
                _throws++;
                _nextThrow = Time.time + Interval;
                return;
            }
        }

        /// <summary>Hedefe yön ve güç. False: atılacak bir şey yok (çok yakın).</summary>
        private bool Aim(Enemy t, Vector3 from, out Vector3 dir, out float power)
        {
            Vector3 vel = skill == BotSkill.Good ? VelocityOf(t) : Vector3.zero;
            Vector3 tp = t.Position + vel * leadTime;
            Vector3 d = tp - from;
            d.y = 0f;
            float dist = d.magnitude;
            dir = Vector3.forward;
            power = 0.05f;
            if (dist < 0.1f) return false;
            dir = d / dist;
            float legacy = Mathf.Clamp((dist - 3.2f) / 10.6f, 0.05f, 1f);
            if (!smartAim || _guide == null) { power = legacy; return true; }

            // uçan: zarın yayı gövdeden geçsin
            if (t.Config.isFlying && !Human && SolveFlyer(t, from, dir, vel, out float pf))   // 27: insan yayı hesaplamaz
            {
                power = pf;
                _flyerShots++;
                return true;
            }
            // yerdeki hedef: eski formülün Home Moon'daki değme noktası (hedefin ~2.5–3 m önü, zar içeri yuvarlanır); rüzgâr
            // kalkanlı düşmana da aynısı: zar kalkanın dışında yere değer. Deneme (Adım 2): kalkanın hemen dışına (yarıçap + 0.7 m)
            // atmak L34'te 2 koşuda 16 çarpma verdi, eski değme noktası 38: Wild zar sekip yeniden havalanıyor
            if (t.Config.windShieldRadius > 0f) _shieldShots++;
            power = SolveContact(from, ref dir, RefRange(from.y, legacy));
            return true;
        }

        /// <summary>Home Moon'da (taban yerçekimi, atış hızı ×1) bu güçteki atışın ilk değme mesafesi (yatay, düz zemin).</summary>
        private float RefRange(float y0, float power)
        {
            var cfg = _thrower.Config;
            float speedNow = cfg.SpeedFor(power);
            float rad = cfg.launchAngleDeg * Mathf.Deg2Rad;
            float vx = Mathf.Cos(rad) * speedNow, vy = Mathf.Sin(rad) * speedNow;
            float g = -PlanetPhysics.BaseGravity.y;
            float h = Mathf.Max(0f, y0 - ContactRadius);
            float tFlight = (vy + Mathf.Sqrt(vy * vy + 2f * g * h)) / g;
            return vx * tFlight;
        }

        /// <summary>
        /// Kılavuzun uçuş hesabıyla (gezegen yerçekimi, atış hızı, rüzgâr) ilk değme noktası atış çizgisinde want mesafesine
        /// düşen güç (ikiye bölme). Rüzgârın yana kaydırması için yön bir kez düzeltilir.
        /// </summary>
        private float SolveContact(Vector3 from, ref Vector3 dir, float want)
        {
            float p = 0.5f;
            for (int pass = 0; pass < 2; pass++)
            {
                float lo = 0.02f, hi = 1f;
                for (int k = 0; k < 12; k++)
                {
                    p = 0.5f * (lo + hi);
                    float got = ContactAlong(from, dir, p, out _);
                    if (got < want) lo = p; else hi = p;
                }
                p = 0.5f * (lo + hi);
                if (WindLane.LaneCount == 0) break;   // yalnız koridorlar (kalkanların itişi düşmanın yanında, düzeltmeyi şaşırtır)
                ContactAlong(from, dir, p, out float side);
                if (Mathf.Abs(side) < 0.25f) break;
                float ang = Mathf.Atan2(side, Mathf.Max(1f, want)) * Mathf.Rad2Deg;
                dir = Quaternion.Euler(0f, -ang, 0f) * dir;   // yana kayan değmeyi geri çek
            }
            return p;
        }

        /// <summary>İlk değme noktasının atış çizgisindeki mesafesi; side: çizginin sağına (+) kayma.</summary>
        private float ContactAlong(Vector3 from, Vector3 dir, float power, out float side)
        {
            _guide.Predict(from, _thrower.LaunchVelocity(dir, power), out Vector3 c, out _);
            Vector3 rel = c - new Vector3(from.x, 0f, from.z);
            Vector3 right = new Vector3(dir.z, 0f, -dir.x);
            side = Vector3.Dot(rel, right);
            return Vector3.Dot(rel, dir);
        }

        /// <summary>
        /// Uçan düşman: güçleri tarar, zarın yayının (yerçekimi + rüzgâr, kılavuzla aynı) gövdenin ortasına en çok yaklaştığı
        /// gücü seçer. Yay gövdeye değecek kadar yaklaşmıyorsa false (yerdeki hesap kullanılır).
        /// </summary>
        private bool SolveFlyer(Enemy t, Vector3 from, Vector3 dir, Vector3 vel, out float power)
        {
            power = 0f;
            float centerY = t.Config.hoverHeight + t.Config.height * 0.5f;
            float reach = t.Config.radius + DieHalf + 0.25f;
            float best = float.MaxValue;
            Vector3 g = Physics.gravity;
            bool windy = WindLane.Count > 0;
            for (float p = 0.1f; p <= 1.0001f; p += 0.025f)
            {
                Vector3 pos = from, v = _thrower.LaunchVelocity(dir, p);
                float closest = float.MaxValue;
                for (float time = 0f; time < 2.5f; time += 0.01f)
                {
                    Vector3 a = windy ? g + WindLane.AccelAt(pos, pos.y < ContactRadius + 0.25f) : g;
                    pos += v * 0.01f + 0.5f * a * 0.0001f;
                    v += a * 0.01f;
                    if (pos.y < ContactRadius) break;   // yere değdi
                    Vector3 tc = t.Position + vel * time;
                    tc.y = centerY;
                    float dd = (pos - tc).magnitude;
                    if (dd < closest) closest = dd;
                    if (pos.z > tc.z + 2f) break;       // geçti
                }
                if (closest < best) { best = closest; power = p; }
            }
            return best <= reach;
        }

        private static Vector3 ClampSide(Vector3 dir)
        {
            float ang = Vector3.SignedAngle(Vector3.forward, dir, Vector3.up);
            ang = Mathf.Clamp(ang, -MaxSideAngle, MaxSideAngle);
            return Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
        }

        private static float Gauss()
        {
            float u1 = 1f - Random.value, u2 = Random.value;
            return Mathf.Sqrt(-2f * Mathf.Log(Mathf.Max(1e-6f, u1))) * Mathf.Cos(2f * Mathf.PI * u2);
        }

        // ------------------------------------------------------------------ draft ve dükkan

        private void PickCard()
        {
            if (_draft.IsSingle) { if (!PlaceFace()) _draft.Skip(); return; }
            if (PlaceFace()) return;
            foreach (var kind in new[] { CardKind.Upgrade, CardKind.Item, CardKind.Repair })
                for (int c = 0; c < _draft.Offer.Count; c++)
                {
                    if (_draft.Offer[c].Kind != kind) continue;
                    for (int d = 0; d < _thrower.Count; d++)
                        for (int s = 0; s < 6; s++)
                            if (_draft.Evaluate(c, d, s).IsValid && _draft.SetPending(c, d, s) && _draft.Confirm()) return;
                }
            if (_draft.CanSkip) _draft.Skip();
        }

        private bool PlaceFace()
        {
            for (int c = 0; c < _draft.Offer.Count; c++)
            {
                if (_draft.Offer[c].Kind != CardKind.Face) continue;
                for (int d = 0; d < _thrower.Count; d++)
                {
                    var f = _thrower.FacesAt(d);
                    if (_draft.IsStarter && d != _draft.StarterDie) continue;
                    for (int s = 0; s < 6; s++)
                    {
                        var fc = f.Face(s);
                        if ((fc == null || fc is BlankFace) && _draft.SetPending(c, d, s) && _draft.Confirm()) return true;
                    }
                }
            }
            return false;
        }

        private void Shop()
        {
            if (_castle.Hp < _castle.MaxHp * 0.6f && _shop.Buy(ShopItem.Repair)) return;
            if (_shop.Buy(ShopItem.Power)) return;
            _shop.Continue();
        }

        // ------------------------------------------------------------------ 39: insanın draft ve dükkan seçimleri

        /// <summary>Oyuncunun yüz zevki: yüz başına sabit, tohumlu (−0.3…+0.3).</summary>
        private float Appeal(FaceConfig f)
        {
            if (f == null) return 0f;
            int h = (f.id ?? f.name).GetHashCode() ^ (P.Seed * 7919);
            return ((h & 0x7fff) / 32767f - 0.5f) * 0.6f;
        }

        private void HumanPickCard()
        {
            var offer = _draft.Offer;
            if (_draft.IsSingle || _draft.IsStarter)
            {
                // yalnız yüz kartı(ları): zevke göre sırala, en iyi yere koy
                _scores.Clear();
                for (int c = 0; c < offer.Count; c++) _scores.Add(offer[c].Kind == CardKind.Face ? 1f + Appeal(offer[c].Face) : -10f);
                for (int tries = 0; tries < offer.Count; tries++)
                {
                    int pick = SoftmaxPick(_scores, P.SelectTemp * 0.5f);
                    if (_scores[pick] > -5f && PlaceHuman(pick)) return;
                    _scores[pick] = -10f;
                }
                if (_draft.CanSkip) _draft.Skip();
                return;
            }
            bool blank = _draft.BlankCount() > 0;
            bool anyFace = false;
            for (int d = 0; d < _thrower.Count && !anyFace; d++)
            {
                var f = _thrower.FacesAt(d);
                for (int s = 0; s < 6; s++) if (f != null && f.Face(s) != null && !(f.Face(s) is BlankFace)) { anyFace = true; break; }
            }
            float missing = 1f - _castle.Hp / Mathf.Max(1f, _castle.MaxHp);
            _scores.Clear();
            for (int c = 0; c < offer.Count; c++)
            {
                var card = offer[c];
                float v;
                switch (card.Kind)
                {
                    case CardKind.Face: v = (blank ? 1f : 0.5f) + Appeal(card.Face); break;
                    case CardKind.Upgrade: v = anyFace ? 0.8f : -10f; break;
                    case CardKind.Item: v = 0.6f; break;
                    default: v = 2f * missing; break;
                }
                _scores.Add(v);
            }
            for (int tries = 0; tries < offer.Count; tries++)
            {
                int pick = SoftmaxPick(_scores, P.SelectTemp * 0.5f);
                if (_scores[pick] > -5f && PlaceHuman(pick)) return;
                _scores[pick] = -10f;
            }
            if (_draft.CanSkip) _draft.Skip();
        }

        /// <summary>Kartı insanın seçeceği yere koyar: yüz → aynı yüz (birleştir) ya da Blank, yoksa en zayıf yüz; yükseltme → en sevdiği / en yüksek yüz; eşya → boş yuva.</summary>
        private bool PlaceHuman(int c)
        {
            var card = _draft.Offer[c];
            int bestD = -1, bestS = -1;
            float best = float.MinValue;
            for (int d = 0; d < _thrower.Count; d++)
            {
                if (_draft.IsStarter && d != _draft.StarterDie) continue;
                var faces = _thrower.FacesAt(d);
                int slots = card.Kind == CardKind.Item ? 2 : card.Kind == CardKind.Repair ? 1 : 6;
                for (int s = 0; s < slots; s++)
                {
                    var p = _draft.Evaluate(c, card.Kind == CardKind.Repair ? -1 : d, card.Kind == CardKind.Repair ? -1 : s);
                    if (!p.IsValid) continue;
                    float v = 0f;
                    var cur = faces != null && s < 6 ? faces.Face(s) : null;
                    switch (p.Kind)
                    {
                        case PlaceKind.Merge: v = 1.2f; break;
                        case PlaceKind.Replace: v = cur == null || cur is BlankFace ? 1f : 0.2f - Appeal(cur); break;
                        case PlaceKind.Upgrade: v = 0.5f + Appeal(cur) + 0.1f * p.Before.level; break;
                        case PlaceKind.Equip: v = 1f; break;
                        case PlaceKind.EquipReplace: v = 0.1f; break;
                        default: v = 0.5f; break;
                    }
                    v += Random.value * 0.05f;
                    if (v > best) { best = v; bestD = card.Kind == CardKind.Repair ? -1 : d; bestS = card.Kind == CardKind.Repair ? -1 : s; }
                }
                if (card.Kind == CardKind.Repair) break;
            }
            if (best == float.MinValue) return false;
            return _draft.SetPending(c, bestD, bestS) && _draft.Confirm();
        }

        private void HumanShop()
        {
            if (_castle.Hp < _castle.MaxHp * P.RepairBelow && _shop.Buy(ShopItem.Repair)) return;
            if (_draft.BlankCount() > 0 && Random.value < 0.5f && _shop.Buy(ShopItem.FaceCard)) return;
            if (_shop.Buy(ShopItem.Power)) return;
            _shop.Continue();
        }
    }
}
#endif
