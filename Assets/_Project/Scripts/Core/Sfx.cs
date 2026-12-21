using System.Collections.Generic;
using UnityEngine;

namespace DiceSiege.Core
{
    /// <summary>
    /// Ses kimliği. None: ses yok (tariflerde, 13). <b>Sayılar kayıtlı</b> (FxCue.sound gibi alanlar int saklar): var olan
    /// kimliğin sayısı değişmez, yeni kimlik boş bir sayıya eklenir.
    /// 0–15: 10–14'ün geçici sesleri (çoğu artık 31'in özel kimliklerine taşındı; bankada yakın bir sese bağlı kalır).
    /// 100+: 31 (Design Session #31): zar, buff, yüzler, düşmanlar, barikat / Core, boss'lar, akış, draft / dükkan, arayüz.
    /// </summary>
    public enum SfxId
    {
        None = -1,
        Hit = 0, Kill = 1, Pickup = 2, Boom = 3, Zap = 4, Frost = 5, Whoosh = 6, ShieldUp = 7, Poof = 8, Tick = 9,
        Shot = 10, Hiss = 11, Bless = 12, Pop = 13, Coin = 14, Buy = 15,

        // zar
        DieThrow = 100, DieHitHard = 101, DieHitMedium = 102, DieHitLight = 103, DieWall = 104, DieDie = 105, DieSlide = 106,
        DieResult = 107, DieReturn = 108,
        // buff
        BuffPower = 120, BuffSticky = 121, BuffEcho = 122, BuffHeavy = 123,
        // yüzler
        PlasmaBlast = 140, ChainLightning = 141, ChainHit = 142, Shockwave = 143, CryoNova = 144, Glacier = 145, ShieldFace = 146,
        TurretDeploy = 147, TurretShot = 148, AcidCloud = 149, Vortex = 150, BombPlace = 151, BombTick = 152, BombExplode = 153,
        Twin = 154, Blessing = 155, Gold = 156, Eruption = 157, Levitate = 158, Gale = 159, BlankSpark = 160,
        // 38: 35'in yeni görsellerinin sesleri
        EruptionWarn = 161, LevitateHover = 162, LevitateLand = 163, GlacierArea = 164, GaleArea = 165,
        // düşmanlar
        EnemyDeath = 180, EnemyDeathBig = 181, ShieldBlock = 182, CrystalShieldBreak = 183, WardenShield = 184, Split = 185,
        CourierShot = 186, CourierImpact = 187, HoundBlast = 188, EnemyWarp = 189, EliteWarp = 190, VentEruption = 191,
        StormThunder = 192,   // 38: Storm Giant'ın şimşekleri (çevre)
        // barikat / Core
        BarrierHit = 200, ShieldAbsorb = 201, CoreHit = 202, CoreLow = 203, CoreDown = 204, ContinueRevive = 205,
        // boss
        BossArrive = 220, BossPhase = 221, BossDeath = 222, BossShed = 223, BossFreeze = 224, BossSwallow = 225, BossSpit = 226,
        BossShell = 227, BossShellBreak = 228, BossSteal = 229,
        // akış
        IntroCard = 240, CountTick = 241, WaveStart = 242, WaveClear = 243, BigWave = 244, FinalAssault = 245, Victory = 246,
        Defeat = 247, Star = 248, CrystalTick = 249, CrystalTotal = 250, Unlock = 251,
        // draft / dükkan
        DraftOpen = 270, CardPick = 271, CardPlace = 272, CardMerge = 273, Invalid = 274, Undo = 275, Confirm = 276, Skip = 277,
        ShopOpen = 278, NotEnough = 280,
        // arayüz
        UiClick = 300, UiBack = 301, UiTab = 302, UiOpen = 303, UiClose = 304, MarketBuy = 305, Locked = 306, HangarBuy = 307,
        Equip = 308, DailyClaim = 309, ChestOpen = 310, Select = 311, Callout = 312
    }

    /// <summary>Sesin kanalı (31): ayarlardaki düzeyler kanala göre; Music kanalındaki tek sesler (jingle) müziği kısar.</summary>
    public enum SoundGroup { Sfx, Ui, Music }

    /// <summary>
    /// Ses çalar (10'da geçici, 31'de gerçek sesler). Sesler <see cref="SoundBank"/>'te: kimlik başına klipler (her çalışta
    /// rastgele, art arda aynısı değil), düzey, perde aralığı, aynı anda en çok kaç tane, tekrar bekleme süresi, öncelik, kanal.
    /// Tek sesler 2D bir kaynak havuzundan çalar (doluysa önceliği düşük ve en eski olan kesilir); dünyadaki sesler ekrandaki
    /// x konumuna göre hafifçe sağa / sola kayar. Döngüler (Steady kayması) ayrı küçük bir havuzda, düzeyi dışarıdan sürülür.
    /// Kanal düzeyleri (müzik / efekt) <see cref="AudioPrefs"/>'te. Erişim: sahnedeki örnek ya da <see cref="Main"/>.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        /// <summary>22'de bütün sesler kapatılmıştı; 31'de açık. True: hiçbir şey çalmaz (test / sessiz mod).</summary>
        public static bool Muted = false;

        /// <summary>Sahnedeki ses çalar (ilk açılan).</summary>
        public static Sfx Main { get; private set; }

        [SerializeField] private SoundBank bank;
        [Tooltip("Genel efekt düzeyi (kanal düzeyleri bununla çarpılır).")]
        [SerializeField, Range(0f, 1f)] private float volume = 1f;
        [Tooltip("Tek sesler için kaynak sayısı (Unity'nin gerçek ses sınırı 32; müzik ve döngüler ayrıca).")]
        [SerializeField, Min(4)] private int voices = 20;
        [SerializeField, Min(1)] private int loopVoices = 4;
        [Tooltip("Dünyadaki seslerin sağ / sol kayması (0: hep ortada, 1: ekran kenarında tam yanda).")]
        [SerializeField, Range(0f, 1f)] private float panWidth = 0.45f;
        [SerializeField] private Camera cam;
        [SerializeField] private bool logPlays;

        private class Voice
        {
            public AudioSource Source;
            public SfxId Id = SfxId.None;
            public int Priority;
            public float StartedAt;
            public float EndsAt;
        }

        private class Loop
        {
            public AudioSource Source;
            public SfxId Id = SfxId.None;
            public int Handle;
            public float Volume;   // tanımın düzeyi × kanal
        }

        private Voice[] _voices;
        private Loop[] _loops;
        private readonly Dictionary<SfxId, SoundDef> _defs = new Dictionary<SfxId, SoundDef>();
        private readonly Dictionary<SfxId, float> _last = new Dictionary<SfxId, float>();
        private readonly Dictionary<SfxId, int> _lastClip = new Dictionary<SfxId, int>();
        private int _nextLoopHandle = 1;

        /// <summary>Test: çalınan tek ses sayısı (kimlik başına) ve toplam.</summary>
        public readonly Dictionary<SfxId, int> Played = new Dictionary<SfxId, int>();
        public int PlayedTotal { get; private set; }
        /// <summary>Test: bekleme ya da eş zamanlı sınır yüzünden yutulan.</summary>
        public int Skipped { get; private set; }
        /// <summary>Test: kesilen (havuz dolu).</summary>
        public int Stolen { get; private set; }
        /// <summary>Test (31, Adım 5): kimlik başına yutulan: [0] bekleme, [1] eş zamanlı sınır, [2] havuz dolu.</summary>
        public readonly Dictionary<SfxId, int[]> SkippedBy = new Dictionary<SfxId, int[]>();
        /// <summary>Test (31, Adım 5): kesilen sesin kimliği başına.</summary>
        public readonly Dictionary<SfxId, int> StolenBy = new Dictionary<SfxId, int>();

        private void Skip(SfxId id, int reason)
        {
            Skipped++;
            if (!SkippedBy.TryGetValue(id, out var a)) SkippedBy[id] = a = new int[3];
            a[reason]++;
        }
        /// <summary>Şu an çalan tek ses sayısı.</summary>
        public int Playing
        {
            get
            {
                int n = 0;
                if (_voices != null) foreach (var v in _voices) if (v.Source.isPlaying) n++;
                return n;
            }
        }
        /// <summary>Şu an çalan en yüksek tek ses sayısı (test).</summary>
        public int PeakPlaying { get; private set; }

        public SoundBank Bank => bank;

        /// <summary>Kanal düzeyi değişti / bir jingle çaldı (MusicPlayer müziği kısar: süre sn).</summary>
        public static event System.Action<float> JinglePlayed;

        private void Awake()
        {
            if (Main == null) Main = this;
            if (cam == null) cam = Camera.main;
            _voices = new Voice[voices];
            for (int i = 0; i < voices; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                _voices[i] = new Voice { Source = s };
            }
            _loops = new Loop[loopVoices];
            for (int i = 0; i < loopVoices; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.loop = true;
                _loops[i] = new Loop { Source = s };
            }
            Rebuild();
        }

        private void OnDestroy()
        {
            if (Main == this) Main = null;
        }

        /// <summary>Bankayı yeniden okur (düzenleme / test).</summary>
        public void Rebuild()
        {
            _defs.Clear();
            if (bank == null || bank.sounds == null) return;
            foreach (var d in bank.sounds)
                if (d != null && d.id != SfxId.None && d.clips != null && d.clips.Length > 0) _defs[d.id] = d;
        }

        public bool Has(SfxId id) => _defs.ContainsKey(id);

        // ------------------------------------------------------------------ statik kısayollar

        /// <summary>Ana ses çalardan çal (yoksa sessiz).</summary>
        public static void Emit(SfxId id, float pitch = 1f, float gain = 1f)
        {
            if (Main != null) Main.Play(id, pitch, gain);
        }

        /// <summary>Ana ses çalardan dünyadaki bir noktada çal (ekrandaki x'e göre sağ / sol).</summary>
        public static void EmitAt(SfxId id, Vector3 world, float pitch = 1f, float gain = 1f)
        {
            if (Main != null) Main.PlayAt(id, world, pitch, gain);
        }

        // ------------------------------------------------------------------ tek sesler

        /// <summary>Sesi çalar. pitch / gain tanımınkinin üstüne çarpılır. Çaldıysa true.</summary>
        public bool Play(SfxId id, float pitch = 1f, float gain = 1f) => PlayPanned(id, 0f, pitch, gain);

        /// <summary>Dünyadaki bir noktada çalar: ekrandaki x'e göre hafif sağ / sol.</summary>
        public bool PlayAt(SfxId id, Vector3 world, float pitch = 1f, float gain = 1f)
        {
            float pan = 0f;
            if (cam == null) cam = Camera.main;
            if (cam != null && panWidth > 0f)
            {
                var v = cam.WorldToViewportPoint(world);
                if (v.z > 0f) pan = Mathf.Clamp((v.x - 0.5f) * 2f, -1f, 1f) * panWidth;
            }
            return PlayPanned(id, pan, pitch, gain);
        }

        private bool PlayPanned(SfxId id, float pan, float pitch, float gain)
        {
            if (Muted || id == SfxId.None || _voices == null || !_defs.TryGetValue(id, out var d) || gain <= 0f) return false;
            float now = Time.unscaledTime;
            if (_last.TryGetValue(id, out float last) && now - last < d.cooldown)
            {
                Skip(id, 0);
                return false;
            }
            int same = 0;
            foreach (var v in _voices) if (v.Id == id && v.Source.isPlaying) same++;
            if (d.maxVoices > 0 && same >= d.maxVoices)
            {
                if (!d.stealOldest)
                {
                    Skip(id, 1);
                    return false;
                }
                Voice oldest = null;
                foreach (var v in _voices)
                    if (v.Id == id && v.Source.isPlaying && (oldest == null || v.StartedAt < oldest.StartedAt)) oldest = v;
                if (oldest != null) oldest.Source.Stop();
            }
            var voice = FreeVoice(d.priority);
            if (voice == null)
            {
                Skip(id, 2);
                return false;
            }
            var clip = PickClip(id, d);
            if (clip == null) return false;
            float p = Mathf.Max(0.05f, Random.Range(d.pitch.x, d.pitch.y) * pitch);
            var s = voice.Source;
            s.Stop();
            s.clip = clip;
            s.pitch = p;
            s.volume = Mathf.Clamp01(d.volume * gain * volume * AudioPrefs.GroupVolume(d.group));
            s.panStereo = d.group == SoundGroup.Sfx ? pan : 0f;
            s.ignoreListenerPause = d.group != SoundGroup.Sfx;   // duraklatma (AudioListener.pause) arayüzü / jingle'ı susturmasın
            s.priority = d.priority;
            s.Play();
            voice.Id = id;
            voice.Priority = d.priority;
            voice.StartedAt = now;
            voice.EndsAt = now + clip.length / p;
            _last[id] = now;
            Played.TryGetValue(id, out int c);
            Played[id] = c + 1;
            PlayedTotal++;
            int playing = Playing;
            if (playing > PeakPlaying) PeakPlaying = playing;
            if (d.group == SoundGroup.Music) JinglePlayed?.Invoke(clip.length / p);
            if (logPlays) Debug.Log("[SFX] " + id + " " + clip.name + " p" + p.ToString("0.00") + " v" + s.volume.ToString("0.00"));
            return true;
        }

        /// <summary>Boş kaynak; yoksa önceliği bundan önemsiz (sayısı büyük) ya da eşit olanların en eskisi kesilir.</summary>
        private Voice FreeVoice(int priority)
        {
            Voice steal = null;
            foreach (var v in _voices)
            {
                if (!v.Source.isPlaying) return v;
                if (v.Priority < priority) continue;   // daha önemli
                if (steal == null || v.Priority > steal.Priority || (v.Priority == steal.Priority && v.StartedAt < steal.StartedAt)) steal = v;
            }
            if (steal != null)
            {
                Stolen++;
                StolenBy.TryGetValue(steal.Id, out int c);
                StolenBy[steal.Id] = c + 1;
            }
            return steal;
        }

        private AudioClip PickClip(SfxId id, SoundDef d)
        {
            int n = d.clips.Length;
            if (n == 1) return d.clips[0];
            _lastClip.TryGetValue(id, out int prev);
            int i = Random.Range(0, n - 1);
            if (i >= prev) i++;   // art arda aynısı değil
            _lastClip[id] = i;
            return d.clips[i];
        }

        // ------------------------------------------------------------------ döngüler

        /// <summary>Döngüyü başlatır (düzey 0'dan); tanıtıcı döner (0: çalamadı). Düzeyi <see cref="SetLoop"/> sürer.</summary>
        public int StartLoop(SfxId id)
        {
            if (Muted || _loops == null || !_defs.TryGetValue(id, out var d)) return 0;
            foreach (var l in _loops)
            {
                if (l.Source.isPlaying) continue;
                l.Id = id;
                l.Handle = _nextLoopHandle++;
                l.Volume = d.volume * volume;
                l.Source.clip = PickClip(id, d);
                l.Source.volume = 0f;
                l.Source.pitch = 1f;
                l.Source.time = Random.Range(0f, l.Source.clip.length * 0.9f);
                l.Source.Play();
                return l.Handle;
            }
            return 0;
        }

        /// <summary>Döngünün düzeyi (0–1, tanımın düzeyiyle çarpılır) ve perdesi.</summary>
        public void SetLoop(int handle, float level, float pitch = 1f)
        {
            var l = FindLoop(handle);
            if (l == null) return;
            l.Source.volume = Mathf.Clamp01(level) * l.Volume * AudioPrefs.GroupVolume(SoundGroup.Sfx);
            l.Source.pitch = Mathf.Max(0.1f, pitch);
        }

        public void StopLoop(int handle)
        {
            var l = FindLoop(handle);
            if (l == null) return;
            l.Source.Stop();
            l.Handle = 0;
            l.Id = SfxId.None;
        }

        /// <summary>Bütün döngüleri durdurur (koşu bitti / menü).</summary>
        public void StopAllLoops()
        {
            if (_loops == null) return;
            foreach (var l in _loops)
            {
                l.Source.Stop();
                l.Handle = 0;
                l.Id = SfxId.None;
            }
        }

        public int LoopsPlaying
        {
            get
            {
                int n = 0;
                if (_loops != null) foreach (var l in _loops) if (l.Source.isPlaying) n++;
                return n;
            }
        }

        private Loop FindLoop(int handle)
        {
            if (handle == 0 || _loops == null) return null;
            foreach (var l in _loops) if (l.Handle == handle) return l;
            return null;
        }

        /// <summary>Test sayaçlarını sıfırlar.</summary>
        public void ResetStats()
        {
            Played.Clear();
            PlayedTotal = 0;
            Skipped = 0;
            Stolen = 0;
            PeakPlaying = 0;
            SkippedBy.Clear();
            StolenBy.Clear();
        }
    }

    /// <summary>Ses ayarları (31): kanal düzeyleri ve titreşim; cihazda saklanır, Ayarlar ekranından değişir (33).
    /// <para>33 (K3): <see cref="Music"/> / <see cref="Effects"/> kaydırıcının düzeyi (0–1); kaynağa giden kazanç düzeyin karesi
    /// (<see cref="MusicGain"/>, <see cref="GroupVolume"/>): doğrusal kazançta %50 kulağa neredeyse tam ses geliyordu. %100'de
    /// kazanç 1 (31'deki ses). Açılışta yüklenir (titreşim ayarı ilk sesten önce de geçerli).</para></summary>
    public static class AudioPrefs
    {
        private const string MusicKey = "audio.music", SfxKey = "audio.sfx", HapticsKey = "audio.haptics";
        private static bool _loaded;
        private static float _music = 1f, _sfx = 1f;

        /// <summary>Düzeyler ya da titreşim değişti.</summary>
        public static event System.Action Changed;

        // alan yeniden yüklenmeden Play'e girilirse PlayerPrefs yeniden okunsun
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _loaded = false;
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadOnStart() => Load();

        public static float Music
        {
            get { Load(); return _music; }
            set { Load(); _music = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, _music); Changed?.Invoke(); }
        }

        public static float Effects
        {
            get { Load(); return _sfx; }
            set { Load(); _sfx = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SfxKey, _sfx); Changed?.Invoke(); }
        }

        public static bool HapticsOn
        {
            get { Load(); return Haptics.Enabled; }
            set { Load(); Haptics.Enabled = value; PlayerPrefs.SetInt(HapticsKey, value ? 1 : 0); Changed?.Invoke(); }
        }

        /// <summary>Müzik kaynağına giden kazanç (düzey²).</summary>
        public static float MusicGain => Music * Music;

        /// <summary>Efekt / arayüz kaynağına giden kazanç (düzey²).</summary>
        public static float EffectsGain => Effects * Effects;

        public static float GroupVolume(SoundGroup g) => g == SoundGroup.Music ? MusicGain : EffectsGain;

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _music = PlayerPrefs.GetFloat(MusicKey, 1f);
            _sfx = PlayerPrefs.GetFloat(SfxKey, 1f);
            Haptics.Enabled = PlayerPrefs.GetInt(HapticsKey, 1) == 1;
        }
    }
}
