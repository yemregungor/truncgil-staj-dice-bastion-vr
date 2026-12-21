using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Data;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 25 (Volcanic World, Adım 2): Volcanic World'ün alan düzenleri (lav bacaları + bazalt sütunları) ve çevre profili.
    /// Menü: DiceSiege → Build Volcanic World Layouts (tekrar çalıştırılabilir; prefab'lar baştan kurulur, GUID'ler korunur).
    /// Seviyeler CampaignBuilder'da. Bacaların ritmi LavaVent'te (sönük 4 + kızarma 1 + püskürme 1.5 = 6.5 sn); kaydırmalar
    /// düzende: yan yana bacalar sırayla.
    /// Adım 5: kendi çevresi (menü: DiceSiege → Build Volcanic World Environment; FrostMoonEnvBuilder'ın yardımcılarıyla):
    /// zemin T_PlanetFloor_VolcanicWorld (koyu bazalt + kül, sönük kor çatlakları: doku alfası 1, ışımalı; lav DEĞİL: lav
    /// yalnız bacalarda), duvar dışı kül arazisi + bazalt sütun kümeleri + iki lav nehri (Surface_VolcanicWorld, Blender),
    /// karakol parçalarının üstünde kül (Frost Moon'un karı gibi, Iron 7), yükselen kıvılcımlar (parçacık), düzenlerdeki
    /// sütunlar BasaltPillar / BasaltWall (Blender; collider'lar aynı). Işık ve ortam Env_VolcanicWorld'de.
    /// </summary>
    public static class VolcanicBuilder
    {
        private const string LayoutDir = "Assets/_Project/Prefabs/Environment/Layouts";
        private const string LineMat = "Assets/_Project/Materials/VFX/M_FxLine.mat";
        private const string BlockMat = "Assets/_Project/Materials/Palette/M_Env_Block.mat";
        private const string BlockPhysics = "Assets/_Project/Materials/PM_Arena.physicMaterial";
        private const string EruptCue = "Assets/_Project/Data/Fx/Fx_VentEruption.asset";
        private const float Period = 6.5f;

        // Adım 5: çevre
        private const string HomePrefab = "Assets/_Project/Prefabs/Environment/Environment_HomeMoon.prefab";
        private const string VolcanicPrefab = "Assets/_Project/Prefabs/Environment/Environment_VolcanicWorld.prefab";
        private const string MatDir = "Assets/_Project/Materials/Planets/VolcanicWorld";
        private const string ModelDir = "Assets/_Project/Models/Environment/Planets/VolcanicWorld";
        private const string FloorTex = MatDir + "/T_PlanetFloor_VolcanicWorld.png";
        private const string SurfaceFbx = ModelDir + "/Surface_VolcanicWorld.fbx";
        private const string PillarFbx = "Assets/_Project/Models/Environment/Props/Basalt/BasaltPillar.fbx";
        private const string WallFbx = "Assets/_Project/Models/Environment/Props/Basalt/BasaltWall.fbx";
        private const string PaletteMat = "Assets/_Project/Materials/Palette/M_Palette.mat";
        private const string EmberParticleMat = "Assets/_Project/Materials/VFX/M_Fx_Dot_Add.mat";
        /// <summary>Karakolun üstündeki kül: Iron 7 (sıcak koyu gri). Duvar dışı arazi: Iron 4.</summary>
        private static readonly Vector2 AshUV = FrostMoonEnvBuilder.Swatch(12, 7);
        private static readonly Vector2 GroundUV = FrostMoonEnvBuilder.Swatch(12, 4);
        /// <summary>Zemindeki kor çatlaklarının ışıması (doku alfası 1 olan pikseller ışıksız çizilir, × bu).</summary>
        private const float FloorGlow = 1.0f;
        /// <summary>Kül / arazi malzemesinin ışıması: lav nehirleri (AmberGlow 1-3) bacaların önüne geçmesin.</summary>
        private const float AshGlow = 1.1f;

        private struct Vent { public float x, z, r, offset; public Vent(float x, float z, float r, float o) { this.x = x; this.z = z; this.r = r; offset = o; } }
        private struct Pillar { public float x, z, sx, sy, sz, yaw; public Pillar(float x, float z, float sx, float sy, float sz, float yaw) { this.x = x; this.z = z; this.sx = sx; this.sy = sy; this.sz = sz; this.yaw = yaw; } }

        [MenuItem("DiceSiege/Build Volcanic World Layouts")]
        public static void BuildLayouts()
        {
            var log = new System.Text.StringBuilder("[VOLCANIC] ");
            // Open: iki baca, sırayla (L17 kural tanıtımı ve açık seviyeler)
            Make("Layout_Volcanic_Open", new[] { new Vent(-2.0f, 9.5f, 0.9f, 0f), new Vent(2.2f, 15.5f, 0.9f, Period / 2f) }, null, log);
            // Rift: ortada enine bir hat (düşmanlar geçmek zorunda; püskürme hat boyunca dalga gibi ilerler)
            var rift = new List<Vent>();
            float[] xs = { -3.6f, -1.8f, 0f, 1.8f, 3.6f };
            for (int i = 0; i < xs.Length; i++) rift.Add(new Vent(xs[i], 12.5f, 0.75f, i * 1.3f));
            Make("Layout_Volcanic_Rift", rift.ToArray(), null, log);
            // Basalt: yanlarda bazalt sütunları (zarı sektirir; şerit ±3.3) + üç baca
            Make("Layout_Volcanic_Basalt",
                new[] { new Vent(-1.6f, 8.0f, 0.85f, 0f), new Vent(1.6f, 12.5f, 0.85f, 2.2f), new Vent(-1.2f, 17.0f, 0.85f, 4.4f) },
                new[]
                {
                    new Pillar(-4.3f, 6.5f, 0.7f, 1.6f, 0.7f, 15f), new Pillar(4.3f, 6.5f, 0.7f, 1.6f, 0.7f, -15f),
                    new Pillar(-4.3f, 11.5f, 0.8f, 1.8f, 0.8f, 40f), new Pillar(4.3f, 11.5f, 0.8f, 1.8f, 0.8f, -40f),
                    new Pillar(-4.3f, 16.5f, 0.7f, 1.6f, 0.7f, 10f), new Pillar(4.3f, 16.5f, 0.7f, 1.6f, 0.7f, -10f),
                }, log);
            // Caldera: dar şerit (yanlarda düz bazalt duvarlar), iki sütun halinde altı baca (en sıcak düzen)
            var cal = new List<Vent>();
            int k = 0;
            foreach (float z in new[] { 7.0f, 12.0f, 17.0f })
                foreach (float x in new[] { -1.5f, 1.5f })
                {
                    cal.Add(new Vent(x + (k % 2 == 0 ? 0f : 0.2f), z + (x > 0 ? 1.6f : 0f), 0.8f, (k * 1.1f) % Period));
                    k++;
                }
            Make("Layout_Volcanic_Caldera", cal.ToArray(),
                new[]
                {
                    new Pillar(-4.3f, 6.0f, 0.5f, 1.2f, 3.5f, 0f), new Pillar(4.3f, 6.0f, 0.5f, 1.2f, 3.5f, 0f),
                    new Pillar(-4.3f, 11.0f, 0.5f, 1.2f, 3.5f, 0f), new Pillar(4.3f, 11.0f, 0.5f, 1.2f, 3.5f, 0f),
                    new Pillar(-4.3f, 16.0f, 0.5f, 1.2f, 3.5f, 0f), new Pillar(4.3f, 16.0f, 0.5f, 1.2f, 3.5f, 0f),
                }, log);

            // geçici çevre profili (Adım 5'te kendi prefab'ı): Home Moon'un çevresi, sıcak ışık
            string envPath = "Assets/_Project/Data/Environments/Env_VolcanicWorld.asset";
            if (AssetDatabase.LoadAssetAtPath<ArenaEnvironment>(envPath) == null)
                AssetDatabase.CopyAsset("Assets/_Project/Data/Environments/Env_HomeMoon.asset", envPath);
            var env = AssetDatabase.LoadAssetAtPath<ArenaEnvironment>(envPath);
            if (env != null && env.prefab != null && env.prefab.name == "Environment_HomeMoon")
            {
                env.lightColor = new Color(1f, 0.86f, 0.74f);
                env.lightIntensity = 1.1f;
                env.ambientColor = new Color(0.27f, 0.17f, 0.15f);
                env.cameraBackground = new Color(0.07f, 0.035f, 0.03f);
                EditorUtility.SetDirty(env);
            }
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        [MenuItem("DiceSiege/Build Volcanic World Environment")]
        public static void BuildEnvironment()
        {
            FrostMoonEnvBuilder.EnsureFolder("Assets/_Project/Materials/Planets", "VolcanicWorld");
            FrostMoonEnvBuilder.EnsureFolder("Assets/_Project/Models/Environment/Planets", "VolcanicWorld");
            var log = new System.Text.StringBuilder("[VOLCANIC ENV] ");

            // içe aktarma ayarları (Home Moon'unkiler)
            FrostMoonEnvBuilder.CopyTextureImporter("Assets/_Project/Materials/Planets/HomeMoon/T_PlanetFloor_HomeMoon.png", FloorTex);
            const string homeSurface = "Assets/_Project/Models/Environment/Planets/HomeMoon/Surface_HomeMoon.fbx";
            FrostMoonEnvBuilder.CopyModelImporter(homeSurface, SurfaceFbx);
            FrostMoonEnvBuilder.CopyModelImporter(homeSurface, PillarFbx);
            FrostMoonEnvBuilder.CopyModelImporter(homeSurface, WallFbx);

            // malzemeler
            var floorMat = FrostMoonEnvBuilder.CopyMaterial("Assets/_Project/Materials/Planets/HomeMoon/M_PlanetFloor_HomeMoon.mat",
                                                            MatDir + "/M_PlanetFloor_VolcanicWorld.mat");
            floorMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FloorTex));
            floorMat.SetFloat("_GlowIntensity", FloorGlow);   // kor çatlakları (doku alfası 1)
            EditorUtility.SetDirty(floorMat);
            var groundMat = FrostMoonEnvBuilder.CopyMaterial("Assets/_Project/Materials/Planets/HomeMoon/M_Ground_HomeMoon.mat",
                                                             MatDir + "/M_Ground_VolcanicWorld.mat");
            groundMat.SetVector("_SwatchUV", new Vector4(GroundUV.x, GroundUV.y, 1f, 0f));
            EditorUtility.SetDirty(groundMat);
            var ashMat = FrostMoonEnvBuilder.CopyMaterial(PaletteMat, MatDir + "/M_Palette_Ash.mat");
            ashMat.SetTexture("_DetailMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Materials/Planets/HomeMoon/T_Detail_Regolith.png"));
            ashMat.SetFloat("_DetailScale", 6f);
            ashMat.SetFloat("_DetailStrength", 0.45f);
            ashMat.SetFloat("_GlowIntensity", AshGlow);
            EditorUtility.SetDirty(ashMat);

            // prefab: Home Moon'unkinin kopyası, sonra değişiklikler
            if (AssetDatabase.LoadAssetAtPath<GameObject>(VolcanicPrefab) == null) AssetDatabase.CopyAsset(HomePrefab, VolcanicPrefab);
            var root = PrefabUtility.LoadPrefabContents(VolcanicPrefab);
            try
            {
                root.name = "Environment_VolcanicWorld";
                FrostMoonEnvBuilder.SetMat(root, "PlanetFloor", floorMat);
                FrostMoonEnvBuilder.SetMat(root, "Env_HomeMoon01/Env_Ground", groundMat);

                var surf = root.transform.Find("Surface_HomeMoon") ?? root.transform.Find("Surface_VolcanicWorld");
                var surfMesh = FrostMoonEnvBuilder.FirstMesh(SurfaceFbx);
                if (surf != null && surfMesh != null)
                {
                    surf.name = "Surface_VolcanicWorld";
                    surf.GetComponent<MeshFilter>().sharedMesh = surfMesh;
                    surf.GetComponent<MeshRenderer>().sharedMaterial = ashMat;
                    log.Append("surface ").Append(surfMesh.triangles.Length / 3).Append(" tris; ");
                }

                int ashTris = 0;
                var built = new Dictionary<Mesh, Mesh>();
                foreach (var path in FrostMoonEnvBuilder.SnowOn)
                {
                    var t = root.transform.Find(path);
                    if (t == null) { log.Append("missing ").Append(path).Append("; "); continue; }
                    var mf = t.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var old = t.Find("Ash");
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                    if (!built.TryGetValue(mf.sharedMesh, out var ash))
                    {
                        ash = FrostMoonEnvBuilder.BuildCover(mf.sharedMesh, t.InverseTransformDirection(Vector3.up), t.localToWorldMatrix, AshUV);
                        ash = FrostMoonEnvBuilder.SaveMesh(ash, ModelDir + "/Ash_" + mf.sharedMesh.name + ".asset");
                        built[mf.sharedMesh] = ash;
                        ashTris += ash.triangles.Length / 3;
                    }
                    var go = new GameObject("Ash", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(t, false);
                    go.GetComponent<MeshFilter>().sharedMesh = ash;
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = ashMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                }
                log.Append("ash ").Append(built.Count).Append(" meshes, ").Append(ashTris).Append(" tris; ");

                var oldEmbers = root.transform.Find("Embers");
                if (oldEmbers != null) Object.DestroyImmediate(oldEmbers.gameObject);
                Embers(root.transform);

                PrefabUtility.SaveAsPrefabAsset(root, VolcanicPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            // çevre profili (ışık ve ortam Adım 2'deki değerler)
            var env = AssetDatabase.LoadAssetAtPath<ArenaEnvironment>("Assets/_Project/Data/Environments/Env_VolcanicWorld.asset");
            if (env != null)
            {
                env.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VolcanicPrefab);
                EditorUtility.SetDirty(env);
            }
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());

            // düzenler: sütunlar bazalt modelleriyle yeniden
            BuildLayouts();
        }

        /// <summary>Yükselen kıvılcımlar: zeminden yavaşça yükselen, titreşen küçük kor noktaları (seyrek: bacaların önüne geçmesin).</summary>
        private static void Embers(Transform parent)
        {
            var go = new GameObject("Embers");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.15f, 11f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.08f);
            main.startColor = new Color(1f, 0.55f, 0.2f, 0.85f);
            main.maxParticles = 70;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission;
            em.rateOverTime = 9f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(16f, 0.2f, 32f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            vel.y = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.6f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.75f, 0.35f), 0f), new GradientColorKey(new Color(0.9f, 0.25f, 0.08f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(EmberParticleMat);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private static void Make(string name, Vent[] vents, Pillar[] pillars, System.Text.StringBuilder log)
        {
            string path = LayoutDir + "/" + name + ".prefab";
            var root = new GameObject(name);
            try
            {
                var line = AssetDatabase.LoadAssetAtPath<Material>(LineMat);
                var cue = AssetDatabase.LoadAssetAtPath<FxCue>(EruptCue);
                for (int i = 0; i < vents.Length; i++)
                {
                    var v = vents[i];
                    var go = new GameObject("Vent_" + (i + 1));
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = new Vector3(v.x, 0f, v.z);
                    var lv = go.AddComponent<LavaVent>();
                    lv.Configure(v.r, 4f, 1f, 1.5f, v.offset, line, cue);
                }
                if (pillars != null)
                {
                    // Adım 5: Blender'daki bazalt sütunları (varsa); yoksa gri kutu
                    var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                    var pillarMesh = FrostMoonEnvBuilder.FirstMesh(PillarFbx);
                    var wallMesh = FrostMoonEnvBuilder.FirstMesh(WallFbx);
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(BlockMat);
                    var palette = AssetDatabase.LoadAssetAtPath<Material>(PaletteMat);
                    var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(BlockPhysics);
                    for (int i = 0; i < pillars.Length; i++)
                    {
                        var p = pillars[i];
                        var go = new GameObject("Basalt_" + (p.x < 0 ? "L" : "R") + Mathf.RoundToInt(p.z));
                        go.transform.SetParent(root.transform, false);
                        go.transform.localPosition = new Vector3(p.x, p.sy * 0.5f, p.z);
                        go.transform.localRotation = Quaternion.Euler(0f, p.yaw, 0f);
                        go.transform.localScale = new Vector3(p.sx, p.sy, p.sz);
                        var model = p.sz > 2f ? wallMesh : pillarMesh;
                        go.AddComponent<MeshFilter>().sharedMesh = model != null ? model : cube;
                        var bc = go.AddComponent<BoxCollider>();
                        bc.sharedMaterial = pm;
                        go.AddComponent<MeshRenderer>().sharedMaterial = model != null && palette != null ? palette : mat;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                log.Append(name).Append(" (").Append(vents.Length).Append(" vents, ").Append(pillars != null ? pillars.Length : 0).Append(" pillars) ");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
