using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 31 (K9): <c>Assets/_Project/Audio/</c> altındaki seslerin içe aktarma ayarları, ilk içe aktarmada (Unity önerileri):
    /// efektler (<c>Sfx/</c>) mono, Decompress On Load, ADPCM (çok çalan kısa sesler: Vorbis'ten çok daha az CPU);
    /// jingle'lar (<c>Jingles/</c>) stereo, Compressed In Memory, Vorbis; müzik (<c>Music/</c>) stereo, Streaming, Vorbis,
    /// arka planda yükleme; 38: gezegen ortam sesleri (<c>Ambient/</c>) stereo, Compressed In Memory, Vorbis, arka planda yükleme
    /// (32 sn'lik döngü: ADPCM'le açılınca ~5.6 MB olurdu). Yalnız ilk kez içe aktarılırken uygulanır; sonra Inspector'dan değiştirilebilir.
    /// </summary>
    public class AudioImportRules : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/_Project/Audio/")) return;
            var imp = (AudioImporter)assetImporter;
            if (!imp.importSettingsMissing) return;
            var s = imp.defaultSampleSettings;
            if (assetPath.Contains("/Music/"))
            {
                imp.forceToMono = false;
                imp.loadInBackground = true;
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
            }
            else if (assetPath.Contains("/Ambient/"))   // 38
            {
                imp.forceToMono = false;
                imp.loadInBackground = true;
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.5f;
            }
            else if (assetPath.Contains("/Jingles/"))
            {
                imp.forceToMono = false;
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
            }
            else
            {
                imp.forceToMono = true;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
            }
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            imp.defaultSampleSettings = s;
        }
    }
}
