using System;
using DiceSiege.Ads;
using DiceSiege.Core;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 46 (K3, Adım 4): yaş ve rıza. Geliştiricinin kararları: ilk açılışta; doğum yılı (tarafsız, varsayılan seçili yıl yok,
    /// sonra değiştirilemez); 13 altı çocuk ayarı, 18 altı genç ayarı ve kişiselleştirme yok; 18+ rıza iki adımda.
    /// <list type="number">
    /// <item>DOĞUM YILIN (herkes, bir kez; klavyeyle 4 hane, sayı klavyesi; geliştirici: "klavyeyle girsinler")</item>
    /// <item>GİZLİLİK: aydınlatma, "OKUDUM, ANLADIM" (herkes; metin sürümü değişirse yeniden)</item>
    /// <item>18+: AB / İngiltere / İsviçre'de Google'ın formu (UMP), diğer her yerde KİŞİSELLEŞTİRİLMİŞ REKLAM: "KABUL EDİYORUM" /
    /// "REDDEDİYORUM" (eşit düğmeler)</item>
    /// </list>
    /// Sonra reklam servisi başlar (<see cref="AdService.Begin"/>). Akış sürerken oyun durur ve ilk açılışın brifingi bekler
    /// (<see cref="Blocking"/>, <see cref="FlowDone"/>). Ayarlar'daki REKLAM TERCİHLERİ: AB'de Google'ın formu, 18+ başka yerde
    /// rıza ekranı, 18 altında aydınlatma.
    /// <para>54 (Google'ın önerisi ve Unity örneği; geliştirici: "olabildiğince garantiye almak istiyorum"): sorgu gönderilir
    /// gönderilmez önceki oturumun saklı izniyle reklam başlar (ağ beklenmez); sorgu hata verse de saklı izin geçerli; ilk açılışta
    /// geç gelen cevap da kullanılır; başlamadıysa yeniden deneme her sakin anda (menü, brifing, draft, dükkan, duraklatma,
    /// Devam Et, özet), 2 → 4 → … en çok 60 sn arayla; uygulamaya dönünce, internet gelince ve reklam düğmesine basınca hemen.
    /// AB'de Google'ın formu ve 18+ rıza ekranı koşu sırasında açılmaz, menüde açılır (o arada genel reklam).</para>
    /// <para>55 (K2, geliştirici: "Açık rızayla (Önerilen)"): reklam adımından sonra 18+ oyuncuya ayrı soru, OYUNU İYİLEŞTİRME
    /// VERİLERİ (Firebase analiz + çökme raporu; Kabul / Ret eşit ve sarı, varsayılan kapalı). AB'de de sorulur (Google'ın formu
    /// reklam içindir; rıza modu ayrıca UMP'den). 18 altında sorulmaz, toplanmaz. Cevaba göre <see cref="FirebaseGate.Apply"/>.
    /// Ayarlar → REKLAM TERCİHLERİ reklam adımından sonra bu soruyu da açar. Önceden reklam rızası verenlere (cevapsızsa) bir
    /// kez menüde sorulur; koşu sırasında açılmaz.</para>
    /// <para>71 (1.2; geliştirici: "4 ekrandan 2ye insin sorun yok eğer yasal bir yükümlülük oluşturmayacaksa", "hukuki olarak sorun
    /// yaratmayacak ve oyuncuyu fazla ekranla boğmayacak optimum şekilde"): ilk açılış iki ekran. (1) BAŞLANGIÇ: doğum yılı + ayrı
    /// "Aydınlatma metni" başlığı altında kısa aydınlatma (Kanun m.10'un unsurları: sorumlu, amaç, alıcı / yurt dışı, toplama yöntemi
    /// ve hukuki sebep, haklar) + TAM METİN / GİZLİLİK POLİTİKASI + OKUDUM, ANLADIM (onay değil, İlke Kararı 2026/347).
    /// (2) AÇIK RIZA: ayrı başlık; her amaç ayrı kartta ayrı beyan, eşit iki düğme, hiçbiri önceden seçili değil; DEVAM ET bütün kartlar
    /// cevaplanınca. AB'de reklam kartı yok (Google'ın formu), 18 altında ikinci ekran yok. Ayarlar → REKLAM TERCİHLERİ aynı ekranı açar
    /// (mevcut seçimler işaretli).</para>
    /// <para>73 (1.3, Meta SDK; geliştirici: "böyle oyuncuyu çok boğmuyor mu 3 tane rıza sorusu bunları teke falan düşüremiyor muyuz
    /// hukuki olarak bir sorun yaşamadan", "B'yi yapalım hukuki sorun yoksa rehber de bunu öneriyormuş"): iki ya da daha çok soru
    /// varsa önce ÖZET katmanı (KVKK Çerez Rehberi 7.3'ün "kabul et / reddet / tercihler" örneği, CNIL 2020-092 §26–28): amaçlar
    /// ve alıcılar madde madde, eşit HEPSİNİ KABUL ET / HEPSİNİ REDDET (tek dokunuşta biter), "Tek tek seç ›" ile bugünkü kartlar
    /// (ikinci katman). Kayıt yine amaç başına. Tek soru (ör. 1.2 oyuncusuna yalnız Meta) ve Ayarlar → REKLAM TERCİHLERİ doğrudan
    /// kartları açar. Kartlardan geri tuşu özete döner.</para>
    /// Kayıt <see cref="PrivacyPrefs"/>'te (ilerleme dosyasına dokunulmaz).
    /// </summary>
    public class PrivacyScreen : UiScreen
    {
        public static PrivacyScreen Main { get; private set; }

        /// <summary>İlk açılış akışı bitmedi: brifing ve oyun bekler.</summary>
        public static bool Blocking => Main != null && Main._blocking;

        /// <summary>İlk açılış akışı bitti (brifing açılabilir).</summary>
        public static event Action FlowDone;

        /// <summary>71: Age = başlangıç ekranı (yaş + kısa aydınlatma), Notice = tam aydınlatma metni (salt okunur),
        /// Consent = açık rıza kartları.</summary>
        public enum Mode { None, Age, Notice, Wait, Consent }

        /// <summary>Geri tuşunda her pencereden önce; akış sürerken geri tuşu bir şey yapmaz.</summary>
        private const int BackPriority = 120;
        /// <summary>UMP'nin cevabını bu kadar bekler (sn, gerçek zaman). 54: 6 → 3 (geliştirici: "Kısa bekle, yine sor").</summary>
        private const float WaitSeconds = 3f;
        /// <summary>54: reklam başlamamışsa yeniden deneme: ilk aralık (sn), her denemede iki katı, en çok <see cref="RetryMaxSeconds"/>.</summary>
        private const float RetryFirstSeconds = 2f;
        private const float RetryMaxSeconds = 60f;
        /// <summary>54: sessiz sorgunun cevabı bu kadar gelmezse beklenmez (geç gelirse yine kullanılır).</summary>
        private const float QuietWaitSeconds = 20f;
        /// <summary>71: rıza soruları menüde bu kadar (sn, gerçek zaman) kalındıktan sonra açılır.</summary>
        private const float MenuCalmSeconds = 1.2f;
        /// <summary>Kabul edilen yıllar: bu yıl → 120 yıl önce.</summary>
        private const int OldestYears = 120;

        // 46 (Adım 4): resmî metinler (geliştirici: "Metinleri daha resmi yazar mısın"); TR karşılıkları Loc_TR'de.
        // Geliştiricinin adı oyunda görünmez, gizlilik politikasında kalır (geliştirici: "adım oyunda direkt görünmesin").
        // 15.10: rızasız ve 18 altı oyuncuya genel (kişiselleştirilmemiş) reklam + hukuki sebep paragrafı (geliştirici: "Oynar, genel reklam", "daha resmi bir şekilde yaz").
        private const string NoticeText =
            "Data controller: Yemre Games\n\nThe game uses the Google AdMob service to display ads. For this purpose, your device's advertising ID, your approximate location derived from your IP address and information about your interactions with ads are collected automatically by Google and processed on servers outside your country in order to display and measure ads and to prevent abuse. Your game progress is stored only on your device.\n\nPersonalized ads are shown only if you have given your explicit consent; personalized ads are not shown to users under the age of 18. If you do not give your explicit consent, ads will continue to be shown in the game; however, these ads are selected on the basis of the content of the game and your approximate location rather than your interests, and your advertising ID is processed solely for the purposes of limiting how often ads are shown, aggregated reporting and preventing abuse.\n\nIf you give your explicit consent, information about how you play the game and crash reports are collected, together with app and device identifiers, through the Google Firebase services (Google Analytics for Firebase and Firebase Crashlytics) in order to improve the game and fix errors, and are processed on servers outside your country. This data is not collected from users under the age of 18 or from users who have not given their explicit consent. When the game starts, it downloads a file containing game settings (such as difficulty values) from our website; apart from the technical connection information required for any internet request (such as your IP address), no identifier is sent with this request.\n\nThe processing of personal data for personalized ads and for game improvement data is based on your explicit consent. The processing of personal data for non-personalized ads is based on our legitimate interest in sustaining the game, which is offered free of charge, through advertising revenue, pursuant to Article 5(2)(f) of the Turkish Personal Data Protection Law No. 6698 (the “Law”).\n\nYou may exercise your rights under applicable data protection law, including Article 11 of the Law, by writing to the e-mail address above. Further details are available in the Privacy Policy.";
        private const string ConsentText =
            "Do you give your explicit consent to Google processing your advertising ID and ad interaction information to show you personalized ads based on your interests, and to this data being transferred to servers outside your country for this purpose?\n\nGiving your explicit consent is not required. If you do not give your explicit consent, ads will continue to be shown in the game; however, these ads are selected on the basis of the content of the game and your approximate location rather than your interests. Not giving your explicit consent will not affect your use of the game in any way. You may withdraw your explicit consent at any time under Settings > Ad Preferences.";
        // 55 (K2): "Oyunu iyileştirme verileri" (analiz + çökme raporu). 71: ConsentText / AnalyticsText v1 metinleri (önceki cevapların
        // metni, kayıt için); 1.2'den itibaren ekranda soru + not ayrı (aşağıda).
        private const string AnalyticsText =
            "Do you give your explicit consent to the collection of information about how you play the game (such as the levels you start and finish, the game currency you earn and spend, and the ads you watch) and of crash reports, together with app and device identifiers, by Google through the Firebase services (Google Analytics for Firebase and Firebase Crashlytics) in order to improve the game and fix errors, and to this data being transferred to servers outside your country for this purpose?\n\nGiving your explicit consent is not required. If you do not give your explicit consent, this data is not collected, and this will not affect your use of the game in any way. You may withdraw your explicit consent at any time under Settings > Ad Preferences.";
        private const string AgeText =
            "Please enter your year of birth. This information is used only to select ads appropriate for you; it is stored on your device and is not sent anywhere.";
        // 71 (1.2; geliştirici: "daha az metinle", "korkunç ve karmakarışık" olmasın): sade dil. İlk açılışta kısa aydınlatma
        // (ilk katman: kim + amaç + alıcı; KVKK Aydınlatma duyurusu: "temel bilgilerin (örneğin veri sorumlusunun kimliği ve veri
        // işlemenin amacı)"), ayrıntılar tam metinde (NoticeText). Rıza soruları Level 1–3'ten sonra, tek cümle (v2 metinleri).
        private const string WelcomeNote =
            "Dice Bastion is published by Yemre Games. The game is free and supported by ads; Google, which shows the ads, uses some device information for this.";
        private const string AdsAsk =
            "Should ads be picked based on your interests? If you say no, you will see the same number of ads, they just won't be picked for you. (Google uses your advertising ID for this; the data is processed outside your country.)";
        private const string AnalyticsAsk =
            "Would you like to help us improve the game by sending gameplay statistics and crash reports to Google? (The data is processed outside your country.)";
        // 73 (1.3, Meta SDK; geliştirici: "fazla kalabalıklaşmasın ekran"): tek cümle, diğer kartlarla aynı biçim.
        private const string MetaAsk =
            "Can we share with Meta (Facebook, Instagram) that you installed and opened the game, so we can measure our ads there? (Meta uses your advertising ID; the data is processed outside your country.)";
        // 73: tam aydınlatma metnine eklenen paragraf (NoticeText'in sonuna; diğer dillerdeki uzun metin değişmesin diye ayrı anahtar).
        private const string MetaNotice =
            "Meta: If you are 18 or older, outside the EEA, the UK and Switzerland, and you give your explicit consent, the Meta SDK sends information that you installed and opened the game, together with your advertising ID and device information, to Meta Platforms in order to measure and improve our ads on Facebook and Instagram; this data is processed on servers outside your country. The legal basis is your explicit consent. Without your consent the Meta SDK is not started and no data is sent to Meta. You may withdraw your consent at any time under Settings > Ad Preferences.";
        // 73: özet katmanı (ilk katman): amaçlar ve alıcılar madde madde; ayrıntı kartlarda ve tam metinde.
        private const string SummaryLead = "If you allow:";
        private const string SummaryAds = "Ads are picked based on your interests (Google)";
        private const string SummaryAnalytics = "Gameplay statistics and crash reports are sent to help improve the game (Google)";
        private const string SummaryMeta = "That you installed and opened the game is shared to measure our ads (Meta: Facebook, Instagram)";
        private const string SummaryNote =
            "Your advertising ID and device identifiers are used; the data is processed outside your country. If you say no, you see the same number of ads and the whole game stays open.";
        // 73 (geliştirici: "2 olsun yasal bir sorunu yoksa … oyuncu oyunun ortasında yaparsa bunu tüm leveli gider"): Meta bu oturumda
        // başlamışsa ve oyuncu Ayarlar'da HAYIR'ı seçtiyse alt satırda not (SDK'da oturum içi durdurma yok; otomatik olaylar ve reklam
        // kimliği hemen kapanır, kalıcı kayıt kapalı yazılır, sonraki açılışta SDK hiç başlamaz).
        private const string MetaRestartNote = "Sharing with Meta stops completely the next time you open the game.";
        private const string ChoicesFooter =
            "You can change this at any time in Settings > Ad Preferences.";

        private Label _title, _text, _long, _wait, _error, _adsText, _anaText, _footer, _note;
        private ScrollView _scroll, _cards;
        private TextField _year;
        private VisualElement _textScroll, _links, _adsCard, _anaCard, _noteBox;
        private Button _link, _noteLink, _details, _adsYes, _adsNo, _anaYes, _anaNo, _ok;
        // 73: Meta kartı
        private VisualElement _metaCard;
        private Label _metaText;
        private Button _metaYes, _metaNo;
        private bool _showMeta;
        private int _metaPick = -1;
        // 73: özet katmanı (HEPSİNİ KABUL ET / HEPSİNİ REDDET / Tek tek seç)
        private VisualElement _summary;
        private Label _sumLead, _sumList, _sumNote;
        private Button _allYes, _allNo, _oneByOne;
        private bool _detailed;

        private Mode _mode;
        private bool _blocking, _firstRun, _busy, _fromSettings;
        private int _pickedYear;
        // 71: rıza ekranında gösterilen kartlar ve seçimler (-1 seçilmedi, 0 hayır, 1 evet)
        private bool _showAds, _showAna;
        // 71: tam metin nereden açıldı (0 Ayarlar: kapanır, 1 başlangıç, 2 rıza ekranı) ve menüde geçen süre
        private int _noticeReturn;
        private float _menuSince = -1f;
        private int _adsPick = -1, _anaPick = -1;
        private float _scaleBefore = 1f, _waitUntil, _nextRetry;
        // 54
        private int _retryStep;
        private bool _asking, _menuStepPending, _wasOnline = true;
        private float _askUntil;

        /// <summary>54 (test): yeniden deneme sayısı (son başarıdan beri) ve menüye bırakılan adım.</summary>
        public int RetryStep => _retryStep;
        public bool MenuStepPending => _menuStepPending;
        public float NextRetryIn => Mathf.Max(0f, _nextRetry - Time.realtimeSinceStartup);
        private RunController _run;
        private bool _skippedForAutomation;

        protected override string ViewName => "privacy";
        protected override ShowMotion Motion => ShowMotion.Fade;

        // test
        public Mode Current => _mode;
        public string TitleText => _title != null ? _title.text : null;
        public string BodyText => _mode == Mode.Notice ? _long?.text : _mode == Mode.Age ? _note?.text : _adsText?.text;
        public Button OkButton => _ok;
        public Button LinkButton => _link;
        public Button FullButton => _noteLink;
        public Button DetailsButton => _details;
        public Button AdsYes => _adsYes;
        public Button AdsNo => _adsNo;
        public Button AnalyticsYes => _anaYes;
        public Button AnalyticsNo => _anaNo;
        public bool AdsCardShown => _mode == Mode.Consent && _showAds && _detailed;
        public bool AnalyticsCardShown => _mode == Mode.Consent && _showAna && _detailed;
        public Button MetaYes => _metaYes;
        public Button MetaNo => _metaNo;
        public bool MetaCardShown => _mode == Mode.Consent && _showMeta && _detailed;
        /// <summary>73 (test): özet katmanı açık.</summary>
        public bool SummaryShown => _mode == Mode.Consent && !_detailed;
        public Button AcceptAllButton => _allYes;
        public Button RejectAllButton => _allNo;
        public Button OneByOneButton => _oneByOne;
        public string SummaryText => _sumList != null ? _sumList.text : null;
        public TextField YearField => _year;
        public string ErrorText => _error != null ? _error.text : null;
        public int PickedYear => _pickedYear;

        protected override void Bind(VisualElement v)
        {
            _title = v.Q<Label>("privacy-title");
            _text = v.Q<Label>("privacy-text");
            _textScroll = v.Q("privacy-text-scroll");
            _long = v.Q<Label>("privacy-long");
            _wait = v.Q<Label>("privacy-wait");
            _scroll = v.Q<ScrollView>("privacy-scroll");
            _year = v.Q<TextField>("privacy-year");
            _error = v.Q<Label>("privacy-error");
            _links = v.Q("privacy-links");
            _link = v.Q<Button>("privacy-link");
            _noteBox = v.Q("privacy-note-box");
            _note = v.Q<Label>("privacy-note");
            _noteLink = v.Q<Button>("privacy-note-link");
            _details = v.Q<Button>("privacy-details");
            _cards = v.Q<ScrollView>("privacy-cards");
            _adsCard = v.Q("privacy-card-ads");
            _adsText = v.Q<Label>("privacy-card-ads-text");
            _adsYes = v.Q<Button>("privacy-ads-yes");
            _adsNo = v.Q<Button>("privacy-ads-no");
            _anaCard = v.Q("privacy-card-analytics");
            _anaText = v.Q<Label>("privacy-card-analytics-text");
            _anaYes = v.Q<Button>("privacy-analytics-yes");
            _anaNo = v.Q<Button>("privacy-analytics-no");
            _metaCard = v.Q("privacy-card-meta");
            _metaText = v.Q<Label>("privacy-card-meta-text");
            _metaYes = v.Q<Button>("privacy-meta-yes");
            _metaNo = v.Q<Button>("privacy-meta-no");
            _summary = v.Q("privacy-summary");
            _sumLead = v.Q<Label>("privacy-summary-lead");
            _sumList = v.Q<Label>("privacy-summary-list");
            _sumNote = v.Q<Label>("privacy-summary-note");
            _allYes = v.Q<Button>("privacy-all-yes");
            _allNo = v.Q<Button>("privacy-all-no");
            _oneByOne = v.Q<Button>("privacy-one-by-one");
            _footer = v.Q<Label>("privacy-footer");
            _ok = v.Q<Button>("privacy-ok");
            _link.clicked += OnLink;
            _noteLink.clicked += OnFull;
            _details.clicked += OnDetails;
            _adsYes.clicked += OnAdsYes;
            _adsNo.clicked += OnAdsNo;
            _anaYes.clicked += OnAnaYes;
            _anaNo.clicked += OnAnaNo;
            _metaYes.clicked += OnMetaYes;
            _metaNo.clicked += OnMetaNo;
            _allYes.clicked += OnAllYes;
            _allNo.clicked += OnAllNo;
            _oneByOne.clicked += OnOneByOne;
            _ok.clicked += OnOk;
            _year.keyboardType = TouchScreenKeyboardType.NumberPad;
            _year.hideMobileInput = true;
            _year.selectAllOnFocus = false;
            _year.selectAllOnMouseUp = false;
            _year.RegisterValueChangedCallback(OnYearChanged);
        }

        protected override void Unbind()
        {
            if (_link != null) _link.clicked -= OnLink;
            if (_noteLink != null) _noteLink.clicked -= OnFull;
            if (_details != null) _details.clicked -= OnDetails;
            if (_adsYes != null) _adsYes.clicked -= OnAdsYes;
            if (_adsNo != null) _adsNo.clicked -= OnAdsNo;
            if (_anaYes != null) _anaYes.clicked -= OnAnaYes;
            if (_anaNo != null) _anaNo.clicked -= OnAnaNo;
            if (_metaYes != null) _metaYes.clicked -= OnMetaYes;
            if (_metaNo != null) _metaNo.clicked -= OnMetaNo;
            if (_allYes != null) _allYes.clicked -= OnAllYes;
            if (_allNo != null) _allNo.clicked -= OnAllNo;
            if (_oneByOne != null) _oneByOne.clicked -= OnOneByOne;
            if (_ok != null) _ok.clicked -= OnOk;
            if (_year != null) _year.UnregisterValueChangedCallback(OnYearChanged);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Main = this;
            // ilk açılış: yaş ya da aydınlatma eksikse oyun ve brifing beklesin (koşu Start'ta başlar; bu daha önce)
            _blocking = View != null && (!PrivacyPrefs.HasAge || PrivacyPrefs.NeedsNotice);
            BackKey.Register(BackPriority, OnBack);
        }

        protected override void OnDisable()
        {
            BackKey.Unregister(OnBack);
            if (Main == this) Main = null;
            base.OnDisable();
        }

        private void Start()
        {
            _run = FindFirstObjectByType<RunController>();
            if (View == null) return;
            SkipForAutomation();   // VR: reklam / analitik yok; yaş ve izin akışı açılmaz
        }

        private void Update()
        {
            if (View == null || _skippedForAutomation) return;
            if (IsShown && Time.timeScale != 0f) Time.timeScale = 0f;   // koşu bizden sonra başladıysa da oyun dursun
            float now = Time.realtimeSinceStartup;
            if (_mode == Mode.Wait && now > _waitUntil)
            {
                AdService.Log("privacy: UMP timeout");
                ContinueWithoutRegion();   // 54: rıza yine sorulur; geç gelen cevap da kullanılır
                return;
            }
            // 54: sessiz sorgu cevapsız kaldı: beklenmez (geç gelirse yine kullanılır), yeniden denenir
            if (_asking && _mode == Mode.None && now > _askUntil)
            {
                AdService.Log("privacy: UMP no answer");
                _asking = false;
                _busy = false;
                ScheduleRetry();
            }
            var ads = AdService.Instance;
            if (ads == null) return;
            bool online = ads.Online;
            if (online && !_wasOnline) _nextRetry = 0f;   // 54: internet geldi
            _wasOnline = online;
            // 71: menüde geçen süre (rıza soruları menüye girer girmez değil, ekran oturunca)
            // 72: Level 1'in zafer özeti de sayılır: Market dersinden önce sorulur (başka özetlerde geçiş reklamı / Devam Et
            // teklifiyle çakışmasın diye yalnız Level 1; sonrası eskisi gibi menüde)
            bool level1Win = _run != null && _run.State == RunState.Victory && !_run.LastResult.Endless && _run.LastResult.Number == 1;
            // 72 (geliştirici: "rıza ekranını tutorialdan sonraya koyalım direkt"): eğitim bitince, Level 1 başlamadan
            bool trainingEnd = DiceSiege.Run.TrainingSystem.ConsentWindow;
            if (_run != null && (_run.State == RunState.Menu || level1Win || trainingEnd)) { if (_menuSince < 0f) _menuSince = now; }
            else _menuSince = -1f;
            if (_busy || IsShown || _blocking) return;
            // 71: rıza soruları: menüde (en az MenuCalmSeconds), cevaplanana kadar. 72: Level 1 geçilince, özet ekranında da
            if (_menuSince >= 0f && now - _menuSince >= MenuCalmSeconds && AskChoicesIfDue(false)) return;
            bool calm = AdService.Busy == null || !AdService.Busy();   // 53: dalga sürerken ağ işi başlamaz
            // 54: AB'de Google'ın formu ya da 18+ rıza ekranı koşu sırasında açılmaz; menüye gelince
            if (_menuStepPending && (_run == null || _run.State == RunState.Menu))
            {
                _menuStepPending = false;
                ConsentStep(silent: true);
                return;
            }
            if (ads.Started || ads.Starting || _menuStepPending) return;
            // 54: reklam başlamadıysa her sakin anda yeniden dene (önce yalnız menüde, 20 sn'de bir); aralığı cevap belirler
            if (!calm || !online || now < _nextRetry) return;
            AdService.Log("privacy: retry " + (_retryStep + 1));
            ConsentStep(silent: true);
        }

        /// <summary>54: sonraki deneme: 2 → 4 → 8 … en çok 60 sn.</summary>
        private void ScheduleRetry()
        {
            float wait = Mathf.Min(RetryMaxSeconds, RetryFirstSeconds * Mathf.Pow(2f, _retryStep));
            _nextRetry = Time.realtimeSinceStartup + wait;
            if (wait < RetryMaxSeconds) _retryStep++;
        }

        /// <summary>54: reklam henüz başlamadıysa yeniden denemeyi hemen yap (reklam düğmesine basıldı).</summary>
        public static void RetryNow()
        {
            var m = Main;
            if (m != null) m._nextRetry = 0f;
        }

        /// <summary>54: uygulamaya dönünce (arka plandan) reklam başlamadıysa hemen yeniden dene (açılıştaki çağrı sayılmaz).</summary>
        private void OnApplicationPause(bool paused)
        {
            if (paused) { _wentBackground = true; return; }
            if (_wentBackground) _nextRetry = 0f;
        }
        private bool _wentBackground;

        // ------------------------------------------------------------------ akış

        private void BeginFirstRun()
        {
            _firstRun = true;
            _busy = true;
            if (!PrivacyPrefs.HasAge || PrivacyPrefs.NeedsNotice) ShowStart();   // 71: yaş + kısa aydınlatma tek ekranda
            else ConsentStep(silent: false);
        }

        /// <summary>Bölgeyi sorar; gerekirse rıza ekranı ya da Google'ın formu; sonra reklam servisi.</summary>
        private void ConsentStep(bool silent)
        {
            _busy = true;
            _asking = true;
            _askUntil = Time.realtimeSinceStartup + QuietWaitSeconds;
            if (!silent) ShowWait();
            bool underAge = PrivacyPrefs.UnderAge;
            ConsentGate.Update(underAge, result =>
            {
                _asking = false;
                FirebaseGate.Apply("region " + result);   // 55: AB'de rıza modu UMP'den
                MetaGate.Apply("region " + result);       // 73: AB'de hiç başlamaz
                // 54: zaman aşımından sonra gelen cevap da kullanılır (sessizce: ekran açılmaz, koşu bölünmez)
                bool quiet = silent || _mode != Mode.Wait;
                bool later = quiet && (IsShown || (_run != null && _run.State != RunState.Menu));   // şimdi ekran açılmaz
                switch (result)
                {
                    case ConsentGate.Result.Error:
                        // 54 (Google'ın önerisi): sorgu düştü; önceki oturumun izni varsa reklam yine başlar
                        if (quiet) { StartAds(); if (_mode != Mode.Consent) _busy = false; if (!AdsOn) ScheduleRetry(); AskChoicesIfDue(later); }
                        else ContinueWithoutRegion();
                        break;
                    case ConsentGate.Result.Regulated:
                        if (underAge) { if (quiet) { StartAds(); _busy = false; } else EndFlow(true); break; }
                        if (later)
                        {
                            // 54: koşu sırasında Google'ın formu açılmaz; izin zaten varsa reklam başlar / ayar güncellenir
                            StartAds();
                            if (!ConsentGate.CanRequestAds) _menuStepPending = true;   // 71: analiz sorusu Update'teki menü tetikleyicisinden
                            if (_mode != Mode.Consent) _busy = false;
                            break;
                        }
                        // Google'ın formu bizim bekleme ekranımızın üstünde açılır (oyun durmuş kalır); okurken zaman aşımı olmasın
                        _waitUntil = Time.realtimeSinceStartup + 3600f;
                        ConsentGate.ShowFormIfRequired(() => { FirebaseGate.Apply("ump form"); MetaGate.Apply("ump form"); AfterAdsStep(); });
                        break;
                    default:
                        // 71: ilk açılışta rıza sorulmaz (genel reklam, analiz kapalı); sorular Level 1–3 geçildikten sonra
                        // menüde (AskChoicesIfDue / Update). Koşu sürüyorsa ya da başka ekran açıksa menüye bırakılır.
                        if (quiet) { StartAds(); if (_mode != Mode.Consent) _busy = false; AskChoicesIfDue(later); }
                        else { StartAds(); if (!AskChoicesIfDue(false)) EndFlow(true); }
                        break;
                }
            });
            // 54 (Google'ın önerisi): önceki oturumun izni saklı; sorgu gönderilir gönderilmez reklam başlar, cevap beklenmez
            if (!AdsOn && ConsentGate.CanRequestAds && PrivacyPrefs.HasAge && !PrivacyPrefs.NeedsNotice)
            {
                AdService.Log("privacy: start with saved consent");
                StartAds();
            }
        }

        private static bool AdsOn => AdService.Instance != null && (AdService.Instance.Started || AdService.Instance.Starting);

        /// <summary>
        /// 54 (geliştirici: "Aydınlatma metni lütfen bekleyin diyip geçiyor orayı direkt oyuna atıyor"; karar: "Kısa bekle, yine sor"):
        /// ilk açılışta Google'ın bölge cevabı gelmedi (hata ya da <see cref="WaitSeconds"/>): bölge bilinmiyor, Türkiye gibi davranılır;
        /// 18+ ve rızaya cevap yoksa bizim rıza ekranımız yine çıkar (önce oyuncu sorusuz oyuna geçiyordu, rıza menüye kalıyordu).
        /// Reklam Google'ın cevabı gelince başlar (sakin anlarda yeniden denenir); AB çıkarsa Google'ın formu menüde.
        /// </summary>
        private void ContinueWithoutRegion()
        {
            _asking = false;
            AfterAdsStep();   // 71: rıza sorusu ilk açılışta yok; Level 1–3 geçildiyse burada
            if (!AdsOn) ScheduleRetry();
        }

        /// <summary>
        /// 55: reklam adımı bitti (rıza ekranı, Google'ın formu ya da önceden cevaplı): 18+ ve "Oyunu iyileştirme verileri"
        /// cevapsızsa o soru (reklam şimdiden başlar), yoksa akışın sonu.
        /// </summary>
        private void AfterAdsStep()
        {
            StartAds();
            if (!AskChoicesIfDue(false)) EndFlow(true);   // 71
        }

        /// <summary>
        /// 71 (geliştirici: rıza "3. seviye geçilince menüde bir kez"): 18+ oyuncuya cevaplanmamış soru varsa ve Level 1–3 geçildiyse
        /// rıza ekranını açar; koşu sürüyorsa ya da başka ekran açıksa menüye bırakır. Açtıysa true.
        /// AB'de reklam sorusu yok (Google'ın formu); 18 altında hiç sorulmaz.
        /// </summary>
        private bool AskChoicesIfDue(bool later)
        {
            bool ads = NeedsAdsAnswer, ana = PrivacyPrefs.NeedsAnalyticsAnswer, meta = NeedsMetaAnswer;
            if ((!ads && !ana && !meta) || !ChoicesDue) return false;
            if (later)
            {
                if (_mode != Mode.Consent) _menuStepPending = true;
                return false;
            }
            ShowChoices(false, ads, ana, meta);
            return true;
        }

        /// <summary>71: kişiselleştirilmiş reklam sorusu gerekiyor (18+, AB dışı, cevapsız).</summary>
        private static bool NeedsAdsAnswer => !PrivacyPrefs.UnderAge && !PrivacyPrefs.HasConsentAnswer && !ConsentGate.LastRegulated;

        /// <summary>73: Meta sorusu gerekiyor (18+, son başarılı sorgu AB dışı, cevapsız). Eski oyunculara da bir kez (tek soru).</summary>
        private static bool NeedsMetaAnswer => PrivacyPrefs.MetaEligible(ConsentGate.LastRegulated) && !PrivacyPrefs.HasMetaAnswer;

        /// <summary>71: rıza soruları zamanı geldi. 72: Level 1 geçildi (önce Level 1–3; geliştirici: "ilk seviyeden sonra sorsun
        /// direkt sonra market olayına falan girsin"). Cevaplanana kadar her oturumda yine sorulur.</summary>
        // 75 (2.0; geliştirici 21.11: "Önceye alalım yaştan hemen sonra üçü de sorulsun"): ilk açılış akışında (yaş + kısa aydınlatma)
        // sorular hemen ardından, eğitimden önce sorulur; eski oyuncular için kural aynı (Level 1 ya da eğitim bitti, menüde)
        private bool ChoicesDue => _firstRun || (_run != null && (_run.FirstLevelCleared || DiceSiege.Run.TrainingSystem.IsDone));   // 72: ya da eğitim bitti

        /// <summary>72: rıza ekranı şu an açık (Market dersinin eli bu sırada gösterilmez).</summary>
        public static bool Showing => Main != null && Main.IsShown;

        /// <summary>72: rıza soruları birazdan açılacak (Level 1 özeti / menü oturuyor, cevap yok). Market dersinin eli bu sırada da
        /// gösterilmez: önce soru, sonra Market (geliştirici: "ilk seviyeden sonra sorsun direkt sonra market olayına falan girsin").</summary>
        public static bool Pending => Main != null && !Main.IsShown && Main._menuSince >= 0f && Main.ChoicesDue
                                      && (NeedsAdsAnswer || PrivacyPrefs.NeedsAnalyticsAnswer || NeedsMetaAnswer);

        /// <summary>
        /// 54: izin varsa reklamı başlatır ya da ayarı günceller (ekranı kapatmaz). AB'de bu oturum sorulamadıysa son başarılı
        /// sorgunun bölgesi; 18+ rızası yoksa genel reklam.
        /// </summary>
        private void StartAds()
        {
            var ads = AdService.Instance;
            if (ads == null || !ConsentGate.CanRequestAds) return;
            var privacy = PrivacyPrefs.Current(ConsentGate.LastRegulated);
            if (ads.Started || ads.Starting) ads.SetPrivacy(privacy);
            else ads.Begin(privacy);
            _retryStep = 0;
        }

        /// <summary>Akışın sonu: ekran kapanır, süre geri gelir, reklam (izin varsa) başlar, brifing açılabilir.</summary>
        private void EndFlow(bool startAds)
        {
            Hide();
            _busy = false;
            if (startAds) StartAds();   // 54: ortak
            // 73 (iOS, K5): akış bitince, kişiselleştirilmiş reklama rıza veren 18+ oyuncuya Apple'ın takip izni penceresi
            // (AB dışı: bizim ekranda EVET; AB: Google'ın formunda onay). Android'de ve diğer durumlarda bir şey yapmaz.
            AttGate.MaybeRequest(ConsentGate.LastRegulated, _firstRun ? "first run" : "consent");
            if (_firstRun)
            {
                _firstRun = false;
                _blocking = false;
                AdService.Log("privacy flow done (" + PrivacyPrefs.Describe() + ")");
                FlowDone?.Invoke();
            }
        }

        /// <summary>Botlar / otomatik testler: akış hiç açılmamış gibi (kayıt değişmez); 46 (Adım 5): reklam düğmeleri kapanır.</summary>
        public static void SkipForAutomation()
        {
            AdService.Disabled = true;   // 46 (Adım 5): botlarda reklam düğmesi yok
            var m = Main;
            if (m == null) return;
            m._skippedForAutomation = true;
            m.Hide();
            m._busy = false;
            if (m._blocking)
            {
                m._blocking = false;
                m._firstRun = false;
                FlowDone?.Invoke();
            }
        }

        /// <summary>Ayarlar → REKLAM TERCİHLERİ.</summary>
        public void OpenPreferences()
        {
            if (View == null || _busy) return;
            if (ConsentGate.PrivacyOptionsRequired)
            {
                ConsentGate.ShowPrivacyOptions(() =>
                {
                    if (AdService.Instance != null && AdService.Instance.Started)
                        AdService.Instance.SetPrivacy(PrivacyPrefs.Current(true));
                    FirebaseGate.Apply("ump options");
                    MetaGate.Apply("ump options");
                    if (!PrivacyPrefs.UnderAge) ShowChoices(true, false, true);   // 55; 71: rıza kartı ekranı
                });
                return;
            }
            if (PrivacyPrefs.UnderAge) ShowNotice(0);
            else ShowChoices(true, true, true, PrivacyPrefs.MetaEligible(ConsentGate.LastRegulated));   // 71: tercihler tek ekranda, mevcut seçimler işaretli; 73: AB dışında Meta da
        }

        // ------------------------------------------------------------------ ekranlar

        /// <summary>
        /// 71: ilk açılış kartı: HOŞ GELDİN! · doğum yılı (yoksa) · BAŞLA · altta kısa aydınlatma + "Aydınlatma metni ›".
        /// BAŞLA okuma onayı değildir (KVKK: aydınlatma onaya bağlanmaz). <paramref name="keepYear"/>: tam metinden dönülüyor.
        /// </summary>
        private void ShowStart(bool keepYear = false)
        {
            _mode = Mode.Age;
            if (!keepYear)
            {
                _pickedYear = 0;
                _year.SetValueWithoutNotify("");
            }
            Fill();
            Open();
            if (!PrivacyPrefs.HasAge && _pickedYear == 0)
                _year.schedule.Execute(() => { if (_mode == Mode.Age) _year.Focus(); }).ExecuteLater(300);
        }

        /// <summary>
        /// Tam aydınlatma metni (salt okunur). 71: <paramref name="returnTo"/> 1 başlangıç kartına, 2 rıza ekranına döner (GERİ);
        /// 0 Ayarlar'dan (18 altı, REKLAM TERCİHLERİ) açıldı ve kapanır.
        /// </summary>
        private void ShowNotice(int returnTo)
        {
            _mode = Mode.Notice;
            _noticeReturn = returnTo;
            Fill();
            Open();
            _scroll.scrollOffset = Vector2.zero;
        }

        private void ShowWait()
        {
            _mode = Mode.Wait;
            _waitUntil = Time.realtimeSinceStartup + WaitSeconds;
            Fill();
            Open();
        }

        /// <summary>
        /// 71: rıza ekranı ("İKİ KISA SORU"): istenen sorular, her biri ayrı ve eşit EVET / HAYIR. İlk soruluşta hiçbir seçim
        /// işaretli değil; Ayarlar'dan açılınca oyuncunun mevcut seçimleri işaretli. <paramref name="keepPicks"/>: tam metinden dönülüyor.
        /// </summary>
        private void ShowChoices(bool fromSettings, bool ads, bool analytics, bool meta = false, bool keepPicks = false)
        {
            if (!ads && !analytics && !meta) { if (fromSettings) { _busy = false; Hide(); } else EndFlow(true); return; }
            _mode = Mode.Consent;
            _fromSettings = fromSettings;
            _busy = true;
            _showAds = ads;
            _showAna = analytics;
            _showMeta = meta;
            if (!keepPicks)
            {
                // 73: iki ya da daha çok soruda önce özet; Ayarlar'dan ya da tek soruda doğrudan kartlar
                _detailed = fromSettings || (ads ? 1 : 0) + (analytics ? 1 : 0) + (meta ? 1 : 0) < 2;
                _metaPick = fromSettings && PrivacyPrefs.HasMetaAnswer ? PrivacyPrefs.Meta : -1;
                _adsPick = fromSettings && PrivacyPrefs.HasConsentAnswer ? PrivacyPrefs.Consent : -1;
                _anaPick = fromSettings && PrivacyPrefs.HasAnalyticsAnswer ? PrivacyPrefs.Analytics : -1;
            }
            Fill();
            Open();
            if (!keepPicks) _cards.scrollOffset = Vector2.zero;
        }

        private void Open()
        {
            if (!IsShown)
            {
                _scaleBefore = Time.timeScale;   // duraklatma menüsünden açıldıysa 0 kalır
                SetShown(true);
            }
            Time.timeScale = 0f;
        }

        private void Hide()
        {
            _mode = Mode.None;
            if (!IsShown) return;
            SetShown(false);
            Time.timeScale = _scaleBefore;
        }

        private void Fill()
        {
            if (View == null) return;
            bool start = _mode == Mode.Age, notice = _mode == Mode.Notice, wait = _mode == Mode.Wait, choice = _mode == Mode.Consent;
            bool askYear = start && !PrivacyPrefs.HasAge;
            int asked = (_showAds ? 1 : 0) + (_showAna ? 1 : 0) + (_showMeta ? 1 : 0);
            bool summary = choice && !_detailed;
            _title.text = Loc.TU(start ? "Welcome!" : summary ? "Your choice" : choice ? (asked >= 3 ? "Three quick questions" : asked == 2 ? "Two quick questions" : "One quick question") : notice ? "Privacy notice" : "");
            _text.text = askYear ? Loc.T("Year of birth") : "";
            _long.text = notice ? Loc.T(NoticeText) + "\n\n" + Loc.T(MetaNotice) : "";
            _wait.text = wait ? Loc.T("PLEASE WAIT…") : "";
            _note.text = start ? Loc.T(WelcomeNote) : "";
            Show(_title, !wait);
            Show(_textScroll, askYear);
            Show(_year, askYear);
            Show(_error, askYear);
            Show(_scroll, notice);
            Show(_long, notice);
            Show(_wait, wait);
            Show(_links, notice);
            Show(_cards, choice);
            Show(_noteBox, start);
            Show(_ok, start || notice || (choice && !summary));   // 73: özette DEVAM ET yok (iki eşit düğme bitirir)
            _link.text = Loc.T("PRIVACY POLICY");
            _noteLink.text = Loc.T("Privacy notice ›");
            _details.text = Loc.T("Details ›");
            _ok.text = Loc.T(start ? "START" : notice ? (_noticeReturn == 0 ? "CLOSE" : "BACK") : "CONTINUE");
            _error.text = askYear ? YearError() : "";
            if (choice)
            {
                Show(_summary, summary);
                Show(_adsCard, _showAds && !summary);
                Show(_anaCard, _showAna && !summary);
                Show(_metaCard, _showMeta && !summary);
                if (summary)
                {
                    _sumLead.text = Loc.T(SummaryLead);
                    var items = new System.Collections.Generic.List<string>();
                    if (_showAds) items.Add("\u2022 " + Loc.T(SummaryAds));
                    if (_showAna) items.Add("\u2022 " + Loc.T(SummaryAnalytics));
                    if (_showMeta) items.Add("\u2022 " + Loc.T(SummaryMeta));
                    _sumList.text = string.Join("\n", items.ToArray());
                    _sumNote.text = Loc.T(SummaryNote);
                    _allYes.text = Loc.T("ACCEPT ALL");
                    _allNo.text = Loc.T("REJECT ALL");
                    _oneByOne.text = Loc.T("Choose one by one ›");
                }
                _adsText.text = Loc.T(AdsAsk);
                _anaText.text = Loc.T(AnalyticsAsk);
                _metaText.text = Loc.T(MetaAsk);
                _footer.text = Loc.T(ChoicesFooter)
                    + (_showMeta && _metaPick == 0 && MetaGate.Initialized ? "\n" + Loc.T(MetaRestartNote) : "");   // 73
                foreach (var b in new[] { _adsYes, _anaYes, _metaYes }) b.text = Loc.T("YES");
                foreach (var b in new[] { _adsNo, _anaNo, _metaNo }) b.text = Loc.T("NO");
                Mark(_adsYes, _adsNo, _adsPick);
                Mark(_anaYes, _anaNo, _anaPick);
                Mark(_metaYes, _metaNo, _metaPick);
            }
            _ok.SetEnabled(askYear ? _pickedYear > 0 : !choice || ChoicesComplete);
        }

        /// <summary>71: bütün gösterilen sorular cevaplandı.</summary>
        private bool ChoicesComplete => (!_showAds || _adsPick >= 0) && (!_showAna || _anaPick >= 0) && (!_showMeta || _metaPick >= 0);

        /// <summary>71: seçilen düğme çerçeveli, diğeri soluk; seçimden önce ikisi tamamen aynı (eşit seçenek).</summary>
        private static void Mark(Button yes, Button no, int pick)
        {
            yes.EnableInClassList("privacy__opt--on", pick == 1);
            yes.EnableInClassList("privacy__opt--off", pick == 0);
            no.EnableInClassList("privacy__opt--on", pick == 0);
            no.EnableInClassList("privacy__opt--off", pick == 1);
        }

        private static void Show(VisualElement e, bool on)
        {
            if (e != null) e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Yalnız rakam; 4 hane ve aralıkta ise yıl kabul edilir.</summary>
        private void OnYearChanged(ChangeEvent<string> e)
        {
            if (_mode != Mode.Age) return;
            string digits = "";
            foreach (char c in e.newValue ?? "") if (c >= '0' && c <= '9' && digits.Length < 4) digits += c;
            if (digits != e.newValue) _year.SetValueWithoutNotify(digits);
            _pickedYear = ParseYear(digits);
            Fill();
        }

        /// <summary>Geçerli yıl ya da 0.</summary>
        public static int ParseYear(string digits)
        {
            if (string.IsNullOrEmpty(digits) || digits.Length != 4 || !int.TryParse(digits, out int y)) return 0;
            int now = DateTime.Now.Year;
            return y <= now && y >= now - OldestYears ? y : 0;
        }

        /// <summary>4 hane yazıldı ama yıl geçersizse uyarı.</summary>
        private string YearError()
        {
            string v = _year != null ? _year.value : "";
            return v != null && v.Length == 4 && _pickedYear == 0 ? Loc.T("Please enter a valid year.") : "";
        }

        protected override void OnLanguageChanged()
        {
            if (IsShown) Fill();
        }

        // ------------------------------------------------------------------ düğmeler

        private void OnOk()
        {
            if (_mode == Mode.Age)
            {
                // 71: BAŞLA: yaş (sorulduysa) kaydedilir; aydınlatma kartta gösterildi (kayıt: sürüm), onay istenmez
                if (!PrivacyPrefs.HasAge)
                {
                    if (_pickedYear <= 0) return;
                    PrivacyPrefs.BirthYear = _pickedYear;
                    AdService.Log("privacy: birth year set (min age " + PrivacyPrefs.MinAge + ")");
                }
                PrivacyPrefs.NoticeRead = PrivacyPrefs.NoticeTextVersion;
                ConsentStep(silent: false);
                return;
            }
            if (_mode == Mode.Notice) { CloseNotice(); return; }
            if (_mode == Mode.Consent) ConfirmChoices();
        }

        /// <summary>71: "Aydınlatma metni ›" (ilk açılış kartı).</summary>
        private void OnFull()
        {
            if (_mode == Mode.Age) ShowNotice(1);
        }

        /// <summary>71: "Ayrıntılar ›" (rıza ekranı): tam metin, GERİ ile seçimler korunarak döner.</summary>
        private void OnDetails()
        {
            if (_mode == Mode.Consent) ShowNotice(2);
        }

        /// <summary>71: tam metinden çıkış: geldiği ekrana döner (yazılan yıl / seçimler kalır) ya da kapanır.</summary>
        private void CloseNotice()
        {
            int back = _noticeReturn;
            _noticeReturn = 0;
            if (back == 1) ShowStart(keepYear: true);
            else if (back == 2) ShowChoices(_fromSettings, _showAds, _showAna, _showMeta, keepPicks: true);
            else Hide();
        }

        private void OnAdsYes() => Pick(ref _adsPick, 1);
        private void OnAdsNo() => Pick(ref _adsPick, 0);
        private void OnAnaYes() => Pick(ref _anaPick, 1);
        private void OnAnaNo() => Pick(ref _anaPick, 0);
        private void OnMetaYes() => Pick(ref _metaPick, 1);
        private void OnMetaNo() => Pick(ref _metaPick, 0);

        /// <summary>73: özet katmanı: bütün gösterilen sorulara aynı cevap, hemen kaydedilir (tek dokunuş).</summary>
        private void OnAllYes() => PickAll(1);
        private void OnAllNo() => PickAll(0);

        private void PickAll(int value)
        {
            if (_mode != Mode.Consent || _detailed) return;
            if (_showAds) _adsPick = value;
            if (_showAna) _anaPick = value;
            if (_showMeta) _metaPick = value;
            AdService.Log("privacy: all " + (value == 1 ? "yes" : "no") + " (summary)");
            ConfirmChoices();
        }

        /// <summary>73: "Tek tek seç ›": kartlar (ikinci katman), seçimler boş.</summary>
        private void OnOneByOne()
        {
            if (_mode != Mode.Consent || _detailed) return;
            _detailed = true;
            Fill();
            _cards.scrollOffset = Vector2.zero;
        }

        private void Pick(ref int slot, int value)
        {
            if (_mode != Mode.Consent) return;
            slot = value;
            Fill();
        }

        /// <summary>
        /// 71: rıza ekranının DEVAM ET'i: gösterilen her sorunun cevabı ayrı kaydedilir (seçim, metin sürümü, tarih), Firebase
        /// toplaması ve reklam ayarı güncellenir.
        /// </summary>
        private void ConfirmChoices()
        {
            if (!ChoicesComplete) return;
            if (_showAds)
            {
                PrivacyPrefs.SetConsent(_adsPick == 1);
                AdService.Log("privacy: consent " + (_adsPick == 1 ? "yes" : "no"));
            }
            if (_showAna)
            {
                PrivacyPrefs.SetAnalytics(_anaPick == 1);
                AdService.Log("privacy: analytics " + (_anaPick == 1 ? "yes" : "no"));
            }
            if (_showMeta)
            {
                PrivacyPrefs.SetMeta(_metaPick == 1);
                AdService.Log("privacy: meta " + (_metaPick == 1 ? "yes" : "no"));
            }
            FirebaseGate.Apply("consent screen");   // 55: rıza modu (reklam) + analiz toplaması
            MetaGate.Apply("consent screen");       // 73: yalnız "evet"te başlar, "hayır"da (önceden açıksa) otomatik olaylar kapanır
            if (_fromSettings)
            {
                _fromSettings = false;
                if (_showAds)
                {
                    var ads = AdService.Instance;
                    if (ads != null && (ads.Started || ads.Starting)) ads.SetPrivacy(PrivacyPrefs.Current(false));
                    else if (ads != null && ConsentGate.CanRequestAds) ads.Begin(PrivacyPrefs.Current(false));
                }
                Hide();
                _busy = false;
                AttGate.MaybeRequest(ConsentGate.LastRegulated, "settings");   // 73 (iOS): rıza sonradan EVET olduysa; Android'de bir şey yapmaz
                return;
            }
            EndFlow(true);
        }

        private static void OnLink() => Application.OpenURL(SettingsScreen.PrivacyUrl);

        private bool OnBack()
        {
            if (!IsShown) return false;
            if (_mode == Mode.Notice) CloseNotice();   // 71: tam metin: başlangıca döner ya da (Ayarlar'dan) kapanır
            else if (_mode == Mode.Consent && _fromSettings) { _fromSettings = false; _busy = false; Hide(); }   // kaydetmeden
            else if (_mode == Mode.Consent && _detailed && (_showAds ? 1 : 0) + (_showAna ? 1 : 0) + (_showMeta ? 1 : 0) >= 2)
            {
                _detailed = false;   // 73: kartlardan özete (seçimler kalır, kaydedilmez)
                Fill();
                _cards.scrollOffset = Vector2.zero;
            }
            return true;   // ilk açılış akışında geri tuşu bir şey yapmaz
        }
    }
}
