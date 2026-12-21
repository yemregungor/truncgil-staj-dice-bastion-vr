#if UNITY_EDITOR   // 37: debug katmanı yalnız editörde (yayında yok; sahnedeki nesnesi EditorOnly)
using DiceSiege.Enemies;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Utils
{
    /// <summary>
    /// Geçici (IMGUI) test tuşları: X tüm düşmanları öldürür, N hazırlığı atlar. Editörde altta ipucu satırı ve düşman sayısı.
    /// 3b: dalga, kale ve orta yazılar HUD'a (UI Toolkit, HudScreen) taşındı; burada sadece test kısmı kaldı.
    /// </summary>
    public class DebugRunOverlay : MonoBehaviour
    {
        [SerializeField] private EnemyManager enemies;
        [SerializeField] private WaveSpawner waves;
        [SerializeField] private RunController run;

        private GUIStyle _small, _shSmall;
        private int _size;

        private void Update()
        {
            if (run == null || run.State != RunState.Playing || run.IsPaused) return;
            // öldürme hasarı düşmanın canı kadar: en yüksek vuruş istatistiği anlamlı kalsın
            if (Input.GetKeyDown(KeyCode.X) && enemies != null)
                while (enemies.ActiveCount > 0)
                {
                    var e = enemies.Active[enemies.ActiveCount - 1];
                    enemies.Damage(e, Mathf.Max(1f, e.Hp));
                }
            if (Input.GetKeyDown(KeyCode.N) && waves != null) waves.SkipCountdown();
        }

        private void OnGUI()
        {
            // tuş ipuçları sadece klavyesi olan editörde (telefonda X/N yok)
            if (!Application.isEditor || DebugUI.Suppressed || run == null || run.State != RunState.Playing) return;
            if (Event.current.type != EventType.Repaint) return;
            EnsureStyles();
            string pending = waves != null && waves.PendingCount > 0 ? " (+" + waves.PendingCount + ")" : "";
            string text = "[X] kill all    [N] skip prep    [Esc] pause    Enemies " + (enemies != null ? enemies.ActiveCount : 0) + pending;
            float hs = _size * 1.1f;
            float bottom = Screen.height - Screen.height * 0.01f;
            var r = new Rect(16f, bottom - hs, Screen.width - 32f, hs);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, _shSmall);
            _small.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
            GUI.Label(r, text, _small);
        }

        private void EnsureStyles()
        {
            int size = Mathf.Max(12, Mathf.RoundToInt(Screen.width * 0.03f));
            if (_small != null && _size == size) return;
            _size = size;
            _small = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(size * 0.75f), alignment = TextAnchor.MiddleCenter
            };
            _shSmall = new GUIStyle(_small);
            _shSmall.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
        }
    }
}
#endif
