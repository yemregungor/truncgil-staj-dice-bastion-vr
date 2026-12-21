namespace DiceSiege.Core
{
    /// <summary>
    /// VR sürümü: Firebase (Analytics, Crashlytics) kaldırıldı; analitik olaylar yalnız yerel günlüğe gider
    /// (<see cref="Analytics"/>). Eski API derleme bozulmasın diye yerinde; analitik kodu sadeleştirilince silinecek.
    /// </summary>
    public static class FirebaseGate
    {
        public static void Apply(string reason) { }
    }
}
