using System;
using System.Globalization;
using DiceSiege.Combat;
using DiceSiege.Dice;
using DiceSiege.Economy;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>Bir yüzün tetiklendiği anın bilgisi.</summary>
    public struct FaceContext
    {
        /// <summary>Efekt merkezi (zemin, y=0): zarın sonucun açıklandığı andaki konumu.</summary>
        public Vector3 Position;
        public int Level;
        /// <summary>Hasar çarpanı: seviye × buff × Kutsama (ileride × koşu güçlendirmeleri, GDD 3.2).</summary>
        public float PowerMultiplier;
        /// <summary>Zarın bu atışta aldığı buff'ın çarpanı (×2 / ×3; yoksa 1) × Kutsama (13, 4b). Yüzün imza değerini de
        /// ölçekler (09; önceden bölge çarpanı, Design Session #3).</summary>
        public float BuffMultiplier;
        /// <summary>Buff çarpanı; atanmamışsa 1.</summary>
        public float Buff => BuffMultiplier > 0f ? BuffMultiplier : 1f;
        public EnemyManager Enemies;
        /// <summary>Kale (Shield gibi destek yüzleri için, 07).</summary>
        public Castle Castle;
        public DieBody Die;
        /// <summary>Görsel tepkiler (13: efekt şablonu). Boş olabilir (test).</summary>
        public FxSystem Fx;
        /// <summary>Süreli / gecikmeli etkiler (13; 4b: taret, bulut, fitil, girdap). Boş olabilir.</summary>
        public EffectRunner Effects;
        /// <summary>Zar eli (4b: Taret / Vortex zarı masada tutar, İkiz zarın yüzlerine bakar). Boş olabilir.</summary>
        public DieThrower Thrower;
        /// <summary>Kutsama (4b). Boş olabilir.</summary>
        public Blessings Blessings;
        /// <summary>Koşunun altını (14: Altın Yüz). Boş olabilir.</summary>
        public RunWallet Wallet;

        /// <summary>Tarifi oynatır (tarif yoksa sadece etki halkası).</summary>
        public readonly void Play(FxCue cue, Vector3 position, float radius, Color color)
        {
            if (Fx != null) Fx.Play(cue, position, radius, color);
        }

        /// <summary>İki nokta arasında sönen zikzak çizgi. jitter 0: düz çizgi (4b: ok).</summary>
        public readonly void Bolt(Vector3 from, Vector3 to, Color color, float jitter = 1f)
        {
            if (Fx != null) Fx.Bolt(from, to, color, jitter);
        }
    }

    /// <summary>
    /// Bir zar yüzü (Design Session #2: her yüz kendi alt sınıfı). Asset paylaşıldığı için
    /// içine çalışma anı durumu yazılmaz (süreli etkiler EffectRunner'da, 13). Sayılar GDD Bölüm 4'ten.
    /// 13: görünüş tariften (cue, FxCue); yüz kodu sadece ctx.Play(cue, ...) der.
    /// </summary>
    public abstract class FaceConfig : ScriptableObject
    {
        [Header("Kimlik")]
        public string id;
        public string displayName;
        [Tooltip("50 (Design Session #50, K5): draft kartında sayıların üstünde, yüzün ne işe yaradığı (tek kısa cümle, İngilizce; " +
                 "Türkçesi Loc tablosunda). Boşsa yalnız sayılar.")]
        public string blurb;
        public Color color = Color.white;
        [Tooltip("Zarın yüzünde kullanılan materyal (renk + ikon).")]
        public Material faceMaterial;
        public Texture2D icon;
        [Tooltip("13: yüz tetiklenince oynayan görünüş tarifi (parçacık, halka, ses, sarsıntı). Boş: sadece halka.")]
        public FxCue cue;
        [Tooltip("75 (2.0): yüzün gökten gelişi (SkyStrikes). None: yerden / zarın kendisinden. Gökten gelen yüzün hasarı iniş anında.")]
        public SkyStyle sky = SkyStyle.None;

        [Header("Güç")]
        [Tooltip("GDD Bölüm 4 taban güç.")]
        public float basePower;
        [Tooltip("Seviye çarpanları: Sv1..Sv5. 64 (Design Session #64, K1): seviye Market'te kristalle alınır, koşu içinde değişmez; " +
                 "Sv1 ×0.75 · Sv2 ×1.0 · Sv3 ×1.3 · Sv4 ×1.65 · Sv5 ×2.0.")]
        public float[] levelMultipliers = { 0.75f, 1f, 1.3f, 1.65f, 2f };

        [Header("Draft (07)")]
        [Tooltip("Draft'ta kart olarak gelme ağırlığı. 0: hiç gelmez (Blank).")]
        [Min(0f)] public float draftWeight = 1f;

        /// <summary>64 (K1): yüzün Market seviyesini veren kaynak (MetaSystem kurar). Yoksa Sv1.</summary>
        public static System.Func<FaceConfig, int> MarketLevelSource;

        /// <summary>64: yüzün Market seviyesi (1..MaxLevel). Zara konan her yüz bu seviyede çalışır (DieFaces.Slot).</summary>
        public int MarketLevel => Mathf.Clamp(MarketLevelSource != null ? MarketLevelSource(this) : 1, 1, MaxLevel);

        /// <summary>En yüksek seviye (seviye çarpanı sayısı; 64: Sv5).</summary>
        public int MaxLevel => levelMultipliers != null && levelMultipliers.Length > 0 ? levelMultipliers.Length : 1;

        public float LevelMultiplier(int level)
        {
            if (levelMultipliers == null || levelMultipliers.Length == 0) return 1f;
            return levelMultipliers[Mathf.Clamp(level - 1, 0, levelMultipliers.Length - 1)];
        }

        /// <summary>Seviyedeki güç: taban × seviye (bölge hariç).</summary>
        public float PowerAt(int level) => basePower * LevelMultiplier(level);

        /// <summary>Yüzün etkisini uygular.</summary>
        public abstract void Resolve(in FaceContext ctx);

        /// <summary>İkiz'in mini zarı bu yüzü tetikleyebilir mi (4b). Zarı masada tutan yüzler (Taret, Vortex) ve İkiz'in
        /// kendisi hayır: mini zar görsel, masada tutulacak zar yok.</summary>
        public virtual bool CanTwin => true;

        /// <summary>Etkisi için sahada düşman gerekir mi (Echo'nun ikinci tetiklemesi düşman yoksa atlanır). Shield, Kutsama: hayır.</summary>
        public virtual bool NeedsEnemies => true;

        /// <summary>Draft kartı için kısa açıklama (İngilizce, oyundaki kavramlar gibi). Sayılar asset'ten gelir.</summary>
        public virtual string Describe(int level) => displayName;

        /// <summary>Kart metni için sayı: 30, 2.5.</summary>
        protected static string Num(float v) => v.ToString("0.#", DiceSiege.Core.Loc.Culture);   // 33: Türkçede ondalık virgül

        /// <summary>33: açıklama şablonu (İngilizce şablon, dilin tablosundan; <see cref="DiceSiege.Core.Loc.F"/>).</summary>
        protected static string Text(string en, params object[] args) => DiceSiege.Core.Loc.F(en, args);

        /// <summary>
        /// Menzildeki en yakın canlı düşman (gövde kenarına göre; 4b: Taret). Yoksa null.
        /// </summary>
        protected internal static Enemy Nearest(EnemyManager enemies, Vector3 from, float range, bool includeFlying)
        {
            if (enemies == null) return null;
            Enemy best = null;
            float bestGap = float.MaxValue;
            var list = enemies.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (!e.IsAlive) continue;
                if (!includeFlying && e.Config.isFlying) continue;
                Vector3 d = e.Position - from;
                d.y = 0f;
                float gap = d.magnitude - e.Config.radius;
                if (gap > range || gap >= bestGap) continue;
                best = e;
                bestGap = gap;
            }
            return best;
        }

        /// <summary>
        /// Merkezden yarıçap içindeki canlı düşmanları gezer. Gövdesi değen de sayılır (yarıçap + düşman yarıçapı).
        /// Sondan başa gezer: ölen düşman listeden çıkınca yerine zaten bakılmış olan gelir. 4b: süreli etkiler de kullanır.
        /// </summary>
        protected internal static void ForEachInRadius(EnemyManager enemies, Vector3 center, float radius, bool includeFlying,
                                              Action<Enemy, float> act)
        {
            var list = enemies.Active;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (i >= list.Count) continue;
                var e = list[i];
                if (!e.IsAlive) continue;
                if (!includeFlying && e.Config.isFlying) continue;
                Vector3 d = e.Position - center;
                d.y = 0f;
                float r = radius + e.Config.radius;
                if (d.sqrMagnitude > r * r) continue;
                act(e, d.magnitude);
            }
        }
    }
}
