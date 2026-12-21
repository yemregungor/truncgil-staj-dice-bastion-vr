using System.Collections.Generic;
using DiceSiege.Data;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 25 (Adım 5): Frost Moon'un kendi çevresi. Menü: DiceSiege → Build Frost Moon Environment (tekrar çalıştırılabilir;
    /// var olan varlıkların üstüne yazar, GUID'ler korunur).
    /// Geliştirici: "Frost moon için yeni bir tema gerekiyor aynı duruyor diğeriyle". Karakol kiti (18) gezegenler arasında
    /// aynı dil; Frost Moon'u ayıran: zemin (T_PlanetFloor_FrostMoon: rüzgârla sıkışmış kar + koyu kaya, buz DEĞİL: buz
    /// yamaları gezegenin kuralı, zeminde tek parlak / kenarlı şekil onlar), duvar dışı kar arazisi (Ground: Steel 11 +
    /// regolith detayı), çevrede kar yığınları / buz kuleleri / karlı kayalar (Surface_FrostMoon, Blender), karakol
    /// parçalarının üstünde kar (yukarı bakan yüzler, ışıyan şeritler hariç; koddan, kaynak mesh'lerden), hafif kar yağışı
    /// (parçacık), düzenlerdeki buz blokları (IceBlock, Blender). Işık ve ortam Env_FrostMoon'da (Adım 2).
    /// Sayılar ve renkler ilk değerler; okunurluk Play'de ölçülür (zemin ≤ 0.10, düşmanlar ≥ 2.2).
    /// </summary>
    public static class FrostMoonEnvBuilder
    {
        private const string HomePrefab = "Assets/_Project/Prefabs/Environment/Environment_HomeMoon.prefab";
        private const string FrostPrefab = "Assets/_Project/Prefabs/Environment/Environment_FrostMoon.prefab";
        private const string MatDir = "Assets/_Project/Materials/Planets/FrostMoon";
        private const string ModelDir = "Assets/_Project/Models/Environment/Planets/FrostMoon";
        private const string FloorTex = MatDir + "/T_PlanetFloor_FrostMoon.png";
        private const string SurfaceFbx = ModelDir + "/Surface_FrostMoon.fbx";
        private const string IceBlockFbx = "Assets/_Project/Models/Environment/Props/IceBlock/IceBlock.fbx";
        private const string LayoutDir = "Assets/_Project/Prefabs/Environment/Layouts";
        private const string PaletteMat = "Assets/_Project/Materials/Palette/M_Palette.mat";
        private const string SnowParticleMat = "Assets/_Project/Materials/VFX/M_Fx_Dot_Add.mat";

        /// <summary>Kar: Steel 12 (açık buz mavisi; ilk deneme Steel 14 ekranın kenarlarını fazla açtı). Paletin satır / basamağından UV.</summary>
        private static readonly Vector2 SnowUV = Swatch(4, 12);
        /// <summary>Duvar dışı kar arazisi: Steel 8 (ilk deneme 11: HUD'un altındaki üst bant fazla açıktı).</summary>
        private static readonly Vector2 GroundUV = Swatch(4, 8);
        /// <summary>Işıyan satırlar (AmberGlow 7, VioletGlow 9, SignalGlow 14): üstlerine kar konmaz, ışıklar görünsün.</summary>
        private static readonly HashSet<int> GlowRows = new HashSet<int> { 7, 9, 14 };
        private const int PaletteRows = 16, PaletteSteps = 16;

        /// <summary>Karın yüzeyden yüksekliği (m) ve yukarı bakma eşiği (normal.y).</summary>
        private const float SnowLift = 0.018f, UpThreshold = 0.86f, MinArea = 0.0006f;

        /// <summary>Kar konacak karakol parçaları (Environment prefab'ındaki adları; 25 Volcanic World'ün külü de bunlara).</summary>
        internal static readonly string[] SnowOn =
        {
            "Walls", "Barrier", "EngineReactor", "WarpGate", "CommTower", "DishAntenna",
            "CargoCrate_Olive", "CargoCrate_Teal", "CargoCrate_Copper", "Env_HomeMoon01/Env_Frame"
        };

        internal static Vector2 Swatch(int row, int step) =>
            new Vector2((step + 0.5f) / PaletteSteps, 1f - (row + 0.5f) / PaletteRows);

        [MenuItem("DiceSiege/Build Frost Moon Environment")]
        public static void Build()
        {
            EnsureFolder("Assets/_Project/Materials/Planets", "FrostMoon");
            EnsureFolder("Assets/_Project/Models/Environment/Planets", "FrostMoon");
            var log = new System.Text.StringBuilder("[FROST ENV] ");

            // içe aktarma ayarları (Home Moon'unkiler)
            CopyTextureImporter("Assets/_Project/Materials/Planets/HomeMoon/T_PlanetFloor_HomeMoon.png", FloorTex);
            CopyModelImporter("Assets/_Project/Models/Environment/Planets/HomeMoon/Surface_HomeMoon.fbx", SurfaceFbx);
            CopyModelImporter("Assets/_Project/Models/Environment/Planets/HomeMoon/Surface_HomeMoon.fbx", IceBlockFbx);

            // malzemeler
            var floorMat = CopyMaterial("Assets/_Project/Materials/Planets/HomeMoon/M_PlanetFloor_HomeMoon.mat", MatDir + "/M_PlanetFloor_FrostMoon.mat");
            floorMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FloorTex));
            floorMat.SetFloat("_GlowIntensity", 0f);   // dokunun alfası 0 ama güvence: zemin kendinden ışımasın
            EditorUtility.SetDirty(floorMat);
            var groundMat = CopyMaterial("Assets/_Project/Materials/Planets/HomeMoon/M_Ground_HomeMoon.mat", MatDir + "/M_Ground_FrostMoon.mat");
            groundMat.SetVector("_SwatchUV", new Vector4(GroundUV.x, GroundUV.y, 1f, 0f));
            EditorUtility.SetDirty(groundMat);
            var palette = AssetDatabase.LoadAssetAtPath<Material>(PaletteMat);
            // kar ve çevre için palet malzemesi: karakolun panel detayı (perçin, levha çizgileri) kar üstünde metal gibi
            // görünüyordu → regolith detayı, hafif
            var snowMat = CopyMaterial(PaletteMat, MatDir + "/M_Palette_Snow.mat");
            snowMat.SetTexture("_DetailMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Materials/Planets/HomeMoon/T_Detail_Regolith.png"));
            snowMat.SetFloat("_DetailScale", 6f);
            snowMat.SetFloat("_DetailStrength", 0.45f);
            EditorUtility.SetDirty(snowMat);

            // prefab: Home Moon'unkinin kopyası, sonra değişiklikler
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FrostPrefab) == null) AssetDatabase.CopyAsset(HomePrefab, FrostPrefab);
            var root = PrefabUtility.LoadPrefabContents(FrostPrefab);
            try
            {
                root.name = "Environment_FrostMoon";
                SetMat(root, "PlanetFloor", floorMat);
                SetMat(root, "Env_HomeMoon01/Env_Ground", groundMat);

                var surf = root.transform.Find("Surface_HomeMoon") ?? root.transform.Find("Surface_FrostMoon");
                var surfMesh = FirstMesh(SurfaceFbx);
                if (surf != null && surfMesh != null)
                {
                    surf.name = "Surface_FrostMoon";
                    surf.GetComponent<MeshFilter>().sharedMesh = surfMesh;
                    surf.GetComponent<MeshRenderer>().sharedMaterial = snowMat;
                    log.Append("surface ").Append(surfMesh.triangles.Length / 3).Append(" tris; ");
                }

                int snowTris = 0;
                var built = new Dictionary<Mesh, Mesh>();
                foreach (var path in SnowOn)
                {
                    var t = root.transform.Find(path);
                    if (t == null) { log.Append("missing ").Append(path).Append("; "); continue; }
                    var mf = t.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var old = t.Find("Snow");
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                    if (!built.TryGetValue(mf.sharedMesh, out var snow))
                    {
                        snow = BuildSnow(mf.sharedMesh, t.InverseTransformDirection(Vector3.up), t.localToWorldMatrix);
                        snow = SaveMesh(snow, ModelDir + "/Snow_" + mf.sharedMesh.name + ".asset");
                        built[mf.sharedMesh] = snow;
                        snowTris += snow.triangles.Length / 3;
                    }
                    var go = new GameObject("Snow", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(t, false);
                    go.GetComponent<MeshFilter>().sharedMesh = snow;
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = snowMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                }
                log.Append("snow ").Append(built.Count).Append(" meshes, ").Append(snowTris).Append(" tris; ");

                var oldFall = root.transform.Find("Snowfall");
                if (oldFall != null) Object.DestroyImmediate(oldFall.gameObject);
                Snowfall(root.transform);

                PrefabUtility.SaveAsPrefabAsset(root, FrostPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            // çevre profili
            var env = AssetDatabase.LoadAssetAtPath<ArenaEnvironment>("Assets/_Project/Data/Environments/Env_FrostMoon.asset");
            if (env != null)
            {
                env.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FrostPrefab);
                EditorUtility.SetDirty(env);
            }

            // düzenlerdeki buz blokları: küp mesh yerine IceBlock (collider'lar aynı)
            var ice = FirstMesh(IceBlockFbx);
            int blocks = 0;
            foreach (var name in new[] { "Layout_Frost_IceWalls", "Layout_Frost_Glide", "Layout_Frost_Whiteout" })
            {
                string p = LayoutDir + "/" + name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(p) == null || ice == null) continue;
                var lr = PrefabUtility.LoadPrefabContents(p);
                try
                {
                    foreach (var bc in lr.GetComponentsInChildren<BoxCollider>(true))
                    {
                        var mf = bc.GetComponent<MeshFilter>();
                        var mr = bc.GetComponent<MeshRenderer>();
                        if (mf == null || mr == null) continue;
                        mf.sharedMesh = ice;
                        mr.sharedMaterial = palette;
                        blocks++;
                    }
                    PrefabUtility.SaveAsPrefabAsset(lr, p);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(lr);
                }
            }
            log.Append("ice blocks ").Append(blocks);
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        private static Mesh BuildSnow(Mesh src, Vector3 up, Matrix4x4 toRoot) => BuildCover(src, up, toRoot, SnowUV);

        /// <summary>
        /// Kaynak mesh'in yukarı bakan yüzlerinin (ışıyan satırlar, çok küçükler ve oyun alanının zemini hariç) coverUV
        /// renginde, biraz yukarıda bir kopyası (parçanın kendi uzayında; up = parçanın uzayında yukarı yön; toRoot: çevre
        /// uzayına). Frost Moon'da kar, Volcanic World'de kül (25).
        /// </summary>
        internal static Mesh BuildCover(Mesh src, Vector3 up, Matrix4x4 toRoot, Vector2 coverUV)
        {
            up.Normalize();
            var v = src.vertices;
            var uv = src.uv;
            var tris = src.triangles;
            var ov = new List<Vector3>();
            var ot = new List<int>();
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                float area = n.magnitude * 0.5f;
                if (area < MinArea) continue;
                if (Vector3.Dot(n.normalized, up) < UpThreshold) continue;
                // oyun alanının zemini (Env_Frame'in döşeme altı levhası, kenar bantları) karla örtülmez
                Vector3 w = toRoot.MultiplyPoint3x4((a + b + c) / 3f);
                if (w.y < 0.06f && Mathf.Abs(w.x) <= 5.02f && w.z >= -1.35f && w.z <= 22.35f) continue;
                if (uv != null && uv.Length == v.Length)
                {
                    Vector2 u = (uv[tris[i]] + uv[tris[i + 1]] + uv[tris[i + 2]]) / 3f;
                    int row = Mathf.Clamp(Mathf.FloorToInt((1f - u.y) * PaletteRows), 0, PaletteRows - 1);
                    if (GlowRows.Contains(row)) continue;
                }
                Vector3 d = up * SnowLift;
                int k = ov.Count;
                ov.Add(a + d); ov.Add(b + d); ov.Add(c + d);
                ot.Add(k); ot.Add(k + 1); ot.Add(k + 2);
            }
            var m = new Mesh { name = "Snow_" + src.name };
            if (ov.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(ov);
            m.SetTriangles(ot, 0);
            var uvs = new Vector2[ov.Count];
            for (int i = 0; i < uvs.Length; i++) uvs[i] = coverUV;
            m.uv = uvs;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Hafif kar yağışı: arenanın üstünden yavaşça düşen, rüzgârla kayan küçük noktalar.</summary>
        private static void Snowfall(Transform parent)
        {
            var go = new GameObject("Snowfall");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 7f, 11f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 9f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new Color(0.85f, 0.93f, 1f, 0.55f);
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission;
            em.rateOverTime = 15f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(14f, 0.5f, 30f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);    // rüzgâr (zeminin kar alanlarıyla aynı yöne)
            vel.y = new ParticleSystem.MinMaxCurve(-1.0f, -0.7f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.5f, -0.25f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.35f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(SnowParticleMat);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ------------------------------------------------------------------ yardımcılar

        internal static Mesh FirstMesh(string path)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is Mesh m) return m;
            return null;
        }

        internal static void SetMat(GameObject root, string path, Material m)
        {
            var t = root.transform.Find(path);
            if (t != null && t.TryGetComponent<MeshRenderer>(out var r)) r.sharedMaterial = m;
        }

        internal static Material CopyMaterial(string from, string to)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(to) == null) AssetDatabase.CopyAsset(from, to);
            return AssetDatabase.LoadAssetAtPath<Material>(to);
        }

        internal static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetUVs(0, mesh.uv);
            existing.SetTriangles(mesh.triangles, 0);
            existing.RecalculateBounds();
            existing.name = System.IO.Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        internal static void CopyTextureImporter(string from, string to)
        {
            var src = AssetImporter.GetAtPath(from) as TextureImporter;
            var dst = AssetImporter.GetAtPath(to) as TextureImporter;
            if (src == null || dst == null) return;
            var s = new TextureImporterSettings();
            src.ReadTextureSettings(s);
            dst.SetTextureSettings(s);
            dst.SetPlatformTextureSettings(src.GetDefaultPlatformTextureSettings());
            var android = src.GetPlatformTextureSettings("Android");
            if (android.overridden) dst.SetPlatformTextureSettings(android);
            dst.SaveAndReimport();
        }

        internal static void CopyModelImporter(string from, string to)
        {
            var src = AssetImporter.GetAtPath(from) as ModelImporter;
            var dst = AssetImporter.GetAtPath(to) as ModelImporter;
            if (src == null || dst == null) return;
            dst.globalScale = src.globalScale;
            dst.useFileScale = src.useFileScale;
            dst.materialImportMode = src.materialImportMode;
            dst.importAnimation = src.importAnimation;
            dst.importNormals = src.importNormals;
            dst.bakeAxisConversion = src.bakeAxisConversion;
            dst.isReadable = src.isReadable;
            dst.importCameras = false;
            dst.importLights = false;
            dst.animationType = ModelImporterAnimationType.None;
            dst.SaveAndReimport();
        }

        internal static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
