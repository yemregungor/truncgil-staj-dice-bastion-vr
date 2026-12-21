using System;

namespace DiceSiege.Ads
{
    /// <summary>
    /// VR sürümü: reklam ağı yok. Hiçbir reklam yüklenmez ya da gösterilmez; <see cref="AdService.Disabled"/> ile oyun
    /// reklamsız modda çalışır. Reklam kodu kaldırılınca silinecek.
    /// </summary>
    public sealed class NoAdProvider : IAdProvider
    {
        public void Initialize(AdPrivacy privacy, Action done) => done?.Invoke();

        public void SetPrivacy(AdPrivacy privacy) { }

        public void Load(AdPlacement p, string unitId, Action<bool, string> done) => done?.Invoke(false, "no ads in VR");

        public bool CanShow(AdPlacement p) => false;

        public void Show(AdPlacement p, Action onReward, Action onClosed, Action<string> onFailed) => onFailed?.Invoke("no ads in VR");

        public void Discard(AdPlacement p) { }
    }
}
