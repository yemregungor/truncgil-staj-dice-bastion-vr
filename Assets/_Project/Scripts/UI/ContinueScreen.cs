using DiceSiege.Core;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Devam Et penceresi (28, Design Session #28, K11; kanca 24'te: RunController.ContinueOffer). Core düşünce oyun donar
    /// (timeScale 0), pencere açılır: <b>CONTINUE ◆ 30</b> (Flux'la, denemede 1), <b>GIVE UP</b> (normal yenilgi).
    /// Teklif yalnız hak varsa ve Flux yetiyorsa açılır (RunController.CanOfferContinue).
    /// </summary>
    public class ContinueScreen : UiScreen
    {
        [SerializeField] private RunController run;

        private Label _level, _price, _balance;
        private Button _flux, _giveUp;

        protected override string ViewName => "continue";

        /// <summary>30 (ilk açılış): ilk Devam Et'te işaretin bağlandığı başlık ("CORE DOWN").</summary>
        public VisualElement TipAnchor => View?.Q(null, "menu__title");

        /// <summary>Karartma fade'i + panel büyüyerek oturur (zaman dururken de; UI Toolkit geçişleri timeScale'den bağımsız).</summary>
        protected override ShowMotion Motion => ShowMotion.Window;
        protected override VisualElement MotionCard => View?.Q(null, "menu__panel");

        protected override void Bind(VisualElement v)
        {
            _level = v.Q<Label>("continue-level");
            _price = v.Q<Label>("continue-flux-price");
            _balance = v.Q<Label>("continue-balance");
            _flux = v.Q<Button>("continue-flux");
            _giveUp = v.Q<Button>("continue-giveup");
            _flux.clicked += OnFlux;
            _giveUp.clicked += OnGiveUp;
        }

        protected override void Unbind()
        {
            if (_flux != null) _flux.clicked -= OnFlux;
            if (_giveUp != null) _giveUp.clicked -= OnGiveUp;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (run == null) return;
            run.ContinueOffer += OnOffer;
            run.Continued += OnClosed;
            run.StateChanged += OnStateChanged;
            run.FluxChanged += Refresh;
        }

        protected override void OnDisable()
        {
            if (run != null)
            {
                run.ContinueOffer -= OnOffer;
                run.Continued -= OnClosed;
                run.StateChanged -= OnStateChanged;
                run.FluxChanged -= Refresh;
            }
            base.OnDisable();
        }

        private void OnOffer()
        {
            if (View == null) return;
            Refresh();
            SetShown(true);
        }

        private void OnClosed() => SetShown(false);

        private void OnStateChanged(RunState s)
        {
            if (run == null || !run.ContinuePending) SetShown(false);
        }

        private void Refresh()
        {
            if (View == null || run == null) return;
            var title = View.Q<Label>(null, "menu__title");   // 33: Türkçe "ÇEKİRDEK ÇÖKTÜ" 96 px'te sığmıyor (879 > 795)
            if (title != null) title.EnableInClassList("summary__title--long", title.text.Length > 12);
            if (run.Level != null)
                _level.text = run.Waves != null
                    ? Loc.F("LEVEL {0}  ·  WAVE {1}/{2}", run.LevelNumber, Mathf.Max(1, run.Waves.CurrentWave), run.Waves.TotalWaves)
                    : Loc.F("LEVEL {0}  ·  WAVE {1}", run.LevelNumber, 1);
            bool flux = run.CanFluxContinue;
            _flux.style.display = flux ? DisplayStyle.Flex : DisplayStyle.None;
            _flux.SetEnabled(run.CanAffordFluxContinue);
            _price.text = run.ContinueFluxPrice.ToString();
            _balance.text = flux ? Loc.F("You have {0} Flux", run.Flux) : "";
            _balance.style.display = flux ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnFlux()
        {
            if (run != null && !run.AcceptContinue()) Refresh();
        }

        private void OnGiveUp()
        {
            if (run != null) run.DeclineContinue();
        }
    }
}
