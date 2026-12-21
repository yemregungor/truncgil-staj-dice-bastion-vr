using UnityEngine;

namespace DiceSiege.Fx
{
    /// <summary>
    /// Uzay arka planının zamanı (17, 29.09). <c>SpaceBackground.shader</c> kaymayı ve parıldamayı
    /// Unity'nin <c>_Time</c>'ı yerine <c>_DS_SpaceTime</c> global değerinden alır. Bu bileşen değeri yalnız
    /// Play'de ilerletir: editörde yıldızlar durur. Ölçeksiz zaman kullanılır, duraklatmada ve draft'ta da süzülür.
    /// </summary>
    public class SpaceClock : MonoBehaviour
    {
        private static readonly int SpaceTimeId = Shader.PropertyToID("_DS_SpaceTime");

        private void OnEnable()
        {
            Shader.SetGlobalFloat(SpaceTimeId, 0f);
        }

        private void Update()
        {
            Shader.SetGlobalFloat(SpaceTimeId, Time.unscaledTime);
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(SpaceTimeId, 0f);
        }
    }
}
