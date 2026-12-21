#if UNITY_EDITOR
using System.Collections.Generic;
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
    /// <summary>41: denge botunun oyuncu seviyesi (Yeni oyuncu / Geliştirici / Usta).</summary>
    public enum BalanceTier { Novice, Dev, Expert }

    /// <summary>
    /// 41: botun becerisi (sıfırdan; 39'un insan modelinin sadeleşmiş hâli). Değerler kalibrasyonla ayarlanır (Geliştirici botu
    /// geliştiricinin telefondaki sonucunu tutturmalı: L1–16 takılmadan). Skill çarpanı k: 1 normal, &lt; 1 daha iyi (hata küçülür).
    /// </summary>
    [System.Serializable]
    public sealed class BalanceSkill
    {
        public BalanceTier Tier;
        /// <summary>Halkanın zemindeki yerleştirme hatası (m, σ) 8 m'de; mesafeyle ve hedefin hızıyla büyür.</summary>
        public float AimSdM;
        /// <summary>Hareket eden hedefin önüne atma payı (0: konumuna, 1: tam önüne).</summary>
        public float Lead;
        /// <summary>Zar ele dönünce fark etme süresi (sn).</summary>
        public float React;
        /// <summary>Karar + sürükleme süresi (sn, ortalama).</summary>
        public float Decide;
        /// <summary>Dikkat kayması olasılığı (atış başına; +0.5–1.5 sn).</summary>
        public float Lapse;
        /// <summary>Uçana yayla atma olasılığı (bilgi).</summary>
        public float FlyerArc;
        /// <summary>Zarın değme noktasını hedefin önüne koyma (kılavuzun kuyruğunu kullanma) payı: 0 halkayı hedefe koyar, 1 uzman.</summary>
        public float TailUse;
        /// <summary>Steady / Wild seçimini doğru kullanma olasılığı; rüzgâr kalkanı ve buz bilgisi de buna bağlı.</summary>
        public float Knowhow;
        /// <summary>Hedef seçiminde softmax sıcaklığı (küçük: hep en iyisi).</summary>
        public float TargetTemp;
        /// <summary>Kalabalığa ve kaleye saldırana öncelik.</summary>
        public float CrowdWeight, ThreatWeight;
        /// <summary>Dükkanda onarım eşiği (Core oranı).</summary>
        public float RepairBelow;
        /// <summary>Draft / Market seçimlerinde rastgelelik (0: hep en iyi kural).</summary>
        public float ChoiceNoise;
        /// <summary>Hazırlıkta "Start now"a basma olasılığı.</summary>
        public float PrepSkip;

        public static BalanceSkill For(BalanceTier t, float k = 1f)
        {
            BalanceSkill s;
            switch (t)
            {
                case BalanceTier.Novice:
                    s = new BalanceSkill { AimSdM = 0.85f, Lead = 0.15f, React = 0.7f, Decide = 0.75f, Lapse = 0.08f, FlyerArc = 0.25f, TailUse = 0.35f,
                        Knowhow = 0.25f, TargetTemp = 0.8f, CrowdWeight = 0.1f, ThreatWeight = 0.5f, RepairBelow = 0.35f, ChoiceNoise = 1f, PrepSkip = 0.2f };
                    break;
                case BalanceTier.Expert:
                    s = new BalanceSkill { AimSdM = 0.25f, Lead = 0.8f, React = 0.22f, Decide = 0.25f, Lapse = 0.01f, FlyerArc = 1f, TailUse = 1f,
                        Knowhow = 0.95f, TargetTemp = 0.2f, CrowdWeight = 0.6f, ThreatWeight = 1.1f, RepairBelow = 0.6f, ChoiceNoise = 0.1f, PrepSkip = 0.1f };
                    break;
                default:
                    s = new BalanceSkill { AimSdM = 0.45f, Lead = 0.6f, React = 0.35f, Decide = 0.4f, Lapse = 0.03f, FlyerArc = 0.85f, TailUse = 0.85f,
                        Knowhow = 0.75f, TargetTemp = 0.3f, CrowdWeight = 0.4f, ThreatWeight = 1f, RepairBelow = 0.55f, ChoiceNoise = 0.35f, PrepSkip = 0.15f };
                    break;
            }
            s.Tier = t;
            k = Mathf.Max(0.05f, k);
            s.AimSdM *= k;
            s.React *= Mathf.Sqrt(k);
            s.Decide *= Mathf.Sqrt(k);
            s.Lapse *= k;
            return s;
        }

        public string Describe() => string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0} aim {1:0.00} m, lead {2:0.00}, react {3:0.00}, decide {4:0.00}, lapse {5:0.00}, flyer {6:0.00}, tail {7:0.00}, knowhow {8:0.00}",
            Tier, AimSdM, Lead, React, Decide, Lapse, FlyerArc, TailUse, Knowhow);
    }

    /// <summary>
    /// 41 (yalnız editör): denge turunun botu, sıfırdan. Bir koşuyu oynar: zar dönünce fark eder, hedef seçer (yakınlık, kaleye
    /// saldıran, menzilli, kalabalık, boss), halkayı hedefin önüne (beceri kadar) zeminde Gauss hatasıyla koyar, gücü kılavuzun uçuş
    /// hesabıyla bulur (ThrowGuide.Predict), uçana yayla (bilgi kadar), Steady / Wild'ı yüze göre seçer; draft'ta yüz / birleştirme /
    /// yükseltme / eşya / onarım, dükkanda onarım / yüz kartı / güç, hazırlıkta "Start now". Koşu arası (Market, sandık, tekrar)
    /// BalanceCampaign'de. Atış DieThrower'ın kendi Throw yoluyla (oyuncuyla aynı kod).
    /// <para>75 (2.0, Aşama 3.1; geliştirici: "botların oynayışını ayarlamak için de araştırma yap duruma göre botları yeniden yaz"):
    /// 2.0'ın oynanışı eklendi. <b>Overdrive:</b> çubuk doluyken sıradaki zar yörünge saldırısı; bilen oyuncu (Knowhow) onu en
    /// kalabalık kümeye atar, küme küçükse kısa bekler (en çok <see cref="OdWaitMax"/> sn). <b>Alan yüzü:</b> üstte alan hasarlı
    /// yüz (Plasma, Chain Lightning, Cryo Nova, Shockwave, Fusion Bomb, Eruption, Vortex) varken Steady'de kalabalığa ağırlık
    /// (bilgi kadar). Ölçüm: OdAimed, OdWaits.</para>
    /// </summary>
    public sealed class BalanceBot : MonoBehaviour
    {
        public BalanceSkill skill = BalanceSkill.For(BalanceTier.Dev);
        public float speed = 6f;

        private const float MaxSideAngle = 75f;
        private const float ContactRadius = 0.6f;
        private const float DieHalf = 0.55f;
        private const float LeadTime = 0.6f;
        private const int MaxDice = 8;

        private RunController _run;
        private DieThrower _thrower;
        private ThrowGuide _guide;
        private EnemyManager _enemies;
        private DraftController _draft;
        private ShopController _shop;
        private WaveSpawner _waves;
        private Castle _castle;
        private MethodInfo _throw;
        private Camera _cam;

        private readonly Dictionary<Enemy, Vector3> _lastPos = new Dictionary<Enemy, Vector3>();
        private readonly Dictionary<Enemy, Vector3> _vel = new Dictionary<Enemy, Vector3>();
        private readonly List<Enemy> _dead = new List<Enemy>();
        private readonly List<Enemy> _cands = new List<Enemy>();
        private readonly List<float> _scores = new List<float>();
        private readonly float[] _heldSince = new float[MaxDice];
        private readonly DieState[] _lastState = new DieState[MaxDice];
        private int _pendingDie = -1;
        private Enemy _pendingTarget;
        private bool _pendingSteady;
        private float _releaseAt, _nextFree;
        private int _prepWave = -1;
        private float _prepSkipAfter = -1f;

        // ölçüm
        public int Throws { get; private set; }
        public int FlyerArcs { get; private set; }
        public int SteadyThrows { get; private set; }
        public float AimErrSum { get; private set; }
        public int DraftFace, DraftMerge, DraftUpgrade, DraftItem, DraftRepair, DraftSkip;
        public int ShopRepair, ShopFace, ShopPower;
        /// <summary>75: kümeye nişanlanan Overdrive atışı ve küme beklemesi.</summary>
        public int OdAimed, OdWaits;

        // 75: Overdrive
        private const float OdRadius = 3f;          // yörünge saldırısının yüzleri zarın çevresine iner (~3 m)
        private const float OdWaitMax = 3f;         // küme beklemesinin en uzunu (sn)
        private float _odReadySince = -1f;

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
            _cam = Camera.main;
        }

        /// <summary>Yeni koşu: sayaçlar sıfırlanır.</summary>
        public void ResetRun()
        {
            Throws = FlyerArcs = SteadyThrows = 0;
            AimErrSum = 0f;
            DraftFace = DraftMerge = DraftUpgrade = DraftItem = DraftRepair = DraftSkip = 0;
            ShopRepair = ShopFace = ShopPower = 0;
            OdAimed = OdWaits = 0;
            _odReadySince = -1f;
            _lastPos.Clear();
            _vel.Clear();
            _pendingDie = -1;
            _pendingTarget = null;
            _nextFree = Time.time + skill.React;
            _prepWave = -1;
            for (int i = 0; i < MaxDice; i++) { _heldSince[i] = Time.time; _lastState[i] = DieState.Held; }
        }

        private void Update()
        {
            if (_run == null || _run.State != RunState.Playing || _run.IsPaused) return;
            if (_draft.IsOpen) { PickCard(); return; }
            if (_shop.IsOpen && !_shop.IsPlacing) { ShopTurn(); return; }
            if (Time.timeScale > 0f && !Mathf.Approximately(Time.timeScale, speed)) Time.timeScale = speed;
            Track();
            Prep();
            Tick();
        }

        // ------------------------------------------------------------------ hazırlık

        private void Prep()
        {
            if (_waves.Phase != WavePhase.Countdown || _waves.CurrentWave <= 0) return;
            if (_prepWave != _waves.CurrentWave)
            {
                _prepWave = _waves.CurrentWave;
                _prepSkipAfter = Random.value < skill.PrepSkip ? Random.Range(0.8f, 2.5f) : -1f;
            }
            if (_prepSkipAfter >= 0f && _waves.Countdown < _waves.PrepDuration - _prepSkipAfter) _waves.SkipCountdown();
        }

        // ------------------------------------------------------------------ atış

        private void Tick()
        {
            int n = Mathf.Min(_thrower.Count, MaxDice);
            for (int i = 0; i < n; i++)
            {
                var st = _thrower.Dice[i].State;
                if (st == DieState.Held && _lastState[i] != DieState.Held) _heldSince[i] = Time.time;
                _lastState[i] = st;
            }
            if (_thrower.InputLocked) { _pendingDie = -1; return; }

            if (_pendingDie >= 0)
            {
                if (Time.time < _releaseAt) return;
                int d = _pendingDie;
                _pendingDie = -1;
                if (d >= _thrower.Count || _thrower.Dice[d].State != DieState.Held || _thrower.IsFrozen(d)) return;
                if (_pendingTarget == null || !_pendingTarget.IsAlive)
                {
                    _pendingTarget = PickTarget(out _, _pendingSteady ? SteadyReach(d) : float.MaxValue, d);
                    if (_pendingTarget == null && _pendingSteady) { _pendingSteady = false; _pendingTarget = PickTarget(out _); }
                }
                if (_pendingTarget == null) return;
                ThrowAt(d, _pendingTarget, _pendingSteady);
                _nextFree = Time.time + skill.React * 0.5f;
                return;
            }

            int best = -1;
            float bestT = float.MaxValue;
            bool bestGood = false;
            for (int i = 0; i < n; i++)
            {
                if (_thrower.Dice[i].State != DieState.Held || _thrower.IsFrozen(i)) continue;
                float t = _heldSince[i] + skill.React;
                bool good = TopIsGood(i);
                // bilen oyuncu: hazır zarlardan üstünde iyi yüz olanı önce atar
                if (best < 0 || (good && !bestGood && Random.value < skill.Knowhow) || (good == bestGood && t < bestT)) { bestT = Mathf.Min(bestT, t); best = i; bestGood = good; }
            }
            if (best < 0 || Time.time < Mathf.Max(bestT, _nextFree)) return;

            // 75: Overdrive hazır: sıradaki zar yörünge saldırısı. Bilen oyuncu en kalabalık kümeye atar; küme küçükse kısa bekler.
            var od = OverdriveSystem.Main;
            bool odReady = od != null && od.Ready && !od.Armed;
            if (!odReady) _odReadySince = -1f;
            else
            {
                if (_odReadySince < 0f) _odReadySince = Time.time;
                if (Random.value < skill.Knowhow)
                {
                    var ct = PickCluster(out int cnt, OdRadius);
                    if (ct != null)
                    {
                        if (cnt < 3 && Time.time - _odReadySince < OdWaitMax * skill.Knowhow && !UnderSiege())
                        {
                            OdWaits++;
                            _nextFree = Time.time + 0.25f;
                            return;
                        }
                        OdAimed++;
                        Schedule(best, ct, false, VisibleCount());
                        return;
                    }
                }
            }

            // bilen oyuncu: üstte iyi yüz varken Steady'nin erişebileceği bir hedefe atar (yüz korunur); erişilebilen yoksa kısa bekler
            bool steady = bestGood && Random.value < skill.Knowhow;
            Enemy target = null;
            int visible = 0;
            float crowdMul = steady && IsAreaFace(TopFace(best)) ? 1f + 2f * skill.Knowhow : 1f;   // 75: alan yüzü → kalabalık
            if (steady)
            {
                target = PickTarget(out visible, SteadyReach(best), best, crowdMul);
                if (target == null)
                {
                    if (Time.time - bestT < 1.2f * skill.Knowhow && AnyAlive()) { _nextFree = Time.time + 0.15f; return; }
                    steady = false;
                }
            }
            if (target == null) target = PickTarget(out visible);
            if (target == null) { _nextFree = Time.time + 0.1f; return; }
            Schedule(best, target, steady, visible);
        }

        /// <summary>Karar + sürükleme süresinden sonra atış (Hick–Hyman: görünen düşman sayısıyla; dikkat kayması).</summary>
        private void Schedule(int die, Enemy target, bool steady, int visible)
        {
            _pendingSteady = steady;
            float delay = skill.Decide * Mathf.Exp(0.2f * Gauss()) * (1f + 0.08f * Mathf.Log(visible + 1, 2f));
            if (Random.value < skill.Lapse) delay += Random.Range(0.5f, 1.5f);
            _pendingDie = die;
            _pendingTarget = target;
            _releaseAt = Time.time + delay;
        }

        private FaceConfig TopFace(int i)
        {
            var faces = _thrower.FacesAt(i);
            return faces != null ? faces.Face(_thrower.Dice[i].TopFaceIndex()) : null;
        }

        /// <summary>75: alan hasarlı yüz (kalabalığa atılınca değeri büyür).</summary>
        private static bool IsAreaFace(FaceConfig f) =>
            f is FireballFace || f is ChainLightningFace || f is FrostNovaFace || f is ShockwaveFace || f is BombFuseFace || f is EruptionFace || f is VortexFace;

        private bool UnderSiege()
        {
            foreach (var e in _enemies.Active) if (e != null && e.IsAlive && e.State == EnemyState.Sieging) return true;
            return false;
        }

        private int VisibleCount()
        {
            int n = 0;
            foreach (var e in _enemies.Active) if (e != null && e.IsAlive && OnScreen(e)) n++;
            return n;
        }

        /// <summary>75: en kalabalık küme: görünen her düşman için r içindeki düşman sayısı (kendisi dahil), eşitlikte barikata
        /// yakın olan; beceri kadar rastgele (softmax). cnt: seçilen kümenin büyüklüğü.</summary>
        private Enemy PickCluster(out int cnt, float r)
        {
            _cands.Clear();
            _scores.Clear();
            var counts = new List<int>(16);
            foreach (var e in _enemies.Active)
            {
                if (e == null || !e.IsAlive || e.Invulnerable || !OnScreen(e)) continue;
                int n = 0;
                foreach (var o in _enemies.Active)
                {
                    if (o == null || !o.IsAlive) continue;
                    Vector3 d = o.Position - e.Position;
                    d.y = 0f;
                    if (d.sqrMagnitude <= r * r) n++;
                }
                float s = n + 0.5f * (1f - Mathf.Clamp01((e.Position.z - 2.4f) / 18f));
                if (e.State == EnemyState.Sieging) s += 0.5f * skill.ThreatWeight;
                _cands.Add(e);
                _scores.Add(s);
                counts.Add(n);
            }
            cnt = 0;
            if (_cands.Count == 0) return null;
            int k = Softmax(_scores, skill.TargetTemp);
            cnt = counts[k];
            return _cands[k];
        }

        private bool TopIsGood(int i)
        {
            var faces = _thrower.FacesAt(i);
            var top = faces != null ? faces.Face(_thrower.Dice[i].TopFaceIndex()) : null;
            return top != null && !(top is BlankFace);
        }

        private bool AnyAlive()
        {
            foreach (var e in _enemies.Active) if (e != null && e.IsAlive) return true;
            return false;
        }

        /// <summary>Steady'nin (üst yüz korunur) bu zardan en uzak değme + kayma mesafesi (m, yatay).</summary>
        private float SteadyReach(int i)
        {
            if (_guide == null || i < 0 || i >= _thrower.Count) return 0f;
            Vector3 from = _thrower.Dice[i].Body.position;
            return ContactAlong(from, Vector3.forward, _thrower.SteadyLimitOf(i), out _) + SteadySlide;
        }

        private const float SteadySlide = 0.8f;

        private Enemy PickTarget(out int visible, float reach = float.MaxValue, int die = -1, float crowdMul = 1f)
        {
            _cands.Clear();
            _scores.Clear();
            Vector3 from = die >= 0 && die < _thrower.Count ? _thrower.Dice[die].Body.position : Vector3.zero;
            from.y = 0f;
            foreach (var e in _enemies.Active)
            {
                if (e == null || !e.IsAlive || !OnScreen(e)) continue;
                if (reach < float.MaxValue)
                {
                    Vector3 q = e.Position; q.y = 0f;
                    if ((q - from).magnitude > reach) continue;
                }
                float z = e.Position.z;
                float s = 2f * (1f - Mathf.Clamp01((z - 2.4f) / 18f));
                if (e.State == EnemyState.Sieging) s += 1.2f * skill.ThreatWeight;
                if (e.Config.IsRanged && e.State == EnemyState.Sieging) s += 1.5f * skill.ThreatWeight * (0.5f + skill.Knowhow);   // menzilden ateş eden: bilen önce onu vurur
                if (e.Config.boss != null && !e.Invulnerable) s += 0.8f;
                if (e.Invulnerable) s -= 2f;
                if (LavaVent.HotAt(e.Position)) s -= 1.2f * skill.Knowhow;
                int nb = 0;
                foreach (var o in _enemies.Active)
                {
                    if (o == null || o == e || !o.IsAlive) continue;
                    Vector3 d = o.Position - e.Position;
                    d.y = 0f;
                    if (d.sqrMagnitude < 1.8f * 1.8f) nb++;
                }
                s += 0.3f * Mathf.Min(nb, 5) * skill.CrowdWeight * crowdMul;
                _cands.Add(e);
                _scores.Add(s);
            }
            visible = _cands.Count;
            if (visible == 0) return null;
            return _cands[Softmax(_scores, skill.TargetTemp)];
        }

        private bool OnScreen(Enemy e)
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return true;
            Vector3 sp = _cam.WorldToScreenPoint(e.Position + Vector3.up * (e.Config.hoverHeight + e.Config.height * 0.5f));
            return sp.z > 0f && sp.x >= 0f && sp.x <= Screen.width && sp.y >= 0f && sp.y <= Screen.height;
        }

        private void ThrowAt(int i, Enemy target, bool steady = false)
        {
            var die = _thrower.Dice[i];
            Vector3 from = die.Body.position;
            Vector3 flat = new Vector3(from.x, 0f, from.z);
            Vector3 vel = VelocityOf(target);
            Vector3 tp = target.Position + vel * (LeadTime * skill.Lead);
            tp.y = 0f;
            Vector3 d = tp - flat;
            float dist = d.magnitude;
            if (dist < 0.1f) return;
            Vector3 dir = d / dist;
            float sd = skill.AimSdM * (0.6f + 0.05f * dist) * (1f + 0.3f * vel.magnitude);
            float power;

            bool arc = target.Config.isFlying && Random.value < skill.FlyerArc;
            if (arc)
            {
                Vector3 aim = tp + new Vector3(Gauss(), 0f, Gauss()) * sd;
                Vector3 d2 = aim - flat;
                if (d2.sqrMagnitude > 0.01f) dir = d2.normalized;
                if (SolveFlyer(target, from, dir, vel * skill.Lead, out power)) FlyerArcs++;
                else arc = false;
            }
            else power = 0.5f;
            if (!arc)
            {
                float legacy = Mathf.Clamp((dist - 3.2f) / 10.6f, 0.05f, 1f);
                float expert = RefRange(from.y, legacy);
                float want = steady ? Mathf.Max(0.5f, dist - SteadySlide) : Mathf.Lerp(dist, expert, skill.TailUse);
                if (target.Config.windShieldRadius > 0f && Random.value < skill.Knowhow) want = Mathf.Min(want, expert);
                if (Random.value < skill.Knowhow)
                {
                    float tm = SurfaceZone.TailMultiplierAt(tp, false);
                    if (tm > 1.01f) want -= (tm - 1f) * 1.5f;
                }
                want = Mathf.Max(0.5f, want);
                Vector3 c = flat + dir * want;
                Vector3 err = new Vector3(Gauss(), 0f, Gauss()) * sd;
                Vector3 c2 = c + err;
                AimErrSum += err.magnitude;
                Vector3 dc = c2 - flat;
                dc.y = 0f;
                float want2 = Mathf.Max(0.3f, dc.magnitude);
                if (dc.sqrMagnitude > 1e-4f) dir = dc / dc.magnitude;
                power = _guide != null ? SolveContact(from, ref dir, want2) : Mathf.Clamp((want2 - 1.2f) / 10.6f, 0.05f, 1f);
            }

            if (steady && !arc) power = Mathf.Min(power, _thrower.SteadyLimitOf(i));
            // Steady / Wild: iyi yüz üstteyken Steady'de tut, Blank üstteyken Wild'a geç (bilgi kadar)
            else if (Random.value < skill.Knowhow)
            {
                var faces = _thrower.FacesAt(i);
                var top = faces != null ? faces.Face(die.TopFaceIndex()) : null;
                bool good = top != null && !(top is BlankFace);
                float lim = _thrower.SteadyLimitOf(i);
                if (good && power > lim && power < lim + 0.1f) power = lim;
                else if (!good && power <= lim && power > lim - 0.12f) power = Mathf.Min(1f, lim + 0.03f);
            }
            dir = ClampSide(dir);
            if (_thrower.IsSteady(i, power)) SteadyThrows++;
            _throw.Invoke(_thrower, new object[] { i, dir, power });
            Throws++;
        }

        private void Track()
        {
            float dt = Time.deltaTime;
            foreach (var e in _enemies.Active)
            {
                if (e == null || !e.IsAlive) continue;
                Vector3 p = e.Position;
                if (dt > 0f && _lastPos.TryGetValue(e, out var last))
                {
                    Vector3 v = (p - last) / dt;
                    v.y = 0f;
                    if (v.sqrMagnitude > 100f) v = Vector3.zero;
                    _vel[e] = _vel.TryGetValue(e, out var old) ? Vector3.Lerp(old, v, 0.25f) : v;
                }
                _lastPos[e] = p;
            }
            if (_lastPos.Count > 150)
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

        private float RefRange(float y0, float power)
        {
            var cfg = _thrower.Config;
            float s = cfg.SpeedFor(power);
            float rad = cfg.launchAngleDeg * Mathf.Deg2Rad;
            float vx = Mathf.Cos(rad) * s, vy = Mathf.Sin(rad) * s;
            float g = -PlanetPhysics.BaseGravity.y;
            float h = Mathf.Max(0f, y0 - ContactRadius);
            return vx * (vy + Mathf.Sqrt(vy * vy + 2f * g * h)) / g;
        }

        private float SolveContact(Vector3 from, ref Vector3 dir, float want)
        {
            float p = 0.5f;
            for (int pass = 0; pass < 2; pass++)
            {
                float lo = 0.02f, hi = 1f;
                for (int k = 0; k < 12; k++)
                {
                    p = 0.5f * (lo + hi);
                    if (ContactAlong(from, dir, p, out _) < want) lo = p; else hi = p;
                }
                p = 0.5f * (lo + hi);
                if (WindLane.LaneCount == 0) break;
                ContactAlong(from, dir, p, out float side);
                if (Mathf.Abs(side) < 0.25f) break;
                dir = Quaternion.Euler(0f, -Mathf.Atan2(side, Mathf.Max(1f, want)) * Mathf.Rad2Deg, 0f) * dir;
            }
            return p;
        }

        private float ContactAlong(Vector3 from, Vector3 dir, float power, out float side)
        {
            _guide.Predict(from, _thrower.LaunchVelocity(dir, power), out Vector3 c, out _);
            Vector3 rel = c - new Vector3(from.x, 0f, from.z);
            side = Vector3.Dot(rel, new Vector3(dir.z, 0f, -dir.x));
            return Vector3.Dot(rel, dir);
        }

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
                    if (pos.y < ContactRadius) break;
                    Vector3 tc = t.Position + vel * time;
                    tc.y = centerY;
                    float dd = (pos - tc).magnitude;
                    if (dd < closest) closest = dd;
                    if (pos.z > tc.z + 2f) break;
                }
                if (closest < best) { best = closest; power = p; }
            }
            return best <= reach;
        }

        // ------------------------------------------------------------------ draft ve dükkan

        private float Noise => Random.value * skill.ChoiceNoise;

        private void PickCard()
        {
            var offer = _draft.Offer;
            bool anyFace = false;
            for (int d = 0; d < _thrower.Count && !anyFace; d++)
            {
                var f = _thrower.FacesAt(d);
                for (int s = 0; s < 6; s++) if (f != null && f.Face(s) != null && !(f.Face(s) is BlankFace)) { anyFace = true; break; }
            }
            float missing = 1f - _castle.Hp / Mathf.Max(1f, _castle.MaxHp);
            bool blank = _draft.BlankCount() > 0;
            int bestC = -1, bestD = -1, bestS = -1;
            float best = float.MinValue;
            for (int c = 0; c < offer.Count; c++)
            {
                var card = offer[c];
                if ((_draft.IsSingle || _draft.IsStarter) && card.Kind != CardKind.Face) continue;
                float kindV;
                switch (card.Kind)
                {
                    case CardKind.Face: kindV = blank ? 1f : 0.55f; break;
                    case CardKind.Upgrade: kindV = anyFace ? 0.85f : -10f; break;
                    case CardKind.Item: kindV = 0.6f; break;
                    default: kindV = missing > 0.25f ? 0.4f + 2f * missing : 0.1f; break;
                }
                if (kindV < -5f) continue;
                for (int d = 0; d < _thrower.Count; d++)
                {
                    if (_draft.IsStarter && d != _draft.StarterDie) continue;
                    var faces = _thrower.FacesAt(d);
                    int slots = card.Kind == CardKind.Item ? 2 : card.Kind == CardKind.Repair ? 1 : 6;
                    for (int s = 0; s < slots; s++)
                    {
                        int dd = card.Kind == CardKind.Repair ? -1 : d, ss = card.Kind == CardKind.Repair ? -1 : s;
                        var p = _draft.Evaluate(c, dd, ss);
                        if (!p.IsValid) continue;
                        var cur = faces != null && s < 6 ? faces.Face(s) : null;
                        float v = kindV;
                        switch (p.Kind)
                        {
                            case PlaceKind.Merge: v += 0.6f; break;
                            case PlaceKind.Replace: v += cur == null || cur is BlankFace ? 0.4f : -0.4f; break;
                            case PlaceKind.Upgrade: v += 0.2f + 0.1f * p.Before.level; break;
                            case PlaceKind.Equip: v += 0.3f; break;
                            case PlaceKind.EquipReplace: v -= 0.3f; break;
                        }
                        v += Noise;
                        if (v > best) { best = v; bestC = c; bestD = dd; bestS = ss; }
                    }
                    if (card.Kind == CardKind.Repair) break;
                }
            }
            if (bestC >= 0 && _draft.SetPending(bestC, bestD, bestS))
            {
                var kind = _draft.Pending.Kind;
                if (_draft.Confirm())
                {
                    var ck = offer.Count > bestC ? offer[bestC].Kind : CardKind.Face;
                    if (kind == PlaceKind.Merge) DraftMerge++;
                    else if (ck == CardKind.Face) DraftFace++;
                    else if (ck == CardKind.Upgrade) DraftUpgrade++;
                    else if (ck == CardKind.Item) DraftItem++;
                    else DraftRepair++;
                    return;
                }
            }
            if (_draft.CanSkip) { _draft.Skip(); DraftSkip++; }
        }

        private void ShopTurn()
        {
            float hp = _castle.Hp / Mathf.Max(1f, _castle.MaxHp);
            if (hp < skill.RepairBelow && _shop.Buy(ShopItem.Repair)) { ShopRepair++; return; }
            if (_draft.BlankCount() > 0 && Random.value < 0.4f + 0.4f * skill.Knowhow && _shop.Buy(ShopItem.FaceCard)) { ShopFace++; return; }
            if (_shop.Buy(ShopItem.Power)) { ShopPower++; return; }
            _shop.Continue();
        }

        // ------------------------------------------------------------------ yardımcılar

        private static int Softmax(List<float> scores, float temp)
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

        private static Vector3 ClampSide(Vector3 dir)
        {
            float ang = Mathf.Clamp(Vector3.SignedAngle(Vector3.forward, dir, Vector3.up), -MaxSideAngle, MaxSideAngle);
            return Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
        }

        private static float Gauss()
        {
            float u1 = 1f - Random.value, u2 = Random.value;
            return Mathf.Sqrt(-2f * Mathf.Log(Mathf.Max(1e-6f, u1))) * Mathf.Cos(2f * Mathf.PI * u2);
        }
    }
}
#endif
