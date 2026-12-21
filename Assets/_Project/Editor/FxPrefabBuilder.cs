using System.IO;
using DiceSiege.Core;
using DiceSiege.Data;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 13 (paket 4a): efekt görsellerini kodla üretir: doku ayarları, materyaller (DiceSiege/FxParticle), parçacık
    /// prefab'ları (Shuriken) ve tarifler (FxCue). Geçici görseller: sayıları / renkleri burada değiştirip menüden
    /// yeniden üretmek yeterli (prefab ve tariflerin GUID'i korunur, sahne bağlantıları kopmaz).
    /// 4b: döngülü görseller (taret, zehir bulutu, fitil, girdap, Kutsama parıltısı), Kutsama patlaması, sahne nesneleri
    /// (bomba gövdesi, mini zar; Prop_*) ve yeni yüzlerin tarifleri. 14: Altın Yüz'ün altın patlaması.
    /// Menü: DiceSiege → Build FX.
    /// 34: Fusion Bomb, Plasma Blast'tan ayrıldı (ikisi de kırmızı panel + aynı kırmızı patlamaydı): kendi patlaması FX_FusionBlast
    /// (beyaz ilk parlama, yerde şok halkası, yükselen sütun, kor), bomba gövdesi sarı / siyah uyarı kuşaklı. Menü:
    /// DiceSiege → Build FX (Fusion Bomb) yalnız bunları kurar. 34 (cila): Acid Cloud / Vortex'in süre boyunca görünen alan
    /// halkası, Vortex'in zemindeki sarmal kolları, Twin'in mini zarı gerçek zar modeli; menü DiceSiege → Build FX (34 polish).
    /// 35: Glacier (buz sivrileri, kenarda kristaller), Eruption (fokurdama, lav fıskiyesi), Levitate (yükselen akış, havadakinin
    /// altında kesik halka, inişte toz) ve Gale'in (esinti, koridorda rüzgâr çizgileri) kendi görselleri; menü DiceSiege → Build FX
    /// (35 faces). Buz kristali ağı Mesh_IceSpike + DiceSiege/FxMesh (opak).
    /// 31: tariflerin sesleri (SfxId) varlıklarda 31'de ayarlandı; buradaki Cue(...) satırlarının ses değerleri eski.
    /// 38: Cue(...) var olan tarifin yalnız görselini günceller (parçacık, ölçek, yükseklik, halka, renk); ses, düzey, perde,
    /// sarsıntı ve gecikme varlıkta kalır (Build FX artık 31'in seslerini ezmez). Ses değerleri yalnız tarif ilk kez kurulurken yazılır.
    /// 22 (Design Session #22, K1 "A · Engine projeksiyonu"): dokular sert kenarlı (Tools/ArtPipeline/fx_sprites.py: basamaklı
    /// altıgen parlama, altıgen kıvılcım, sert yıldız, çift halka, uçurtma kıymık, petek hücresi); kıvılcımlar kıymık, patlamanın
    /// koyu dumanı kalktı, Shockwave tozu yüz renginde petek, Shield bariyer boyunca petek flaşı, düşman ölümü mor kıymık.
    /// </summary>
    public static partial class FxPrefabBuilder   // 75: FxPrefabBuilder.Sky75.cs
    {
        private const string TexDir = "Assets/_Project/VFX/Textures";
        private const string MatDir = "Assets/_Project/Materials/VFX";
        private const string PrefabDir = "Assets/_Project/Prefabs/VFX";
        private const string CueDir = "Assets/_Project/Data/Fx";
        private const string ShaderName = "DiceSiege/FxParticle";
        private const string LitShaderName = "Universal Render Pipeline/Lit";
        private const string FaceMatDir = "Assets/_Project/Materials";

        private static Material _soft, _dot, _ring, _shard, _glint, _smoke, _spiral;

        [MenuItem("DiceSiege/Build FX")]
        public static void BuildAll()
        {
            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);
            EnsureFolder(CueDir);
            SetupTextures();
            BuildMaterials();

            var explosion = SavePrefab("FX_Explosion", BuildExplosion);
            var fusionBlast = SavePrefab("FX_FusionBlast", BuildFusionBlast);   // 34
            var sparks = SavePrefab("FX_Sparks", BuildSparks);
            var frost = SavePrefab("FX_FrostBurst", BuildFrost);
            var wave = SavePrefab("FX_Shockwave", BuildShockwave);
            var shield = SavePrefab("FX_ShieldPulse", BuildShield);
            var poof = SavePrefab("FX_Poof", BuildPoof);

            Cue("Fx_Fireball", explosion, FxScale.Radius, 1f, 0.05f, true, 1f, SfxId.Boom, 0.9f, 0.9f, 1.1f, 0.12f);
            Cue("Fx_ChainLightning", sparks, FxScale.Fixed, 1.4f, 0.5f, true, 1f, SfxId.Zap, 0.8f, 0.9f, 1.1f, 0f);
            Cue("Fx_ChainLightning_Hit", sparks, FxScale.Fixed, 1f, 0f, false, 1f, SfxId.None, 0f, 1f, 1f, 0f);
            Cue("Fx_FrostNova", frost, FxScale.Radius, 1f, 0.05f, true, 1f, SfxId.Frost, 0.8f, 0.95f, 1.05f, 0f);
            Cue("Fx_Shockwave", wave, FxScale.Radius, 1f, 0.05f, true, 1f, SfxId.Whoosh, 0.9f, 0.9f, 1.1f, 0.08f);
            Cue("Fx_Shield", shield, FxScale.Fixed, 1f, 0.05f, false, 1f, SfxId.ShieldUp, 0.8f, 0.95f, 1.05f, 0f);
            Cue("Fx_ImpactHit", sparks, FxScale.Fixed, 0.7f, 0.3f, false, 1f, SfxId.None, 0f, 1f, 1f, 0f);
            Cue("Fx_ImpactKill", sparks, FxScale.Fixed, 1.1f, 0.4f, false, 1f, SfxId.None, 0f, 1f, 1f, 0f);
            Cue("Fx_EnemyDeath", poof, FxScale.Radius, 1.3f, 0.05f, false, 1f, SfxId.Poof, 0.5f, 0.9f, 1.15f, 0f, tint: false);
            Cue("Fx_BlankSpark", sparks, FxScale.Radius, 0.9f, 0.45f, true, 1f, SfxId.Boom, 0.4f, 1.4f, 1.6f, 0f);

            // 4b: yeni yüzler
            var turretAura = SavePrefab("FX_TurretAura", BuildTurretAura);
            var cloud = SavePrefab("FX_PoisonCloud", BuildPoisonCloud);
            var fuse = SavePrefab("FX_Fuse", BuildFuse);
            var vortex = SavePrefab("FX_Vortex", BuildVortex);
            var blessGlow = SavePrefab("FX_BlessGlow", BuildBlessGlow);
            var blessBurst = SavePrefab("FX_BlessBurst", BuildBlessBurst);
            BuildProps();

            Cue("Fx_Turret", sparks, FxScale.Fixed, 1f, 0.5f, true, 1f, SfxId.Pop, 0.8f, 0.68f, 0.75f, 0f);
            Cue("Fx_TurretAura", turretAura, FxScale.Fixed, 1f, 0.05f, false, 1f, SfxId.None, 0f, 1f, 1f, 0f);
            Cue("Fx_Turret_Hit", sparks, FxScale.Fixed, 0.6f, 0f, false, 1f, SfxId.Shot, 0.7f, 0.92f, 1.1f, 0f);
            Cue("Fx_PoisonCloud", null, FxScale.Radius, 1f, 0.05f, true, 1f, SfxId.Hiss, 0.8f, 0.9f, 1.1f, 0f);
            Cue("Fx_PoisonCloud_Loop", cloud, FxScale.Radius, 1f, 0.05f, false, 1f, SfxId.None, 0f, 1f, 1f, 0f);
            Cue("Fx_BombFuse", null, FxScale.Fixed, 1f, 0f, false, 1f, SfxId.Pop, 0.6f, 0.55f, 0.6f, 0f);
            Cue("Fx_BombFuse_Loop", fuse, FxScale.Fixed, 1f, 0f, false, 1f, SfxId.None, 0f, 1f, 1f, 0f, tint: false);
            Cue("Fx_Bomb_Tick", null, FxScale.Radius, 1f, 0.05f, true, 1f, SfxId.Tick, 0.7f, 1f, 1f, 0f);
            Cue("Fx_Bomb_Explode", fusionBlast, FxScale.Radius, 1f, 0.05f, true, 1f, SfxId.Boom, 1f, 0.8f, 0.9f, 0.18f);
            Cue("Fx_Vortex", null, FxScale.Radius, 1f, 0.05f, true, 1f, SfxId.Whoosh, 0.8f, 0.6f, 0.7f, 0f);
            Cue("Fx_Vortex_Loop", vortex, FxScale.Radius, 1f, 0.05f, false, 1f, SfxId.None, 0f, 1f, 1f, 0f);
            Cue("Fx_Blessing", blessBurst, FxScale.Fixed, 1.2f, 0.05f, true, 1f, SfxId.Bless, 0.9f, 0.98f, 1.02f, 0f);
            Cue("Fx_BlessGlow", blessGlow, FxScale.Fixed, 1f, 0f, false, 1f, SfxId.None, 0f, 1f, 1f, 0f);
            Cue("Fx_Twin", sparks, FxScale.Fixed, 1f, 0.3f, false, 1f, SfxId.Pop, 0.8f, 1f, 1.1f, 0f);

            // 14: Altın Yüz
            var goldBurst = SavePrefab("FX_GoldBurst", BuildGoldBurst);
            Cue("Fx_Gold", goldBurst, FxScale.Radius, 1f, 0.05f, true, 1f, SfxId.Coin, 1f, 0.8f, 0.9f, 0.05f);

            AssetDatabase.SaveAssets();
            Debug.Log("[FX] built: 14 prefabs, 2 props, 25 cues");
        }

        /// <summary>
        /// 34: yalnız Fusion Bomb'un görselleri: uyarı şeridi dokusu, FX_FusionBlast, Prop_Bomb ve Fx_Bomb_Explode tarifinin
        /// parçacığı (tarifin sesi / sarsıntısı olduğu gibi kalır). Var olan malzemelere dokunmaz.
        /// </summary>
        [MenuItem("DiceSiege/Build FX (Fusion Bomb)")]
        public static void BuildFusionBomb()
        {
            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);
            LoadMaterials();
            var blast = SavePrefab("FX_FusionBlast", BuildFusionBlast);
            BuildBombProp();
            var cue = AssetDatabase.LoadAssetAtPath<FxCue>(CueDir + "/Fx_Bomb_Explode.asset");
            if (cue != null)
            {
                cue.particles = blast;
                EditorUtility.SetDirty(cue);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[FX] Fusion Bomb: FX_FusionBlast + Prop_Bomb" + (cue != null ? " + Fx_Bomb_Explode" : " (Fx_Bomb_Explode yok)"));
        }

        /// <summary>
        /// 34 (cila): yalnız Acid Cloud ve Vortex'in döngülü görselleri (alan halkası, sarmal kollar) ve Twin'in mini zarı.
        /// Tariflere ve var olan malzemelere dokunmaz (prefab'ların GUID'i korunur).
        /// </summary>
        [MenuItem("DiceSiege/Build FX (34 polish)")]
        public static void BuildPolish34()
        {
            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);
            LoadMaterials();
            SavePrefab("FX_PoisonCloud", BuildPoisonCloud);
            SavePrefab("FX_Vortex", BuildVortex);
            BuildMiniDie();
            AssetDatabase.SaveAssets();
            Debug.Log("[FX] 34 polish: FX_PoisonCloud + FX_Vortex (alan halkası, sarmal kollar) + Prop_MiniDie");
        }

        // ------------------------------------------------------------------ 35: gezegen yüzlerinin kendi görselleri

        private const string MeshDir = "Assets/_Project/VFX/Meshes";
        private const string MeshShaderName = "DiceSiege/FxMesh";
        private static Material _dashRing, _crack, _dotAlpha, _ice;
        private static Mesh _spikeMesh;
        private static readonly Color IcePale = new Color(0.66f, 0.88f, 1f, 1f);
        private static readonly Color Lava = new Color(1f, 0.5f, 0.12f, 1f);

        /// <summary>
        /// 35 (Faz 1 açıkları, madde 1–4): Glacier, Eruption, Levitate ve Gale'in kendi görselleri (25'te başka yüzlerin
        /// efektlerini ödünç alıyorlardı). Var olan tariflerin (Fx_Glacier, Fx_Eruption, Fx_Levitate, Fx_Gale) yalnız parçacığı
        /// değişir: ses / sarsıntı / halka 31'deki gibi kalır. Yeni tarifler sessiz (sesler yayın öncesi cila turunda); bir kez
        /// kurulduktan sonra yeniden çalıştırmak yalnız parçacığı günceller. Yüzlerin yeni alanları burada bağlanır.
        /// </summary>
        [MenuItem("DiceSiege/Build FX (35 faces)")]
        public static void BuildFaces35()
        {
            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);
            EnsureFolder(CueDir);
            EnsureFolder(MeshDir);
            LoadMaterials();
            Materials35();
            var spikes = SavePrefab("FX_GlacierSpikes", BuildGlacierSpikes);
            var glacierLoop = SavePrefab("FX_GlacierLoop", BuildGlacierLoop);
            var bubble = SavePrefab("FX_LavaBubble", BuildLavaBubble);
            var fountain = SavePrefab("FX_LavaFountain", BuildLavaFountain);
            var lift = SavePrefab("FX_LevitateLift", BuildLevitateLift);
            var hover = SavePrefab("FX_LevitateHover", BuildLevitateHover);
            var dust = SavePrefab("FX_LandDust", BuildLandDust);
            var gust = SavePrefab("FX_GaleGust", BuildGaleGust);
            var lane = SavePrefab("FX_GaleLane", BuildGaleLane);

            SetParticles("Fx_Glacier", spikes);
            SetParticles("Fx_Eruption", fountain);
            SetParticles("Fx_Levitate", lift);
            SetParticles("Fx_Gale", gust);
            var glacierLoopCue = QuietCue("Fx_Glacier_Loop", glacierLoop, 0.02f, false);
            var warnCue = QuietCue("Fx_Eruption_Warn", bubble, 0.03f, true);
            var hoverCue = QuietCue("Fx_Levitate_Hover", hover, 0.06f, false);   // düşmanın taban diskinin (0.03) üstünde
            var landCue = QuietCue("Fx_Levitate_Land", dust, 0.03f, false);
            var laneCue = QuietCue("Fx_Gale_Loop", lane, 0.03f, false);

            var glacier = FaceAsset<Data.Faces.GlacierFace>("Glacier");
            if (glacier != null) { glacier.loopCue = glacierLoopCue; EditorUtility.SetDirty(glacier); }
            var eruption = FaceAsset<Data.Faces.EruptionFace>("Eruption");
            if (eruption != null) { eruption.cue = warnCue; EditorUtility.SetDirty(eruption); }   // kızarma: fokurdama (25'te boştu: yalnız halka)
            var levitate = FaceAsset<Data.Faces.LevitateFace>("Levitate");
            if (levitate != null) { levitate.hoverCue = hoverCue; levitate.landCue = landCue; EditorUtility.SetDirty(levitate); }
            var gale = FaceAsset<Data.Faces.GaleFace>("Gale");
            if (gale != null) { gale.loopCue = laneCue; EditorUtility.SetDirty(gale); }
            AssetDatabase.SaveAssets();
            Debug.Log("[FX] 35 faces: 9 prefabs, 5 new cues, Glacier / Eruption / Levitate / Gale");
        }

        private static void Materials35()
        {
            _dashRing = TexMat("M_Fx_DashRing_Add", "DashRing", true);
            _crack = TexMat("M_Fx_Crack_Add", "Crack", true);
            _dotAlpha = Mat("M_Fx_Dot_Alpha", "Dot", false);
            _ice = IceMaterial();
            _spikeMesh = SpikeMesh();
        }

        // doku ayarı + katkılı / saydam malzeme (SetupTextures'ın listesi 22'nin altı dokusu)
        private static Material TexMat(string name, string tex, bool additive)
        {
            string tp = TexDir + "/T_Fx_" + tex + ".png";
            var ti = AssetImporter.GetAtPath(tp) as TextureImporter;
            if (ti == null) { Debug.LogError("[FX] missing texture " + tp); return null; }
            if (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp || !ti.mipmapEnabled)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.sRGBTexture = true;
                ti.SaveAndReimport();
            }
            return Mat(name, tex, additive);
        }

        // buz kristali: opak, ışıksız, arka yüz kesik (DiceSiege/FxMesh); yüz tonları T_Fx_Facet'in bantlarından (nokta süzgeç,
        // mip yok: bantlar karışmasın)
        private static Material IceMaterial()
        {
            string tp = TexDir + "/T_Fx_Facet.png";
            var ti = AssetImporter.GetAtPath(tp) as TextureImporter;
            if (ti == null) { Debug.LogError("[FX] missing texture " + tp); return null; }
            if (ti.mipmapEnabled || ti.filterMode != FilterMode.Point || ti.wrapMode != TextureWrapMode.Clamp || ti.textureCompression != TextureImporterCompression.Uncompressed)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Point;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.sRGBTexture = true;
                ti.SaveAndReimport();
            }
            string p = MatDir + "/M_Fx_Ice.mat";
            var shader = Shader.Find(MeshShaderName);
            if (shader == null) { Debug.LogError("[FX] missing shader " + MeshShaderName); return null; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, p);
            }
            m.shader = shader;
            m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            m.SetColor("_Color", Color.white);
            m.enableInstancing = false;
            EditorUtility.SetDirty(m);
            return m;
        }

        // Mesh_IceSpike: altıgen buz kristali, taban yarıçapı 0.5, omuz 0.6'da (0.42), uç 1'de; taban merkezde (yerden büyür).
        // Yüzler düz: her yüz T_Fx_Facet'in bir bandını örnekler (ışık sol-üst-önden; parçacık y'de az döner, ışık tutarlı).
        private static Mesh SpikeMesh()
        {
            string p = MeshDir + "/Mesh_IceSpike.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            bool fresh = m == null;
            if (fresh) m = new Mesh();
            m.Clear();
            m.name = "Mesh_IceSpike";
            var v = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var nrm = new System.Collections.Generic.List<Vector3>();
            var tri = new System.Collections.Generic.List<int>();
            var light = new Vector3(-0.45f, 0.75f, -0.5f).normalized;
            System.Action<Vector3[]> face = pts =>
            {
                Vector3 c = Vector3.zero;
                foreach (var q in pts) c += q;
                c /= pts.Length;
                Vector3 outward = new Vector3(c.x, 0f, c.z).normalized + Vector3.up * 0.2f;
                Vector3 n = Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]).normalized;
                bool flip = Vector3.Dot(n, outward) < 0f;
                if (flip) n = -n;
                float b = Vector3.Dot(n, light);
                int band = b > 0.45f ? 0 : b > 0.1f ? 1 : b > -0.25f ? 2 : 3;
                var t = new Vector2((band + 0.5f) / 4f, 0.5f);
                int s = v.Count;
                foreach (var q in pts) { v.Add(q); uv.Add(t); nrm.Add(n); }
                for (int k = 1; k + 1 < pts.Length; k++)
                {
                    tri.Add(s);
                    if (flip) { tri.Add(s + k + 1); tri.Add(s + k); }
                    else { tri.Add(s + k); tri.Add(s + k + 1); }
                }
            };
            const int sides = 6;
            System.Func<float, float, float, Vector3> at = (r, y, a) => new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
            var tip = new Vector3(0f, 1f, 0f);
            for (int k = 0; k < sides; k++)
            {
                float a0 = (k + 0.5f) * Mathf.PI * 2f / sides, a1 = (k + 1.5f) * Mathf.PI * 2f / sides;
                Vector3 b0 = at(0.5f, 0f, a0), b1 = at(0.5f, 0f, a1), s0 = at(0.42f, 0.6f, a0), s1 = at(0.42f, 0.6f, a1);
                face(new[] { b0, b1, s1, s0 });
                face(new[] { s0, s1, tip });
            }
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetNormals(nrm);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(m, p);
            else EditorUtility.SetDirty(m);
            return m;
        }

        // buz kristali parçacığı: hızla fırlar (az taşar), durur, ömrün sonunda küçülerek söner
        private static ParticleSystem IceSys(Transform parent, string name, int burst, float lifeMin, float lifeMax,
                                             float wMin, float wMax, float hMin, float hMax)
        {
            var ps = Sys(parent, name, _ice, burst, lifeMin, lifeMax, 0f, 0f, 1f, 1f);
            var main = ps.main;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(wMin, wMax);
            main.startSizeY = new ParticleSystem.MinMaxCurve(hMin, hMax);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(wMin, wMax);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
            main.startColor = IcePale;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = _spikeMesh;
            r.alignment = ParticleSystemRenderSpace.World;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.separateAxes = true;
            var wide = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.07f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0.15f));
            var tall = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.07f, 1.12f), new Keyframe(0.14f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f));
            sol.x = new ParticleSystem.MinMaxCurve(1f, wide);
            sol.y = new ParticleSystem.MinMaxCurve(1f, tall);
            sol.z = new ParticleSystem.MinMaxCurve(1f, wide);
            return ps;
        }

        // Glacier dökümü (yarıçap 1 için): yerde genişleyen halka, zeminden fırlayan buz sivrileri (dış halkada 9, ortada 3;
        // ~1.4 sn durur, sonra küçülür), dibinde soğuk sis, parıltı; sivriler küçülürken kıymıklar saçılır (kırılma).
        // Cryo Nova dışa saçılır, Glacier yere çakılır.
        private static ParticleSystem BuildGlacierSpikes(GameObject root)
        {
            var ring = Sys(root.transform, "Ring", _ring, 1, 0.4f, 0.4f, 0f, 0f, 2.1f, 2.1f);
            Offset(ring, 0.03f);
            Flat(ring);
            SizeOverLife(ring, 0.35f, 1f);
            Fade(ring);
            var spikes = IceSys(root.transform, "Spikes_NoTint", 9, 1.35f, 1.6f, 0.14f, 0.22f, 0.26f, 0.46f);
            Shape(spikes, ParticleSystemShapeType.Circle, 0.78f, new Vector3(90f, 0f, 0f));
            var ss = spikes.shape;
            ss.radiusThickness = 0.55f;
            var core = IceSys(root.transform, "Core_NoTint", 3, 1.35f, 1.6f, 0.2f, 0.26f, 0.42f, 0.56f);
            Shape(core, ParticleSystemShapeType.Circle, 0.22f, new Vector3(90f, 0f, 0f));
            var mist = Sys(root.transform, "Mist_NoTint", _soft, 8, 0.8f, 1.2f, 0.3f, 0.7f, 0.5f, 0.8f);
            Offset(mist, 0.05f);
            Flat(mist);
            Shape(mist, ParticleSystemShapeType.Circle, 0.6f, new Vector3(90f, 0f, 0f));
            StartColor(mist, new Color(0.85f, 0.95f, 1f, 0.35f));
            RandomRotation(mist);
            SizeOverLife(mist, 0.8f, 1.5f);
            Fade(mist);
            var gl = Sys(root.transform, "Glints_NoTint", _glint, 6, 0.3f, 0.5f, 0f, 0f, 0.14f, 0.24f);
            Offset(gl, 0.35f);
            Shape(gl, ParticleSystemShapeType.Sphere, 0.6f, Vector3.zero);
            Fade(gl);
            var shatter = Sys(root.transform, "Shatter_NoTint", _shard, 22, 0.35f, 0.6f, 1.2f, 2.6f, 0.08f, 0.16f);
            StartDelay(shatter, 1.2f);
            Offset(shatter, 0.2f);
            Shape(shatter, ParticleSystemShapeType.Hemisphere, 0.6f, new Vector3(-90f, 0f, 0f));
            StartColor(shatter, IcePale);
            RandomRotation(shatter);
            Gravity(shatter, 1f);
            Fade(shatter);
            var puff = Sys(root.transform, "Puff_NoTint", _soft, 5, 0.5f, 0.7f, 0.2f, 0.5f, 0.35f, 0.55f);
            StartDelay(puff, 1.2f);
            Offset(puff, 0.1f);
            Shape(puff, ParticleSystemShapeType.Circle, 0.55f, new Vector3(90f, 0f, 0f));
            StartColor(puff, new Color(0.9f, 0.97f, 1f, 0.3f));
            Fade(puff);
            return ring;
        }

        // Glacier yaması süresince (yarıçap 1): yüz renginde hafif parıltı (kök), kenarda küçük kristaller (başta 14, sonra
        // saniyede 5; 2–3 sn yaşar, küçülerek söner), kenarda soğuk sis, içinde ara sıra beyaz parıltı.
        private static ParticleSystem BuildGlacierLoop(GameObject root)
        {
            var sheen = Sys(root.transform, "Sheen", _soft, 0, 1.6f, 2f, 0f, 0f, 1.6f, 1.9f);
            Loop(sheen, 1.2f);
            Offset(sheen, 0.02f);
            Flat(sheen);
            StartColor(sheen, new Color(1f, 1f, 1f, 0.14f));
            RandomRotation(sheen);
            FadeInOut(sheen);
            var start = IceSys(root.transform, "EdgeStart_NoTint", 14, 2f, 3.2f, 0.1f, 0.16f, 0.16f, 0.3f);
            Shape(start, ParticleSystemShapeType.Circle, 0.95f, new Vector3(90f, 0f, 0f));
            var s1 = start.shape;
            s1.radiusThickness = 0.08f;
            var edge = IceSys(root.transform, "Edge_NoTint", 0, 2.2f, 3f, 0.1f, 0.16f, 0.16f, 0.3f);
            Loop(edge, 5f);
            Shape(edge, ParticleSystemShapeType.Circle, 0.95f, new Vector3(90f, 0f, 0f));
            var s2 = edge.shape;
            s2.radiusThickness = 0.08f;
            var mist = Sys(root.transform, "Mist_NoTint", _soft, 0, 1.6f, 2.2f, 0.05f, 0.15f, 0.3f, 0.5f);
            Loop(mist, 5f);
            Offset(mist, 0.04f);
            Flat(mist);
            Shape(mist, ParticleSystemShapeType.Circle, 0.95f, new Vector3(90f, 0f, 0f));
            var s3 = mist.shape;
            s3.radiusThickness = 0.1f;
            StartColor(mist, new Color(0.85f, 0.95f, 1f, 0.28f));
            RandomRotation(mist);
            SizeOverLife(mist, 0.8f, 1.4f);
            FadeInOut(mist);
            var gl = Sys(root.transform, "Glints_NoTint", _glint, 0, 0.5f, 0.7f, 0f, 0f, 0.12f, 0.2f);
            Loop(gl, 1.6f);
            Offset(gl, 0.12f);
            Shape(gl, ParticleSystemShapeType.Circle, 0.85f, new Vector3(90f, 0f, 0f));
            SizeOverLife(gl, 1f, 0.4f);
            FadeInOut(gl);
            return sheen;
        }

        // Eruption'ın kızarması (0.8 sn, yarıçap 1): yüz renginde büyüyen parlama (kök), yerde parlayan çatlaklar, fokurdayan
        // lav kabarcıkları, koyu duman telleri. Hepsi püskürmeye doğru güçlenir.
        private static ParticleSystem BuildLavaBubble(GameObject root)
        {
            var glow = Sys(root.transform, "Glow", _soft, 1, 0.85f, 0.85f, 0f, 0f, 1.5f, 1.5f);
            Offset(glow, 0.03f);
            Flat(glow);
            StartColor(glow, new Color(1f, 1f, 1f, 0.6f));
            SizeOverLife(glow, 0.6f, 1.1f);
            Ramp(glow);
            var crack = Sys(root.transform, "Crack_NoTint", _crack, 1, 0.85f, 0.85f, 0f, 0f, 1.7f, 1.7f);
            Offset(crack, 0.04f);
            Flat(crack);
            StartColor(crack, Lava);
            RandomRotation(crack);
            SizeOverLife(crack, 0.85f, 1f);
            Ramp(crack);
            var bub = Sys(root.transform, "Bubbles_NoTint", _dotAlpha, 0, 0.25f, 0.45f, 0.8f, 1.6f, 0.08f, 0.15f);   // saydam: turuncu bacada da görünsün
            Over(bub, 0.8f, 30f);
            Offset(bub, 0.04f);
            Shape(bub, ParticleSystemShapeType.Cone, 0.55f, new Vector3(-90f, 0f, 0f));
            var bs = bub.shape;
            bs.angle = 25f;
            Gravity(bub, 1.5f);
            StartColor(bub, new Color(1f, 0.86f, 0.36f, 1f));
            Fade(bub);
            var wisps = Sys(root.transform, "Wisps_NoTint", _smoke, 0, 0.8f, 1.2f, 0.3f, 0.6f, 0.16f, 0.26f);
            Over(wisps, 0.8f, 7f);
            Offset(wisps, 0.1f);
            Shape(wisps, ParticleSystemShapeType.Cone, 0.4f, new Vector3(-90f, 0f, 0f));
            var ws = wisps.shape;
            ws.angle = 15f;
            StartColor(wisps, new Color(0.2f, 0.16f, 0.15f, 0.55f));
            RandomRotation(wisps);
            SizeOverLife(wisps, 0.8f, 1.6f);
            Fade(wisps);
            return glow;
        }

        // Eruption'ın püskürmesi (yarıçap 1): yerde parlama (kök; bacanın renginde), parlayan çatlaklar, yukarı fışkıran lav
        // sütunu, yukarı saçılıp yerçekimiyle düşen damlalar (sarı → turuncu → koyu kırmızı), koyu duman petekleri, havada
        // süzülen korlar, düşen damlaların yerdeki izleri. Plasma Blast (ateş topu + kıvılcım) ve Fusion Bomb'dan (beyaz parlama + şok halkası + mantar)
        // biçimce ayrı: yukarı çıkıp aşağı düşen.
        private static ParticleSystem BuildLavaFountain(GameObject root)
        {
            var flash = Sys(root.transform, "Flash", _soft, 1, 0.3f, 0.3f, 0f, 0f, 1.8f, 1.8f);
            Offset(flash, 0.03f);
            Flat(flash);
            StartColor(flash, new Color(1f, 0.6f, 0.3f, 0.6f));   // bacanın sarı renginde beyaz parlamasın (Fusion Bomb'a benzemesin)
            SizeOverLife(flash, 0.7f, 1.2f);
            Fade(flash);
            var crack = Sys(root.transform, "Crack_NoTint", _crack, 1, 1.3f, 1.3f, 0f, 0f, 1.9f, 1.9f);
            Offset(crack, 0.04f);
            Flat(crack);
            RandomRotation(crack);
            StartColor(crack, Lava);
            Fade(crack);
            var gush = Sys(root.transform, "Gush_NoTint", _soft, 6, 0.45f, 0.6f, 3f, 5f, 0.5f, 0.8f);
            Offset(gush, 0.1f);
            Shape(gush, ParticleSystemShapeType.Cone, 0.12f, new Vector3(-90f, 0f, 0f));
            var gs = gush.shape;
            gs.angle = 6f;
            StartColor(gush, new Color(1f, 0.62f, 0.18f, 0.9f));
            SizeOverLife(gush, 1f, 0.5f);
            Fade(gush);
            // üstten bakan kamerada yükseklik az okunur: damlalar geniş koniyle çıkıp bacanın dışına düşer, yerde iz bırakır
            var drops = Sys(root.transform, "Drops_NoTint", _dotAlpha, 40, 1f, 1.4f, 3f, 5.5f, 0.12f, 0.22f);   // saydam: koyulaşan renk katkılıda kayboluyordu
            Offset(drops, 0.1f);
            Shape(drops, ParticleSystemShapeType.Cone, 0.25f, new Vector3(-90f, 0f, 0f));
            var ds = drops.shape;
            ds.angle = 38f;
            Gravity(drops, 1.4f);
            Stretch(drops, 0.03f, 1f);
            LavaCooling(drops);
            var splats = Sys(root.transform, "Splats_NoTint", _dotAlpha, 14, 0.7f, 0.9f, 0f, 0f, 0.14f, 0.22f);
            StartDelay(splats, 0.6f);
            Offset(splats, 0.03f);
            Flat(splats);
            Shape(splats, ParticleSystemShapeType.Circle, 1.6f, new Vector3(90f, 0f, 0f));
            var sps = splats.shape;
            sps.radiusThickness = 0.45f;
            StartColor(splats, new Color(0.85f, 0.25f, 0.05f, 1f));
            SizeOverLife(splats, 1f, 0.6f);
            Fade(splats);
            var smoke = Sys(root.transform, "Smoke_NoTint", _smoke, 9, 1.4f, 2f, 1f, 2f, 0.3f, 0.5f);
            Offset(smoke, 0.3f);
            Shape(smoke, ParticleSystemShapeType.Cone, 0.3f, new Vector3(-90f, 0f, 0f));
            var sms = smoke.shape;
            sms.angle = 18f;
            StartColor(smoke, new Color(0.17f, 0.13f, 0.13f, 0.8f));
            RandomRotation(smoke);
            RotationOverLife(smoke, 0.5f);
            SizeOverLife(smoke, 0.8f, 1.8f);
            Fade(smoke);
            var embers = Sys(root.transform, "Embers_NoTint", _dot, 18, 1.4f, 2.2f, 1f, 2.5f, 0.03f, 0.06f);
            Offset(embers, 0.2f);
            Shape(embers, ParticleSystemShapeType.Cone, 0.3f, new Vector3(-90f, 0f, 0f));
            var es = embers.shape;
            es.angle = 35f;
            Gravity(embers, -0.06f);
            StartColor(embers, new Color(1f, 0.6f, 0.15f, 1f));
            Noise(embers, 0.4f, 1f);
            Fade(embers);
            return flash;
        }

        // Levitate dökümü (yarıçap 1): yerde halka (kök), yukarı akan zerreler, üst üste yükselen üç yatay halka, parıltı
        private static ParticleSystem BuildLevitateLift(GameObject root)
        {
            var ring = Sys(root.transform, "Ring", _ring, 1, 0.45f, 0.45f, 0f, 0f, 2.1f, 2.1f);
            Offset(ring, 0.03f);
            Flat(ring);
            SizeOverLife(ring, 0.4f, 1f);
            Fade(ring);
            var stream = Sys(root.transform, "Stream", _dot, 30, 0.45f, 0.75f, 2.5f, 4.5f, 0.05f, 0.09f);
            Shape(stream, ParticleSystemShapeType.Cone, 0.85f, new Vector3(-90f, 0f, 0f));
            var ss = stream.shape;
            ss.angle = 0f;
            Stretch(stream, 0.06f, 1.5f);
            Fade(stream);
            var rise = Sys(root.transform, "Rise", _ring, 0, 0.6f, 0.6f, 0f, 0f, 1.5f, 1.5f);
            var rm = rise.main;
            rm.duration = 0.3f;
            var re = rise.emission;
            re.SetBursts(new[] { new ParticleSystem.Burst(0f, 1), new ParticleSystem.Burst(0.12f, 1), new ParticleSystem.Burst(0.24f, 1) });
            Offset(rise, 0.05f);
            Flat(rise);
            Velocity(rise, 0f, 1.4f, 0f);
            StartColor(rise, new Color(1f, 1f, 1f, 0.7f));
            SizeOverLife(rise, 1f, 0.55f);
            Fade(rise);
            var gl = Sys(root.transform, "Glints_NoTint", _glint, 5, 0.35f, 0.5f, 0f, 0f, 0.14f, 0.22f);
            Offset(gl, 0.7f);
            Shape(gl, ParticleSystemShapeType.Sphere, 0.6f, Vector3.zero);
            Fade(gl);
            return ring;
        }

        // Levitate: havadaki düşmanın ayağında (yarıçap = düşmanın yarıçapı; düşmanı izler): dönen kesik halka (yarım sn'de bir
        // yenisi; 6 kesik 60°'de tekrar ettiği için dönüş hızı yeni halkayı eskisiyle hizalar) + yükselen zerreler
        private static ParticleSystem BuildLevitateHover(GameObject root)
        {
            const float period = 0.5f;
            var dash = Sys(root.transform, "Dash", _dashRing, 0, 1f, 1f, 0f, 0f, 3.6f, 3.6f);
            LoopPulse(dash, period, 1);
            Flat(dash);
            StartColor(dash, Color.white);
            Spin(dash, Mathf.PI / 3f / period);
            FadeInOut(dash);
            var motes = Sys(root.transform, "Motes", _dot, 0, 0.5f, 0.8f, 0f, 0f, 0.22f, 0.34f);
            Loop(motes, 18f);
            Shape(motes, ParticleSystemShapeType.Circle, 1f, new Vector3(90f, 0f, 0f));
            var ms = motes.shape;
            ms.radiusThickness = 0.15f;
            Velocity(motes, 0f, 2.4f, 0f);
            SizeOverLife(motes, 1f, 0.4f);
            FadeInOut(motes);
            return dash;
        }

        // Levitate inişi (yarıçap = düşmanın çapı): küçük parlama (kök), dışa koşan açık toz halkası, savrulan toz petekleri
        private static ParticleSystem BuildLandDust(GameObject root)
        {
            var flash = Sys(root.transform, "Flash", _soft, 1, 0.2f, 0.2f, 0f, 0f, 1.4f, 1.4f);
            Offset(flash, 0.03f);
            Flat(flash);
            SizeOverLife(flash, 0.6f, 1.1f);
            Fade(flash);
            var ring = Sys(root.transform, "Ring_NoTint", _ring, 1, 0.4f, 0.4f, 0f, 0f, 2.8f, 2.8f);
            Offset(ring, 0.03f);
            Flat(ring);
            StartColor(ring, new Color(0.9f, 0.92f, 0.94f, 0.9f));
            SizeOverLife(ring, 0.25f, 1f);
            Fade(ring);
            var puffs = Sys(root.transform, "Puffs_NoTint", _smoke, 12, 0.45f, 0.75f, 1.2f, 2.2f, 0.35f, 0.55f);
            Offset(puffs, 0.08f);
            Shape(puffs, ParticleSystemShapeType.Circle, 0.4f, new Vector3(90f, 0f, 0f));
            StartColor(puffs, new Color(0.72f, 0.74f, 0.78f, 0.55f));
            RandomRotation(puffs);
            SizeOverLife(puffs, 0.8f, 1.5f);
            Fade(puffs);
            return flash;
        }

        // Gale dökümü (yarıçap 1): yüz renginde toz (kök, saydam: her zeminde), kapıya (+z) doğru savrulan rüzgâr çizgileri
        // (saydam, yüz renginde) + beyaz ince çizgiler
        private static ParticleSystem BuildGaleGust(GameObject root)
        {
            var puff = Sys(root.transform, "Puff", _smoke, 8, 0.5f, 0.8f, 0.8f, 1.5f, 0.35f, 0.5f);
            Offset(puff, 0.05f);
            Flat(puff);
            Shape(puff, ParticleSystemShapeType.Circle, 0.5f, new Vector3(90f, 0f, 0f));
            StartColor(puff, new Color(1f, 1f, 1f, 0.5f));
            Velocity(puff, 0f, 0f, 1.5f);
            RandomRotation(puff);
            SizeOverLife(puff, 0.8f, 1.6f);
            Fade(puff);
            var streaks = Sys(root.transform, "Streaks", _dotAlpha, 22, 0.3f, 0.5f, 0f, 0f, 0.05f, 0.08f);
            Offset(streaks, 0.1f);
            Box(streaks, new Vector3(1.4f, 0.05f, 0.8f), 0f);
            VelocityZ(streaks, 7f, 10f);
            Stretch(streaks, 0.06f, 4f);
            StartColor(streaks, new Color(1f, 1f, 1f, 0.9f));
            Fade(streaks);
            var hi = Sys(root.transform, "Highlights_NoTint", _dot, 10, 0.25f, 0.4f, 0f, 0f, 0.04f, 0.06f);
            Offset(hi, 0.12f);
            Box(hi, new Vector3(1.4f, 0.05f, 0.8f), 0f);
            VelocityZ(hi, 8f, 11f);
            Stretch(hi, 0.06f, 4f);
            StartColor(hi, new Color(1f, 1f, 1f, 0.45f));
            Fade(hi);
            return puff;
        }

        // Gale koridoru süresince (yarıçap = genişlik / 2; prefab 2 × 4 birim: en / boy 1 : 2, Gale'in 3 × 6 m'si): kapıya doğru
        // akan rüzgâr çizgileri (kök; saydam, yüz renginde: açık zeminde de görünür), beyaz ince çizgiler, sürüklenen toz
        private static ParticleSystem BuildGaleLane(GameObject root)
        {
            var st = Sys(root.transform, "Streaks", _dotAlpha, 0, 0.35f, 0.55f, 0f, 0f, 0.045f, 0.07f);
            Loop(st, 26f);
            Offset(st, 0.08f);
            Box(st, new Vector3(1.8f, 0.02f, 3f), -0.5f);
            VelocityZ(st, 2.6f, 3.6f);
            Stretch(st, 0.08f, 5f);
            StartColor(st, new Color(1f, 1f, 1f, 0.85f));
            FadeInOut(st);
            var hi = Sys(root.transform, "Highlights_NoTint", _dot, 0, 0.3f, 0.45f, 0f, 0f, 0.035f, 0.05f);
            Loop(hi, 10f);
            Offset(hi, 0.1f);
            Box(hi, new Vector3(1.8f, 0.02f, 3f), -0.5f);
            VelocityZ(hi, 3f, 4f);
            Stretch(hi, 0.08f, 5f);
            StartColor(hi, new Color(1f, 1f, 1f, 0.35f));
            FadeInOut(hi);
            var dust = Sys(root.transform, "Dust", _smoke, 0, 0.8f, 1.2f, 0f, 0f, 0.2f, 0.35f);
            Loop(dust, 4f);
            Offset(dust, 0.04f);
            Flat(dust);
            Box(dust, new Vector3(1.8f, 0.02f, 3f), -0.5f);
            VelocityZ(dust, 1f, 1.5f);
            StartColor(dust, new Color(1f, 1f, 1f, 0.35f));
            RandomRotation(dust);
            FadeInOut(dust);
            return st;
        }

        // var olan tarif: yalnız parçacık (ses / sarsıntı / halka olduğu gibi)
        private static void SetParticles(string cueName, ParticleSystem prefab)
        {
            var c = AssetDatabase.LoadAssetAtPath<FxCue>(CueDir + "/" + cueName + ".asset");
            if (c == null) { Debug.LogWarning("[FX] tarif yok: " + cueName); return; }
            c.particles = prefab;
            EditorUtility.SetDirty(c);
        }

        // yeni tarif (sessiz, sarsıntısız, yarıçapla ölçekli); varsa yalnız parçacığı güncellenir
        private static FxCue QuietCue(string name, ParticleSystem prefab, float height, bool ring)
        {
            string p = CueDir + "/" + name + ".asset";
            var c = AssetDatabase.LoadAssetAtPath<FxCue>(p);
            if (c == null)
            {
                c = ScriptableObject.CreateInstance<FxCue>();
                c.scaleMode = FxScale.Radius;
                c.scale = 1f;
                c.tint = true;
                c.height = height;
                c.ring = ring;
                c.ringScale = 1f;
                c.sound = SfxId.None;
                c.shake = 0f;
                c.delay = 0f;
                AssetDatabase.CreateAsset(c, p);
            }
            c.particles = prefab;
            EditorUtility.SetDirty(c);
            return c;
        }

        private static T FaceAsset<T>(string face) where T : ScriptableObject
        {
            var f = AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/Data/Faces/Face_" + face + ".asset");
            if (f == null) Debug.LogWarning("[FX] yüz yok: Face_" + face);
            return f;
        }

        private static void StartDelay(ParticleSystem ps, float seconds)
        {
            var main = ps.main;
            main.startDelay = seconds;
        }

        // tek seferlik, süre boyunca saniyede rate parçacık (döngüsüz)
        private static void Over(ParticleSystem ps, float duration, float rate)
        {
            var main = ps.main;
            main.loop = false;
            main.duration = duration;
            main.maxParticles = Mathf.Max(8, Mathf.CeilToInt(rate * MaxOf(main.startLifetime) * 1.5f) + 4);
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = rate;
            em.SetBursts(new ParticleSystem.Burst[0]);
        }

        // saydamlık ömür boyunca artar, sonda keser (kızarma: püskürmeye doğru güçlenir)
        private static void Ramp(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        // lav damlası soğur: sarı → turuncu → koyu kırmızı, sonda söner
        private static void LavaCooling(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.88f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.08f), 0.45f), new GradientColorKey(new Color(0.5f, 0.07f, 0.03f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        private static void Noise(ParticleSystem ps, float strength, float frequency)
        {
            var n = ps.noise;
            n.enabled = true;
            n.strength = strength;
            n.frequency = frequency;
            n.quality = ParticleSystemNoiseQuality.Low;
        }

        // kutu biçimli yayın alanı (yerel; z kaydırması: rüzgârın geldiği yana)
        private static void Box(ParticleSystem ps, Vector3 size, float zOffset)
        {
            var s = ps.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Box;
            s.scale = size;
            s.position = new Vector3(0f, 0f, zOffset);
            s.rotation = Vector3.zero;
        }

        // kapıya (+z) doğru hız aralığı (üç eksen aynı kipte olmalı)
        private static void VelocityZ(ParticleSystem ps, float min, float max)
        {
            var vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.Local;
            vol.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vol.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vol.z = new ParticleSystem.MinMaxCurve(min, max);
        }

        /// <summary>Parçacık malzemelerini değiştirmeden yükler (eksikse kurar).</summary>
        private static void LoadMaterials()
        {
            _soft = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Fx_Soft_Add.mat");
            _dot = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Fx_Dot_Add.mat");
            _ring = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Fx_Ring_Add.mat");
            _shard = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Fx_Shard_Add.mat");
            _glint = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Fx_Glint_Add.mat");
            _smoke = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Fx_Smoke_Alpha.mat");
            if (_soft == null || _dot == null || _ring == null || _shard == null || _glint == null || _smoke == null)
            {
                SetupTextures();
                BuildMaterials();
            }
            _spiral = SpiralMaterial();
        }

        // ------------------------------------------------------------------ dokular ve materyaller

        private static void SetupTextures()
        {
            foreach (var n in new[] { "Soft", "Dot", "Ring", "Shard", "Glint", "Smoke" })
            {
                string p = TexDir + "/T_Fx_" + n + ".png";
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) { Debug.LogError("[FX] missing texture " + p); continue; }
                bool dirty = ti.textureType != TextureImporterType.Default || !ti.alphaIsTransparency
                             || ti.wrapMode != TextureWrapMode.Clamp || !ti.mipmapEnabled || ti.sRGBTexture != true;
                if (!dirty) continue;
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.sRGBTexture = true;
                ti.SaveAndReimport();
            }
        }

        private static void BuildMaterials()
        {
            _soft = Mat("M_Fx_Soft_Add", "Soft", true);
            _dot = Mat("M_Fx_Dot_Add", "Dot", true);
            _ring = Mat("M_Fx_Ring_Add", "Ring", true);
            _shard = Mat("M_Fx_Shard_Add", "Shard", true);
            _glint = Mat("M_Fx_Glint_Add", "Glint", true);
            _smoke = Mat("M_Fx_Smoke_Alpha", "Smoke", false);
            _spiral = SpiralMaterial();
        }

        // 34: Vortex'in sarmal kolları (fx_sprites.py fx_spiral). Doku ayarı burada (SetupTextures'ın listesi 22'nin altı dokusu).
        private static Material SpiralMaterial()
        {
            string tp = TexDir + "/T_Fx_Spiral.png";
            var ti = AssetImporter.GetAtPath(tp) as TextureImporter;
            if (ti == null) { Debug.LogError("[FX] missing texture " + tp); return null; }
            if (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp || !ti.mipmapEnabled)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.sRGBTexture = true;
                ti.SaveAndReimport();
            }
            return Mat("M_Fx_Spiral_Add", "Spiral", true);
        }

        private static Material Mat(string name, string tex, bool additive)
        {
            string p = MatDir + "/" + name + ".mat";
            var shader = Shader.Find(ShaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, p);
            }
            m.shader = shader;
            m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_Fx_" + tex + ".png");
            m.SetColor("_Color", Color.white);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.renderQueue = additive ? 3100 : 3050;   // duman, kıvılcımın altında
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ prefab'lar (1 m yarıçap / 1 birim için)

        // Fireball: yerde renkli parlama (yatay) + havada ateş topu ve sıcak çekirdek + kıvılcım + yükselen duman.
        // Büyük billboard'lar zemine gömülüp kesilmesin diye havada (çocuk konumu yarıçapla ölçeklenir).
        private static ParticleSystem BuildExplosion(GameObject root)
        {
            var ground = Sys(root.transform, "GroundFlash", _soft, 1, 0.3f, 0.3f, 0f, 0f, 2.4f, 2.4f);
            Flat(ground);
            SizeOverLife(ground, 0.7f, 1.1f);
            Fade(ground);
            var ball = Sys(root.transform, "Fireball", _soft, 1, 0.22f, 0.22f, 0f, 0f, 1.3f, 1.3f);
            Offset(ball, 0.7f);
            SizeOverLife(ball, 0.6f, 1.2f);
            Fade(ball);
            var core = Sys(root.transform, "Core_NoTint", _dot, 1, 0.14f, 0.14f, 0f, 0f, 0.8f, 0.8f);
            Offset(core, 0.7f);
            StartColor(core, new Color(1f, 0.95f, 0.8f, 1f));
            SizeOverLife(core, 1f, 0.4f);
            Fade(core);
            // 22: kıvılcım yerine sert kıymık; koyu duman kalktı (A dili: düz, sert şekiller)
            var sp = Sys(root.transform, "Sparks", _shard, 22, 0.35f, 0.55f, 3f, 6f, 0.16f, 0.28f);
            Offset(sp, 0.3f);
            Shape(sp, ParticleSystemShapeType.Hemisphere, 0.2f, new Vector3(-90f, 0f, 0f));
            Stretch(sp, 0.06f, 1.6f);
            Gravity(sp, 1.2f);
            Fade(sp);
            return ground;
        }

        // 34: Fusion Bomb patlaması (Plasma Blast'ın FX_Explosion'ından ayrı): önce beyaz parlama, yerde dışa koşan şok halkası,
        // yukarı yükselen sütun (mantar), sıcak çekirdek, daha çok kıymık ve havada sönen turuncu korlar. Renk yüzden (sarı).
        private static ParticleSystem BuildFusionBlast(GameObject root)
        {
            var ground = Sys(root.transform, "GroundFlash", _soft, 1, 0.4f, 0.4f, 0f, 0f, 2.6f, 2.6f);
            Flat(ground);
            SizeOverLife(ground, 0.6f, 1.15f);
            Fade(ground);
            var shock = Sys(root.transform, "Shock", _ring, 1, 0.5f, 0.5f, 0f, 0f, 1f, 1f);
            Offset(shock, 0.04f);
            Flat(shock);
            SizeOverLife(shock, 0.3f, 2.5f);
            Fade(shock);
            var flash = Sys(root.transform, "Flash_NoTint", _soft, 1, 0.12f, 0.12f, 0f, 0f, 2.2f, 2.2f);
            Offset(flash, 0.7f);
            StartColor(flash, new Color(1f, 1f, 0.92f, 1f));
            SizeOverLife(flash, 0.8f, 1.2f);
            Fade(flash);
            var ball = Sys(root.transform, "Fireball", _soft, 1, 0.3f, 0.3f, 0f, 0f, 1.4f, 1.4f);
            Offset(ball, 0.6f);
            SizeOverLife(ball, 0.6f, 1.3f);
            Fade(ball);
            var column = Sys(root.transform, "Column", _soft, 7, 0.5f, 0.75f, 1.4f, 2.4f, 0.45f, 0.7f);
            Offset(column, 0.4f);
            Shape(column, ParticleSystemShapeType.Cone, 0.1f, new Vector3(-90f, 0f, 0f));
            var cs = column.shape;
            cs.angle = 8f;
            RandomRotation(column);
            SizeOverLife(column, 0.7f, 1.4f);
            Fade(column);
            var core = Sys(root.transform, "Core_NoTint", _dot, 1, 0.18f, 0.18f, 0f, 0f, 0.9f, 0.9f);
            Offset(core, 0.6f);
            StartColor(core, new Color(1f, 0.97f, 0.85f, 1f));
            SizeOverLife(core, 1f, 0.4f);
            Fade(core);
            var sp = Sys(root.transform, "Sparks", _shard, 28, 0.35f, 0.6f, 3.5f, 7f, 0.16f, 0.3f);
            Offset(sp, 0.3f);
            Shape(sp, ParticleSystemShapeType.Hemisphere, 0.2f, new Vector3(-90f, 0f, 0f));
            Stretch(sp, 0.06f, 1.6f);
            Gravity(sp, 1.2f);
            Fade(sp);
            var embers = Sys(root.transform, "Embers_NoTint", _dot, 14, 0.6f, 1f, 1.5f, 3.5f, 0.05f, 0.09f);
            Offset(embers, 0.5f);
            Shape(embers, ParticleSystemShapeType.Hemisphere, 0.3f, new Vector3(-90f, 0f, 0f));
            StartColor(embers, new Color(1f, 0.55f, 0.15f, 1f));
            Gravity(embers, 0.6f);
            Fade(embers);
            return ground;
        }

        // kıvılcım: vuruş, yıldırım, Blank Spark (küçük: tarifin yüksekliğiyle zeminden ayrı)
        private static ParticleSystem BuildSparks(GameObject root)
        {
            // 22: parlama biraz uzun ve büyük (0.1 sn / 0.6 m'de 5. karede sönmüştü) + beyaz sert yıldız (vuruş anı)
            var flash = Sys(root.transform, "Flash", _soft, 1, 0.15f, 0.15f, 0f, 0f, 0.8f, 0.8f);
            SizeOverLife(flash, 0.7f, 1.1f);
            Fade(flash);
            var star = Sys(root.transform, "Glint_NoTint", _glint, 1, 0.14f, 0.14f, 0f, 0f, 0.75f, 0.75f);
            RandomRotation(star);
            SizeOverLife(star, 1f, 0.5f);
            Fade(star);
            var sp = Sys(root.transform, "Sparks", _shard, 10, 0.18f, 0.32f, 2f, 4.5f, 0.14f, 0.24f);   // 22: kıymık, biraz büyük
            Shape(sp, ParticleSystemShapeType.Sphere, 0.1f, Vector3.zero);
            Stretch(sp, 0.05f, 1.4f);
            Gravity(sp, 0.8f);
            Fade(sp);
            return flash;
        }

        // Frost Nova: yerde yayılan soğuk sis (yatay) + dışa saçılan buz kırıkları + beyaz parıltı
        private static ParticleSystem BuildFrost(GameObject root)
        {
            var mist = Sys(root.transform, "Mist", _soft, 10, 0.6f, 0.9f, 0.6f, 1.2f, 0.8f, 1.3f);
            Flat(mist);
            Shape(mist, ParticleSystemShapeType.Circle, 0.4f, new Vector3(90f, 0f, 0f));
            StartColor(mist, new Color(1f, 1f, 1f, 0.4f));
            RandomRotation(mist);
            SizeOverLife(mist, 0.8f, 1.4f);
            Fade(mist);
            var shards = Sys(root.transform, "Shards", _shard, 18, 0.4f, 0.6f, 1.6f, 2.6f, 0.15f, 0.3f);
            Offset(shards, 0.25f);
            Shape(shards, ParticleSystemShapeType.Circle, 0.1f, new Vector3(90f, 0f, 0f));
            RandomRotation(shards);
            SizeOverLife(shards, 1f, 0.4f);
            Fade(shards);
            var gl = Sys(root.transform, "Glints_NoTint", _glint, 8, 0.5f, 0.8f, 0.1f, 0.4f, 0.16f, 0.28f);
            Offset(gl, 0.45f);
            Shape(gl, ParticleSystemShapeType.Sphere, 0.5f, Vector3.zero);
            Fade(gl);
            return mist;
        }

        // Shockwave: yerde genişleyen halka + yerde savrulan toz (ikisi de yatay)
        private static ParticleSystem BuildShockwave(GameObject root)
        {
            var w = Sys(root.transform, "Wave", _ring, 1, 0.35f, 0.35f, 0f, 0f, 1f, 1f);
            Flat(w);
            SizeOverLife(w, 0.25f, 2.1f);
            Fade(w);
            var dust = Sys(root.transform, "Dust", _smoke, 10, 0.4f, 0.7f, 0.8f, 1.6f, 0.3f, 0.55f);   // 22: yüz renginde petek
            Flat(dust);
            Shape(dust, ParticleSystemShapeType.Circle, 0.6f, new Vector3(90f, 0f, 0f));
            StartColor(dust, new Color(1f, 1f, 1f, 0.45f));
            RandomRotation(dust);
            SizeOverLife(dust, 0.8f, 1.4f);
            Fade(dust);
            return w;
        }

        // Shield: kale duvarı boyunca yükselen parıltı + parlama (duvarın ortasında oynar, x ±4.5)
        private static ParticleSystem BuildShield(GameObject root)
        {
            // 22: bariyer boyunca petek flaşı (sert altıgen hücreler)
            // (oyunda ölçüldü: 0.7–0.9 m hücreler korkuluğun arkasında küçük kalıyordu → biraz büyük, yüksek ve parlak)
            var sheen = Sys(root.transform, "Sheen", _smoke, 18, 0.45f, 0.65f, 0f, 0.15f, 0.95f, 1.25f);
            Offset(sheen, 1.0f);
            var sh = sheen.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(9f, 0.4f, 0.1f);
            StartColor(sheen, new Color(1f, 1f, 1f, 0.75f));
            SizeOverLife(sheen, 0.7f, 1.05f);
            Fade(sheen);
            var gl = Sys(root.transform, "Glints", _glint, 22, 0.5f, 0.8f, 0.3f, 0.9f, 0.25f, 0.45f);
            Offset(gl, 0.2f);
            var gs = gl.shape;
            gs.enabled = true;
            gs.shapeType = ParticleSystemShapeType.Box;
            gs.rotation = new Vector3(-90f, 0f, 0f);   // yayın yönü yukarı
            gs.scale = new Vector3(9f, 0.3f, 0.1f);
            Fade(gl);
            return sheen;
        }

        // ölüm (22): yerde sönen mor altıgen + dışa saçılan mor kıymıklar + açık mor parçalar (gri dumanın yerine;
        // dumanın yumuşak dokusu 0.36 sn'de kare kenar gösteriyordu). Mor: düşman / tehlike rengi (17 K4), palet VioletGlow.
        private static ParticleSystem BuildPoof(GameObject root)
        {
            // (oyunda ölçüldü: 1.3'te disk ~0.7 m, düşmandan küçük kalıyordu → 1.8)
            var flash = Sys(root.transform, "Flash_NoTint", _soft, 1, 0.25f, 0.25f, 0f, 0f, 1.8f, 1.8f);
            Flat(flash);
            StartColor(flash, new Color(168f / 255f, 95f / 255f, 232f / 255f, 0.6f));
            SizeOverLife(flash, 0.6f, 1.1f);
            Fade(flash);
            var shards = Sys(root.transform, "Shards_NoTint", _shard, 8, 0.3f, 0.45f, 1.6f, 3.2f, 0.16f, 0.28f);
            Offset(shards, 0.5f);
            Shape(shards, ParticleSystemShapeType.Sphere, 0.3f, Vector3.zero);
            StartColor(shards, new Color(168f / 255f, 95f / 255f, 232f / 255f, 1f));
            RandomRotation(shards);
            Gravity(shards, 1f);
            Fade(shards);
            var bits = Sys(root.transform, "Bits_NoTint", _dot, 6, 0.2f, 0.3f, 2f, 3.5f, 0.06f, 0.1f);
            Offset(bits, 0.5f);
            Shape(bits, ParticleSystemShapeType.Sphere, 0.2f, Vector3.zero);
            StartColor(bits, new Color(231f / 255f, 214f / 255f, 245f / 255f, 1f));
            Fade(bits);
            return flash;
        }

        // ------------------------------------------------------------------ 4b: döngülü görseller (1 m yarıçap / 1 birim)

        // Taret: zeminde nabız gibi atan halka + zarın çevresinde yükselen kıvılcım (zar 1.1 m: hepsi zarın dışında)
        private static ParticleSystem BuildTurretAura(GameObject root)
        {
            var ring = Sys(root.transform, "Pulse", _ring, 0, 0.7f, 0.7f, 0f, 0f, 2.6f, 2.6f);
            Loop(ring, 2.5f);
            Flat(ring);
            SizeOverLife(ring, 0.5f, 1.25f);
            Fade(ring);
            // kıvılcım boyanmaz (sıcak beyaz) ve yuvarlak nokta: taretin koyu tonu / ince yıldız dokusu zeminde görünmüyordu
            var gl = Sys(root.transform, "Sparks_NoTint", _dot, 0, 0.6f, 0.9f, 0f, 0f, 0.12f, 0.18f);
            Loop(gl, 20f);
            Offset(gl, 0.1f);
            Shape(gl, ParticleSystemShapeType.Circle, 0.8f, new Vector3(90f, 0f, 0f));
            Velocity(gl, 0f, 0.9f, 0f);
            StartColor(gl, new Color(1f, 0.92f, 0.75f, 1f));
            Fade(gl);
            return ring;
        }

        // Zehir bulutu: yerde yatay dönen duman + yükselen kabarcıklar (yarıçap 1 için; tarif yarıçapla ölçekler)
        private static ParticleSystem BuildPoisonCloud(GameObject root)
        {
            var smoke = Sys(root.transform, "Smoke", _smoke, 0, 1.2f, 1.6f, 0f, 0.1f, 0.55f, 0.8f);
            Loop(smoke, 9f);
            Flat(smoke);
            Shape(smoke, ParticleSystemShapeType.Circle, 0.75f, new Vector3(90f, 0f, 0f));
            StartColor(smoke, new Color(1f, 1f, 1f, 0.45f));
            RandomRotation(smoke);
            RotationOverLife(smoke, 0.6f);
            SizeOverLife(smoke, 0.6f, 1.2f);
            FadeInOut(smoke);
            var bub = Sys(root.transform, "Bubbles", _dot, 0, 0.6f, 1f, 0f, 0f, 0.035f, 0.07f);
            Loop(bub, 14f);
            Offset(bub, 0.03f);
            Shape(bub, ParticleSystemShapeType.Circle, 0.8f, new Vector3(90f, 0f, 0f));
            Velocity(bub, 0f, 0.22f, 0f);
            FadeInOut(bub);
            AreaEdge(root.transform, 0.5f);   // 34
            return smoke;
        }

        // Fitil: ucunda saçılan turuncu kıvılcım + küçük sıcak parlama (boyanmaz: ateş rengi)
        private static ParticleSystem BuildFuse(GameObject root)
        {
            var glow = Sys(root.transform, "Glow_NoTint", _soft, 0, 0.15f, 0.2f, 0f, 0f, 0.3f, 0.4f);
            Loop(glow, 12f);
            StartColor(glow, new Color(1f, 0.6f, 0.2f, 0.8f));
            Fade(glow);
            var sp = Sys(root.transform, "Sparks_NoTint", _dot, 0, 0.15f, 0.3f, 1f, 2.5f, 0.03f, 0.06f);
            Loop(sp, 35f);
            Shape(sp, ParticleSystemShapeType.Cone, 0.02f, new Vector3(-90f, 0f, 0f));
            var sh = sp.shape;
            sh.angle = 45f;
            Stretch(sp, 0.05f, 1.5f);
            Gravity(sp, 1f);
            StartColor(sp, new Color(1f, 0.85f, 0.4f, 1f));
            Fade(sp);
            return glow;
        }

        // Vortex: kenardan içe dönerek akan parçacıklar (yörünge + içe hız) + içe küçülen yatay halka
        private static ParticleSystem BuildVortex(GameObject root)
        {
            var swirl = Sys(root.transform, "Swirl", _ring, 0, 0.8f, 0.8f, 0f, 0f, 2f, 2f);
            Loop(swirl, 2.5f);
            Flat(swirl);
            SizeOverLife(swirl, 1f, 0.2f);
            StartColor(swirl, new Color(1f, 1f, 1f, 0.55f));
            FadeInOut(swirl);
            var motes = Sys(root.transform, "Motes", _dot, 0, 0.8f, 1f, 0f, 0f, 0.07f, 0.12f);
            Loop(motes, 45f);
            Offset(motes, 0.06f);
            var sh = motes.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 1f;
            sh.radiusThickness = 0f;   // kenardan
            sh.arc = 360f;
            sh.rotation = new Vector3(90f, 0f, 0f);
            var vol = motes.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.Local;
            vol.x = new ParticleSystem.MinMaxCurve(0f);
            vol.y = new ParticleSystem.MinMaxCurve(0f);
            vol.z = new ParticleSystem.MinMaxCurve(0f);
            vol.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            vol.orbitalY = new ParticleSystem.MinMaxCurve(4.5f);
            vol.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
            vol.radial = new ParticleSystem.MinMaxCurve(-1f);
            Stretch(motes, 0.08f, 1.2f);
            FadeInOut(motes);
            // 34: zeminde içe dönen sarmal kollar (22'nin planı) + süre boyunca görünen alan halkası
            if (_spiral != null)
            {
                var arms = Sys(root.transform, "Arms", _spiral, 0, 1.6f, 1.6f, 0f, 0f, 2f, 2f);
                LoopPulse(arms, 0.8f, 1);
                Offset(arms, 0.03f);
                Flat(arms);
                StartColor(arms, new Color(1f, 1f, 1f, 0.6f));
                RandomRotation(arms);
                Spin(arms, -3f);
                SizeOverLife(arms, 1f, 0.7f);
                FadeInOut(arms);
            }
            AreaEdge(root.transform, 0.45f);
            return swirl;
        }

        // Kutsama parıltısı: eldeki zarın altında nabız gibi atan altın halka + çevresinden yükselen nokta kıvılcımlar +
        // birkaç büyük yıldız. Kök zarın ortasında (izler); halka ve kıvılcımlar zarın tabanında (zar 1.1 m, yerel y -0.5).
        // İlk deneme (0.45 m içinde) zarın içinde kalıp görünmüyordu.
        private static ParticleSystem BuildBlessGlow(GameObject root)
        {
            var gl = Sys(root.transform, "Glints", _glint, 0, 0.5f, 0.7f, 0f, 0f, 0.5f, 0.65f);
            Loop(gl, 5f);
            Shape(gl, ParticleSystemShapeType.Sphere, 0.85f, Vector3.zero);
            var gs = gl.shape;
            gs.radiusThickness = 0f;   // yüzeyden: zarın içinde kalmasın
            RandomRotation(gl);
            FadeInOut(gl);
            var ring = Sys(root.transform, "Ring", _ring, 0, 0.8f, 0.8f, 0f, 0f, 2.6f, 2.6f);
            Loop(ring, 2f);
            Flat(ring);
            Offset(ring, -0.5f);
            SizeOverLife(ring, 0.8f, 1.15f);
            Fade(ring);
            var sp = Sys(root.transform, "Sparks", _dot, 0, 0.7f, 1f, 0f, 0f, 0.12f, 0.18f);
            Loop(sp, 22f);
            Offset(sp, -0.45f);
            Shape(sp, ParticleSystemShapeType.Circle, 0.8f, new Vector3(90f, 0f, 0f));
            Velocity(sp, 0f, 0.9f, 0f);
            FadeInOut(sp);
            return gl;
        }

        // Kutsama: yumuşak parlama + yukarı saçılan altın parıltı + yerde halka
        private static ParticleSystem BuildBlessBurst(GameObject root)
        {
            var flash = Sys(root.transform, "Flash", _soft, 1, 0.35f, 0.35f, 0f, 0f, 1.6f, 1.6f);
            Offset(flash, 0.6f);
            SizeOverLife(flash, 0.6f, 1.2f);
            Fade(flash);
            var gl = Sys(root.transform, "Glints", _glint, 18, 0.7f, 1.1f, 0.8f, 2f, 0.15f, 0.28f);
            Offset(gl, 0.2f);
            Shape(gl, ParticleSystemShapeType.Cone, 0.3f, new Vector3(-90f, 0f, 0f));
            var sh = gl.shape;
            sh.angle = 25f;
            Gravity(gl, -0.1f);
            Fade(gl);
            var ring = Sys(root.transform, "Ring", _ring, 1, 0.45f, 0.45f, 0f, 0f, 1f, 1f);
            Flat(ring);
            SizeOverLife(ring, 0.3f, 1.8f);
            Fade(ring);
            return flash;
        }

        // Altın Yüz (14): yerde yayılan halka + parlama + yukarı saçılıp düşen altın pullar ve parıltı (1 m yarıçap için)
        private static ParticleSystem BuildGoldBurst(GameObject root)
        {
            var ring = Sys(root.transform, "Ring", _ring, 1, 0.4f, 0.4f, 0f, 0f, 1f, 1f);
            Flat(ring);
            SizeOverLife(ring, 0.3f, 2.1f);
            Fade(ring);
            var flash = Sys(root.transform, "Flash", _soft, 1, 0.25f, 0.25f, 0f, 0f, 1f, 1f);
            Offset(flash, 0.35f);
            SizeOverLife(flash, 0.6f, 1.2f);
            Fade(flash);
            var coins = Sys(root.transform, "Coins", _dot, 22, 0.6f, 0.9f, 1.2f, 2.4f, 0.07f, 0.11f);
            Offset(coins, 0.15f);
            Shape(coins, ParticleSystemShapeType.Hemisphere, 0.25f, new Vector3(-90f, 0f, 0f));
            Gravity(coins, 1.3f);
            Fade(coins);
            var gl = Sys(root.transform, "Glints_NoTint", _glint, 8, 0.4f, 0.7f, 0.3f, 0.8f, 0.12f, 0.2f);
            Offset(gl, 0.3f);
            Shape(gl, ParticleSystemShapeType.Sphere, 0.5f, Vector3.zero);
            StartColor(gl, new Color(1f, 0.95f, 0.7f, 1f));
            Fade(gl);
            return ring;
        }

        // ------------------------------------------------------------------ 4b: sahne nesneleri (Prop_*)

        private static void BuildProps()
        {
            BuildBombProp();
            BuildMiniDie();
        }

        private const string HazardTex = TexDir + "/T_Fx_Hazard.png";
        private static readonly Color HazardYellow = new Color(250f / 255f, 196f / 255f, 18f / 255f, 1f);

        // 34: bomba gövdesi: grafit küre + sarı / siyah uyarı kuşağı (ekvator, gövdeden biraz taşar) + sarı başlık + fitil.
        // Boyut / fitil ucu yüksekliği eskisiyle aynı (BombFuseFace.fuseTipHeight 0.75). Gövde yanıp sönerken flashColor'a döner.
        private static void BuildBombProp()
        {
            var ti = AssetImporter.GetAtPath(HazardTex) as TextureImporter;
            if (ti != null && (ti.wrapMode != TextureWrapMode.Repeat || !ti.mipmapEnabled || !ti.sRGBTexture))
            {
                ti.textureType = TextureImporterType.Default;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.mipmapEnabled = true;
                ti.sRGBTexture = true;
                ti.alphaIsTransparency = false;
                ti.SaveAndReimport();
            }
            var bombMat = LitMat("M_Fx_Bomb", new Color(0.17f, 0.17f, 0.19f, 1f), 0.65f);
            var fuseMat = LitMat("M_Fx_BombFuse", new Color(0.72f, 0.58f, 0.38f, 1f), 0.2f);
            var capMat = LitMat("M_Fx_BombCap", HazardYellow, 0.45f);
            var bandMat = LitMat("M_Fx_BombHazard", Color.white, 0.45f);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(HazardTex);
            if (tex == null) Debug.LogError("[FX] missing texture " + HazardTex);
            bandMat.SetTexture("_BaseMap", tex);
            bandMat.SetTextureScale("_BaseMap", new Vector2(8f, 1f));

            var bomb = new GameObject("Prop_Bomb");
            Part(bomb.transform, PrimitiveType.Sphere, "Body", new Vector3(0f, 0.3f, 0f), Vector3.one * 0.6f, Vector3.zero, bombMat);
            Part(bomb.transform, PrimitiveType.Cylinder, "Band", new Vector3(0f, 0.3f, 0f), new Vector3(0.625f, 0.08f, 0.625f), Vector3.zero, bandMat);
            Part(bomb.transform, PrimitiveType.Cylinder, "Cap", new Vector3(0f, 0.6f, 0f), new Vector3(0.2f, 0.045f, 0.2f), Vector3.zero, capMat);
            Part(bomb.transform, PrimitiveType.Cylinder, "Fuse", new Vector3(0.02f, 0.68f, 0f), new Vector3(0.05f, 0.07f, 0.05f),
                 new Vector3(0f, 0f, -15f), fuseMat);
            SaveProp(bomb, "Prop_Bomb");
        }

        private static void Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void SaveProp(GameObject root, string name)
        {
            PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/" + name + ".prefab");
            Object.DestroyImmediate(root);
        }

        // ışıklı materyal (sahne nesneleri); emission açık: bomba MaterialPropertyBlock'la kırmızı yanıp söner
        private static Material LitMat(string name, Color color, float smoothness)
        {
            string p = MatDir + "/" + name + ".mat";
            var shader = Shader.Find(LitShaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, p);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // 34: süreli alanın sınırı (Acid Cloud, Vortex): yarıçapta sönük çift halka, nabız gibi (1 sn'de bir yeni halka, 1.6 sn
        // ömür, giriş / çıkış yumuşak: hep en az bir halka görünür). 22'de alan yalnız başlangıç halkasıyla görünüyordu.
        private static void AreaEdge(Transform parent, float alpha)
        {
            var edge = Sys(parent, "Edge", _ring, 0, 1.6f, 1.6f, 0f, 0f, 2.06f, 2.06f);
            LoopPulse(edge, 1f, 1);
            Offset(edge, 0.02f);
            Flat(edge);
            StartColor(edge, new Color(1f, 1f, 1f, alpha));
            SizeOverLife(edge, 0.97f, 1.0f);
            FadeInOut(edge);
        }

        // 34: döngülü sistem, her döngünün başında count parçacık. Rate'li Loop'ta ilk parçacık 1 / rate sn sonra doğuyordu
        // (oyunda halka ve kollar ilk ~1 sn görünmüyordu); burada ilki hemen.
        private static void LoopPulse(ParticleSystem ps, float period, short count)
        {
            var main = ps.main;
            main.loop = true;
            main.duration = period;
            main.maxParticles = Mathf.Max(8, Mathf.CeilToInt(count * MaxOf(main.startLifetime) / period * 1.5f) + 4);
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
        }

        // sabit yönde dönüş (rad / sn; RotationOverLife rastgele yönlü)
        private static void Spin(ParticleSystem ps, float radPerSec)
        {
            var r = ps.rotationOverLifetime;
            r.enabled = true;
            r.z = new ParticleSystem.MinMaxCurve(radPerSec);
        }

        // 34: Twin'in mini zarı: gerçek zar modeli (Die_Standard'ın mesh'i, 6 panel + kehribar gövde) 0.4 ölçekte (0.44 m;
        // eski küp 0.42). Paneller TwinEffect'te seçilen yüzün materyalini alır; burada Blank (prefab'da görünen hali).
        private const string DiePrefab = "Assets/_Project/Prefabs/Dice/Die_Standard.prefab";

        private static void BuildMiniDie()
        {
            var die = AssetDatabase.LoadAssetAtPath<GameObject>(DiePrefab);
            var dmf = die != null ? die.GetComponent<MeshFilter>() : null;
            var dmr = die != null ? die.GetComponent<MeshRenderer>() : null;
            var blank = AssetDatabase.LoadAssetAtPath<Material>(FaceMatDir + "/M_Face_Blank.mat");
            GameObject mini;
            if (dmf != null && dmr != null && dmf.sharedMesh != null && dmf.sharedMesh.subMeshCount >= 7)
            {
                mini = new GameObject("Prop_MiniDie");
                mini.AddComponent<MeshFilter>().sharedMesh = dmf.sharedMesh;
                var mr = mini.AddComponent<MeshRenderer>();
                var src = dmr.sharedMaterials;
                var mats = new Material[src.Length];
                for (int i = 0; i < src.Length; i++) mats[i] = i < 6 && blank != null ? blank : src[i];
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mini.transform.localScale = Vector3.one * 0.4f;
            }
            else
            {
                Debug.LogWarning("[FX] Die_Standard bulunamadı: mini zar küp kalıyor");
                mini = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mini.name = "Prop_MiniDie";
                Object.DestroyImmediate(mini.GetComponent<Collider>());
                mini.transform.localScale = Vector3.one * 0.42f;
                if (blank != null) mini.GetComponent<MeshRenderer>().sharedMaterial = blank;
            }
            SaveProp(mini, "Prop_MiniDie");
        }

        // ------------------------------------------------------------------ yardımcılar

        // döngülü yayın (4b): süre 1 sn, saniyede rate parçacık, patlama yok
        private static void Loop(ParticleSystem ps, float rate)
        {
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.maxParticles = Mathf.Max(8, Mathf.CeilToInt(rate * MaxOf(main.startLifetime) * 1.5f) + 4);
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = rate;
            em.SetBursts(new ParticleSystem.Burst[0]);
        }

        private static float MaxOf(ParticleSystem.MinMaxCurve c) =>
            c.mode == ParticleSystemCurveMode.TwoConstants ? c.constantMax : c.constant;

        private static void Velocity(ParticleSystem ps, float x, float y, float z)
        {
            var vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.Local;
            vol.x = new ParticleSystem.MinMaxCurve(x);
            vol.y = new ParticleSystem.MinMaxCurve(y);
            vol.z = new ParticleSystem.MinMaxCurve(z);
        }

        private static void RotationOverLife(ParticleSystem ps, float radPerSec)
        {
            var r = ps.rotationOverLifetime;
            r.enabled = true;
            r.z = new ParticleSystem.MinMaxCurve(-radPerSec, radPerSec);
        }

        // döngülü görseller için: yumuşak giriş (patlamadan kopmuş gibi görünmesin), sonra sönüş
        private static void FadeInOut(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        private static void StartColor(ParticleSystem ps, Color c)
        {
            var m = ps.main;
            m.startColor = c;
        }

        private static void Gravity(ParticleSystem ps, float g)
        {
            var m = ps.main;
            m.gravityModifier = g;
        }

        private static ParticleSystem Sys(Transform parent, string name, Material mat, int burst,
                                          float lifeMin, float lifeMax, float speedMin, float speedMax,
                                          float sizeMin, float sizeMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.1f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = Color.white;
            main.gravityModifier = 0f;
            main.maxParticles = Mathf.Max(8, burst * 2);
            main.stopAction = ParticleSystemStopAction.None;
            main.cullingMode = ParticleSystemCullingMode.Automatic;
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.rateOverDistance = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burst) });
            var shape = ps.shape;
            shape.enabled = false;
            var col = ps.collision;
            col.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return ps;
        }

        private static void Shape(ParticleSystem ps, ParticleSystemShapeType type, float radius, Vector3 rotation)
        {
            var s = ps.shape;
            s.enabled = true;
            s.shapeType = type;
            s.radius = radius;
            s.radiusThickness = 1f;
            s.arc = 360f;
            s.rotation = rotation;
        }

        // yere yatık (kamera açısından bağımsız): zemine gömülüp kesilmez
        private static void Flat(ParticleSystem ps)
        {
            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }

        // kökün üstünde (yerel y; kökün boyuyla ölçeklenir)
        private static void Offset(ParticleSystem ps, float y) => ps.transform.localPosition = new Vector3(0f, y, 0f);

        private static void Stretch(ParticleSystem ps, float velocityScale, float lengthScale)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = velocityScale;
            r.lengthScale = lengthScale;
        }

        private static void RandomRotation(ParticleSystem ps)
        {
            var main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        }

        private static void SizeOverLife(ParticleSystem ps, float from, float to)
        {
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, to));
        }

        // saydamlık ömrün ilk üçte birinde tam, sonra 0'a (ton ve temel saydamlık startColor'dan / tariften)
        private static void Fade(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        /// <summary>Kökü ilk sistem olan prefab'ı kurar ve kaydeder (var olanın GUID'i korunur).</summary>
        private static ParticleSystem SavePrefab(string name, System.Func<GameObject, ParticleSystem> build)
        {
            var holder = new GameObject("holder");
            try
            {
                var first = build(holder);
                // kök = ilk sistem; diğerleri onun çocuğu
                var root = first.gameObject;
                root.transform.SetParent(null, false);
                root.name = name;
                var others = new System.Collections.Generic.List<Transform>();
                foreach (Transform c in holder.transform) others.Add(c);
                foreach (var c in others) c.SetParent(root.transform, false);
                string p = PrefabDir + "/" + name + ".prefab";
                var saved = PrefabUtility.SaveAsPrefabAsset(root, p);
                Object.DestroyImmediate(root);
                return saved != null ? saved.GetComponent<ParticleSystem>() : null;
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        private static void Cue(string name, ParticleSystem prefab, FxScale mode, float scale, float height, bool ring,
                                float ringScale, SfxId sound, float gain, float pitchMin, float pitchMax, float shake,
                                bool tint = true)
        {
            string p = CueDir + "/" + name + ".asset";
            var c = AssetDatabase.LoadAssetAtPath<FxCue>(p);
            if (c == null)
            {
                c = ScriptableObject.CreateInstance<FxCue>();
                // ses ve his yalnız ilk kurulurken (38: var olan tarifte 31'in sesleri / sarsıntısı korunur)
                c.sound = sound;
                c.gain = gain;
                c.pitch = new Vector2(pitchMin, pitchMax);
                c.shake = shake;
                c.shakeDuration = 0.18f;
                c.delay = 0f;
                AssetDatabase.CreateAsset(c, p);
            }
            c.particles = prefab;
            c.scaleMode = mode;
            c.scale = scale;
            c.tint = tint;
            c.height = height;
            c.ring = ring;
            c.ringScale = ringScale;
            EditorUtility.SetDirty(c);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
