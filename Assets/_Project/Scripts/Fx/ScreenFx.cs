using System.Collections.Generic;
using DiceSiege.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.Fx
{
    /// <summary>
    /// 71 (1.2 madde 1, Design Session: VFX / juice, geliştirici: "B yi deneyelim"): kenar parlaması. Büyük ve orta yüz
    /// efektlerinde ekranın yalnız kenarları bir an efektin rengiyle parlar; orta (oyun alanı) temiz kalır. HUD'un en altında
    /// tek bir öğe (dokunuş yakalamaz), dokusu koddan üretilen kenar geçişi. Tek atım (hızlı yükseliş, yumuşak sönüş), yanıp
    /// sönme yok; saniyede en çok 3 atım (WCAG 2.3.1 "üç flaş" sınırı): MinGap içinde gelen istek ancak daha güçlüyse o anki
    /// atımı güçlendirir, yeni atım başlatmaz. Oyun zamanıyla (duraklatınca ve kart seçimi açıkken durur). "EKRAN EFEKTİ"
    /// ayarı kapalıyken çalışmaz.
    /// 71 (geliştirici: "art arda steady atmaya başlanacak ilerideki levellarda parlama fazla gelebilir ... göz yorar"; onay:
    /// "Tamamdır deneyelim"): iki katmanlı sınır. (1) Her tarifin kendi bekleme süresi (FxCue.screenCooldown): aynı efekt
    /// süresi dolmadan tekrar gelirse parlama atlanır (parçacık / ses / halka çalışır). (2) Alışma: son FatigueWindow (8) sn'deki
    /// parlama sayısına göre güç (Fatigue: %100, %50, sonra yok). Boss → Çekirdek darbesi ikisinden de muaf.
    /// Yüz efektlerinin sarsıntısı da aynı alışmayla küçülür (ShakeFactor).
    /// </summary>
    public static class ScreenFx
    {
        /// <summary>İki atımın başlangıcı arasında en az bu kadar (sn): saniyede en çok 3.</summary>
        public const float MinGap = 0.34f;
        private const float Attack = 0.08f;   // 71: 0.04 → 0.08, yumuşak yükseliş (ani flaş gibi gelmesin)
        private const float EdgeX = 0.15f, EdgeY = 0.07f;   // geçişin ekran genişliği / yüksekliğindeki payı (ilk denemede 0.24 / 0.12: ekranın çoğunu boyuyordu)

        /// <summary>Alışma penceresi (sn) ve sırayla güç çarpanları; listenin sonundan sonrası 0 (atlanır).</summary>
        public const float FatigueWindow = 8f;   // 71: 5 → 8 (bot ölçümü: 5 sn / 100-70-45 isteklerin yalnız ~%12'sini kesiyordu)
        public static readonly float[] Fatigue = { 1f, 0.5f };   // 71: 100 / 70 / 45 → 100 / 50 (geliştirici: "göz yormaması için elinden geleni yap")

        private static readonly List<float> _recent = new List<float>(8);        // parlama zamanları (oyun zamanı)
        private static readonly List<float> _recentShake = new List<float>(8);   // yüz sarsıntısı zamanları
        private static readonly Dictionary<object, float> _lastByKey = new Dictionary<object, float>();

        private static VisualElement _el;
        private static Texture2D _tex;
        private static float _t = -1f, _dur, _peak, _startAt = -10f;
        private static Color _color;

        /// <summary>Test: başlatılan atım sayısı.</summary>
        public static int Pulses { get; private set; }
        /// <summary>Test: daha güçlü istekle büyütülen atım sayısı.</summary>
        public static int Boosts { get; private set; }
        /// <summary>Test: istek sayısı (ayar açıkken).</summary>
        public static int Requests { get; private set; }
        /// <summary>Test: bekleme süresi yüzünden atlanan.</summary>
        public static int SkippedCooldown { get; private set; }
        /// <summary>Test: alışma yüzünden atlanan.</summary>
        public static int SkippedFatigue { get; private set; }
        /// <summary>Test: istek zamanları (oyun zamanı; en çok 2 000).</summary>
        public static readonly List<float> RequestTimes = new List<float>();
        /// <summary>Test: o anki saydamlık (0–1).</summary>
        public static float Alpha { get; private set; }
        /// <summary>Test: o anki renk.</summary>
        public static Color Color => _color;

        /// <summary>HUD kökünün en altına öğeyi koyar (HudScreen.Bind).</summary>
        public static void Attach(VisualElement root)
        {
            if (root == null) return;
            if (_el != null && _el.parent == root) return;
            _el?.RemoveFromHierarchy();
            if (_tex == null) _tex = MakeTexture();
            _el = new VisualElement { name = "hud-screenfx", pickingMode = PickingMode.Ignore };
            var s = _el.style;
            s.position = Position.Absolute;
            s.left = 0; s.top = 0; s.right = 0; s.bottom = 0;
            s.backgroundImage = new StyleBackground(_tex);
            s.unityBackgroundImageTintColor = new Color(1f, 1f, 1f, 0f);
            s.display = DisplayStyle.None;
            root.Insert(0, _el);
            Clear();
        }

        public static void Detach()
        {
            _el?.RemoveFromHierarchy();
            _el = null;
            _t = -1f;
            Alpha = 0f;
        }

        /// <summary>
        /// Kenar parlaması: renk, tepe saydamlığı (0–1), toplam süre (sn). key + cooldown: aynı kaynak (tarif) bu kadar sn
        /// içinde bir kez parlar. exempt: bekleme ve alışma uygulanmaz (Boss → Çekirdek).
        /// </summary>
        public static void Pulse(Color color, float strength, float duration, object key = null, float cooldown = 0f, bool exempt = false)
        {
            if (_el == null || strength <= 0f || !ScreenEffects.Enabled) return;
            float now = Time.time;
            Requests++;
            if (RequestTimes.Count < 2000) RequestTimes.Add(now);
            if (!exempt)
            {
                float last;
                if (key != null && cooldown > 0f && _lastByKey.TryGetValue(key, out last) && now - last < cooldown) { SkippedCooldown++; return; }
                float k = FatigueFactor(_recent, now);
                if (k <= 0f) { SkippedFatigue++; return; }
                strength *= k;
            }
            strength = Mathf.Clamp01(strength);
            duration = Mathf.Max(Attack + 0.05f, duration);
            if (now - _startAt < MinGap)
            {
                // yeni atım yok; yalnız daha güçlüyse o anki atım büyür (sönüşün başına döner, dip yok)
                if (_t < 0f || strength <= _peak + 0.02f) return;   // aynı güçteki tekrar (şimşek yağmuru) yeni parlama sayılmaz
                _peak = strength;
                _color = color;
                _t = Attack;
                _dur = Mathf.Max(duration, Attack + 0.05f);
                Boosts++;
                Remember(key, now);
                Apply();
                return;
            }
            _color = color;
            _peak = strength;
            _dur = duration;
            _t = 0f;
            _startAt = now;
            Pulses++;
            Remember(key, now);
            _el.style.display = DisplayStyle.Flex;
            Apply();
        }

        /// <summary>
        /// Yüz efektinin sarsıntı çarpanı (alışma; FxSystem). Çağrı bir sarsıntı sayılır: son FatigueWindow sn'de 0, 1, 2
        /// sarsıntı varsa %100, %70, %45; daha fazlaysa 0. Ayar kapalıyken 0.
        /// </summary>
        public static float ShakeFactor()
        {
            if (!ScreenEffects.Enabled) return 0f;
            float now = Time.time;
            float k = FatigueFactor(_recentShake, now);
            if (k > 0f) _recentShake.Add(now);
            return k;
        }

        /// <summary>Yeni koşu: alışma ve bekleme süreleri sıfırlanır.</summary>
        public static void ResetBudget()
        {
            _recent.Clear();
            _recentShake.Clear();
            _lastByKey.Clear();
        }

        /// <summary>Test sayaçları.</summary>
        public static void ResetStats()
        {
            Pulses = Boosts = Requests = SkippedCooldown = SkippedFatigue = 0;
            RequestTimes.Clear();
        }

        private static float FatigueFactor(List<float> times, float now)
        {
            for (int i = times.Count - 1; i >= 0; i--) if (now - times[i] >= FatigueWindow || times[i] > now) times.RemoveAt(i);
            return times.Count < Fatigue.Length ? Fatigue[times.Count] : 0f;
        }

        private static void Remember(object key, float now)
        {
            _recent.Add(now);
            if (key != null) _lastByKey[key] = now;
        }

        /// <summary>Her kare (HudScreen.Update, oyun zamanı).</summary>
        public static void Tick(float dt)
        {
            if (_t < 0f || _el == null) return;
            _t += dt;
            if (_t >= _dur) { Clear(); return; }
            Apply();
        }

        /// <summary>Hemen söndürür (yeni koşu, menüye dönüş, ayar kapandı).</summary>
        public static void Clear()
        {
            _t = -1f;
            Alpha = 0f;
            if (_el == null) return;
            _el.style.unityBackgroundImageTintColor = new Color(1f, 1f, 1f, 0f);
            _el.style.display = DisplayStyle.None;
        }

        private static float Current()
        {
            if (_t < 0f) return 0f;
            if (_t < Attack) return _peak * (_t / Attack);
            float u = Mathf.Clamp01((_t - Attack) / Mathf.Max(0.01f, _dur - Attack));
            return _peak * (1f - u) * (1f - u);
        }

        private static void Apply()
        {
            Alpha = Current();
            _el.style.unityBackgroundImageTintColor = new Color(_color.r, _color.g, _color.b, Alpha);
        }

        /// <summary>Beyaz, kenarda dolu, içe doğru sönen geçiş (köşeler biraz daha dolu). Ekrana gerilir.</summary>
        private static Texture2D MakeTexture()
        {
            const int w = 64, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "T_ScreenFxEdge", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float fy = Mathf.Clamp01(1f - Mathf.Min(v, 1f - v) / EdgeY);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float fx = Mathf.Clamp01(1f - Mathf.Min(u, 1f - u) / EdgeX);
                    float a = 1f - (1f - fx * fx * fx) * (1f - fy * fy * fy);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
