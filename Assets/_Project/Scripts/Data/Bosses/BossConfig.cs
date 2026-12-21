using UnityEngine;

namespace DiceSiege.Data.Bosses
{
    /// <summary>
    /// 26 (Design Session #26): fazlı boss'un değerleri. EnemyConfig.boss'a bağlanır (boş: eski davranış, kuşatma).
    /// K1: can eşiklere bölünür (thresholds, azami canın oranı); her eşikte boss durur (staggerTime), kapıya doğru geri
    /// itilir (pushback), o eşiğin imza hareketini yapar (thresholdActions, önce yerde dolan işaret); tek vuruş eşiği geçemez,
    /// hareket bitene kadar hasar almaz. Sürekli hareket (periodicAction, gezegen kuralı) yürürken aralıkla.
    /// K2: üç darbe: barikata varınca strikeWindup sonra ezer (Core'un azami canının strikeFraction'ı; sonuncusu Core'u
    /// bitirir), sonra alanın ortasına (strikeKnockZ) savrulur, yeniden yürür. Sayılar ilk değerler (Zorluk + Denge DS'i).
    /// startAction: boss çıkınca bir kez, işaretsiz (Prism Titan kabuğuyla doğar).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Boss Config", fileName = "BossConfig")]
    public class BossConfig : ScriptableObject
    {
        [Header("Eşikler (K1)")]
        [Tooltip("Azami canın oranları, büyükten küçüğe (0.75, 0.5, 0.25).")]
        public float[] thresholds = { 0.75f, 0.5f, 0.25f };
        [Tooltip("Eşikte durma süresi (sn); hareketin işareti bundan uzunsa onun süresi.")]
        [Min(0f)] public float staggerTime = 1.5f;
        [Tooltip("Eşikte kapıya doğru geri itilme (m).")]
        [Min(0f)] public float pushback = 3f;
        [Min(0.05f)] public float pushbackDuration = 0.6f;
        [Tooltip("Eşiklerin imza hareketleri: eşik i → thresholdActions[min(i, son)]. Boş: yalnız durma + geri itilme.")]
        public BossAction[] thresholdActions;
        [Tooltip("Eşikte boss'un yerinde (boş: yok).")]
        public FxCue phaseCue;

        [Tooltip("26 (Prism Titan): boss çıkınca bir kez, işaretsiz yapılan hareket (boş: yok).")]
        public BossAction startAction;

        [Header("Sürekli hareket (gezegen kuralı)")]
        [Tooltip("Yürürken aralıkla yapılan hareket (boş: yok).")]
        public BossAction periodicAction;
        [Min(0.5f)] public float periodicInterval = 8f;
        [Min(0f)] public float periodicFirstDelay = 4f;

        [Header("Üç darbe (K2)")]
        [Tooltip("Kaçıncı darbe Core'u bitirir.")]
        [Min(1)] public int strikes = 3;
        [Tooltip("Son darbeden önceki darbelerin hasarı: Core'un azami canının oranı (kalkan önce emer).")]
        [Range(0f, 1f)] public float strikeFraction = 0.34f;
        [Tooltip("Barikata varınca darbeye kadar (sn; işaret dolar). Bu sürede eşiğe vurulursa geri itilir, darbe olmaz.")]
        [Min(0.1f)] public float strikeWindup = 1.2f;
        [Tooltip("Darbeden sonra savrulduğu z (alanın ortası).")]
        public float strikeKnockZ = 12f;
        [Min(0.1f)] public float strikeKnockDuration = 0.9f;
        [Tooltip("Darbede barikatta.")]
        public FxCue strikeCue;

        [Header("Görünüş")]
        [Tooltip("Darbenin ve hareketi olmayan eşiklerin işaret rengi.")]
        public Color telegraphColor = new Color(1f, 0.32f, 0.18f, 1f);

        public int PhaseCount => thresholds != null ? thresholds.Length : 0;

        /// <summary>Eşik i'nin hareketi (son hareket sonraki eşiklerde tekrar eder); yoksa null.</summary>
        public BossAction ActionFor(int i)
        {
            if (thresholdActions == null || thresholdActions.Length == 0) return null;
            return thresholdActions[Mathf.Clamp(i, 0, thresholdActions.Length - 1)];
        }
    }
}
