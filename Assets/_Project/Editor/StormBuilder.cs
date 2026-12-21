using DiceSiege.Combat;
using DiceSiege.Data;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 25 (Storm Giant, Adım 2): Storm Giant'ın alan düzenleri (rüzgâr koridorları + fırtına direkleri) ve çevre profili.
    /// Menü: DiceSiege → Build Storm Giant Layouts (tekrar çalıştırılabilir; prefab'lar baştan kurulur, GUID'ler korunur).
    /// Seviyeler CampaignBuilder'da. Koridorlar WindLane (yerel Z rüzgârın yönü); Adım 1 ölçümü: 12 m/sn²'lik yan rüzgâr
    /// Wild 0.6 atışı durmada 2.6 m, 0.9'u 3.5 m saptırıyor, Steady'yi 0.2 m; şerit boyunca arka rüzgâr Wild 0.6'yı arka duvara
    /// kadar götürüyor → tanıtım ve nefes düzenlerinde ivme düşük. Ani hamle yalnız Tempest'te (plan: L39).
    /// Direkler yalnız zarı etkiler (düşman şeridinin dışında, K3); görseli Adım 5'te (model varsa o, yoksa gri kutu).
    /// Adım 5: kendi çevresi (menü: DiceSiege → Build Storm Giant Environment; FrostMoonEnvBuilder'ın yardımcılarıyla):
    /// zemin T_PlanetFloor_StormGiant (koyu fırtına mavisi kaya, rüzgârın oyduğu sığ oluklar; ışıyan yok: sahadaki tek açık,
    /// hareketli çizgiler koridorlarınki), duvar dışı rüzgârın oyduğu kaya kuleleri + kayalar + kum yığıntıları + ucu
    /// ışıyan paratonerler (Surface_StormGiant, Blender), duvar dışında rüzgârla savrulan zerreler (parçacık; oyun alanının
    /// üstünde değil: koridorların okları karışmasın), Tempest'in direkleri StormPylon (Blender; collider'lar aynı). Işık ve
    /// ortam Env_StormGiant'ta (Adım 2). Karakola örtü (kar / kül / toz gibi) yok.
    /// </summary>
    public static class StormBuilder
    {
        private const string LayoutDir = "Assets/_Project/Prefabs/Environment/Layouts";
        private const string LineMat = "Assets/_Project/Materials/VFX/M_FxLine.mat";
        private const string BlockMat = "Assets/_Project/Materials/Palette/M_Env_Block.mat";
        private const string PaletteMat = "Assets/_Project/Materials/Palette/M_Palette.mat";
        private const string BlockPhysics = "Assets/_Project/Materials/PM_Arena.physicMaterial";
        internal const string PylonFbx = "Assets/_Project/Models/Environment/Props/Storm/StormPylon.fbx";

        // Adım 5: çevre
        private const string HomePrefab = "Assets/_Project/Prefabs/Environment/Environment_HomeMoon.prefab";
        private const string StormPrefab = "Assets/_Project/Prefabs/Environment/Environment_StormGiant.prefab";
        private const string MatDir = "Assets/_Project/Materials/Planets/StormGiant";
        private const string ModelDir = "Assets/_Project/Models/Environment/Planets/StormGiant";
        private const string FloorTex = MatDir + "/T_PlanetFloor_StormGiant.png";
        private const string SurfaceFbx = ModelDir + "/Surface_StormGiant.fbx";
        private const string DebrisMat = "Assets/_Project/Materials/VFX/M_Fx_Dot_Add.mat";
        /// <summary>Duvar dışı arazi: Gunmetal 4 (koyu serin gri).</summary>
        private static readonly Vector2 GroundUV = FrostMoonEnvBuilder.Swatch(1, 4);

        private struct Lane
        {
            public float x, z, yaw, width, length, accel;
            public bool gust;
            public float offset;
            public Lane(float x, float z, float yaw, float width, float length, float accel, bool gust = false, float offset = 0f)
            {
                this.x = x; this.z = z; this.yaw = yaw; this.width = width; this.length = length; this.accel = accel;
                this.gust = gust; this.offset = offset;
            }
        }

        /// <summary>Alanı enine kesen koridor (rüzgâr +x: yaw 90, −x: yaw −90); depth: z boyunca kalınlığı.</summary>
        private static Lane Cross(float z, float depth, float accel, bool toRight, bool gust = false, float offset = 0f) =>
            new Lane(0f, z, toRight ? 90f : -90f, depth, 10f, accel, gust, offset);

        [MenuItem("DiceSiege/Build Storm Giant Layouts")]
        public static void BuildLayouts()
        {
            var log = new System.Text.StringBuilder("[STORM] ");
            // Breeze: ortada tek, zayıf, enine koridor (L33 kural tanıtımı ve açık seviyeler)
            Make("Layout_Storm_Breeze", new[] { Cross(11f, 4f, 8f, true) }, null, log);
            // Crosswinds: iki koridor, ters yönlerde
            Make("Layout_Storm_Crosswinds", new[] { Cross(7f, 3.5f, 11f, true), Cross(14.5f, 3.5f, 11f, false) }, null, log);
            // Tailwind: şerit boyunca kapıya doğru esen koridor (zarı uzatır; nefes). Ölçüm: 12'de Wild 0.6 arka duvara → 6
            Make("Layout_Storm_Tailwind", new[] { new Lane(0f, 11f, 0f, 3.4f, 16f, 6f) }, null, log);
            // Tempest: üç koridor, ortadaki ani hamleli; yanlarda fırtına direkleri (şerit ±3.3)
            Make("Layout_Storm_Tempest",
                new[] { Cross(6f, 3f, 10f, true), Cross(11.5f, 3f, 11f, false, true, 0f), Cross(17f, 3f, 10f, true) },
                new[]
                {
                    new Vector3(-4.3f, 0f, 4f), new Vector3(4.3f, 0f, 4f), new Vector3(-4.3f, 0f, 9f), new Vector3(4.3f, 0f, 9f),
                    new Vector3(-4.3f, 0f, 14.5f), new Vector3(4.3f, 0f, 14.5f),
                }, log);

            // geçici çevre profili (Adım 5'te kendi prefab'ı): Home Moon'un çevresi, soğuk fırtına ışığı
            string envPath = "Assets/_Project/Data/Environments/Env_StormGiant.asset";
            if (AssetDatabase.LoadAssetAtPath<ArenaEnvironment>(envPath) == null)
                AssetDatabase.CopyAsset("Assets/_Project/Data/Environments/Env_HomeMoon.asset", envPath);
            var env = AssetDatabase.LoadAssetAtPath<ArenaEnvironment>(envPath);
            if (env != null && env.prefab != null && env.prefab.name == "Environment_HomeMoon")
            {
                env.lightColor = new Color(0.82f, 0.88f, 1f);
                env.lightIntensity = 0.95f;
                env.ambientColor = new Color(0.16f, 0.19f, 0.27f);
                env.cameraBackground = new Color(0.03f, 0.04f, 0.08f);
                EditorUtility.SetDirty(env);
            }
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        [MenuItem("DiceSiege/Build Storm Giant Environment")]
        public static void BuildEnvironment()
        {
            FrostMoonEnvBuilder.EnsureFolder("Assets/_Project/Materials/Planets", "StormGiant");
            FrostMoonEnvBuilder.EnsureFolder("Assets/_Project/Models/Environment/Planets", "StormGiant");
            var log = new System.Text.StringBuilder("[STORM ENV] ");

            // içe aktarma ayarları (Home Moon'unkiler)
            FrostMoonEnvBuilder.CopyTextureImporter("Assets/_Project/Materials/Planets/HomeMoon/T_PlanetFloor_HomeMoon.png", FloorTex);
            const string homeSurface = "Assets/_Project/Models/Environment/Planets/HomeMoon/Surface_HomeMoon.fbx";
            FrostMoonEnvBuilder.CopyModelImporter(homeSurface, SurfaceFbx);
            FrostMoonEnvBuilder.CopyModelImporter(homeSurface, PylonFbx);

            // malzemeler
            var floorMat = FrostMoonEnvBuilder.CopyMaterial("Assets/_Project/Materials/Planets/HomeMoon/M_PlanetFloor_HomeMoon.mat",
                                                            MatDir + "/M_PlanetFloor_StormGiant.mat");
            floorMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FloorTex));
            floorMat.SetFloat("_GlowIntensity", 1f);   // dokuda ışıyan yok (alfa 0)
            EditorUtility.SetDirty(floorMat);
            var groundMat = FrostMoonEnvBuilder.CopyMaterial("Assets/_Project/Materials/Planets/HomeMoon/M_Ground_HomeMoon.mat",
                                                             MatDir + "/M_Ground_StormGiant.mat");
            groundMat.SetVector("_SwatchUV", new Vector4(GroundUV.x, GroundUV.y, 1f, 0f));
            EditorUtility.SetDirty(groundMat);
            var rockMat = FrostMoonEnvBuilder.CopyMaterial(PaletteMat, MatDir + "/M_Palette_StormRock.mat");
            rockMat.SetTexture("_DetailMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Materials/Planets/HomeMoon/T_Detail_Regolith.png"));
            rockMat.SetFloat("_DetailScale", 6f);
            rockMat.SetFloat("_DetailStrength", 0.45f);
            rockMat.SetFloat("_GlowIntensity", 1f);
            EditorUtility.SetDirty(rockMat);

            // prefab: Home Moon'unkinin kopyası, sonra değişiklikler
            if (AssetDatabase.LoadAssetAtPath<GameObject>(StormPrefab) == null) AssetDatabase.CopyAsset(HomePrefab, StormPrefab);
            var root = PrefabUtility.LoadPrefabContents(StormPrefab);
            try
            {
                root.name = "Environment_StormGiant";
                FrostMoonEnvBuilder.SetMat(root, "PlanetFloor", floorMat);
                FrostMoonEnvBuilder.SetMat(root, "Env_HomeMoon01/Env_Ground", groundMat);
                var surf = root.transform.Find("Surface_HomeMoon") ?? root.transform.Find("Surface_StormGiant");
                var surfMesh = FrostMoonEnvBuilder.FirstMesh(SurfaceFbx);
                if (surf != null && surfMesh != null)
                {
                    surf.name = "Surface_StormGiant";
                    surf.GetComponent<MeshFilter>().sharedMesh = surfMesh;
                    surf.GetComponent<MeshRenderer>().sharedMaterial = rockMat;
                    log.Append("surface ").Append(surfMesh.triangles.Length / 3).Append(" tris; ");
                }
                var old = root.transform.Find("StormDebris");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var debris = new GameObject("StormDebris");
                debris.transform.SetParent(root.transform, false);
                // duvar dışı: üst bant (kapının arkası) ve iki yan şerit
                Debris(debris.transform, "Top", new Vector3(0f, 0.4f, 29.5f), new Vector3(22f, 0.6f, 8f), 14f);
                Debris(debris.transform, "Left", new Vector3(-9.4f, 0.4f, 11f), new Vector3(4.2f, 0.6f, 24f), 8f);
                Debris(debris.transform, "Right", new Vector3(9.4f, 0.4f, 11f), new Vector3(4.2f, 0.6f, 24f), 8f);
                PrefabUtility.SaveAsPrefabAsset(root, StormPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            var env = AssetDatabase.LoadAssetAtPath<ArenaEnvironment>("Assets/_Project/Data/Environments/Env_StormGiant.asset");
            if (env != null)
            {
                env.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StormPrefab);
                EditorUtility.SetDirty(env);
            }
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());

            // düzenler: direkler modelle yeniden
            BuildLayouts();
        }

        /// <summary>Rüzgârla savrulan zerreler: hızlı, yatay, uzatılmış soluk noktalar (duvar dışında; üst üste binmesin diye seyrek).</summary>
        private static void Debris(Transform parent, string name, Vector3 pos, Vector3 box, float rate)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startColor = new Color(0.82f, 0.9f, 1f, 0.55f);
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission;
            em.rateOverTime = rate;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = box;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(3f, 5.5f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.25f);
            vel.z = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);   // rüzgâr çapraz (zeminin oyukları gibi)
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.85f, 1f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.15f), new GradientAlphaKey(0.6f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(DebrisMat);
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.08f;
            r.lengthScale = 2f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private static void Make(string name, Lane[] lanes, Vector3[] pylons, System.Text.StringBuilder log)
        {
            string path = LayoutDir + "/" + name + ".prefab";
            var root = new GameObject(name);
            try
            {
                var line = AssetDatabase.LoadAssetAtPath<Material>(LineMat);
                for (int i = 0; i < lanes.Length; i++)
                {
                    var l = lanes[i];
                    var go = new GameObject("Wind_" + (i + 1));
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = new Vector3(l.x, 0f, l.z);
                    go.transform.localRotation = Quaternion.Euler(0f, l.yaw, 0f);
                    var w = go.AddComponent<WindLane>();
                    w.Configure(new Vector2(l.width, l.length), l.accel, line);
                    w.SetGust(l.gust, 3f, 1f, 2f, l.offset);
                }
                if (pylons != null)
                {
                    // Adım 5: Blender'daki fırtına direği (varsa); yoksa gri kutu
                    var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                    var model = FrostMoonEnvBuilder.FirstMesh(PylonFbx);
                    var block = AssetDatabase.LoadAssetAtPath<Material>(BlockMat);
                    var palette = AssetDatabase.LoadAssetAtPath<Material>(PaletteMat);
                    var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(BlockPhysics);
                    for (int i = 0; i < pylons.Length; i++)
                    {
                        var p = pylons[i];
                        var go = new GameObject("Pylon_" + (p.x < 0 ? "L" : "R") + Mathf.RoundToInt(p.z));
                        go.transform.SetParent(root.transform, false);
                        go.transform.localPosition = new Vector3(p.x, 0.8f, p.z);
                        go.transform.localScale = new Vector3(0.6f, 1.6f, 0.6f);
                        go.AddComponent<MeshFilter>().sharedMesh = model != null ? model : cube;
                        go.AddComponent<BoxCollider>().sharedMaterial = pm;
                        go.AddComponent<MeshRenderer>().sharedMaterial = model != null && palette != null ? palette : block;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                log.Append(name).Append(" (").Append(lanes.Length).Append(" lanes, ").Append(pylons != null ? pylons.Length : 0).Append(" pylons) ");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
