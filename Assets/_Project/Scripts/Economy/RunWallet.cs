using System;
using DiceSiege.Data;
using DiceSiege.Enemies;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Economy
{
    /// <summary>Altının nereden geldiği (HUD pulları, istatistik, test).</summary>
    public enum GoldSource { Kill, WaveBonus, StartNow, GoldFace, Start, Other }

    /// <summary>Kazanılan altın (tam sayı; kesirler cüzdanda birikir).</summary>
    public struct GoldGain
    {
        public int Amount;
        public GoldSource Source;
        /// <summary>Dünya konumu (düşman); yoksa HasPosition false (dalga bonusu: ekranın ortasından).</summary>
        public Vector3 Position;
        public bool HasPosition;
    }

    /// <summary>
    /// Koşunun altını (14, Design Session #12, karar 2; GDD 6.2, 8.1). Kaynaklar: öldürme (düşmanın goldReward +
    /// bonusGold'u), dalga temizleme bonusu, Altın Yüz. Gider: dükkan.
    /// 32: "Start now" bonusu (hazırlıkta kalan saniye × 1) kalktı: Supply Drop'tan sonra düşman öldürmeden Scrap geliyordu
    /// (geliştirici: "mantıksız"); ortalaması (bot 8 / dalga) dalga temizleme bonusuna eklendi (EconomyConfig.waveClearBase 23).
    /// Koşu başında sıfırlanır (meta'nın başlangıç altını eklenir), koşu bitince yanar (kalıcı ekonomiye sızmaz).
    /// Kesirli kazançlar (meta'nın +%10'u) birikir, tam sayı kısmı altındır.
    /// </summary>
    public class RunWallet : MonoBehaviour
    {
        [SerializeField] private EconomyConfig config;
        [SerializeField] private RunController run;
        [SerializeField] private EnemyManager enemies;
        [SerializeField] private WaveSpawner waves;
        [SerializeField] private bool logGold;

        private float _exact;

        public EconomyConfig Config => config;
        /// <summary>Harcanabilir altın.</summary>
        public int Gold => Mathf.FloorToInt(_exact + 1e-4f);
        /// <summary>Bu koşuda kazanılan / harcanan (istatistik).</summary>
        public int Earned { get; private set; }
        public int Spent { get; private set; }
        /// <summary>Kazanç çarpanı (meta: altın +%10).</summary>
        public float Multiplier { get; set; } = 1f;
        /// <summary>15 (#5): kademe kuralının altın çarpanı (Lean Purse 0.75; ArenaDirector). Meta çarpanıyla çarpılır.</summary>
        public float RuleMultiplier { get; set; } = 1f;
        /// <summary>Koşu başında eklenen altın (meta düğümü).</summary>
        public int StartBonus { get; set; }

        /// <summary>Altın kazanıldı (HUD pulları).</summary>
        public event Action<GoldGain> Gained;
        /// <summary>Altın harcandı (miktar).</summary>
        public event Action<int> SpentGold;
        /// <summary>Bakiye değişti (her sebeple, sıfırlama dahil).</summary>
        public event Action Changed;

        private void OnEnable()
        {
            if (run != null) run.StateChanged += OnRunStateChanged;
            if (enemies != null) enemies.Killed += OnKilled;
            if (waves != null) waves.WaveCleared += OnWaveCleared;
        }

        private void OnDisable()
        {
            if (run != null) run.StateChanged -= OnRunStateChanged;
            if (enemies != null) enemies.Killed -= OnKilled;
            if (waves != null) waves.WaveCleared -= OnWaveCleared;
        }

        private void OnRunStateChanged(RunState s)
        {
            if (s == RunState.Playing) ResetRun();
        }

        /// <summary>Yeni koşu: altın sıfır + başlangıç altını.</summary>
        public void ResetRun()
        {
            _exact = 0f;
            Earned = 0;
            Spent = 0;
            int start = (config != null ? config.startGold : 0) + Mathf.Max(0, StartBonus);
            _exact = start;
            Changed?.Invoke();
        }

        private bool Active => run == null || run.State == RunState.Playing;

        /// <summary>Altın ekler (× Multiplier). Kazanılan tam altını döner.</summary>
        public int Add(float amount, GoldSource source, Vector3? position = null)
        {
            if (amount <= 0f || !Active) return 0;
            int before = Gold;
            _exact += amount * Mathf.Max(0f, Multiplier) * Mathf.Max(0f, RuleMultiplier);
            int got = Gold - before;
            if (got <= 0) return 0;
            Earned += got;
            if (logGold) Debug.Log("[GOLD] +" + got + " " + source + " → " + Gold);
            Gained?.Invoke(new GoldGain
            {
                Amount = got,
                Source = source,
                Position = position ?? Vector3.zero,
                HasPosition = position.HasValue
            });
            Changed?.Invoke();
            return got;
        }

        /// <summary>48: harcamayı geri verir (dükkân kartı iptal edildi). Çarpansız; harcanan istatistiğinden de düşer.</summary>
        public void Refund(int price)
        {
            if (price <= 0) return;
            _exact += price;
            Spent = Mathf.Max(0, Spent - price);
            Changed?.Invoke();
        }

        /// <summary>Yetiyorsa harcar.</summary>
        public bool TrySpend(int price)
        {
            if (price < 0 || Gold < price) return false;
            _exact -= price;
            Spent += price;
            SpentGold?.Invoke(price);
            Changed?.Invoke();
            return true;
        }

        private void OnKilled(Enemy e)
        {
            if (e == null || e.Config == null || config == null) return;
            float baseGold = enemies != null ? enemies.GoldOf(e.Config) : e.Config.goldReward;   // 75 (Ö1): gezegenin ayarı
            float g = (baseGold + e.Config.bonusGold) * config.killGoldMultiplier;
            Vector3 p = e.Position;
            p.y += e.Config.hoverHeight + e.Config.height * 0.5f;
            Add(g, GoldSource.Kill, p);
        }

        private void OnWaveCleared(int wave)
        {
            if (config == null || waves == null || waves.IsFinal) return;   // Final'den sonra altın anlamsız (koşu biter)
            Add(config.waveClearBase + config.waveClearPerWave * wave, GoldSource.WaveBonus);
        }
    }
}
