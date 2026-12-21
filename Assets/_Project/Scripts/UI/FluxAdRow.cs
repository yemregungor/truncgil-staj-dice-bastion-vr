using System;
using DiceSiege.Ads;
using DiceSiege.Core;
using DiceSiege.Economy;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 75 (4.8): reklamla Flux satırı ("+10 FLUX · Reklamla ücretsiz · bugün 3/3 hak" + İZLE). Önce Market'teydi (46 Adım 5);
    /// Flux Hangar'da harcandığı için Hangar'ın YÜZLER sayfasına taşındı. Sayaç ve ödül DailySystem'de, reklam AdButton'da.
    /// Stiller: Upgrades.uss (.market__flux*).
    /// </summary>
    public class FluxAdRow
    {
        public readonly VisualElement Root;
        /// <summary>Ödül verildi (ekran tazelensin).</summary>
        public event Action Granted;

        private readonly Label _title, _info;
        private readonly AdButton _btn;
        private readonly RunController _run;
        private readonly Sfx _sfx;
        private DailySystem _daily;
        private bool _busy, _attached;

        public FluxAdRow(RunController run, Sfx sfx, Func<bool> isOpen)
        {
            _run = run;
            _sfx = sfx;
            Root = new VisualElement { name = "market-flux" };
            Root.AddToClassList("market__flux");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("icon");
            icon.AddToClassList("icon--flux");
            icon.AddToClassList("market__flux-icon");
            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("market__flux-text");
            _title = new Label { pickingMode = PickingMode.Ignore };
            _title.AddToClassList("market__flux-title");
            _title.AddToClassList("no-loc");
            _info = new Label { pickingMode = PickingMode.Ignore };
            _info.AddToClassList("market__flux-info");
            _info.AddToClassList("no-loc");
            text.Add(_title);
            text.Add(_info);
            var b = new Button(OnAd);
            b.AddToClassList("button");
            b.AddToClassList("button--primary");
            b.AddToClassList("market__flux-btn");
            _btn = new AdButton(b, AdPlacement.Flux) { IsOpen = isOpen };   // 54
            Root.Add(icon);
            Root.Add(text);
            Root.Add(b);
        }

        private DailySystem Daily
        {
            get
            {
                if (_daily == null) _daily = UnityEngine.Object.FindFirstObjectByType<DailySystem>();
                return _daily;
            }
        }

        public void Attach()
        {
            if (_attached) return;
            _attached = true;
            if (Daily != null) Daily.Changed += OnChanged;
            if (AdService.Instance != null) AdService.Instance.Changed += OnChanged;
        }

        public void Detach()
        {
            if (!_attached) return;
            _attached = false;
            if (_daily != null) _daily.Changed -= OnChanged;
            if (AdService.Instance != null) AdService.Instance.Changed -= OnChanged;
        }

        /// <summary>53 (C): sayfa açılınca reklam yüklensin (düğme "yükleniyor"da kalmasın).</summary>
        public void Request()
        {
            if (_run != null && _run.AdsAvailable && AdService.Instance != null) AdService.Instance.Request(AdPlacement.Flux);
        }

        private void OnChanged()
        {
            if (!_busy) Refresh();
        }

        public void Refresh()
        {
            var d = Daily;
            bool on = _run != null && _run.AdsAvailable && d != null && d.FluxAdsPerDay > 0 && d.FluxAdAmount > 0;
            Root.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            int left = d.FluxAdsLeft;
            _title.text = Loc.F("+{0} FLUX", d.FluxAdAmount);
            _info.text = left > 0 ? Loc.F("Free with an ad  ·  {0}/{1} left today", left, d.FluxAdsPerDay) : Loc.T("Come back tomorrow.");
            Root.EnableInClassList("market__flux--done", left <= 0);
            if (left <= 0) _btn.SetPlain(Loc.T("DONE"));
            else if (!_busy) _btn.SetReady(Loc.T("WATCH"));
        }

        private void OnAd()
        {
            var d = Daily;
            if (_busy || d == null || d.FluxAdsLeft <= 0 || !_btn.CanPress) return;   // 54: hazır değilse düğme kısa bekler
            _busy = true;
            _btn.Show(r =>
            {
                _busy = false;
                if (r == AdResult.Rewarded && d.GrantFluxAd())
                {
                    if (_sfx != null) _sfx.Play(SfxId.DailyClaim);
                    Haptics.Play(HapticKind.Success);
                    UiMotion.Enter(Root, 1f, 0f, 6f, UiMotion.SheetMs, 0.6f);
                    Granted?.Invoke();
                }
                Refresh();
            });
        }
    }
}
