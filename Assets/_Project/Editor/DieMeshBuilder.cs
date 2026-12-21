using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 20: kehribar çekirdek zarın mesh'i. Kaynak Blender modeli (Tools/ArtPipeline/prop_die.py → Models/Dice/Die_Standard.fbx)
    /// 7 alt mesh'le gelir ama FBX alt mesh sırası Blender'ın materyal sırasını korumuyor. Bu araç alt mesh'leri ortalama
    /// normallerine göre DieBody.FaceDirs sırasına dizer (0..5 = +X, −X, +Y, −Y, +Z, −Z; DieFaces bu sırayla yüz materyali
    /// ve ışıma veriyor), gövdeyi (çekirdek + kıskaçlar, normalleri birbirini götürür) 6. sıraya koyar ve
    /// Models/Die_Visual.asset'in içine yazar (GUID korunur, prefab referansı değişmez).
    /// Menü: DiceSiege → Dice → Build Die Mesh
    /// </summary>
    public static class DieMeshBuilder
    {
        private const string SourcePath = "Assets/_Project/Models/Dice/Die_Standard.fbx";
        private const string TargetPath = "Assets/_Project/Models/Die_Visual.asset";
        public const int FaceCount = 6;
        public const int BodySubmesh = 6;

        // = DieBody.FaceDirs
        private static readonly Vector3[] FaceDirs =
        {
            Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back,
        };

        [MenuItem("DiceSiege/Dice/Build Die Mesh")]
        public static void BuildMenu()
        {
            string report = Build();
            Debug.Log("[DieMeshBuilder] " + report);
        }

        public static string Build()
        {
            Mesh src = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(SourcePath))
                if (o is Mesh m) { src = m; break; }
            if (src == null) return "kaynak mesh yok: " + SourcePath;
            if (src.subMeshCount != FaceCount + 1) return "alt mesh sayısı " + src.subMeshCount + " (7 bekleniyordu)";

            var normals = src.normals;
            var order = new int[FaceCount + 1];
            for (int k = 0; k < order.Length; k++) order[k] = -1;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                Vector3 sum = Vector3.zero;
                var tris = src.GetTriangles(s);
                foreach (int t in tris) sum += normals[t];
                // yüz paneli: üst dörtgen + dört duvar (duvarlar birbirini götürür, toplam = üst yüzün normali);
                // gövde simetrik, toplam ~0
                Vector3 avg = tris.Length > 0 ? sum / tris.Length : Vector3.zero;
                int slot = BodySubmesh;
                if (avg.magnitude > 0.05f)
                {
                    float best = -2f;
                    for (int f = 0; f < FaceCount; f++)
                    {
                        float d = Vector3.Dot(avg.normalized, FaceDirs[f]);
                        if (d > best) { best = d; slot = f; }
                    }
                    if (best < 0.9f) return "alt mesh " + s + " hiçbir yüze uymuyor (" + avg + ")";
                }
                if (order[slot] >= 0) return "iki alt mesh aynı yuvaya düştü: " + slot;
                order[slot] = s;
            }

            // var olan varlığa doğrudan yazılır (CopySerialized düzenleyicide eski GPU tamponlarını bırakıyordu)
            var dst = AssetDatabase.LoadAssetAtPath<Mesh>(TargetPath);
            bool created = dst == null;
            var mesh = created ? new Mesh() : dst;
            mesh.Clear();
            mesh.name = "Die_Visual";
            mesh.SetVertices(src.vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, src.uv);
            mesh.subMeshCount = order.Length;
            for (int k = 0; k < order.Length; k++)
                mesh.SetTriangles(src.GetTriangles(order[k]), k, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            if (created) AssetDatabase.CreateAsset(mesh, TargetPath);
            else EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssets();
            return "Die_Visual: " + src.vertexCount + " köşe, kaynak alt mesh sırası " + string.Join(",", order) + " → 0..6";
        }
    }
}
