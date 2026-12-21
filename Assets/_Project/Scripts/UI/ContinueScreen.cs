using DiceSiege.Ads;
using DiceSiege.Core;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Devam Et penceresi (28, Design Session #28, K11; kanca 24'te: RunController.ContinueOffer). Core düşünce oyun donar
    /// (timeScale 0), pencere açılır: <b>WATCH AD</b> (reklamlı, denemede 1; reklam Adım 7'de, o gelene kadar gizli),
    /// <b>CONTINUE ◆ 30</b> (Flux'la, denemede 1; reklamlıdan sonra ya da reklam yokken), <b>GIVE UP</b> (normal yenilgi).
    /// Teklif yalnız bir seçenek varsa açılır (RunController.CanOfferContinue).
    /// 46 (Adım 5): WATCH AD reklamı gösterir (<see cref="AdButton"/>), ödül gelince AcceptContinue(Ad); reklam hazır değilse düğme
    /// soluk ("İnternet gerekli" / "Reklam yükleniyor") ve Flux'lı devam hemen açılır; geliştirici: "ilkinde reklam izleyerek
    /// ikinci de flux … ilk seviyeden itibaren". 54: reklam düğmesi hep basılabilir; hazır değilse kısa bekler (AdButton).
    /// </summary>
    public class ContinueScreen : UiScreen
    {
        [SerializeField] private RunController run;

        private Label _level, _price, _balance;
        private Button _ad, _flux, _giveUp;
        private AdButton _adBtn;
        private bool _adBusy;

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
            _ad = v.Q<Button>("continue-ad");
            _flux = v.Q<Button>("continue-flux");
            _giveUp = v.Q<Button>("continue-giveup");
            _adBtn = new AdButton(_ad, AdPlacement.Continue) { IsOpen = () => IsShown };   // 54
            _ad.clicked += OnAd;
            _flux.clicked += OnFlux;
            _giveUp.clicked += OnGiveUp;
        }

        protected override void Unbind()
        {
            if (_ad != null) _ad.clicked -= OnAd;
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
            if (AdService.Instance != null) AdService.Instance.Changed += OnAdsChanged;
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
            if (AdService.Instance != null) AdService.Instance.Changed -= OnAdsChanged;
            base.OnDisable();
        }

        private void OnOffer()
        {
            if (View == null) return;
            Refresh();
            SetShown(true);
        }

        private void OnClosed() => SetShown(false);

        private void OnAdsChanged()
        {
            if (IsShown) Refresh();
        }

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
            bool adLeft = run.AdContinueLeft;
            _ad.style.display = adLeft ? DisplayStyle.Flex : DisplayStyle.None;
            if (adLeft && _adBtn != null) _adBtn.SetReady(Loc.T("WATCH AD"));
            bool flux = run.CanFluxContinue;
            _flux.style.display = flux ? DisplayStyle.Flex : DisplayStyle.None;
            _flux.SetEnabled(run.CanAffordFluxContinue);
            _price.text = run.ContinueFluxPrice.ToString();
            _balance.text = flux ? Loc.F("You have {0} Flux", run.Flux) : "";
            _balance.style.display = flux ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // 46 (Adım 5): reklam izlenince (ödül) devam; kapatılırsa teklif durur, gösterilemezse Flux'lı devam da açılır
        private void OnAd()
        {
            if (run == null || !run.AdContinueLeft || _adBusy || _adBtn == null || !_adBtn.CanPress) return;   // 54: hazır değilse düğme kısa bekler
            _adBusy = true;
            _adBtn.Show(r =>
            {
                _adBusy = false;
                if (run == null || !run.ContinuePending) return;
                if (r == AdResult.Rewarded) run.AcceptContinue(ContinuePay.Ad);
                else
                {
                    if (r == AdResult.Failed) run.ContinueAdFailed();
                    Refresh();
                }
            });
        }

        private void OnFlux()
        {
            if (run != null && !run.AcceptContinue(ContinuePay.Flux)) Refresh();
        }

        private void OnGiveUp()
        {
            if (run != null) run.DeclineContinue();
        }
    }
}
