using UnityEngine;

namespace DiceSiege.Fx
{
    /// <summary>
    /// 35: süs nesnesini kendi ekseni etrafında döndürür (Storm Giant karakolundaki rüzgâr ölçerin kepçeleri). Oyun zamanıyla
    /// (duraklatınca durur); hız ara sıra biraz değişir (rüzgâr hamlesi gibi).
    /// </summary>
    public class Spinner : MonoBehaviour
    {
        [Tooltip("Dönüş ekseni (yerel).")]
        [SerializeField] private Vector3 axis = Vector3.up;
        [Tooltip("Ortalama hız (derece / sn).")]
        [SerializeField] private float speed = 300f;
        [Tooltip("Hızın dalgalanması (0..1): hız speed × (1 ± bu) arasında yavaşça değişir.")]
        [SerializeField, Range(0f, 1f)] private float gustiness = 0.35f;

        private float _seed;

        private void Awake() => _seed = Random.value * 100f;

        private void Update()
        {
            float k = 1f + gustiness * (Mathf.PerlinNoise(_seed, Time.time * 0.4f) * 2f - 1f);
            transform.Rotate(axis, speed * k * Time.deltaTime, Space.Self);
        }
    }
}
