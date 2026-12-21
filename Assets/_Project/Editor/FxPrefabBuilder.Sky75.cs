using DiceSiege.Core;
using DiceSiege.Data;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 75 (2.0, Design Session #3, efektler 2. tur): gökten gelen vuruşların görselleri, oyunun efekt hattında (22 · K1 "A · Engine
    /// projeksiyonu": sert kenarlı dokular, katkılı parlama, kısa ve vurucu). Geliştirici: "Efektleri oyunun görsel pipelineına uydur …
    /// farklı bir oyundaymış gibi görünmesin" · "çok daha güçlü hissettirelim". Dokular Tools/ArtPipeline/fx_sprites_75.py.
    /// Menü: DiceSiege → Build FX (75 sky). Yalnız bu dosyadaki varlıkları kurar / günceller (GUID korunur):
    ///   malzemeler M_Fx_Beam_Add, M_Fx_CutRing_Add, M_Fx_Burst_Add, M_Fx_Scorch_Alpha, M_Fx_Ember_Add (SkyStrikes'ın ışın, halka, iz);
    ///   FX_SkyImpact (orta: yere yatık yıldız parlaması + dikey çakma + kıymıklar + altıgen kıvılcım + halka),
    ///   FX_SkyImpactBig (büyük kademe: daha büyük, ikinci halka, yükselen ısı sütunu),
    ///   FX_RockRain (Eruption: lavdan fırlayan taşlar geri yağar, düştükleri yerde kor).
    /// Tarifler: Fx_SkyImpact, Fx_SkyImpact_Big, Fx_Eruption_Rain (ses ve sarsıntı yalnız ilk kurulumda; sonra varlıkta).
    /// </summary>
    public static partial class FxPrefabBuilder
    {
        [MenuItem("DiceSiege/Build FX (75 sky)")]
        public static void BuildSky75()
        {
            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);
            EnsureFolder(CueDir);
            SetupTextures();
            BuildMaterials();

            var burst = TexMat("M_Fx_Burst_Add", "Burst", true);
            var ring = TexMat("M_Fx_CutRing_Add", "CutRing", true);
            var scorch = TexMat("M_Fx_Scorch_Alpha", "Scorch", false);
            if (scorch != null) { scorch.renderQueue = 2960; EditorUtility.SetDirty(scorch); }   // zeminde, öteki saydamların altında
            TexMat("M_Fx_Ember_Add", "Ember", true);
            BeamMaterial();
            _dotAlpha = Mat("M_Fx_Dot_Alpha", "Dot", false);
            _burst75 = burst;
            _ring75 = ring;

            var impact = SavePrefab("FX_SkyImpact", r => BuildSkyImpact(r, 0));
            var impactMid = SavePrefab("FX_SkyImpactMid", r => BuildSkyImpact(r, 1));   // 75 (1.8, kademeli A)
            var impactBig = SavePrefab("FX_SkyImpactBig", r => BuildSkyImpact(r, 2));
            var rain = SavePrefab("FX_RockRain", BuildRockRain);

            Cue("Fx_SkyImpact", impact, FxScale.Radius, 1f, 0.05f, false, 1f, SfxId.None, 0.7f, 0.95f, 1.1f, 0f);
            Cue("Fx_SkyImpact_Mid", impactMid, FxScale.Radius, 1f, 0.05f, false, 1f, SfxId.None, 0.75f, 0.92f, 1.08f, 0f);
            Cue("Fx_SkyImpact_Big", impactBig, FxScale.Radius, 1f, 0.05f, false, 1f, SfxId.None, 0.8f, 0.9f, 1.05f, 0f);
            Cue("Fx_Eruption_Rain", rain, FxScale.Radius, 1f, 0f, false, 1f, SfxId.None, 0.6f, 0.9f, 1.1f, 0f);
            AssetDatabase.SaveAssets();
            Debug.Log("[FX] 75 sky: materials + FX_SkyImpact, FX_SkyImpactMid, FX_SkyImpactBig, FX_RockRain");
        }

        private static Material _burst75, _ring75;

        // ışın şeridi: u boyunca döşenir (doku kayar → akış), v kenarları kesik
        private static Material BeamMaterial()
        {
            string tp = TexDir + "/T_Fx_Beam.png";
            var ti = AssetImporter.GetAtPath(tp) as TextureImporter;
            if (ti == null) { Debug.LogError("[FX] missing texture " + tp); return null; }
            if (!ti.alphaIsTransparency || ti.wrapModeU != TextureWrapMode.Repeat || ti.wrapModeV != TextureWrapMode.Clamp)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.sRGBTexture = true;
                ti.SaveAndReimport();
            }
            return Mat("M_Fx_Beam_Add", "Beam", true);
        }

        // 1 m yarıçap için. tier (75, 1.8 · kademeli A): 0 küçük (Shield, Twin, Bomba inişi: kısa), 1 orta (Cryo Nova, Shockwave,
        // Vortex, Levitate, Turret: + gecikmeli duman ve süzülen korlar, ~1 sn), 2 büyük (Plasma, Chain Lightning, Fusion Bomb,
        // Overdrive'ın kinetik vuruşu: + ikinci halka, ısı, uzun duman ve kor, ~1,5–2 sn). Darbe anı her kademede aynı ve kısa;
        // yalnız "sonrası" uzar (araştırma: Riot / realtimevfx: patlama ile kor arasında kısa nefes, sık efekt kısa, büyük an uzun).
        private static ParticleSystem BuildSkyImpact(GameObject root, int tier)
        {
            bool big = tier >= 2;
            float k = big ? 1.35f : 1f;
            // kök: yere yatık yıldız parlaması (hızlı büyür, söner)
            var star = Sys(root.transform, "Star", _burst75, 1, 0.2f * k, 0.24f * k, 0f, 0f, 3.0f * k, 3.4f * k);
            Flat(star);
            Offset(star, 0.06f);
            RandomRotation(star);
            SizeOverLife(star, 0.45f, 1.25f);
            Fade(star);

            // dikey çakma: beyaz, kısa (yüz renginden bağımsız çekirdek)
            var flash = Sys(root.transform, "Flash_NoTint", _soft, 1, 0.1f, 0.12f, 0f, 0f, 2.4f * k, 2.6f * k);
            Offset(flash, 0.7f);
            SizeOverLife(flash, 1f, 0.3f);
            Fade(flash);
            var fm = flash.main;
            fm.startColor = new Color(1f, 1f, 1f, 0.9f);

            // kıymıklar: yukarı ve dışa, uzayan (Stretch), yerçekimiyle düşer
            var shards = Sys(root.transform, "Shards", _shard, big ? 18 : 12, big ? 0.4f : 0.26f, big ? 0.8f : 0.48f, 6f * k, 11f * k, 0.22f, 0.36f);
            Shape(shards, ParticleSystemShapeType.Hemisphere, 0.25f, new Vector3(-90f, 0f, 0f));
            Stretch(shards, 0.06f, 1.6f);
            Gravity(shards, 1.6f);
            Offset(shards, 0.1f);
            Fade(shards);

            // altıgen kıvılcım: beyaz uçlu küçük parçalar
            var sparks = Sys(root.transform, "Sparks_NoTint", _dot, big ? 14 : 9, big ? 0.5f : 0.3f, big ? 1.0f : 0.6f, 3f * k, 7f * k, 0.07f, 0.13f);
            Shape(sparks, ParticleSystemShapeType.Hemisphere, 0.3f, new Vector3(-90f, 0f, 0f));
            Gravity(sparks, 2.2f);
            Offset(sparks, 0.15f);
            Fade(sparks);
            var sm = sparks.main;
            sm.startColor = new Color(1f, 0.95f, 0.85f, 1f);

            // kesik halka: yerde dışa açılır
            var cut = Sys(root.transform, "CutRing", _ring75, 1, 0.32f, 0.36f, 0f, 0f, 1.6f * k, 1.6f * k);
            Flat(cut);
            Offset(cut, 0.05f);
            RandomRotation(cut);
            SizeOverLife(cut, 0.5f, 1.9f);
            Fade(cut);

            if (big)
            {
                // ikinci halka (gecikmeli, daha geniş) + yükselen ısı sütunu (petek hücreleri)
                var ring2 = Sys(root.transform, "Ring2", _ring, 1, 0.58f, 0.62f, 0f, 0f, 2.2f, 2.2f);
                Flat(ring2);
                Offset(ring2, 0.04f);
                var em = ring2.emission;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.08f, (short)1) });
                SizeOverLife(ring2, 0.4f, 2.4f);
                Fade(ring2);

                var heat = Sys(root.transform, "Heat", _smoke, 7, 1.0f, 1.4f, 1.6f, 3f, 0.35f, 0.6f);
                Shape(heat, ParticleSystemShapeType.Circle, 0.35f, new Vector3(-90f, 0f, 0f));
                var hm = heat.main;
                hm.startSpeed = 0f;
                var vel = heat.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.y = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                RandomRotation(heat);
                SizeOverLife(heat, 1f, 0.4f);
                Fade(heat);
            }

            if (tier >= 1)
            {
                // 75 (1.8): sonrası. Darbeden 0,1 sn sonra (kısa nefes) yavaş yükselen gri duman + süzülen korlar (yüz renginde)
                var smoke = Sys(root.transform, "Smoke_NoTint", _smoke, big ? 8 : 5, big ? 1.5f : 0.8f, big ? 2.0f : 1.2f, 0.3f, 0.9f,
                                big ? 1.2f : 0.8f, big ? 1.9f : 1.3f);
                Shape(smoke, ParticleSystemShapeType.Circle, 0.5f, new Vector3(-90f, 0f, 0f));
                Offset(smoke, 0.25f);
                var smv = smoke.velocityOverLifetime;
                smv.enabled = true;
                smv.space = ParticleSystemSimulationSpace.Local;
                smv.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                smv.y = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
                smv.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                RandomRotation(smoke);
                SizeOverLife(smoke, 0.6f, 1.6f);
                Fade(smoke);
                var smm = smoke.main;
                smm.startColor = new Color(0.34f, 0.32f, 0.36f, 0.5f);
                smm.duration = 0.3f;
                var sme = smoke.emission;
                sme.SetBursts(new[] { new ParticleSystem.Burst(0.1f, (short)(big ? 8 : 5)) });

                var embers = Sys(root.transform, "Embers", _dot, big ? 10 : 6, big ? 1.0f : 0.6f, big ? 1.6f : 1.0f, 0.5f, 1.5f, 0.06f, 0.1f);
                Shape(embers, ParticleSystemShapeType.Hemisphere, 0.4f, new Vector3(-90f, 0f, 0f));
                Gravity(embers, -0.15f);   // hafifçe yukarı süzülür
                Offset(embers, 0.2f);
                Fade(embers);
                var ebm = embers.main;
                ebm.duration = 0.3f;
                var ebe = embers.emission;
                ebe.SetBursts(new[] { new ParticleSystem.Burst(0.12f, (short)(big ? 10 : 6)) });
            }
            return star;
        }

        // Eruption: lavdan fırlayan taşlar geri yağar (1 m yarıçap). Taşlar koyu (renksiz), kor izleri yüz renginde,
        // düştükleri yerde küçük halkalar. Taşlar 4,5 m'den yerçekimiyle ~0,6 sn'de yere iner.
        private static ParticleSystem BuildRockRain(GameObject root)
        {
            var rocks = Sys(root.transform, "Rocks_NoTint", _dotAlpha != null ? _dotAlpha : _dot, 0, 0.6f, 0.66f, 0f, 0.4f, 0.16f, 0.3f);
            Shape(rocks, ParticleSystemShapeType.Circle, 1.1f, new Vector3(-90f, 0f, 0f));
            Offset(rocks, 4.5f);
            Gravity(rocks, 2.6f);
            RandomRotation(rocks);
            var rem = rocks.emission;
            rem.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)5), new ParticleSystem.Burst(0.14f, (short)5), new ParticleSystem.Burst(0.3f, (short)4) });
            var rm = rocks.main;
            rm.startColor = new Color(0.16f, 0.13f, 0.14f, 1f);
            rm.maxParticles = 30;

            var trails = Sys(root.transform, "Trails", _shard, 0, 0.6f, 0.66f, 0f, 0.4f, 0.16f, 0.24f);
            Shape(trails, ParticleSystemShapeType.Circle, 1.1f, new Vector3(-90f, 0f, 0f));
            Offset(trails, 4.6f);
            Gravity(trails, 2.6f);
            Stretch(trails, 0.09f, 1.2f);
            var tem = trails.emission;
            tem.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)5), new ParticleSystem.Burst(0.14f, (short)5), new ParticleSystem.Burst(0.3f, (short)4) });
            var tm = trails.main;
            tm.maxParticles = 30;

            var puffs = Sys(root.transform, "Puffs", _ring, 0, 0.26f, 0.32f, 0f, 0f, 0.5f, 0.7f);
            Shape(puffs, ParticleSystemShapeType.Circle, 1.1f, new Vector3(-90f, 0f, 0f));
            Flat(puffs);
            Offset(puffs, 0.05f);
            var pem = puffs.emission;
            pem.SetBursts(new[] { new ParticleSystem.Burst(0.6f, (short)5), new ParticleSystem.Burst(0.74f, (short)5), new ParticleSystem.Burst(0.9f, (short)4) });
            var pm = puffs.main;
            pm.startSpeed = 0f;
            pm.duration = 1f;
            pm.maxParticles = 30;
            SizeOverLife(puffs, 0.4f, 1.4f);
            Fade(puffs);
            var rmain = rocks.main;
            rmain.duration = 1f;
            var tmain = trails.main;
            tmain.duration = 1f;
            return rocks;
        }
    }
}
