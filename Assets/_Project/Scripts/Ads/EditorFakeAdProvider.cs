// 57: yalnız editörde derlenir (mağaza build'inde sahte reklam sağlayıcısı yok; AdService #if UNITY_EDITOR ile kullanır).
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceSiege.Ads
{
    /// <summary>
    /// 46 (Adım 3): editörde sahte reklam. Ağa gitmez; yükleme ve gösterim gerçek zamanla kısa bekler (oyun duruyorken de).
    /// Testte <see cref="Next"/> ile sonuç, <see cref="NoFill"/> ile "reklam yok", <see cref="AdService.SimulateOffline"/> ile
    /// internetsizlik seçilir.
    /// </summary>
    public sealed class EditorFakeAdProvider : IAdProvider
    {
        public enum Outcome { Reward, Close, ShowFail }

        /// <summary>Sonraki gösterimin sonucu.</summary>
        public static Outcome Next = Outcome.Reward;
        /// <summary>Yüklemeler "reklam yok" (no fill) ile düşer.</summary>
        public static bool NoFill;
        public static float LoadSeconds = 0.4f;
        public static float ShowSeconds = 0.6f;
        /// <summary>Sayaçlar (test raporu).</summary>
        public static int Loads, Shows;

        private readonly MonoBehaviour _host;
        private readonly HashSet<AdPlacement> _loaded = new HashSet<AdPlacement>();

        public EditorFakeAdProvider(MonoBehaviour host) { _host = host; }

        public void Initialize(AdPrivacy privacy, Action done) => _host.StartCoroutine(After(0.1f, done));

        public void SetPrivacy(AdPrivacy privacy) { }

        public void Load(AdPlacement p, string unitId, Action<bool, string> done)
        {
            Loads++;
            _host.StartCoroutine(After(LoadSeconds, () =>
            {
                if (NoFill || AdService.SimulateOffline) { done(false, NoFill ? "fake no fill" : "fake offline"); return; }
                _loaded.Add(p);
                done(true, null);
            }));
        }

        public bool CanShow(AdPlacement p) => _loaded.Contains(p);

        public void Show(AdPlacement p, Action onReward, Action onClosed, Action<string> onFailed)
        {
            if (!_loaded.Contains(p)) { onFailed("fake not loaded"); return; }
            _loaded.Remove(p);
            Shows++;
            var outcome = Next;
            _host.StartCoroutine(After(ShowSeconds, () =>
            {
                switch (outcome)
                {
                    case Outcome.Reward:
                        if (AdUnits.IsRewarded(p)) onReward();
                        onClosed();
                        break;
                    case Outcome.Close: onClosed(); break;
                    default: onFailed("fake show fail"); break;
                }
            }));
        }

        public void Discard(AdPlacement p) => _loaded.Remove(p);

        private static IEnumerator After(float seconds, Action a)
        {
            yield return new WaitForSecondsRealtime(seconds);
            a?.Invoke();
        }
    }
}
#endif
