using System.Text.RegularExpressions;

namespace DiceSiege.UI
{
    /// <summary>
    /// 32 (hata turu): kart açıklamalarında sayı ile birimi ayrı satırlara düşürmez ("60 damage after 2 / s" yerine
    /// "after / 2 s"). Aradaki boşluk bölünmez boşluk (U+00A0) olur: sayı + birim (s, m, x, each), "× 8" / "x 6" gibi çarpımlar.
    /// Not (ölçüldü): çizim U+00A0'da satır kırmıyor; kodla çağrılan VisualElement.MeasureTextSize ise kırılabilir sayıyor.
    /// </summary>
    public static class UiText
    {
        public const string Nbsp = "\u00A0";

        // "2 s", "2.5 m", "3 x", "15 each" (birimden sonra harf gelmez: "5 shots" dokunulmaz)
        private static readonly Regex NumberUnit = new Regex(@"(?<=\d) (?=(?:s|sn|m|x|each|kez|dk|sa)(?![A-Za-zÇĞİÖŞÜçğıöşü])|×)", RegexOptions.Compiled);   // 33: Türkçe birimler
        // "× 8", "x 6" (x / × kendi başına bir sözcük)
        private static readonly Regex TimesNumber = new Regex(@"(?<=(?:^|[\s\u00A0])[x×]) (?=\d)", RegexOptions.Compiled);

        public static string KeepUnits(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            s = NumberUnit.Replace(s, Nbsp);
            return TimesNumber.Replace(s, Nbsp);
        }
    }
}
