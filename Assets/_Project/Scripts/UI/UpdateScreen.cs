using System;
using System.Globalization;
using DiceSiege.Core;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 69 (Design Session #1, K7; geliştirici: "Olur kanka güncelleme gelince ufak bir kart çıksın tabii ki sonra da diyebilsin oyuncu",
    /// zorunlu anahtar: "Tamamdır koyalım"): ana ekranda küçük güncelleme kartı.
    /// <list type="bullet">
    /// <item><b>Yeni sürüm</b> (Play'de var, esnek güncelleme izinli): UPDATE → Play'in onay penceresi, sonra arka planda iner;
    /// LATER → <see cref="LaterDays"/> gün çıkmaz (Play penceresinde vazgeçmek de öyle).</item>
    /// <item><b>İndi</b>: RESTART → Play kurar ve oyunu yeniden açar; LATER → bu oturumda bir daha sorulmaz (sonraki açılışta yine).</item>
    /// <item><b>Zorunlu</b>: <see cref="RemoteConfig.MinVersionCode"/> kurulu sürümden büyük VE Play yeni sürümü gerçekten veriyorsa
    /// (internetsiz ya da Play'de sürüm yokken kilitlemez). Yalnız UPDATE; anında güncelleme, izinli değilse mağaza sayfası.
    /// Geri tuşu kartı kapatmaz.</item>
    /// <item>Yalnız ana ekran sakinken (başka pencere, FTUE işareti yok; <see cref="NotifyScreen"/> ile aynı kural); koşu sırasında asla.</item>
    /// </list>
    /// </summary>
    public class UpdateScreen : UiScreen
    {
        [SerializeField] private RunController run;
        [SerializeField] private FtueSystem ftue;
        [Tooltip("Ana ekran bu kadar sakin kalınca açılır (sn, gerçek zaman).")]
        [SerializeField] private float calmSeconds = 1.2f;

        /// <summary>LATER: yeni sürüm kartı bu kadar gün çıkmaz (geliştirici: "sonra da diyebilsin").</summary>
        public const int LaterDays = 3;
        public const int BackPriority = BackKey.SettingsPriority + 3;
        private const string LaterKey = "ds_update_later_until";

        public enum Kind { None, Available, Ready, Required }

        private Label _title, _text;
        private Button _yes, _no;
        private UiScreen[] _screens;
        private float _calm;
        private Kind _kind;
        private bool _readyDeclined, _checked;

        protected override string ViewName => "update";
        protected override ShowMotion Motion => ShowMotion.Window;
        protected override VisualElement MotionCard => View?.Q(null, "menu__panel");

        // test
        public Kind Current => IsShown ? _kind : Kind.None;
        public Button YesButton => _yes;
        public Button NoButton => _no;
        public string TitleText => _title != null ? _title.text : "";
        public string BodyText => _text != null ? _text.text : "";

        protected override void Bind(VisualElement v)
        {
            _title = v.Q<Label>("update-title");
            _text = v.Q<Label>("update-text");
            _yes = v.Q<Button>("update-yes");
            _no = v.Q<Button>("update-no");
            _yes.clicked += OnYes;
            _no.clicked += OnNo;
        }

        protected override void Unbind()
        {
            if (_yes != null) _yes.clicked -= OnYes;
            if (_no != null) _no.clicked -= OnNo;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            BackKey.Register(BackPriority, OnBack);
            PlayStore.Changed += OnStoreChanged;
            RemoteConfig.Changed += OnStoreChanged;
        }

        protected override void OnDisable()
        {
            BackKey.Unregister(OnBack);
            PlayStore.Changed -= OnStoreChanged;
            RemoteConfig.Changed -= OnStoreChanged;
            base.OnDisable();
        }

        private void Start()
        {
            if (!_checked)
            {
                _checked = true;
                PlayStore.CheckUpdate();
            }
        }

        private bool OnBack()
        {
            if (!IsShown) return false;
            if (_kind != Kind.Required) OnNo();
            return true;   // zorunlu kartta geri tuşu yutulur
        }

        private void OnStoreChanged()
        {
            if (!IsShown) return;
            // ara durumlar (yeniden soruluyor, akış başlıyor) kartı kapatmaz: oyuna dönünce Play'e yeniden sorulur
            var st = PlayStore.State;
            if (st == PlayStore.UpdateState.Checking || st == PlayStore.UpdateState.Starting || st == PlayStore.UpdateState.Unknown) return;
            // kart açıkken durum değişti (ör. indirme bitti, zorunlu oldu): içerik yenilenir ya da kapanır
            var k = Wanted();
            if (k == Kind.None) Close();
            else if (k != _kind) Fill(k);
        }

        /// <summary>Şimdi hangi kart gerekiyor (sakinlikten bağımsız).</summary>
        public Kind Wanted()
        {
            int installed = PlayStore.VersionCode;
            int min = RemoteConfig.MinVersionCode;
            bool required = min > 0 && installed > 0 && installed < min;
            switch (PlayStore.State)
            {
                case PlayStore.UpdateState.Available:
                    if (PlayStore.AvailableVersionCode <= installed) return Kind.None;
                    if (required && PlayStore.AvailableVersionCode >= min) return Kind.Required;   // Play gerçekten veriyorsa kilitler
                    if (PlayStore.FlexibleAllowed && !LaterActive()) return Kind.Available;
                    return Kind.None;
                case PlayStore.UpdateState.Downloaded:
                    return _readyDeclined ? Kind.None : Kind.Ready;
                default:
                    return Kind.None;
            }
        }

        private void Update()
        {
            if (IsShown || View == null) return;
            var k = Wanted();
            if (k == Kind.None || !Calm(k == Kind.Required))
            {
                _calm = 0f;
                return;
            }
            _calm += Time.unscaledDeltaTime;
            if (_calm < calmSeconds) return;
            Open(k);
        }

        /// <summary>Ana ekran sakin mi: menüde, başka pencere yok; zorunlu kartta FTUE işareti beklenmez.</summary>
        public bool Calm(bool ignoreFtue = false)
        {
            if (run == null || run.State != RunState.Menu) return false;
            if (!ignoreFtue && ftue != null && !ftue.Calm) return false;
            if (_screens == null) _screens = GetComponents<UiScreen>();
            foreach (var s in _screens)
            {
                if (s == null || s == this || !s.IsShown) continue;
                if (s is ArenaListScreen || s is HudScreen) continue;
                return false;
            }
            return true;
        }

        /// <summary>Kartı açar (test de çağırır).</summary>
        public void Open(Kind k)
        {
            if (View == null || IsShown || k == Kind.None) return;
            Fill(k);
            SetShown(true);
            Debug.Log("[UPDATE] card " + k + " (installed " + PlayStore.VersionCode + ", Play " + PlayStore.AvailableVersionCode
                      + ", min " + RemoteConfig.MinVersionCode + ")");
        }

        private void Fill(Kind k)
        {
            _kind = k;
            switch (k)
            {
                case Kind.Ready:
                    _title.text = Loc.T("UPDATE READY");
                    _text.text = Loc.T("Restart the game to finish the update.");
                    _yes.text = Loc.T("RESTART");
                    break;
                case Kind.Required:
                    _title.text = Loc.T("UPDATE REQUIRED");
                    _text.text = Loc.T("This version is no longer supported. Update to keep playing.");
                    _yes.text = Loc.T("UPDATE");
                    break;
                default:
                    _title.text = Loc.T("NEW VERSION");
                    _text.text = Loc.T("A new version of Dice Bastion is ready.");
                    _yes.text = Loc.T("UPDATE");
                    break;
            }
            _no.text = Loc.T("LATER");
            _no.style.display = k == Kind.Required ? DisplayStyle.None : DisplayStyle.Flex;
        }

        protected override void OnLanguageChanged()
        {
            if (IsShown) Fill(_kind);
        }

        private void Close()
        {
            if (!IsShown) return;
            SetShown(false);
            _calm = 0f;
        }

        private void OnYes()
        {
            if (!IsShown) return;
            var k = _kind;
            if (k == Kind.Ready)
            {
                Close();
                PlayStore.CompleteUpdate();
                return;
            }
            if (k == Kind.Required)
            {
                // kart açık kalır: Play'in akışından vazgeçilirse oyun yine kilitli
                if (PlayStore.ImmediateAllowed) PlayStore.StartImmediate();
                else PlayStore.OpenStorePage();
                return;
            }
            Close();
            SetLater(false);   // UPDATE: erteleme yok; Play penceresinde vazgeçilirse aşağıda ertelenir
            _waitFlow = true;
            PlayStore.StartFlexible();
        }

        private bool _waitFlow;

        private void LateUpdate()
        {
            // Play'in onay penceresinde vazgeçildi: LATER gibi
            if (!_waitFlow || PlayStore.State == PlayStore.UpdateState.Starting) return;
            _waitFlow = false;
            if (PlayStore.LastFlowResult == "canceled") SetLater(true);
        }

        private void OnNo()
        {
            if (!IsShown || _kind == Kind.Required) return;
            if (_kind == Kind.Ready) _readyDeclined = true;
            else SetLater(true);
            Close();
        }

        // ------------------------------------------------------------------ erteleme

        private static string Key(string k)
        {
#if UNITY_EDITOR
            if (SaveSystem.ActiveFile != SaveSystem.DefaultFile) return "test_" + k;
#endif
            return k;
        }

        /// <summary>LATER'in süresi doldu mu (cihaz ayarı, kayda girmez).</summary>
        public static bool LaterActive()
        {
            string s = PlayerPrefs.GetString(Key(LaterKey), "");
            if (string.IsNullOrEmpty(s)) return false;
            long ticks;
            if (!long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks)) return false;
            return DateTime.UtcNow.Ticks < ticks;
        }

        private static void SetLater(bool on)
        {
            if (on) PlayerPrefs.SetString(Key(LaterKey), DateTime.UtcNow.AddDays(LaterDays).Ticks.ToString(CultureInfo.InvariantCulture));
            else PlayerPrefs.DeleteKey(Key(LaterKey));
            PlayerPrefs.Save();
        }

        /// <summary>Test: ertelemeyi ve oturum bayraklarını sıfırlar.</summary>
        public void ResetForTest()
        {
            PlayerPrefs.DeleteKey(Key(LaterKey));
            _readyDeclined = false;
            _calm = 0f;
            _waitFlow = false;
        }
    }
}
