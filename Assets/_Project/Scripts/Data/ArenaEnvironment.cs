using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>
    /// Gezegenin görsel çevresi (18, Design Session #18): model, ışık lekeleri, arka plan (prefab) + ana ışık, ortam ve
    /// kamera arka plan rengi. Oyun alanı ve collider'lar sahnede sabit; çevre yalnız görsel. Zemin parlaklığı 0.08–0.10
    /// bandında olmalı (düşmanlar zemine ≥ 2 kontrast).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Arena Environment", fileName = "Environment")]
    public class ArenaEnvironment : ScriptableObject
    {
        [Tooltip("Görsel çevre prefab'ı; [Environment]/Visuals altına kurulur. Collider içermemeli.")]
        public GameObject prefab;

        [Header("Ana ışık")]
        public Color lightColor = new Color(0.92f, 0.95f, 1f);
        [Min(0f)] public float lightIntensity = 1.15f;
        public Vector3 lightEuler = new Vector3(55f, 30f, 0f);

        [Header("Ortam")]
        public Color ambientColor = new Color(0.20f, 0.22f, 0.30f);
        public Color cameraBackground = new Color(0.035f, 0.045f, 0.09f);
    }
}
