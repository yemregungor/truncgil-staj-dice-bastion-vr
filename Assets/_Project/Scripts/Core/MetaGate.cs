namespace DiceSiege.Core
{
    /// <summary>
    /// VR sürümü: Meta (Facebook) SDK kaldırıldı; olay gönderilmez. Eski API derleme bozulmasın diye yerinde;
    /// izin ekranı kaldırılınca silinecek.
    /// </summary>
    public static class MetaGate
    {
        public static bool Initialized => false;

        public static void Apply(string reason) { }
    }
}
