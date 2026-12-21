using System;
using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>
    /// 16 (Adım 4): pişirilmiş vertex animasyonu (VAT). Editor/VatBaker üretir.
    /// Doku: bir sütun = bir vertex, bir satır = bir kare (model kök uzayında konum / normal, RGBAHalf).
    /// Klipler satır aralıklarıdır; oynatma DiceSiege/PaletteVAT shader'ında, örnek başına (MaterialPropertyBlock).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/VAT Animation", fileName = "VAT_")]
    public class VatAnimation : ScriptableObject
    {
        [Serializable]
        public struct Clip
        {
            public string name;
            public int startRow;
            public int frames;
            public float fps;
            public bool loop;

            /// <summary>Saniye cinsinden süre (loop'suz kliplerde son kareye varış).</summary>
            public float Length => fps <= 0f ? 0f : (loop ? frames : Mathf.Max(1, frames - 1)) / fps;
        }

        public Mesh mesh;
        public Material material;
        public Texture2D positions;
        public Texture2D normals;
        public Clip[] clips = Array.Empty<Clip>();

        public int IndexOf(string clipName)
        {
            if (clips == null || string.IsNullOrEmpty(clipName)) return -1;
            for (int i = 0; i < clips.Length; i++)
                if (string.Equals(clips[i].name, clipName, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
    }
}
