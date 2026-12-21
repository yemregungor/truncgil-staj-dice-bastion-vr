using System;
using System.Collections.Generic;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Combat
{
    /// <summary>
    /// Süreli / gecikmeli bir etki (13, Design Session #11: efekt şablonu). Asset'e (FaceConfig) çalışma anı durumu
    /// yazılamadığı için süreli yüzler (4b: taret, bulut, fitil, girdap) ve gecikmeli tetiklemeler (Echo) bu nesnelerle
    /// çalışır. Zaman çizgisi: Delay → OnBegin → her karede OnUpdate, her Interval'de OnTick → Duration sonunda OnEnd.
    /// Finish() erken bitirir. Her tetiklemede yeni nesne (havuz yok: bitmiş etkinin yeniden kullanılması riski yok).
    /// </summary>
    public abstract class TimedEffect
    {
        /// <summary>Başlamadan önce bekleme (sn, oyun zamanı).</summary>
        public float Delay;
        /// <summary>Başladıktan sonraki süre (sn). 0: başlar başlamaz biter.</summary>
        public float Duration;
        /// <summary>Tik aralığı (sn). 0: tik yok.</summary>
        public float Interval;
        /// <summary>Dalga temizlenince erken biter (4b: draft zarları beklemesin).</summary>
        public bool EndOnWaveClear;

        internal float Age, NextTick;
        internal bool Started, Done, Ended;

        public bool IsRunning => Started && !Done;
        /// <summary>Başladıktan beri geçen süre (sn).</summary>
        public float Elapsed => Started ? Age - Delay : 0f;

        /// <summary>Etkiyi erken bitirir (OnEnd(false) çağrılır).</summary>
        public void Finish() => Done = true;

        protected internal virtual void OnBegin() { }
        protected internal virtual void OnTick() { }
        /// <summary>Başladıktan sonra her karede (4b: yay çizen mini zar, hızlanan fitil). dt oyun zamanı.</summary>
        protected internal virtual void OnUpdate(float dt) { }
        /// <summary>cancelled: koşu yeniden başladı / bitti ya da dalga temizlendi (etki sonucunu vermeden kesildi).</summary>
        protected internal virtual void OnEnd(bool cancelled) { }

        internal void ResetTimeline()
        {
            Age = 0f;
            NextTick = 0f;
            Started = false;
            Done = false;
            Ended = false;
        }

        /// <summary>OnEnd'i bir kez çağırır.</summary>
        internal void EndOnce(bool cancelled)
        {
            if (Ended) return;
            Ended = true;
            Done = true;
            OnEnd(cancelled);
        }
    }

    /// <summary>Gecikmeyle bir kez çalışan iş (Echo'nun ikinci tetiklemesi).</summary>
    public sealed class DelayedAction : TimedEffect
    {
        public Action Action;

        protected internal override void OnBegin()
        {
            var a = Action;
            Action = null;
            a?.Invoke();
            Finish();
        }

        protected internal override void OnEnd(bool cancelled) => Action = null;
    }

    /// <summary>
    /// Süreli / gecikmeli etkilerin tek sürücüsü (13). Oyun zamanıyla çalışır: duraklatmada ve draft açıkken durur.
    /// Koşu durumu değişince (yeniden başlatma, liste, bitiş) hepsi kesilir: eski koşunun Echo'su yeni koşuda patlamaz.
    /// Dalga temizlenince EndOnWaveClear olanlar biter.
    /// </summary>
    [DefaultExecutionOrder(-10)]   // yüzlerin tetiklendiği karede (FaceResolver) eklenen etki aynı karede sayılmaz
    public class EffectRunner : MonoBehaviour
    {
        [SerializeField] private RunController run;
        [SerializeField] private WaveSpawner waves;

        private readonly List<TimedEffect> _active = new List<TimedEffect>(16);
        private readonly List<TimedEffect> _added = new List<TimedEffect>(8);
        private bool _updating;

        /// <summary>74 (geliştirici: "fusion bomb patlamıyor eğitimde çıkınca"): eğitim dalga dışında oynanır; açıkken dalgaya bağlı
        /// etkiler (bomba vb.) dalga dışında da başlar. Yalnız <see cref="DiceSiege.Run.TrainingSystem"/> yazar.</summary>
        public static bool AllowOutsideWave { get; set; }

        /// <summary>Çalışan ve bekleyen etki sayısı.</summary>
        public int Count => _active.Count + _added.Count;

        private void OnEnable()
        {
            if (run != null) run.StateChanged += OnRunStateChanged;
            if (waves != null) waves.WaveCleared += OnWaveCleared;
        }

        private void OnDisable()
        {
            if (run != null) run.StateChanged -= OnRunStateChanged;
            if (waves != null) waves.WaveCleared -= OnWaveCleared;
            CancelAll();
        }

        private void OnRunStateChanged(RunState s) => CancelAll();

        // bir etkinin içinden (Update sırasında) çağrılabilir: listeden silmez, bitmiş işaretler; sıkıştırma Update'te
        private void OnWaveCleared(int wave)
        {
            Merge();
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var e = _active[i];
                if (e.EndOnWaveClear && !e.Ended) e.EndOnce(true);
            }
            if (!_updating) Compact();
        }

        /// <summary>Etkiyi başlatır (zaman çizgisi sıfırlanır). EndOnWaveClear olan etki dalga dışında başlamaz (65).</summary>
        public T Run<T>(T effect) where T : TimedEffect
        {
            if (effect == null) return null;
            effect.ResetTimeline();
            // 65: dalga bittikten sonra çözülen yüz (son düşmanı çarpma öldürdü, zar sonra durdu) ya da dalga arası atılan
            // zar: dalgaya bağlı etki başlamaz; yoksa sonraki dalgaya taşınıp zar atılmadan hasar veriyordu.
            if (effect.EndOnWaveClear && waves != null && !waves.InWave && !AllowOutsideWave)
            {
                effect.EndOnce(true);
                return effect;
            }
            if (_updating) _added.Add(effect);
            else _active.Add(effect);
            return effect;
        }

        /// <summary>Koşulu tutan ilk çalışan / bekleyen etki (4b: Echo'da aynı zarın tareti / girdabı). Yoksa null.</summary>
        public T Find<T>(Func<T, bool> match) where T : TimedEffect
        {
            for (int i = 0; i < _active.Count; i++)
                if (_active[i] is T t && !t.Ended && !t.Done && (match == null || match(t))) return t;
            for (int i = 0; i < _added.Count; i++)
                if (_added[i] is T t && !t.Ended && !t.Done && (match == null || match(t))) return t;
            return null;
        }

        /// <summary>delay sn sonra bir kez çalıştırır.</summary>
        public DelayedAction Schedule(float delay, Action action) =>
            Run(new DelayedAction { Delay = Mathf.Max(0f, delay), Action = action });

        /// <summary>Hepsini keser (OnEnd(true)).</summary>
        public void CancelAll()
        {
            Merge();
            for (int i = _active.Count - 1; i >= 0; i--) _active[i].EndOnce(true);
            if (!_updating) _active.Clear();
        }

        private void Merge()
        {
            if (_added.Count == 0) return;
            _active.AddRange(_added);
            _added.Clear();
        }

        private void Update()
        {
            Merge();
            float dt = Time.deltaTime;
            if (dt <= 0f || _active.Count == 0) return;
            _updating = true;
            try
            {
                for (int i = 0; i < _active.Count; i++)
                {
                    var e = _active[i];
                    if (e.Ended) continue;   // bu karede kesildi (dalga temizlendi / koşu değişti)
                    if (e.Done) { e.EndOnce(false); continue; }   // dışarıdan Finish()
                    e.Age += dt;
                    if (!e.Started)
                    {
                        if (e.Age < e.Delay) continue;
                        e.Started = true;
                        e.NextTick = e.Interval;
                        e.OnBegin();
                    }
                    if (!e.Done) e.OnUpdate(dt);
                    float t = e.Age - e.Delay;
                    if (e.Interval > 0f)
                        while (!e.Done && t >= e.NextTick && e.NextTick <= e.Duration + 1e-4f)
                        {
                            e.OnTick();
                            e.NextTick += e.Interval;
                        }
                    if (!e.Done && t >= e.Duration) e.Done = true;
                    if (e.Done) e.EndOnce(false);
                }
            }
            finally
            {
                _updating = false;
            }
            Compact();
            Merge();
        }

        // bitenleri sıkıştır (ayırma yok)
        private void Compact()
        {
            int w = 0;
            for (int r = 0; r < _active.Count; r++)
                if (!_active[r].Ended) _active[w++] = _active[r];
            _active.RemoveRange(w, _active.Count - w);
        }
    }
}
