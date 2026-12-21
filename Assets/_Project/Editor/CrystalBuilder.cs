using System.Collections.Generic;
using DiceSiege.Data;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 25 (Crystal Rock, Adım 2): Crystal Rock'un alan düzenleri ve çevre profili. Menü: DiceSiege → Build Crystal Rock Layouts
    /// (tekrar çalıştırılabilir; prefab'lar baştan kurulur, GUID'ler korunur). Seviyeler CampaignBuilder'da, gezegenin fiziği
    /// (düşük yerçekimi) PlanetConfig'te (PlanetPhysics).
    /// Kristaller yalnız zarı etkiler: çok seken (PM_Crystal: sekme 0.85, sürtünme düşük; Adım 1 ölçümü: geri sekme hızı
    /// PM_Arena'nın blokundan %65 fazla), açılı durur (zarı içeri / ileri sektirir: düşük yerçekiminde bant atışı). Hepsi
    /// düşman şeridinin dışında (K3); düşman kodu değişmez. Görseli Adım 5'te (kristal modelleri varsa onlar, yoksa gri kutu).
    /// Adım 5: kendi çevresi (menü: DiceSiege → Build Crystal Rock Environment; FrostMoonEnvBuilder'ın yardımcılarıyla):
    /// zemin T_PlanetFloor_CrystalRock (koyu arduvaz, soluk toz alanları, ince turkuaz kristal damarları: doku alfası 1,
    /// ışımalı, sönük), duvar dışı arduvaz arazisi + kristal kümeleri + yüzen kaya parçaları (Surface_CrystalRock, Blender),
    /// karakol parçalarının üstünde soluk arduvaz tozu (Gunmetal 10), yavaşça yükselen kristal tozu (parçacık), düzenlerdeki
    /// kristaller CrystalPrism / CrystalWall (Blender; collider'lar aynı). Işık ve ortam Env_CrystalRock'ta (Adım 2).
    /// </summary>
    public static class CrystalBuilder
    {
        private const string LayoutDir = "Assets/_Project/Prefabs/Environment/Layouts";
        private const string BlockMat = "Assets/_Project/Materials/Palette/M_Env_Block.mat";
        private const string PaletteMat = "Assets/_Project/Materials/Palette/M_Palette.mat";
        private const string CrystalPhysics = "Assets/_Project/Materials/PM_Crystal.physicMaterial";
        internal const string PrismFbx = "Assets/_Project/Models/Environment/Props/Crystal/CrystalPrism.fbx";
        internal const string WallFbx = "Assets/_Project/Models/Environment/Props/Crystal/CrystalWall.fbx";

        // Adım 5: çevre
        private const string HomePrefab = "Assets/_Project/Prefabs/Environment/Environment_HomeMoon.prefab";
        private const string CrystalPrefab = "Assets/_Project/Prefabs/Environment/Environment_CrystalRock.prefab";
        private const string MatDir = "Assets/_Project/Materials/Planets/CrystalRock";
        private const string ModelDir = "Assets/_Project/Models/Environment/Planets/CrystalRock";
        private const string FloorTex = MatDir + "/T_PlanetFloor_CrystalRock.png";
        private const string SurfaceFbx = ModelDir + "/Surface_CrystalRock.fbx";
        private const string DustParticleMat = "Assets/_Project/Materials/VFX/M_Fx_Dot_Add.mat";
        /// <summary>Karakolun üstündeki toz: Gunmetal 10 (soluk serin arduvaz). Duvar dışı arazi: Gunmetal 5.</summary>
        private static readonly Vector2 DustUV = FrostMoonEnvBuilder.Swatch(1, 10);
        private static readonly Vector2 GroundUV = FrostMoonEnvBuilder.Swatch(1, 5);
        /// <summary>Zemindeki kristal damarlarının ışıması (doku alfası 1 olan pikseller ışıksız çizilir, × bu).</summary>
        private const float FloorGlow = 1.0f;
        /// <summary>Toz / arazi malzemesinin ışıması: kristal uçları (SignalGlow) sahadaki kristallerin önüne geçmesin.</summary>
        private const float DustGlow = 1.0f;

        private struct Crystal
        {
            public float x, z, sx, sy, sz, yaw;
            public Crystal(float x, float z, float sx, float sy, float sz, float yaw) { this.x = x; this.z = z; this.sx = sx; this.sy = sy; this.sz = sz; this.yaw = yaw; }
        }

        /// <summary>İki yana ayna: x ve yaw işaret değiştirir.</summary>
        private static Crystal[] Mirror(params Crystal[] left)
        {
            var all = new Crystal[left.Length * 2];
            for (int i = 0; i < left.Length; i++)
            {
                all[i * 2] = left[i];
                var r = left[i];
                r.x = -r.x;
                r.yaw = -r.yaw;
                all[i * 2 + 1] = r;
            }
            return all;
        }

        [MenuItem("DiceSiege/Build Crystal Rock Layouts")]
        public static void BuildLayouts()
        {
            var log = new System.Text.StringBuilder("[CRYSTAL] ");
            var pm = EnsurePhysics();
            // Open: iki kristal, çapraz (L25 kural tanıtımı ve açık seviyeler; şerit gezegenin: ±3.8)
            Make("Layout_Crystal_Open", new[] { new Crystal(-4.35f, 9.0f, 0.6f, 1.4f, 1.6f, 25f), new Crystal(4.35f, 15.0f, 0.6f, 1.4f, 1.6f, -25f) }, pm, log);
            // Prisms: iki yanda üçer açılı prizma: zarı içeri ve ileri sektirir
            Make("Layout_Crystal_Prisms", Mirror(new Crystal(-4.3f, 6.0f, 0.6f, 1.5f, 1.8f, 35f), new Crystal(-4.3f, 11.0f, 0.6f, 1.5f, 1.8f, 35f),
                                                  new Crystal(-4.3f, 16.0f, 0.6f, 1.5f, 1.8f, 35f)), pm, log);
            // Narrow: dar şerit (±3.3): iki yanda uzun kristal duvarlar
            Make("Layout_Crystal_Narrow", Mirror(new Crystal(-4.3f, 6.5f, 0.5f, 1.2f, 3.2f, 0f), new Crystal(-4.3f, 11.5f, 0.5f, 1.2f, 3.2f, 0f),
                                                  new Crystal(-4.3f, 16.5f, 0.5f, 1.2f, 3.2f, 0f)), pm, log);
            // Field: en çok kristal: iki yanda dörder, yönleri sırayla (zar her yerde seker)
            Make("Layout_Crystal_Field", Mirror(new Crystal(-4.3f, 5.0f, 0.6f, 1.4f, 1.6f, 30f), new Crystal(-4.3f, 9.0f, 0.6f, 1.6f, 1.6f, -20f),
                                                 new Crystal(-4.3f, 13.0f, 0.6f, 1.4f, 1.6f, 30f), new Crystal(-4.3f, 17.0f, 0.6f, 1.6f, 1.6f, -20f)), pm, log);

            // geçici çevre profili (Adım 5'te kendi prefab'ı): Home Moon'un çevresi, serin mor ışık
            string envPath = "Assets/_Project/Data/Environments/Env_CrystalRock.asset";
            if (AssetDatabase.LoadAssetAtPath<ArenaEnvironment>(envPath) == null)
                AssetDatabase.CopyAsset("Assets/_Project/Data/Environments/Env_HomeMoon.asset", envPath);
            var env = AssetDatabase.LoadAssetAtPath<ArenaEnvironment>(envPath);
            if (env != null && env.prefab != null && env.prefab.name == "Environment_HomeMoon")
            {
                env.lightColor = new Color(0.88f, 0.9f, 1f);
                env.lightIntensity = 1.05f;
                env.ambientColor = new Color(0.19f, 0.17f, 0.26f);
                env.cameraBackground = new Color(0.04f, 0.03f, 0.07f);
                EditorUtility.SetDirty(env);
            }
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        [MenuItem("DiceSiege/Build Crystal Rock Environment")]
        public static void BuildEnvironment()
        {
            FrostMoonEnvBuilder.EnsureFolder("Assets/_Project/Materials/Planets", "CrystalRock");
            FrostMoonEnvBuilder.EnsureFolder("Assets/_Project/Models/Environment/Planets", "CrystalRock");
            var log = new System.Text.StringBuilder("[CRYSTAL ENV] ");

            // içe aktarma ayarları (Home Moon'unkiler)
            FrostMoonEnvBuilder.CopyTextureImporter("Assets/_Project/Materials/Planets/HomeMoon/T_PlanetFloor_HomeMoon.png", FloorTex);
            const string homeSurface = "Assets/_Project/Models/Environment/Planets/HomeMoon/Surface_HomeMoon.fbx";
            FrostMoonEnvBuilder.CopyModelImporter(homeSurface, SurfaceFbx);
            FrostMoonEnvBuilder.CopyModelImporter(homeSurface, PrismFbx);
            FrostMoonEnvBuilder.CopyModelImporter(homeSurface, WallFbx);

            // malzemeler
            var floorMat = FrostMoonEnvBuilder.CopyMaterial("Assets/_Project/Materials/Planets/HomeMoon/M_PlanetFloor_HomeMoon.mat",
                                                            MatDir + "/M_PlanetFloor_CrystalRock.mat");
            floorMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FloorTex));
            floorMat.SetFloat("_GlowIntensity", FloorGlow);   // kristal damarları (doku alfası 1)
            EditorUtility.SetDirty(floorMat);
            var groundMat = FrostMoonEnvBuilder.CopyMaterial("Assets/_Project/Materials/Planets/HomeMoon/M_Ground_HomeMoon.mat",
                                                             MatDir + "/M_Ground_CrystalRock.mat");
            groundMat.SetVector("_SwatchUV", new Vector4(GroundUV.x, GroundUV.y, 1f, 0f));
            EditorUtility.SetDirty(groundMat);
            var dustMat = FrostMoonEnvBuilder.CopyMaterial(PaletteMat, MatDir + "/M_Palette_Dust.mat");
            dustMat.SetTexture("_DetailMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Materials/Planets/HomeMoon/T_Detail_Regolith.png"));
            dustMat.SetFloat("_DetailScale", 6f);
            dustMat.SetFloat("_DetailStrength", 0.45f);
            dustMat.SetFloat("_GlowIntensity", DustGlow);
            EditorUtility.SetDirty(dustMat);

            // prefab: Home Moon'unkinin kopyası, sonra değişiklikler
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CrystalPrefab) == null) AssetDatabase.CopyAsset(HomePrefab, CrystalPrefab);
            var root = PrefabUtility.LoadPrefabContents(CrystalPrefab);
            try
            {
                root.name = "Environment_CrystalRock";
                FrostMoonEnvBuilder.SetMat(root, "PlanetFloor", floorMat);
                FrostMoonEnvBuilder.SetMat(root, "Env_HomeMoon01/Env_Ground", groundMat);

                var surf = root.transform.Find("Surface_HomeMoon") ?? root.transform.Find("Surface_CrystalRock");
                var surfMesh = FrostMoonEnvBuilder.FirstMesh(SurfaceFbx);
                if (surf != null && surfMesh != null)
                {
                    surf.name = "Surface_CrystalRock";
                    surf.GetComponent<MeshFilter>().sharedMesh = surfMesh;
                    surf.GetComponent<MeshRenderer>().sharedMaterial = dustMat;
                    log.Append("surface ").Append(surfMesh.triangles.Length / 3).Append(" tris; ");
                }

                int dustTris = 0;
                var built = new Dictionary<Mesh, Mesh>();
                foreach (var path in FrostMoonEnvBuilder.SnowOn)
                {
                    var t = root.transform.Find(path);
                    if (t == null) { log.Append("missing ").Append(path).Append("; "); continue; }
                    var mf = t.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var old = t.Find("Dust");
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                    if (!built.TryGetValue(mf.sharedMesh, out var dust))
                    {
                        dust = FrostMoonEnvBuilder.BuildCover(mf.sharedMesh, t.InverseTransformDirection(Vector3.up), t.localToWorldMatrix, DustUV);
                        dust = FrostMoonEnvBuilder.SaveMesh(dust, ModelDir + "/Dust_" + mf.sharedMesh.name + ".asset");
                        built[mf.sharedMesh] = dust;
                        dustTris += dust.triangles.Length / 3;
                    }
                    var go = new GameObject("Dust", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(t, false);
                    go.GetComponent<MeshFilter>().sharedMesh = dust;
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = dustMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                }
                log.Append("dust ").Append(built.Count).Append(" meshes, ").Append(dustTris).Append(" tris; ");

                var oldMotes = root.transform.Find("CrystalDust");
                if (oldMotes != null) Object.DestroyImmediate(oldMotes.gameObject);
                CrystalDust(root.transform);

                PrefabUtility.SaveAsPrefabAsset(root, CrystalPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            // çevre profili (ışık ve ortam Adım 2'deki değerler)
            var env = AssetDatabase.LoadAssetAtPath<ArenaEnvironment>("Assets/_Project/Data/Environments/Env_CrystalRock.asset");
            if (env != null)
            {
                env.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrystalPrefab);
                EditorUtility.SetDirty(env);
            }
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());

            // düzenler: kristaller Blender modelleriyle yeniden
            BuildLayouts();
        }

        /// <summary>
        /// Kristal tozu: zeminden çok yavaş yükselen, uzun ömürlü soluk turkuaz noktalar (düşük yerçekimi: süzülür; seyrek ve
        /// sönük: zarların ve düşmanların önüne geçmesin).
        /// </summary>
        private static void CrystalDust(Transform parent)
        {
            var go = new GameObject("CrystalDust");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.1f, 11f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startColor = new Color(0.62f, 0.95f, 0.95f, 0.7f);
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission;
            em.rateOverTime = 8f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(16f, 0.2f, 32f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.08f);
            vel.y = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.04f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.2f;
            noise.frequency = 0.4f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.75f, 1f, 1f), 0f), new GradientColorKey(new Color(0.45f, 0.8f, 0.85f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0.6f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(DustParticleMat);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Kristalin fizik malzemesi: çok seker, az sürtünür (Adım 1).</summary>
        private static PhysicsMaterial EnsurePhysics()
        {
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(CrystalPhysics);
            if (pm == null)
            {
                pm = new PhysicsMaterial("PM_Crystal");
                AssetDatabase.CreateAsset(pm, CrystalPhysics);
            }
            pm.bounciness = 0.85f;
            pm.bounceCombine = PhysicsMaterialCombine.Maximum;
            pm.dynamicFriction = 0.1f;
            pm.staticFriction = 0.1f;
            pm.frictionCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(pm);
            return pm;
        }

        private static void Make(string name, Crystal[] crystals, PhysicsMaterial pm, System.Text.StringBuilder log)
        {
            string path = LayoutDir + "/" + name + ".prefab";
            var root = new GameObject(name);
            try
            {
                var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                var prism = FrostMoonEnvBuilder.FirstMesh(PrismFbx);
                var wall = FrostMoonEnvBuilder.FirstMesh(WallFbx);
                var block = AssetDatabase.LoadAssetAtPath<Material>(BlockMat);
                var palette = AssetDatabase.LoadAssetAtPath<Material>(PaletteMat);
                for (int i = 0; i < crystals.Length; i++)
                {
                    var c = crystals[i];
                    var go = new GameObject("Crystal_" + (c.x < 0 ? "L" : "R") + Mathf.RoundToInt(c.z));
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = new Vector3(c.x, c.sy * 0.5f, c.z);
                    go.transform.localRotation = Quaternion.Euler(0f, c.yaw, 0f);
                    go.transform.localScale = new Vector3(c.sx, c.sy, c.sz);
                    var model = c.sz > 2.5f ? wall : prism;   // Adım 5: Blender modelleri (varsa)
                    go.AddComponent<MeshFilter>().sharedMesh = model != null ? model : cube;
                    var bc = go.AddComponent<BoxCollider>();
                    bc.sharedMaterial = pm;
                    go.AddComponent<MeshRenderer>().sharedMaterial = model != null && palette != null ? palette : block;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                log.Append(name).Append(" (").Append(crystals.Length).Append(" crystals) ");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
