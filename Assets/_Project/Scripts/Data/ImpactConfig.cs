using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>
    /// Zarın fiziksel çarpma hasarı (GDD 3.2: "hiçbir fırlatış boşa gitmez").
    /// Design Session #2: zar düşmanların içinden geçer, değdiği her düşmana atış başına bir kez vurur.
    /// Design Session #9 (10): içinden geçme korundu (sert çarpışma vuruşu yarıya indiriyor, kılavuzu bozuyor);
    /// vuruş hissi görsel: düşmanın ezilmesi, parlama, halka, kamera sarsıntısı, savrulma ve ses. Zaman durdurma
    /// (hitstop) denendi, geliştiriciyi rahatsız etti, kaldırıldı.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Impact Config", fileName = "ImpactConfig")]
    public class ImpactConfig : ScriptableObject
    {
        [Header("Hasar")]
        [Tooltip("GDD Ek A: 10 (meta ile +10).")]
        public float damage = 10f;
        [Tooltip("Zar bu hızın altındaysa (m/s) çarpma sayılmaz: duran zar, içinden yürüyen düşmana vurmaz.")]
        public float minSpeed = 1f;
        [Tooltip("Zarın yatay temas yarıçapı. Düşman yarıçapı buna eklenir.")]
        public float dieContactRadius = 0.6f;
        [Tooltip("Zar merkezinden alt kenarına yaklaşık mesafe. Alt kenar düşmanın boyundan yüksekse vurmaz.")]
        public float dieHalfHeight = 0.55f;

        [Header("Savrulma")]
        [Tooltip("10: 1.2 → 1.6 (vuruş hissi, Design Session #9).")]
        public float knockbackDistance = 1.6f;
        public float knockbackDuration = 0.3f;
        [Tooltip("10: 0.4 → 0.6.")]
        public float knockbackHop = 0.6f;
        [Tooltip("0: sadece zardan dışarı, 1: sadece zarın gidiş yönü.")]
        [Range(0f, 1f)] public float knockbackAlongVelocity = 0.5f;

        [Header("Geri bildirim (10: zaman durmaz, his görselden)")]
        [Tooltip("Beyaz parlama (sn). 10: 0.08 → 0.1.")]
        public float hitFlashDuration = 0.1f;
        [Tooltip("Vurulan düşman bir an ezilip genişler: genişleme oranı (0.3 = %30).")]
        public float punchStrength = 0.3f;
        public float punchDuration = 0.15f;
        [Tooltip("Heavy buff'lı vuruşta ezilme × bu.")]
        public float heavyPunchMultiplier = 1.6f;
        [Tooltip("Vuruş noktasında küçük beyaz halka (m). 0: yok.")]
        public float impactRingRadius = 0.45f;
        [Tooltip("Öldüren vuruşta kamera sarsıntısı (m). 0: yok.")]
        public float shakeOnKill = 0.12f;
        [Tooltip("Heavy vuruşunda kamera sarsıntısı (m).")]
        public float shakeOnHeavy = 0.2f;
        public float shakeDuration = 0.15f;

        [Header("Deney: (c) modu")]
        [Tooltip("Açıkken zar havadayken düşmanlara fiziksel olarak çarpıp seker. Sonuç kesinleşince (kilit) düşmanlar yine içinden geçer.")]
        public bool physicalCollision;
        [Tooltip("(c) modunda zar düşmanın içine giremediği için merkezler temas anında bile uzak kalır. Temas mesafesine bu kadar pay eklenir.")]
        public float physicalContactMargin = 0.3f;

    }
}
