using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>
    /// Buff'ın ne yaptığı (10, Design Session #9). Multiplier "güç" yuvasına, diğerleri "davranış" yuvasına girer:
    /// zar ikisinden birer tane taşıyabilir.
    /// </summary>
    public enum BuffKind
    {
        /// <summary>O atışın yüz etkisi (imza değeri dahil) ve çarpma hasarı × multiplier.</summary>
        Multiplier,
        /// <summary>Zar yere değince olduğu yerde durur (tam isabet).</summary>
        Sticky,
        /// <summary>Yüz etkisi aynı yerde ikinci kez çalışır.</summary>
        Echo,
        /// <summary>Çarpma hasarı ve savurma büyür ("bowling topu").</summary>
        Heavy
    }

    /// <summary>
    /// Bir buff türü (09, Design Session #8): düşmanların yolunda süreli görünen, zarın sekerken ya da
    /// yuvarlanırken toplayıp o atışı güçlendirdiği alan. Sabit bölgelerin (×2, ×3, ×½) yerini aldı.
    /// 10: davranış buff'ları (Sticky, Echo, Heavy).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Buff Config", fileName = "Buff")]
    public class BuffConfig : ScriptableObject
    {
        [Header("Kimlik")]
        public string id = "double";
        [Tooltip("Alınınca görünen yazı (İngilizce). 22: zeminde artık ikon.")]
        public string label = "×2";
        public Color color = new Color(1f, 0.85f, 0.3f);
        [Tooltip("22: pad'in ortasındaki ikon (UI/Icons/Buffs, beyaz + koyu dış çizgi). Boşsa ikon çizilmez.")]
        public Texture2D icon;

        [Header("Etki")]
        [Tooltip("10: Multiplier güç yuvasına, diğerleri davranış yuvasına girer.")]
        public BuffKind kind = BuffKind.Multiplier;
        [Tooltip("Multiplier: o atışın yüz etkisi (imza değeri dahil) ve çarpma hasarı × bu.")]
        public float multiplier = 2f;

        [Header("Sticky")]
        [Tooltip("Zar yere değince uygulanan doğrusal sönüm (normal zemin sönümü 3).")]
        public float stickLinearDamping = 25f;
        [Tooltip("Açısal sönüm: düşük tutulur ki zar bir yüzüne devrilip otursun.")]
        public float stickAngularDamping = 8f;

        [Header("Echo")]
        [Tooltip("Yüz etkisinin ikinci kez çalışma gecikmesi (sn, oyun zamanı).")]
        public float echoDelay = 0.35f;

        [Header("Heavy")]
        [Tooltip("Çarpma hasarı × bu (güç buff'ıyla da çarpılır).")]
        public float impactMultiplier = 3f;
        [Tooltip("Çarpmada savurma mesafesi × bu.")]
        public float knockbackMultiplier = 2f;

        [Header("Alan")]
        [Tooltip("Zemindeki yarıçap (m). Zarın izi değince alınır.")]
        public float radius = 0.8f;
        [Tooltip("Görünme süresi (sn, oyun zamanı: draft açıkken akmaz).")]
        public float lifetime = 6f;

        [Header("Çıkış")]
        [Tooltip("Türler arası çıkma ağırlığı. 0: hiç çıkmaz.")]
        [Min(0f)] public float weight = 1f;

        /// <summary>Güç yuvasına mı girer (×2 / ×3).</summary>
        public bool IsPower => kind == BuffKind.Multiplier;
    }
}
