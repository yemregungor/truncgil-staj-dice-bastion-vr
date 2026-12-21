using System;
using System.Globalization;
using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>28 (K10): günlük görevin ölçtüğü şey (RunController.LevelEnded ve Market alımı).</summary>
    public enum DailyTaskKind { PlayLevels, WinLevels, KillEnemies, EarnStars, ThreeStarWin, ClearWaves, BuyUpgrades,
        /// <summary>61: yeni görevler (sona eklendi; eski kayıt / varlık sayıları değişmez). 75 (2.1): 7. sıra eskiden "Hazard
        /// kazan" görevi (silindi); yer tutucu, varlıktaki sayılar kaymasın diye (hiç çıkmaz).</summary>
        Retired, BossWins, TriggerFaces, PermanentFaceWins, EarnCrystals }

    /// <summary>61 (K2): görevin çıkma şartı (gün çekilişinde bakılır). 75 (2.1): BossCleared eskiden "Hazard" adındaydı
    /// (aynı sayı: Home Moon'un boss'u geçilmiş).</summary>
    public enum DailyTaskGate { None, BossCleared, PermanentFace, Market }

    /// <summary>28 (K10): günlük ödül (kristal + Flux).</summary>
    [Serializable]
    public class DailyReward
    {
        [Min(0)] public int crystals;
        [Min(0)] public int flux;
    }

    /// <summary>28 (K10): görev şablonu. Metin "{0}" yerine hedefi yazar.</summary>
    [Serializable]
    public class DailyTaskTemplate
    {
        public string id;
        public DailyTaskKind kind;
        [Tooltip("61 (K2): ancak bu şart sağlanınca çıkar (BossCleared: Home Moon'un boss'u geçilmiş; PermanentFace: kalıcı yüzü var; Market: Market'te alınacak bir şey var).")]
        public DailyTaskGate gate;
        [Min(1)] public int target = 1;
        [Min(0)] public int crystals = 50;
        [Tooltip("Ekrandaki metin (İngilizce); {0} = hedef.")]
        public string text = "";

        public string Text => string.Format(DiceSiege.Core.Loc.Culture, string.IsNullOrEmpty(text) ? "{0}" : DiceSiege.Core.Loc.T(text), target);   // 33
    }

    /// <summary>
    /// 28 (Design Session #28, K10): günlük döngünün sayıları. Giriş takvimi (7 gün; kaçırınca sıfırlanmaz, 7'den sonra başa
    /// döner), günde 3 görev (şablon havuzundan, gün numarasıyla tohumlu), üçü bitince Flux, Günlük Sandık (reklam Adım 7'de;
    /// kristal + Flux + o günün ilk koşusunda denenecek bir yüz). İlk değerler; denge sonra.
    /// <para>61 (Design Session #61): görev şartları ve 5 yeni görev, günde 1 ücretsiz değiştirme, haftalık sandık (3 / 6 / 9 görev).</para>
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Daily Config", fileName = "DailyConfig")]
    public class DailyConfig : ScriptableObject
    {
        [Header("Giriş takvimi (7 gün)")]
        public DailyReward[] calendar =
        {
            new DailyReward { crystals = 50 },
            new DailyReward { crystals = 75 },
            new DailyReward { flux = 10 },
            new DailyReward { crystals = 100 },
            new DailyReward { flux = 15 },
            new DailyReward { crystals = 125 },
            new DailyReward { crystals = 150, flux = 40 },
        };

        [Header("Günlük görevler")]
        [Min(1)] public int tasksPerDay = 3;
        public DailyTaskTemplate[] tasks =
        {
            new DailyTaskTemplate { id = "play_levels", kind = DailyTaskKind.PlayLevels, target = 3, crystals = 40, text = "Play {0} levels" },
            new DailyTaskTemplate { id = "win_levels", kind = DailyTaskKind.WinLevels, target = 2, crystals = 50, text = "Win {0} levels" },
            new DailyTaskTemplate { id = "kill_enemies", kind = DailyTaskKind.KillEnemies, target = 150, crystals = 50, text = "Defeat {0} enemies" },
            new DailyTaskTemplate { id = "earn_stars", kind = DailyTaskKind.EarnStars, target = 6, crystals = 50, text = "Earn {0} stars" },
            new DailyTaskTemplate { id = "three_star", kind = DailyTaskKind.ThreeStarWin, target = 1, crystals = 60, text = "Win a level with 3 stars" },
            new DailyTaskTemplate { id = "clear_waves", kind = DailyTaskKind.ClearWaves, target = 20, crystals = 40, text = "Clear {0} waves" },
            new DailyTaskTemplate { id = "buy_upgrade", kind = DailyTaskKind.BuyUpgrades, gate = DailyTaskGate.Market, target = 1, crystals = 40, text = "Buy {0} Market upgrade" },
            // 61 (K2)
            new DailyTaskTemplate { id = "defeat_boss", kind = DailyTaskKind.BossWins, gate = DailyTaskGate.BossCleared, target = 1, crystals = 60, text = "Defeat a boss" },
            new DailyTaskTemplate { id = "trigger_faces", kind = DailyTaskKind.TriggerFaces, target = 40, crystals = 40, text = "Trigger faces {0} times" },
            new DailyTaskTemplate { id = "permanent_win", kind = DailyTaskKind.PermanentFaceWins, gate = DailyTaskGate.PermanentFace, target = 1, crystals = 50, text = "Win with a permanent face" },
            new DailyTaskTemplate { id = "earn_crystals", kind = DailyTaskKind.EarnCrystals, target = 250, crystals = 40, text = "Earn {0} crystals" },
        };
        [Tooltip("61 (K3): günde ücretsiz görev değiştirme hakkı.")]
        [Min(0)] public int rerollsPerDay = 1;
        [Tooltip("Üç görev de bitince alınan Flux.")]
        [Min(0)] public int allTasksFlux = 10;

        [Header("Günlük Sandık")]
        public DailyReward chest = new DailyReward { crystals = 40, flux = 5 };
        [Tooltip("Sandıktan o günün ilk koşusunda denenecek bir yüz çıkar (henüz açılmamış; hepsi açıksa Hangar'da alınmamış).")]
        public bool chestTaster = true;
        [Tooltip("61: denenecek yüz kalmadıysa (hepsi açık ve alınmış) tadım yerine verilen kristal.")]
        [Min(0)] public int tasterFallbackCrystals = 25;

        [Header("Haftalık sandık (61, K1)")]
        [Tooltip("Basamaklar: haftada alınan günlük görev sayısı (artan). Hafta pazartesi başlar.")]
        public int[] weeklySteps = { 3, 6, 9 };
        [Tooltip("Basamakların ödülü (weeklySteps ile aynı sırada).")]
        public DailyReward[] weeklyRewards =
        {
            new DailyReward { flux = 10 },
            new DailyReward { crystals = 100 },
            new DailyReward { crystals = 150, flux = 25 },
        };

        public int WeeklyGoal => weeklySteps != null && weeklySteps.Length > 0 ? weeklySteps[weeklySteps.Length - 1] : 0;

        public DailyTaskTemplate Task(string id)
        {
            if (tasks == null || string.IsNullOrEmpty(id)) return null;
            foreach (var t in tasks) if (t != null && t.id == id) return t;
            return null;
        }
    }
}
