using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>Sonucun oyuncuya aciklandigi an.</summary>
    public enum ResolveMode
    {
        /// <summary>Zar tamamen durunca. Gorsel olarak en durust, en yavas.</summary>
        AtRest,
        /// <summary>Sonuc fiziksel olarak kesinlesince. Zar hala egik/yuvarlaniyor olabilir.</summary>
        AtLock,
        /// <summary>Kilitten sonra zar yamuk esiginden daha duz yatinca. Orta yol.</summary>
        AtLockWhenFlat
    }

    /// <summary>
    /// Zarin durma, sonuc kilidi, durma yardimi ve yamuk duzeltme ayarlari.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Die Config", fileName = "DieConfig")]
    public class DieConfig : ScriptableObject
    {
        [Header("Sonucun aciklanma ani")]
        [Tooltip("AtLockWhenFlat: 'duz' esigi olarak asagidaki yamuk esigini (cockedDot) kullanir.")]
        public ResolveMode resolveMode = ResolveMode.AtLockWhenFlat;

        [Header("Durma algilama")]
        [Tooltip("Yatay hiz esigi (m/s). Dikey hiz temas gurultusu tasidigi icin yok sayilir.")]
        public float linearStopThreshold = 0.104f;
        public float angularStopThreshold = 0.606f;
        public int stableFramesNeeded = 4;
        [Tooltip("Bu sureden sonra zar durmus sayilir (sn).")]
        public float hardTimeout = 5f;

        [Header("Sonuc kilidi (fizik tabanli)")]
        [Tooltip("Zarin enerjisi, yuz degistirmek icin gereken enerjinin bu oranindan azsa kilitlenir. 1.0 = enerji korunumu kaniti. Ustu olculdu: yanlis sonuc uretiyor.")]
        [Range(0.1f, 1f)] public float lockEnergyFraction = 1f;
        [Tooltip("Kilit sartinin ust uste saglanmasi gereken fizik adimi.")]
        public int lockFramesNeeded = 3;
        [Tooltip("Kilit icin ust yuzun en az bu kadar duz olmasi gerekir (dot). 0.9 ~ 25 derece.")]
        [Range(0.5f, 1f)] public float lockFlatDot = 0.9f;
        [Tooltip("Zarin alt noktasi zemine en fazla bu kadar uzak olabilir.")]
        public float groundGapTolerance = 0.05f;
        public LayerMask groundMask = ~0;

        [Header("Zemin sonumu (10)")]
        [Tooltip("Zar ilk kez yere degdikten sonra, sonuc kilitlenene kadar dogrusal sonum. Yuvarlanmayi kisaltir. " +
                 "10 (orta yol): 1.5 ile orta guc 5.2 m yerine 3.3 m (3: 2.2 m, zar oldugu yerde duruyordu). 0: kapali. Havadaki yolu degistirmez.")]
        public float groundLinearDamping = 1.5f;
        [Tooltip("Ayni sure icin acisal sonum. Yuksek deger yerdeki taklayi oldurur (orta guc: 3 ile 1.4 takla, 0.5 ile 2.6, eski 4.6).")]
        public float groundAngularDamping = 0.5f;

        [Header("Durma yardimi (kilitten sonra)")]
        [Tooltip("Sonucu DEGISTIRMEZ (olculdu), sadece zaten belli olan sonucu hizlandirir.")]
        public bool settleAssist = true;
        [Tooltip("Dusuk tut: yuksek dogrusal sonum zarin geri dusmesini yavaslatir.")]
        public float assistLinearDamping = 2f;
        public float assistAngularDamping = 30f;

        [Header("Zar - zar (06)")]
        [Tooltip("Kilitlenen zarin kutlesi bu katsayiyla carpilir. Carpan zarin tasiyabilecegi enerji (en fazla 1/2 m v^2, v <= 17) agir zarin devrilme engelinin (100 x 4.5 J) altinda kalir: kilitli zar baska zara carpilinca yuz degistiremez. Kendi hareketi degismez (yercekimi, surtunme, sonum kutleden bagimsiz).")]
        public float lockedMassMultiplier = 100f;

        [Header("Yamuk duzeltme")]
        [Tooltip("Ust yuz bundan az duzse yamuk sayilir (dot). 0.995 ~ 6 derece: duz zeminde duran zar ~0 derecededir, fazlasi bir yere yaslanmistir.")]
        [Range(0.5f, 1f)] public float cockedDot = 0.995f;
        [Tooltip("1. asama: zari dogru yuze ceviren donus itkisinin gucu.")]
        public float nudgeStrength = 6f;
        [Tooltip("1. asama: hafif yukari itki (m/s).")]
        public float nudgeLift = 1.5f;
        [Tooltip("1. asamaya taninan sure (sn). Duzelmezse 2. asama.")]
        public float nudgeWindow = 0.4f;
        [Tooltip("2. asama: en yakin yuze yumusak donus suresi (sn).")]
        public float snapDuration = 0.25f;
    }
}
