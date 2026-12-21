using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DiceSiege.Data;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 51 (Design Session #51, Adım 8): hedef eğriye göre seviye ayarları (LOG 51, Adım 6–7; geliştiricinin onayı K9 + Frost,
    /// Volcanic, Crystal, Storm, 14.10.2026). 48'in L2 / L10 ayarları da burada (48 onları varlıklara doğrudan yazmıştı).
    /// Komutlar (";" ile): diff x · hp x · spd x · weight S Düşman x · budget S W x · elites S W Düşman,Düşman (S / W 1'den;
    /// bütçe seviye içi rampadan sonraki değer). Değerler mutlak: tekrar uygulamak güvenli.
    /// Kullanım: DiceSiege → Balance 51 → Apply to levels (varlıklara); CampaignBuilder.Build() de seviyeleri kurup rampayı
    /// uyguladıktan sonra bunu çağırır, yani Build Campaign çalıştırılsa da bu ayarlar korunur.
    /// </summary>
    public static class Balance51
    {
        private const string CampaignPath = "Assets/_Project/Data/Campaign/Campaign.asset";

        /// <summary>Seviye numarası (kampanyada 1'den) → komutlar.</summary>
        public static readonly Dictionary<int, string> Tweaks = new Dictionary<int, string>
        {
            // Home Moon
            { 2, "diff 0.75; hp 0.6" },   // 48 (13.10.2026): yeni oyuncu L2'yi geçemiyordu
            { 4, "elites 3 3 EliteInfantry,EliteInfantry,EliteInfantry" },
            { 5, "elites 3 3 EliteInfantry; diff 0.9; spd 0.97" },   // K9: nefes, B
            { 6, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry,EliteInfantry; diff 1.0; spd 1.10" },
            { 7, "elites 3 3 EliteInfantry,EliteInfantry,EliteInfantry; diff 1.05; spd 1.15" },
            { 8, "budget 3 1 220; spd 1.16" },
            // Frost Moon
            { 10, "hp 0.8; budget 3 3 240; elites 3 3 EliteInfantry; elites 2 3 EliteInfantry; spd 1.08; diff 1.0" },   // 48 (can, final, elit) + 51
            { 11, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry,EliteInfantry; spd 1.15" },
            { 13, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry; diff 1.0" },
            { 14, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry,EliteInfantry" },
            { 15, "elites 3 3 EliteInfantry,EliteInfantry,EliteInfantry; weight 2 Raider 4; weight 3 Raider 4" },
            { 16, "budget 3 1 300; spd 1.25" },
            // Volcanic World
            { 17, "spd 1.25; weight 1 Raider 4; weight 2 Raider 4" },
            { 18, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry,EliteInfantry; weight 1 MagmaHound 1; weight 2 MagmaHound 1.25; weight 3 MagmaHound 1.25; spd 1.0" },
            { 19, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry,EliteInfantry; weight 1 MagmaHound 0.75; weight 2 MagmaHound 1; weight 3 MagmaHound 1; spd 1.05" },
            { 20, "spd 1.10" },
            { 21, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry; weight 2 MagmaHound 1; weight 3 MagmaHound 1; diff 1.0; spd 1.0" },
            { 22, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry,EliteInfantry; weight 1 MagmaHound 0.75; weight 2 MagmaHound 1; weight 3 MagmaHound 1; spd 1.08" },
            { 23, "elites 3 3 EliteInfantry,EliteInfantry,EliteInfantry" },
            { 24, "budget 3 1 220; spd 1.28" },
            // Crystal Rock
            { 25, "spd 1.30; weight 1 Raider 4; weight 2 Raider 4" },
            { 26, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry,EliteInfantry; weight 2 Raider 4; weight 3 Raider 4" },
            { 27, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry,EliteInfantry; weight 2 Raider 3; weight 3 Raider 3" },
            { 28, "weight 2 Raider 4; weight 3 Raider 4; spd 1.40; budget 3 3 400" },
            { 29, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry" },
            { 30, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry,EliteInfantry; weight 2 Raider 4; weight 3 Raider 4; weight 2 FlyingCourier 3; weight 3 FlyingCourier 3; spd 1.40; budget 3 3 400" },
            { 31, "elites 3 3 EliteInfantry,EliteInfantry,EliteInfantry; weight 2 Raider 4; weight 3 Raider 4; spd 1.40; budget 3 3 600" },
            { 32, "budget 3 1 350; budget 2 3 220; spd 1.40" },
            // Storm Giant
            { 33, "weight 1 Raider 4; weight 2 Raider 4; spd 1.40; budget 2 3 200" },
            { 34, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry,EliteInfantry; weight 2 Raider 4; weight 3 Raider 4; budget 3 3 400" },
            { 35, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry,EliteInfantry; weight 2 Raider 4; weight 3 Raider 4; spd 1.40; budget 3 3 450" },
            { 36, "weight 2 Raider 4; weight 3 Raider 4; spd 1.42; budget 3 3 480" },
            { 37, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry" },
            { 38, "elites 2 3 EliteInfantry; elites 3 3 EliteInfantry,EliteInfantry; weight 2 Raider 4; weight 3 Raider 4; spd 1.40; budget 3 3 450" },
            { 39, "elites 3 3 EliteShieldTank,EliteInfantry,EliteInfantry; weight 2 Raider 4; weight 3 Raider 4; spd 1.45; budget 3 3 650" },   // oyunun son tepesi: EST finalde kalır
            { 40, "budget 3 1 520; budget 2 3 220; spd 1.47" },
        };

        [MenuItem("DiceSiege/Balance 51/Apply to levels")]
        public static void ApplyAllMenu() => Debug.Log(ApplyAll());

        /// <summary>Kampanyanın bütün seviyelerine uygular ve kaydeder; rapor döner.</summary>
        public static string ApplyAll()
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignConfig>(CampaignPath);
            if (campaign == null || campaign.planets == null) return "[BALANCE51] Campaign bulunamadı: " + CampaignPath;
            var sb = new StringBuilder();
            int n = 0, applied = 0;
            foreach (var p in campaign.planets)
            {
                if (p == null || p.levels == null) continue;
                foreach (var l in p.levels)
                {
                    if (l == null) continue;
                    n++;
                    string err;
                    if (Apply(l, n, out err))
                    {
                        EditorUtility.SetDirty(l);
                        applied++;
                    }
                    if (err != null) sb.Append(" L").Append(n).Append(": ").Append(err);
                }
            }
            AssetDatabase.SaveAssets();
            return "[BALANCE51] " + applied + " / " + n + " seviyeye uygulandı." + (sb.Length > 0 ? " Hatalar:" + sb : "");
        }

        /// <summary>Tek seviyeye uygular (varlığı kaydetmez). Tabloda yoksa false.</summary>
        public static bool Apply(LevelConfig l, int number, out string error)
        {
            error = null;
            string cmds;
            if (l == null || !Tweaks.TryGetValue(number, out cmds)) return false;
            foreach (var raw in cmds.Split(';'))
            {
                var c = raw.Trim();
                if (c.Length == 0) continue;
                var p = c.Split(' ');
                string e = Run(l, p);
                if (e != null) error = (error == null ? "" : error + " · ") + c + " (" + e + ")";
            }
            return true;
        }

        private static string Run(LevelConfig l, string[] p)
        {
            switch (p[0])
            {
                case "diff":
                    if (p.Length < 2) return "eksik";
                    l.difficulty = F(p[1]);
                    return null;
                case "hp":
                    if (p.Length < 2) return "eksik";
                    l.enemyHpScale = F(p[1]);
                    return null;
                case "spd":
                    if (p.Length < 2) return "eksik";
                    l.enemySpeedScale = F(p[1]);
                    return null;
                case "weight":
                {
                    if (p.Length < 4) return "eksik";
                    var sec = Section(l, p[1]);
                    if (sec == null) return "bölüm yok";
                    var enemy = Enemy(p[2]);
                    if (enemy == null) return "düşman yok";
                    var roster = sec.roster ?? new WaveEnemyEntry[0];
                    for (int i = 0; i < roster.Length; i++)
                        if (roster[i].enemy == enemy) { roster[i].weight = F(p[3]); return null; }   // WaveEnemyEntry bir struct
                    var list = new List<WaveEnemyEntry>(roster) { new WaveEnemyEntry { enemy = enemy, weight = F(p[3]) } };
                    sec.roster = list.ToArray();
                    return null;
                }
                case "budget":
                {
                    if (p.Length < 4) return "eksik";
                    var w = Wave(l, p[1], p[2]);
                    if (w == null) return "dalga yok";
                    w.budget = F(p[3]);
                    return null;
                }
                case "elites":
                {
                    if (p.Length < 4) return "eksik";
                    var w = Wave(l, p[1], p[2]);
                    if (w == null) return "dalga yok";
                    if (p[3] == "none") { w.elites = new EnemyConfig[0]; return null; }
                    var names = p[3].Split(',');
                    var arr = new EnemyConfig[names.Length];
                    for (int i = 0; i < names.Length; i++)
                    {
                        arr[i] = Enemy(names[i]);
                        if (arr[i] == null) return "düşman yok: " + names[i];
                    }
                    w.elites = arr;
                    return null;
                }
                default:
                    return "bilinmeyen komut";
            }
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static LevelSection Section(LevelConfig l, string s)
        {
            int i = int.Parse(s, CultureInfo.InvariantCulture) - 1;
            return l.sections != null && i >= 0 && i < l.sections.Length ? l.sections[i] : null;
        }

        private static WaveRecipe Wave(LevelConfig l, string s, string w)
        {
            var sec = Section(l, s);
            int i = int.Parse(w, CultureInfo.InvariantCulture) - 1;
            return sec != null && sec.waves != null && i >= 0 && i < sec.waves.Length ? sec.waves[i] : null;
        }

        private static Dictionary<string, EnemyConfig> _enemies;

        private static EnemyConfig Enemy(string name)
        {
            if (_enemies == null)
            {
                _enemies = new Dictionary<string, EnemyConfig>();
                foreach (var guid in AssetDatabase.FindAssets("t:EnemyConfig"))
                {
                    var e = AssetDatabase.LoadAssetAtPath<EnemyConfig>(AssetDatabase.GUIDToAssetPath(guid));
                    if (e != null && !_enemies.ContainsKey(e.name)) _enemies[e.name] = e;
                }
            }
            EnemyConfig r;
            return _enemies.TryGetValue(name, out r) && r != null ? r : null;
        }
    }
}
