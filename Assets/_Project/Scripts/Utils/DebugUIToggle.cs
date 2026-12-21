#if UNITY_EDITOR   // 37: debug katmanı yalnız editörde (yayında yok; sahnedeki nesnesi EditorOnly)
using UnityEngine;

namespace DiceSiege.Utils
{
    /// <summary>
    /// 21: debug yazılarını (FPS, fizik, atış sonucu, atış tablosu, koşu bilgisi) aç/kapat. Klavyede Tab,
    /// telefonda üç parmakla dokunuş. Sahneye eklenmez; oyun açılınca kendini kurar (DontDestroyOnLoad).
    /// YAYINDAN ÖNCE debug bileşenleriyle birlikte tamamen kaldırılacak.
    /// </summary>
    public sealed class DebugUIToggle : MonoBehaviour
    {
        private const float Cooldown = 0.4f;
        private float _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (FindFirstObjectByType<DebugUIToggle>() != null) return;
            var go = new GameObject("[DebugUIToggle]");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugUIToggle>();
        }

        private void Update()
        {
            bool hit = Input.GetKeyDown(KeyCode.Tab);
            if (!hit && Input.touchCount >= 3)
            {
                for (int i = 0; i < Input.touchCount; i++)
                    if (Input.GetTouch(i).phase == TouchPhase.Began) { hit = true; break; }
            }
            if (!hit || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + Cooldown;
            DebugUI.Hidden = !DebugUI.Hidden;
        }
    }
}
#endif
