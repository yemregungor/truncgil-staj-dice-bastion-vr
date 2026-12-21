using System;
using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Fx;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Economy
{
    /// <summary>
    /// 59 (Design Session #59, K1, K4): kişiselleştirme. Güç vermez. 75 (2.2, geliştirici: "STYLE şimdilik kalksın"): kozmetikler
    /// (zar kaplaması, atış izi, nişan rengi; Flux'la ya da kazanılan) silindi; Flux'la alınanların bedeli kayıt taşımasında iade
    /// edildi (SaveSystem, sürüm 6), zarlar varsayılan görünüşte. Kayıttaki sahiplik / takılı alanlar durur, okunmaz.
    /// Geriye yüz kullanımı ve yüz ustalığı kaldı (geliştirici: "Yüz ustalığı kalsın").
    /// <para><b>Yüz kullanımı:</b> koşuda tetiklenen her yüz (yankılar ve Blank hariç) sayılır; koşu bitince kayda yazılır.</para>
    /// <para><b>Yüz ustalığı (kristal):</b> basamak = kullanım şartı + kristal (<see cref="StyleConfig.masteryUses"/>,
    /// <see cref="StyleConfig.masteryCrystals"/>); rozet ve 3. basamakta tetiklenince ışık halkası.</para>
    /// Kayıt: <see cref="ProgressData.style"/>. Ekran: Hangar → MASTERY.
    /// </summary>
    public class StyleSystem : MonoBehaviour
    {
        [SerializeField] private StyleConfig config;
        [SerializeField] private RunController run;
        [SerializeField] private FaceResolver resolver;
        [Tooltip("Ustalığın 3. basamağında yüz tetiklenince ışık halkası (boş: halka yok).")]
        [SerializeField] private EffectRings rings;
        [SerializeField] private float masteryRingRadius = 1.1f;
        [SerializeField] private bool logStyle = true;

        private readonly Dictionary<string, int> _runUses = new Dictionary<string, int>();

        /// <summary>Yüz kullanımı ya da ustalık değişti.</summary>
        public event Action Changed;

        public StyleConfig Config => config;
        public bool Enabled => config != null && config.enabled;
        public int Crystals => run != null && run.Progress != null ? run.Progress.crystals : 0;
        private StyleProgress Data => run != null && run.Progress != null ? run.Progress.style : null;

        // ------------------------------------------------------------------ yaşam döngüsü

        private void OnEnable()
        {
            if (resolver != null) resolver.FaceTriggered += OnFaceTriggered;
            if (run != null)
            {
                run.RunStarting += OnRunStarting;
                run.LevelEnded += OnLevelEnded;
            }
        }

        private void OnDisable()
        {
            if (resolver != null) resolver.FaceTriggered -= OnFaceTriggered;
            if (run != null)
            {
                run.RunStarting -= OnRunStarting;
                run.LevelEnded -= OnLevelEnded;
            }
        }

        // ------------------------------------------------------------------ yüz kullanımı

        private void OnRunStarting()
        {
            _runUses.Clear();
        }

        private void OnFaceTriggered(FaceResult r)
        {
            if (r.IsEcho || r.Face == null || r.Face is BlankFace || string.IsNullOrEmpty(r.Face.id)) return;
            _runUses.TryGetValue(r.Face.id, out int n);
            _runUses[r.Face.id] = n + 1;
            if (rings != null && Enabled && MasteryOf(r.Face) >= Mathf.Max(1, config.MasteryTiers))
                rings.Show(r.Position, masteryRingRadius, r.Face.color);
        }

        private void OnLevelEnded(RunResult r)
        {
            CommitUses();
            run.SaveNow();
        }

        /// <summary>Koşunun kullanımlarını kayda ekler (kaydetmez).</summary>
        private void CommitUses()
        {
            var d = Data;
            if (d == null || _runUses.Count == 0) return;
            int total = 0;
            foreach (var kv in _runUses)
            {
                var f = d.Face(kv.Key, true);
                f.uses += kv.Value;
                total += kv.Value;
            }
            if (logStyle) Debug.Log("[STYLE] face uses +" + total + " (" + _runUses.Count + " faces)");
            _runUses.Clear();
            Changed?.Invoke();
        }

        /// <summary>Bu koşuda şimdiye kadarki kullanım (test).</summary>
        public int RunUses(FaceConfig f) => f != null && _runUses.TryGetValue(f.id, out int n) ? n : 0;

        // ------------------------------------------------------------------ yüz ustalığı

        public int UsesOf(FaceConfig f)
        {
            var s = f != null ? Data?.Face(f.id, false) : null;
            return s != null ? s.uses : 0;
        }

        public int MasteryOf(FaceConfig f)
        {
            var s = f != null ? Data?.Face(f.id, false) : null;
            return s != null ? Mathf.Clamp(s.mastery, 0, MasteryTiers) : 0;
        }

        public int MasteryTiers => config != null ? config.MasteryTiers : 0;

        /// <summary>Sıradaki basamağın şartları; en üstteyse false.</summary>
        public bool NextMastery(FaceConfig f, out int uses, out int crystals)
        {
            uses = crystals = 0;
            int t = MasteryOf(f);
            if (f == null || config == null || t >= MasteryTiers) return false;
            uses = config.masteryUses[t];
            crystals = config.masteryCrystals[t];
            return true;
        }

        /// <summary>Sıradaki basamak açılabilir mi (kullanım yetiyor, kristal yetiyor).</summary>
        public bool CanMaster(FaceConfig f) =>
            Enabled && NextMastery(f, out int uses, out int crystals) && UsesOf(f) >= uses && Crystals >= crystals;

        /// <summary>Sıradaki ustalık basamağını açar (kristal harcar, kaydeder).</summary>
        public bool Master(FaceConfig f)
        {
            if (!CanMaster(f) || !NextMastery(f, out _, out int crystals)) return false;
            if (!run.SpendCrystals(crystals, "mastery:" + f.id)) return false;
            var s = Data.Face(f.id, true);
            s.mastery = Mathf.Clamp(s.mastery + 1, 0, MasteryTiers);
            run.SaveNow();
            if (logStyle) Debug.Log("[STYLE] mastery " + f.id + " → " + s.mastery + " (-" + crystals + " crystals)");
            Changed?.Invoke();
            return true;
        }
    }
}
