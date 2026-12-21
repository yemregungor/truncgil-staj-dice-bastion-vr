using DiceSiege.Core;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Duraklatma menüsü (12, 3b): HUD'daki düğme, Android geri tuşu ya da uygulama arka plana geçince açılır.
    /// Süre durur (RunController.Pause). Resume, Restart (aynı seviye baştan), Settings (33: Ayarlar penceresi üstte açılır),
    /// Planets (koşu bırakılır, ana ekrana).
    /// </summary>
    public class PauseScreen : UiScreen
    {
        [SerializeField] private RunController run;

        private Label _arena, _note;
        private Button _resume, _restart, _settings, _arenas, _howTo;

        protected override string ViewName => "pause";

        /// <summary>28: karartma fade'i + panel büyüyerek oturur.</summary>
        protected override ShowMotion Motion => ShowMotion.Window;
        protected override VisualElement MotionCard => View?.Q(null, "menu__panel");

        protected override void Bind(VisualElement v)
        {
            _arena = v.Q<Label>("pause-arena");
            // 49: sonsuzda menüye dönüşün koşuyu bitireceği
            _note = new Label { pickingMode = PickingMode.Ignore };
            _note.AddToClassList("pause__note");
            _note.style.display = DisplayStyle.None;
            if (_arena != null && _arena.parent != null) _arena.parent.Insert(_arena.parent.IndexOf(_arena) + 1, _note);
            _resume = v.Q<Button>("pause-resume");
            _restart = v.Q<Button>("pause-restart");
            _settings = v.Q<Button>("pause-settings");
            _arenas = v.Q<Button>("pause-arenas");
            _howTo = v.Q<Button>("pause-howto");   // 50 (K7)
            if (_howTo != null) _howTo.clicked += OnHowTo;
            _resume.clicked += OnResume;
            _restart.clicked += OnRestart;
            _settings.clicked += OnSettings;
            _arenas.clicked += OnArenas;
        }

        protected override void Unbind()
        {
            if (_resume != null) _resume.clicked -= OnResume;
            if (_restart != null) _restart.clicked -= OnRestart;
            if (_settings != null) _settings.clicked -= OnSettings;
            if (_arenas != null) _arenas.clicked -= OnArenas;
            if (_howTo != null) _howTo.clicked -= OnHowTo;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (run == null) return;
            run.PauseChanged += OnPauseChanged;
            run.StateChanged += OnStateChanged;
            OnPauseChanged(run.IsPaused);
        }

        protected override void OnDisable()
        {
            if (run != null)
            {
                run.PauseChanged -= OnPauseChanged;
                run.StateChanged -= OnStateChanged;
            }
            base.OnDisable();
        }

        private void OnPauseChanged(bool paused)
        {
            if (View == null) return;
            if (paused) ShowArena();
            SetShown(paused);
            if (!paused && SettingsScreen.Main != null && SettingsScreen.Main.IsShown && SettingsScreen.Main.FromRun)
                SettingsScreen.Main.Close();   // 33: koşu devam ederse Ayarlar da kapanır
            if (!paused && HowToScreen.Main != null && HowToScreen.Main.IsShown) HowToScreen.Main.Close();   // 50
        }

        private void ShowArena()
        {
            if (run.Level == null) return;   // 24
            bool endless = run.IsEndless;   // 49
            if (_note != null)
            {
                _note.text = endless ? Loc.T("Leaving ends the run; your record is kept.") : "";
                _note.style.display = endless ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (endless)
            {
                _arena.text = Loc.T("ENDLESS") + "  ·  " + (run.Planet != null ? Loc.TU(run.Planet.displayName) : "")
                              + "  ·  " + Loc.F("WAVE {0}", Mathf.Max(1, run.Waves != null ? run.Waves.CurrentWave : 1));
                return;
            }
            _arena.text = Loc.F("LEVEL {0}", run.LevelNumber) + "  ·  " + Loc.TU(run.Level.featureName)
                          + (run.Tier > 0 ? "  ·  " + Loc.Upper(DiceSiege.Data.TierConfig.LocalName(run.Tier)) : "");
        }

        protected override void OnLanguageChanged()
        {
            if (IsShown) ShowArena();
        }

        private void OnStateChanged(RunState s)
        {
            if (!run.IsPaused) SetShown(false);
        }

        private void OnResume() => run.Resume();

        private void OnRestart() => run.Restart();

        private void OnSettings()
        {
            if (SettingsScreen.Main != null) SettingsScreen.Main.Show(true);
        }

        private void OnArenas() => run.ToMenu();

        /// <summary>50 (K7): "Nasıl oynanır" sayfası (süre durmuş kalır).</summary>
        private void OnHowTo()
        {
            if (HowToScreen.Main != null) HowToScreen.Main.Show();
        }
    }
}
