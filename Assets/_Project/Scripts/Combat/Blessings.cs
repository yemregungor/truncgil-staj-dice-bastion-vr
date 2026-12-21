using System.Collections.Generic;
using DiceSiege.Data;
using DiceSiege.Dice;
using DiceSiege.Fx;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Combat
{
    /// <summary>
    /// Kutsama (13, 4b; Design Session #11 karar 6: "Çarpılsın"). Kutsama yüzü bekleyen bir çarpan bırakır; bu çarpan
    /// sonra atılan zara geçer ve o atışın çarpması ile yüzü onunla çarpılır (buff ve seviyeyle birlikte, Slay the Spire'daki
    /// gibi). İki Kutsama üst üste de çarpılır. Bekleyen Kutsama varken eldeki zarlar altın parlar: yüzler nabız gibi
    /// (DieFaces.SetBoost; eldeki zarda buff olmaz, çakışmaz) + çevresinde parıltı ("hangi zarı kutsayayım" kararı = hangi
    /// zarı sonra atacağın). Zar ele dönünce çarpanı biter; koşu değişince hepsi silinir.
    /// </summary>
    public class Blessings : MonoBehaviour
    {
        [SerializeField] private DieThrower thrower;
        [SerializeField] private RunController run;
        [Tooltip("Parıltı (13). Boş bırakılabilir.")]
        [SerializeField] private FxSystem fx;
        [Tooltip("Bekleyen Kutsama'da eldeki zarların parıltısı (döngülü tarif).")]
        [SerializeField] private FxCue glowCue;
        [SerializeField] private Color glowColor = new Color(1f, 0.82f, 0.35f, 1f);
        [Tooltip("Eldeki zarın yüz parlaması (emission gücü; buff parlamasıyla aynı dil).")]
        [SerializeField, Min(0f)] private float faceGlow = 1.2f;

        private readonly List<DieBody> _dice = new List<DieBody>(4);
        private readonly Dictionary<DieBody, float> _mult = new Dictionary<DieBody, float>(4);
        private readonly Dictionary<DieBody, int> _glow = new Dictionary<DieBody, int>(4);
        private readonly HashSet<DieBody> _boosted = new HashSet<DieBody>();

        /// <summary>Sonra atılan zara geçecek çarpan (1: bekleyen yok).</summary>
        public float Pending { get; private set; } = 1f;

        private void Start()
        {
            if (thrower == null) return;
            foreach (var d in thrower.Dice)
            {
                if (d == null || _dice.Contains(d)) continue;
                _dice.Add(d);
                _mult[d] = 1f;
                _glow[d] = 0;
                d.Launched += OnLaunched;
                d.Held += OnHeld;
            }
        }

        private void OnEnable()
        {
            if (run != null) run.StateChanged += OnRunStateChanged;
        }

        private void OnDisable()
        {
            if (run != null) run.StateChanged -= OnRunStateChanged;
        }

        private void OnDestroy()
        {
            foreach (var d in _dice)
            {
                if (d == null) continue;
                d.Launched -= OnLaunched;
                d.Held -= OnHeld;
            }
            _dice.Clear();
        }

        /// <summary>Bekleyen çarpanı çarpar (Kutsama yüzü; iki Kutsama üst üste çarpılır).</summary>
        public void Add(float multiplier)
        {
            if (multiplier <= 0f) return;
            Pending *= multiplier;
        }

        /// <summary>Zarın bu atıştaki Kutsama çarpanı (yoksa 1).</summary>
        public float MultiplierOf(DieBody die) => die != null && _mult.TryGetValue(die, out float m) ? m : 1f;

        /// <summary>Her şeyi siler (yeni koşu, liste).</summary>
        public void Clear()
        {
            Pending = 1f;
            foreach (var d in _dice)
            {
                _mult[d] = 1f;
                StopGlow(d);
            }
        }

        private void OnRunStateChanged(RunState s) => Clear();

        private void OnLaunched(DieBody die)
        {
            _mult[die] = Pending;
            Pending = 1f;
            StopGlow(die);
        }

        private void OnHeld(DieBody die) => _mult[die] = 1f;

        private void Update()
        {
            bool pending = Pending > 1.0001f;
            for (int i = 0; i < _dice.Count; i++)
            {
                var d = _dice[i];
                bool want = pending && d.State == DieState.Held;
                if (want)
                {
                    if (fx != null && glowCue != null && !fx.IsAlive(_glow[d]))
                        _glow[d] = fx.Attach(glowCue, d.transform.position, 0.5f, glowColor, 1e6f, d.transform);
                    if (!_boosted.Contains(d))
                    {
                        var faces = thrower.FacesOf(d);
                        if (faces != null) faces.SetBoost(glowColor, faceGlow);
                        _boosted.Add(d);
                    }
                }
                else StopGlow(d);
            }
        }

        private void StopGlow(DieBody d)
        {
            if (_glow.TryGetValue(d, out int h) && h != 0)
            {
                if (fx != null) fx.Stop(h);
                _glow[d] = 0;
            }
            if (_boosted.Remove(d))
            {
                var faces = thrower != null ? thrower.FacesOf(d) : null;
                if (faces != null) faces.ClearBoost();
            }
        }
    }
}
