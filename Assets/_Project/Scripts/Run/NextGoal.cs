using DiceSiege.Core;
using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Run
{
    /// <summary>75 (4.1): kampanyada sıradaki ödül (seviye sonu ve menü "SIRADAKİ" satırı).</summary>
    public struct NextGoalInfo
    {
        public bool Valid;
        /// <summary>Ödülü veren seviyenin global numarası.</summary>
        public int TargetNumber;
        /// <summary>Oynanacak sıradaki seviyeden ödüle kadar geçilecek seviye (ödül seviyesi dahil).</summary>
        public int LevelsLeft;
        /// <summary>Önceki ödülden bu ödüle ilerleme (0..1; oynanacak seviye de sayılır: "başlanmış" görünür).</summary>
        public float Fill;
        /// <summary>Oyuncu bir seviye önce neredeydi (çubuğun animasyonu bundan başlar).</summary>
        public float FillBefore;
        /// <summary>Ödülün metni (çevrilmiş, büyük harf).</summary>
        public string Reward;
    }

    /// <summary>
    /// 75 (4.1, Design Session: seviye / oturum sonu): oyuncunun sıradaki açılımı. Kampanya sırasıyla, geçilmemiş ilk seviyeden
    /// başlayarak ödül veren ilk seviye aranır: yeni yüz, yeni eşya, İkmal, Günlük, Hangar, boss'ta ek zar ya da yeni gezegen.
    /// İlerleme çubuğu önceki ödülden sayılır (Kivetz ve ark. 2006, \"goal gradient\": hedefe yaklaşan hızlanır; başlanmış görünen
    /// çubuk tamamlanmayı hızlandırır). Kampanya bitmişse Valid = false.
    /// </summary>
    public static class NextGoal
    {
        public static NextGoalInfo For(CampaignConfig c, ProgressData d, FtueSystem ftue)
        {
            var info = new NextGoalInfo();
            if (c == null || d == null) return info;
            var start = Progression.NextLevel(c, d);
            if (!start.IsValid || Progression.IsCleared(d, c.Level(start))) return info;   // kampanya bitti
            int from = c.Number(start);
            int total = TotalLevels(c);
            int target = -1;
            string reward = null;
            for (int n = from; n <= total && reward == null; n++)
            {
                reward = RewardOf(c, n, ftue);
                if (reward != null) target = n;
            }
            if (target < 0) return info;
            int prev = 0;
            for (int n = from - 1; n >= 1; n--)
                if (RewardOf(c, n, ftue) != null) { prev = n; break; }
            int span = Mathf.Max(1, target - prev);
            info.Valid = true;
            info.TargetNumber = target;
            info.LevelsLeft = target - from + 1;
            info.Fill = Mathf.Clamp01((from - prev) / (float)(span + 1));
            info.FillBefore = Mathf.Clamp01((from - 1 - prev) / (float)(span + 1));
            info.Reward = reward;
            return info;
        }

        /// <summary>75 (4.4): bu kadar ya da fazla ilk geçiş kristali "ödül" sayılır (boss hariç: L13 / 19 / 27 / 33, 160–165).</summary>
        public const int BonusCrystals = 150;   // boss hariç; olağan seviyeler 20–110

        /// <summary>Seviyenin (global numara) ilk geçiş ödülü; yoksa null.</summary>
        public static string RewardOf(CampaignConfig c, int number, FtueSystem ftue)
        {
            var r = c.FromNumber(number);
            var lv = c.Level(r);
            if (lv == null) return null;
            var parts = new System.Collections.Generic.List<string>(2);
            if (lv.unlockFaces != null)
                foreach (var f in lv.unlockFaces)
                    if (f != null) parts.Add(Loc.F("NEW FACE: {0}", Loc.TU(f.displayName)));
            if (lv.unlockItems != null)
                foreach (var it in lv.unlockItems)
                    if (it != null) parts.Add(Loc.F("NEW ITEM: {0}", Loc.TU(it.displayName)));
            if (lv.unlocksShop) parts.Add(Loc.T("SUPPLY DROP"));
            if (ftue != null && number == ftue.DailyUnlockLevel) parts.Add(Loc.T("DAILY"));
            if (ftue != null && number == ftue.HangarUnlockLevel) parts.Add(Loc.T("HANGAR"));
            var pl = c.Planet(r.planet);
            // 75 (4.4): ara ödüller (Hangar yuvası, Flux, büyük ilk geçiş kristali): açılımlar arasında 2 seviyeden uzun boşluk kalmasın
            if (lv.unlocksHangarSlot > 1) parts.Add(Loc.F("HANGAR SLOT LV {0}", lv.unlocksHangarSlot));
            if (lv.firstClearFlux > 0) parts.Add(Loc.F("+{0} FLUX", lv.firstClearFlux));
            if (lv.firstClearCrystals >= BonusCrystals && !(pl != null && r.level == pl.LevelCount - 1))   // boss'un kendi ödülleri var
                parts.Add(Loc.F("+{0} CRYSTALS", Mathf.RoundToInt(lv.firstClearCrystals * (pl != null ? pl.CrystalScale : 1f))));
            if (pl != null && r.level == pl.LevelCount - 1)   // gezegenin son seviyesi (boss)
            {
                if (pl.bossDiceReward > 0) parts.Add(Loc.T("EXTRA DIE"));
                var next = c.Planet(r.planet + 1);
                if (next != null && next.LevelCount > 0) parts.Add(Loc.F("NEW PLANET: {0}", Loc.TU(next.displayName)));
            }
            return parts.Count > 0 ? string.Join("  +  ", parts.ToArray()) : null;
        }

        private static int TotalLevels(CampaignConfig c)
        {
            int n = 0;
            for (int p = 0; p < c.PlanetCount; p++) if (c.Planet(p) != null) n += c.Planet(p).LevelCount;
            return n;
        }
    }
}
