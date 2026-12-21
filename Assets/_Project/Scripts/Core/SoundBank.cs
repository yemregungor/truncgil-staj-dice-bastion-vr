using System;
using UnityEngine;

namespace DiceSiege.Core
{
    /// <summary>Bir sesin tanımı (31): klipler (çeşitler) ve nasıl çalınacağı.</summary>
    [Serializable]
    public class SoundDef
    {
        public SfxId id = SfxId.None;
        [Tooltip("Çeşitler: her çalışta biri rastgele (art arda aynısı değil).")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.8f;
        [Tooltip("Rastgele perde aralığı (çağıranın perdesiyle çarpılır).")]
        public Vector2 pitch = new Vector2(0.96f, 1.04f);
        [Tooltip("Aynı anda en çok kaç tane (0: sınırsız).")]
        [Min(0)] public int maxVoices = 3;
        [Tooltip("Sınır doluyken: true en eskisini keser, false yenisini yutar.")]
        public bool stealOldest;
        [Tooltip("Aynı sesin tekrarı arasında en az (sn, gerçek zaman).")]
        [Min(0f)] public float cooldown = 0.03f;
        [Tooltip("Unity önceliği: 0 en önemli, 256 en önemsiz. Havuz doluyken önemsiz olan kesilir.")]
        [Range(0, 256)] public int priority = 128;
        public SoundGroup group = SoundGroup.Sfx;
        [Tooltip("Not (kaynak, işlem): Tools/AudioPipeline/build_sfx.py yazar.")]
        [TextArea(1, 3)] public string note;
    }

    /// <summary>
    /// Oyunun bütün sesleri (31). <c>Tools/AudioPipeline/build_sfx.py</c> klipleri üretir, Unity'de bu banka doldurulur;
    /// düzeyler / perdeler / sınırlar burada ayarlanır (miks). Ses çalar: <see cref="Sfx"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Sound Bank", fileName = "SoundBank")]
    public class SoundBank : ScriptableObject
    {
        public SoundDef[] sounds = Array.Empty<SoundDef>();

        public SoundDef Find(SfxId id)
        {
            if (sounds == null) return null;
            foreach (var s in sounds) if (s != null && s.id == id) return s;
            return null;
        }
    }
}
