using System;
using System.Collections.Generic;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Dice;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Combat
{
    /// <summary>
    /// 75 (2.0, Design Session #2): Overdrive çubuğu, atış kombosu, Çift / Üçlü ve yörünge saldırısı.
    /// <list type="bullet">
    /// <item>Çubuk puanla dolar: her öldürme 1, barikata yakın (yolun son <see cref="dangerFraction"/>'ı) öldürme 2 (Gerilim şarjı),
    /// atış penceresinde 3. öldürmeden sonrası +1 (kombo), Çift +<see cref="doublesCharge"/>, Üçlü çubuğu doldurur,
    /// Overcharge yüzü <see cref="AddFraction"/>. Eşik <see cref="threshold"/> (Brawl Stars: isabet sayısıyla dolan süper).</item>
    /// <item>Dolunca (Ready) eldeki zarlar altın parlar; sıradaki atılan zar Overdrive zarıdır. Yere değince zarın 6 yüzü
    /// sırayla zarın çevresine iner (yörünge saldırısı); masada tutan yüzler (Taret, Vortex, İkiz) ve Blank yerine kinetik vuruş.</item>
    /// <item>Atış kombosu (75 efektler 2. tur, geliştiricinin seçimi A: "kombo sadece sayım yapıyor … nasıl düzeltebiliriz?"): her atış
    /// kendi sayacını tutar. Zar uçarken ve çözüldükten <see cref="comboWindow"/> sn sonrasına kadar açık; bir öldürme açık atışlardan
    /// ölene en yakın olana (uçan zarın yeri ya da düştüğü yer, en çok <see cref="comboReach"/> m) yazılır; yörünge saldırısı kendi
    /// atışıdır. 3+ "COMBO", 5+ "MEGA", 8+ "ULTRA" atış başına; altın vermez. Eskiden iki zarla sürekli atınca pencere hiç kapanmıyor,
    /// kombo seri sayacına dönüyordu.</item>
    /// <item>Çift / Üçlü: <see cref="matchWindow"/> sn içinde farklı zarlar aynı (Blank olmayan) yüzü çözerse; Çift'te yüz ikinci
    /// kez çalışır (zarı masada tutan yüzlerde yalnız çubuk), Üçlü'de çubuk dolar.</item>
    /// </list>
    /// Eğitim sürerken kapalı. Koşu değişince sıfırlanır; dalga arasında çubuk korunur.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class OverdriveSystem : MonoBehaviour
    {
        public enum Banner { Combo, Mega, Ultra, Doubles, Triples, Ready, Strike }

        [SerializeField] private RunController run;
        [SerializeField] private EnemyManager enemies;
        [SerializeField] private DieThrower thrower;
        [SerializeField] private FaceResolver faces;
        [SerializeField] private EffectRunner effects;
        [SerializeField] private Castle castle;
        [SerializeField] private WaveSpawner waves;
        [Tooltip("Görsel tepkiler (boş bırakılabilir).")]
        [SerializeField] private FxSystem fx;
        [SerializeField] private CameraShake shake;
        [Tooltip("Gökten inen saldırının görünüşü (75 A5; boş: yalnız FxSystem çizgisi ve yüzün kendi tarifi).")]
        [SerializeField] private SkyStrikes sky;

        [Header("Çubuk")]
        [Tooltip("İlk dolum için gereken puan (öldürme 1).")]
        [SerializeField, Min(1)] private int threshold = 30;
        [Tooltip("Aynı seviyede her ateşlemeden sonra eşik bu kadar katlanır (kalabalık seviyede çubuk sıradanlaşmasın).")]
        [SerializeField, Range(1f, 2f)] private float thresholdGrowth = 1.3f;
        [Tooltip("Barikata yakın öldürme bu kadar puan (Gerilim şarjı).")]
        [SerializeField, Min(1)] private int dangerKill = 2;
        [Tooltip("Yolun barikata yakın son kısmı (0–1, doğuş çizgisinden barikata).")]
        [SerializeField, Range(0.05f, 0.9f)] private float dangerFraction = 0.3f;
        [Tooltip("Atış penceresinde bu öldürmeden sonraki her öldürmeye +1 (kombo).")]
        [SerializeField, Min(1)] private int comboFrom = 3;
        [Tooltip("Çift'in çubuğa eklediği puan.")]
        [SerializeField, Min(0)] private int doublesCharge = 4;

        [Header("Kombo ve Çift")]
        [Tooltip("Son zar çözüldükten sonra öldürmelerin aynı atışa sayıldığı süre (sn, oyun zamanı).")]
        [SerializeField, Min(0.1f)] private float comboWindow = 1.2f;
        [Tooltip("75 (2. tur): öldürme, ölene bu kadar m'den yakın açık atışa yazılır (uzaktaki ölüm o atışın kombosu değil).")]
        [SerializeField, Min(0.5f)] private float comboReach = 7f;
        [Tooltip("İki zarın aynı yüzü bu kadar sn içinde çözmesi Çift sayılır.")]
        [SerializeField, Min(0.1f)] private float matchWindow = 1.4f;

        [Header("Yörünge saldırısı")]
        [Tooltip("Zarın çözülmesinden ilk inişe (sn).")]
        [SerializeField, Min(0f)] private float strikeLead = 0.25f;
        [Tooltip("İnişler arası (sn).")]
        [SerializeField, Min(0.02f)] private float strikeStep = 0.18f;
        [Tooltip("İnişlerin zarın çevresine dağıldığı halka (m).")]
        [SerializeField, Min(0f)] private float strikeSpread = 1.6f;
        [Tooltip("Kinetik vuruş (Blank ve masada tutan yüzler): hasar ve yarıçap.")]
        [SerializeField] private float kineticDamage = 20f;
        [SerializeField] private float kineticRadius = 1.6f;
        [SerializeField] private Color kineticColor = new Color(1f, 0.78f, 0.28f, 1f);
        [Tooltip("Yörünge saldırısında yüzlerin gücü (1: zarın kendi atışı gibi).")]
        [SerializeField, Min(0f)] private float strikePower = 1f;
        [SerializeField] private Color readyColor = new Color(1f, 0.78f, 0.25f, 1f);
        [SerializeField, Min(0f)] private float readyGlow = 1.3f;
        [SerializeField] private bool logOverdrive = true;

        private readonly List<DieBody> _dice = new List<DieBody>(4);
        private readonly HashSet<DieBody> _flying = new HashSet<DieBody>();

        // 75 (2. tur, kombo A): atış başına kayıt
        private class ThrowRec
        {
            public DieBody Die;      // yörünge saldırısında null
            public Vector3 Land;
            public bool Flying, Strike;
            public float Until, HoldUntil = -1f;   // HoldUntil: gecikmeli yüz (Fusion Bomb fitili, Eruption) patlayana kadar açık
            public int Kills;
        }

        private readonly List<ThrowRec> _throws = new List<ThrowRec>(8);
        private ThrowRec _strikeRec;
        private DieBody _armed;
        private bool _striking;
        private bool _glowOn;

        private struct Hit
        {
            public float Time;
            public DieBody Die;
            public FaceConfig Face;
            public bool Used;
        }

        private readonly List<Hit> _recent = new List<Hit>(8);

        /// <summary>Puan (0..Threshold).</summary>
        public int Charge { get; private set; }
        public int Threshold => Mathf.Max(1, Mathf.RoundToInt(threshold * Mathf.Pow(thresholdGrowth, Fired)));
        public float Fill => Mathf.Clamp01(Charge / (float)Threshold);
        public bool Ready { get; private set; }
        /// <summary>Atılmış, inişi beklenen Overdrive zarı.</summary>
        public bool Armed => _armed != null;
        public bool Striking => _striking;
        /// <summary>Bu koşuda ateşlenen Overdrive / en büyük kombo / Çift / Üçlü (ölçüm, analiz).</summary>
        public int Fired { get; private set; }
        public int BestCombo { get; private set; }
        public int DoublesCount { get; private set; }
        public int TriplesCount { get; private set; }
        /// <summary>Açık atışların en büyük kombosu.</summary>
        public int ComboNow
        {
            get
            {
                int best = 0;
                foreach (var t in _throws) if (IsOpen(t) && t.Kills > best) best = t.Kills;
                return best;
            }
        }

        private bool IsOpen(ThrowRec t) => t.Flying || Time.time <= t.Until || Time.time <= t.HoldUntil || (t.Strike && _striking);

        // gecikmeli yüzün öldürmeleri de o atışın kombosu (fitil / kızarma süresi + pencere)
        private float HoldFor(FaceConfig f)
        {
            if (f is BombFuseFace b) return b.fuse + 0.4f;
            if (f is EruptionFace er) return er.delay + 0.4f;
            return 0f;
        }

        /// <summary>75 (2. tur): Overcharge gibi bir yüz çubuğu dünyadaki bir noktadan besledi (nokta, oran).</summary>
        public event Action<Vector3, float> Fed;
        /// <summary>Çubuk değişti (doluluk 0–1).</summary>
        public event Action<float> ChargeChanged;
        /// <summary>Yazı göster: (tür, sayı, dünya konumu).</summary>
        public event Action<Banner, int, Vector3> Announce;
        /// <summary>Yörünge saldırısının bir inişi (dünya konumu, yüz; Blank / kinetikte null).</summary>
        public event Action<Vector3, FaceConfig> StrikeLanded;

        private bool Enabled => run != null && run.State == RunState.Playing && (!TrainingSystem.Active || TrainingSystem.OverdriveOn);   // 75: eğitimde yalnız Overdrive dersi ve serbest dalga

        /// <summary>Sahnedeki sistem (Overcharge yüzü çubuğa buradan ekler). Yoksa null.</summary>
        public static OverdriveSystem Main { get; private set; }

        private void Awake() => Main = this;

        private float _spawnZ = float.NegativeInfinity;

        private void Start()
        {
            if (thrower == null) return;
            foreach (var d in thrower.Dice) Bind(d);
        }

        private void Bind(DieBody d)
        {
            if (d == null || _dice.Contains(d)) return;
            _dice.Add(d);
            d.Launched += OnLaunched;
            d.Resolved += OnResolved;
        }

        // 76: Overdrive sürerken dalga temizlenmiş sayılmaz (ara ekran saldırı bitince)
        private bool HoldsWaveClear() => Enabled && (_striking || _armed != null);

        private void OnEnable()
        {
            WaveSpawner.ClearHold = HoldsWaveClear;
            if (run != null) run.StateChanged += OnRunStateChanged;
            if (enemies != null)
            {
                enemies.Killed += OnKilled;
                enemies.Spawned += OnSpawned;
            }
            if (faces != null) faces.FaceTriggered += OnFace;
            if (thrower != null) thrower.CountChanged += OnCountChanged;
        }

        private void OnDisable()
        {
            if (WaveSpawner.ClearHold == (Func<bool>)HoldsWaveClear) WaveSpawner.ClearHold = null;
            if (run != null) run.StateChanged -= OnRunStateChanged;
            if (enemies != null)
            {
                enemies.Killed -= OnKilled;
                enemies.Spawned -= OnSpawned;
            }
            if (faces != null) faces.FaceTriggered -= OnFace;
            if (thrower != null) thrower.CountChanged -= OnCountChanged;
        }

        private void OnDestroy()
        {
            foreach (var d in _dice)
            {
                if (d == null) continue;
                d.Launched -= OnLaunched;
                d.Resolved -= OnResolved;
            }
            _dice.Clear();
        }

        private void OnCountChanged(DieThrower t)
        {
            foreach (var d in t.Dice) Bind(d);
        }

        /// <summary>75: eğitim bitince Level 1 boş çubukla ve ilk eşikle başlasın (koşu durumu değişmeden).</summary>
        public void ResetBar() => OnRunStateChanged(RunState.Playing);

        private void OnRunStateChanged(RunState s)
        {
            Charge = 0;
            Ready = false;
            _armed = null;
            _striking = false;
            _throws.Clear();
            _strikeRec = null;
            _flying.Clear();
            _recent.Clear();
            _spawnZ = float.NegativeInfinity;
            if (s == RunState.Playing)
            {
                Fired = 0;
                BestCombo = 0;
                DoublesCount = 0;
                TriplesCount = 0;
            }
            SetGlow(false);
            ChargeChanged?.Invoke(Fill);
        }

        private void OnSpawned(Enemy e)
        {
            if (e != null && e.Position.z > _spawnZ) _spawnZ = e.Position.z;
        }

        // ------------------------------------------------------------------ çubuk

        /// <summary>Puan ekler (dolunca Ready).</summary>
        public void AddCharge(int points)
        {
            if (!Enabled || points <= 0 || Ready) return;
            Charge = Mathf.Min(Threshold, Charge + points);
            if (Charge >= Threshold) BecomeReady();
            ChargeChanged?.Invoke(Fill);
        }

        /// <summary>Çubuğun bir oranını ekler (Overcharge yüzü).</summary>
        public void AddFraction(float fraction, Vector3 at)
        {
            if (!Enabled || Ready) return;
            if (at != Vector3.zero) Fed?.Invoke(at, fraction);   // 75 (2. tur): HUD zardan çubuğa enerji akışı çizer
            AddCharge(Mathf.Max(1, Mathf.RoundToInt(Threshold * Mathf.Clamp01(fraction))));
        }

        private void BecomeReady()
        {
            if (Ready) return;
            Ready = true;
            Charge = Threshold;
            SetGlow(true);
            Sfx.Emit(SfxId.Unlock, 1.15f);
            Haptics.Play(HapticKind.Success);
            Announce?.Invoke(Banner.Ready, 0, Vector3.zero);
            if (logOverdrive) Debug.Log("[OVERDRIVE] ready (level " + (run != null ? run.LevelNumber : 0) + ")");
        }

        private void SetGlow(bool on)
        {
            if (_glowOn == on) return;
            _glowOn = on;
            for (int i = 0; thrower != null && i < thrower.Count; i++)
            {
                var f = thrower.FacesAt(i);
                if (f == null) continue;
                if (on) f.SetBoost(readyColor, readyGlow);
                else f.ClearBoost();
            }
        }

        // ------------------------------------------------------------------ atış penceresi ve öldürmeler

        private void OnLaunched(DieBody d)
        {
            if (!Enabled) return;
            _flying.Add(d);
            // yeni atış: yeni kombo (aynı zarın önceki atışı kapanır; kapanmış kayıtlar atılır)
            for (int i = _throws.Count - 1; i >= 0; i--)
            {
                var t = _throws[i];
                if (t.Die == d) { t.Flying = false; t.Until = Mathf.Min(t.Until, Time.time); }
                if (!IsOpen(t)) _throws.RemoveAt(i);
            }
            _throws.Add(new ThrowRec { Die = d, Land = d.transform.position, Flying = true, Until = float.PositiveInfinity });
            if (Ready && _armed == null && !_striking)
            {
                _armed = d;
                Ready = false;
                Charge = 0;   // uçuştaki öldürmeler sıradaki çubuğa
                ChargeChanged?.Invoke(Fill);
                SetGlow(false);
                var f = thrower != null ? thrower.FacesOf(d) : null;
                if (f != null) f.SetBoost(readyColor, readyGlow * 1.3f);   // uçan zar altın kalır
                if (logOverdrive) Debug.Log("[OVERDRIVE] armed die " + DieThrower.Label(thrower.IndexOf(d)));
            }
        }

        private void OnKilled(Enemy e)
        {
            if (!Enabled || e == null) return;
            int pts = 1;
            if (castle != null && !float.IsNegativeInfinity(_spawnZ))
            {
                float len = Mathf.Max(1f, _spawnZ - castle.FrontZ);
                if (e.Position.z - castle.FrontZ <= len * dangerFraction) pts = Mathf.Max(1, dangerKill);
            }
            var rec = OwnerOf(e.Position);
            if (rec != null)
            {
                int n = ++rec.Kills;
                if (n >= comboFrom) pts += 1;
                if (n > BestCombo) BestCombo = n;
                if (n == 3) Announce?.Invoke(Banner.Combo, n, e.Position);
                else if (n == 5) { Announce?.Invoke(Banner.Mega, n, e.Position); CrowdBurst(e.Position, 2.2f, 0.06f); }
                else if (n == 8 || (n > 8 && n % 4 == 0)) { Announce?.Invoke(Banner.Ultra, n, e.Position); CrowdBurst(e.Position, 3f, 0.1f); }
                else if (n > 3) Announce?.Invoke(n >= 8 ? Banner.Ultra : n >= 5 ? Banner.Mega : Banner.Combo, n, e.Position);
            }
            if (!_striking) AddCharge(pts);   // yörünge saldırısının öldürmeleri çubuğu yeniden doldurmaz (kombo sayılır)
        }

        // öldürmenin atışı: yörünge saldırısı sürerken o; yoksa açık atışlardan ölene en yakını (uçan zarın yeri / düştüğü yer)
        private ThrowRec OwnerOf(Vector3 at)
        {
            if (_striking && _strikeRec != null) return _strikeRec;
            ThrowRec best = null;
            float bestD = comboReach * comboReach;
            foreach (var t in _throws)
            {
                if (!IsOpen(t)) continue;
                Vector3 p = t.Flying && t.Die != null ? t.Die.transform.position : t.Land;
                Vector3 d = p - at;
                d.y = 0f;
                float dd = d.sqrMagnitude;
                if (dd <= bestD) { bestD = dd; best = t; }
            }
            return best;
        }

        // kalabalık vuruşu basamağı (Design Session #2: çarpma < yüz < kalabalık < Çift < Overdrive): yerde halka + hafif sarsıntı,
        // yalnız MEGA ve ULTRA eşiklerinde (sürekli değil; sarsıntı "EKRAN EFEKTİ" ayarına uyar)
        private void CrowdBurst(Vector3 at, float radius, float amp)
        {
            if (_striking) return;   // yörünge saldırısının kendi gösterisi var
            at.y = 0.05f;
            if (fx != null) fx.Play(null, at, radius, new Color(1f, 0.7f, 0.25f, 1f));
            if (shake != null) shake.Shake(amp, 0.15f);
            Sfx.Emit(SfxId.Star, amp > 0.08f ? 0.95f : 0.85f, 0.7f);
        }

        private void OnResolved(DieBody d, ThrowReport report)
        {
            _flying.Remove(d);
            foreach (var t in _throws)
            {
                if (t.Die != d || !t.Flying) continue;
                t.Flying = false;
                t.Land = report.Position;
                t.Until = Time.time + comboWindow;
            }
            if (d != _armed) return;
            _armed = null;
            var f = thrower != null ? thrower.FacesOf(d) : null;
            if (f != null) f.ClearBoost();
            if (Enabled) StartStrike(d, report.Position);
        }

        // ------------------------------------------------------------------ Çift / Üçlü

        private void OnFace(FaceResult r)
        {
            if (r.Die != null && r.Face != null)
            {
                float hold = HoldFor(r.Face);
                if (hold > 0f)
                    foreach (var t in _throws)
                        if (t.Die == r.Die) t.HoldUntil = Mathf.Max(t.HoldUntil, Time.time + hold + comboWindow);
            }
            if (!Enabled || r.IsBonus || r.IsEcho || r.Face == null || r.Face is BlankFace || r.Die == null) return;
            float now = Time.time;
            _recent.RemoveAll(h => now - h.Time > matchWindow);
            int matches = 1;
            for (int i = 0; i < _recent.Count; i++)
            {
                var h = _recent[i];
                if (h.Used || h.Face != r.Face || h.Die == r.Die) continue;
                matches++;
                h.Used = true;
                _recent[i] = h;
            }
            _recent.Add(new Hit { Time = now, Die = r.Die, Face = r.Face, Used = matches > 1 });
            if (matches < 2) return;
            if (matches >= 3)
            {
                TriplesCount++;
                Announce?.Invoke(Banner.Triples, 3, r.Position);
                if (logOverdrive) Debug.Log("[OVERDRIVE] TRIPLES " + r.Face.displayName);
                if (!Ready) { Charge = Threshold - 1; AddCharge(1); }
            }
            else
            {
                DoublesCount++;
                Announce?.Invoke(Banner.Doubles, 2, r.Position);
                if (logOverdrive) Debug.Log("[OVERDRIVE] DOUBLES " + r.Face.displayName);
                AddCharge(doublesCharge);
            }
            Sfx.Emit(SfxId.Star, matches >= 3 ? 1.3f : 1.15f);
            // ikinci tetikleme (zarı masada tutan yüzlerde yok: aynı zarın etkisini bozar)
            if (r.Face.CanTwin && !(r.Face is BlessingFace) && faces != null && effects != null)
            {
                var face = r.Face;
                var die = r.Die;
                int level = r.Level;
                Vector3 p = r.Position;
                float lead = sky != null ? sky.LeadFor(face) : 0f;
                if (sky != null) sky.Strike(face, p, 0.2f);
                effects.Schedule(0.2f + lead, () =>
                {
                    if (!Enabled) return;
                    faces.TriggerBonus(die, face, level, p);
                });
            }
        }

        // ------------------------------------------------------------------ yörünge saldırısı

        private void StartStrike(DieBody die, Vector3 center)
        {
            var df = thrower != null ? thrower.FacesOf(die) : null;
            if (df == null || effects == null) return;
            _striking = true;
            _strikeRec = new ThrowRec { Land = center, Strike = true, Until = -1f };   // kendi kombosu
            Fired++;
            Announce?.Invoke(Banner.Strike, 0, center);
            if (sky != null) sky.BeginOrbital(center, DieFaces.SlotCount * strikeStep + strikeLead + 0.4f);
            if (shake != null) shake.Shake(0.18f, 0.25f);
            Haptics.Play(HapticKind.Heavy);
            if (logOverdrive) Debug.Log("[OVERDRIVE] ORBITAL STRIKE at " + center.ToString("0.0") + " (#" + Fired + ")");
            Analytics.Event("overdrive", "level", run != null ? run.LevelNumber : 0, "n", Fired);
            center.y = 0f;
            float a0 = UnityEngine.Random.value * 360f;
            for (int i = 0; i < DieFaces.SlotCount; i++)
            {
                var slot = df.Slot(i);
                // ilki tam merkeze, kalanlar çevreye (aynı yer iki kez dövülmesin)
                Vector3 p = center;
                if (i > 0 && strikeSpread > 0f)
                {
                    float a = (a0 + i * 72f) * Mathf.Deg2Rad;
                    p += new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * strikeSpread;
                }
                if (castle != null) p.z = Mathf.Max(p.z, castle.FrontZ + 0.8f);   // barikatın arkasına değil
                var face = slot.face;
                int level = slot.level;
                bool kinetic = face == null || face is BlankFace || !face.CanTwin || face is BlessingFace;
                bool last = i == DieFaces.SlotCount - 1;
                float delay = strikeLead + i * strikeStep;
                if (sky != null) sky.Strike(kinetic ? null : face, p, delay);
                float land = sky != null ? sky.LeadFor(kinetic ? null : face) : 0f;
                effects.Schedule(delay + land, () =>
                {
                    if (run == null || run.State != RunState.Playing) { _striking = false; return; }
                    if (kinetic) Kinetic(p);
                    else if (faces != null) faces.TriggerBonus(die, face, level, p, strikePower);
                    StrikeLanded?.Invoke(p, kinetic ? null : face);
                    if (last) _striking = false;
                });
            }
        }

        private void Kinetic(Vector3 p)
        {
            if (enemies == null) return;
            float r = kineticRadius;
            var list = enemies.Active;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (i >= list.Count) continue;
                var e = list[i];
                if (!e.IsAlive) continue;
                Vector3 d = e.Position - p;
                d.y = 0f;
                float rr = r + e.Config.radius;
                if (d.sqrMagnitude > rr * rr) continue;
                enemies.Damage(e, kineticDamage, DamageType.Area, p);
            }
            if (fx != null) fx.Bolt(p + Vector3.up * 9f, p, kineticColor, 0.15f);
            Sfx.EmitAt(SfxId.Kill, p);
        }

        private void Update()
        {
            // eldeki zarların parlaması (zar sayısı değişirse / zar ele dönünce)
            if (Ready && !_glowOn) SetGlow(true);
            if (_striking && effects == null) _striking = false;
        }
    }
}
