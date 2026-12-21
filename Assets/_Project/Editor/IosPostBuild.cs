#if UNITY_IOS
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 73 (iOS): Xcode projesine Apple'ın takip izni penceresinin açıklaması (<c>NSUserTrackingUsageDescription</c>) oyunun 7
    /// dilinde (<c>&lt;dil&gt;.lproj/InfoPlist.strings</c>) ve desteklenen diller (<c>CFBundleLocalizations</c>). Yalnız iOS
    /// build'inde derlenir ve çalışır; Android'e etkisi yok. Metin izni ödülle teşvik etmez (Apple kuralı).
    /// </summary>
    public class IosPostBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 200;

        // dil kodu (lproj), açıklama
        private static readonly string[,] Texts =
        {
            { "en", "Allow tracking so we can show you more relevant ads. The game is free and supported by ads." },
            { "tr", "İzin verirsen sana daha ilgili reklamlar gösterebiliriz. Oyun ücretsizdir ve reklamlarla desteklenir." },
            { "id", "Izinkan pelacakan agar kami dapat menampilkan iklan yang lebih relevan untuk Anda. Game ini gratis dan didukung oleh iklan." },
            { "ru", "Разрешите отслеживание, чтобы мы могли показывать вам более подходящую рекламу. Игра бесплатна и существует за счёт рекламы." },
            { "pt-BR", "Permita o rastreamento para que possamos mostrar anúncios mais relevantes para você. O jogo é gratuito e mantido por anúncios." },
            { "es", "Permite el seguimiento para que podamos mostrarte anuncios más relevantes. El juego es gratuito y se financia con anuncios." },
            { "de", "Erlaube das Tracking, damit wir dir relevantere Werbung zeigen können. Das Spiel ist kostenlos und wird durch Werbung finanziert." },
        };

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS) return;
            string root = report.summary.outputPath;

            // 1) Info.plist: varsayılan (İngilizce) açıklama + desteklenen diller
            string plistPath = Path.Combine(root, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSUserTrackingUsageDescription", Texts[0, 1]);
            var langs = plist.root.CreateArray("CFBundleLocalizations");
            for (int i = 0; i < Texts.GetLength(0); i++) langs.AddString(Texts[i, 0]);
            plist.WriteToFile(plistPath);

            // 2) <dil>.lproj/InfoPlist.strings: klasör referansı olarak eklenir (uygulama paketine olduğu gibi kopyalanır)
            string projPath = PBXProject.GetPBXProjectPath(root);
            var proj = new PBXProject();
            proj.ReadFromFile(projPath);
            string target = proj.GetUnityMainTargetGuid();
            for (int i = 0; i < Texts.GetLength(0); i++)
            {
                string folder = Texts[i, 0] + ".lproj";
                string dir = Path.Combine(root, folder);
                Directory.CreateDirectory(dir);
                string text = Texts[i, 1].Replace("\\", "\\\\").Replace("\"", "\\\"");
                File.WriteAllText(Path.Combine(dir, "InfoPlist.strings"), "\"NSUserTrackingUsageDescription\" = \"" + text + "\";\n", new UTF8Encoding(false));
                if (string.IsNullOrEmpty(proj.FindFileGuidByProjectPath(folder)))
                {
                    string guid = proj.AddFolderReference(dir, folder);
                    proj.AddFileToBuild(target, guid);
                }
            }
            proj.WriteToFile(projPath);
            UnityEngine.Debug.Log("[iOS] post build: ATT usage description (" + Texts.GetLength(0) + " languages)");
        }
    }
}
#endif
