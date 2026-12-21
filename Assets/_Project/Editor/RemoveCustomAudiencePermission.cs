// 74 (1.3, LOG 72 Adım 12): facebook-core'un eklediği ACCESS_ADSERVICES_CUSTOM_AUDIENCE iznini mağaza build'inden çıkarır.
// Neden: Meta rıza metnimiz "reklamlarımızı ölçmek" diyor; bu izin Android'in yeniden hedefleme (Protected Audience) API'si için.
// MetaSdk.androidlib manifestindeki tools:node="remove" yetmedi (o kütüphane facebook-core ile aynı öncelikte; 1. AAB'de izin kaldı).
// unityLibrary'nin kendi manifesti bağımlılıklarından önceliklidir → kaldırma işareti buraya, Gradle projesi üretilince eklenir.
// Meta'nın PACustomAudienceClient'ı izin yokken hatayı yakalıyor (Exception / Error), çökme beklenmez.
using System.IO;
using System.Text;
using UnityEditor.Android;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    public class RemoveCustomAudiencePermission : IPostGenerateGradleAndroidProject
    {
        const string Perm = "android.permission.ACCESS_ADSERVICES_CUSTOM_AUDIENCE";
        const string ToolsNs = "xmlns:tools=\"http://schemas.android.com/tools\"";

        public int callbackOrder => 1000;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest))
            {
                Debug.LogWarning("[METASDK] build: unityLibrary manifest not found, " + Perm + " NOT removed: " + manifest);
                return;
            }

            string xml = File.ReadAllText(manifest);
            string line = "<uses-permission android:name=\"" + Perm + "\" tools:node=\"remove\" />";
            if (xml.Contains(line)) return;

            if (!xml.Contains(ToolsNs))
            {
                int m = xml.IndexOf("<manifest", System.StringComparison.Ordinal);
                if (m < 0) { Debug.LogWarning("[METASDK] build: <manifest> not found, permission NOT removed"); return; }
                xml = xml.Insert(m + "<manifest".Length, " " + ToolsNs);
            }

            int app = xml.IndexOf("<application", System.StringComparison.Ordinal);
            if (app < 0) { Debug.LogWarning("[METASDK] build: <application> not found, permission NOT removed"); return; }
            xml = xml.Insert(app, line + "\n  ");

            File.WriteAllText(manifest, xml, new UTF8Encoding(false));
            Debug.Log("[METASDK] build: " + Perm + " marked tools:node=remove in unityLibrary manifest");
        }
    }
}
