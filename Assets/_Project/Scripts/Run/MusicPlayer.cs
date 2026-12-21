using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Economy;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Run
{
    public enum MusicTrack { None, Menu, Game, Boss }

    /// <summary>
    /// Müzik (31, K4): menü, oyun (taban + davul katmanı), boss. Durumdan seçilir: menüde Menu, koşuda Game, boss dalgasında
    /// Boss, zafer / yenilgide sus (jingle çalar). Parçalar arası yumuşak geçiş. Oyun müziğinin davul katmanı tabanla aynı anda
    /// başlar (dsp zamanıyla), büyük dalga ve Final Assault'ta girer, hazırlıkta çıkar. Draft, dükkan, duraklatma ve Devam Et
    /// teklifinde müzik kısılır ve boğuklaşır (alçak geçiren filtre); jingle çalarken daha da kısılır. Düzey AudioPrefs.MusicGain (33: kaydırıcının karesi).
    /// 38: koşu sürerken gezegenin ortam sesi döngüsü (PlanetConfig.ambient) ayrı bir kaynakta, efekt düzeyiyle; müzikle aynı
    /// kısma ve boğuklaşma; gezegen değişince eskisi söner, yenisi açılır; menüde susar.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        [SerializeField] private RunController run;
        [SerializeField] private WaveSpawner waves;
        [SerializeField] private DraftController draft;
        [SerializeField] private ShopController shop;

        [Header("Parçalar")]
        [SerializeField] private AudioClip menu;
        [SerializeField] private AudioClip gameBase;
        [Tooltip("Oyun müziğinin davul katmanı (tabanla aynı uzunlukta).")]
        [SerializeField] private AudioClip gameLayer;
        [SerializeField] private AudioClip boss;

        [Header("Düzey")]
        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;
        [SerializeField, Range(0f, 1f)] private float menuVolume = 0.85f;
        [SerializeField] private float fadeSeconds = 1.2f;
        [SerializeField] private float layerFadeSeconds = 2f;
        [Header("Kısma")]
        [Tooltip("Draft / dükkan / duraklatma / Devam Et: düzey çarpanı.")]
        [SerializeField, Range(0f, 1f)] private float duckLevel = 0.45f;
        [Tooltip("Kısıkken alçak geçiren filtrenin kesimi (Hz).")]
        [SerializeField] private float duckCutoff = 900f;
        [Tooltip("Jingle çalarken düzey çarpanı.")]
        [SerializeField, Range(0f, 1f)] private float jingleLevel = 0.2f;
        [Header("Ortam sesi (38)")]
        [Tooltip("Ortam sesinin düzeyi (efekt kaydırıcısının karesiyle çarpılır).")]
        [SerializeField, Range(0f, 1f)] private float ambientVolume = 0.5f;
        [SerializeField] private float ambientFadeSeconds = 1.5f;

        private AudioSource _a, _b, _layer, _amb;
        private AudioLowPassFilter _fa, _fb, _fl, _famb;
        private AudioSource _current;
        private MusicTrack _track = MusicTrack.None;
        private float _layerLevel, _duck = 1f, _cutoff = 22000f, _jingleUntil = -1f, _jingle = 1f;

        public MusicTrack Track => _track;
        public float LayerLevel => _layerLevel;
        public bool Ducked => _duck < 0.99f;
        public float CurrentVolume => _current != null ? _current.volume : 0f;
        /// <summary>Test: katmanın hedefi.</summary>
        public bool LayerWanted { get; private set; }
        /// <summary>Test (38): seçili ortam sesi, düzeyi, kaynağın çalıp çalmadığı (duraklatılmış editörde hep false).</summary>
        public AudioClip AmbientClip => _amb != null ? _amb.clip : null;
        public float AmbientLevel => _amb != null ? _amb.volume : 0f;
        public bool AmbientPlaying => _amb != null && _amb.isPlaying;

        private void Awake()
        {
            _a = MakeSource("MusicA", out _fa);
            _b = MakeSource("MusicB", out _fb);
            _layer = MakeSource("MusicLayer", out _fl);
            _amb = MakeSource("Ambient", out _famb);   // 38
            _amb.priority = 8;
        }

        private AudioSource MakeSource(string name, out AudioLowPassFilter filter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 0f;
            s.priority = 0;
            s.volume = 0f;
            s.ignoreListenerPause = true;   // duraklatmada müzik kısılarak sürer
            filter = go.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 22000f;
            return s;
        }

        private void OnEnable() => Sfx.JinglePlayed += OnJingle;
        private void OnDisable() => Sfx.JinglePlayed -= OnJingle;

        private void OnJingle(float seconds) => _jingleUntil = Time.unscaledTime + Mathf.Max(0.3f, seconds);

        private MusicTrack Wanted()
        {
            if (run == null) return MusicTrack.Menu;
            switch (run.State)
            {
                case RunState.Menu: return MusicTrack.Menu;
                case RunState.Playing: return waves != null && waves.IsBoss ? MusicTrack.Boss : MusicTrack.Game;
                default: return MusicTrack.None;
            }
        }

        private AudioClip ClipOf(MusicTrack t) =>
            t == MusicTrack.Menu ? menu : t == MusicTrack.Game ? gameBase : t == MusicTrack.Boss ? boss : null;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            var want = Wanted();
            if (want != _track) Switch(want);

            // davul katmanı: oyun müziğinde büyük dalga / final sürerken
            bool layer = _track == MusicTrack.Game && run != null && run.State == RunState.Playing && waves != null
                         && waves.CurrentWave > 0 && waves.Phase != WavePhase.Countdown
                         && (waves.CurrentKind == WaveKind.Huge || waves.CurrentKind == WaveKind.Final);
            LayerWanted = layer;
            _layerLevel = Mathf.MoveTowards(_layerLevel, layer ? 1f : 0f, dt / Mathf.Max(0.05f, layerFadeSeconds));

            // kısma
            bool duck = run != null && (run.IsPaused || run.ContinuePending || (draft != null && draft.IsOpen) || (shop != null && shop.IsOpen));
            _duck = Mathf.MoveTowards(_duck, duck ? duckLevel : 1f, dt * 2f);
            _cutoff = Mathf.Lerp(_cutoff, duck ? duckCutoff : 22000f, 1f - Mathf.Exp(-dt * 6f));
            _jingle = Mathf.MoveTowards(_jingle, Time.unscaledTime < _jingleUntil ? jingleLevel : 1f, dt * 3f);
            _fa.cutoffFrequency = _fb.cutoffFrequency = _fl.cutoffFrequency = _cutoff;

            float target = volume * AudioPrefs.MusicGain * _duck * _jingle * (_track == MusicTrack.Menu ? menuVolume : 1f);
            float step = dt / Mathf.Max(0.05f, fadeSeconds);
            Fade(_a, _a == _current ? target : 0f, step * Mathf.Max(0.01f, volume));
            Fade(_b, _b == _current ? target : 0f, step * Mathf.Max(0.01f, volume));
            float layerTarget = _track == MusicTrack.Game ? target * _layerLevel : 0f;
            _layer.volume = Mathf.MoveTowards(_layer.volume, layerTarget, step * Mathf.Max(0.01f, volume) * 2f);
            if (_track != MusicTrack.Game && _layer.isPlaying && _layer.volume <= 0.001f) _layer.Stop();

            UpdateAmbient(dt);
        }

        // 38: gezegenin ortam sesi; koşu sürerken (duraklatma dahil), efekt düzeyiyle, müzikle aynı kısma / boğuklaşma
        private void UpdateAmbient(float dt)
        {
            AudioClip want = null;
            if (run != null && run.State == RunState.Playing && run.Planet != null) want = run.Planet.ambient;
            float step = dt / Mathf.Max(0.05f, ambientFadeSeconds) * Mathf.Max(0.01f, ambientVolume);
            // isPlaying'e bakılmaz: klip arka planda yüklenirken ve editör duraklatılmışken false döner (her karede yeniden başlardı)
            if (_amb.clip != want)
            {
                if (_amb.clip != null && _amb.volume > 0.001f)
                    _amb.volume = Mathf.MoveTowards(_amb.volume, 0f, step);   // önce eskisi söner
                else
                {
                    _amb.Stop();
                    _amb.clip = want;
                    _amb.volume = 0f;
                    if (want != null) _amb.Play();
                }
            }
            else if (want != null)
            {
                float target = ambientVolume * AudioPrefs.EffectsGain * _duck * _jingle;
                _amb.volume = Mathf.MoveTowards(_amb.volume, target, step);
            }
            _famb.cutoffFrequency = _cutoff;
        }

        private static void Fade(AudioSource s, float target, float step)
        {
            if (!s.isPlaying && target <= 0f) return;
            s.volume = Mathf.MoveTowards(s.volume, target, step);
            if (target <= 0f && s.volume <= 0.001f) s.Stop();
        }

        private void Switch(MusicTrack t)
        {
            _track = t;
            var clip = ClipOf(t);
            var next = _current == _a ? _b : _a;
            _current = clip != null ? next : null;
            if (clip == null) return;
            double at = AudioSettings.dspTime + 0.05;
            next.clip = clip;
            next.volume = 0f;
            next.PlayScheduled(at);
            if (t == MusicTrack.Game && gameLayer != null)
            {
                _layer.Stop();
                _layer.clip = gameLayer;
                _layer.volume = 0f;
                _layer.PlayScheduled(at);   // tabanla aynı örnekte başlar, aynı uzunlukta döner
            }
        }
    }
}
