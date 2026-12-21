using UnityEngine;

namespace DiceSiege.Core
{
    /// <summary>
    /// Açılış ayarları: hedef kare hızı ve ekranın kararmaması (05).
    /// Android'de varsayılan hedef 30 fps; 60 için açıkça istenmesi gerekiyor.
    /// Mobilde vSync ayarı yok sayılır, geçerli olan targetFrameRate.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GameBootstrap : MonoBehaviour
    {
        [Tooltip("Hedef kare hızı (fps).")]
        [SerializeField] private int targetFrameRate = 60;
        [Tooltip("Oyun açıkken ekran kendiliğinden kararmasın.")]
        [SerializeField] private bool keepScreenOn = true;

        private void Awake()
        {
            Application.targetFrameRate = targetFrameRate;
            if (keepScreenOn) Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
    }
}
