using System;
using UnityEngine;

namespace DiceSiege.Run
{
    /// <summary>
    /// Koşu içi güçlendirmeler (14, Design Session #12, karar 4): dükkanın "Dice power +%10"u, her alımda yığılır
    /// (toplanarak: 2 alım = +%20). Çarpma hasarı (DieImpactSystem) ve yüz gücü (FaceResolver → FaceContext.PowerMultiplier)
    /// bununla çarpılır. Koşu başında sıfırlanır; koşu bitince yanar. Meta'nın koşu başı etkileri de ileride buradan (Adım 4).
    /// </summary>
    public class RunBoosts : MonoBehaviour
    {
        [SerializeField] private RunController run;

        /// <summary>Zar gücü çarpanı (1: yok; iki alım: 1.2).</summary>
        public float DicePower { get; private set; } = 1f;

        /// <summary>Bir güçlendirme değişti (sıfırlama dahil).</summary>
        public event Action Changed;

        private void OnEnable()
        {
            if (run != null) run.StateChanged += OnRunStateChanged;
        }

        private void OnDisable()
        {
            if (run != null) run.StateChanged -= OnRunStateChanged;
        }

        private void OnRunStateChanged(RunState s)
        {
            if (s == RunState.Playing) ResetRun();
        }

        /// <summary>Yeni koşu: güçlendirme yok.</summary>
        public void ResetRun()
        {
            DicePower = 1f;
            Changed?.Invoke();
        }

        /// <summary>Zar gücüne ekler (0.1 = +%10).</summary>
        public void AddDicePower(float step)
        {
            if (step <= 0f) return;
            DicePower += step;
            Changed?.Invoke();
        }
    }
}
