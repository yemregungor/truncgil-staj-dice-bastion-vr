using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 28 (Design Session #28, K18): arayüzün ortak geçiş dili. Ekranlar anında açılıp kapanmak yerine opaklık + ölçek +
    /// kaydırmayla (USS geçişleri; Unity'nin önerdiği transform / opaklık özellikleri, layout yeniden hesaplanmaz) girer ve çıkar.
    /// <para>Giriş ease-out (hızlı başlar, yumuşak oturur), çıkış ease-in (yoldan çabuk çekilir). Süreler kısa: giriş ~250 ms,
    /// pencere ~220 ms, sekme ~200 ms, panel ~180 ms, çıkış ~180 ms.</para>
    /// <para>Başlangıç değerleri hemen (süresiz) yazılır, hedef bir kare sonra (<see cref="StartDelayMs"/>) panelin zamanlayıcısında:
    /// UI Toolkit önbellekteki değerden bir değişiklik görmezse ya da değer zamanlayıcı dışından aynı karede yazılırsa geçişi
    /// atlıyor (ölçüldü). Çıkış bitince <c>display: none</c> ve satır içi değerler temizlenir.
    /// Çıkış sürerken eleman dokunuş almaz (iki kez basılmasın). Zaman ölçeğinden bağımsız (panelin kendi saati).</para>
    /// </summary>
    public static class UiMotion
    {
        public const int EnterMs = 250;
        public const int ExitMs = 180;
        public const int WindowMs = 220;
        public const int TabMs = 200;
        public const int SheetMs = 180;
        public const int FadeMs = 150;
        /// <summary>Hedef değerin yazılması için bekleme (bir kare; önce başlangıç değeri hesaplansın).</summary>
        public const int StartDelayMs = 20;

        private static readonly List<StylePropertyName> Props = new List<StylePropertyName>
        {
            new StylePropertyName("opacity"), new StylePropertyName("scale"), new StylePropertyName("translate")
        };

        private static readonly Dictionary<VisualElement, IVisualElementScheduledItem> Pending =
            new Dictionary<VisualElement, IVisualElementScheduledItem>();
        private static readonly HashSet<VisualElement> Leaving = new HashSet<VisualElement>();
        private static readonly HashSet<VisualElement> Hooked = new HashSet<VisualElement>();

        /// <summary>Test / ölçüm: son başlatılan geçişler (eleman adı, tür, süre).</summary>
        public static int StartedCount { get; private set; }

        // ------------------------------------------------------------------ görünürlük

        /// <summary>Elemanı gösterir (display: flex) ve girişi oynatır.</summary>
        public static void Show(VisualElement e, float fromScale, float fromX, float fromY, int ms, float fromOpacity = 0f)
        {
            if (e == null) return;
            e.style.display = DisplayStyle.Flex;
            Enter(e, fromScale, fromX, fromY, ms, fromOpacity);
        }

        /// <summary>Çıkışı oynatır, bitince gizler (display: none). Zaten gizliyse hemen.</summary>
        public static void Hide(VisualElement e, float toScale, float toX, float toY, int ms, Action done = null)
        {
            if (e == null) return;
            if (e.style.display.value == DisplayStyle.None || e.resolvedStyle.display == DisplayStyle.None)
            {
                Snap(e, false);
                done?.Invoke();
                return;
            }
            Exit(e, toScale, toX, toY, ms, true, () =>
            {
                e.style.display = DisplayStyle.None;
                Clear(e);
                done?.Invoke();
            });
        }

        /// <summary>Geçişsiz göster / gizle (bekleyen geçişi iptal eder).</summary>
        public static void Snap(VisualElement e, bool shown)
        {
            if (e == null) return;
            Cancel(e);
            Clear(e);
            e.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ------------------------------------------------------------------ hareket (eleman görünür kalır)

        /// <summary>Görünür bir elemanı başlangıç değerlerinden (opaklık, ölçek, kayma) yerine oturtur (ease-out).</summary>
        public static void Enter(VisualElement e, float fromScale, float fromX, float fromY, int ms, float fromOpacity = 0f)
        {
            if (e == null) return;
            Cancel(e);
            Leaving.Remove(e);
            SetTransition(e, 0, EasingMode.Linear);
            e.style.opacity = fromOpacity;
            e.style.scale = new StyleScale(new Scale(new Vector2(fromScale, fromScale)));
            e.style.translate = new StyleTranslate(new Translate(new Length(fromX, LengthUnit.Pixel), new Length(fromY, LengthUnit.Pixel)));
            StartedCount++;
            Pending[e] = e.schedule.Execute(() =>
            {
                Pending.Remove(e);
                SetTransition(e, ms, EasingMode.EaseOutCubic);
                e.style.opacity = 1f;
                e.style.scale = new StyleScale(new Scale(Vector2.one));
                e.style.translate = new StyleTranslate(new Translate(new Length(0f, LengthUnit.Pixel), new Length(0f, LengthUnit.Pixel)));
            }).StartingIn(StartDelayMs);
        }

        /// <summary>Elemanı hedef değerlere götürür (ease-in); bitince <paramref name="done"/>. Bu sırada dokunuş almaz.</summary>
        public static void Exit(VisualElement e, float toScale, float toX, float toY, int ms, bool fade = true, Action done = null)
        {
            if (e == null) return;
            Cancel(e);
            HookInput(e);
            Leaving.Add(e);
            StartedCount++;
            // Hedef değerler panelin zamanlayıcısında yazılır: dışarıdan (ör. editör güncellemesinden) aynı karede yazılınca
            // geçiş başlamadan değer atlıyordu (ölçüldü, 28). Giriş de böyle.
            Pending[e] = e.schedule.Execute(() =>
            {
                SetTransition(e, ms, EasingMode.EaseInCubic);
                if (fade) e.style.opacity = 0f;
                e.style.scale = new StyleScale(new Scale(new Vector2(toScale, toScale)));
                e.style.translate = new StyleTranslate(new Translate(new Length(toX, LengthUnit.Pixel), new Length(toY, LengthUnit.Pixel)));
                Pending[e] = e.schedule.Execute(() =>
                {
                    Pending.Remove(e);
                    Leaving.Remove(e);
                    done?.Invoke();
                }).StartingIn(ms + 10);
            }).StartingIn(StartDelayMs);
        }

        /// <summary>Eleman ekrandan kalkınca (OnDisable) kayıtları bırakır.</summary>
        public static void Forget(VisualElement e)
        {
            if (e == null) return;
            Cancel(e);
            Leaving.Remove(e);
            Hooked.Remove(e);
        }

        /// <summary>Çıkış sürüyor mu (test).</summary>
        public static bool IsLeaving(VisualElement e) => e != null && Leaving.Contains(e);

        // ------------------------------------------------------------------ iç

        private static void Cancel(VisualElement e)
        {
            if (Pending.TryGetValue(e, out var item))
            {
                item.Pause();
                Pending.Remove(e);
            }
        }

        private static void Clear(VisualElement e)
        {
            e.style.transitionDuration = StyleKeyword.Null;
            e.style.transitionProperty = StyleKeyword.Null;
            e.style.transitionTimingFunction = StyleKeyword.Null;
            e.style.opacity = StyleKeyword.Null;
            e.style.scale = StyleKeyword.Null;
            e.style.translate = StyleKeyword.Null;
            Leaving.Remove(e);
        }

        private static void SetTransition(VisualElement e, int ms, EasingMode easing)
        {
            e.style.transitionProperty = new StyleList<StylePropertyName>(Props);
            var t = new TimeValue(Mathf.Max(0, ms), TimeUnit.Millisecond);
            e.style.transitionDuration = new StyleList<TimeValue>(new List<TimeValue> { t, t, t });
            var f = new EasingFunction(easing);
            e.style.transitionTimingFunction = new StyleList<EasingFunction>(new List<EasingFunction> { f, f, f });
        }

        /// <summary>Çıkış sürerken elemanın içine dokunuş inmesin (TrickleDown'da durdurulur).</summary>
        private static void HookInput(VisualElement e)
        {
            if (!Hooked.Add(e)) return;
            e.RegisterCallback<PointerDownEvent>(Block, TrickleDown.TrickleDown);
            e.RegisterCallback<PointerUpEvent>(Block, TrickleDown.TrickleDown);
            e.RegisterCallback<ClickEvent>(Block, TrickleDown.TrickleDown);
        }

        private static void Block(EventBase evt)
        {
            if (evt.currentTarget is VisualElement ve && Leaving.Contains(ve)) evt.StopPropagation();
        }
    }
}
