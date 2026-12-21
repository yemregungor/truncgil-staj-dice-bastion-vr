using System.Collections.Generic;
using DiceSiege.Data;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 16 (Adım 4): rig'li + animasyonlu bir FBX'i vertex animasyon dokusuna (VAT) pişirir.
    /// Her klip sabit kare hızında örneklenir (AnimationMode), SkinnedMeshRenderer.BakeMesh ile model kök uzayındaki
    /// konum / normaller RGBAHalf dokulara yazılır (sütun = vertex, satır = kare). Çıktı: statik mesh (uv2.x = vertex
    /// sütunu), iki doku, PaletteVAT materyali ve VatAnimation varlığı. Var olan varlıkların GUID'i korunur.
    /// Menü: DiceSiege → Bake VAT → ...
    /// </summary>
    public static class VatBaker
    {
        public const int Fps = 30;
        private const string PalettePath = "Assets/_Project/Materials/Palette/T_Palette.png";

        // 38: 16'nın yer tutucu menüsü (Bake VAT → Enemy_Placeholder) kaldırıldı; yer tutucu FBX ve VAT'ı çöp kutusunda.

        /// <summary>19: Infantry (Claude'un Blender modeli, Tools/ArtPipeline/char_infantry.py).</summary>
        [MenuItem("DiceSiege/Bake VAT/Infantry")]
        public static void BakeInfantry()
        {
            var vat = Bake("Assets/_Project/Models/Enemies/Infantry/Infantry.fbx", "Assets/_Project/Models/Enemies/VAT", "Infantry",
                new[] { ("Walk", true), ("Attack", true), ("Hit", false), ("Death", false) });
            if (vat != null) Debug.Log("[VatBaker] " + Describe(vat));
        }

        /// <summary>19: Raider (Claude'un Blender modeli, Tools/ArtPipeline/char_raider.py).</summary>
        [MenuItem("DiceSiege/Bake VAT/Raider")]
        public static void BakeRaider()
        {
            var vat = Bake("Assets/_Project/Models/Enemies/Raider/Raider.fbx", "Assets/_Project/Models/Enemies/VAT", "Raider",
                new[] { ("Walk", true), ("Attack", true), ("Hit", false), ("Death", false) });
            if (vat != null) Debug.Log("[VatBaker] " + Describe(vat));
        }

        /// <summary>19: Shield Tank (Claude'un Blender modeli, Tools/ArtPipeline/char_shieldtank.py).</summary>
        [MenuItem("DiceSiege/Bake VAT/ShieldTank")]
        public static void BakeShieldTank()
        {
            var vat = Bake("Assets/_Project/Models/Enemies/ShieldTank/ShieldTank.fbx", "Assets/_Project/Models/Enemies/VAT", "ShieldTank",
                new[] { ("Walk", true), ("Attack", true), ("Hit", false), ("Death", false) });
            if (vat != null) Debug.Log("[VatBaker] " + Describe(vat));
        }

        /// <summary>19: Flying Courier (Claude'un Blender modeli, Tools/ArtPipeline/char_courier.py; Attack 60 kare, iki atış).</summary>
        [MenuItem("DiceSiege/Bake VAT/FlyingCourier")]
        public static void BakeFlyingCourier()
        {
            var vat = Bake("Assets/_Project/Models/Enemies/FlyingCourier/FlyingCourier.fbx", "Assets/_Project/Models/Enemies/VAT", "FlyingCourier",
                new[] { ("Walk", true), ("Attack", true), ("Hit", false), ("Death", false) });
            if (vat != null) Debug.Log("[VatBaker] " + Describe(vat));
        }

        /// <summary>25: Frost Moon'un yerli düşmanı Shardback ve parçası Shard (Claude'un Blender modelleri,
        /// Tools/ArtPipeline/char_shardback.py; Shard aynı betikle küçük ölçekte).</summary>
        [MenuItem("DiceSiege/Bake VAT/Shardback + Shard")]
        public static void BakeShardback()
        {
            foreach (var n in new[] { "Shardback", "Shard" })
            {
                var vat = Bake("Assets/_Project/Models/Enemies/" + n + "/" + n + ".fbx", "Assets/_Project/Models/Enemies/VAT", n,
                    new[] { ("Walk", true), ("Attack", true), ("Hit", false), ("Death", false) });
                if (vat != null) Debug.Log("[VatBaker] " + Describe(vat));
            }
        }

        /// <summary>25: Frost Infantry (Infantry'nin buz varyantı, Tools/ArtPipeline/char_frostinfantry.py).</summary>
        [MenuItem("DiceSiege/Bake VAT/FrostInfantry")]
        public static void BakeFrostInfantry()
        {
            var vat = Bake("Assets/_Project/Models/Enemies/FrostInfantry/FrostInfantry.fbx", "Assets/_Project/Models/Enemies/VAT", "FrostInfantry",
                new[] { ("Walk", true), ("Attack", true), ("Hit", false), ("Death", false) });
            if (vat != null) Debug.Log("[VatBaker] " + Describe(vat));
        }

        /// <summary>25: Volcanic World'ün düşmanları: Magma Hound (dört ayaklı, Tools/ArtPipeline/char_magmahound.py) ve
        /// Molten Raider (Raider'ın lav varyantı, char_moltenraider.py).</summary>
        [MenuItem("DiceSiege/Bake VAT/MagmaHound + MoltenRaider")]
        public static void BakeVolcanic()
        {
            foreach (var n in new[] { "MagmaHound", "MoltenRaider" })
            {
                var vat = Bake("Assets/_Project/Models/Enemies/" + n + "/" + n + ".fbx", "Assets/_Project/Models/Enemies/VAT", n,
                    new[] { ("Walk", true), ("Attack", true), ("Hit", false), ("Death", false) });
                if (vat != null) Debug.Log("[VatBaker] " + Describe(vat));
            }
        }

        /// <summary>25: Crystal Rock'un düşmanları: Prism Warden (süzülen kristal, Tools/ArtPipeline/char_prismwarden.py) ve
        /// Crystal Infantry (Infantry'nin kristal varyantı, char_crystalinfantry.py).</summary>
        [MenuItem("DiceSiege/Bake VAT/PrismWarden + CrystalInfantry")]
        public static void BakeCrystal()
        {
            foreach (var n in new[] { "PrismWarden", "CrystalInfantry" })
            {
                var vat = Bake("Assets/_Project/Models/Enemies/" + n + "/" + n + ".fbx", "Assets/_Project/Models/Enemies/VAT", n,
                    new[] { ("Walk", true), ("Attack", true), ("Hit", false), ("Death", false) });
                if (vat != null) Debug.Log("[VatBaker] " + Describe(vat));
            }
        }

        /// <summary>25: Storm Giant'ın düşmanları: Gale Walker (Infantry'nin iskeleti + sırtta dönen rotor,
        /// Tools/ArtPipeline/char_galewalker.py) ve Storm Courier (Flying Courier'in fırtına varyantı, char_stormcourier.py).</summary>
        [MenuItem("DiceSiege/Bake VAT/GaleWalker + StormCourier")]
        public static void BakeStorm()
        {
            foreach (var n in new[] { "GaleWalker", "StormCourier" })
            {
                var vat = Bake("Assets/_Project/Models/Enemies/" + n + "/" + n + ".fbx", "Assets/_Project/Models/Enemies/VAT", n,
                    new[] { ("Walk", true), ("Attack", true), ("Hit", false), ("Death", false) });
                if (vat != null) Debug.Log("[VatBaker] " + Describe(vat));
            }
        }

        [MenuItem("DiceSiege/Bake VAT/ScrapCrawler")]
        public static void BakeScrapCrawler()
        {
            var vat = Bake("Assets/_Project/Models/Enemies/ScrapCrawler/ScrapCrawler.fbx", "Assets/_Project/Models/Enemies/VAT", "ScrapCrawler",
                new[] { ("Walk", true), ("Attack", true), ("Hit", false), ("Death", false) });
            if (vat != null) Debug.Log("[VatBaker] " + Describe(vat));
        }

        public static string Describe(VatAnimation vat)
        {
            var s = vat.name + ": " + vat.mesh.vertexCount + " vertex, " + (vat.mesh.triangles.Length / 3) + " tris, doku "
                    + vat.positions.width + "x" + vat.positions.height + " |";
            foreach (var c in vat.clips) s += " " + c.name + "[" + c.startRow + "+" + c.frames + (c.loop ? " loop" : "") + "]";
            return s;
        }

        public static VatAnimation Bake(string fbxPath, string outDir, string name, (string clip, bool loop)[] wanted)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) { Debug.LogError("[VatBaker] model yok: " + fbxPath); return null; }
            var available = new List<AnimationClip>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                if (o is AnimationClip ac && !ac.name.StartsWith("__preview__")) available.Add(ac);

            var clips = new List<(AnimationClip clip, bool loop, string name)>();
            foreach (var w in wanted)
            {
                AnimationClip found = null;
                foreach (var ac in available)
                    if (ac.name == w.clip || ac.name.EndsWith("|" + w.clip)) { found = ac; break; }
                if (found == null) { Debug.LogError("[VatBaker] klip yok: " + w.clip + " (" + fbxPath + ")"); return null; }
                clips.Add((found, w.loop, w.clip));
            }

            if (!AssetDatabase.IsValidFolder(outDir))
            {
                var parent = System.IO.Path.GetDirectoryName(outDir).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(outDir));
            }

            var go = (GameObject)Object.Instantiate(model);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null) { Object.DestroyImmediate(go); Debug.LogError("[VatBaker] SkinnedMeshRenderer yok"); return null; }
            var src = smr.sharedMesh;
            int vc = src.vertexCount;
            if (vc > 2048) { Object.DestroyImmediate(go); Debug.LogError("[VatBaker] vertex sayısı 2048'i geçiyor: " + vc); return null; }

            var infos = new List<VatAnimation.Clip>();
            int total = 0;
            foreach (var c in clips)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(c.clip.length * Fps));
                if (!c.loop) n += 1;   // son kare dahil
                infos.Add(new VatAnimation.Clip { name = c.name, startRow = total, frames = n, fps = Fps, loop = c.loop });
                total += n;
            }

            var pos = new Color[vc * total];
            var nrm = new Color[vc * total];
            var baked = new Mesh();
            Vector3[] firstPos = null, firstNrm = null;
            var bounds = new Bounds();
            bool boundsInit = false;
            try
            {
                AnimationMode.StartAnimationMode();
                for (int ci = 0; ci < clips.Count; ci++)
                {
                    var c = clips[ci];
                    var info = infos[ci];
                    for (int k = 0; k < info.frames; k++)
                    {
                        float t = Mathf.Min(k / (float)Fps, c.clip.length);
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(go, c.clip, t);
                        AnimationMode.EndSampling();
                        smr.BakeMesh(baked, false);
                        var m = smr.transform.localToWorldMatrix;
                        var vs = baked.vertices;
                        var ns = baked.normals;
                        int row = (info.startRow + k) * vc;
                        for (int v = 0; v < vc; v++)
                        {
                            var p = m.MultiplyPoint3x4(vs[v]);
                            var n = m.MultiplyVector(ns[v]).normalized;
                            pos[row + v] = new Color(p.x, p.y, p.z, 1f);
                            nrm[row + v] = new Color(n.x, n.y, n.z, 0f);
                            if (!boundsInit) { bounds = new Bounds(p, Vector3.zero); boundsInit = true; }
                            else bounds.Encapsulate(p);
                        }
                        if (firstPos == null)
                        {
                            firstPos = new Vector3[vc];
                            firstNrm = new Vector3[vc];
                            for (int v = 0; v < vc; v++)
                            {
                                firstPos[v] = new Vector3(pos[row + v].r, pos[row + v].g, pos[row + v].b);
                                firstNrm[v] = new Vector3(nrm[row + v].r, nrm[row + v].g, nrm[row + v].b);
                            }
                        }
                    }
                }
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(baked);
            }

            // static mesh: frame 0, source UVs / triangles, uv2.x = texel column
            var mesh = new Mesh { name = "VAT_" + name + "_Mesh" };
            mesh.vertices = firstPos;
            mesh.normals = firstNrm;
            mesh.uv = src.uv;
            var idx = new Vector2[vc];
            for (int v = 0; v < vc; v++) idx[v] = new Vector2((v + 0.5f) / vc, 0f);
            mesh.uv2 = idx;
            mesh.triangles = src.triangles;
            bounds.Expand(0.3f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(false);

            string basePath = outDir + "/VAT_" + name;
            var meshAsset = SaveMesh(mesh, basePath + "_Mesh.asset");
            var posTex = SaveTexture(basePath + "_Pos.asset", vc, total, pos);
            var nrmTex = SaveTexture(basePath + "_Nrm.asset", vc, total, nrm);

            string matPath = "Assets/_Project/Materials/Palette/M_Enemy_VAT_" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("DiceSiege/PaletteVAT")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = Shader.Find("DiceSiege/PaletteVAT");
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath));
            mat.SetTexture("_VatPos", posTex);
            mat.SetTexture("_VatNrm", nrmTex);
            mat.SetFloat("_DetailStrength", 0f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);

            string vatPath = basePath + ".asset";
            var vat = AssetDatabase.LoadAssetAtPath<VatAnimation>(vatPath);
            if (vat == null) { vat = ScriptableObject.CreateInstance<VatAnimation>(); AssetDatabase.CreateAsset(vat, vatPath); }
            vat.mesh = meshAsset;
            vat.material = mat;
            vat.positions = posTex;
            vat.normals = nrmTex;
            vat.clips = infos.ToArray();
            EditorUtility.SetDirty(vat);
            AssetDatabase.SaveAssets();
            return vat;
        }

        private static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            // 17: CopySerialized left the GPU copy of the old mesh in place (stale UVs / vertex count until a reload),
            // so the data is written through the Mesh API, which re-uploads it.
            existing.Clear();
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetUVs(0, mesh.uv);
            existing.SetUVs(1, mesh.uv2);
            existing.SetTriangles(mesh.triangles, 0);
            existing.bounds = mesh.bounds;
            existing.name = System.IO.Path.GetFileNameWithoutExtension(path);
            existing.UploadMeshData(false);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        private static Texture2D SaveTexture(string path, int w, int h, Color[] data)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            bool create = tex == null;
            if (!create) SetReadable(tex, true);   // 38: yeniden pişirmede piksel yazılabilsin
            if (create) tex = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);
            else tex.Reinitialize(w, h, TextureFormat.RGBAHalf, false);
            tex.name = System.IO.Path.GetFileNameWithoutExtension(path);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 0;
            tex.SetPixels(data);
            tex.Apply(false, false);
            if (create) AssetDatabase.CreateAsset(tex, path);
            SetReadable(tex, false);   // 38: oyunda yalnız GPU'da dursun (okunabilir doku build'de belleği iki katına çıkarıyordu)
            EditorUtility.SetDirty(tex);
            return tex;
        }

        /// <summary>
        /// 38: dokunun okunabilirliği (serileşmiş m_IsReadable). Kapalıyken build'de CPU kopyası tutulmaz; oyun VAT
        /// dokularını yalnız shader'da okuyor. Menü: DiceSiege → Bake VAT → Make VAT Textures Non-Readable (var olanlar için).
        /// </summary>
        private static void SetReadable(Texture2D tex, bool on)
        {
            var so = new SerializedObject(tex);
            var p = so.FindProperty("m_IsReadable");
            if (p == null || p.boolValue == on) return;
            p.boolValue = on;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>38: VAT klasöründeki bütün dokuları okunamaz yapar (pişirmeden; 34'ün bellek notu).</summary>
        [MenuItem("DiceSiege/Bake VAT/Make VAT Textures Non-Readable")]
        public static void MakeNonReadable()
        {
            int changed = 0, total = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/Models/Enemies/VAT" }))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
                if (tex == null) continue;
                total++;
                if (!tex.isReadable) continue;
                SetReadable(tex, false);
                EditorUtility.SetDirty(tex);
                changed++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[VatBaker] non-readable: " + changed + " / " + total);
        }
    }
}
