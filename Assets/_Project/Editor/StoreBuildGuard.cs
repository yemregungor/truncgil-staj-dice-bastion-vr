using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 1.3.1 (19.11.2026): mağaza build'i canlı reklam kimlikleri olmadan alınamaz. 1.3.0 (6) <c>DS_ADS_LIVE</c> tanımı
    /// olmadan derlenip yayınlandı → oyuncular Google'ın test reklamlarını gördü (geliştiricinin arkadaşının telefonunda
    /// "Test Ad"). Android'de App Bundle (AAB) + Development kapalı = mağaza build'i sayılır; bu durumda tanım yoksa build
    /// başlamadan durur. Test APK'ları (AAB değil) ve development build'leri etkilenmez.
    /// </summary>
    public class StoreBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;
            bool dev = (report.summary.options & BuildOptions.Development) != 0;
            if (dev || !EditorUserBuildSettings.buildAppBundle) return;
            string defines = PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Android) ?? "";
            bool live = false;
            foreach (var d in defines.Split(';'))
                if (d.Trim() == "DS_ADS_LIVE") { live = true; break; }
            if (!live)
                throw new BuildFailedException("[STORE GUARD] Store build (AAB, non-development) without DS_ADS_LIVE: players would see TEST ads. Add DS_ADS_LIVE to Android scripting defines, then build again.");
            UnityEngine.Debug.Log("[STORE GUARD] AAB build with DS_ADS_LIVE (live ad units) OK");
        }
    }
}
