using System;

namespace DiceSiege.Ads
{
    /// <summary>
    /// VR sürümü: Google UMP (reklam rızası) kaldırıldı. Reklam olmadığı için rıza sorulmaz; çağıranlar hemen
    /// "gerekmiyor" sonucu alır. Eski API derleme bozulmasın diye yerinde; reklam kodu kaldırılınca silinecek.
    /// </summary>
    public static class ConsentGate
    {
        public enum Result { Error, NotRequired, Regulated }

        public static Result Last { get; private set; } = Result.NotRequired;
        public static bool LastRegulated => false;
        public static bool CanRequestAds => false;
        public static bool PrivacyOptionsRequired => false;

        public static void Update(bool underAge, Action<Result> done)
        {
            Last = Result.NotRequired;
            done?.Invoke(Last);
        }

        public static void ShowFormIfRequired(Action done) => done?.Invoke();

        public static void ShowPrivacyOptions(Action done) => done?.Invoke();
    }
}
