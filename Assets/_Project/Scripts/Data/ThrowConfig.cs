using DiceBastion.Domain;
using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>
    /// Firlatma ayarlari. ScriptableObject oldugu icin Play modunda yapilan
    /// degisiklikler Play'den cikinca KAYBOLMAZ.
    /// Zarin durma / cozumleme ayarlari DieConfig'te.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Throw Config", fileName = "ThrowConfig")]
    public class ThrowConfig : ScriptableObject
    {
        [Header("Jest")]
        [Tooltip("Bundan kisa cekip birakmak atisi iptal eder (cm).")]
        public float deadZoneCm = 0.3f;
        [Tooltip("Tam guce ulasilan cekme mesafesi (cm).")]
        public float maxDragCm = 3.5f;
        [Tooltip("Cihaz Screen.dpi dondurmezse kullanilir.")]
        public float fallbackDpi = 400f;
        [Tooltip("Editorde Game view'i bu genislikte (inc) bir telefon gibi olcer.")]
        public float editorPhoneWidthInches = 2.7f;
        [Tooltip("Suruklemeyi sadece ekranin alt yarisinda baslat.")]
        public bool bottomHalfOnly = true;

        [Header("Guc egrisi  F = min + (max-min) * t^p")]
        public float minSpeed = 6f;
        [Tooltip("10: 17 → 21 (orta yol). Zemin sonumu (DieConfig) yuvarlanmayi kisalttigi icin arka duvara ulasim ucusla korunur.")]
        public float maxSpeed = 21f;
        [Range(0.3f, 2f)] public float powerExponent = 0.7f;
        [Range(5f, 60f)] public float launchAngleDeg = 30f;

        [Header("Takla (atis yonune dik eksen)")]
        [Tooltip("En kisa atistaki acisal hiz (rad/s).")]
        public float minSpin = 2f;
        [Tooltip("Tam guc atistaki acisal hiz (rad/s).")]
        public float maxSpin = 40f;
        [Tooltip("Tam guc atistaki rastgele eksen gurultusu (acisal hizin orani). Gucle olceklenir: kisa atista ~0.")]
        [Range(0f, 0.6f)] public float spinNoise = 0.15f;
        [Tooltip("10: her atisa eklenen, gucten bagimsiz rastgele takla (rad/s). Zemin sonumuyle kisa atis cok az dondugu icin " +
                 "sonuc elde ustteki yuzden tahmin edilebilir oluyordu (guc 0: %80). 8 ile %20-35 (tam rastgele %17, eski fizik %25-40). " +
                 "0: kisa atis kontrollu (yuz tahmin edilebilir).")]
        public float spinNoiseFloor = 8f;

        [Header("Steady atis (15, Design Session #13)")]
        [Tooltip("Taban Steady esigi: bu guce kadar (dahil) atis Steady: zar duz kayar, yalniz dikey eksende doner, eldeki ust yuz " +
                 "kesin gelir. Ustu Wild (takla, yuz sansa kalir). Meta (Steady Hand) ve zar esyasi (Steady Grip) ile artar, " +
                 "steadyCapPower'a kadar. Ilk deger (karar 3a: 0.4, ~5 m); ince ayar denge asamasinda.")]
        [Range(0f, 1f)] public float steadyMaxPower = 0.4f;
        [Tooltip("15: Steady esiginin tavani (taban + meta + esya bunu gecmez). 0.6: 20 m'lik sahanin yarisi hep Wild. 0: Steady yok.")]
        [Range(0f, 1f)] public float steadyCapPower = 0.6f;
        [Tooltip("Steady atista dikey eksendeki donus (rad/s), en az. Yon rastgele.")]
        public float steadySpinMin = 4f;
        [Tooltip("Steady atista dikey eksendeki donus (rad/s), en cok.")]
        public float steadySpinMax = 10f;

        [Header("Ok")]
        public float arrowBaseLength = 0.9f;
        public float arrowMaxExtra = 4f;

        [Header("Yorunge kilavuzu (09)")]
        [Tooltip("Zarin ilk degme noktasini bulan kure yaricapi (m). Kup kenari 1.1; kose once deger.")]
        public float guideContactRadius = 0.6f;
        [Tooltip("Ilk degme halkasinin yaricapi (m).")]
        public float guideRingRadius = 0.45f;
        [Tooltip("Yuvarlanma kuyrugunun boyu (m), guce gore. Olcum (10, orta yol): ilk degmeden durmaya, %90'luk dilim + pay.")]
        public AnimationCurve guideTailLength = new AnimationCurve(
            new Keyframe(0f, 1.6f), new Keyframe(0.25f, 3f), new Keyframe(0.5f, 4f), new Keyframe(0.75f, 6.8f), new Keyframe(1f, 8.5f));
        [Tooltip("Yuvarlanma kuyrugunun yari genisligi (m), guce gore. Olcum (10, orta yol): yana sapma. Kapsama %89.")]
        public AnimationCurve guideTailHalfWidth = new AnimationCurve(
            new Keyframe(0f, 0.45f), new Keyframe(0.25f, 0.7f), new Keyframe(0.5f, 1.2f), new Keyframe(0.75f, 2.4f), new Keyframe(1f, 3.2f));
        [Tooltip("15: Steady atista kayma kuyrugunun boyu (m), guce gore: ilk degmeden durmaya. Olcum (15): 0.3'ten sonra guc 0.01 " +
                 "degisince zar ya sekip kisa durur (~0.8 m) ya da uzun kayar (~2.4 m); egri ikisini de kapsayan zarf (+0.3 m pay).")]
        public AnimationCurve guideSteadyTailLength = new AnimationCurve(
            new Keyframe(0f, 0.95f), new Keyframe(0.1f, 1.3f), new Keyframe(0.2f, 1.6f), new Keyframe(0.25f, 1.75f),
            new Keyframe(0.3f, 1.8f), new Keyframe(0.4f, 2.8f), new Keyframe(0.5f, 3f), new Keyframe(0.6f, 3.4f));
        [Tooltip("15: Steady atista kuyrugun yari genisligi (m). Olcum (15): yana sapma %90'lik dilim en fazla 0.25 m; " +
                 "halka yaricapindan dar cizilmez.")]
        public AnimationCurve guideSteadyTailHalfWidth = new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.6f, 0.5f));
        [Tooltip("Kuyrugun en saydam olmayan (baslangic) opakligi.")]
        [Range(0f, 1f)] public float guideTailAlpha = 0.22f;

        [Header("Geri donus")]
        public float returnDelay = 1f;
        [Tooltip("Zar ele her donuste rastgele bir yuzu ustte gosterir (02 Adim 4). Kapaliysa hep ayni yon.")]
        public bool randomHandOrientation = true;

        /// <summary>Atisin kurallari (guc, hiz, Steady): saf C#, DiceBastion.Domain. Degerler bu varliktan.</summary>
        public ThrowRules Rules => new ThrowRules(new ThrowSettings(deadZoneCm, maxDragCm, minSpeed, maxSpeed, powerExponent,
            launchAngleDeg, minSpin, maxSpin, steadyMaxPower, steadyCapPower));

        /// <summary>0-1 cekme oranini 0-1 guce cevirir.</summary>
        public float EvaluatePower(float t) => Rules.Power(t);

        public float SpeedFor(float power01) => Rules.Speed(power01);
        public float SpinFor(float power01) => Rules.Spin(power01);
        /// <summary>15: Steady esigi: taban + bonus (meta, zar esyasi; kademe kurali eksi olabilir), 0 ile tavan arasi.</summary>
        public float SteadyLimit(float bonus = 0f) => Rules.SteadyLimit(bonus);
        /// <summary>15: bu gucte atis Steady mi (eldeki ust yuz kesin gelir). bonus: meta + zarin esyalari.</summary>
        public bool IsSteady(float power01, float bonus = 0f) => Rules.IsSteady(power01, bonus);
    }
}
