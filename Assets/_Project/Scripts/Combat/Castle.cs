using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiceSiege.Combat
{
    /// <summary>
    /// Kalenin canı ve kalkanı. Transform'un z'si kale hattı: düşmanlar bu hattın önünde durup kuşatır.
    /// Nesne [Gameplay]/SiegeLine üzerinde, kalenin ön yüzünde.
    /// Kalkan (07, Shield yüzü): hasarı candan önce emer, koşu yeniden başlayınca sıfırlanır (27: Shield yüzününki söner).
    /// Onarım (11, draft kartı): can en fazla azamisine kadar artar.
    /// 14: meta ağacı azami canı artırır (MaxHpBonus; koşu başında ResetHp yeni azamiyle doldurur).
    /// 15 (#5): kademe kuralı kaleyi eksik canla başlatabilir (StartHpFraction).
    /// 24: Devam Et yıkılmış kaleyi geri getirir (Revive).
    /// 27 (K5, geçici kalkan): Shield yüzünün kalkanı (AddTimedShield) faceShieldLifetime saniye sonra söner (Slay the Spire'ın
    /// Block'u gibi: Shield bir zamanlama kararı, Core bankası değil). Kalkan katmanlar halinde tutulur; hasarı önce en erken
    /// sönecek katman emer. Meta'nın başlangıç kalkanı (AddShield) sönmez. Üst sınır toplamda.
    /// </summary>
    public class Castle : MonoBehaviour
    {
        [Tooltip("GDD Ek A: 100 (meta ile 150'ye kadar).")]
        [SerializeField] private float maxHp = 100f;
        [Tooltip("GDD Ek A: kalkan üst sınırı 50.")]
        [SerializeField] private float maxShield = 50f;
        [Tooltip("27 (K5): Shield yüzünün kalkanı bu kadar saniye (oyun zamanı) sonra söner. 0: sönmez (27'den önceki davranış).")]
        [SerializeField, Min(0f)] private float faceShieldLifetime = 6f;

        private struct ShieldLayer
        {
            public float Amount;
            public float Expire;   // < 0: sönmez
        }

        private readonly List<ShieldLayer> _shield = new List<ShieldLayer>(8);

        public float Hp { get; private set; }
        public float MaxHp => maxHp + Mathf.Max(0f, MaxHpBonus);
        /// <summary>Meta'nın azami can eki (14: "Castle HP +10" düğümü).</summary>
        public float MaxHpBonus { get; set; }
        /// <summary>15 (#5): koşu başında can = azami × bu oran (Cracked Walls 0.75; ArenaDirector). 1: dolu.</summary>
        public float StartHpFraction { get; set; } = 1f;
        public float Shield { get; private set; }
        public float MaxShield => maxShield;
        /// <summary>27: Shield yüzünün kalkanının ömrü (sn; 0 sönmez).</summary>
        public float FaceShieldLifetime { get => faceShieldLifetime; set => faceShieldLifetime = Mathf.Max(0f, value); }
        public bool IsDestroyed => Hp <= 0f;
        /// <summary>Kale hattının z'si.</summary>
        public float FrontZ => transform.position.z;

        /// <summary>Candan düşen hasar (kalkanın emdiği hariç).</summary>
        public event Action<Castle, float> Damaged;
        public event Action<Castle> Destroyed;
        /// <summary>Onarımla gerçekte kazanılan can (11).</summary>
        public event Action<Castle, float> Healed;

        private void Awake() => ResetHp();

        private void Update()
        {
            if (_shield.Count == 0) return;
            float now = Time.time;
            bool changed = false;
            for (int i = _shield.Count - 1; i >= 0; i--)
                if (_shield[i].Expire >= 0f && now >= _shield[i].Expire) { _shield.RemoveAt(i); changed = true; }
            if (changed) SumShield();
        }

        public void ResetHp()
        {
            Hp = Mathf.Max(1f, MaxHp * Mathf.Clamp01(StartHpFraction));
            ClearShield();
        }

        /// <summary>Sönmeyen kalkan ekler (meta'nın başlangıç kalkanı), üst sınıra kadar. Gerçekte eklenen miktarı döner.</summary>
        public float AddShield(float amount) => AddLayer(amount, -1f);

        /// <summary>27 (K5): Shield yüzünün kalkanı: FaceShieldLifetime saniye sonra söner (0: sönmez). Gerçekte eklenen.</summary>
        public float AddTimedShield(float amount) => AddLayer(amount, faceShieldLifetime > 0f ? Time.time + faceShieldLifetime : -1f);

        private float AddLayer(float amount, float expire)
        {
            if (IsDestroyed || amount <= 0f) return 0f;
            float add = Mathf.Min(amount, Mathf.Max(0f, maxShield - Shield));
            if (add <= 0f) return 0f;
            _shield.Add(new ShieldLayer { Amount = add, Expire = expire });
            SumShield();
            return add;
        }

        private void SumShield()
        {
            float s = 0f;
            foreach (var l in _shield) s += l.Amount;
            Shield = s;
        }

        private void ClearShield()
        {
            _shield.Clear();
            Shield = 0f;
        }

        /// <summary>Kalkanın emdiği miktar: önce en erken sönecek katman, sönmeyen en son.</summary>
        private float Absorb(float amount)
        {
            float absorbed = 0f;
            while (amount > 0f && _shield.Count > 0)
            {
                int pick = 0;
                float best = float.MaxValue;
                for (int i = 0; i < _shield.Count; i++)
                {
                    float key = _shield[i].Expire < 0f ? float.MaxValue - 1f : _shield[i].Expire;
                    if (key < best) { best = key; pick = i; }
                }
                var l = _shield[pick];
                float take = Mathf.Min(l.Amount, amount);
                l.Amount -= take;
                amount -= take;
                absorbed += take;
                if (l.Amount <= 0.0001f) _shield.RemoveAt(pick); else _shield[pick] = l;
            }
            SumShield();
            return absorbed;
        }

        /// <summary>Can ekler, en fazla azamisine kadar (11: onarım kartı). Gerçekte eklenen miktarı döner.</summary>
        public float Heal(float amount)
        {
            if (IsDestroyed || amount <= 0f) return 0f;
            float before = Hp;
            Hp = Mathf.Min(MaxHp, Hp + amount);
            float healed = Hp - before;
            if (healed > 0f) Healed?.Invoke(this, healed);
            return healed;
        }

        /// <summary>
        /// 24 (Devam Et): kaleyi (yıkılmış da olsa) azami canın bu oranıyla geri getirir; kalkan sıfırlanır. Gerçekte eklenen can.
        /// </summary>
        public float Revive(float fraction)
        {
            float before = Hp;
            Hp = Mathf.Max(1f, MaxHp * Mathf.Clamp01(fraction));
            ClearShield();
            float gained = Hp - before;
            if (gained > 0f) Healed?.Invoke(this, gained);
            return gained;
        }

        /// <summary>31: kalkanın emdiği hasar (ses).</summary>
        public event Action<Castle, float> Absorbed;

        /// <summary>50: son hasarın kaynağı (düşmanın türü; boss'un çalması gibi kaynaksızda null). Damaged sırasında okunur.</summary>
        public Data.EnemyConfig LastAttacker { get; private set; }

        /// <summary>50: kaynağıyla hasar (yenilgi öğüdü için Çekirdek'e en çok hasar veren tür sayılır).</summary>
        public void TakeDamage(float amount, Data.EnemyConfig source)
        {
            LastAttacker = source;
            TakeDamage(amount);
            LastAttacker = null;
        }

        public void TakeDamage(float amount)
        {
            if (IsDestroyed || amount <= 0f) return;
            float absorbed = Absorb(amount);
            if (absorbed > 0f) Absorbed?.Invoke(this, absorbed);
            amount -= absorbed;
            if (amount <= 0f) return;
            Hp = Mathf.Max(0f, Hp - amount);
            Damaged?.Invoke(this, amount);
            if (Hp <= 0f) Destroyed?.Invoke(this);
        }
    }
}
