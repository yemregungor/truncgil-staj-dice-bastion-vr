using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Dice;
using DiceSiege.Enemies;
using DiceSiege.UI;
using DiceSiege.Waves;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.Run
{
    /// <summary>
    /// 72 (Design Session, LOG 71 Adım 17–18): Level 1'den önceki eğitim. Geliştirici: "level 1den önce eğitim diye bir bölüm olsun ve
    /// oyun direkt öyle açılsın … ilk dalgada ikisini öğretelim ikinci dalgayı kendisine bırakıp eğitim tamamlandı diyelim";
    /// Adım 18 (seçenek A, "daha profosyonel bir tutorial istiyorum"): robotlar yürüyüp yerinde donar (animasyon da), ekran %60 kararır,
    /// zar ve hedefler açık kalır, el çekiş yolunu kesik izle gösterir, hedefte nabız halkası; atınca karartma kalkar, çarpma / patlama
    /// anı kısa ağır çekim; tek satırlık yazı oyunun arayüzünden ayrı kutuda; yanlış hareket: yazı kırmızı sallanır.
    /// <para>Yeni oyuncunun ilk Level 1 koşusu açılınca (hiç seviye geçmemiş, eğitimi bitirmemiş) dalga üretici bekletilir ve sahne bizim
    /// kurduğumuz düzenle oynanır: tek zar, düşük canlı Infantry, Çekirdek hasar almaz, duraklat düğmesi gizli.</para>
    /// <list type="number">
    /// <item>Uzun atış: üç robot (sütun) uzağa yürüyüp donar; yalnız uzun çekiş kabul.</item>
    /// <item>Kısa atış: beş robot Çekirdeğe yakın donar, A zarının üstünde Plasma Blast; yalnız kısa çekiş (Kontrollü); üst yüz korunur.</item>
    /// <item>Serbest: yakın ve uzak gelen robotlar (iki atış da tekrar edilir), el ve sınır yok.</item>
    /// <item>"Eğitim tamamlandı" → rıza soruları (PrivacyScreen; 18+, cevapsızsa) → Level 1'in kendi geri sayımı ve dalgaları.</item>
    /// </list>
    /// Eğitim bitince kayıtta <see cref="TrainingDone"/> ve Level 1'in eski ders kimlikleri görülmüş olur. Koşu eğitim sürerken
    /// biterse (menü) eğitim iptal olur, sonraki Level 1'de baştan.
    /// Adım 19 (geliştirici: "eğitim zarının tüm yüzleri neredeyse dolu olsun ki oyuncu buffları da görebilsin"; seçim "5 dolu + 1 Blank"):
    /// eğitim boyunca A zarının boş yüzlerinden ikisine Cryo Nova ve Fusion Bomb konur (Plasma, Chain Lightning, Shockwave yerinde,
    /// bir Blank kalır). Geçici: eğitim bitince / iptalde eski yüzler geri gelir, kayda yazılmaz; Level 1 normal A zarıyla oynanır.
    /// Huni: ftue_step 20–25 (<see cref="Analytics.TutorialBeginStep"/> / <see cref="Analytics.TutorialCompleteStep"/>) ve
    /// "training_summary" (dokunma, reddedilen çekiş, ıska sayıları, süre).
    /// <para>74 (geliştirici, 16.11.2026): (1) "ilk attığımız zar laglı gibi gidiyor" → uzun atışın ilk çarpmasındaki ağır çekim
    /// kaldırıldı (kısa atışta yüz patlarken kalır); (2) "fusion bomb patlamıyor eğitimde çıkınca" → eğitim boyunca dalgaya bağlı
    /// etkiler dalga dışında da çalışır (<see cref="EffectRunner.AllowOutsideWave"/>); (3) "steady atışı gösterirken tüm robotlara
    /// değerse patlamadan ölüyorlar … sadece plasma blast ile vurulabilsin" → kısa atış adımında zar eğitim robotlarına çarpmaz
    /// (<see cref="DieImpactSystem.Ignore"/>), yalnız yüz (Plasma Blast) öldürür.</para>
    /// <para>73 (1.3, LOG 71 "Ertelenen hata"; geliştirici: "Sadece yön sınırı olsun yüz öldürürse de sorun yok artık yapıcak bise yok
    /// B olmasın"): uzun atış dersinde nişan robot sütunundan <see cref="LongAimToleranceDeg"/>'den fazla saparsa atış yapılmaz,
    /// "Aim at the robots: pull straight down." (kırmızı). Ölçüm (editör, 3 güç × açı): zar ±6°'de çarpıyor, ±8°'de kısmen,
    /// ±10° ve ötesinde hiç; sınır yalnız kesin ıskaları keser. Uzak etkili yüzün robot öldürmesi serbest (geliştiricinin kararı).</para>
    /// <para>75 (2.0, Design Session #6; geliştirici: "Level 1 = eğitim", "Steady önce", kart dersi Level 2'de): ayrı eğitim fazı
    /// yok, eğitim Level 1'in kendisi: Dalga 1 Steady (2 grup: Plasma, sonra başka yüz) → Dalga 2 Wild (2 grup) → Dalga 3 kalabalık +
    /// Overdrive (çubuk %75 dolu başlar, kendi öldürmelerin doldurur, yörünge saldırısı) → zafer (Level 1 geçilir; Level 1'in eski
    /// dalgaları yeni oyuncuda oynanmaz). Robotlar yürümeden yerinde belirir (erken atış penceresi yok); yanlış atış türü tek satır
    /// ipucuyla reddedilir, ders baştan kurulmaz; beklemeler kısa (adım arası 1,0 · değerlendirme 0,6 · tamamlandı 1,5 sn).
    /// Ayrı Overdrive dersi (OdIntro / Od / OdEval) kapalı (kod duruyor). <see cref="Replay"/>: Nasıl Oynanır'dan tekrar (kayıt yazılmaz).</para>
    /// </summary>
    public class TrainingSystem : MonoBehaviour
    {
        public const string TrainingDone = "training_done";

        public enum Phase { Off, Wait, LongIntro, Long, LongEval, ShortIntro, Short, ShortEval, Free, Complete, Consent,
                            OdIntro, Od, OdEval }   // 75 (2.0): Overdrive dersi (kısa atıştan sonra)

        /// <summary>Sahnedeki eğitim (FtueSystem kendine ekler).</summary>
        public static TrainingSystem Main { get; private set; }
        /// <summary>Eğitim şu an sürüyor (rıza bekleyişi dahil).</summary>
        public static bool Active => Main != null && Main._phase != Phase.Off;
        /// <summary>Eğitim bitti, rıza soruları bekleniyor (PrivacyScreen bu sırada sorar).</summary>
        public static bool ConsentWindow => Main != null && Main._phase == Phase.Consent;
        /// <summary>75 (2.0): Overdrive bu adımlarda çalışır (Overdrive dersi ve serbest dalga); öteki adımlarda kapalı.</summary>
        public static bool OverdriveOn => Main != null && (Main._phase == Phase.OdIntro || Main._phase == Phase.Od
                                                           || Main._phase == Phase.OdEval || Main._phase == Phase.Free);
        /// <summary>Kayıtta eğitim bitmiş.</summary>
        public static bool IsDone => Main != null && Main._ftue != null && Main._ftue.Seen(TrainingDone);

        // ayarlar (sahne değeri gerekmesin diye sabit)
        private const float RobotHpScale = 0.45f;   // L1 Infantry 20 → 9: zarın çarpması (10) tek vuruşta öldürür
        private const float LongHandPower = 0.92f;
        private const float LongStartY = 0.56f;     // uzun çekiş elinin başladığı yer (panel boyu oranı, üstten)
        private const float LongAimToleranceDeg = 10f;   // 73: uzun atışta sütundan en çok bu kadar sapma (ölçüm: ≥10° hiç çarpmıyor)
        private const float ShortHandOfSteady = 0.55f;
        private const float EvalDelay = 0.6f;       // 75 (#6): 0,9 → 0,6
        private const float NextStepDelay = 1.0f;   // 75 (#6): 2,2 → 1,0 (başarı kutlaması ~1 sn, sonra hemen sonraki adım)
        private const float CompleteSeconds = 1.5f; // 75 (#6): 2,4 → 1,5
        private const int GroupsPerLesson = 2;      // 75 (#6): öğret + 1 uygulama (Cut the Rope ~2,5 : 1)
        private const float OdPrefill = 0.75f;      // 75 (#6): kalabalık dalgasında çubuk bu kadar dolu başlar
        private const int CrowdPulses = 3, CrowdSize = 5;
        private const float CrowdInterval = 4.5f;
        private const float PracticeHandDelay = 4f; // uygulama grubunda el ancak bu kadar sn hareketsizlikten (ya da hatadan) sonra
        private const float WalkIn = 2.4f;          // robotlar donacakları yerin bu kadar ötesinden yürüyerek gelir (m)
        private const float DimAlpha = 0.6f;        // geliştirici: "şimdilik 60 olsun artır veya azalt diye söylerim"
        private const float DimAiming = 0.3f;       // nişan alırken (oyunun nişan halkası görünsün)
        private const float SlowScale = 0.4f;       // çarpma / patlama anı
        private const float SlowSeconds = 0.8f;

        private static readonly Color TextNormal = new Color(1f, 1f, 1f);
        private static readonly Color TextError = new Color(1f, 0.42f, 0.38f);
        private static readonly Color TextGood = new Color(1f, 0.82f, 0.3f);

        private FtueSystem _ftue;
        private RunController _run;
        private DieThrower _thrower;
        private ThrowGuide _guide;
        private WaveSpawner _waves;
        private EnemyManager _enemies;
        private FtueOverlay _overlay;
        private Castle _castle;
        private DieImpactSystem _impact;

        private Phase _phase = Phase.Off;
        private float _phaseAt, _startAt;
        private readonly List<Enemy> _mine = new List<Enemy>();
        private readonly Dictionary<Enemy, float> _holdZ = new Dictionary<Enemy, float>();
        private EnemyConfig _robot;
        private bool _hooked, _subscribed;
        private float _prevSiege = 1f, _prevSpeed = 1f, _prevHp = 1f;
        private int _prevCount = 1;
        private DieBody _die;
        private bool _posed;
        // Adım 19: eğitim zarı (geçici yüzler)
        private DieFaces _filled;
        private FaceConfig[] _origFace;
        private int[] _origLevel;
        private FaceConfig _frost, _bomb;
        private bool _poolRead;
        private float _settledAt = -1f, _nextStepAt = -1f;
        private Phase _afterWait = Phase.LongIntro;
        private float _consentCheckAt;
        private int _hitsAtLaunch;
        private bool _slowDone;
        private float _slowUntil = -1f;

        // görsel: karartma + delikler + halka + iz, yazı kutusu
        private Focus _focus;
        private VisualElement _box;
        private Label _text;
        private VisualElement _cmdrBox;
        private Label _cmdrName, _cmdrLine;
        private string _instruction;
        private float _textRevertAt = -1f, _shakeUntil = -1f;
        private VisualElement _pauseButton;
        private bool _aimHintShown;
        // 75 (#6)
        private int _group;
        private float _handAfter = -1f;
        private int _crowdLeft, _crowdExtra;
        private float _nextCrowd;
        private int _firedAtFree;
        private bool _readyShown, _strikeShown, _firstPull;
        private bool _lessonFaceOk;   // Steady dersinde üstte öldüren bir yüz var (yoksa zarın çarpması da öldürür: takılma olmasın)
        /// <summary>75 (#6): Nasıl Oynanır'dan tekrar oynanıyor (kayıt, huni, işaret yazılmaz; bitince menü).</summary>
        public static bool Replaying { get; private set; }
        private static bool _replayRequested;

        /// <summary>Test / ölçüm.</summary>
        public Phase CurrentPhase => _phase;
        public int Taps { get; private set; }
        public int LongRejects { get; private set; }
        /// <summary>73: uzun atışta yön yüzünden reddedilen atış.</summary>
        public int AimRejects { get; private set; }
        public int ShortRejects { get; private set; }
        public int Misses { get; private set; }
        public float Dim => _focus != null ? _focus.Alpha : 0f;
        public string Text => _text != null && _box != null && _box.style.display == DisplayStyle.Flex ? _text.text : null;
        public int TrainingRobotsAlive
        {
            get { int n = 0; foreach (var e in _mine) if (e != null && e.IsAlive) n++; return n; }
        }

        private void Awake()
        {
            Main = this;
            _ftue = GetComponent<FtueSystem>();
            if (_ftue != null)
            {
                _run = _ftue.RunRef;
                _thrower = _ftue.ThrowerRef;
                _guide = _ftue.GuideRef;
                _waves = _ftue.WavesRef;
                _enemies = _ftue.EnemiesRef;
                _overlay = _ftue.OverlayRef;
                _castle = _ftue.CastleRef;
            }
        }

        private void OnEnable()
        {
            if (_run != null && !_subscribed)
            {
                _run.LevelStarted += OnLevelStarted;
                _run.StateChanged += OnStateChanged;
                _subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (_run != null && _subscribed)
            {
                _run.LevelStarted -= OnLevelStarted;
                _run.StateChanged -= OnStateChanged;
                _subscribed = false;
            }
            // sahne kapanıyor (Play'den çıkış / sahne değişimi): zarlar ve düşmanlar yok edilmiş olabilir; yalnız statik ayarlar geri alınır
            if (_phase != Phase.Off)
            {
                HudScreen.IntroHold = false;
                HudScreen.WaveTextOverride = null;
                if (Mathf.Approximately(Time.timeScale, SlowScale)) Time.timeScale = 1f;
                _phase = Phase.Off;
            }
        }

        private void OnDestroy()
        {
            if (Main == this) Main = null;
        }

        private void Start()
        {
            _impact = FindFirstObjectByType<DieImpactSystem>();
            // koşu bu bileşen eklenmeden başladıysa (sahne açılış sırası)
            if (_run != null && _run.State == RunState.Playing && _phase == Phase.Off && Due()) Begin();
        }

        private bool Due() =>
            _run != null && _ftue != null && _run.IsLoaded && _run.Tier <= 0 && !_run.IsEndless && !_run.IsChallenge
            && _run.LevelNumber == 1 && (_replayRequested || (!_run.FirstLevelCleared && !_ftue.Seen(TrainingDone)));

        /// <summary>75 (#6): eğitim şimdi tekrar oynanabilir mi (menüde; Nasıl Oynanır'daki düğme).</summary>
        public static bool CanReplay => Main != null && Main._run != null && Main._run.State == RunState.Menu && Main._run.Campaign != null;

        /// <summary>
        /// 75 (#6; geliştirici: "Eğitimi tekrar oyna düğmesi"): eğitimi menüden yeniden açar. Koşu kayda yazılmaz
        /// (<see cref="RunController.Practice"/>): deneme sayısı, istatistik, kristal, yıldız, FTUE işaretleri ve huni değişmez; bitince
        /// (ya da bırakılınca) menü. Yalnız menüdeyken.
        /// </summary>
        public static bool Replay()
        {
            var run = Main != null ? Main._run : null;
            if (run == null || run.State != RunState.Menu || run.Campaign == null) return false;
            _replayRequested = true;
            run.Practice = true;
            bool ok = run.Play(new LevelRef(0, 0));
            if (!ok) { _replayRequested = false; run.Practice = false; }
            return ok;
        }

        /// <summary>75 (1.7d): sorulacak rıza sorusu kalmadı (yaş var; 18 altı ya da reklam + analiz cevaplı).</summary>
        private static bool ConsentAnswered =>
            DiceSiege.Ads.PrivacyPrefs.HasAge && (DiceSiege.Ads.PrivacyPrefs.UnderAge
                || (DiceSiege.Ads.PrivacyPrefs.HasConsentAnswer && !DiceSiege.Ads.PrivacyPrefs.NeedsAnalyticsAnswer));

        /// <summary>Huni adımı (tekrar oynanırken yazılmaz).</summary>
        private void Step(int n, string name)
        {
            if (!Replaying) _ftue.Step(n, name);
        }

        private void SetWave(int k) =>
            HudScreen.WaveTextOverride = Loc.F("{0}  ·  Wave {1}/{2}", Loc.F("Level {0}", 1), k, 3);

        private void OnLevelStarted(LevelRef r, int tier)
        {
            if (_phase != Phase.Off) Abort();
            if (Due()) Begin();
            else if (_replayRequested) { _replayRequested = false; if (_run != null) _run.Practice = false; }
        }

        private void OnStateChanged(RunState s)
        {
            if (s != RunState.Playing && _phase != Phase.Off) Abort();
        }

        // ------------------------------------------------------------------ kurulum

        private void Begin()
        {
            if (_waves == null || _thrower == null || _enemies == null || _overlay == null) return;
            var lv = _run.Level;
            _robot = lv != null ? lv.introEnemy : null;
            if (_robot == null && lv != null)
            {
                var roster = lv.RosterFor(1);
                if (roster != null && roster.Length > 0) _robot = roster[0].enemy;
            }
            if (_robot == null) { _replayRequested = false; _run.Practice = false; return; }   // düşman yoksa eğitim yok, Level 1 eskisi gibi
            Replaying = _replayRequested;
            _replayRequested = false;

            _waves.Running = false;   // Level 1'in geri sayımı eğitim bitince başlar
            EffectRunner.AllowOutsideWave = true;    // 74: bomba vb. eğitimde de patlasın
            DieImpactSystem.Ignore = IgnoreImpact;   // 74: kısa atışta yalnız yüz öldürür
            HudScreen.IntroHold = true;
            SetWave(1);   // 75 (#6): eğitim Level 1'in kendisi
            _prevSiege = _enemies.SiegeDamageScale;
            _prevSpeed = _enemies.SpeedMultiplier;
            _prevHp = _enemies.HpMultiplier;
            _enemies.SiegeDamageScale = 0f;
            _enemies.SetModifiers(_prevSpeed, _prevHp * RobotHpScale);
            _prevCount = _thrower.Count;
            if (_thrower.Count != 1) _thrower.SetCount(1);
            _poolRead = false;
            FillFaces();
            _thrower.ThrowFilter = Filter;
            _thrower.TapReleased += OnTap;
            _die = _thrower.Dice.Count > 0 ? _thrower.Dice[0] : null;
            if (_die != null) { _die.Launched += OnLaunched; _die.Locked += OnLocked; _hooked = true; }
            Taps = LongRejects = AimRejects = ShortRejects = Misses = 0;
            _mine.Clear();
            _holdZ.Clear();
            _startAt = Time.time;
            _nextStepAt = -1f;
            _afterWait = Phase.ShortIntro;   // 75 (#6): Steady önce
            _group = 0;
            _firstPull = false;
            BuildUi();
            HidePause(true);
            _overlay.SetMission(null, null);
            SetPhase(Phase.Wait);
            Step(20, "training_start");
            Debug.Log("[TRAINING] begin" + (Replaying ? " (replay)" : ""));
        }

        /// <summary>Eğitim ayarlarını geri alır (iptal ya da bitiş).</summary>
        private void Restore()
        {
            EffectRunner.AllowOutsideWave = false;   // 74
            if (DieImpactSystem.Ignore == (System.Predicate<Enemy>)IgnoreImpact) DieImpactSystem.Ignore = null;
            HudScreen.IntroHold = false;
            HudScreen.WaveTextOverride = null;
            if (Mathf.Approximately(Time.timeScale, SlowScale)) Time.timeScale = 1f;
            _slowUntil = -1f;
            if (_enemies != null)
            {
                foreach (var e in _mine)
                {
                    if (e == null) continue;
                    e.PoseHold = false;
                    if (e.IsAlive) _enemies.Despawn(e);
                }
                _enemies.SiegeDamageScale = _prevSiege;
                _enemies.SetModifiers(_prevSpeed, _prevHp);
                _enemies.SetPace(1f);
            }
            _mine.Clear();
            _holdZ.Clear();
            RestoreFaces();
            if (_thrower != null)
            {
                _thrower.ThrowFilter = null;
                _thrower.TapReleased -= OnTap;
                if (_thrower.Count != _prevCount) _thrower.SetCount(_prevCount);
            }
            if (_hooked && _die != null) { _die.Launched -= OnLaunched; _die.Locked -= OnLocked; }
            _hooked = false;
            HideHand();
            if (_overlay != null) _overlay.SetMission(null, null);
            HidePause(false);
            DestroyUi();
        }

        private void Abort()
        {
            Debug.Log("[TRAINING] aborted at " + _phase);
            Restore();
            if (_waves != null) _waves.Running = !Replaying;
            _phase = Phase.Off;
            Replaying = false;   // RunController.Practice menüye dönüşte kapanır
        }

        private void Finish()
        {
            Restore();
            if (OverdriveSystem.Main != null) OverdriveSystem.Main.ResetBar();   // 75: sonraki koşu boş çubukla ve ilk eşikle başlar
            if (_castle != null) _castle.ResetHp();
            _phase = Phase.Off;
            bool replay = Replaying;
            Replaying = false;
            // 75 (#6): eğitim Level 1'in kendisi: bitince Level 1 kazanılmış olur (özet, kristal, yıldız); tekrar oynanırken menü
            if (replay) { Debug.Log("[TRAINING] replay finished"); _run.ToMenu(); return; }
            Debug.Log("[TRAINING] finished: Level 1 cleared");
            _run.WinTraining();
        }

        private void SetPhase(Phase p)
        {
            _phase = p;
            _phaseAt = Time.time;
        }

        // ------------------------------------------------------------------ kare

        private void Update()
        {
            if (_phase == Phase.Off) return;
            if (_run == null || _run.State != RunState.Playing) return;
            // eğitim tek zarla: el sayısı koşu başında sonradan kurulduysa yeniden 1 (zarlar eldeyken)
            if (_thrower.Count != 1 && _thrower.AllInHand && !_thrower.IsAiming) { _prevCount = _thrower.Count; _thrower.SetCount(1); }
            FillFaces();
            HoldRobots();
            UpdateSlow();
            UpdateText();
            switch (_phase)
            {
                case Phase.Wait:
                    SetDim(0f);
                    if (PrivacyScreen.Blocking || PrivacyScreen.Showing || UiCover.Covered || Time.timeScale <= 0f) return;
                    if (_die == null || _die.State != DieState.Held) return;
                    if (_nextStepAt >= 0f && Time.time < _nextStepAt) return;   // adım arası: "TAMAM" okunsun
                    _nextStepAt = -1f;
                    if (_afterWait == Phase.LongIntro) StartLong();
                    else if (_afterWait == Phase.ShortIntro) StartShort();
                    else if (_afterWait == Phase.Complete) Complete();
                    else if (_afterWait == Phase.OdIntro) StartOverdriveLesson();
                    else if (_afterWait == Phase.Free) StartFree();
                    break;
                case Phase.LongIntro:
                case Phase.ShortIntro:
                    SetDim(0f);
                    if (AllPosed()) BeginAim(_phase == Phase.LongIntro ? Phase.Long : Phase.Short);
                    break;
                case Phase.Long:
                    if (RestartIfEmpty()) break;
                    UpdateAim(LongHandPower, true);
                    break;
                case Phase.Short:
                    if (RestartIfEmpty()) break;
                    if (!_posed && _die != null && _die.State == DieState.Held && !_thrower.IsAiming) _posed = PoseLessonFace();
                    UpdateAim(_thrower.SteadyLimitOf(0) * ShortHandOfSteady, false);
                    break;
                case Phase.OdIntro:
                    SetDim(0f);
                    if (AllPosed())
                    {
                        if (OverdriveSystem.Main != null && !OverdriveSystem.Main.Ready) OverdriveSystem.Main.AddFraction(1f, Vector3.zero);
                        BeginAim(Phase.Od);
                    }
                    break;
                case Phase.Od:
                    if (RestartIfEmpty()) break;
                    UpdateAim(LongHandPower, true);
                    break;
                case Phase.LongEval:
                case Phase.ShortEval:
                case Phase.OdEval:
                    SetDim(0f);
                    HideHand();
                    WatchFirstHit();
                    UpdateEval();
                    break;
                case Phase.Free:
                    SetDim(0f);
                    HideHand();
                    UpdateFree();
                    break;
                case Phase.Complete:
                    SetDim(0f);
                    if (Time.time - _phaseAt >= CompleteSeconds) { ShowText(null); SetPhase(Phase.Consent); }
                    break;
                case Phase.Consent:
                    // PrivacyScreen soruları ConsentWindow açıkken ~1,2 sn sonra açar; cevap gerekmiyorsa Pending hiç olmaz
                    if (PrivacyScreen.Showing || PrivacyScreen.Pending) return;
                    if (Time.unscaledTime < _consentCheckAt && !Replaying) return;
                    Finish();
                    break;
            }
            if (_focus != null) _focus.Tick();
        }

        /// <summary>Eğitim robotları donacakları çizgiye gelince durur (animasyon da); serbest dalgada yürürler.</summary>
        private void HoldRobots()
        {
            if (_phase == Phase.Free || _phase == Phase.Complete || _phase == Phase.Consent) return;
            foreach (var e in _mine)
            {
                if (e == null || !e.IsAlive) continue;
                if (!_holdZ.TryGetValue(e, out float z)) continue;
                if (e.PoseHold || e.Position.z <= z)
                {
                    e.HoldTimer = Mathf.Max(e.HoldTimer, 0.5f);
                    e.PoseHold = true;
                }
            }
        }

        private bool AllPosed()
        {
            foreach (var e in _mine) if (e != null && e.IsAlive && !e.PoseHold) return false;
            return true;
        }

        // ------------------------------------------------------------------ 1: uzun atış

        private void StartLong()
        {
            // 75 (#6): robotlar yürümeden yerinde belirir; 2. grup (uygulama) biraz yana kayık
            float x = _die.Body.position.x + (_group == 0 ? 0f : (Random.value < 0.5f ? -1.4f : 1.4f));
            CancelLingering();
            foreach (float z in new[] { 10.5f, 13f, 15.5f }) Spawn(new Vector3(x, 0f, z), false, true);
            if (_group == 0)
            {
                SetWave(2);
                Commander(Loc.T("Far away, the die rolls. Any face can come!"));
            }
            SetPhase(Phase.LongIntro);
        }

        // ------------------------------------------------------------------ 2: kısa atış

        private void StartShort()
        {
            float limit = _thrower.SteadyLimitOf(0);
            Vector3 start = _die.Body.position;
            float baseZ = start.z + 4.5f;
            if (_guide != null && _guide.Predict(start, _thrower.LaunchVelocity(Vector3.forward, limit * ShortHandOfSteady), out var contact, out _))
                baseZ = contact.z + 1.2f;
            float x = start.x;
            // 75 (#6): 3 robot, yerinde belirir (Plasma / Chain Lightning hepsini alır)
            var offs = new[] { new Vector2(0f, 0f), new Vector2(-1.0f, 0.5f), new Vector2(1.0f, 0.5f) };
            CancelLingering();
            foreach (var o in offs) Spawn(new Vector3(x + o.x, 0f, baseZ + o.y), false, true);
            _posed = false;
            if (_group == 0) Commander(Loc.T("Robots are landing on our moon! Stop them before they reach the Core."));
            SetPhase(Phase.ShortIntro);
        }

        // ------------------------------------------------------------------ 2b: Overdrive (75, 2.0)

        /// <summary>Kısa atıştan sonra: zarın önünde, orta mesafede kalabalık bir grup (7 robot) donar; çubuk doldurulur, sıradaki
        /// atış (uzun ya da kısa) yörünge saldırısını çağırır. İlk dakikadaki garantili büyük an.</summary>
        private void StartOverdriveLesson()
        {
            Vector3 start = _die.Body.position;
            float x = start.x, z = start.z + 10.5f;
            var offs = new[] { new Vector2(0f, 0f), new Vector2(-1.3f, 0.4f), new Vector2(1.3f, 0.4f), new Vector2(-0.7f, 1.5f),
                               new Vector2(0.7f, 1.5f), new Vector2(-1.6f, 2.4f), new Vector2(1.6f, 2.4f) };
            CancelLingering();
            foreach (var o in offs) Spawn(new Vector3(x + o.x, 0f, z + o.y), true);
            Commander(Loc.T("The mothership is in orbit. When the bar is full, call it down!"));
            SetPhase(Phase.OdIntro);
        }

        /// <summary>Robotlar dondu: karartma, el, yazı.</summary>
        private void BeginAim(Phase p)
        {
            _aimHintShown = false;
            bool practice = _group > 0;
            _instruction = p == Phase.Long ? (practice ? Loc.T("Again, far away!") : Loc.T("Pull down far, then release."))
                         : p == Phase.Od ? Loc.T("OVERDRIVE READY! Throw: the mothership strikes.")
                         : practice ? Loc.T("Again! A different face.") : Loc.T("Pull down a little, then release.");
            ShowText(_instruction);
            _handAfter = practice ? Time.unscaledTime + PracticeHandDelay : -1f;   // uygulamada el yok (hareketsizlik / hata olursa gelir)
            SetPhase(p);
        }

        /// <summary>Adım 19: A zarının ilk iki Blank yüzüne Cryo Nova ve Fusion Bomb (zar elde, nişan yokken). Yüzler sonradan
        /// başlangıç düzenine dönerse yeniden konur. Eski yüzler <see cref="RestoreFaces"/> için saklanır.</summary>
        private void FillFaces()
        {
            if (_thrower == null || _thrower.IsAiming || !_thrower.AllInHand) return;
            var faces = _thrower.FacesAt(0);
            if (faces == null) return;
            if (!_poolRead)
            {
                _poolRead = true;
                _frost = _bomb = null;
                var draft = FindFirstObjectByType<DraftController>();
                var pool = draft != null && draft.Config != null ? draft.Config.pool : null;
                if (pool != null)
                    foreach (var f in pool)
                    {
                        if (_frost == null && f is FrostNovaFace) _frost = f;
                        else if (_bomb == null && f is BombFuseFace) _bomb = f;
                    }
            }
            if (_frost == null && _bomb == null) return;
            bool hasFrost = _frost == null || Has(faces, _frost), hasBomb = _bomb == null || Has(faces, _bomb);
            if (faces == _filled && (hasFrost || hasBomb)) return;   // zaten dolu
            if (faces != _filled || _origFace == null)
            {
                _origFace = new FaceConfig[DieFaces.SlotCount];
                _origLevel = new int[DieFaces.SlotCount];
                for (int s = 0; s < DieFaces.SlotCount; s++) { _origFace[s] = faces.Face(s); _origLevel[s] = faces.Slot(s).level; }
            }
            _filled = faces;
            var add = new List<FaceConfig>(2);
            if (!hasFrost) add.Add(_frost);
            if (!hasBomb) add.Add(_bomb);
            int q = 0, blanks = 0;
            for (int s = 0; s < DieFaces.SlotCount; s++) if (faces.Face(s) is BlankFace) blanks++;
            for (int s = 0; s < DieFaces.SlotCount && q < add.Count && blanks > 1; s++)
                if (faces.Face(s) is BlankFace) { faces.SetSlot(s, add[q++], 1); blanks--; }
            var names = new System.Text.StringBuilder();
            for (int s = 0; s < DieFaces.SlotCount; s++) names.Append(s > 0 ? ", " : "").Append(faces.NameOf(s));
            Debug.Log("[TRAINING] die faces: " + names);
        }

        private static bool Has(DieFaces faces, FaceConfig f)
        {
            for (int s = 0; s < DieFaces.SlotCount; s++) if (faces.Face(s) == f) return true;
            return false;
        }

        /// <summary>Adım 19: eğitimden önceki yüzler (bitiş / iptal).</summary>
        private void RestoreFaces()
        {
            if (_filled != null && _origFace != null)
                for (int s = 0; s < DieFaces.SlotCount; s++)
                    if (_filled.Face(s) != _origFace[s]) _filled.SetSlot(s, _origFace[s], _origLevel[s]);
            _filled = null;
            _origFace = null;
            _origLevel = null;
        }

        /// <summary>A zarının elde üst yüzü Plasma Blast (kısa çekişte bu yüz gelir; dürüst fizik). Atıştan sonra yeniden.
        /// 75 (#6): uygulama grubunda Chain Lightning (başka yüz; "Steady'de yüzü sen seçersin").</summary>
        private bool PoseLessonFace()
        {
            _lessonFaceOk = false;
            var faces = _thrower.FacesAt(0);
            if (faces == null) return true;
            for (int s = 0; s < DieFaces.SlotCount; s++)
                if (_group == 0 ? faces.Face(s) is FireballFace : faces.Face(s) is ChainLightningFace)
                { _lessonFaceOk = true; return _thrower.PoseTopFace(0, s); }
            for (int s = 0; s < DieFaces.SlotCount; s++)
                if (faces.Face(s) is FireballFace) { _lessonFaceOk = true; return _thrower.PoseTopFace(0, s); }
            return true;   // Plasma yoksa (tekrar oynayan oyuncunun zarı değişmiş olabilir) yüz neyse o; çarpma da öldürür
        }

        /// <summary>Nişan beklenirken: karartma + delikler + el + iz; nişan alınırken karartma azalır, el / iz kalkar.</summary>
        private void UpdateAim(float handPower, bool fromMiddle)
        {
            bool aiming = _thrower.IsAiming;
            bool ready = _die != null && _die.State == DieState.Held && !_thrower.InputLocked;
            SetDim(!ready ? 0f : aiming ? DimAiming : DimAlpha);
            if (_focus == null) return;
            _focus.Holes.Clear();
            var d = _overlay.World(_die.Body.position);
            if (d.HasValue) _focus.Holes.Add(new Vector3(d.Value.x, d.Value.y, 120f));
            Vector3 ring;
            if (TargetCircle(out ring))
            {
                _focus.Holes.Add(ring);
                _focus.Ring = ring;
            }
            else _focus.Ring = Vector3.zero;
            if (aiming)
            {
                HideHand();
                _focus.TrailOn = false;
                // kısa çekişte oyunun nişan halkasının ortasındaki simge gelecek yüz
                if (_phase == Phase.Short && !_aimHintShown && _thrower.AimSteady)
                {
                    _aimHintShown = true;
                    ShowText(Loc.T("The icon in the ring is the face you'll get."));
                }
                return;
            }
            if (_aimHintShown && _text != null && _text.text != _instruction && _textRevertAt < 0f) ShowText(_instruction);
            if (!ready) { HideHand(); _focus.TrailOn = false; return; }
            if (_handAfter > 0f && Time.unscaledTime < _handAfter) { HideHand(); _focus.TrailOn = false; SetDim(0f); return; }   // 75 (#6)
            Vector2 from, to;
            if (HandPath(handPower, fromMiddle, out from, out to))
            {
                ShowHand(_phase == Phase.Long || _phase == Phase.Od ? "train-long" : "train-short", from, to);
                _focus.TrailFrom = from;
                _focus.TrailTo = to;
                _focus.TrailOn = true;
            }
        }

        /// <summary>Hedef robotları kapsayan daire (katman pikseli: x, y, yarıçap).</summary>
        private bool TargetCircle(out Vector3 c)
        {
            c = Vector3.zero;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            int n = 0;
            foreach (var e in _mine)
            {
                if (e == null || !e.IsAlive) continue;
                var p = _overlay.World(e.Position + Vector3.up * 0.9f);
                if (!p.HasValue) continue;
                minX = Mathf.Min(minX, p.Value.x); maxX = Mathf.Max(maxX, p.Value.x);
                minY = Mathf.Min(minY, p.Value.y); maxY = Mathf.Max(maxY, p.Value.y);
                n++;
            }
            if (n == 0) return false;
            var center = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            float r = Mathf.Max(maxX - minX, maxY - minY) * 0.5f + 95f;
            c = new Vector3(center.x, center.y, r);
            return true;
        }

        // ------------------------------------------------------------------ değerlendirme

        private void OnLaunched(DieBody die)
        {
            _posed = false;
            _slowDone = false;
            _hitsAtLaunch = _impact != null ? _impact.HitsOf(die) : 0;
            if (!_firstPull && (_phase == Phase.Long || _phase == Phase.Short)) { _firstPull = true; Step(21, "training_first_pull"); }
            if (_phase == Phase.Long) SetPhase(Phase.LongEval);
            else if (_phase == Phase.Short) SetPhase(Phase.ShortEval);
            else if (_phase == Phase.Od) SetPhase(Phase.OdEval);
        }

        private void OnLocked(DieBody die, int face)
        {
            if (_phase == Phase.ShortEval) StartSlow();   // kısa atışta yüz (Plasma) patlarken
        }

        /// <summary>İlk çarpma anı (uzun atış). 74: ağır çekim kaldırıldı (geliştirici: "ilk attığımız zar laglı gibi gidiyor").</summary>
        private void WatchFirstHit()
        {
        }

        /// <summary>74: kısa atış adımında eğitim robotlarına zar çarpmaz (yalnız Plasma Blast öldürür).</summary>
        private bool IgnoreImpact(Enemy e) =>
            _lessonFaceOk && (_phase == Phase.ShortIntro || _phase == Phase.Short || _phase == Phase.ShortEval) && _mine.Contains(e);

        private void StartSlow()
        {
            if (_slowDone || Time.timeScale <= 0f) return;
            _slowDone = true;
            Time.timeScale = SlowScale;
            _slowUntil = Time.unscaledTime + SlowSeconds;
        }

        private void UpdateSlow()
        {
            if (_slowUntil < 0f || Time.unscaledTime < _slowUntil) return;
            _slowUntil = -1f;
            if (Mathf.Approximately(Time.timeScale, SlowScale)) Time.timeScale = 1f;   // duraklatma / rıza açtıysa dokunma
        }

        private void UpdateEval()
        {
            if (_die == null) return;
            bool still = _die.State == DieState.Settled || _die.State == DieState.Held;
            if (!still) { _settledAt = -1f; return; }
            if (_settledAt < 0f) _settledAt = Time.time;
            if (Time.time - _settledAt < EvalDelay) return;
            _settledAt = -1f;
            int alive = TrainingRobotsAlive, total = _mine.Count;
            int killed = total - alive;
            if (_phase == Phase.OdEval)
            {
                // yörünge saldırısı bitene kadar bekle; saldırı her zaman sayılır (robot kalırsa serbest dalgada ölür)
                if (OverdriveSystem.Main != null && (OverdriveSystem.Main.Striking || OverdriveSystem.Main.Armed)) return;
                Step(26, "training_overdrive_done");
                Success(Loc.T("Defeat robots to fill the bar again."));
                // kalan robotlar (varsa) serbest dalgaya katılır: yürür, serbest dalga onlar da ölünce biter
                foreach (var e in _mine) if (e != null && e.IsAlive) e.PoseHold = false;
                _holdZ.Clear();
                _nextStepAt = Time.time + NextStepDelay;
                _afterWait = Phase.Free;
                SetPhase(Phase.Wait);
                return;
            }
            // 75 (#6): isabet = başarı (en az bir robot); ıskada robotlar yerinde kalır, ders baştan kurulmaz
            bool longStep = _phase == Phase.LongEval;
            if (killed >= 1)
            {
                bool last = _group + 1 >= GroupsPerLesson;
                if (longStep)
                {
                    if (last) Step(22, "training_long_done");
                    Success(last ? Loc.T("Long pull: the die flies far and the face is random.") : Loc.T("Good shot!"));
                }
                else
                {
                    if (last) Step(23, "training_short_done");
                    Success(last ? Loc.T("Short pull: the top face stays the same.") : Loc.T("Good shot!"));
                }
                ClearMine();
                _nextStepAt = Time.time + NextStepDelay;
                if (!last) { _group++; _afterWait = longStep ? Phase.LongIntro : Phase.ShortIntro; }
                else { _group = 0; _afterWait = longStep ? Phase.Free : Phase.LongIntro; }   // Steady → Wild → kalabalık + Overdrive
                SetPhase(Phase.Wait);
            }
            else
            {
                Misses++;
                _handAfter = -1f;   // ıskadan sonra el yeniden
                Error(longStep ? Loc.T("Aim at the robots: pull straight down.") : Loc.T("Throw near the robots with a short pull."));
                SetPhase(longStep ? Phase.Long : Phase.Short);
            }
        }

        // ------------------------------------------------------------------ 3: serbest dalga

        /// <summary>
        /// 75 (#6): Dalga 3 · kalabalık + Overdrive. Çubuk %75 dolu başlar; oyuncunun kendi öldürmeleri doldurur ("öldürmek çubuğu
        /// doldurur" kendiliğinden öğrenilir); dolunca talimat "OVERDRIVE READY", sıradaki atış yörünge saldırısı. Saldırı olmadan
        /// dalga bitmez: robotlar bittiğinde saldırı yoksa bir küme daha gelir (çubuk dolu değilse doldurulur).
        /// </summary>
        private void StartFree()
        {
            SetWave(3);
            _instruction = Loc.T("Now you! Stop the robots.");
            ShowText(_instruction);
            Commander(Loc.T("The mothership is in orbit. When the bar is full, call it down!"));
            _crowdLeft = RemoteConfig.FtueCrowdPulses(CrowdPulses);   // 75 (1.11): uzak ayar
            _crowdExtra = 0;
            _nextCrowd = Time.time + 0.4f;
            _readyShown = _strikeShown = false;
            var od = OverdriveSystem.Main;
            _firedAtFree = od != null ? od.Fired : 0;
            _enemies.SetPace(0.85f);
            SetPhase(Phase.Free);   // OverdriveOn: Free'de açık
            if (od != null && !od.Ready) od.AddFraction(RemoteConfig.FtueOdPrefill(OdPrefill), Vector3.zero);   // 75 (1.11): uzak ayar
        }

        private void SpawnCrowd()
        {
            float cx = Random.Range(-1.6f, 1.6f), cz = Random.Range(14f, 17f);
            for (int i = 0; i < CrowdSize; i++)
                Spawn(new Vector3(cx + Random.Range(-1.5f, 1.5f), 0f, cz + Random.Range(-1.2f, 1.2f)), false);
        }

        private void UpdateFree()
        {
            var od = OverdriveSystem.Main;
            bool fired = od == null || od.Fired > _firedAtFree;
            if (_crowdLeft > 0 && Time.time >= _nextCrowd)
            {
                _crowdLeft--;
                _nextCrowd = Time.time + CrowdInterval;
                SpawnCrowd();
            }
            if (od != null && od.Ready && !fired && !_readyShown)
            {
                _readyShown = true;
                _instruction = Loc.T("OVERDRIVE READY! Throw: the mothership strikes.");
                ShowText(_instruction, TextGood);
            }
            if (fired && !_strikeShown)
            {
                _strikeShown = true;
                Step(26, "training_overdrive_done");
                _instruction = Loc.T("Defeat robots to fill the bar again.");
                ShowText(_instruction);
            }
            if (_crowdLeft > 0 || TrainingRobotsAlive > 0) return;
            if (fired && (od == null || !od.Striking)) { Complete(); return; }
            if (od != null && (od.Striking || od.Armed)) return;
            // saldırı olmadan dalga bitmesin: bir küme daha (en çok 3), çubuk dolu değilse doldurulur
            if (_crowdExtra >= 3) { Complete(); return; }
            _crowdExtra++;
            if (od != null && !od.Ready) od.AddFraction(1f, Vector3.zero);
            SpawnCrowd();
        }

        // ------------------------------------------------------------------ bitiş

        private void Complete()
        {
            Success(Loc.T("Training complete!"));
            Commander(Loc.T("Well done, Cadet. The Core is yours to defend."));
            if (!Replaying)
            {
                Step(24, "training_free_done");
                Step(25, "training_done");
                Analytics.Event("training_summary", "taps", Taps, "long_rejects", LongRejects, "aim_rejects", AimRejects, "short_rejects", ShortRejects,
                                "misses", Misses, "seconds", Mathf.RoundToInt(Time.time - _startAt));
                // Level 1'in eski dersleri (artık eğitimde): görülmüş. Kart dersi (LessonPlace) Level 2'de (75 #6), işaretlenmez.
                foreach (var id in new[] { FtueSystem.LessonThrow, FtueSystem.BriefSeen, FtueSystem.CardSteady, FtueSystem.MissionL1,
                                           FtueSystem.LessonFar, FtueSystem.LessonWild, FtueSystem.TipLongPull })
                    _ftue.Mark(id, false);
                _ftue.Mark(TrainingDone);
            }
            // PrivacyScreen'in 1,2 sn'lik oturma süresi; 75 (1.7d): rıza başta cevaplandıysa (2.0'da hep) bekleme yok
            _consentCheckAt = Time.unscaledTime + (ConsentAnswered ? 0f : CompleteSeconds + 1.6f);
            SetPhase(Phase.Complete);
            Debug.Log(string.Format("[TRAINING] complete: taps {0}, long rejects {1}, aim rejects {5}, short rejects {2}, misses {3}, {4:0} s",
                                    Taps, LongRejects, ShortRejects, Misses, Time.time - _startAt, AimRejects));
        }

        // ------------------------------------------------------------------ girdi

        private bool Filter(int die, float power)
        {
            bool steady = _thrower.IsSteady(die, power);
            if (_phase == Phase.Long && steady)
            {
                LongRejects++;
                _handAfter = -1f;
                Error(Loc.T("Pull further down for a long throw."));
                return false;
            }
            if (_phase == Phase.Long && !AimsAtColumn())
            {
                AimRejects++;   // 73: sağa sola uzun atış uçmaz
                Error(Loc.T("Aim at the robots: pull straight down."));
                return false;
            }
            if (_phase == Phase.Short && !steady)
            {
                ShortRejects++;
                _handAfter = -1f;
                Error(Loc.T("Too far! Pull down just a little."));
                return false;
            }
            // giriş / değerlendirme / bekleme sırasında atış yok; serbest dalgada her atış
            return _phase == Phase.Long || _phase == Phase.Short || _phase == Phase.Od || _phase == Phase.Free;
        }

        /// <summary>73: nişan (zar atıcısının son yönü) robot sütununun ortasına <see cref="LongAimToleranceDeg"/> içinde mi
        /// (yatay düzlemde). Robot ya da zar yoksa engel olmaz.</summary>
        private bool AimsAtColumn()
        {
            if (_die == null) return true;
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var e in _mine) if (e != null && e.IsAlive) { sum += e.Position; n++; }
            if (n == 0) return true;
            Vector3 to = sum / n - _die.Body.position;
            to.y = 0f;
            Vector3 aim = _thrower.AimDirection;
            aim.y = 0f;
            if (to.sqrMagnitude < 1e-4f || aim.sqrMagnitude < 1e-4f) return true;
            return Vector3.Angle(aim, to) <= LongAimToleranceDeg;
        }

        private void OnTap(int die)
        {
            if (_phase != Phase.Long && _phase != Phase.Short) return;
            Taps++;
            _handAfter = -1f;   // 75 (#6): el yeniden
            Error(Loc.T("Hold your finger down, pull down, then release."));
        }

        // ------------------------------------------------------------------ yazı kutusu

        private void ShowText(string text, Color? color = null)
        {
            if (_box == null) return;
            if (string.IsNullOrEmpty(text)) { _box.style.display = DisplayStyle.None; return; }
            _text.text = text;
            _text.style.color = color ?? TextNormal;
            _box.style.display = DisplayStyle.Flex;
            _textRevertAt = -1f;
        }

        /// <summary>75 (2.0): komutanın cümlesi (boş: gizli). Yazı kutusundan bağımsız; adım değişince yenisi gelir.</summary>
        private void Commander(string line)
        {
            if (_cmdrBox == null) return;
            if (string.IsNullOrEmpty(line)) { _cmdrBox.style.display = DisplayStyle.None; return; }
            _cmdrName.text = Loc.T("COMMANDER");
            _cmdrLine.text = line;
            _cmdrBox.style.display = DisplayStyle.Flex;
        }

        /// <summary>Yanlış hareket: kırmızı, kısa sallanma, 2,5 sn sonra talimata döner.</summary>
        private void Error(string text)
        {
            ShowText(text, TextError);
            _textRevertAt = Time.unscaledTime + 2.5f;
            _shakeUntil = Time.unscaledTime + 0.35f;
        }

        private void Success(string text)
        {
            ShowText(text, TextGood);
            _textRevertAt = -1f;
            Sfx.Emit(SfxId.Star, 1.26f);
        }

        private void UpdateText()
        {
            if (_box == null) return;
            float now = Time.unscaledTime;
            if (_shakeUntil > now)
            {
                float k = (_shakeUntil - now) / 0.35f;
                _box.style.translate = new Translate(Mathf.Sin(now * 60f) * 14f * k, 0f);
            }
            else if (_shakeUntil > 0f)
            {
                _shakeUntil = -1f;
                _box.style.translate = new Translate(0f, 0f);
            }
            if (_textRevertAt > 0f && now >= _textRevertAt)
            {
                _textRevertAt = -1f;
                if (_phase == Phase.Long || _phase == Phase.Short || _phase == Phase.Od || _phase == Phase.Free) ShowText(_instruction);
            }
        }

        // ------------------------------------------------------------------ arayüz

        private VisualElement Layer()
        {
            var doc = _overlay != null ? _overlay.GetComponent<UIDocument>() : null;
            var root = doc != null ? doc.rootVisualElement : null;
            return root != null ? (root.Q("ftue-layer") ?? root) : null;
        }

        private void BuildUi()
        {
            DestroyUi();
            var layer = Layer();
            if (layer == null) return;
            _focus = new Focus { name = "training-focus", pickingMode = PickingMode.Ignore };
            _focus.style.position = Position.Absolute;
            _focus.style.left = 0; _focus.style.top = 0; _focus.style.right = 0; _focus.style.bottom = 0;
            layer.Insert(0, _focus);   // el ve işaretlerin altında

            _box = new VisualElement { name = "training-box", pickingMode = PickingMode.Ignore };
            _box.style.position = Position.Absolute;
            _box.style.left = Length.Percent(6f);
            _box.style.right = Length.Percent(6f);
            _box.style.top = Mathf.Max(260f, HudScreen.StripBottom + 30f);
            _box.style.backgroundColor = new Color(0.03f, 0.04f, 0.09f, 0.88f);
            float r = 26f;
            _box.style.borderTopLeftRadius = r; _box.style.borderTopRightRadius = r;
            _box.style.borderBottomLeftRadius = r; _box.style.borderBottomRightRadius = r;
            var edge = new Color(1f, 1f, 1f, 0.22f);
            _box.style.borderLeftWidth = 3; _box.style.borderRightWidth = 3; _box.style.borderTopWidth = 3; _box.style.borderBottomWidth = 3;
            _box.style.borderLeftColor = edge; _box.style.borderRightColor = edge; _box.style.borderTopColor = edge; _box.style.borderBottomColor = edge;
            _box.style.paddingLeft = 34; _box.style.paddingRight = 34; _box.style.paddingTop = 24; _box.style.paddingBottom = 24;
            _text = new Label { pickingMode = PickingMode.Ignore };
            _text.style.fontSize = 46;
            _text.style.whiteSpace = WhiteSpace.Normal;
            _text.style.unityTextAlign = TextAnchor.MiddleCenter;
            _text.style.unityFontStyleAndWeight = FontStyle.Bold;
            _text.style.color = TextNormal;
            _box.Add(_text);
            _box.style.display = DisplayStyle.None;

            // 75 (2.0, kısa komutan hikâyesi): yazı kutusunun üstünde komutanın tek cümlesi (adım değişince yenisi)
            // yazı kutusunun içinde, talimatın üstünde (ilk görselde ayrı kutu HUD'un can çubuğuna biniyordu)
            _cmdrBox = new VisualElement { name = "training-commander", pickingMode = PickingMode.Ignore };
            _cmdrBox.style.marginBottom = 16;
            _cmdrBox.style.paddingLeft = 26; _cmdrBox.style.paddingRight = 26; _cmdrBox.style.paddingTop = 12; _cmdrBox.style.paddingBottom = 12;
            _cmdrBox.style.backgroundColor = new Color(0.08f, 0.06f, 0.02f, 0.82f);
            var gold = new Color(1f, 0.74f, 0.2f, 0.9f);
            _cmdrBox.style.borderLeftWidth = 6; _cmdrBox.style.borderLeftColor = gold;
            _cmdrBox.style.borderTopLeftRadius = 10; _cmdrBox.style.borderTopRightRadius = 10;
            _cmdrBox.style.borderBottomLeftRadius = 10; _cmdrBox.style.borderBottomRightRadius = 10;
            _cmdrName = new Label { pickingMode = PickingMode.Ignore };
            _cmdrName.style.fontSize = 30;
            _cmdrName.style.unityFontStyleAndWeight = FontStyle.Bold;
            _cmdrName.style.color = gold;
            _cmdrLine = new Label { pickingMode = PickingMode.Ignore };
            _cmdrLine.style.fontSize = 36;
            _cmdrLine.style.whiteSpace = WhiteSpace.Normal;
            _cmdrLine.style.unityFontStyleAndWeight = FontStyle.Italic;
            _cmdrLine.style.color = new Color(1f, 0.95f, 0.85f, 1f);
            _cmdrBox.Add(_cmdrName);
            _cmdrBox.Add(_cmdrLine);
            _cmdrBox.style.display = DisplayStyle.None;
            _box.Insert(0, _cmdrBox);
            layer.Add(_box);   // en üstte
        }

        private void DestroyUi()
        {
            if (_focus != null) _focus.RemoveFromHierarchy();
            if (_box != null) _box.RemoveFromHierarchy();
            _focus = null;
            _box = null;
            _text = null;
            _cmdrBox = null;
        }

        private void SetDim(float alpha)
        {
            if (_focus != null) _focus.Target = alpha;
        }

        /// <summary>Duraklat düğmesi eğitimde gizli (az seçenek; PlaytestCloud).</summary>
        private void HidePause(bool hide)
        {
            if (_pauseButton == null)
            {
                var doc = _overlay != null ? _overlay.GetComponent<UIDocument>() : null;
                _pauseButton = doc != null ? doc.rootVisualElement.Q("hud-pause") : null;
                if (_pauseButton == null)
                    foreach (var d in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                        if (d.rootVisualElement != null && (_pauseButton = d.rootVisualElement.Q("hud-pause")) != null) break;
            }
            if (_pauseButton == null) return;
            _pauseButton.style.display = hide ? new StyleEnum<DisplayStyle>(DisplayStyle.None) : new StyleEnum<DisplayStyle>(StyleKeyword.Null);
        }

        // ------------------------------------------------------------------ yardımcılar

        /// <summary>walkIn: donacağı yerin ötesinden yürüyerek gelir (eski düzen). 75 (#6) pop: yerinde belirir ve hemen donar
        /// (erken atış penceresi kalmaz).</summary>
        private void Spawn(Vector3 hold, bool walkIn, bool pop = false)
        {
            var at = walkIn ? hold + Vector3.forward * WalkIn : hold;
            var e = _enemies.SpawnAt(_robot, at, 0f);
            if (e == null) return;
            e.PoseHold = pop;
            if (pop) e.HoldTimer = Mathf.Max(e.HoldTimer, 0.5f);
            _mine.Add(e);
            if (walkIn || pop) _holdZ[e] = hold.z;
        }

        /// <summary>
        /// 75 (2.0; "eğitimde takılma" incelemesi): önceki atıştan kalan etki (taret, lav, girdap …) yeni adımın robotlarını oyuncu
        /// atmadan öldürebiliyordu → adım hedefsiz kalıyordu (bot hiç atmıyordu: b75_A'daki takılma; insan için ders anlamsızdı).
        /// Adım başında kalan etkiler kesilir; yine de bütün robotlar atıştan önce ölürse adım baştan kurulur.
        /// </summary>
        private bool RestartIfEmpty()
        {
            if (TrainingRobotsAlive > 0 || _die == null || _die.State != DieState.Held || _thrower.IsAiming) return false;
            var p = _phase;
            Debug.Log("[TRAINING] robots gone before the throw at " + p + ": step restarted");
            ClearMine();
            HideHand();
            if (p == Phase.Long) StartLong();
            else if (p == Phase.Short) StartShort();
            else StartOverdriveLesson();
            return true;
        }

        /// <summary>75: adım başında önceki atışın süren etkileri kesilir (taret, lav, girdap, bomba).</summary>
        private void CancelLingering()
        {
            var fx = FindFirstObjectByType<EffectRunner>();
            if (fx != null) fx.CancelAll();
        }

        private void ClearMine()
        {
            foreach (var e in _mine)
            {
                if (e == null) continue;
                e.PoseHold = false;
                if (e.IsAlive) _enemies.Despawn(e);
            }
            _mine.Clear();
            _holdZ.Clear();
        }

        private bool HandPath(float power, bool fromMiddle, out Vector2 from, out Vector2 to)
        {
            from = to = Vector2.zero;
            var p = _overlay.World(_die.Body.position);
            if (!p.HasValue) return false;
            var size = _overlay.Size;
            from = fromMiddle && size.y > 0f ? new Vector2(p.Value.x, size.y * LongStartY) : p.Value;
            float px = DragPanelPx(power);
            float bottom = size.y > 0f ? size.y * 0.94f : float.MaxValue;
            to = new Vector2(from.x, Mathf.Min(bottom, from.y + px));
            return true;
        }

        private void ShowHand(string key, Vector2 from, Vector2 to)
        {
            _overlay.ShowDrag(key, () => from, () => to);
        }

        private void HideHand()
        {
            if (_overlay != null && _overlay.HandKey != null && _overlay.HandKey.StartsWith("train")) _overlay.HideHand();
        }

        /// <summary>Güç → çekiş (katman pikseli); FtueSystem'in ilk atış dersiyle aynı hesap.</summary>
        private float DragPanelPx(float power)
        {
            var cfg = _thrower.Config;
            if (cfg == null) return 120f;
            float t = Mathf.Pow(Mathf.Clamp01(power), 1f / Mathf.Max(0.05f, cfg.powerExponent));
            float cm = cfg.deadZoneCm + t * (cfg.maxDragCm - cfg.deadZoneCm);
            float dpi = Application.isEditor ? Screen.width / Mathf.Max(0.5f, cfg.editorPhoneWidthInches)
                : Screen.dpi > 1f ? Screen.dpi : cfg.fallbackDpi;
            return cm / 2.54f * dpi * _overlay.PanelPerScreenPixel;
        }

        // ------------------------------------------------------------------ karartma çizimi

        /// <summary>
        /// Ekranı karartır; delikler (zar, hedefler) açık kalır (çift-tek dolgu). Hedefin çevresinde nabız halkası, elin yolunda kesik iz.
        /// Dokunuş yakalamaz (zar atıcısı ekrandan okur).
        /// </summary>
        private class Focus : VisualElement
        {
            public float Alpha, Target;
            public readonly List<Vector3> Holes = new List<Vector3>();   // x, y, yarıçap (katman pikseli)
            public Vector3 Ring;
            public bool TrailOn;
            public Vector2 TrailFrom, TrailTo;
            private const int Seg = 40;

            public Focus()
            {
                generateVisualContent += Draw;
            }

            public void Tick()
            {
                Alpha = Mathf.MoveTowards(Alpha, Target, Time.unscaledDeltaTime * 2.4f);   // ~0,25 sn geçiş
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext mgc)
            {
                float w = contentRect.width, h = contentRect.height;
                if (w <= 0f || h <= 0f || Alpha <= 0.005f) return;
                var p = mgc.painter2D;
                p.fillColor = new Color(0f, 0f, 0.02f, Alpha);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, 0f));
                p.LineTo(new Vector2(w, 0f));
                p.LineTo(new Vector2(w, h));
                p.LineTo(new Vector2(0f, h));
                p.ClosePath();
                foreach (var c in Holes) Circle(p, c);
                p.Fill(FillRule.OddEven);

                float k = Mathf.Clamp01(Alpha / 0.6f);
                if (Ring.z > 0f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
                    p.strokeColor = new Color(1f, 0.82f, 0.3f, (0.55f + 0.45f * pulse) * k);
                    p.lineWidth = 6f;
                    p.BeginPath();
                    Circle(p, new Vector3(Ring.x, Ring.y, Ring.z + 6f * pulse));
                    p.Stroke();
                }
                if (TrailOn)
                {
                    p.strokeColor = new Color(1f, 1f, 1f, 0.75f * k);
                    p.lineWidth = 8f;
                    p.lineCap = LineCap.Round;
                    Vector2 d = TrailTo - TrailFrom;
                    float len = d.magnitude;
                    if (len > 1f)
                    {
                        Vector2 u = d / len;
                        p.BeginPath();
                        for (float s = 0f; s < len; s += 34f)
                        {
                            p.MoveTo(TrailFrom + u * s);
                            p.LineTo(TrailFrom + u * Mathf.Min(len, s + 16f));
                        }
                        p.Stroke();
                    }
                }
            }

            private static void Circle(Painter2D p, Vector3 c)
            {
                p.MoveTo(new Vector2(c.x + c.z, c.y));
                for (int i = 1; i <= Seg; i++)
                {
                    float a = i * Mathf.PI * 2f / Seg;
                    p.LineTo(new Vector2(c.x + Mathf.Cos(a) * c.z, c.y + Mathf.Sin(a) * c.z));
                }
                p.ClosePath();
            }
        }
    }
}
