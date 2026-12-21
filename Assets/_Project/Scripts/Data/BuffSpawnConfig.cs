using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>
    /// Buff çıkış ve alma kuralları (09, Design Session #8). Başlangıç değerleri, oynayarak ayarlanacak.
    /// Arena sistemi gelince (paket 3) arenanın verisine taşınacak: her arena kendi buff türleri ve kuralları.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Buff Spawn Config", fileName = "BuffSpawnConfig")]
    public class BuffSpawnConfig : ScriptableObject
    {
        [Tooltip("Çıkabilecek buff türleri (ağırlık türün kendisinde).")]
        public BuffConfig[] buffs;

        [Header("Zamanlama (sn, oyun zamanı)")]
        public float intervalMin = 8f;
        public float intervalMax = 12f;
        [Tooltip("Dalga başladıktan sonra ilk buff'a kadar.")]
        public float firstDelay = 4f;
        [Tooltip("Uygun yer bulunamazsa yeniden deneme aralığı.")]
        public float retryDelay = 1f;
        [Min(1)] public int maxActive = 2;

        [Header("Yer")]
        [Tooltip("Seçilen düşmanın bu kadar saniye sonra varacağı yere konur.")]
        public float leadTime = 2.5f;
        [Tooltip("Sadece kaleye en yakın bu kadar düşman arasından seçilir (öndekiler).")]
        [Min(1)] public int frontCandidates = 5;
        [Tooltip("Kale hattından en az bu kadar ileride (m): barikata yapışık buff olmasın.")]
        public float minDistanceFromFront = 2f;
        [Tooltip("En ileri z (m): kapının dibinde çıkmasın.")]
        public float maxZ = 18f;
        [Tooltip("Arena yarı genişliği (m); buff yarıçapı ayrıca düşülür.")]
        public float halfWidth = 4.8f;
        [Tooltip("İki buff merkezi arasında en az mesafe (m).")]
        public float minSeparation = 2.5f;

        [Header("Alma")]
        [Tooltip("Zarın merkezi bu yükseklikten alçaksa alabilir (m). Yerde duran zar ~0.55: havadan geçen almaz.")]
        public float pickupMaxHeight = 1.0f;
        [Tooltip("Zar izinin buff'a değme payı (m, merkezden). Zar kenarı 1.1.")]
        public float dieReach = 0.5f;
        [Tooltip("Zar en az bu hızla hareket ediyor olmalı (m/sn).")]
        public float pickupMinSpeed = 0.3f;
    }
}
