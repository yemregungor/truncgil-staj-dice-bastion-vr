using DiceSiege.Core;
using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>Parçacığın boyu: sabit ya da etkinin yarıçapına göre.</summary>
    public enum FxScale
    {
        /// <summary>Boy = scale (m).</summary>
        Fixed,
        /// <summary>Prefab 1 m yarıçap için hazırlanır; boy = yarıçap × scale.</summary>
        Radius
    }

    /// <summary>
    /// Bir görsel tepkinin tarifi (13, Design Session #11: efekt şablonu; mantık ve görünüş ayrı, Unreal GAS'taki
    /// GameplayCue fikri). Yüz / eşya / çarpma kodu sadece "bu tarifi şurada şu büyüklükte oynat" der (FxSystem).
    /// Parçacık (Shuriken, havuzlu), zemin halkası, ses, kamera sarsıntısı, gecikme. Yeni yüzün görünüşü = yeni tarif.
    /// 71: kenar parlaması (ScreenFx).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Fx Cue", fileName = "Fx")]
    public class FxCue : ScriptableObject
    {
        [Header("Parçacık")]
        [Tooltip("Parçacık prefab'ı (kökte ParticleSystem; alt sistemler olabilir). Boş: parçacık yok.")]
        public ParticleSystem particles;
        public FxScale scaleMode = FxScale.Radius;
        [Tooltip("Fixed: boy (m). Radius: yarıçap çarpanı.")]
        [Min(0.01f)] public float scale = 1f;
        [Tooltip("Parçacıklar çağıranın rengiyle (yüzün rengi) boyanır. Adı _NoTint ile biten alt sistemler boyanmaz.")]
        public bool tint = true;
        [Tooltip("Zeminden yükseklik (m).")]
        public float height = 0.05f;

        [Header("Zemin halkası")]
        [Tooltip("Etki yarıçapını gösteren, genişleyip sönen halka (okunurluk).")]
        public bool ring = true;
        [Tooltip("Halka yarıçapı = yarıçap × bu.")]
        [Min(0f)] public float ringScale = 1f;

        [Header("Ses")]
        public SfxId sound = SfxId.None;
        [Range(0f, 1f)] public float gain = 1f;
        [Tooltip("Perde rastgele bu aralıkta (aynı sesin tekrarı canlı kalsın).")]
        public Vector2 pitch = new Vector2(0.95f, 1.05f);

        [Header("Kamera")]
        [Tooltip("Kamera sarsıntısı (m). 0: yok.")]
        [Min(0f)] public float shake;
        [Min(0f)] public float shakeDuration = 0.15f;

        [Header("Ekran (71)")]
        [Tooltip("Kenar parlaması (ScreenFx) tepe saydamlığı. 0: yok. Büyük ve orta yüz efektlerinde (Design Session 71).")]
        [Range(0f, 1f)] public float screenStrength;
        [Tooltip("Kenar parlamasının rengi (tarifin kendi rengi; yüzün rengi değil).")]
        public Color screenColor = Color.white;
        [Tooltip("Kenar parlamasının toplam süresi (sn).")]
        [Min(0.05f)] public float screenTime = 0.3f;
        [Tooltip("Aynı tarif bu kadar sn içinde bir kez parlar (0: bekleme yok). Ayrıca ScreenFx'in genel alışması uygulanır.")]
        [Min(0f)] public float screenCooldown = 4f;

        [Header("Zamanlama")]
        [Tooltip("Oynatmadan önce bekleme (sn, oyun zamanı).")]
        [Min(0f)] public float delay;
    }
}
