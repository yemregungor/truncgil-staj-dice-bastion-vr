using System.Globalization;
using DiceSiege.Data.Faces;
using UnityEngine;

namespace DiceSiege.Data.Items
{
    /// <summary>
    /// Zar eşyası (11, paket 2): zara takılan kalıcı küçük etki; koşu yeniden başlayınca silinir.
    /// Zar en fazla 2 eşya taşır (Slice &amp; Dice), aynı eşya bir zarda iki kez olmaz. Yüzler gibi her eşya
    /// kendi alt sınıfı; asset paylaşıldığı için içine çalışma anı durumu yazılmaz. Sistemler eşyaya sorar:
    /// DieImpactSystem (çarpma), BuffManager (buff alma mesafesi), FaceResolver (sonuç ve ikinci tetikleme),
    /// DieThrower (15: Steady eşiği).
    /// </summary>
    public abstract class DieItemConfig : ScriptableObject
    {
        [Header("Kimlik")]
        public string id;
        public string displayName;
        [Tooltip("Kısa ad: eşya yuvası ve el göstergesi (3-4 harf).")]
        public string shortLabel;
        public Color color = Color.white;
        [Tooltip("Boşsa kartta kısa ad yazar.")]
        public Texture2D icon;
        [Tooltip("13: eşyanın etkisi çalışınca oynayan görünüş tarifi (Blank Spark). Boş: sadece halka.")]
        public FxCue cue;

        [Header("Draft")]
        [Tooltip("Eşya kartları arasında gelme ağırlığı. 0: hiç gelmez.")]
        [Min(0f)] public float draftWeight = 1f;

        /// <summary>Çarpma hasarı çarpanı (1: etkisiz).</summary>
        public virtual float ImpactMultiplier => 1f;
        /// <summary>Çarpmada savurma çarpanı (1: etkisiz).</summary>
        public virtual float KnockbackMultiplier => 1f;
        /// <summary>Buff alma mesafesine eklenen (m).</summary>
        public virtual float PickupReachBonus => 0f;
        /// <summary>Sonucun ikinci kez çalışma olasılığı (0..1).</summary>
        public virtual float EchoChance => 0f;
        /// <summary>İkinci tetiklemenin gecikmesi (sn, oyun zamanı).</summary>
        public virtual float EchoDelay => 0.35f;
        /// <summary>15: Steady eşiğine eklenen güç (Steady Grip). Toplam ThrowConfig.steadyCapPower'ı geçmez.</summary>
        public virtual float SteadyRangeBonus => 0f;

        /// <summary>Bu yüz tetiklenince eşyanın bir etkisi var mı (örn. Blank Spark: Blank). İkinci tetikleme kararı için.</summary>
        public virtual bool ActsOn(FaceConfig face) => false;

        /// <summary>Yüz tetiklendikten hemen sonra (Blank dahil) çağrılır; ikinci tetiklemede de.</summary>
        public virtual void OnFaceResolved(in FaceContext ctx, FaceConfig face) { }

        /// <summary>Draft kartı için kısa açıklama (İngilizce). Sayılar asset'ten gelir.</summary>
        public abstract string Describe();

        /// <summary>Kart metni için sayı: 1.5, 20.</summary>
        protected static string Num(float v) => v.ToString("0.#", DiceSiege.Core.Loc.Culture);   // 33: Türkçede ondalık virgül

        /// <summary>33: açıklama şablonu (İngilizce şablon, dilin tablosundan; <see cref="DiceSiege.Core.Loc.F"/>).</summary>
        protected static string Text(string en, params object[] args) => DiceSiege.Core.Loc.F(en, args);
    }
}
