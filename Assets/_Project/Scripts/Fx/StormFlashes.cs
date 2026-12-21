using DiceSiege.Core;
using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Fx
{
    /// <summary>
    /// 35 (Faz 1 açıkları, madde 7): Storm Giant çevresinde şimşek çakmaları. Ara sıra (minGap–maxGap sn) gökten yere zikzak
    /// yıldırım (FxSystem.Bolt; Chain Lightning'in çizgisi, renk soğuk beyaz) ve yere değdiği yerde kısa kıvılcım (hitCue).
    /// Düştüğü yerler oyun alanının dışında: yan duvarların dışındaki şeritler (16:9'da ekranda) ve kapının gerisindeki bant
    /// (20:9'da ekranda); dikey çizgi kendi sütununda kalır, düşmanları ve alanı örtmez. 38: çakmaların çoğunda uzak gök gürültüsü
    /// (ikinci, art arda çakmada çalmaz).
    /// Oyun zamanıyla (duraklatınca çakmaz). Noktalar bu nesnenin yerel koordinatında (çevre kökü = arena kökü).
    /// </summary>
    public class StormFlashes : MonoBehaviour
    {
        [Tooltip("Yıldırımın düşebileceği alanlar (yerel; x, z merkez, w, d boyut). y yer yüksekliği.")]
        [SerializeField] private Rect[] areas =
        {
            new Rect(-6.6f, 2f, 0.7f, 18f),     // sol şerit, duvarın dışı (x -6.6 .. -5.9)
            new Rect(5.9f, 2f, 0.7f, 18f),      // sağ şerit
            new Rect(-6f, 24.6f, 12f, 2.6f)     // kapının gerisi (20:9'da HUD'un altında görünen bant)
        };
        [SerializeField] private float groundY = -0.6f;
        [Tooltip("Yıldırımın başladığı yükseklik (yerden).")]
        [SerializeField] private float skyHeight = 8f;
        [SerializeField, Min(0.2f)] private float minGap = 2.5f;
        [SerializeField, Min(0.2f)] private float maxGap = 6.5f;
        [Tooltip("Bazen hemen ardından ikinci çakma (sn içinde).")]
        [SerializeField, Range(0f, 1f)] private float doubleChance = 0.35f;
        [SerializeField] private Color color = new Color(0.82f, 0.93f, 1f, 1f);
        [Tooltip("Yere değdiği yerde (kıvılcım; sessiz tarif).")]
        [SerializeField] private FxCue hitCue;
        [SerializeField] private float hitRadius = 0.7f;
        [Header("Ses (38)")]
        [Tooltip("Uzak gök gürültüsü. None: sessiz.")]
        [SerializeField] private SfxId thunder = SfxId.StormThunder;
        [SerializeField, Range(0f, 2f)] private float thunderGain = 0.8f;
        [Tooltip("Çakmaların kaçında gök gürültüsü çalar.")]
        [SerializeField, Range(0f, 1f)] private float thunderChance = 0.7f;

        private FxSystem _fx;
        private float _next = -1f;
        private float _echo = -1f;
        private Vector3 _echoFrom, _echoTo;

        /// <summary>Test: bu nesnenin çaktığı yıldırım sayısı.</summary>
        public int Strikes { get; private set; }

        private void OnEnable()
        {
            _next = Time.time + Random.Range(1f, maxGap);
            _echo = -1f;
        }

        private void Update()
        {
            if (_echo > 0f && Time.time >= _echo)
            {
                _echo = -1f;
                Strike(_echoFrom + new Vector3(Random.Range(-0.6f, 0.6f), 0f, 0f), _echoTo);
            }
            if (Time.time < _next || areas == null || areas.Length == 0) return;
            _next = Time.time + Random.Range(minGap, Mathf.Max(minGap, maxGap));
            var a = areas[Random.Range(0, areas.Length)];
            var to = transform.TransformPoint(new Vector3(Random.Range(a.xMin, a.xMax), groundY, Random.Range(a.yMin, a.yMax)));
            var from = to + new Vector3(Random.Range(-1.2f, 1.2f), skyHeight, Random.Range(0.5f, 2.5f));
            Strike(from, to);
            if (thunder != SfxId.None && Random.value < thunderChance)
                Sfx.EmitAt(thunder, to, Random.Range(0.9f, 1.06f), thunderGain);   // 38
            if (Random.value < doubleChance)
            {
                _echo = Time.time + Random.Range(0.12f, 0.3f);
                _echoFrom = from;
                _echoTo = to;
            }
        }

        /// <summary>Bir yıldırım çakar (test de çağırır).</summary>
        public void Strike(Vector3 from, Vector3 to)
        {
            if (_fx == null) _fx = FindFirstObjectByType<FxSystem>();
            if (_fx == null) return;
            _fx.Bolt(from, to, color, 1.8f);
            if (hitCue != null) _fx.Play(hitCue, to, hitRadius, color);
            Strikes++;
        }
    }
}
