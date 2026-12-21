using System;
using DiceSiege.Data.Faces;
using DiceSiege.Data.Items;
using UnityEngine;

namespace DiceSiege.Dice
{
    /// <summary>
    /// Zarın eşya yuvaları (11, paket 2): en fazla 2 eşya (Slice &amp; Dice), aynı eşya iki kez takılmaz.
    /// Draft takar; koşu yeniden başlayınca silinir (DieThrower.ResetLoadouts). Sistemler etkileri buradan okur.
    /// DieThrower zar oluşturulurken ekler.
    /// </summary>
    public class DieItems : MonoBehaviour
    {
        public const int SlotCount = 2;

        private readonly DieItemConfig[] _slots = new DieItemConfig[SlotCount];

        /// <summary>Yuvalar değişti (el göstergesi için).</summary>
        public event Action<DieItems> Changed;

        public DieItemConfig Slot(int i) => i >= 0 && i < SlotCount ? _slots[i] : null;

        /// <summary>Dolu yuva sayısı.</summary>
        public int Count
        {
            get
            {
                int n = 0;
                for (int i = 0; i < SlotCount; i++) if (_slots[i] != null) n++;
                return n;
            }
        }

        /// <summary>İlk boş yuva (yoksa -1).</summary>
        public int FirstEmpty
        {
            get
            {
                for (int i = 0; i < SlotCount; i++) if (_slots[i] == null) return i;
                return -1;
            }
        }

        public bool Has(DieItemConfig item)
        {
            if (item == null) return false;
            for (int i = 0; i < SlotCount; i++) if (_slots[i] == item) return true;
            return false;
        }

        public void SetSlot(int i, DieItemConfig item)
        {
            if (i < 0 || i >= SlotCount) return;
            _slots[i] = item;
            Changed?.Invoke(this);
        }

        public void Clear()
        {
            bool any = false;
            for (int i = 0; i < SlotCount; i++)
            {
                if (_slots[i] != null) any = true;
                _slots[i] = null;
            }
            if (any) Changed?.Invoke(this);
        }

        // ------------------------------------------------------------------ etkiler

        /// <summary>Çarpma hasarı çarpanı (eşyaların çarpımı).</summary>
        public float ImpactMultiplier
        {
            get
            {
                float m = 1f;
                for (int i = 0; i < SlotCount; i++) if (_slots[i] != null) m *= _slots[i].ImpactMultiplier;
                return m;
            }
        }

        /// <summary>Savurma çarpanı (eşyaların çarpımı).</summary>
        public float KnockbackMultiplier
        {
            get
            {
                float m = 1f;
                for (int i = 0; i < SlotCount; i++) if (_slots[i] != null) m *= _slots[i].KnockbackMultiplier;
                return m;
            }
        }

        /// <summary>Buff alma mesafesine eklenen (m, toplam).</summary>
        public float PickupReachBonus
        {
            get
            {
                float r = 0f;
                for (int i = 0; i < SlotCount; i++) if (_slots[i] != null) r += _slots[i].PickupReachBonus;
                return r;
            }
        }

        /// <summary>15: Steady eşiğine eklenen güç (eşyaların toplamı; aynı eşya bir zarda iki kez olmaz).</summary>
        public float SteadyRangeBonus
        {
            get
            {
                float r = 0f;
                for (int i = 0; i < SlotCount; i++) if (_slots[i] != null) r += _slots[i].SteadyRangeBonus;
                return r;
            }
        }

        /// <summary>Bu yüz tetiklenince bir eşyanın etkisi var mı.</summary>
        public bool ActsOn(FaceConfig face)
        {
            for (int i = 0; i < SlotCount; i++) if (_slots[i] != null && _slots[i].ActsOn(face)) return true;
            return false;
        }

        /// <summary>Yüz tetiklendi: eşyaların sonuç etkileri (Blank Spark).</summary>
        public void OnFaceResolved(in FaceContext ctx, FaceConfig face)
        {
            for (int i = 0; i < SlotCount; i++) if (_slots[i] != null) _slots[i].OnFaceResolved(ctx, face);
        }

        /// <summary>İkinci tetikleme zarı (Lucky Echo). Tutarsa kaynağı döner.</summary>
        public bool TryRollEcho(out DieItemConfig source)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                var it = _slots[i];
                if (it == null || it.EchoChance <= 0f) continue;
                if (UnityEngine.Random.value < it.EchoChance) { source = it; return true; }
            }
            source = null;
            return false;
        }

        /// <summary>"Weighted, Magnet" (yoksa "none").</summary>
        public string Describe()
        {
            string s = "";
            for (int i = 0; i < SlotCount; i++)
                if (_slots[i] != null) s += (s.Length > 0 ? ", " : "") + _slots[i].displayName;
            return s.Length > 0 ? s : "none";
        }
    }
}
