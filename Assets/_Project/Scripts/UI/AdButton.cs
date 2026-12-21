using System;
using DiceSiege.Ads;
using DiceSiege.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 46 (Adım 5): ödüllü reklam düğmesi (Devam Et, Ganimet ×2, Draft Yenile, Günlük Sandık, Market'te +Flux). Var olan bir
    /// <see cref="Button"/>'ın içine ▶ simgesi + yazı koyar. Ekran <see cref="AdService.Changed"/>'da <see cref="Refresh"/> çağırır;
    /// ödülü ekran verir (yalnız <see cref="AdResult.Rewarded"/>).
    /// <para>54 (geliştirici: "Reklam ikonu olsun tıklansın"; karar: "Kısa bekle, gelirse aç"): düğme hep ▶ simgeli, ödül yazılı ve
    /// basılabilir ("İnternet gerekli" kalktı: sebep çoğu zaman izin sorgusu, filtre ya da reklam olmaması). Basınca reklam hazırsa
    /// açılır; değilse yükleme öne alınır, düğme en çok <see cref="WaitSeconds"/> sn "REKLAM YÜKLENİYOR…" der, reklam gelirse
    /// kendiliğinden açılır, gelmezse <see cref="MessageSeconds"/> sn "reklam şu an yok" yazar (sonuç Failed). Ekran beklerken
    /// kapanırsa bekleme biter (sonuç Closed).</para>
    /// </summary>
    public sealed class AdButton
    {
        /// <summary>54: basınca reklamın gelmesini en çok bu kadar bekler (sn, gerçek zaman).</summary>
        public const float WaitSeconds = 4f;
        /// <summary>54: "reklam şu an yok" yazısı bu kadar kalır (sn).</summary>
        public const float MessageSeconds = 2f;
        public const string NoAdKey = "NO AD RIGHT NOW, TRY AGAIN SOON";

        public Button Root { get; }
        public AdPlacement Placement { get; }
        /// <summary>54: düğmenin ekranı açık mı (ekran bağlar). Beklerken ekran kapanırsa reklam açılmaz (kapanış animasyonu dahil).</summary>
        public Func<bool> IsOpen { get; set; }

        private readonly VisualElement _icon;
        private readonly Label _text;
        private string _readyText = "";
        private string _plain;
        private bool _plainEnabled;
        // 54
        private Action<AdResult> _pending;
        private float _waitUntil, _messageUntil;
        private IVisualElementScheduledItem _poll;

        public AdButton(Button root, AdPlacement placement)
        {
            Root = root;
            Placement = placement;
            root.text = "";
            root.AddToClassList("adbtn");
            root.AddToClassList("no-loc");
            _icon = new VisualElement { pickingMode = PickingMode.Ignore };
            _icon.AddToClassList("icon");
            _icon.AddToClassList("icon--ad");
            _icon.AddToClassList("adbtn__icon");
            _text = new Label { pickingMode = PickingMode.Ignore };
            _text.AddToClassList("adbtn__text");
            _text.AddToClassList("no-loc");
            root.Add(_icon);
            root.Add(_text);
        }

        /// <summary>Yerin durumu (servis yoksa Off).</summary>
        public static AdState StateOf(AdPlacement p) => AdService.Instance != null ? AdService.Instance.State(p) : AdState.Off;

        /// <summary>Yerin reklamı şu an gösterilebilir mi.</summary>
        public static bool IsReady(AdPlacement p) => AdService.Instance != null && !AdService.Disabled && AdService.Instance.IsReady(p);

        public bool Ready => _plain == null && IsReady(Placement);

        /// <summary>54: basılabilir mi (reklamlı modda; beklerken ya da yazı gösterilirken değil).</summary>
        public bool CanPress => _plain == null && !Waiting && !Messaging && (AdService.Instance == null || !AdService.Instance.Showing);

        /// <summary>54: basıldı, reklam bekleniyor.</summary>
        public bool Waiting => _pending != null;

        /// <summary>54: "reklam şu an yok" yazısı gösteriliyor.</summary>
        public bool Messaging => Time.realtimeSinceStartup < _messageUntil;

        /// <summary>Basılabilir (reklamlı) mod: hazırken yazılacak ödül metni.</summary>
        public void SetReady(string text)
        {
            _plain = null;
            _readyText = text ?? "";
            Refresh();
        }

        /// <summary>Reklamsız düz yazı (ör. "DONE"); simge gizli; <paramref name="enabled"/>: basılabilir mi (reklamsız oturum).</summary>
        public void SetPlain(string text, bool enabled = false)
        {
            _plain = text ?? "";
            _plainEnabled = enabled;
            Refresh();
        }

        public void Refresh()
        {
            if (_plain != null)
            {
                _text.text = _plain;
                _icon.style.display = DisplayStyle.None;
                Root.SetEnabled(_plainEnabled);
                Root.EnableInClassList("adbtn--wait", false);
                return;
            }
            // 54: hep ▶ + ödül yazısı ve basılabilir; yalnız basıldıktan sonra bekleme / yazı
            bool waiting = Waiting, message = !waiting && Messaging;
            _text.text = waiting ? Loc.T("LOADING AD…") : message ? Loc.T(NoAdKey) : _readyText;
            _icon.style.display = waiting || message ? DisplayStyle.None : DisplayStyle.Flex;
            Root.SetEnabled(true);
            Root.EnableInClassList("adbtn--wait", waiting || message);
        }

        /// <summary>
        /// Reklamı gösterir; done(Rewarded / Closed / Failed). 54: hazır değilse yükleme öne alınır ve en çok
        /// <see cref="WaitSeconds"/> sn beklenir; gelmezse "reklam şu an yok" (Failed).
        /// </summary>
        public void Show(Action<AdResult> done)
        {
            if (AdService.Instance == null || AdService.Disabled) { done?.Invoke(AdResult.Failed); return; }
            if (Waiting) return;
            if (IsReady(Placement)) { AdService.Instance.Show(Placement, done); return; }
            AdService.Instance.Request(Placement);
            PrivacyScreen.RetryNow();   // reklam servisi başlamadıysa (izin sorgusu düştüyse) hemen yeniden dene
            AdService.Log("button " + Placement + ": not ready, waiting up to " + WaitSeconds + " s");
            _pending = done ?? (r => { });
            _waitUntil = Time.realtimeSinceStartup + WaitSeconds;
            _messageUntil = 0f;
            Refresh();
            _poll?.Pause();
            _poll = Root.schedule.Execute(Poll).Every(100);
        }

        private void Poll()
        {
            if (_pending == null) { _poll?.Pause(); return; }
            var done = _pending;
            if (!Visible() || (IsOpen != null && !IsOpen()))
            {
                // ekran kapandı (ör. PES ET, Market kapandı): reklam açılmaz
                End();
                AdService.Log("button " + Placement + ": screen closed while waiting");
                Refresh();
                done(AdResult.Closed);
                return;
            }
            if (IsReady(Placement))
            {
                End();
                Refresh();
                AdService.Log("button " + Placement + ": ad arrived, showing");
                AdService.Instance.Show(Placement, done);
                return;
            }
            if (Time.realtimeSinceStartup < _waitUntil) return;
            End();
            _messageUntil = Time.realtimeSinceStartup + MessageSeconds;
            AdService.Log("button " + Placement + ": no ad after " + WaitSeconds + " s");
            Refresh();
            Root.schedule.Execute(() => { if (!Waiting) Refresh(); }).ExecuteLater((long)(MessageSeconds * 1000f) + 50);
            done(AdResult.Failed);
        }

        private void End()
        {
            _pending = null;
            _poll?.Pause();
            _poll = null;
        }

        /// <summary>Düğme ekranda görünüyor mu (kendisi ve üstleri: gizli, görünmez, saydam değil; panelde).</summary>
        private bool Visible()
        {
            if (Root.panel == null) return false;
            for (VisualElement e = Root; e != null; e = e.parent)
            {
                var rs = e.resolvedStyle;
                if (rs.display == DisplayStyle.None || rs.visibility == Visibility.Hidden || rs.opacity < 0.05f) return false;
            }
            return true;
        }
    }
}
