using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Dalga arası hazırlık (07, Design Session #6: hazırlık dokununca erken başlar). Sadece iki dalga arasında görünür (koşu
    /// başındaki kısa geri sayımda değil; orada seviye tanıtım kartı var).
    /// 32 (geliştirici: "kısaltalım ve panel içine alalım" → "3 sn panel, zar kilitli"): eskiden yalnız "START NOW" düğmesiydi,
    /// geri sayım HUD'un orta yazısındaydı. Şimdi ortada bir panel: temizlenen dalga ("WAVE 2 CLEARED" / "HUGE WAVE CLEARED"; 51 K10),
    /// sıradaki dalga (HUGE WAVE / FINAL ASSAULT / BOSS INCOMING kırmızı), büyük 3-2-1 ve START. Süre gezegenin
    /// <c>LevelFlow.prepDuration</c>'ı (3 sn). Panel açıkken zar atılmaz (<c>DieThrower.PrepLocked</c>). START erken başlatır;
    /// Scrap bonusu yok (32: dalga temizleme bonusuna taşındı).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class PrepPanel : MonoBehaviour
    {
        [SerializeField] private VisualTreeAsset layout;
        [SerializeField] private WaveSpawner waves;
        [SerializeField] private RunController run;

        private VisualElement _screen;
        private Label _kicker, _next, _count;
        private Button _start;
        private bool _shown;
        private int _lastCount = -1;
        private string _lastNext;

        public bool IsShown => _shown;
        /// <summary>Test: panelde görünen sayı ve yazılar.</summary>
        public string CountText => _count != null ? _count.text : null;
        public string NextText => _next != null ? _next.text : null;
        public string KickerText => _kicker != null ? _kicker.text : null;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null || layout == null) return;
            layout.CloneTree(root);
            _screen = root.Q("prep");
            _kicker = root.Q<Label>("prep-kicker");
            _next = root.Q<Label>("prep-next");
            _count = root.Q<Label>("prep-count");
            _start = root.Q<Button>("prep-start");
            if (_start != null) _start.clicked += OnStart;
            Loc.Track(_screen);   // 33: START
            Loc.Changed += OnLanguageChanged;
            Show(false);
        }

        private void OnLanguageChanged()
        {
            if (_screen == null) return;
            Loc.Refresh(_screen);
            _lastNext = null;   // sıradaki dalga yazısı yeniden kurulsun
        }

        private void OnDisable()
        {
            Loc.Changed -= OnLanguageChanged;
            if (_start != null) _start.clicked -= OnStart;
            if (_screen != null)
            {
                UiMotion.Forget(_screen);
                _screen.RemoveFromHierarchy();
            }
            _screen = null;
            _start = null;
            _kicker = _next = _count = null;
        }

        private void Update()
        {
            if (_screen == null) return;
            bool show = waves != null && run != null && run.State == RunState.Playing && !run.IsPaused
                        && waves.Phase == WavePhase.Countdown && waves.CurrentWave > 0 && !UiCover.Covered;
            if (show) Fill();
            if (show != _shown) Show(show);
        }

        private void Fill()
        {
            int secs = Mathf.Max(1, Mathf.CeilToInt(waves.Countdown));
            if (secs != _lastCount && _count != null)
            {
                _lastCount = secs;
                _count.text = secs.ToString();
            }

            var nextRecipe = waves.NextRecipe;
            bool boss = nextRecipe != null && nextRecipe.kind == WaveKind.Boss;
            bool final = !boss && !waves.IsEndless && (nextRecipe == null || nextRecipe.kind == WaveKind.Final || waves.CurrentWave + 1 >= waves.TotalWaves);   // 49: sonsuzda son dalga yok
            bool huge = nextRecipe != null && nextRecipe.kind == WaveKind.Huge;
            string next = boss ? Loc.T("BOSS INCOMING") : final ? Loc.T("FINAL ASSAULT") : huge ? Loc.T("HUGE WAVE") : Loc.F("WAVE {0}", waves.CurrentWave + 1);
            if (next != _lastNext && _next != null)
            {
                _lastNext = next;
                _next.text = next;
                _next.EnableInClassList("prep__next--warn", boss || final || huge);
                if (_kicker != null)
                    _kicker.text = waves.IsSectionEnd && !waves.IsEndless ? Loc.T("HUGE WAVE CLEARED") : Loc.F("WAVE {0} CLEARED", waves.CurrentWave);   // 49: sonsuzda dalga numarası; 51 (K10): bölüm yok
            }
        }

        private void Show(bool on)
        {
            bool was = _shown;
            _shown = on;
            if (!on)
            {
                _lastCount = -1;
                _lastNext = null;
            }
            // 28 (K18): panel yumuşak belirir / kaybolur (ilk kurulumda anında)
            if (on == was) UiMotion.Snap(_screen, on);
            else if (on) UiMotion.Show(_screen, 0.94f, 0f, 0f, UiMotion.FadeMs);
            else UiMotion.Hide(_screen, 1f, 0f, 0f, UiMotion.ExitMs);
        }

        private void OnStart()
        {
            if (waves != null) waves.SkipCountdown();
        }
    }
}
