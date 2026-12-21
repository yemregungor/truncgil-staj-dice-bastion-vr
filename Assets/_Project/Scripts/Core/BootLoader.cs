using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DiceSiege.Core
{
    /// <summary>
    /// Yükleme ekranı (37, Adım 4). Build'in ilk sahnesi Boot: uzay arka planı, logo (arma + DICE BASTION) ve ilerleme
    /// çubuğu gösterir, oyun sahnesini (Main) arka planda yükler; Main ilk karesini çizince ekran yumuşakça kaybolur.
    /// Unity'nin açılış ekranı kapalı (Android 12+ önce sistemin ikonlu açılış ekranını gösterir, sonra bu ekran).
    /// Editörde Main'den doğrudan Play'e girilirse bu sınıf hiç çalışmaz; Main, Boot'a bağlı değil.
    /// Faz 3'te reklam onayı ve Firebase başlatma da burada yapılabilir.
    /// 72: 2. açılıştan itibaren çubuğun altında dönen bir ipucu (<see cref="Tips"/>); ipucu varken ekran en az
    /// <see cref="TipMinSeconds"/> sn kalır.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class BootLoader : MonoBehaviour
    {
        [Tooltip("Yüklenecek oyun sahnesi (Build Settings'te).")]
        [SerializeField] private string gameScene = "Main";
        [Tooltip("Arka plan (uzay); ekranı kaplar, taşan kenarlar kırpılır.")]
        [SerializeField] private Texture2D background;
        [Tooltip("Logo (arma + DICE BASTION).")]
        [SerializeField] private Texture2D logo;
        [Tooltip("Logonun genişliği, ekran genişliğine oran.")]
        [SerializeField, Range(0.3f, 1f)] private float logoWidth = 0.78f;
        [Tooltip("Logonun merkezi, ekran yüksekliğine oran (yukarıdan).")]
        [SerializeField, Range(0.2f, 0.7f)] private float logoCenterY = 0.42f;
        [Tooltip("İlerleme çubuğunun üst kenarı, ekran yüksekliğine oran (yukarıdan).")]
        [SerializeField, Range(0.5f, 0.95f)] private float barY = 0.82f;
        [Tooltip("İlerleme çubuğunun genişliği, ekran genişliğine oran.")]
        [SerializeField, Range(0.2f, 1f)] private float barWidth = 0.62f;
        [Tooltip("Ekran en az bu kadar görünür (sn): hızlı yüklemede logo bir anda kaybolmasın.")]
        [SerializeField] private float minSeconds = 1.2f;
        [Tooltip("Logonun belirmesi (sn).")]
        [SerializeField] private float logoFadeIn = 0.35f;
        [Tooltip("Main açılınca ekranın kaybolması (sn).")]
        [SerializeField] private float fadeOut = 0.35f;
        [Tooltip("Yükleme sırasında hedef kare hızı (Main'de GameBootstrap yeniden ayarlar).")]
        [SerializeField] private int targetFrameRate = 60;
        [SerializeField] private Color backgroundColor = new Color(0.035f, 0.043f, 0.118f);
        [SerializeField] private Color barFrameColor = new Color(0.47f, 0.35f, 0.16f);
        [SerializeField] private Color barTrackColor = new Color(0.08f, 0.07f, 0.14f, 0.92f);
        [SerializeField] private Color barFillColor = new Color(1f, 0.69f, 0.16f);

        private VisualElement _root, _logo, _fill;
        private Label _tip;

        /// <summary>72: ipucu varken ekran en az bu kadar görünür (sn; geliştirici: "2,5sn kalsın"). Okunacak kadar.</summary>
        public const float TipMinSeconds = 2.5f;
        /// <summary>72: açılış sayacı (cihazda). İpucu 2. açılıştan itibaren: ilk açılışta oyuncu henüz oynamadı.</summary>
        public const string LaunchKey = "ds_boot_launches";
        /// <summary>72: açılışta dönen ipuçları (İngilizce anahtar; dil tablolarında). Her açılışta sıradaki.</summary>
        public static readonly string[] Tips =
        {
            "Short pull: the die lands close and comes back sooner.",
            "Short pull keeps the top face. Long pull gives a random face.",
            "The die damages every enemy it hits on its way.",
            "Level up your faces in the Market's FACE LEVELS tab to make them hit harder.",   // 75 (4.8): sekmenin yeni adı
            "Roll over ×2 and ×3 pads to make that throw stronger.",
            "Lost a level? Buy permanent upgrades with crystals in the Market.",
        };

        /// <summary>72: bu açılışta gösterilen ipucunun İngilizce anahtarı (yoksa null); test için.</summary>
        public static string LastTip { get; private set; }

        /// <summary>Son açılışta Main'in yüklenip açılması (sn); test ve ölçüm için.</summary>
        public static float LastLoadSeconds { get; private set; }

        private void Awake()
        {
            Application.targetFrameRate = targetFrameRate;
            DontDestroyOnLoad(gameObject);   // Main açılınca da üstte kalsın, yumuşakça kaybolsun
            // 72: açılış sayısı; 2. açılıştan itibaren sıradaki ipucu
            int launches = PlayerPrefs.GetInt(LaunchKey, 0);
            PlayerPrefs.SetInt(LaunchKey, launches + 1);
            PlayerPrefs.Save();
            LastTip = launches >= 1 ? Tips[(launches - 1) % Tips.Length] : null;
            Build();
        }

        private void Build()
        {
            _root = GetComponent<UIDocument>().rootVisualElement;
            _root.style.position = Position.Absolute;
            _root.style.left = 0; _root.style.top = 0; _root.style.right = 0; _root.style.bottom = 0;

            var bg = new VisualElement { name = "boot-background", pickingMode = PickingMode.Ignore };
            Fill(bg);
            bg.style.backgroundColor = backgroundColor;
            if (background != null)
            {
                bg.style.backgroundImage = new StyleBackground(background);
                bg.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Cover));
            }
            _root.Add(bg);

            _logo = new VisualElement { name = "boot-logo", pickingMode = PickingMode.Ignore };
            _logo.style.position = Position.Absolute;
            _logo.style.opacity = 0f;
            if (logo != null)
            {
                _logo.style.backgroundImage = new StyleBackground(logo);
                _logo.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Contain));
            }
            _root.Add(_logo);

            var frame = new VisualElement { name = "boot-bar", pickingMode = PickingMode.Ignore };
            frame.style.position = Position.Absolute;
            frame.style.left = Length.Percent((1f - barWidth) * 50f);
            frame.style.width = Length.Percent(barWidth * 100f);
            frame.style.top = Length.Percent(barY * 100f);
            frame.style.height = 30;
            frame.style.backgroundColor = barTrackColor;
            SetBorder(frame, 3, barFrameColor, 9);
            frame.style.paddingLeft = 3; frame.style.paddingRight = 3; frame.style.paddingTop = 3; frame.style.paddingBottom = 3;
            _root.Add(frame);

            _fill = new VisualElement { name = "boot-bar-fill", pickingMode = PickingMode.Ignore };
            _fill.style.height = Length.Percent(100f);
            _fill.style.width = Length.Percent(0f);
            _fill.style.backgroundColor = barFillColor;
            _fill.style.borderTopLeftRadius = 5; _fill.style.borderBottomLeftRadius = 5;
            _fill.style.borderTopRightRadius = 5; _fill.style.borderBottomRightRadius = 5;
            frame.Add(_fill);

            // 72: ipucu (çubuğun altında, tek ya da iki satır; logoyla birlikte belirir)
            if (LastTip != null)
            {
                _tip = new Label(Loc.T(LastTip)) { name = "boot-tip", pickingMode = PickingMode.Ignore };
                _tip.style.position = Position.Absolute;
                _tip.style.left = Length.Percent(8f);
                _tip.style.right = Length.Percent(8f);
                _tip.style.top = Length.Percent(barY * 100f + 3.2f);
                _tip.style.fontSize = 40;
                _tip.style.color = new Color(0.88f, 0.9f, 0.97f);
                _tip.style.whiteSpace = WhiteSpace.Normal;
                _tip.style.unityTextAlign = TextAnchor.UpperCenter;
                _tip.style.opacity = 0f;
                _root.Add(_tip);
            }

            _root.RegisterCallback<GeometryChangedEvent>(_ => LayoutLogo());
        }

        // logonun en-boy oranı korunur: genişlik ekrandan, yükseklik dokudan
        private void LayoutLogo()
        {
            if (_logo == null || logo == null) return;
            float w = _root.resolvedStyle.width, h = _root.resolvedStyle.height;
            if (w <= 0f || h <= 0f) return;
            float lw = w * logoWidth, lh = lw * logo.height / logo.width;
            _logo.style.width = lw; _logo.style.height = lh;
            _logo.style.left = (w - lw) * 0.5f;
            _logo.style.top = h * logoCenterY - lh * 0.5f;
        }

        private IEnumerator Start()
        {
            float t0 = Time.realtimeSinceStartup;
            var op = SceneManager.LoadSceneAsync(gameScene, LoadSceneMode.Single);
            if (op == null)
            {
                Debug.LogError("[BOOT] scene not in build: " + gameScene);
                yield break;
            }
            op.allowSceneActivation = false;
            float shown = 0f;
            float minShow = _tip != null ? Mathf.Max(minSeconds, TipMinSeconds) : minSeconds;   // 72: ipucu okunsun
            while (true)
            {
                float el = Time.realtimeSinceStartup - t0;
                float load = Mathf.Clamp01(op.progress / 0.9f);              // Unity etkinleştirmeden önce 0.9'da bekler
                float target = Mathf.Min(load, el / Mathf.Max(0.01f, minShow));   // çubuk zamandan hızlı dolmasın
                shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 3f);
                _fill.style.width = Length.Percent(shown * 100f);
                _logo.style.opacity = Mathf.Clamp01(el / Mathf.Max(0.01f, logoFadeIn));
                if (_tip != null) _tip.style.opacity = _logo.style.opacity;
                if (op.progress >= 0.9f && el >= minShow && shown >= 0.999f) break;
                yield return null;
            }
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            LastLoadSeconds = Time.realtimeSinceStartup - t0;
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[BOOT] {0} ready in {1:0.00} s", gameScene, LastLoadSeconds));

            yield return null;   // Main ilk karesini çizsin
            _root.pickingMode = PickingMode.Ignore;
            for (float t = 0f; t < fadeOut; t += Time.unscaledDeltaTime)
            {
                _root.style.opacity = 1f - t / fadeOut;
                yield return null;
            }
            Destroy(gameObject);
        }

        private static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = 0; e.style.top = 0; e.style.right = 0; e.style.bottom = 0;
        }

        private static void SetBorder(VisualElement e, float width, Color color, float radius)
        {
            e.style.borderLeftWidth = width; e.style.borderRightWidth = width;
            e.style.borderTopWidth = width; e.style.borderBottomWidth = width;
            e.style.borderLeftColor = color; e.style.borderRightColor = color;
            e.style.borderTopColor = color; e.style.borderBottomColor = color;
            e.style.borderTopLeftRadius = radius; e.style.borderTopRightRadius = radius;
            e.style.borderBottomLeftRadius = radius; e.style.borderBottomRightRadius = radius;
        }
    }
}
