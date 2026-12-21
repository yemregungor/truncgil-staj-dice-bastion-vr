using DiceSiege.Core;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 33 (Design Session #33): Ayarlar penceresi. Ana ekranın dişlisinden ve duraklatma menüsünden (SETTINGS) açılır (K1, K2).
    /// MUSIC / EFFECTS kaydırıcıları (<see cref="AudioPrefs"/>, %0–100, 5'lik adım; efekt kaydırıcısı bırakılınca örnek ses, K3),
    /// VIBRATION aç / kapa (K4), dil (ENGLISH / TÜRKÇE, anında, K5), SHOW TIPS AGAIN (yalnız ana ekrandan açılınca;
    /// <see cref="FtueSystem.ResetTips"/>, K10), sürüm ve teşekkür satırı (K11). Ayarlar cihazda (PlayerPrefs), ilerleme
    /// kaydında değil (K12). Android geri tuşu kapatır (<see cref="BackKey.SettingsPriority"/>).
    /// <para>44: PRIVACY POLICY düğmesi yayındaki gizlilik politikasını tarayıcıda açar (Google Play şartı: mağaza girişinde ve uygulamada
    /// bağlantı; 42). Ana ekrandan ve duraklatmadan açılınca görünür.</para>
    /// <para>57: LICENSES bağlantısı (sürüm satırının altında) Ayarlar panelinin yerine Lisanslar sayfasını açar (Chakra Petch OFL 1.1 tam metni, Kenney CC0,
    /// üçüncü taraf yazılımlar ve Apache 2.0 tam metni; <c>Resources/Licenses/Licenses.txt</c>, İngilizce). GERİ ya da Android
    /// geri tuşu Ayarlar'a döner.</para>
    /// <para>Faz 3 (K13): reklam izni, satın alımları geri yükleme, bildirim izni buraya satır olarak.</para>
    /// <para>60: BİLDİRİMLER AÇIK / KAPALI, Titreşim'le aynı satırda (iki sütun; <see cref="NotificationSystem"/>).</para>
    /// </summary>
    public class SettingsScreen : UiScreen
    {
        [SerializeField] private FtueSystem ftue;

        /// <summary>Sahnedeki örnek (ana ekran ve duraklatma menüsü buradan açar).</summary>
        public static SettingsScreen Main { get; private set; }

        /// <summary>Kaydırıcı adımı (%).</summary>
        public const float Step = 5f;

        /// <summary>44: yayındaki gizlilik politikası (GitHub Pages; Play Console'daki adresle aynı, 42).</summary>
        public const string PrivacyUrl = "https://yemre-games.github.io/dice-bastion/privacy/";

        private Slider _music, _effects;
        private Label _musicValue, _effectsValue, _tipsNote, _about;
        private Button _screenFx;   // 71
        private Button _vibration, _notify, _lang, _tips, _privacy, _close, _howTo, _ads;
        // 71: dil listesi sayfası
        private VisualElement _langPage, _langList;
        private Button _langBack;
        private bool _fromRun;
        private VisualElement _notifyCell;   // 60
        private NotificationSystem _notifySys;

        // 57: Lisanslar sayfası
        public const string LicensesResource = "Licenses/Licenses";
        private VisualElement _mainPanel, _licPage, _licBody;
        private ScrollView _licScroll;
        private Button _licenses, _licBack;
        private bool _licBuilt;

        protected override string ViewName => "settings";
        protected override ShowMotion Motion => ShowMotion.Window;
        protected override VisualElement MotionCard => View?.Q(null, "menu__panel");

        /// <summary>Koşunun içinden (duraklatma) mı açıldı.</summary>
        public bool FromRun => _fromRun;

        // test
        public Slider MusicSlider => _music;
        public Slider EffectsSlider => _effects;
        public Button VibrationButton => _vibration;
        public Button NotifyButton => _notify;   // 60
        public Button TipsButton => _tips;
        public Button PrivacyButton => _privacy;
        public Button AdsButton => _ads;
        public Button LicensesButton => _licenses;
        public Button LicensesBackButton => _licBack;
        public bool LicensesOpen => _licPage != null && _licPage.style.display == DisplayStyle.Flex;
        public int LicensesParagraphs => _licBody != null ? _licBody.childCount : 0;
        public ScrollView LicensesScroll => _licScroll;

        protected override void Bind(VisualElement v)
        {
            _music = v.Q<Slider>("settings-music");
            _effects = v.Q<Slider>("settings-effects");
            _musicValue = v.Q<Label>("settings-music-value");
            _effectsValue = v.Q<Label>("settings-effects-value");
            _vibration = v.Q<Button>("settings-vibration");
            _notify = v.Q<Button>("settings-notify");   // 60
            _screenFx = v.Q<Button>("settings-screenfx");   // 71
            _notifyCell = v.Q<VisualElement>("settings-notify-cell");
            _lang = v.Q<Button>("settings-lang");   // 71
            _langPage = v.Q<VisualElement>("settings-lang-page");
            _langList = v.Q<VisualElement>("langs-list");
            _langBack = v.Q<Button>("langs-back");
            _tips = v.Q<Button>("settings-tips");
            _tipsNote = v.Q<Label>("settings-tips-note");
            _privacy = v.Q<Button>("settings-privacy");
            _about = v.Q<Label>("settings-about");
            _close = v.Q<Button>("settings-close");
            _howTo = v.Q<Button>("settings-howto");   // 50 (K7)
            _ads = v.Q<Button>("settings-ads");   // 46 (Adım 4)
            _mainPanel = v.Q<VisualElement>("settings-main");   // 57
            _licPage = v.Q<VisualElement>("settings-licenses-page");
            _licBody = v.Q<VisualElement>("licenses-body");
            _licScroll = v.Q<ScrollView>("licenses-scroll");
            _licenses = v.Q<Button>("settings-licenses");
            _licBack = v.Q<Button>("licenses-back");
            _licBuilt = false;

            foreach (var s in new[] { _music, _effects })
            {
                s.lowValue = 0f;
                s.highValue = 100f;
                s.pageSize = 0f;   // izleyiciye dokununca tutamaç oraya atlar
                s.fill = true;
            }
            _music.RegisterValueChangedCallback(OnMusic);
            _effects.RegisterValueChangedCallback(OnEffects);
            _effects.RegisterCallback<PointerUpEvent>(OnEffectsReleased, TrickleDown.TrickleDown);
            _vibration.clicked += OnVibration;
            if (_notify != null) _notify.clicked += OnNotify;
            if (_screenFx != null) _screenFx.clicked += OnScreenFx;   // 71
            _lang.clicked += OpenLanguages;   // 71
            if (_langBack != null) _langBack.clicked += CloseLanguages;
            BuildLanguages();
            _tips.clicked += OnTips;
            if (_privacy != null) _privacy.clicked += OnPrivacy;
            if (_howTo != null) _howTo.clicked += OnHowTo;
            if (_ads != null) _ads.clicked += OnAds;
            if (_licenses != null) _licenses.clicked += OpenLicenses;
            if (_licBack != null) _licBack.clicked += CloseLicenses;
            _close.clicked += Close;
        }

        protected override void Unbind()
        {
            if (_music != null) _music.UnregisterValueChangedCallback(OnMusic);
            if (_effects != null)
            {
                _effects.UnregisterValueChangedCallback(OnEffects);
                _effects.UnregisterCallback<PointerUpEvent>(OnEffectsReleased, TrickleDown.TrickleDown);
            }
            if (_vibration != null) _vibration.clicked -= OnVibration;
            if (_notify != null) _notify.clicked -= OnNotify;
            if (_screenFx != null) _screenFx.clicked -= OnScreenFx;   // 71
            if (_lang != null) _lang.clicked -= OpenLanguages;
            if (_langBack != null) _langBack.clicked -= CloseLanguages;
            if (_tips != null) _tips.clicked -= OnTips;
            if (_privacy != null) _privacy.clicked -= OnPrivacy;
            if (_close != null) _close.clicked -= Close;
            if (_howTo != null) _howTo.clicked -= OnHowTo;
            if (_ads != null) _ads.clicked -= OnAds;
            if (_licenses != null) _licenses.clicked -= OpenLicenses;
            if (_licBack != null) _licBack.clicked -= CloseLicenses;
        }

        /// <summary>46 (Adım 4): REKLAM TERCİHLERİ.</summary>
        private void OnAds()
        {
            if (PrivacyScreen.Main != null) PrivacyScreen.Main.OpenPreferences();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Main = this;
            BackKey.Register(BackKey.SettingsPriority, OnBack);
            _notifySys = NotificationSystem.Main != null ? NotificationSystem.Main : FindFirstObjectByType<NotificationSystem>();
            if (_notifySys != null) _notifySys.Changed += OnNotifyChanged;
        }

        protected override void OnDisable()
        {
            BackKey.Unregister(OnBack);
            if (_notifySys != null) _notifySys.Changed -= OnNotifyChanged;
            if (Main == this) Main = null;
            base.OnDisable();
        }

        /// <summary>Pencereyi açar. <paramref name="fromRun"/>: duraklatma menüsünden (SHOW TIPS AGAIN gizli).</summary>
        public void Show(bool fromRun)
        {
            if (View == null) return;
            _fromRun = fromRun;
            ShowLicensesPage(false);
            ShowLanguagesPage(false);   // 71
            Refresh();
            SetShown(true);
        }

        public void Close() => SetShown(false);

        private bool OnBack()
        {
            if (!IsShown) return false;
            if (_licPage != null && _licPage.style.display == DisplayStyle.Flex) { CloseLicenses(); return true; }   // 57
            if (LanguagesOpen) { CloseLanguages(); return true; }   // 71
            Close();
            return true;
        }

        protected override void OnLanguageChanged()
        {
            if (IsShown) Refresh(keepTipsNote: true);
        }

        private void Refresh(bool keepTipsNote = false)
        {
            if (View == null) return;
            _music.SetValueWithoutNotify(Snap(AudioPrefs.Music * 100f));
            _effects.SetValueWithoutNotify(Snap(AudioPrefs.Effects * 100f));
            ShowValue(_musicValue, _music.value);
            ShowValue(_effectsValue, _effects.value);

            // 73 (T5): iOS 1. sürümde titreşim yok → TİTREŞİM sütunu gizli (Android aynen)
            if (_vibration.parent != null)
                _vibration.parent.style.display = AppPlatform.HapticsSupported ? DisplayStyle.Flex : DisplayStyle.None;
            bool hap = AudioPrefs.HapticsOn;
            _vibration.text = Loc.T(hap ? "ON" : "OFF");
            _vibration.EnableInClassList("button--primary", hap);
            _vibration.EnableInClassList("button--off", !hap);

            // 71: ekran efekti (kamera sarsıntısı + kenar parlaması)
            if (_screenFx != null)
            {
                bool sfx = ScreenEffects.Enabled;
                _screenFx.text = Loc.T(sfx ? "ON" : "OFF");
                _screenFx.EnableInClassList("button--primary", sfx);
                _screenFx.EnableInClassList("button--off", !sfx);
            }

            // 60: bildirimler (kapatma anahtarı kapalıysa sütun gizli)
            if (_notify != null)
            {
                bool active = _notifySys != null && _notifySys.Active;
                if (_notifyCell != null) _notifyCell.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
                bool non = active && _notifySys.WillNotify;
                _notify.text = Loc.T(non ? "ON" : "OFF");
                _notify.EnableInClassList("button--primary", non);
                _notify.EnableInClassList("button--off", !non);
            }

            _lang.text = Loc.Upper(Loc.NativeName(Loc.Current)) + "  ›";   // 71
            RefreshLanguages();

            _tips.style.display = _fromRun ? DisplayStyle.None : DisplayStyle.Flex;
            bool noted = keepTipsNote && !_tips.enabledSelf;   // ipuçları bu açılışta sıfırlandıysa not kalsın
            _tips.SetEnabled(!noted);
            _tipsNote.text = noted ? Loc.T("Tips will show again.") : "";
            _tipsNote.style.display = noted && !_fromRun ? DisplayStyle.Flex : DisplayStyle.None;

            _about.text = Loc.F("Version {0}", Application.version);   // 57: ses / yazı tipi teşekkürü Lisanslar sayfasında
        }

        private static float Snap(float v) => Mathf.Clamp(Mathf.Round(v / Step) * Step, 0f, 100f);

        private static void ShowValue(Label l, float v) => l.text = Loc.F("{0}%", Mathf.RoundToInt(v));

        private void OnMusic(ChangeEvent<float> e)
        {
            float v = Snap(e.newValue);
            if (!Mathf.Approximately(v, e.newValue)) _music.SetValueWithoutNotify(v);
            AudioPrefs.Music = v / 100f;
            ShowValue(_musicValue, v);
        }

        private void OnEffects(ChangeEvent<float> e)
        {
            float v = Snap(e.newValue);
            if (!Mathf.Approximately(v, e.newValue)) _effects.SetValueWithoutNotify(v);
            AudioPrefs.Effects = v / 100f;
            ShowValue(_effectsValue, v);
        }

        /// <summary>K3: efekt düzeyi bırakılınca duyulsun.</summary>
        private void OnEffectsReleased(PointerUpEvent e) => Sfx.Emit(SfxId.Select);

        private void OnVibration()
        {
            bool on = !AudioPrefs.HapticsOn;
            AudioPrefs.HapticsOn = on;
            if (on) Haptics.Play(HapticKind.Medium);
            Refresh(keepTipsNote: true);
        }

        /// <summary>71: ekran efekti aç / kapa (kapanınca o anki parlama söner).</summary>
        private void OnScreenFx()
        {
            ScreenEffects.Enabled = !ScreenEffects.Enabled;
            if (!ScreenEffects.Enabled) DiceSiege.Fx.ScreenFx.Clear();
            Refresh(keepTipsNote: true);
        }

        /// <summary>60: AÇIK → izin yoksa Android'in penceresi (kalıcı retse telefonun bildirim ayarı); KAPALI → planlanmaz.</summary>
        private void OnNotify()
        {
            if (_notifySys == null) return;
            if (_notifySys.WillNotify) _notifySys.TurnOff();
            else _notifySys.TurnOn(NotificationSystem.Moment.None);
            Refresh(keepTipsNote: true);
        }

        private void OnNotifyChanged()
        {
            if (IsShown) Refresh(keepTipsNote: true);
        }

        // 60: telefonun ayarından dönünce izin değişmiş olabilir
        private void OnApplicationFocus(bool focus)
        {
            if (focus && IsShown) Refresh(keepTipsNote: true);
        }

        // ------------------------------------------------------------------ 71: dil listesi

        /// <summary>71: dil listesi sayfası açık mı (test).</summary>
        public bool LanguagesOpen => _langPage != null && _langPage.style.display == DisplayStyle.Flex;
        public Button LanguageButton => _lang;

        /// <summary>71: listenin düğmeleri (bir kez kurulur; her dil kendi adıyla, no-loc).</summary>
        private void BuildLanguages()
        {
            if (_langList == null) return;
            _langList.Clear();
            foreach (var lang in Loc.All)
            {
                var l = lang;
                var b = new Button(() => PickLanguage(l)) { name = "lang-" + Loc.NativeName(l) };
                b.AddToClassList("button");
                b.AddToClassList("langs__item");
                b.AddToClassList(Loc.NoLocClass);
                b.text = Loc.NativeName(l).ToUpper(System.Globalization.CultureInfo.InvariantCulture);
                if (l == Language.Turkish) b.text = "TÜRKÇE";
                if (l == Language.Russian) b.text = "РУССКИЙ";
                b.userData = l;
                _langList.Add(b);
            }
        }

        private void RefreshLanguages()
        {
            if (_langList == null) return;
            foreach (var c in _langList.Children())
                if (c.userData is Language l) c.EnableInClassList("button--primary", l == Loc.Current);
        }

        /// <summary>71: dil seçilir ve Ayarlar'a dönülür.</summary>
        public void PickLanguage(Language lang)
        {
            Loc.Set(lang);
            ShowLanguagesPage(false);
            Refresh(keepTipsNote: true);
        }

        public void OpenLanguages()
        {
            if (_langPage == null) return;
            RefreshLanguages();
            ShowLanguagesPage(true);
        }

        public void CloseLanguages() => ShowLanguagesPage(false);

        private void ShowLanguagesPage(bool on)
        {
            if (_langPage != null) _langPage.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (_mainPanel != null) _mainPanel.style.display = on || LicensesOpen ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>50 (K7): "Nasıl oynanır" sayfası (Ayarlar'ın üstünde açılır).</summary>
        private void OnHowTo()
        {
            if (HowToScreen.Main != null) HowToScreen.Main.Show();
        }

        /// <summary>57: Lisanslar sayfasını açar (metin ilk açılışta bir kez kurulur).</summary>
        public void OpenLicenses()
        {
            if (_licPage == null) return;
            BuildLicenses();
            ShowLicensesPage(true);
            if (_licScroll != null) _licScroll.scrollOffset = Vector2.zero;
        }

        /// <summary>57: Ayarlar'a döner.</summary>
        public void CloseLicenses() => ShowLicensesPage(false);

        private void ShowLicensesPage(bool on)
        {
            if (_licPage != null) _licPage.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (_mainPanel != null) _mainPanel.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>57: metni paragraflara böler (tek dev etiket yerine: metin örgüsü sınırı ve kaydırma akıcılığı).
        /// "## " başlık, "### " alt başlık, öbürleri paragraf; paragraflar boş satırla ayrılır.</summary>
        private void BuildLicenses()
        {
            if (_licBuilt || _licBody == null) return;
            _licBuilt = true;
            _licBody.Clear();
            var ta = Resources.Load<TextAsset>(LicensesResource);
            string text = ta != null ? ta.text.Replace("\r", "") : "";
            if (ta == null) Debug.LogWarning("[SETTINGS] licenses text missing: Resources/" + LicensesResource);
            foreach (var raw in text.Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                string p = raw.Trim();
                if (p.Length == 0) continue;
                string cls = "licenses__text";
                if (p.StartsWith("### ")) { cls = "licenses__sub"; p = p.Substring(4); }
                else if (p.StartsWith("## ")) { cls = "licenses__head"; p = p.Substring(3); }
                var l = new Label(p);
                l.AddToClassList(cls);
                l.AddToClassList("no-loc");
                l.pickingMode = PickingMode.Ignore;
                l.enableRichText = false;
                _licBody.Add(l);
            }
        }

        /// <summary>44: gizlilik politikasını telefonun tarayıcısında açar.</summary>
        private void OnPrivacy() => Application.OpenURL(PrivacyUrl);

        private void OnTips()
        {
            if (ftue != null) ftue.ResetTips();
            _tips.SetEnabled(false);
            _tipsNote.text = Loc.T("Tips will show again.");
            _tipsNote.style.display = DisplayStyle.Flex;
        }
    }
}
