using System.Collections.Generic;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Data.Items;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// Kampanya varlıklarını koddan kurar / günceller (24, Design Session #24): Campaign, Planet_HomeMoon, Home Moon'un 8 seviyesi.
    /// Menü: DiceSiege → Build Campaign. Tekrar çalıştırılabilir (aynı varlıkların üstüne yazar; kimlikler sabit, kayıt bozulmaz).
    /// İçerik LOG 24'teki tablo: seviye başına bölüm sayısı (Karar 3), özellik (Karar 4), zorluk değeri ("az az zorlaşsın"),
    /// tanıtılan düşman, açılan yüz / eşya / Supply Drop (Karar 8), Level 4 elit, Level 8 boss (Karar 5; geçici boss Adım 4'te).
    /// Dalga bütçeleri 12'deki Arena 1 şablonundan (3 × 3: 25 / 40 / 70 · 55 / 80 / 130 · 100 / 140 / 230), seviyenin zorluk
    /// değeriyle çarpılır (WaveSpawner). Sayılar cila aşamasında.
    /// 25 (Design Session #25): Frost Moon (Level 9–16; buz yamaları ve alan düzenleri `Prefabs/Environment/Layouts/Layout_Frost_*`,
    /// bir kez koddan kuruldu, burada yalnız atanır). Açılımlar K5'e göre yeniden dağıtıldı: Home Moon'da 4 yüz + 2 eşya; Acid Cloud,
    /// Twin, Blank Spark, Lucky Echo geçici olarak Frost Moon'un sonunda (sonraki gezegenler gelince oraya).
    /// 25 (Adım 3–4, 6): Frost Moon kadroları yerli Shardback (Level 10'dan) ve varyant Frost Infantry (Level 14'ten) ile;
    /// Level 9 Glacier yüzünü açar; Level 16'nın boss'u geçici buz renkli kopya (Boss_FrostMoon).
    /// 25 (Volcanic World): Level 17–24; lav bacaları düzenlerde (`Layout_Volcanic_*`, VolcanicBuilder), yerli Magma Hound (L18),
    /// varyant Molten Raider (L22), Eruption yüzü (L17), Acid Cloud Frost Moon'dan buraya (L19), geçici boss Boss_VolcanicWorld.
    /// 25 (Crystal Rock): Level 25–32; düşük yerçekimi gezegenin fiziğinde (PlanetConfig: zar yerçekimi ×0.5, atış hızı ×0.8,
    /// savrulma ×1.3; PlanetPhysics), kristal düzenleri (`Layout_Crystal_*`, CrystalBuilder), yerli Prism Warden (L26), varyant
    /// Crystal Infantry (L30), Levitate yüzü (L25), Twin Frost Moon L15'ten buraya (L27), Lucky Echo L16'dan buraya (L29),
    /// geçici boss Boss_CrystalRock. Yeni varlıklar henüz yoksa (adım adım) seviyeler onlarsız kurulur.
    /// 25 (Storm Giant): Level 33–40, MVP'nin son gezegeni; rüzgâr koridorları düzenlerde (`Layout_Storm_*`, StormBuilder,
    /// WindLane), yerli Gale Walker (L34), varyant Storm Courier (L38), Gale yüzü (L33), Blank Spark Frost Moon L16'dan buraya
    /// (L35), geçici boss Boss_StormGiant.
    /// 27 (Zorluk + Denge, Adım 6–7): gezegen başına tempo (LevelFlow) ve can tablosu (PlanetConfig.enemyHp, boss dahil), seviye
    /// başına hız ve can çarpanı (LevelSpeed / LevelHp, testere dişi), Level 3'ten seviye içi rampa (Ramp); 2 zarlı Level 3 ve 5'te
    /// elit tank yerine Elite Infantry. Değerler toplu bot ölçümüyle (BotBatchRunner, LOG 27).
    /// 51 (Adım 8): 40 seviyenin hedef eğri ayarları (ve 48'in L2 / L10'u) Balance51'de; Build() onları rampadan sonra uygular.
    /// 38 (temizlik notu): yukarıdaki "geçici boss" notları 25'ten kalma; 26'dan beri Boss_* varlıkları gerçek boss'lar (Scrap Golem,
    /// Glacier Maw, Cinder Colossus, Prism Titan, The Gambler; kendi prefab'ları). Eski renkli kopyalar (Enemy_Boss_<Gezegen>.prefab)
    /// hiçbir yerde kullanılmıyor.
    /// </summary>
    public static class CampaignBuilder
    {
        private const string DataRoot = "Assets/_Project/Data";
        private const string CampaignDir = DataRoot + "/Campaign";
        private const string LevelDir = DataRoot + "/Levels/HomeMoon";
        private const string FrostDir = DataRoot + "/Levels/FrostMoon";
        private const string VolcanicDir = DataRoot + "/Levels/VolcanicWorld";
        private const string CrystalDir = DataRoot + "/Levels/CrystalRock";
        private const string StormDir = DataRoot + "/Levels/StormGiant";
        private const string LayoutDir = "Assets/_Project/Prefabs/Environment/Layouts";

        // ------------------------------------------------------------------ 27: zorluk ayarı (Adım 6–7, toplu bot ölçümüyle)
        // Ölçüm: orta bot + beklenen oyuncu (BotProfiles), seviye başına 3 koşu (Temp/BotRuns). Bulgular (LOG 27, Adım 6): bütçe
        // yalnız dalgayı uzatır; baskıyı tempo (grup boyu / aralığı) ve hız yaratır; can tek başına neredeyse etkisiz (zar öndeki
        // düşmanı geri iter, yüzlerin alan hasarı eritir). Geliştirici (04.10.2026): K8 "Hız erken başlasın".

        /// <summary>Seviye başına düşman hızı çarpanı (LevelConfig.enemySpeedScale), Level 1–40. Testere dişi (K3).</summary>
        private static readonly float[] LevelSpeed =
        {
            1f, 1f, 1.05f, 1.15f, 1.05f, 1.25f, 1.3f, 1.2f,          // Home Moon (düzeltme turu: hepsi 2 zar; L3 1.15 → 1.05)
            1.2f, 1.5f, 1.6f, 1.45f, 1.3f, 1.25f, 1.75f, 1.4f,        // Frost Moon (3 zar)
            1.3f, 1.4f, 1.55f, 1.7f, 1.4f, 1.65f, 2.05f, 1.8f,        // Volcanic World (4 zar, çarpma 15)
            1.4f, 1.85f, 1.6f, 1.9f, 1.55f, 1.7f, 2.0f, 1.85f,        // Crystal Rock (4 zar, çarpma 20, savrulma ×1.3)
            1.4f, 1.45f, 1.5f, 1.7f, 1.35f, 1.45f, 1.65f, 1.5f        // Storm Giant
        };

        // 41 (09.10.2026, denge turu): seviye seviye botlarla kuruldu (eskiden hepsi 1). Değerler LOG 41, Adım 8.
        /// <summary>Seviye başına düşman canı çarpanı (LevelConfig.enemyHpScale; gezegenin can tablosunun üstüne), Level 1–40.</summary>
        private static readonly float[] LevelHp =
        {
            1f, 1f, 0.6f, 0.7f, 1.2f, 0.7f, 0.8f, 0.85f,   // Home Moon
            1.2f, 0.9f, 1f, 0.75f, 1.4f, 0.85f, 0.95f, 1f,   // Frost Moon
            1.3f, 1.1f, 1.05f, 0.9f, 0.95f, 1f, 1.1f, 1f,   // Volcanic World
            1.6f, 1.4f, 1.8f, 1.35f, 1.75f, 1.65f, 1.6f, 2f,   // Crystal Rock
            2f, 1.85f, 1.5f, 2.05f, 2f, 2.05f, 2.2f, 1.6f   // Storm Giant
        };

        /// <summary>
        /// Seviye içi rampa: bölüm başına dalga bütçesi ve grup büyüklüğü çarpanı. Oyuncu seviye içinde draft'la çok güçleniyor
        /// (dolum %35 / 65 / 90): rampasız tehlike ilk bölümde, son dalgalar kolaydı. Level 1–2'de yok.
        /// </summary>
        // düzeltme turu (E): son bölüm yumuşadı (eski 1.45 / 1.8): Orta botun kayıplarının çoğu Core %85–100'ken son dalgada geliyordu
        private static readonly float[] RampBudget = { 1f, 1.15f, 1.3f }, RampGroup = { 1f, 1.25f, 1.6f };

        // ------------------------------------------------------------------ 27 düzeltme turu (geliştiricinin L11 testinden sonra)
        // Ölçüm: insana yakın bot (Casual = "Orta", geliştiricinin L11 sonucuyla kalibre) + beklenen oyuncu; zarlar boss ödülü
        // (3. zar L16, 4. zar L32). Hedef K2 (Orta): tanıtım / nefes %90+, normal %70–80, elit %50–60, boss ilk denemede %35–50.

        /// <summary>
        /// Gezegen başına eklenen hızın oranı: hız = 1 + (LevelSpeed − 1) × oran. Dişin şekli kalır, boyu küçülür
        /// (Home Moon, Frost Moon, Volcanic World, Crystal Rock, Storm Giant).
        /// </summary>
        private static readonly float[] PlanetSpeedGain = { 0.6f, 0.4f, 0.3f, 0.15f, 0.2f };

        /// <summary>
        /// 27 (geliştiricinin testi: "level arttıkça hızlanmalılar belli oranda"): gezegenin taban hız çarpanı. Düzeltme turunda
        /// Crystal / Storm hızla kolaylaştırılmıştı, son iki gezegen Frost'tan yavaştı. Gezegen ortalamaları ~1.08 / 1.13 / 1.19 /
        /// 1.25 / 1.31 (her gezegende ~+%5); Crystal ve Storm'un zorluğu tempoyla dengelendi (ölçülmedi, geliştiricinin testi).
        /// </summary>
        private static readonly float[] PlanetSpeedBase = { 1f, 0.97f, 1f, 1.14f, 1.19f };

        /// <summary>
        /// 28 (Design Session #28, K5): gezegenin kristal çarpanı (seviye ödülü + yıldız sandıkları). Market katmanı gezegenle
        /// pahalanıyor (zar sayısı da 2 → 3 → 4); ana yol katmanın ~%75'ini karşılasın (EconomySimulator "Market path").
        /// </summary>
        private static readonly float[] PlanetCrystalScale = { 1f, 1.05f, 1.3f, 1.3f, 1.55f };

        /// <summary>Seviye içi hız rampası (bölüm başına; WaveRecipe.speedScale): ilk bölüm zarlar boşken yavaş, son bölüm tam.</summary>
        private static readonly float[] RampSpeed = { 0.85f, 0.93f, 1f };

        private static LevelFlow Flow(float intervalMin, float intervalMax, int sizeMin, int sizeMax) =>
            new LevelFlow { groupIntervalMin = intervalMin, groupIntervalMax = intervalMax, groupSizeMin = sizeMin, groupSizeMax = sizeMax };

        /// <summary>Gezegenin can tablosu (düşman, can, …); boş düşman atlanır.</summary>
        private static EnemyHpOverride[] Hp(params object[] pairs)
        {
            var list = new List<EnemyHpOverride>();
            for (int i = 0; i + 1 < pairs.Length; i += 2)
                if (pairs[i] is EnemyConfig e && e != null) list.Add(new EnemyHpOverride { enemy = e, hp = System.Convert.ToSingle(pairs[i + 1]) });
            return list.ToArray();
        }

        /// <summary>Seviyenin kampanyadaki gezegeni (sırası); yoksa −1.</summary>
        private static int PlanetIndexOf(CampaignConfig c, LevelConfig lv)
        {
            if (c == null || c.planets == null) return -1;
            for (int p = 0; p < c.planets.Length; p++) if (c.planets[p] != null && c.planets[p].IndexOf(lv) >= 0) return p;
            return -1;
        }

        /// <summary>Seviyenin dalgalarına rampayı uygular (bütçe ve grup boss dalgası hariç; hız rampası bütün dalgalara).</summary>
        private static void Ramp(LevelConfig l)
        {
            if (l == null || l.sections == null) return;
            for (int s = 0; s < l.sections.Length; s++)
            {
                int k = Mathf.Min(s, RampBudget.Length - 1);
                foreach (var w in l.sections[s].waves)
                {
                    if (w == null || w.kind == WaveKind.Boss) continue;
                    w.budget = Mathf.Round(w.budget * RampBudget[k]);
                    w.groupScale *= RampGroup[k];
                }
                foreach (var w in l.sections[s].waves) if (w != null) w.speedScale = RampSpeed[Mathf.Min(s, RampSpeed.Length - 1)];   // 27 düzeltme turu
            }
        }

        [MenuItem("DiceSiege/Build Campaign")]
        public static void Build()
        {
            EnsureFolder(DataRoot, "Campaign");
            EnsureFolder(DataRoot, "Levels");
            EnsureFolder(DataRoot + "/Levels", "HomeMoon");
            EnsureFolder(DataRoot + "/Levels", "FrostMoon");
            EnsureFolder(DataRoot + "/Levels", "VolcanicWorld");
            EnsureFolder(DataRoot + "/Levels", "CrystalRock");
            EnsureFolder(DataRoot + "/Levels", "StormGiant");

            // varlıklar
            var inf = Load<EnemyConfig>("Enemies/Infantry");
            var rai = Load<EnemyConfig>("Enemies/Raider");
            var tank = Load<EnemyConfig>("Enemies/ShieldTank");
            var fly = Load<EnemyConfig>("Enemies/FlyingCourier");
            var eInf = Load<EnemyConfig>("Enemies/EliteInfantry");
            var eTank = Load<EnemyConfig>("Enemies/EliteShieldTank");
            var boss = AssetDatabase.LoadAssetAtPath<EnemyConfig>(DataRoot + "/Enemies/Boss_HomeMoon.asset");
            if (boss == null) boss = eTank;   // Adım 4'e kadar geçici boss yerine Elite Shield Tank

            var turret = Load<FaceConfig>("Faces/Face_Turret");
            var bomb = Load<FaceConfig>("Faces/Face_BombFuse");
            var blessing = Load<FaceConfig>("Faces/Face_Blessing");
            var gold = Load<FaceConfig>("Faces/Face_Gold");
            var poison = Load<FaceConfig>("Faces/Face_PoisonCloud");
            var vortex = Load<FaceConfig>("Faces/Face_Vortex");
            var twin = Load<FaceConfig>("Faces/Face_Twin");

            var weighted = Load<DieItemConfig>("Items/Item_Weighted");
            var magnet = Load<DieItemConfig>("Items/Item_Magnet");
            var spark = Load<DieItemConfig>("Items/Item_BlankSpark");
            var lucky = Load<DieItemConfig>("Items/Item_LuckyEcho");
            var grip = Load<DieItemConfig>("Items/Item_SteadyGrip");

            var eliteX2 = Load<ArenaRule>("Rules/Rule_EliteCount_2");
            var core75 = Load<ArenaRule>("Rules/Rule_CastleStartHp_075");
            var speed120 = Load<ArenaRule>("Rules/Rule_EnemySpeed_120");
            var noBuffs = Load<ArenaRule>("Rules/Rule_NoBuffs");

            var env = Load<ArenaEnvironment>("Environments/Env_HomeMoon");
            var ricochet = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Environment/Arena_02_Layout.prefab");

            // kadrolar
            var rInf = Roster(inf, 1f);
            var rRaid = Roster(inf, 4f, rai, 4f);
            var rTank1 = Roster(inf, 6f, rai, 2f, tank, 1f);
            var rTank2 = Roster(inf, 6f, rai, 2f, tank, 2f);
            var rAir1 = Roster(inf, 6f, rai, 2f, fly, 1.5f);
            var rAir2 = Roster(inf, 6f, rai, 2f, tank, 1f, fly, 2f);
            var rAll = Roster(inf, 6f, rai, 2f, tank, 1f, fly, 1.5f);

            var levels = new List<LevelConfig>(8);

            // Level 1 — Training (1 bölüm)
            levels.Add(Level("Level_01", "home_moon_01", LevelKind.Normal, "Training",
                "Throw your dice at the swarm. Fill blank faces and merge matching ones.", inf, 0.8f,
                new[] { Section(rInf, W(25), W(40), W(70, WaveKind.Final, 1.6f, eInf)) },
                null, null, 0f, new[] { turret }, null, false, 20));

            // Level 2 — Raider Rush (2 bölüm)
            levels.Add(Level("Level_02", "home_moon_02", LevelKind.Normal, "Raider Rush",
                "Raiders zigzag fast. Lead your throws.", rai, 0.9f,
                new[]
                {
                    Section(rRaid, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(rRaid, W(55), W(80), W(130, WaveKind.Final, 1.6f, eInf))
                },
                null, null, 0f, null, new[] { weighted }, false, 25));

            // Level 3 — Tank Wall
            levels.Add(Level("Level_03", "home_moon_03", LevelKind.Normal, "Tank Wall",
                "Shield Tanks block shots from the front. Throw dice onto them.", tank, 1.0f,
                Template3(rTank1, rTank2, rTank2, eInf, eInf), null, null, 0f, new[] { bomb }, null, false, 30));   // 27: 2 zarda elit tank yok

            // Level 4 — Elite Hunt (elit seviye). Adım 4 ölçümü (botlar): ×2 kuralıyla iki Elite Shield Tank hangi dalgada gelirse
            // gelsin Core'u birkaç saniyede bitiriyor (dalga 6'da ve finalde yenilgi) → bu seviyede elitler Elite Infantry
            // (büyük dalgalarda 2, finalde 4). Zorluk 1.05 → 1.0
            levels.Add(Level("Level_04", "home_moon_04", LevelKind.Elite, "Elite Hunt",
                "Every big wave brings twice the elites.", null, 1.0f,
                new[]
                {
                    Section(rTank1, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(rTank1, W(55), W(80), W(130, WaveKind.Huge, 1.5f, eInf)),
                    Section(rTank1, W(100), W(140), W(230, WaveKind.Final, 1.6f, eInf, eInf)),
                },
                new[] { eliteX2 }, null, 0f, new[] { blessing }, null, true, 40));

            // Level 5 — Ricochet (nefes; sektirme blokları)
            levels.Add(Level("Level_05", "home_moon_05", LevelKind.Normal, "Ricochet",
                "Bounce blocks narrow the lane. Bank your throws off them.", null, 1.0f,
                Template3(rTank1, rTank1, rTank1, eInf, eInf), null, ricochet, 3.3f, null, new[] { magnet }, false, 40));   // 27: 2 zarda elit tank yok

            // Level 6 — Air Raid
            levels.Add(Level("Level_06", "home_moon_06", LevelKind.Normal, "Air Raid",
                "Flying Couriers stop and shoot from range. Take them down first.", fly, 1.12f,
                Template3(rAir1, rAir2, rAir2, eInf, eTank), null, null, 0f, new[] { gold }, null, false, 50));

            // Level 7 — Siege (en zor normal). 40 (09.10.2026, geliştirici): "Core %75'ten başlar" kuralı kaldırıldı
            levels.Add(Level("Level_07", "home_moon_07", LevelKind.Normal, "Siege",
                "Everything attacks at once.", null, 1.2f,
                Template3(rAll, rAll, rAll, eInf, eTank), null, null, 0f, null, null, false, 60));

            // Level 8 — Boss (2 bölüm + tek dalgalık boss bölümü). 25: geçici eşyalar Frost Moon'a taşındı; geçilince Frost Moon + Hazard.
            // Adım 7 ölçümü: 2. bölümden başlayınca (55 / 80 / 130 + Elite Shield Tank, zarlar boş) açılış Level 7'nin ortasından sertti;
            // geliştirici ("seviyeler gittikçe zorlaşsın az az"): 1. bölümden başlasın → 25 / 40 / 70 · 55 / 80 / 130 · boss (7 dalga)
            levels.Add(Level("Level_08", "home_moon_08", LevelKind.Boss, "Boss",
                "The swarm's siege engine is here. Bring it down.", boss, 1.15f,
                new[]
                {
                    Section(rAll, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(rAll, W(55), W(80), W(130, WaveKind.Huge, 1.5f, eTank)),
                    Section(rAll, W(150, WaveKind.Boss, 1.3f, boss))
                },
                null, null, 0f, null, null, false, 150));

            // gezegen
            var planet = LoadOrCreate<PlanetConfig>(CampaignDir + "/Planet_HomeMoon.asset");
            planet.id = "home_moon";
            planet.displayName = "Home Moon";
            planet.planetRule = "";
            planet.environment = env;
            planet.layoutPrefab = null;
            planet.enemyLaneHalfWidth = 0f;
            planet.buffs = null;
            planet.flow = Flow(2f, 3f, 4, 6);   // 27: tempo (eski 3–5 sn, 3–5)
            planet.enemyHp = Hp(tank, 100f, boss, 1700f);   // 27 (K6): boss canı güce göre; düzeltme turu: 2 zar, tank 120 → 100 (L3), boss 1600 (3 zar) → 1700
            planet.enemySpeedScale = 0f;
            planet.levels = levels.ToArray();   // (Frost Moon'unkiler aşağıda listeye yalnız günlük için eklenir)
            planet.challengeRules = new[] { speed120, noBuffs };   // Meydan Okuma kuralları (28'de Hazard'dı; 75 / 2.1)
            planet.bossDiceReward = 0;   // 27: zar ödülü yok
            planet.bossFlux = 120;   // 28 (K7, K8): boss'un ilk geçişi; Home Moon 120 = ilk kalıcı yüz bedava
            planet.crystalScale = PlanetCrystalScale[0];   // 28 (K5)
            EditorUtility.SetDirty(planet);

            // ------------------------------------------------------------------ Frost Moon (25)
            var envFrost = Load<ArenaEnvironment>("Environments/Env_FrostMoon");
            var lThin = Layout("Layout_Frost_ThinIce");
            var lOpen = Layout("Layout_Frost_Open");
            var lWalls = Layout("Layout_Frost_IceWalls");
            var lGlide = Layout("Layout_Frost_Glide");
            var lWhite = Layout("Layout_Frost_Whiteout");
            var hpUp = Load<ArenaRule>("Rules/Rule_EnemyHp_130");
            var shb = Load<EnemyConfig>("Enemies/Shardback");
            var fInf = Load<EnemyConfig>("Enemies/FrostInfantry");
            var glacier = Load<FaceConfig>("Faces/Face_Glacier");
            var frostBoss = AssetDatabase.LoadAssetAtPath<EnemyConfig>(DataRoot + "/Enemies/Boss_FrostMoon.asset");
            if (frostBoss == null) frostBoss = boss;   // Adım 6'ya kadar Home Moon'un boss'u
            // Frost Moon kadroları (25): Shardback Level 10'da tanıtılır, Frost Infantry Level 14'te; sonra Infantry'nin yerini alır
            var fSb1 = Roster(inf, 5f, rai, 2f, shb, 2f);
            var fSb2 = Roster(inf, 5f, rai, 2f, tank, 1f, shb, 2.5f);
            var fAir1 = Roster(inf, 5f, rai, 2f, fly, 1.5f, shb, 1.5f);
            var fAir2 = Roster(inf, 5f, rai, 2f, tank, 1f, fly, 2f, shb, 1.5f);
            var fAll = Roster(inf, 5f, rai, 2f, tank, 1f, fly, 1.5f, shb, 2f);
            var fGlide = Roster(inf, 6f, rai, 2f, tank, 1f, shb, 1f);
            var fFi1 = Roster(fInf, 5f, rai, 2f, fly, 1.5f, shb, 1.5f);
            var fFi2 = Roster(fInf, 5f, inf, 1f, rai, 2f, tank, 1f, fly, 2f, shb, 1.5f);
            var fFull = Roster(fInf, 5f, inf, 1f, rai, 2f, tank, 1f, fly, 1.5f, shb, 2f);
            var cards2 = Load<ArenaRule>("Rules/Rule_DraftCards_2");
            var frost = new List<LevelConfig>(8);

            // Level 9 — Thin Ice: kuralın tanıtımı (tek yama, 2 bölüm, Home Moon kadrosu). Geçilince Glacier (Adım 4)
            frost.Add(LevelAt(FrostDir, "Level_09", "frost_moon_01", LevelKind.Normal, "Thin Ice",
                "Ice makes dice slide further. Throw softer on ice.", null, 1.05f,
                new[]
                {
                    Section(rTank1, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(rTank1, W(55), W(80), W(130, WaveKind.Final, 1.6f, eInf))
                },
                null, lThin, 0f, new[] { glacier }, null, false, 30));

            // Level 10 — Shardbacks: yerli düşman (Adım 3)
            frost.Add(LevelAt(FrostDir, "Level_10", "frost_moon_02", LevelKind.Normal, "Shardbacks",
                "Armored bugs split into shards when they die. Hit them with area damage.", shb, 1.1f,
                Template3(fSb1, fSb2, fSb2, eInf, eTank), null, lOpen, 0f, null, null, false, 35));

            // Level 11 — Ice Walls: yeni düzen (yanlarda zarı sektiren buz blokları). Geçilince Steady Grip
            frost.Add(LevelAt(FrostDir, "Level_11", "frost_moon_03", LevelKind.Normal, "Ice Walls",
                "Ice blocks line the edges. Bank your dice off them.", null, 1.15f,
                Template3(fAir1, fAir2, fAll, eInf, eTank), null, lWalls, 3.3f, null, new[] { grip }, false, 40));

            // Level 12 — elit seviye
            frost.Add(LevelAt(FrostDir, "Level_12", "frost_moon_04", LevelKind.Elite, "Frozen Elites",
                "Every big wave brings twice the elites.", null, 1.15f,
                new[]
                {
                    Section(fSb1, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(fSb2, W(55), W(80), W(130, WaveKind.Huge, 1.5f, eInf)),
                    Section(fAll, W(100), W(140), W(230, WaveKind.Final, 1.6f, eInf, eInf)),
                },
                new[] { eliteX2 }, lOpen, 0f, null, null, false, 50));

            // Level 13 — Glide: nefes (dar şerit + uzun buz). Geçilince Vortex
            frost.Add(LevelAt(FrostDir, "Level_13", "frost_moon_05", LevelKind.Normal, "Glide",
                "A narrow lane of ice. Slide your dice into the swarm.", null, 1.1f,
                Template3(fGlide, fGlide, fGlide, eInf, eTank), null, lGlide, 3.3f, new[] { vortex }, null, false, 50));

            // Level 14 — Frostbitten: varyant (Adım 3). (Acid Cloud geçiciydi; Volcanic World'e taşındı, L19)
            frost.Add(LevelAt(FrostDir, "Level_14", "frost_moon_06", LevelKind.Normal, "Frostbitten",
                "Frost Infantry shrug off freezing.", fInf, 1.2f,
                Template3(fFi1, fFi2, fFull, eInf, eTank), null, lOpen, 0f, null, null, false, 60));

            // Level 15 — Whiteout: hepsi, en çok buz. (Twin geçiciydi; Crystal Rock'a taşındı, L27)
            frost.Add(LevelAt(FrostDir, "Level_15", "frost_moon_07", LevelKind.Normal, "Whiteout",
                "Everything at once, on the iciest ground.", null, 1.3f,
                Template3(fFull, fFull, fFull, eInf, eTank), null, lWhite, 3.3f, null, null, false, 70));

            // Level 16 — Boss (geçici buz renkli kopya). Blank Spark Storm Giant'a (L35), Lucky Echo Crystal Rock'a (L29) taşındı
            frost.Add(LevelAt(FrostDir, "Level_16", "frost_moon_08", LevelKind.Boss, "Boss",
                "The frozen siege engine guards the moon. Bring it down.", frostBoss, 1.25f,
                new[]
                {
                    Section(fFull, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(fFull, W(55), W(80), W(130, WaveKind.Huge, 1.5f, eTank)),
                    Section(fFull, W(150, WaveKind.Boss, 1.3f, frostBoss))
                },
                null, lOpen, 0f, null, null, false, 180));

            var frostPlanet = LoadOrCreate<PlanetConfig>(CampaignDir + "/Planet_FrostMoon.asset");
            frostPlanet.id = "frost_moon";
            frostPlanet.displayName = "Frost Moon";
            frostPlanet.planetRule = "Ice: dice slide further";
            frostPlanet.environment = envFrost;
            frostPlanet.layoutPrefab = lOpen;
            frostPlanet.enemyLaneHalfWidth = 0f;
            frostPlanet.buffs = null;
            frostPlanet.flow = Flow(1.8f, 2.6f, 4, 7);   // 27
            frostPlanet.enemyHp = Hp(inf, 25f, rai, 15f, shb, 55f, fInf, 25f, tank, 150f, eInf, 190f, eTank, 600f, frostBoss, 2600f);   // düzeltme turu: 2 zar, Courier tabandaki 25; boss 2200 → 2600 (Orta botla 1500 / 2000: 0 darbede düşüyor, 3000: 2 / 2 kayıp, boss'ta 30 can kalmış)
            frostPlanet.enemySpeedScale = 0f;
            frostPlanet.levels = frost.ToArray();
            frostPlanet.challengeRules = new[] { hpUp, cards2 };   // 28 (K14)
            frostPlanet.bossDiceReward = 1;   // 27: boss'u geçilince +1 zar (3. zar Frost Moon L16, 4. zar Crystal Rock L32)
            frostPlanet.bossFlux = 60;   // 28 (K7): boss'un ilk geçişi
            frostPlanet.crystalScale = PlanetCrystalScale[1];   // 28 (K5)
            EditorUtility.SetDirty(frostPlanet);
            levels.AddRange(frost);

            // ------------------------------------------------------------------ Volcanic World (25)
            var envVolc = Load<ArenaEnvironment>("Environments/Env_VolcanicWorld");
            var vOpen = Layout("Layout_Volcanic_Open");
            var vRift = Layout("Layout_Volcanic_Rift");
            var vBasalt = Layout("Layout_Volcanic_Basalt");
            var vCaldera = Layout("Layout_Volcanic_Caldera");
            var hound = AssetDatabase.LoadAssetAtPath<EnemyConfig>(DataRoot + "/Enemies/MagmaHound.asset");
            var molten = AssetDatabase.LoadAssetAtPath<EnemyConfig>(DataRoot + "/Enemies/MoltenRaider.asset");
            var eruption = AssetDatabase.LoadAssetAtPath<FaceConfig>(DataRoot + "/Faces/Face_Eruption.asset");
            var volcBoss = AssetDatabase.LoadAssetAtPath<EnemyConfig>(DataRoot + "/Enemies/Boss_VolcanicWorld.asset");
            if (volcBoss == null) volcBoss = frostBoss;   // Adım 6'ya kadar
            // kadrolar: sürünün temel birimleri + yerli Magma Hound (L18'den) + varyant Molten Raider (L22'den)
            var vBase = Roster(inf, 6f, rai, 2f, tank, 1f);
            var vH1 = Roster(inf, 5f, rai, 2f, hound, 2f);
            var vH2 = Roster(inf, 5f, rai, 2f, tank, 1f, hound, 2.5f);
            var vAir = Roster(inf, 5f, rai, 2f, fly, 1.5f, hound, 1.5f);
            var vAll = Roster(inf, 5f, rai, 2f, tank, 1f, fly, 1.5f, hound, 2f);
            var vM1 = Roster(inf, 5f, molten, 3f, fly, 1.5f, hound, 1.5f);
            var vM2 = Roster(inf, 5f, molten, 3f, tank, 1f, fly, 1.5f, hound, 2f);
            var volc = new List<LevelConfig>(8);

            // Level 17 — Hot Ground: kuralın tanıtımı (iki baca, 2 bölüm, temel kadro). Geçilince Eruption (Adım 4)
            volc.Add(LevelAt(VolcanicDir, "Level_17", "volcanic_world_01", LevelKind.Normal, "Hot Ground",
                "Lava vents erupt in turns. Erupting vents burn enemies and launch your dice.", null, 1.1f,
                new[]
                {
                    Section(vBase, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(vBase, W(55), W(80), W(130, WaveKind.Final, 1.6f, eInf))
                },
                null, vOpen, 0f, eruption != null ? new[] { eruption } : null, null, false, 40));

            // Level 18 — Magma Hounds: yerli düşman (Adım 3)
            volc.Add(LevelAt(VolcanicDir, "Level_18", "volcanic_world_02", LevelKind.Normal, "Magma Hounds",
                "Fast fireproof hounds. Kill them before they reach the barrier: they explode.", hound, 1.15f,
                Template3(vH1, vH2, vH2, eInf, eTank), null, vOpen, 0f, null, null, false, 45));

            // Level 19 — Rift: yeni düzen (ortada baca hattı). Geçilince Acid Cloud (Frost Moon'dan taşındı)
            volc.Add(LevelAt(VolcanicDir, "Level_19", "volcanic_world_03", LevelKind.Normal, "Rift",
                "A line of vents splits the field. Hold the swarm on it.", null, 1.2f,
                Template3(vAir, vAll, vAll, eInf, eTank), null, vRift, 0f, new[] { poison }, null, false, 50));

            // Level 20 — elit seviye
            volc.Add(LevelAt(VolcanicDir, "Level_20", "volcanic_world_04", LevelKind.Elite, "Molten Elites",
                "Every big wave brings twice the elites.", null, 1.2f,
                new[]
                {
                    Section(vH1, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(vH2, W(55), W(80), W(130, WaveKind.Huge, 1.5f, eInf)),
                    Section(vAll, W(100), W(140), W(230, WaveKind.Final, 1.6f, eInf, eInf)),
                },
                new[] { eliteX2 }, vOpen, 0f, null, null, false, 60));

            // Level 21 — Basalt: nefes (yanlarda bazalt sütunları, şerit ±3.3)
            volc.Add(LevelAt(VolcanicDir, "Level_21", "volcanic_world_05", LevelKind.Normal, "Basalt",
                "Basalt columns line the edges. Bank your dice off them.", null, 1.15f,
                Template3(vBase, vH1, vH1, eInf, eTank), null, vBasalt, 3.3f, null, null, false, 60));

            // Level 22 — Molten Raiders: varyant (Adım 3)
            volc.Add(LevelAt(VolcanicDir, "Level_22", "volcanic_world_06", LevelKind.Normal, "Molten Raiders",
                "Molten Raiders walk through the vents unharmed.", molten, 1.25f,
                Template3(vM1, vM2, vM2, eInf, eTank), null, vOpen, 0f, null, null, false, 70));

            // Level 23 — Caldera: hepsi, en çok baca, dar şerit
            volc.Add(LevelAt(VolcanicDir, "Level_23", "volcanic_world_07", LevelKind.Normal, "Caldera",
                "Everything at once, in the hottest crater.", null, 1.35f,
                Template3(vM2, vM2, vM2, eInf, eTank), null, vCaldera, 3.3f, null, null, false, 80));

            // Level 24 — Boss (geçici: lav renkli kopya, Adım 6)
            volc.Add(LevelAt(VolcanicDir, "Level_24", "volcanic_world_08", LevelKind.Boss, "Boss",
                "The molten siege engine rises from the crater. Bring it down.", volcBoss, 1.3f,
                new[]
                {
                    Section(vM2, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(vM2, W(55), W(80), W(130, WaveKind.Huge, 1.5f, eTank)),
                    Section(vM2, W(150, WaveKind.Boss, 1.3f, volcBoss))
                },
                null, vOpen, 0f, null, null, false, 200));

            var volcPlanet = LoadOrCreate<PlanetConfig>(CampaignDir + "/Planet_VolcanicWorld.asset");
            volcPlanet.id = "volcanic_world";
            volcPlanet.displayName = "Volcanic World";
            volcPlanet.planetRule = "Lava vents: eruptions burn enemies and launch dice";
            volcPlanet.environment = envVolc;
            volcPlanet.layoutPrefab = vOpen;
            volcPlanet.enemyLaneHalfWidth = 0f;
            volcPlanet.buffs = null;
            volcPlanet.flow = Flow(1.8f, 2.6f, 4, 7);   // 27; can tablosu Heavy Impact'li çarpmaya (15) göre
            volcPlanet.enemyHp = Hp(inf, 31f, rai, 16f, hound, 31f, molten, 16f, tank, 190f, eInf, 240f, eTank, 750f, volcBoss, 2100f);   // düzeltme turu: 3 zar (boss eski 3000), Courier 25
            volcPlanet.enemySpeedScale = 0f;
            volcPlanet.levels = volc.ToArray();
            volcPlanet.challengeRules = new[] { hpUp, speed120 };   // 28 (K14)
            volcPlanet.bossDiceReward = 0;   // 27: zar ödülü yok
            volcPlanet.bossFlux = 60;   // 28 (K7): boss'un ilk geçişi
            volcPlanet.crystalScale = PlanetCrystalScale[2];   // 28 (K5)
            EditorUtility.SetDirty(volcPlanet);
            levels.AddRange(volc);

            // ------------------------------------------------------------------ Crystal Rock (25)
            var envCrystal = Load<ArenaEnvironment>("Environments/Env_CrystalRock");
            var cOpen = Layout("Layout_Crystal_Open");
            var cPrisms = Layout("Layout_Crystal_Prisms");
            var cNarrow = Layout("Layout_Crystal_Narrow");
            var cField = Layout("Layout_Crystal_Field");
            var warden = AssetDatabase.LoadAssetAtPath<EnemyConfig>(DataRoot + "/Enemies/PrismWarden.asset");
            var cInf = AssetDatabase.LoadAssetAtPath<EnemyConfig>(DataRoot + "/Enemies/CrystalInfantry.asset");
            var levitate = AssetDatabase.LoadAssetAtPath<FaceConfig>(DataRoot + "/Faces/Face_Levitate.asset");
            var steadyShort = Load<ArenaRule>("Rules/Rule_SteadyRange_m010");
            var crystalBoss = AssetDatabase.LoadAssetAtPath<EnemyConfig>(DataRoot + "/Enemies/Boss_CrystalRock.asset");
            if (crystalBoss == null) crystalBoss = volcBoss;   // Adım 6'ya kadar
            var cInfOr = cInf != null ? cInf : inf;
            // kadrolar: sürünün temel birimleri + yerli Prism Warden (L26'dan) + varyant Crystal Infantry (L30'dan)
            var cBase = Roster(inf, 6f, rai, 2f, tank, 1f);
            var cW1 = RosterN(inf, 5f, rai, 2f, warden, 1.5f);
            var cW2 = RosterN(inf, 5f, rai, 2f, tank, 1f, warden, 2f);
            var cAir = RosterN(inf, 5f, rai, 2f, fly, 1.5f, warden, 1.5f);
            var cAll = RosterN(inf, 5f, rai, 2f, tank, 1f, fly, 1.5f, warden, 1.5f);
            var cC1 = RosterN(cInfOr, 5f, rai, 2f, fly, 1.5f, warden, 1.5f);
            var cC2 = RosterN(cInfOr, 5f, inf, 1f, rai, 2f, tank, 1f, fly, 1.5f, warden, 2f);
            var crys = new List<LevelConfig>(8);

            // Level 25 — Low Gravity: kuralın tanıtımı (2 bölüm, temel kadro). Geçilince Levitate (Adım 4)
            crys.Add(LevelAt(CrystalDir, "Level_25", "crystal_rock_01", LevelKind.Normal, "Low Gravity",
                "Low gravity: dice fly longer and further, enemies get knocked further. Throw softer.", null, 1.15f,
                new[]
                {
                    Section(cBase, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(cBase, W(55), W(80), W(130, WaveKind.Final, 1.6f, eInf))
                },
                null, cOpen, 0f, levitate != null ? new[] { levitate } : null, null, false, 45));

            // Level 26 — Prism Wardens: yerli düşman (Adım 3)
            crys.Add(LevelAt(CrystalDir, "Level_26", "crystal_rock_02", LevelKind.Normal, "Prism Wardens",
                "Wardens shield the enemies around them. Break them first.", warden, 1.2f,
                Template3(cW1, cW2, cW2, eInf, eTank), null, cOpen, 0f, null, null, false, 50));

            // Level 27 — Prisms: yeni düzen (açılı kristal prizmalar). Geçilince Twin (Frost Moon L15'ten taşındı)
            crys.Add(LevelAt(CrystalDir, "Level_27", "crystal_rock_03", LevelKind.Normal, "Prisms",
                "Crystal prisms bounce your dice hard. Bank your throws off them.", null, 1.25f,
                Template3(cAir, cAll, cAll, eInf, eTank), null, cPrisms, 0f, new[] { twin }, null, false, 55));

            // Level 28 — elit seviye
            crys.Add(LevelAt(CrystalDir, "Level_28", "crystal_rock_04", LevelKind.Elite, "Crystal Elites",
                "Every big wave brings twice the elites.", null, 1.25f,
                new[]
                {
                    Section(cW1, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(cW2, W(55), W(80), W(130, WaveKind.Huge, 1.5f, eInf)),
                    Section(cAll, W(100), W(140), W(230, WaveKind.Final, 1.6f, eInf, eInf)),
                },
                new[] { eliteX2 }, cOpen, 0f, null, null, false, 65));

            // Level 29 — Narrow: nefes (dar şerit, kristal duvarlar). Geçilince Lucky Echo (L16'dan taşındı)
            crys.Add(LevelAt(CrystalDir, "Level_29", "crystal_rock_05", LevelKind.Normal, "Narrow",
                "A narrow lane between crystal walls. Bounce your dice along it.", null, 1.2f,
                Template3(cBase, cW1, cW1, eInf, eTank), null, cNarrow, 3.3f, null, new[] { lucky }, false, 65));

            // Level 30 — Crystal Infantry: varyant (Adım 3)
            crys.Add(LevelAt(CrystalDir, "Level_30", "crystal_rock_06", LevelKind.Normal, "Crystal Infantry",
                "Crystal Infantry carry their own shield. Break it, then the soldier.", cInf, 1.3f,
                Template3(cC1, cC2, cC2, eInf, eTank), null, cOpen, 0f, null, null, false, 75));

            // Level 31 — Crystal Field: hepsi, en çok kristal, dar şerit
            crys.Add(LevelAt(CrystalDir, "Level_31", "crystal_rock_07", LevelKind.Normal, "Crystal Field",
                "Everything at once, in a field of crystals.", null, 1.4f,
                Template3(cC2, cC2, cC2, eInf, eTank), null, cField, 3.3f, null, null, false, 85));

            // Level 32 — Boss (geçici: kristal renkli kopya, Adım 6)
            crys.Add(LevelAt(CrystalDir, "Level_32", "crystal_rock_08", LevelKind.Boss, "Boss",
                "The crystal siege engine floats over the rock. Bring it down.", crystalBoss, 1.35f,
                new[]
                {
                    Section(cC2, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(cC2, W(55), W(80), W(130, WaveKind.Huge, 1.5f, eTank)),
                    Section(cC2, W(150, WaveKind.Boss, 1.3f, crystalBoss))
                },
                null, cOpen, 0f, null, null, false, 220));

            var crystalPlanet = LoadOrCreate<PlanetConfig>(CampaignDir + "/Planet_CrystalRock.asset");
            crystalPlanet.id = "crystal_rock";
            crystalPlanet.displayName = "Crystal Rock";
            crystalPlanet.planetRule = "Low gravity: dice fly longer and further";
            crystalPlanet.environment = envCrystal;
            crystalPlanet.layoutPrefab = cOpen;
            crystalPlanet.enemyLaneHalfWidth = 3.8f;   // kristaller şeridin dışında (K3)
            crystalPlanet.buffs = null;
            crystalPlanet.flow = Flow(2.3f, 3.2f, 4, 6);   // 27: taban hız ×1.14 (eski 2–2.8 sn)   // 27; can tablosu çarpma 20'ye göre (Heavy Impact 2)
            crystalPlanet.enemyHp = Hp(inf, 41f, rai, 25f, warden, 45f, cInf, 30f, tank, 200f, eInf, 260f, eTank, 600f, crystalBoss, 1800f);   // düzeltme turu: 3 zar (boss eski 2600), Courier 25
            crystalPlanet.enemySpeedScale = 0f;
            crystalPlanet.levels = crys.ToArray();
            crystalPlanet.challengeRules = new[] { hpUp, steadyShort };   // 28 (K14)
            crystalPlanet.bossDiceReward = 1;   // 27: boss'u geçilince +1 zar (3. zar Frost Moon L16, 4. zar Crystal Rock L32)
            crystalPlanet.bossFlux = 60;   // 28 (K7): boss'un ilk geçişi
            crystalPlanet.crystalScale = PlanetCrystalScale[3];   // 28 (K5)
            // Adım 1 ölçümü: yalnız yerçekimi yarıya inince menzil iki katı (kontrol yarıya iner) → atış hızı ×0.8:
            // zar %60 daha uzun havada, %25 daha uzağa iner; savrulma ×1.3 (3 m → 3.9 m, sıçrama 0.3 → 0.51 m)
            crystalPlanet.diceGravityScale = 0.5f;
            crystalPlanet.throwSpeedScale = 0.8f;
            crystalPlanet.guideTailScale = 0f;
            crystalPlanet.knockbackScale = 1.3f;
            EditorUtility.SetDirty(crystalPlanet);
            levels.AddRange(crys);

            // ------------------------------------------------------------------ Storm Giant (25)
            var envStorm = Load<ArenaEnvironment>("Environments/Env_StormGiant");
            var sBreeze = Layout("Layout_Storm_Breeze");
            var sCross = Layout("Layout_Storm_Crosswinds");
            var sTail = Layout("Layout_Storm_Tailwind");
            var sTempest = Layout("Layout_Storm_Tempest");
            var walker = AssetDatabase.LoadAssetAtPath<EnemyConfig>(DataRoot + "/Enemies/GaleWalker.asset");
            var sCour = AssetDatabase.LoadAssetAtPath<EnemyConfig>(DataRoot + "/Enemies/StormCourier.asset");
            var gale = AssetDatabase.LoadAssetAtPath<FaceConfig>(DataRoot + "/Faces/Face_Gale.asset");
            var impact70 = Load<ArenaRule>("Rules/Rule_ImpactDamage_070");
            var stormBoss = AssetDatabase.LoadAssetAtPath<EnemyConfig>(DataRoot + "/Enemies/Boss_StormGiant.asset");
            if (stormBoss == null) stormBoss = crystalBoss;   // Adım 6'ya kadar
            var sCourOr = sCour != null ? sCour : fly;
            // kadrolar: sürünün temel birimleri (uçan Courier dahil) + yerli Gale Walker (L34'ten) + varyant Storm Courier (L38'den)
            var sBase = Roster(inf, 6f, rai, 2f, tank, 1f, fly, 1f);
            var sW1 = RosterN(inf, 5f, rai, 2f, fly, 1f, walker, 1.5f);
            var sW2 = RosterN(inf, 5f, rai, 2f, tank, 1f, fly, 1f, walker, 2f);
            var sAll = RosterN(inf, 5f, rai, 2f, tank, 1f, fly, 1.5f, walker, 1.5f);
            var sC1 = RosterN(inf, 5f, rai, 2f, sCourOr, 2f, walker, 1.5f);
            var sC2 = RosterN(inf, 5f, rai, 2f, tank, 1f, sCourOr, 2f, walker, 2f);
            var storm = new List<LevelConfig>(8);

            // Level 33 — Breeze: kuralın tanıtımı (2 bölüm, temel kadro, tek zayıf koridor). Geçilince Gale (Adım 4)
            storm.Add(LevelAt(StormDir, "Level_33", "storm_giant_01", LevelKind.Normal, "Breeze",
                "Wind lanes push dice in the air. Watch the arrows, or roll low with Steady throws.", null, 1.2f,
                new[]
                {
                    Section(sBase, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(sBase, W(55), W(80), W(130, WaveKind.Final, 1.6f, eInf))
                },
                null, sBreeze, 0f, gale != null ? new[] { gale } : null, null, false, 50));

            // Level 34 — Gale Walkers: yerli düşman (Adım 3)
            storm.Add(LevelAt(StormDir, "Level_34", "storm_giant_02", LevelKind.Normal, "Gale Walkers",
                "Gale Walkers blow flying dice away. Roll low, or hit them with area faces.", walker, 1.25f,
                Template3(sW1, sW2, sW2, eInf, eTank), null, sBreeze, 0f, null, null, false, 55));

            // Level 35 — Crosswinds: yeni düzen (iki ters koridor). Geçilince Blank Spark (Frost Moon L16'dan taşındı)
            storm.Add(LevelAt(StormDir, "Level_35", "storm_giant_03", LevelKind.Normal, "Crosswinds",
                "Two wind lanes blow in opposite directions. Curve your dice into the swarm.", null, 1.3f,
                Template3(sW1, sAll, sAll, eInf, eTank), null, sCross, 0f, null, new[] { spark }, false, 60));

            // Level 36 — elit seviye
            storm.Add(LevelAt(StormDir, "Level_36", "storm_giant_04", LevelKind.Elite, "Storm Elites",
                "Every big wave brings twice the elites.", null, 1.3f,
                new[]
                {
                    Section(sW1, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(sW2, W(55), W(80), W(130, WaveKind.Huge, 1.5f, eInf)),
                    Section(sAll, W(100), W(140), W(230, WaveKind.Final, 1.6f, eInf, eInf)),
                },
                new[] { eliteX2 }, sBreeze, 0f, null, null, false, 70));

            // Level 37 — Tailwind: nefes (şerit boyunca arka rüzgâr: zar uzağa gider)
            storm.Add(LevelAt(StormDir, "Level_37", "storm_giant_05", LevelKind.Normal, "Tailwind",
                "A tailwind down the middle carries your dice far. Throw softer in it.", null, 1.25f,
                Template3(sBase, sW1, sW1, eInf, eTank), null, sTail, 0f, null, null, false, 70));

            // Level 38 — Storm Couriers: varyant (Adım 3; koridorda hızlanır → iki koridorlu düzen)
            storm.Add(LevelAt(StormDir, "Level_38", "storm_giant_06", LevelKind.Normal, "Storm Couriers",
                "Storm Couriers ride the wind. Catch them outside the wind lanes.", sCour, 1.35f,
                Template3(sC1, sC2, sC2, eInf, eTank), null, sCross, 0f, null, null, false, 80));

            // Level 39 — Tempest: hepsi, üç koridor (ortadaki ani hamleli), direkler, dar şerit
            storm.Add(LevelAt(StormDir, "Level_39", "storm_giant_07", LevelKind.Normal, "Tempest",
                "Everything at once. The middle lane gusts: wait for the calm.", null, 1.45f,
                Template3(sC2, sC2, sC2, eInf, eTank), null, sTempest, 3.3f, null, null, false, 90));

            // Level 40 — Boss (geçici: fırtına renkli kopya, Adım 6). MVP kampanyasının son seviyesi
            storm.Add(LevelAt(StormDir, "Level_40", "storm_giant_08", LevelKind.Boss, "Boss",
                "The storm siege engine rides the gale. Bring it down.", stormBoss, 1.4f,
                new[]
                {
                    Section(sC2, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                    Section(sC2, W(55), W(80), W(130, WaveKind.Huge, 1.5f, eTank)),
                    Section(sC2, W(150, WaveKind.Boss, 1.3f, stormBoss))
                },
                null, sBreeze, 0f, null, null, false, 240));

            var stormPlanet = LoadOrCreate<PlanetConfig>(CampaignDir + "/Planet_StormGiant.asset");
            stormPlanet.id = "storm_giant";
            stormPlanet.displayName = "Storm Giant";
            stormPlanet.planetRule = "Wind lanes: dice drift with the wind";
            stormPlanet.environment = envStorm;
            stormPlanet.layoutPrefab = sBreeze;
            stormPlanet.enemyLaneHalfWidth = 0f;
            stormPlanet.buffs = null;
            stormPlanet.flow = Flow(2.4f, 3.3f, 4, 6);   // 27: taban hız ×1.19 (eski 2–2.8 sn)   // 27
            stormPlanet.enemyHp = Hp(inf, 40f, rai, 25f, walker, 40f, tank, 200f, eInf, 260f, eTank, 700f, stormBoss, 2600f);   // düzeltme turu: Courier'ler 25 (eski 50), boss eski 3000
            stormPlanet.enemySpeedScale = 0f;
            stormPlanet.levels = storm.ToArray();
            stormPlanet.challengeRules = new[] { hpUp, impact70 };   // 28 (K14)
            stormPlanet.bossDiceReward = 0;   // 27: zar ödülü yok
            stormPlanet.bossFlux = 60;   // 28 (K7): boss'un ilk geçişi
            stormPlanet.crystalScale = PlanetCrystalScale[4];   // 28 (K5)
            stormPlanet.diceGravityScale = 0f;
            stormPlanet.throwSpeedScale = 0f;
            stormPlanet.guideTailScale = 0f;
            stormPlanet.knockbackScale = 0f;
            EditorUtility.SetDirty(stormPlanet);
            levels.AddRange(storm);

            // kampanya
            var campaign = LoadOrCreate<CampaignConfig>(CampaignDir + "/Campaign.asset");
            campaign.planets = new[] { planet, frostPlanet, volcPlanet, crystalPlanet, stormPlanet };
            // 27: seviye dişi (hız, can) ve seviye içi rampa (Level 3'ten); düzeltme turu: gezegen başına eklenen hızın oranı
            for (int n = 0; n < levels.Count; n++)
            {
                var lv = levels[n];
                int pIdx = PlanetIndexOf(campaign, lv);
                float gain = pIdx >= 0 && pIdx < PlanetSpeedGain.Length ? PlanetSpeedGain[pIdx] : 1f;
                float baseSpeed = pIdx >= 0 && pIdx < PlanetSpeedBase.Length ? PlanetSpeedBase[pIdx] : 1f;
                lv.enemySpeedScale = n < LevelSpeed.Length ? Mathf.Round(baseSpeed * (1f + (LevelSpeed[n] - 1f) * gain) * 1000f) / 1000f : 0f;
                lv.enemyHpScale = n < LevelHp.Length ? LevelHp[n] : 0f;
                if (n >= 2) Ramp(lv);
                // 51 (Adım 8): hedef eğrinin seviye ayarları + 48'in L2 / L10'u (Balance51); rampadan sonra, mutlak değerler
                if (Balance51.Apply(lv, n + 1, out string err51) && err51 != null) Debug.LogWarning("[BALANCE51] L" + (n + 1) + ": " + err51);
                EditorUtility.SetDirty(lv);
            }
            // 28 (05.10.2026, geliştirici): "Coming soon" haritadan kalktı ("şimdilik görünmesini istemiyorum"); eski: Swarm World
            campaign.upcoming = new UpcomingPlanet[0];
            campaign.starChests = new[]
            {
                new StarChest { stars = 8, crystals = 50 },
                new StarChest { stars = 16, crystals = 100 },
                new StarChest { stars = 24, crystals = 200, flux = 40 },   // 28 (K7): 24★ sandığında Flux
            };
            EditorUtility.SetDirty(campaign);
            AssetDatabase.SaveAssets();

            var sb = new System.Text.StringBuilder("[CAMPAIGN] built: ");
            foreach (var l in levels)
                sb.Append(l.name).Append(" (").Append(l.kind).Append(", ").Append(l.SectionCount).Append("×3, x")
                  .Append(l.difficulty.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).Append(") ");
            Debug.Log(sb.ToString());
        }

        // ------------------------------------------------------------------ yardımcılar

        /// <summary>12'deki Arena 1 şablonu (3 bölüm): her bölümün sonu büyük dalga + elit, son dalga Final + iki elit.</summary>
        private static LevelSection[] Template3(WaveEnemyEntry[] r1, WaveEnemyEntry[] r2, WaveEnemyEntry[] r3, EnemyConfig eInf, EnemyConfig eTank)
        {
            return new[]
            {
                Section(r1, W(25), W(40), W(70, WaveKind.Huge, 1.5f, eInf)),
                Section(r2, W(55), W(80), W(130, WaveKind.Huge, 1.5f, eTank)),
                Section(r3, W(100), W(140), W(230, WaveKind.Final, 1.6f, eTank, eInf)),
            };
        }

        private static LevelConfig Level(string file, string id, LevelKind kind, string feature, string text, EnemyConfig intro,
            float difficulty, LevelSection[] sections, ArenaRule[] rules, GameObject layout, float lane, FaceConfig[] faces,
            DieItemConfig[] items, bool shop, int firstClear) =>
            LevelAt(LevelDir, file, id, kind, feature, text, intro, difficulty, sections, rules, layout, lane, faces, items, shop, firstClear);

        private static LevelConfig LevelAt(string dir, string file, string id, LevelKind kind, string feature, string text, EnemyConfig intro,
            float difficulty, LevelSection[] sections, ArenaRule[] rules, GameObject layout, float lane, FaceConfig[] faces,
            DieItemConfig[] items, bool shop, int firstClear)
        {
            var l = LoadOrCreate<LevelConfig>(dir + "/" + file + ".asset");
            l.id = id;
            l.kind = kind;
            l.featureName = feature;
            l.featureText = text;
            l.introEnemy = intro;
            l.difficulty = difficulty;
            l.sections = sections;
            l.rules = rules ?? new ArenaRule[0];
            l.layoutPrefab = layout;
            l.enemyLaneHalfWidth = lane;
            l.unlockFaces = faces ?? new FaceConfig[0];
            l.unlockItems = items ?? new DieItemConfig[0];
            l.unlocksShop = shop;
            l.firstClearCrystals = firstClear;
            l.star3HpFraction = 0.8f;
            l.star2HpFraction = 0.4f;
            EditorUtility.SetDirty(l);
            return l;
        }

        private static LevelSection Section(WaveEnemyEntry[] roster, params WaveRecipe[] waves) =>
            new LevelSection { roster = roster, waves = waves };

        private static WaveRecipe W(float budget, WaveKind kind = WaveKind.Normal, float groupScale = 1f, params EnemyConfig[] elites) =>
            new WaveRecipe { kind = kind, budget = budget, enemies = new WaveEnemyEntry[0], elites = elites ?? new EnemyConfig[0], groupScale = groupScale };

        private static WaveEnemyEntry[] Roster(params object[] pairs)
        {
            var list = new List<WaveEnemyEntry>();
            for (int i = 0; i + 1 < pairs.Length; i += 2)
                list.Add(new WaveEnemyEntry { enemy = (EnemyConfig)pairs[i], weight = (float)pairs[i + 1] });
            return list.ToArray();
        }

        /// <summary>Roster, boş (henüz kurulmamış) düşmanları atlayarak (25: gezegenler adım adım gelir).</summary>
        private static WaveEnemyEntry[] RosterN(params object[] pairs)
        {
            var list = new List<WaveEnemyEntry>();
            for (int i = 0; i + 1 < pairs.Length; i += 2)
                if (pairs[i] is EnemyConfig e && e != null) list.Add(new WaveEnemyEntry { enemy = e, weight = (float)pairs[i + 1] });
            return list.ToArray();
        }

        private static T Load<T>(string relative) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(DataRoot + "/" + relative + ".asset");
            if (a == null) Debug.LogWarning("[CAMPAIGN] missing " + relative);
            return a;
        }

        private static GameObject Layout(string name)
        {
            var g = AssetDatabase.LoadAssetAtPath<GameObject>(LayoutDir + "/" + name + ".prefab");
            if (g == null) Debug.LogWarning("[CAMPAIGN] missing layout " + name);
            return g;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
