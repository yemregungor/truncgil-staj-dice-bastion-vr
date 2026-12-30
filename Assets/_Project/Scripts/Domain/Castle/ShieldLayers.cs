using System;
using System.Collections.Generic;

namespace DiceBastion.Domain
{
    /// <summary>
    /// A shield made of layers that fade at different times. Damage uses up the layer that would fade first,
    /// so a lasting shield is spent last.
    /// </summary>
    public sealed class ShieldLayers
    {
        private const float Never = float.PositiveInfinity;
        private const float EmptyAmount = 0.0001f;

        private struct Layer
        {
            public float Amount;
            public float FadesAt;
        }

        private readonly List<Layer> _layers = new List<Layer>(8);
        private readonly float _max;

        /// <summary>All layers together.</summary>
        public float Total { get; private set; }

        public ShieldLayers(float max)
        {
            _max = max;
        }

        /// <summary>Adds a layer that stays until it is used up.</summary>
        /// <returns>The amount that fitted under the maximum.</returns>
        public float AddLasting(float amount) => Add(amount, Never);

        /// <summary>Adds a layer that fades at the given game time.</summary>
        /// <returns>The amount that fitted under the maximum.</returns>
        public float AddUntil(float amount, float fadesAt) => Add(amount, fadesAt);

        /// <summary>Removes the layers whose time is over.</summary>
        public void Fade(float now)
        {
            int before = _layers.Count;
            for (int i = _layers.Count - 1; i >= 0; i--)
                if (now >= _layers[i].FadesAt) _layers.RemoveAt(i);
            if (_layers.Count != before) UpdateTotal();
        }

        /// <summary>Uses the shield against damage.</summary>
        /// <returns>The damage that the shield took.</returns>
        public float Absorb(float damage)
        {
            float absorbed = 0f;
            while (damage > 0f && _layers.Count > 0)
            {
                int index = FirstToFade();
                Layer layer = _layers[index];
                float taken = Math.Min(layer.Amount, damage);
                layer.Amount -= taken;
                damage -= taken;
                absorbed += taken;
                if (layer.Amount <= EmptyAmount) _layers.RemoveAt(index);
                else _layers[index] = layer;
            }
            UpdateTotal();
            return absorbed;
        }

        public void Clear()
        {
            _layers.Clear();
            Total = 0f;
        }

        private float Add(float amount, float fadesAt)
        {
            float added = Math.Min(amount, _max - Total);
            if (added <= 0f) return 0f;
            _layers.Add(new Layer { Amount = added, FadesAt = fadesAt });
            UpdateTotal();
            return added;
        }

        private int FirstToFade()
        {
            int first = 0;
            for (int i = 1; i < _layers.Count; i++)
                if (_layers[i].FadesAt < _layers[first].FadesAt) first = i;
            return first;
        }

        private void UpdateTotal()
        {
            Total = 0f;
            foreach (Layer layer in _layers) Total += layer.Amount;
        }
    }
}
