using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 75 (2.0, Faz A4): Overdrive çubuğu ve büyük yazılar (COMBO / MEGA / ULTRA, DOUBLES / TRIPLES, ORBITAL STRIKE, READY).
    /// Çubuk sol kenarda dikey (başparmağın yanında, sahayı kapatmaz); dolunca altın nabız + "READY". Yazı ekranın üst-ortasında,
    /// büyüyerek oturur, kısa durur, söner (aynı kombo sürerken sayı güncellenir, yeniden zıplar). Ana arayüz belgesine
    /// (MainUI) kendi elemanlarını ekler; HUD görünürken ve tam ekran bir arayüz (draft, duraklatma) açık değilken görünür.
    /// Oyun zamanından bağımsız (gerçek zaman) hareket eder, ama yazı duraklatmada asılı kalır.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class OverdriveHud : MonoBehaviour
    {
        [SerializeField] private OverdriveSystem overdrive;
        [SerializeField] private RunController run;
        [SerializeField] private HudScreen hud;
        [SerializeField] private Color fillColor = new Color(1f, 0.74f, 0.2f, 1f);
        [SerializeField] private Color readyColor = new Color(1f, 0.92f, 0.45f, 1f);

        private VisualElement _root, _bar, _fill, _glow;
        // 75 (1.10b; geliştirici: "çubuk nabız gibi atsın ama dikkat de çeksin"): OVERDRIVE HAZIR yazısı yerine çubuk. İlk dolumda tek
        // seferlik patlama (pop + aşağıdan yukarı beyaz süpürme + genişleyen halka + ses + hafif titreşim), sonra yumuşak nabız (~1,75 Hz,
        // WCAG 2.3.1'in 3 / sn sınırının altında; küçük alan, kırmızı yok). Araştırma: Tilford 2016 (çevresel görüş hareketi ve parlaklık
        // değişimini yakalar, yazıyı okuyamaz), Lewandowska 2022 (2 Hz altı daha az fark ediliyor), Destiny (tek seferlik bildirim + kalıcı renk).
        private VisualElement _sweep, _burstRing;
        private float _burstAge = -1f;
        private const float BurstTime = 0.5f, PulseHz = 1.75f;
        /// <summary>Test: hazır patlaması sayısı.</summary>
        public int ReadyBursts { get; private set; }
        private Label _barLabel, _banner, _sub;
        private float _shownFill, _lastFill, _pulseUntil = -1f;
        private float _bannerAge = -1f, _bannerHold;
        private OverdriveSystem.Banner _bannerKind;
        private int _bannerN;   // 75 (1.10): gösterilen kombonun sayısı
        private const float BannerIn = 0.16f;
        /// <summary>75 (1.10) test: gösterilen / birleştirilen ya da düşen yazı sayısı.</summary>
        public int BannersShown { get; private set; }
        public int BannersSkipped { get; private set; }
        private bool _visible;

        // 75 (2. tur): Overcharge'ın enerji akışı: zarın ekrandaki yerinden çubuğa uçan kehribar kıvılcımlar; çubuk kıvılcımlar
        // varınca yükselir (geliştirici: "efektleri oyunun görsel hattına uydur … çok daha güçlü hissettirelim")
        private const int MoteCount = 10;
        private const float MoteTime = 0.5f;
        private readonly VisualElement[] _motes = new VisualElement[MoteCount];
        private readonly Vector2[] _moteFrom = new Vector2[MoteCount];
        private readonly Vector2[] _moteBend = new Vector2[MoteCount];
        private readonly float[] _moteAge = new float[MoteCount];
        private float _feedHoldUntil = -1f;

        private static readonly Color Combo = new Color(1f, 0.86f, 0.35f, 1f);
        private static readonly Color Mega = new Color(1f, 0.55f, 0.18f, 1f);
        private static readonly Color Ultra = new Color(1f, 0.3f, 0.45f, 1f);
        private static readonly Color Match = new Color(0.45f, 0.95f, 1f, 1f);
        private static readonly Color Strike = new Color(1f, 0.95f, 0.7f, 1f);

        /// <summary>Test: o anki yazı (boş: yok).</summary>
        public string BannerText => _banner != null && _bannerAge >= 0f ? _banner.text : "";

        private void OnEnable()
        {
            var doc = GetComponent<UIDocument>().rootVisualElement;
            if (doc == null) return;
            _root = new VisualElement { name = "overdrive-hud", pickingMode = PickingMode.Ignore };
            _root.style.position = Position.Absolute;
            _root.style.left = 0; _root.style.right = 0; _root.style.top = 0; _root.style.bottom = 0;
            doc.Add(_root);

            // çubuk (sol kenar)
            _bar = new VisualElement { pickingMode = PickingMode.Ignore };
            var b = _bar.style;
            b.position = Position.Absolute;
            b.left = Length.Percent(2.2f);
            b.bottom = Length.Percent(17f);
            b.width = 34;
            b.height = Length.Percent(26f);
            b.backgroundColor = new Color(0.05f, 0.06f, 0.1f, 0.78f);
            SetBorder(_bar, 2f, new Color(1f, 0.78f, 0.3f, 0.65f), 7f);
            _glow = new VisualElement { pickingMode = PickingMode.Ignore };
            _glow.style.position = Position.Absolute;
            _glow.style.left = -6; _glow.style.right = -6; _glow.style.top = -6; _glow.style.bottom = -6;
            SetBorder(_glow, 4f, new Color(1f, 0.85f, 0.35f, 0f), 11f);
            _bar.Add(_glow);
            _fill = new VisualElement { pickingMode = PickingMode.Ignore };
            var f = _fill.style;
            f.position = Position.Absolute;
            f.left = 2; f.right = 2; f.bottom = 2;
            f.height = Length.Percent(0f);
            f.backgroundColor = fillColor;
            f.borderBottomLeftRadius = 5; f.borderBottomRightRadius = 5; f.borderTopLeftRadius = 5; f.borderTopRightRadius = 5;
            _bar.Add(_fill);
            // 75 (1.10b): ilk dolum patlaması: çubuğun içinde aşağıdan yukarı beyaz bant + çubuğun çevresinde genişleyen halka
            _sweep = new VisualElement { pickingMode = PickingMode.Ignore };
            _sweep.style.position = Position.Absolute;
            _sweep.style.left = 2; _sweep.style.right = 2;
            _sweep.style.height = Length.Percent(28f);
            _sweep.style.backgroundColor = new Color(1f, 1f, 0.95f, 0f);
            _sweep.style.borderTopLeftRadius = 5; _sweep.style.borderTopRightRadius = 5;
            _sweep.style.borderBottomLeftRadius = 5; _sweep.style.borderBottomRightRadius = 5;
            _bar.Add(_sweep);
            _burstRing = new VisualElement { pickingMode = PickingMode.Ignore };
            _burstRing.style.position = Position.Absolute;
            _burstRing.style.left = -10; _burstRing.style.right = -10; _burstRing.style.top = -10; _burstRing.style.bottom = -10;
            SetBorder(_burstRing, 5f, new Color(1f, 0.9f, 0.45f, 0f), 14f);
            _bar.Add(_burstRing);
            _barLabel = new Label("OD") { pickingMode = PickingMode.Ignore };
            var l = _barLabel.style;
            l.position = Position.Absolute;
            l.left = -30; l.right = -30; l.top = -36;
            l.unityTextAlign = TextAnchor.MiddleCenter;
            l.fontSize = 24;
            l.color = new Color(1f, 0.86f, 0.45f, 1f);
            l.unityFontStyleAndWeight = FontStyle.Bold;
            l.unityTextOutlineWidth = 0.18f;
            l.unityTextOutlineColor = new Color(0f, 0f, 0f, 0.9f);
            _bar.Add(_barLabel);
            _root.Add(_bar);

            // büyük yazı
            _banner = new Label("") { pickingMode = PickingMode.Ignore };
            var t = _banner.style;
            t.position = Position.Absolute;
            t.left = 0; t.right = 0; t.top = Length.Percent(27f);   // üstteki görev kartı ve HUD'un orta başlığıyla çakışmasın (75 A4 görsel kontrol)
            t.unityTextAlign = TextAnchor.MiddleCenter;
            t.fontSize = 64;
            t.unityFontStyleAndWeight = FontStyle.Bold;
            t.unityTextOutlineWidth = 0.22f;
            t.unityTextOutlineColor = new Color(0.08f, 0.04f, 0.02f, 0.95f);
            t.opacity = 0f;
            _root.Add(_banner);
            _sub = new Label("") { pickingMode = PickingMode.Ignore };
            var s = _sub.style;
            s.position = Position.Absolute;
            s.left = 0; s.right = 0; s.top = Length.Percent(27f);
            s.marginTop = 74;
            s.unityTextAlign = TextAnchor.MiddleCenter;
            s.fontSize = 26;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.unityTextOutlineWidth = 0.2f;
            s.unityTextOutlineColor = new Color(0f, 0f, 0f, 0.9f);
            s.color = new Color(1f, 0.95f, 0.85f, 1f);
            s.opacity = 0f;
            _root.Add(_sub);

            for (int i = 0; i < MoteCount; i++)
            {
                var m = new VisualElement { pickingMode = PickingMode.Ignore };
                var ms = m.style;
                ms.position = Position.Absolute;
                ms.width = 24; ms.height = 24;
                ms.backgroundColor = i % 3 == 0 ? new Color(1f, 0.97f, 0.85f, 1f) : fillColor;
                ms.rotate = new Rotate(45f);
                SetBorder(m, 2f, new Color(1f, 0.92f, 0.6f, 0.9f), 2f);
                ms.display = DisplayStyle.None;
                _root.Add(m);
                _motes[i] = m;
                _moteAge[i] = -1f;
            }

            _root.style.display = DisplayStyle.None;
            _visible = false;
            if (overdrive != null)
            {
                overdrive.Announce += OnAnnounce;
                overdrive.ChargeChanged += OnCharge;
                overdrive.Fed += OnFed;
            }
            Loc.Changed += OnLang;
        }

        private void OnDisable()
        {
            if (overdrive != null)
            {
                overdrive.Announce -= OnAnnounce;
                overdrive.ChargeChanged -= OnCharge;
                overdrive.Fed -= OnFed;
            }
            Loc.Changed -= OnLang;
            if (_root != null) _root.RemoveFromHierarchy();
            _root = null;
        }

        private void OnLang() => _barLabel.text = Loc.T("OD");

        private static void SetBorder(VisualElement e, float w, Color c, float r)
        {
            var s = e.style;
            s.borderLeftWidth = w; s.borderRightWidth = w; s.borderTopWidth = w; s.borderBottomWidth = w;
            s.borderLeftColor = c; s.borderRightColor = c; s.borderTopColor = c; s.borderBottomColor = c;
            s.borderTopLeftRadius = r; s.borderTopRightRadius = r; s.borderBottomLeftRadius = r; s.borderBottomRightRadius = r;
        }

        private void OnCharge(float f)
        {
            if (f <= 0.001f) _shownFill = 0f;   // ateşlendi: hemen boş
            // 75 (DS #3): büyük dolum (Overcharge yüzü, Üçlü): çubuk kısa bir an parlar
            if (f - _lastFill >= 0.2f) _pulseUntil = Time.unscaledTime + 0.6f;
            _lastFill = f;
        }

        private void OnFed(Vector3 at, float fraction)
        {
            if (_root == null || _root.panel == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector2 from = RuntimePanelUtils.CameraTransformWorldToPanel(_root.panel, at + Vector3.up * 0.4f, cam);
            int n = Mathf.Clamp(Mathf.RoundToInt(4f + 10f * fraction), 4, MoteCount);
            for (int i = 0; i < n; i++)
            {
                _moteFrom[i] = from + Random.insideUnitCircle * 26f;
                _moteBend[i] = new Vector2(Random.Range(-140f, 140f), Random.Range(-160f, -40f));   // yay: yukarı ve yana
                _moteAge[i] = -i * 0.035f;   // sırayla çıkar
            }
            _feedHoldUntil = Time.unscaledTime + MoteTime;
            Sfx.Emit(SfxId.Star, 1.3f, 0.5f);
        }

        private void UpdateMotes(float dt)
        {
            if (_bar == null) return;
            var r = _bar.worldBound;
            if (_root.panel == null || r.width <= 0f) return;
            Vector2 to = _root.WorldToLocal(new Vector2(r.center.x, r.yMax - r.height * Mathf.Max(0.08f, _shownFill)));
            bool any = false;
            for (int i = 0; i < MoteCount; i++)
            {
                if (_moteAge[i] < -0.5f) continue;
                _moteAge[i] += dt;
                var m = _motes[i];
                if (_moteAge[i] < 0f) { m.style.display = DisplayStyle.None; any = true; continue; }
                float u = Mathf.Clamp01(_moteAge[i] / MoteTime);
                if (u >= 1f)
                {
                    m.style.display = DisplayStyle.None;
                    _moteAge[i] = -1f;
                    _pulseUntil = Time.unscaledTime + 0.6f;   // varışta çubuk parlar
                    continue;
                }
                any = true;
                float e = u * u * (3f - 2f * u);
                Vector2 a = _moteFrom[i], c = (a + to) * 0.5f + _moteBend[i];
                Vector2 p = Vector2.Lerp(Vector2.Lerp(a, c, e), Vector2.Lerp(c, to, e), e);   // ikinci derece Bezier
                float s = Mathf.Lerp(1.2f, 0.55f, u);
                m.style.display = DisplayStyle.Flex;
                m.style.left = p.x - 12f;
                m.style.top = p.y - 12f;
                m.style.scale = new Scale(new Vector3(s, s, 1f));
                m.style.opacity = u < 0.1f ? u / 0.1f : 1f;
            }
            if (!any && _feedHoldUntil > Time.unscaledTime) _feedHoldUntil = -1f;
        }

        private void OnAnnounce(OverdriveSystem.Banner kind, int n, Vector3 at)
        {
            if (_banner == null) return;
            if (kind == OverdriveSystem.Banner.Ready)
            {
                // 75 (1.10b): büyük yazı yok; çubuk patlar ve nabız atar (eğitimde talimat kutusu da söylüyor)
                _burstAge = 0f;
                ReadyBursts++;
                Sfx.Emit(SfxId.Unlock, 1.25f);
                Haptics.Play(HapticKind.Medium);
                return;
            }
            string text, sub = "";
            Color c;
            switch (kind)
            {
                case OverdriveSystem.Banner.Combo: text = Loc.F("COMBO ×{0}", n); c = Combo; break;
                case OverdriveSystem.Banner.Mega: text = Loc.F("MEGA COMBO ×{0}", n); c = Mega; break;
                case OverdriveSystem.Banner.Ultra: text = Loc.F("ULTRA ×{0}", n); c = Ultra; break;
                case OverdriveSystem.Banner.Doubles: text = Loc.T("DOUBLES!"); c = Match; sub = Loc.T("Same face on two dice"); break;
                case OverdriveSystem.Banner.Triples: text = Loc.T("TRIPLES!"); c = Match; sub = Loc.T("Overdrive ready"); break;
                case OverdriveSystem.Banner.Ready: text = Loc.T("OVERDRIVE READY"); c = readyColor; sub = Loc.T("Your next die calls an orbital strike"); break;
                default: text = Loc.T("ORBITAL STRIKE"); c = Strike; break;
            }
            // 75 (1.10; taban ölçümü bulgu 5: iki atışın kombosu aynı karede iki "COMBO ×3" üretiyordu, ikincisi birincinin üstüne
            // yazılıyor, sayı da geri gidebiliyordu): tek yazı yuvası + öncelik + birleştirme (Material: tek snackbar; Hodent: aynı anda
            // iki dil mesajı yarışır; SS14 / xCT+: aynı tür bildirimler birleşir). Yazı görünürken daha düşük öncelikli yazı gelmez;
            // kombolar birleşir: büyük sayı kalır, küçük ya da eşit sayı yazıyı değiştirmez.
            bool showing = _bannerAge >= 0f && _bannerAge < BannerIn + _bannerHold;
            if (showing)
            {
                int pNew = Priority(kind), pCur = Priority(_bannerKind);
                bool comboMerge = IsCombo(kind) && IsCombo(_bannerKind);
                if (comboMerge ? n <= _bannerN : pNew < pCur) { BannersSkipped++; return; }
            }
            // aynı kombo sürerken yazı yeniden doğmaz, sayı değişir ve hafif zıplar
            bool sameCombo = _bannerAge >= 0f && IsCombo(kind) && IsCombo(_bannerKind) && _bannerAge < 1.2f;
            BannersShown++;
            _bannerN = IsCombo(kind) ? n : 0;
            _bannerKind = kind;
            _banner.text = text;
            _banner.style.color = c;
            _sub.text = sub;
            _bannerHold = kind == OverdriveSystem.Banner.Ready ? 1.3f : kind == OverdriveSystem.Banner.Strike ? 1f : 0.7f;
            _bannerAge = sameCombo ? Mathf.Min(_bannerAge, 0.06f) : 0f;
            _banner.style.fontSize = kind == OverdriveSystem.Banner.Strike || kind == OverdriveSystem.Banner.Ready ? 58 : kind == OverdriveSystem.Banner.Ultra ? 70 : 62;
        }

        /// <summary>75 (1.10): yazı önceliği: yörünge saldırısı &gt; üçlü &gt; Overdrive hazır &gt; ULTRA &gt; MEGA = çift &gt; kombo.</summary>
        private static int Priority(OverdriveSystem.Banner k)
        {
            switch (k)
            {
                case OverdriveSystem.Banner.Strike: return 6;
                case OverdriveSystem.Banner.Triples: return 5;
                case OverdriveSystem.Banner.Ready: return 4;
                case OverdriveSystem.Banner.Ultra: return 3;
                case OverdriveSystem.Banner.Mega:
                case OverdriveSystem.Banner.Doubles: return 2;
                default: return 1;
            }
        }

        private static bool IsCombo(OverdriveSystem.Banner k) =>
            k == OverdriveSystem.Banner.Combo || k == OverdriveSystem.Banner.Mega || k == OverdriveSystem.Banner.Ultra;

        private void Update()
        {
            if (_root == null) return;
            bool show = run != null && run.State == RunState.Playing && (hud == null || hud.IsShown) && !UiCover.Covered
                        && overdrive != null && (!TrainingSystem.Active || TrainingSystem.OverdriveOn);   // 75: eğitimin Overdrive dersinde de
            if (show != _visible)
            {
                _visible = show;
                _root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!show) return;
            float dt = Time.unscaledDeltaTime;

            // çubuk (enerji akışı sürerken bekler, kıvılcımlar varınca yükselir)
            UpdateMotes(dt);
            float target = overdrive.Fill;
            if (_feedHoldUntil < Time.unscaledTime || target < _shownFill) _shownFill = Mathf.MoveTowards(_shownFill, target, dt * 2.2f);
            _fill.style.height = Length.Percent(_shownFill * 100f - (_shownFill > 0f ? 0f : 0f));
            bool ready = overdrive.Ready || overdrive.Armed;
            bool armedReady = ready;
            // 75 (1.10b): yumuşak sinüs nabız ~1,75 Hz (önce ~1,1 Hz ve yalnız renk), parlaklık + hafif ölçek
            float pulse = ready ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * PulseHz * 2f * Mathf.PI) : 0f;
            if (!ready && _pulseUntil > Time.unscaledTime) { ready = true; pulse = Mathf.Clamp01((_pulseUntil - Time.unscaledTime) / 0.6f); }
            _fill.style.backgroundColor = ready ? Color.Lerp(fillColor, readyColor, pulse) : fillColor;
            var gc = new Color(1f, 0.85f, 0.35f, ready ? 0.3f + 0.6f * pulse : 0f);
            _glow.style.borderLeftColor = gc; _glow.style.borderRightColor = gc; _glow.style.borderTopColor = gc; _glow.style.borderBottomColor = gc;
            float scale = armedReady ? 1f + 0.06f * pulse : 1f;
            if (_burstAge >= 0f)
            {
                _burstAge += dt;
                float u = Mathf.Clamp01(_burstAge / BurstTime);
                // pop: hızla 1,22'ye, yumuşakça geri
                float pop = u < 0.25f ? Mathf.Lerp(1f, 1.22f, u / 0.25f) : Mathf.Lerp(1.22f, 1f, 1f - (1f - (u - 0.25f) / 0.75f) * (1f - (u - 0.25f) / 0.75f));
                scale = Mathf.Max(scale, pop);
                float sw = Mathf.Clamp01(_burstAge / 0.4f);   // süpürme aşağıdan yukarı 0,4 sn
                _sweep.style.bottom = Length.Percent(Mathf.Lerp(-28f, 100f, sw));
                _sweep.style.backgroundColor = new Color(1f, 1f, 0.95f, sw < 1f ? 0.85f * Mathf.Sin(sw * Mathf.PI) : 0f);
                float rs = Mathf.Lerp(1f, 1.9f, u);
                _burstRing.style.scale = new Scale(new Vector3(rs, 1f + (rs - 1f) * 0.35f, 1f));
                var rc = new Color(1f, 0.9f, 0.45f, 0.9f * (1f - u));
                _burstRing.style.borderLeftColor = rc; _burstRing.style.borderRightColor = rc; _burstRing.style.borderTopColor = rc; _burstRing.style.borderBottomColor = rc;
                if (u >= 1f) _burstAge = -1f;
            }
            _bar.style.scale = new Scale(new Vector3(scale, scale, 1f));
            _barLabel.text = overdrive.Ready || overdrive.Armed ? Loc.T("READY") : Loc.T("OD");

            // yazı (duraklatmada dt = 0: asılı kalır)
            if (_bannerAge >= 0f)
            {
                if (Time.timeScale > 0f) _bannerAge += dt;
                const float In = BannerIn, Out = 0.25f;
                float a, sc;
                if (_bannerAge < In) { float k = _bannerAge / In; a = k; sc = Mathf.Lerp(1.45f, 1f, 1f - (1f - k) * (1f - k)); }
                else if (_bannerAge < In + _bannerHold) { a = 1f; sc = 1f; }
                else { float k = Mathf.Clamp01((_bannerAge - In - _bannerHold) / Out); a = 1f - k; sc = 1f + 0.08f * k; }
                _banner.style.opacity = a;
                _banner.style.scale = new Scale(new Vector3(sc, sc, 1f));
                _sub.style.opacity = a;
                if (_bannerAge >= In + _bannerHold + Out) { _bannerAge = -1f; _banner.style.opacity = 0f; _sub.style.opacity = 0f; }
            }
        }
    }
}
