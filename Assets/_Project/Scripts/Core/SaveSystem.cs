using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace DiceSiege.Core
{
    /// <summary>
    /// Bir seviyenin kalıcı ilerlemesi (24, v3). Açılma kayıttan türetilir (Level n, Level n−1 geçilince; Progression).
    /// </summary>
    [Serializable]
    public class LevelProgress
    {
        public string id;
        /// <summary>Normal versiyonda en iyi yıldız (0: hiç geçilmedi).</summary>
        public int bestStars;
        /// <summary>Geçilen en yüksek Hazard basamağı (0 yok, 1 Hazard, 2 Hazard II…; taç). 75 (2.1): Hazard silindi; alan eski
        /// oyuncuların kaydında kalır (ilerleme kaybolmasın), yazılmaz, okunmaz.</summary>
        public int topTier;
        /// <summary>Başlatılan koşu sayısı.</summary>
        public int plays;
        /// <summary>Kazanılan koşu sayısı (Hazard dahil).</summary>
        public int wins;
        /// <summary>Ulaşılan en ileri dalga.</summary>
        public int bestWave;
        /// <summary>Mobil sürümün alanı (reklamla açılan destek); VR sürümünde kullanılmaz, kayıt biçimi aynı kalsın diye duruyor.</summary>
        public int assist;
    }

    /// <summary>Bir gezegenin kalıcı ilerlemesi (24, v3): alınan yıldız sandıkları.</summary>
    [Serializable]
    public class PlanetProgress
    {
        public string id;
        /// <summary>Alınan sandık sayısı (CampaignConfig.starChests sırasıyla).</summary>
        public int chestsClaimed;
    }

    /// <summary>
    /// 49 (Design Session #49, K4 / K5 / K7): bir arenanın (gezegenin) sonsuz rekorları, telefonda. Sürüm 4 içinde eklendi
    /// (eski kayıtta liste boş; eski sürüm bu alanı yok sayar). Rekorlar ayrı ayrı (en iyi dalga, en çok öldürme, en yüksek vuruş,
    /// en uzun süre; farklı koşulardan olabilir). Her dalga temizlenince ve koşu bitince yazılır.
    /// </summary>
    [Serializable]
    public class EndlessRecord
    {
        /// <summary>Gezegenin kimliği (PlanetConfig.id).</summary>
        public string id;
        /// <summary>Ulaşılan en ileri dalga.</summary>
        public int bestWave;
        /// <summary>Bir koşuda en çok öldürme.</summary>
        public int bestKills;
        /// <summary>En yüksek tek vuruş.</summary>
        public float bestHit;
        /// <summary>En uzun koşu (oyun zamanı, sn).</summary>
        public float bestSeconds;
        /// <summary>Başlatılan koşu sayısı.</summary>
        public int runs;
    }

    /// <summary>Bir meta düğümünün seviyesi (14, v2).</summary>
    [Serializable]
    public class MetaLevel
    {
        public string id;
        public int level;
    }

    /// <summary>28 (Design Session #28, K10): bugünün bir görevi.</summary>
    [Serializable]
    public class DailyTaskState
    {
        /// <summary>Şablonun kimliği (DailyConfig.tasks).</summary>
        public string id;
        public int progress;
        public bool claimed;
    }

    /// <summary>
    /// 28 (K10): günlük döngünün kaydı. Günler yerel tarihten (DailySystem.Today: 01.01.2020'den beri gün); -1 hiç.
    /// </summary>
    [Serializable]
    public class DailyProgress
    {
        /// <summary>Görülen en ileri gün (saat geri alınırsa yeni ödül bu güne kadar açılmaz).</summary>
        public int lastSeenDay = -1;
        /// <summary>Takvimden alınan gün sayısı (toplam; takvimin günü = bu % 7) ve son alındığı gün.</summary>
        public int calendarClaims;
        public int calendarDay = -1;
        /// <summary>Görevlerin günü, bugünün 3 görevi, üçü bitince Flux bonusu alındı mı.</summary>
        public int tasksDay = -1;
        public List<DailyTaskState> tasks = new List<DailyTaskState>();
        public bool bonusClaimed;
        /// <summary>Günlük Sandık'ın açıldığı gün; tadım yüzü (FaceConfig.id), günü, kullanıldı mı.</summary>
        public int chestDay = -1;
        public string taster = "";
        public int tasterDay = -1;
        public bool tasterUsed;
        /// <summary>Mobil sürümün alanları (reklamla Flux); VR sürümünde kullanılmaz, kayıt biçimi aynı kalsın diye duruyor.</summary>
        public int fluxAdDay = -1;
        public int fluxAds;
        /// <summary>61 (K1): haftalık sandık: haftanın sırası (pazartesi başlar), bu hafta alınan görev, alınan basamaklar (bit).
        /// Eski kayıtta -1 / 0.</summary>
        public int weekIndex = -1;
        public int weekTasks;
        public int weekClaimed;
        /// <summary>61 (K3): görev değiştirmenin günü ve o gün kullanılan hak.</summary>
        public int rerollDay = -1;
        public int rerolls;
    }

    /// <summary>
    /// 30 (Design Session #30): ilk açılışın kaydı. <see cref="seen"/>: tamamlanan dersler, görülen tek seferlik işaretler ve
    /// gönderilen ftue_step adımları (kimlik). <see cref="version"/> 0: henüz kurulmadı (eski kayıt ya da yeni ilerleme);
    /// FtueSystem ilk açılışta 1 yapar, seviye geçilmiş eski kayıtta dersleri görülmüş sayar (K10).
    /// </summary>
    [Serializable]
    public class FtueProgress
    {
        public int version;
        public List<string> seen = new List<string>();
    }

    /// <summary>Genel istatistik (12, 3b).</summary>
    [Serializable]
    public class ProgressTotals
    {
        public int runs;
        public int wins;
        public int kills;
        public float bestHit;
        public float playSeconds;
        /// <summary>Toplam kazanılan kristal (14, v2; harcananlar düşülmez).</summary>
        public int crystalsEarned;
        /// <summary>28: toplam kazanılan Flux (harcananlar düşülmez; Hangar sekmesi bununla görünür).</summary>
        public int fluxEarned;
    }

    /// <summary>59: bir yüzün kullanımı (koşularda tetiklenme, yankılar hariç) ve açılan ustalık basamağı (0–3).</summary>
    [Serializable]
    public class FaceStat
    {
        public string id;
        public int uses;
        public int mastery;
    }

    /// <summary>
    /// 59 (Design Session #59, K1): kişiselleştirme. Sahip olunan kozmetikler (StyleConfig kimlikleri), zar başına seçili kaplama
    /// (sıra = zar; "" varsayılan), seçili atış izi ve nişan çizgisi ("" varsayılan), yüz başına kullanım ve ustalık.
    /// Sürüm 4 içinde eklendi (eski kayıtta boş). 75 (2.2): kozmetikler kalktı; owned / dieSkins / trail / aim durur, okunmaz
    /// (sürüm 6 taşıması Flux'la alınanları iade etti). Yüz kullanımı ve ustalığı (faces) kullanılıyor.
    /// </summary>
    [Serializable]
    public class StyleProgress
    {
        public List<string> owned = new List<string>();
        public List<string> dieSkins = new List<string>();
        public string trail = "";
        public string aim = "";
        public List<FaceStat> faces = new List<FaceStat>();

        public bool Owns(string id) => !string.IsNullOrEmpty(id) && owned != null && owned.Contains(id);

        /// <summary>Yüzün kaydı; <paramref name="create"/> ise yoksa ekler.</summary>
        public FaceStat Face(string id, bool create)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (faces == null) faces = new List<FaceStat>();
            foreach (var f in faces) if (f != null && f.id == id) return f;
            if (!create) return null;
            var n = new FaceStat { id = id };
            faces.Add(n);
            return n;
        }
    }

    /// <summary>59 (K2): bir başarımın ödülü alındı mı (ilerleme kayıttan türetilir).</summary>
    [Serializable]
    public class GoalState
    {
        public string id;
        public bool claimed;
    }

    /// <summary>
    /// 59 (K2): başarımlar ve Günlük Meydan Okuma. Meydan Okuma: son tamamlanan gün, seri (art arda günler), en uzun seri,
    /// toplam tamamlama. Sürüm 4 içinde eklendi (eski kayıtta boş / -1).
    /// </summary>
    [Serializable]
    public class GoalProgress
    {
        public List<GoalState> goals = new List<GoalState>();
        public int challengeDay = -1;
        public int challengeStreak;
        public int challengeBest;
        public int challengeTotal;

        public bool Claimed(string id)
        {
            if (string.IsNullOrEmpty(id) || goals == null) return false;
            foreach (var g in goals) if (g != null && g.id == id) return g.claimed;
            return false;
        }

        public void SetClaimed(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (goals == null) goals = new List<GoalState>();
            foreach (var g in goals) if (g != null && g.id == id) { g.claimed = true; return; }
            goals.Add(new GoalState { id = id, claimed = true });
        }
    }

    /// <summary>
    /// Kalıcı ilerleme (12, 3b; geliştirici kararı: sadece ilerleme, koşu ortası kayıt yok); genel istatistik.
    /// 14 (sürüm 2): kristal (kalıcı para), meta düğüm seviyeleri.
    /// 24 (sürüm 3): seviye başına en iyi yıldız, en yüksek Hazard basamağı, oynama / kazanma, en ileri dalga; gezegen başına alınan
    /// yıldız sandıkları. Açık seviyeler kaydedilmez, kayıttan türetilir (Progression). 12–23'ün arena ilerlemesi taşınmadı; eski
    /// dosyadaki "arenas" alanı okunurken yok sayılır, ilk yazımda düşer (Adım 7).
    /// </summary>
    [Serializable]
    public class ProgressData
    {
        public int version = SaveSystem.Version;
        /// <summary>Seviye başına ilerleme (24, v3).</summary>
        public List<LevelProgress> levels = new List<LevelProgress>();
        /// <summary>Gezegen başına ilerleme (24, v3).</summary>
        public List<PlanetProgress> planets = new List<PlanetProgress>();
        public ProgressTotals totals = new ProgressTotals();
        /// <summary>Harcanabilir kristal (14).</summary>
        public int crystals;
        /// <summary>Meta ağacı: alınan düğümlerin seviyeleri (14). Olmayan düğüm seviye 0.</summary>
        public List<MetaLevel> meta = new List<MetaLevel>();
        /// <summary>28 (Design Session #28, K7): premium para Flux. Sürüm 4 içinde eklendi (eski kayıtta 0).</summary>
        public int flux;
        /// <summary>28 (K8): Flux'la alınmış kalıcı yüzler (FaceConfig.id).</summary>
        public List<string> ownedFaces = new List<string>();
        /// <summary>28 (K8): zar başına takılı kalıcı yüz (sıra = zar: A, B, C, D; "" boş).</summary>
        public List<string> hangar = new List<string>();
        /// <summary>75 (4.4): zar başına Hangar yuvasının seviyesi (1–3; yoksa ya da 0 ise 1). Sürüm 6 içinde eklendi (eklemeli).</summary>
        public List<int> hangarLv = new List<int>();
        /// <summary>28 (K10): günlük döngü (giriş takvimi, görevler, Günlük Sandık). Sürüm 4 içinde eklendi.</summary>
        public DailyProgress daily = new DailyProgress();
        /// <summary>30 (K10): ilk açılış (dersler, işaretler, ftue_step). Sürüm 4 içinde eklendi.</summary>
        public FtueProgress ftue = new FtueProgress();
        /// <summary>49: arena başına sonsuz rekorları. Sürüm 4 içinde eklendi.</summary>
        public List<EndlessRecord> endless = new List<EndlessRecord>();
        /// <summary>57: Market'te yeni zarlar sıfırdan (geliştirici, 18.10.2026). Eski kural (28 K4) boss'tan gelen zarı önceki
        /// katmanın tavanında veriyordu; o seviyeler kayda bir kez yazıldı mı (MetaSystem.MigrateDieFloors). Eski kayıtta false.</summary>
        public bool dieFloorMigrated;
        /// <summary>59: kişiselleştirme (kozmetik, yüz kullanımı ve ustalığı). Sürüm 4 içinde eklendi.</summary>
        public StyleProgress style = new StyleProgress();
        /// <summary>59: başarımlar ve Günlük Meydan Okuma. Sürüm 4 içinde eklendi.</summary>
        public GoalProgress goals = new GoalProgress();

        /// <summary>49: arenanın sonsuz kaydı; yoksa null.</summary>
        public EndlessRecord FindEndless(string id)
        {
            if (endless == null || string.IsNullOrEmpty(id)) return null;
            foreach (var e in endless) if (e != null && e.id == id) return e;
            return null;
        }

        /// <summary>49: arenanın sonsuz kaydı; yoksa oluşturur.</summary>
        public EndlessRecord GetEndless(string id)
        {
            var e = FindEndless(id);
            if (e != null) return e;
            if (endless == null) endless = new List<EndlessRecord>();
            e = new EndlessRecord { id = id };
            endless.Add(e);
            return e;
        }

        /// <summary>30: ilk açılışta bu kimlik görüldü / tamamlandı mı.</summary>
        public bool FtueSeen(string id) => !string.IsNullOrEmpty(id) && ftue != null && ftue.seen != null && ftue.seen.Contains(id);

        /// <summary>30: kimliği görüldü olarak yazar (kaydetmez). Yeni eklendiyse true.</summary>
        public bool MarkFtue(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (ftue == null) ftue = new FtueProgress();
            if (ftue.seen == null) ftue.seen = new List<string>();
            if (ftue.seen.Contains(id)) return false;
            ftue.seen.Add(id);
            return true;
        }

        /// <summary>28: yüz alınmış mı.</summary>
        public bool OwnsFace(string id) => !string.IsNullOrEmpty(id) && ownedFaces != null && ownedFaces.Contains(id);

        /// <summary>28: zarın kalıcı yüzü (yoksa "").</summary>
        public string HangarFace(int die) => hangar != null && die >= 0 && die < hangar.Count && hangar[die] != null ? hangar[die] : "";

        /// <summary>28: zarın kalıcı yüzünü yazar ("" çıkarır).</summary>
        public void SetHangarFace(int die, string id)
        {
            if (die < 0) return;
            if (hangar == null) hangar = new List<string>();
            while (hangar.Count <= die) hangar.Add("");
            hangar[die] = id ?? "";
        }

        /// <summary>75 (4.4): zarın Hangar yuvasının seviyesi (en az 1).</summary>
        public int HangarSlotLevel(int die) => hangarLv != null && die >= 0 && die < hangarLv.Count && hangarLv[die] > 1 ? hangarLv[die] : 1;

        /// <summary>75 (4.4): yuva seviyesini yazar (kaydetmez).</summary>
        public void SetHangarSlotLevel(int die, int level)
        {
            if (die < 0) return;
            if (hangarLv == null) hangarLv = new List<int>();
            while (hangarLv.Count <= die) hangarLv.Add(1);
            hangarLv[die] = Mathf.Max(1, level);
        }

        /// <summary>Düğümün seviyesi (yoksa 0).</summary>
        public int MetaLevelOf(string id)
        {
            if (meta == null || string.IsNullOrEmpty(id)) return 0;
            foreach (var m in meta) if (m != null && m.id == id) return m.level;
            return 0;
        }

        /// <summary>Düğümün seviyesini yazar.</summary>
        public void SetMetaLevel(string id, int level)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (meta == null) meta = new List<MetaLevel>();
            foreach (var m in meta)
                if (m != null && m.id == id) { m.level = level; return; }
            meta.Add(new MetaLevel { id = id, level = level });
        }

        /// <summary>Seviyenin kaydı; yoksa null (24).</summary>
        public LevelProgress FindLevel(string id)
        {
            if (levels == null || string.IsNullOrEmpty(id)) return null;
            foreach (var l in levels) if (l != null && l.id == id) return l;
            return null;
        }

        /// <summary>Seviyenin kaydı; yoksa oluşturur (24).</summary>
        public LevelProgress GetLevel(string id)
        {
            var l = FindLevel(id);
            if (l != null) return l;
            if (levels == null) levels = new List<LevelProgress>();
            l = new LevelProgress { id = id };
            levels.Add(l);
            return l;
        }

        /// <summary>Gezegenin kaydı; yoksa null (24).</summary>
        public PlanetProgress FindPlanet(string id)
        {
            if (planets == null || string.IsNullOrEmpty(id)) return null;
            foreach (var p in planets) if (p != null && p.id == id) return p;
            return null;
        }

        /// <summary>Gezegenin kaydı; yoksa oluşturur (24).</summary>
        public PlanetProgress GetPlanet(string id)
        {
            var p = FindPlanet(id);
            if (p != null) return p;
            if (planets == null) planets = new List<PlanetProgress>();
            p = new PlanetProgress { id = id };
            planets.Add(p);
            return p;
        }

        /// <summary>Hiç koşu başlatılmamış (ilk açılış: menü atlanır, doğrudan Level 1).</summary>
        public bool IsFresh => (totals == null || totals.runs == 0) && (levels == null || levels.Count == 0);
    }

    /// <summary>Kaydın nereden okunduğu.</summary>
    public enum SaveSource
    {
        /// <summary>Ana dosya sağlam.</summary>
        Main,
        /// <summary>Yazım yarıda kalmıştı; tamamlanmış geçici dosya kullanıldı.</summary>
        Temp,
        /// <summary>Ana dosya bozuk ya da yok; yedekten.</summary>
        Backup,
        /// <summary>Kayıt yok (ilk açılış) ya da hepsi bozuk: sıfırdan.</summary>
        Fresh
    }

    /// <summary>
    /// İlerleme kaydı (12, 3b; GDD 13.3): JSON, Application.persistentDataPath. Güvenli yazım: önce geçici dosya
    /// (.tmp), sonra ana dosyanın yerine geçer; sağlam ana dosya bir önceki sürüm olarak yedeğe (.bak) alınır.
    /// Zarf: sürüm + checksum (FNV-1a 64) + veri. Okuma sırası: ana → geçici → yedek → sıfırdan.
    /// Sürüm eskiyse Migrate yükseltir (14: sürüm 1 → 2: kristal 0, meta boş; 24: 2 → 3: seviyeler boş başlar, arena ilerlemesi
    /// okunmaz; 28: 3 → 4: eski Market iade edilir). Editörde test
    /// dosyası SessionState ile seçilebilir, gerçek ilerleme bozulmaz (UseTestFile).
    /// </summary>
    public static class SaveSystem
    {
        public const int Version = 6;   // 75 (2.0): yüz sadeleştirme taşıması (from < 5); 75 (2.2): STYLE iadesi (from < 6)
        public const string DefaultFile = "progress.json";
        private const string EditorOverrideKey = "DiceSiege.SaveFile";

        [Serializable]
        private class Envelope
        {
            public int version;
            public string checksum;
            public string data;
        }

        /// <summary>Kullanılan dosya adı (editörde test dosyası olabilir).</summary>
        public static string ActiveFile
        {
            get
            {
#if UNITY_EDITOR
                string o = UnityEditor.SessionState.GetString(EditorOverrideKey, "");
                if (!string.IsNullOrEmpty(o)) return o;
#endif
                return DefaultFile;
            }
        }

#if UNITY_EDITOR
        /// <summary>Editör testleri: bu oturumda başka dosya kullan (null: gerçek dosyaya dön). Play'e girmeden önce çağrılır.</summary>
        public static void UseTestFile(string file) => UnityEditor.SessionState.SetString(EditorOverrideKey, file ?? "");
#endif

        public static string PathFor(string file) => Path.Combine(Application.persistentDataPath, file);

        /// <summary>İlerlemeyi okur. Bozuksa sırayla geçici dosya ve yedek denenir; hiçbiri yoksa boş ilerleme.</summary>
        public static ProgressData Load(string file, out SaveSource source)
        {
            string path = PathFor(file);
            if (TryRead(path, out var data)) { source = SaveSource.Main; return data; }
            bool mainExists = File.Exists(path);
            if (TryRead(path + ".tmp", out data))
            {
                source = SaveSource.Temp;
                Debug.LogWarning("[SAVE] " + file + (mainExists ? " corrupt" : " missing") + ", using completed temp file");
                return data;
            }
            if (TryRead(path + ".bak", out data))
            {
                source = SaveSource.Backup;
                Debug.LogWarning("[SAVE] " + file + (mainExists ? " corrupt" : " missing") + ", restored from backup");
                return data;
            }
            source = SaveSource.Fresh;
            if (mainExists) Debug.LogWarning("[SAVE] " + file + " corrupt and no valid backup, starting fresh");
            return new ProgressData();
        }

        /// <summary>İlerlemeyi güvenli yazar. Başarısızsa false (ana dosya ve yedek bozulmaz).</summary>
        public static bool Save(ProgressData data, string file)
        {
            if (data == null) return false;
            string path = PathFor(file), tmp = path + ".tmp", bak = path + ".bak";
            try
            {
                data.version = Version;
                string json = JsonUtility.ToJson(data);
                string env = JsonUtility.ToJson(new Envelope { version = Version, checksum = Checksum(json), data = json });
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(tmp, env, new UTF8Encoding(false));
                // yedek hep sağlam bir önceki sürüm: bozuk ana dosya yedeğin üstüne yazılmaz
                if (File.Exists(path))
                {
                    if (TryRead(path, out _)) File.Copy(path, bak, true);
                    File.Delete(path);
                }
                File.Move(tmp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[SAVE] write failed (" + file + "): " + e.Message);
                return false;
            }
        }

        /// <summary>Kaydı ve yedeklerini siler (geliştirme: ilerlemeyi sıfırla, test dosyaları).</summary>
        public static void Delete(string file)
        {
            string path = PathFor(file);
            foreach (var p in new[] { path, path + ".tmp", path + ".bak" })
            {
                try { if (File.Exists(p)) File.Delete(p); }
                catch (Exception e) { Debug.LogWarning("[SAVE] delete failed: " + p + " " + e.Message); }
            }
        }

        private static bool TryRead(string path, out ProgressData data)
        {
            data = null;
            try
            {
                if (!File.Exists(path)) return false;
                string text = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrEmpty(text)) return false;
                var env = JsonUtility.FromJson<Envelope>(text);
                if (env == null || string.IsNullOrEmpty(env.data) || env.checksum != Checksum(env.data)) return false;
                data = JsonUtility.FromJson<ProgressData>(env.data);
                if (data == null) return false;
                data = Migrate(data, env.version);
                return data != null;
            }
            catch (Exception)
            {
                data = null;
                return false;
            }
        }

        /// <summary>Eski sürümü günceller. Yeni alanlar varsayılanla gelir (JsonUtility); veri biçimi değişirse burada.</summary>
        private static ProgressData Migrate(ProgressData d, int from)
        {
            if (d.totals == null) d.totals = new ProgressTotals();
            if (d.meta == null) d.meta = new List<MetaLevel>();
            d.meta.RemoveAll(m => m == null || string.IsNullOrEmpty(m.id));
            if (d.levels == null) d.levels = new List<LevelProgress>();
            d.levels.RemoveAll(l => l == null || string.IsNullOrEmpty(l.id));
            if (d.planets == null) d.planets = new List<PlanetProgress>();
            d.planets.RemoveAll(p => p == null || string.IsNullOrEmpty(p.id));
            // 28: Flux ve Hangar sürüm 4 içinde eklendi (alan yoksa 0 / boş)
            if (d.ownedFaces == null) d.ownedFaces = new List<string>();
            d.ownedFaces.RemoveAll(string.IsNullOrEmpty);
            if (d.hangar == null) d.hangar = new List<string>();
            if (d.flux < 0) d.flux = 0;
            if (d.daily == null) d.daily = new DailyProgress();
            if (d.daily.tasks == null) d.daily.tasks = new List<DailyTaskState>();
            d.daily.tasks.RemoveAll(t => t == null || string.IsNullOrEmpty(t.id));
            if (d.daily.taster == null) d.daily.taster = "";
            // 30: ilk açılış sürüm 4 içinde eklendi (alan yoksa sürüm 0: FtueSystem kurar)
            if (d.ftue == null) d.ftue = new FtueProgress();
            if (d.ftue.seen == null) d.ftue.seen = new List<string>();
            d.ftue.seen.RemoveAll(string.IsNullOrEmpty);
            // 49: sonsuz rekorları sürüm 4 içinde eklendi (alan yoksa boş)
            if (d.endless == null) d.endless = new List<EndlessRecord>();
            d.endless.RemoveAll(e => e == null || string.IsNullOrEmpty(e.id));
            // 59: kişiselleştirme, başarımlar, Meydan Okuma sürüm 4 içinde eklendi (alan yoksa boş)
            if (d.style == null) d.style = new StyleProgress();
            if (d.style.owned == null) d.style.owned = new List<string>();
            d.style.owned.RemoveAll(string.IsNullOrEmpty);
            if (d.style.dieSkins == null) d.style.dieSkins = new List<string>();
            if (d.style.trail == null) d.style.trail = "";
            if (d.style.aim == null) d.style.aim = "";
            if (d.style.faces == null) d.style.faces = new List<FaceStat>();
            d.style.faces.RemoveAll(f => f == null || string.IsNullOrEmpty(f.id));
            if (d.goals == null) d.goals = new GoalProgress();
            if (d.goals.goals == null) d.goals.goals = new List<GoalState>();
            d.goals.goals.RemoveAll(g => g == null || string.IsNullOrEmpty(g.id));
            // from < 2 (14): kristal 0, meta boş (JsonUtility varsayılanı). Arena basamağı dönüşümü 24'te arenalarla birlikte kalktı.
            // from < 3 (24): arena ilerlemesi seviyelere taşınmaz (oyun yayında değil; geliştirici: "sıfırdan kur").
            // Kristal, Market seviyeleri ve istatistik aynen kalır; seviyeler boş başlar.
            // from < 4 (28): Market yeniden kuruldu (zar başına + katman): eski Market'e harcanan kristalin hepsi geri verilir,
            // seviyeler sıfırlanır (eski fiyatlar sabit tabloda; varlıklar değişse de iade aynı kalır).
            if (from < 4 && d.meta.Count > 0)
            {
                int refund = 0;
                foreach (var m in d.meta)
                    if (m != null && OldMarketPrices.TryGetValue(m.id, out var prices))
                        for (int l = 1; l <= Mathf.Min(m.level, prices.Length); l++) refund += prices[l - 1];
                d.meta.Clear();
                d.crystals += refund;
                if (refund > 0) Debug.Log("[SAVE] v" + from + " -> v4: old Market refunded +" + refund + " crystals (" + d.crystals + ")");
            }
            // from < 5 (75, 2.0): 16 yüz 12'ye indi (Glacier → Cryo Nova, Gale → Shockwave, Acid Cloud → Eruption, Salvage → Plasma
            // Blast). Çıkan yüzün Market seviyesine harcanan kristal iade; Hangar'da sahip olunan / takılı yüz yerine geçen yüze
            // (o zaten sahipliyse Flux iadesi); yüz ustalığı yerine geçen yüze (kullanım toplanır, büyük basamak kalır, kalan
            // basamağın kristali iade). Seviye, yıldız, kristal, Flux, Market'in geri kalanı aynen.
            if (from < 5) MigrateFaces20(d);
            // from < 6 (75, 2.2): STYLE kalktı. Flux'la alınmış kozmetiklerin bedeli Flux olarak geri; sahiplik ve takılı alanları
            // kayıtta durur (okunmaz), zarlar varsayılan görünüşte. Kazanılan (ücretsiz) kozmetiklerin iadesi yok.
            if (from < 6) MigrateStyle22(d);
            if (d.crystals < 0) d.crystals = 0;
            d.version = Version;
            return d;
        }

        /// <summary>75 (2.0): çıkan yüz → yerine geçen yüz (kimlikler).</summary>
        public static readonly Dictionary<string, string> RetiredFaces = new Dictionary<string, string>
        {
            { "glacier", "frost_nova" }, { "gale", "shockwave" }, { "poison_cloud", "eruption" }, { "gold", "fireball" }
        };

        // 75: taşımanın kullandığı fiyatlar (2.0 öncesi; varlık değişse de iade aynı kalır)
        private static readonly int[] FaceLevelPrices20 = { 70, 150, 270, 450 };   // Sv2..Sv5 (EconomyConfig.faceUpgradePrices)
        private const int PermanentFacePrice20 = 120;                              // Flux (EconomyConfig.permanentFacePrice)
        private static readonly int[] MasteryCrystals20 = { 200, 500, 1000 };       // StyleConfig.masteryCrystals

        private static void MigrateFaces20(ProgressData d)
        {
            int crystals = 0, flux = 0;
            var log = new StringBuilder();
            foreach (var kv in RetiredFaces)
            {
                string oldId = kv.Key, newId = kv.Value;
                // Market seviyesi (meta "face:<id>"): Sv2'den itibaren ödenen kristal geri
                var m = d.meta.Find(x => x != null && x.id == "face:" + oldId);
                if (m != null && m.level > 1)
                {
                    int r = 0;
                    for (int l = 2; l <= m.level && l - 2 < FaceLevelPrices20.Length; l++) r += FaceLevelPrices20[l - 2];
                    crystals += r;
                    log.Append(" face:").Append(oldId).Append(" Sv").Append(m.level).Append(" +").Append(r).Append("c");
                    m.level = 1;   // kayıt silinmez; yüz havuzda yok
                }
                // Hangar: sahiplik ve takılı yuvalar
                if (d.ownedFaces.Contains(oldId))
                {
                    d.ownedFaces.RemoveAll(x => x == oldId);
                    if (d.ownedFaces.Contains(newId)) { flux += PermanentFacePrice20; log.Append(" hangar ").Append(oldId).Append(" +").Append(PermanentFacePrice20).Append("f"); }
                    else { d.ownedFaces.Add(newId); log.Append(" hangar ").Append(oldId).Append("->").Append(newId); }
                }
                for (int i = 0; i < d.hangar.Count; i++)
                    if (d.hangar[i] == oldId)
                    {
                        bool elsewhere = d.hangar.Contains(newId);
                        d.hangar[i] = elsewhere ? "" : newId;   // aynı yüz iki zarda takılı olmaz
                    }
                // yüz ustalığı
                var so = d.style.faces.Find(x => x != null && x.id == oldId);
                if (so != null && (so.uses > 0 || so.mastery > 0))
                {
                    var sn = d.style.faces.Find(x => x != null && x.id == newId);
                    if (sn == null) { sn = new FaceStat { id = newId }; d.style.faces.Add(sn); }
                    sn.uses += so.uses;
                    int keep = Mathf.Max(sn.mastery, so.mastery), drop = Mathf.Min(sn.mastery, so.mastery);
                    for (int t = 0; t < drop && t < MasteryCrystals20.Length; t++) crystals += MasteryCrystals20[t];
                    if (drop > 0) log.Append(" mastery ").Append(oldId).Append(" +").Append(drop).Append("t");
                    sn.mastery = keep;
                    so.uses = 0;
                    so.mastery = 0;
                }
            }
            if (crystals > 0) d.crystals += crystals;
            if (flux > 0) d.flux += flux;
            if (log.Length > 0) Debug.Log("[SAVE] v5 faces:" + log + " | +" + crystals + " crystals, +" + flux + " flux (" + d.crystals + " / " + d.flux + ")");
        }

        /// <summary>75 (2.2): Flux'la satılan kozmetiklerin fiyatı (StyleConfig.asset, 2.2 öncesi; iade için sabit tablo).</summary>
        public static readonly Dictionary<string, int> StylePrices22 = new Dictionary<string, int>
        {
            { "skin_ember", 150 }, { "skin_frost", 150 }, { "skin_toxic", 150 }, { "skin_void", 150 },
            { "skin_gold", 200 }, { "skin_obsidian", 200 },
            { "trail_spark", 100 }, { "trail_ion", 100 }, { "trail_plasma", 100 }, { "trail_ghost", 100 },
            { "aim_cyan", 60 }, { "aim_lime", 60 }, { "aim_rose", 60 }
        };

        private static void MigrateStyle22(ProgressData d)
        {
            if (d.style == null || d.style.owned == null) return;
            int flux = 0, n = 0;
            var seen = new HashSet<string>();
            foreach (var id in d.style.owned)
                if (id != null && seen.Add(id) && StylePrices22.TryGetValue(id, out int price)) { flux += price; n++; }
            if (flux <= 0) return;
            d.flux += flux;
            Debug.Log("[SAVE] v6 style: " + n + " bought styles refunded +" + flux + " flux (" + d.flux + ")");
        }

        /// <summary>28: sürüm 4'ten önceki Market'in fiyatları (iade için; 14, 15, 27).</summary>
        private static readonly Dictionary<string, int[]> OldMarketPrices = new Dictionary<string, int[]>
        {
            { "meta_castle_hp", new[] { 50, 70, 100, 140, 200 } },
            { "meta_wave_repair", new[] { 300 } },
            { "meta_start_shield", new[] { 400 } },
            { "meta_quick_return", new[] { 80, 160, 320 } },
            { "meta_heavy_impact", new[] { 100, 250 } },
            { "meta_steady_hand", new[] { 250, 500 } },
            { "meta_gold_rush", new[] { 60, 120, 240 } },
            { "meta_head_start", new[] { 300 } },
            { "meta_free_card", new[] { 350 } },
            { "meta_fourth_card", new[] { 500 } },
            { "meta_crystal_finder", new[] { 200, 400 } },
            { "meta_third_die", new[] { 700 } },
            { "meta_fourth_die", new[] { 2000 } },
        };

        /// <summary>FNV-1a 64 (bozulma tespiti; güvenlik değil).</summary>
        private static string Checksum(string s)
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in s)
            {
                h ^= c;
                h *= 1099511628211UL;
            }
            return h.ToString("x16");
        }
    }
}
