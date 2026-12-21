using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.Core
{
    /// <summary>Oyunun dili (33). 71 (1.2): Endonezce, Rusça, Portekizce (Brezilya), İspanyolca, Almanca eklendi. Sayılar kayıtta
    /// (PlayerPrefs) tutulur: sırası değişmez, yeni dil sona eklenir.</summary>
    public enum Language { English = 0, Turkish = 1, Indonesian = 2, Russian = 3, PortugueseBR = 4, Spanish = 5, German = 6 }

    /// <summary>
    /// 33 (Design Session #33, K6): hafif yerelleştirme. Kaynak dil İngilizce ve anahtar İngilizce metnin kendisi; Türkçe
    /// karşılıklar <c>Resources/Localization/Loc_TR.txt</c>'de (TSV: İngilizce, sekme, Türkçe; satır sonu "\n" kaçışıyla).
    /// Eksik çeviri İngilizce görünür (bozulmaz) ve editörde <see cref="Missing"/>'e yazılır (test). Dil PlayerPrefs'te
    /// (cihaz ayarı, K12); ilk açılışta cihaz dili Türkçe ise Türkçe (K5). 71: yedi dil, her birinin tablosu ayrı (Loc_TR, Loc_ID,
    /// Loc_RU, Loc_PT_BR, Loc_ES, Loc_DE); ilk açılışta cihaz dili bunlardan biriyse o dil.
    /// <para>Kod: <see cref="T"/> (metin), <see cref="F"/> (şablon; string.Format, dilin kültürüyle), <see cref="Upper"/>
    /// (Türkçede i → İ). UXML'deki ve koddan bir kez kurulan sabit metinler <see cref="Track"/> ile izlenir (kaynak İngilizce
    /// metin saklanır) ve dil değişince <see cref="Refresh"/> ile yenilenir; kodun sonradan yazdığı metne dokunulmaz (onu kod
    /// yeniler). "no-loc" sınıflı elemanlar (ör. dil adları) atlanır.</para>
    /// <para>K7: özel isimler (yüz, eşya, düşman, boss, gezegen, para birimleri, Steady / Wild, Hazard, Supply Drop) İngilizce kalır;
    /// tabloya satır eklenirse çevrilir.</para>
    /// </summary>
    public static class Loc
    {
        public const string PrefKey = "DiceSiege.Lang";
        public const string NoLocClass = "no-loc";
        // 71: her dilin tablosu Resources/Localization/Loc_<KOD>.txt (TR, ID, RU, PT_BR, ES, DE)
        private const string TableFolder = "Localization/Loc_";

        /// <summary>71: dillerin kodu (Firebase "language" özelliği, tablo adı), kendi dilindeki adı ve kültürü; sıra enum ile aynı.</summary>
        private static readonly string[] Codes = { "en", "tr", "id", "ru", "pt-BR", "es", "de" };
        private static readonly string[] Files = { null, "TR", "ID", "RU", "PT_BR", "ES", "DE" };
        private static readonly string[] Natives = { "English", "Türkçe", "Bahasa Indonesia", "Русский", "Português (Brasil)", "Español", "Deutsch" };
        private static readonly string[] Cultures = { null, "tr-TR", "id-ID", "ru-RU", "pt-BR", "es-ES", "de-DE" };

        /// <summary>71: Ayarlar'ın listesi için diller (sırayla).</summary>
        public static readonly Language[] All =
            { Language.English, Language.Turkish, Language.Indonesian, Language.Russian, Language.PortugueseBR, Language.Spanish, Language.German };

        private static bool _loaded;
        private static Language _current;
        private static Dictionary<string, string> _tr;   // o anki dilin tablosu (İngilizcede boş)
        private static CultureInfo _trCulture;
        private static CultureInfo _culture;

        /// <summary>Dil değişti (ekranlar metinlerini yeniler).</summary>
        public static event Action Changed;

        /// <summary>Test: Türkçede karşılığı bulunmayan metinler (yalnız editör / geliştirme build'i).</summary>
        public static readonly HashSet<string> Missing = new HashSet<string>();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static bool TrackMissing = true;
#else
        public static bool TrackMissing = false;
#endif

        private class Source
        {
            public string En;
            public string Applied;
        }

        private static readonly ConditionalWeakTable<TextElement, Source> Sources = new ConditionalWeakTable<TextElement, Source>();

        // alan yeniden yüklenmeden Play'e girilirse eski durum kalmasın
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _loaded = false;
            _tr = null;
            _culture = null;
            Changed = null;
            Missing.Clear();
        }

        public static Language Current
        {
            get { Load(); return _current; }
        }

        public static bool Turkish => Current == Language.Turkish;

        /// <summary>71: dilin kısa kodu ("en", "tr", "id", "ru", "pt-BR", "es", "de").</summary>
        public static string Code => Codes[(int)Current];

        /// <summary>71: dilin kendi dilindeki adı (Ayarlar).</summary>
        public static string NativeName(Language lang) => Natives[Mathf.Clamp((int)lang, 0, Natives.Length - 1)];

        /// <summary>Sayı / yüzde biçimi için dilin kültürü (İngilizce: değişmez kültür). 71: her dilin kendi kültürü.</summary>
        public static CultureInfo Culture
        {
            get
            {
                Load();
                if (_current == Language.English) return CultureInfo.InvariantCulture;
                if (_current == Language.Turkish) return TrCulture;
                if (_culture == null)
                {
                    try { _culture = CultureInfo.GetCultureInfo(Cultures[(int)_current]); }
                    catch (Exception) { _culture = CultureInfo.InvariantCulture; }
                }
                return _culture;
            }
        }

        private static CultureInfo TrCulture
        {
            get
            {
                if (_trCulture == null)
                {
                    try { _trCulture = CultureInfo.GetCultureInfo("tr-TR"); }
                    catch (Exception) { _trCulture = CultureInfo.InvariantCulture; }
                }
                return _trCulture;
            }
        }

        /// <summary>Tablodaki satır sayısı (test).</summary>
        public static int TableCount
        {
            get { Load(); return _tr.Count; }
        }

        /// <summary>Dili değiştirir, kaydeder ve <see cref="Changed"/>'i çağırır.</summary>
        public static void Set(Language lang)
        {
            Load();
            if (lang == _current) return;
            _current = lang;
            _culture = null;
            _tr = LoadTable(lang);   // 71
            PlayerPrefs.SetInt(PrefKey, (int)lang);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>İngilizce metnin bu dildeki karşılığı (yoksa kendisi).</summary>
        public static string T(string en)
        {
            if (string.IsNullOrEmpty(en)) return en;
            Load();
            if (_current == Language.English) return en;
            string t;
            if (_tr.TryGetValue(en, out t)) return t;
            if (TrackMissing) Missing.Add(en);
            return en;
        }

        // 65: sayı ile birimi arasındaki boşluk bölünmez boşluk olur ("2,9" / "m" ayrı satıra düşmesin)
        // 71: Rusça birimler (м, с) ve Almancadaki "50 %" da
        private static readonly Regex UnitGap = new Regex(@"(?<=\d) (?=(m|s|sn|dk|sa|м|с)\b|%)", RegexOptions.CultureInvariant);

        /// <summary>65: sayıdan sonra gelen birimi (m, s, sn, dk, sa) sayıya bağlar.</summary>
        public static string GlueUnits(string s) => string.IsNullOrEmpty(s) || s.IndexOf(' ') < 0 ? s : UnitGap.Replace(s, "\u00A0");

        /// <summary>Şablon (string.Format): önce şablon çevrilir, sonra dilin kültürüyle doldurulur.</summary>
        public static string F(string enFormat, params object[] args)
        {
            var f = T(enFormat);
            try
            {
                return GlueUnits(string.Format(Culture, f, args));
            }
            catch (FormatException)
            {
                Debug.LogError("[Loc] bad format: " + f);
                return string.Format(CultureInfo.InvariantCulture, enFormat, args);
            }
        }

        /// <summary>Büyük harf (Türkçede i → İ, ı → I). Yalnız çevrilmiş metne: İngilizce özel isimlere ToUpperInvariant.</summary>
        public static string Upper(string s) => string.IsNullOrEmpty(s) ? s : Sharp(s.ToUpper(Culture));

        /// <summary>71: Almancada büyük harfte "ß" → "SS" (.NET ToUpper "ß"yi değiştirmez).</summary>
        private static string Sharp(string s) => _current == Language.German && s.IndexOf('ß') >= 0 ? s.Replace("ß", "SS") : s;

        /// <summary>Çevir ve büyük harf yap: tabloda karşılığı varsa dilin kuralıyla, yoksa (İngilizce özel isim, ör. "Prism
        /// Wardens") değişmez kültürle ("PRİSM" olmasın).</summary>
        public static string TU(string en)
        {
            if (string.IsNullOrEmpty(en)) return en;
            Load();
            string t;
            if (_current == Language.Turkish && _tr.TryGetValue(en, out t)) return UpperTurkish(t, en);
            // 71: diğer dillerde dilin kendi büyük harf kuralı (Türkçedeki i / İ sorunu yok)
            if (_current != Language.English && _current != Language.Turkish && _tr.TryGetValue(en, out t)) return Sharp(t.ToUpper(Culture));
            if (_current != Language.English && TrackMissing) Missing.Add(en);
            return en.ToUpperInvariant();
        }

        /// <summary>
        /// 34: Türkçe büyük harf, ama İngilizce kaynakta da geçen kelimeler (çevrilmeyen özel isimler: "Raider Rush" →
        /// "Raider Akını") İngilizce kurala göre: "RAİDER AKINI" değil "RAIDER AKINI". Kesme işaretinden sonraki ek Türkçe
        /// kalır ("Raider'lar" → "RAIDER'LAR").
        /// </summary>
        private static string UpperTurkish(string tr, string en)
        {
            var sb = new System.Text.StringBuilder(tr.Length);
            int i = 0;
            while (i < tr.Length)
            {
                if (!char.IsLetter(tr[i]))
                {
                    sb.Append(tr[i]);
                    i++;
                    continue;
                }
                int j = i;
                while (j < tr.Length && char.IsLetter(tr[j])) j++;
                string w = tr.Substring(i, j - i);
                sb.Append(HasWord(en, w) ? w.ToUpperInvariant() : w.ToUpper(TrCulture));
                i = j;
            }
            return sb.ToString();
        }

        /// <summary>Metinde kelime olarak geçiyor mu (büyük / küçük harf duyarlı, harf sınırlarıyla).</summary>
        private static bool HasWord(string text, string w)
        {
            int k = 0;
            while ((k = text.IndexOf(w, k, StringComparison.Ordinal)) >= 0)
            {
                bool before = k == 0 || !char.IsLetter(text[k - 1]);
                bool after = k + w.Length >= text.Length || !char.IsLetter(text[k + w.Length]);
                if (before && after) return true;
                k += w.Length;
            }
            return false;
        }

        // ------------------------------------------------------------------ sabit metinler (UXML, bir kez kurulan elemanlar)

        /// <summary>Kökün altındaki yazılı elemanları izlemeye alır (o anki metin İngilizce kaynak sayılır) ve dili uygular.
        /// UXML kopyalanınca (UiScreen) ve koddan sabit metinli eleman kurulunca bir kez çağrılır.</summary>
        public static void Track(VisualElement root)
        {
            if (root == null) return;
            root.Query<TextElement>().ForEach(e =>
            {
                if (e.ClassListContains(NoLocClass) || string.IsNullOrEmpty(e.text)) return;
                Source s;
                if (Sources.TryGetValue(e, out s)) return;
                s = new Source { En = e.text, Applied = e.text };
                Sources.Add(e, s);
                Apply(e, s);
            });
        }

        /// <summary>İzlenen elemanların metnini dile göre yeniler; kodun sonradan değiştirdiği metne dokunmaz.</summary>
        public static void Refresh(VisualElement root)
        {
            if (root == null) return;
            root.Query<TextElement>().ForEach(e =>
            {
                Source s;
                if (!Sources.TryGetValue(e, out s) || e.text != s.Applied) return;
                Apply(e, s);
            });
        }

        private static void Apply(TextElement e, Source s)
        {
            var t = T(s.En);
            s.Applied = t;
            if (e.text != t) e.text = t;
        }

        // ------------------------------------------------------------------ yükleme

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            if (PlayerPrefs.HasKey(PrefKey))
            {
                int v = PlayerPrefs.GetInt(PrefKey, 0);
                _current = v >= 0 && v < Codes.Length ? (Language)v : Language.English;
            }
            else _current = FromSystem(Application.systemLanguage);   // 71: cihaz dili yedi dilden biriyse o
            _culture = null;
            _tr = LoadTable(_current);
        }

        /// <summary>71: cihaz dilinden oyunun dili (yoksa İngilizce). Portekizcenin her türü Brezilya Portekizcesi.</summary>
        public static Language FromSystem(SystemLanguage sys)
        {
            switch (sys)
            {
                case SystemLanguage.Turkish: return Language.Turkish;
                case SystemLanguage.Indonesian: return Language.Indonesian;
                case SystemLanguage.Russian: return Language.Russian;
                case SystemLanguage.Portuguese: return Language.PortugueseBR;
                case SystemLanguage.Spanish: return Language.Spanish;
                case SystemLanguage.German: return Language.German;
                default: return Language.English;
            }
        }

        /// <summary>71: dilin tablosu (İngilizce: boş; tablo yoksa uyarı ve boş, metinler İngilizce görünür).</summary>
        private static Dictionary<string, string> LoadTable(Language lang)
        {
            int i = (int)lang;
            if (i <= 0 || i >= Files.Length) return new Dictionary<string, string>(StringComparer.Ordinal);
            return Parse(Resources.Load<TextAsset>(TableFolder + Files[i]), TableFolder + Files[i]);
        }

        /// <summary>Tabloyu yeniden okur (editörde tablo değişince, test).</summary>
        public static void Reload()
        {
            var lang = Current;
            _tr = LoadTable(lang);
            _current = lang;
            Changed?.Invoke();
        }

        private static Dictionary<string, string> Parse(TextAsset asset, string path)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            if (asset == null)
            {
                Debug.LogWarning("[Loc] table not found: Resources/" + path);
                return d;
            }
            var lines = asset.text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0 || tab == line.Length - 1) continue;
                var en = Unescape(line.Substring(0, tab));
                var tr = Unescape(line.Substring(tab + 1));
                if (d.ContainsKey(en)) Debug.LogWarning("[Loc] duplicate key (line " + (i + 1) + "): " + en);
                d[en] = tr;
            }
            return d;
        }

        private static string Unescape(string s) => s.IndexOf('\\') < 0 ? s : s.Replace("\\n", "\n").Replace("\\t", "\t");
    }
}
