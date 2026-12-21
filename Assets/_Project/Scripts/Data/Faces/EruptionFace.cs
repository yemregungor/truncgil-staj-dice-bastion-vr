using DiceSiege.Combat;
using DiceSiege.Data;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Eruption (25, Design Session #25 K5: gezegen kuralına bağlı yüz, Volcanic World Level 17'de açılır): zarın indiği yerde
    /// geçici bir lav bacası açılır. Kısa bir kızarmadan (uyarı) sonra püskürür: alandakilere patlama hasarı (ateş direnci
    /// işlemez: patlama) + dışarı ve kapıya doğru savurma; püskürme boyunca bacanın kendi yanması (ateş direnciyle azalır,
    /// LavaVent). Baca gezegenin bacalarıyla aynı kuralda: püskürürken üstündeki, sonucu henüz kesinleşmemiş zarlar havaya
    /// fırlar (kuralla sinerji: risk / ödül), kılavuz kızaran bacada kırmızı. Yüzü tetikleyen zarın sonucu kesinleştiği için
    /// o fırlamaz. Buff savurmayı büyütür. Dalga temizlenince baca söner. Sayılar ilk değerler (Zorluk + Denge DS'i).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Eruption", fileName = "Face_Eruption")]
    public class EruptionFace : FaceConfig
    {
        [Header("Eruption")]
        [Tooltip("Bacanın yarıçapı (m).")]
        public float radius = 1.8f;
        [Tooltip("Kızarma (uyarı) süresi: püskürmeden önce (sn).")]
        public float delay = 0.8f;
        [Tooltip("Püskürme süresi (sn): bu sürede baca yakar ve zarları fırlatır.")]
        public float eruptTime = 1.2f;
        [Tooltip("Püskürmede yanma (saniyede; ateş direnciyle azalır).")]
        public float burnPerSecond = 20f;
        [Tooltip("Savurma mesafesi (m). Buff'la çarpılır.")]
        public float pushDistance = 1.5f;
        [Tooltip("Savurma yönünün kapıya (+z) eğimi.")]
        public float backBias = 0.4f;
        public float pushDuration = 0.35f;
        public float pushHop = 0.4f;
        public bool hitsFlying = true;

        [Header("Görünüş")]
        [Tooltip("Bacanın görünüşü (düzenlerdeki bacalarla aynı: M_FxLine).")]
        public Material ventMaterial;
        [Tooltip("Püskürme (bacanın kendi efekti).")]
        public FxCue eruptCue;
        [Tooltip("75 (2. tur): püskürmede fırlayan taşlar geri yağar (Fx_Eruption_Rain). Boş: yok.")]
        public FxCue rainCue;

        public override void Resolve(in FaceContext ctx)
        {
            ctx.Play(cue, ctx.Position, radius, color);
            var e = new EruptionEffect
            {
                Duration = delay + eruptTime,
                EndOnWaveClear = true,
                Face = this,
                Position = ctx.Position,
                Damage = basePower * ctx.PowerMultiplier,
                Push = pushDistance * ctx.Buff,
                Enemies = ctx.Enemies,
                Fx = ctx.Fx
            };
            if (ctx.Effects != null) ctx.Effects.Run(e);
            else e.Blast();   // test / EffectRunner yoksa hemen (baca açılmaz)
        }

        public override string Describe(int level) =>
            Text("Vent erupts after {0} s, {1} m\n{2} damage + burn, pushes back\nLaunches nearby dice",
                 Num(delay), Num(radius), Num(PowerAt(level)));
    }

    /// <summary>Eruption'ın geçici bacası (25). Her tetiklemede yeni nesne; süresi (kızarma + püskürme) bitince söner.</summary>
    public sealed class EruptionEffect : TimedEffect
    {
        public EruptionFace Face;
        public Vector3 Position;
        public float Damage;
        public float Push;
        public EnemyManager Enemies;
        public FxSystem Fx;

        private LavaVent _vent;

        /// <summary>Açılan baca (test); söndüyse null.</summary>
        public LavaVent Vent => _vent;
        /// <summary>Patladı mı, ne zaman (Elapsed), kaç düşmana değdi (test).</summary>
        public bool Blasted { get; private set; }
        public float BlastedAt { get; private set; } = -1f;
        public int Hits { get; private set; }

        protected internal override void OnBegin()
        {
            var go = new GameObject("Eruption");
            go.transform.position = new Vector3(Position.x, 0f, Position.z);
            _vent = go.AddComponent<LavaVent>();
            // sönük süresi 0: hemen kızarır, delay sonra püskürür; süre bitince (bir döngü) kalkar
            _vent.Configure(Face.radius, 0f, Face.delay, Face.eruptTime, 0f, Face.ventMaterial, Face.eruptCue);
            _vent.SetBurn(Face.burnPerSecond);
        }

        protected internal override void OnUpdate(float dt)
        {
            if (!Blasted && (Elapsed >= Face.delay || (_vent != null && _vent.Phase == VentPhase.Erupting))) Blast();
        }

        protected internal override void OnEnd(bool cancelled)
        {
            if (!cancelled && !Blasted) Blast();
            if (_vent != null) Object.Destroy(_vent.gameObject);
            _vent = null;
        }

        /// <summary>Püskürmenin ilk anı: alan hasarı + savurma (yanmayı baca sürdürür).</summary>
        internal void Blast()
        {
            if (Blasted) return;
            Blasted = true;
            BlastedAt = Elapsed;
            if (Fx != null && Face.rainCue != null) Fx.Play(Face.rainCue, Position, Face.radius, Face.color);   // 75: geri yağan taşlar
            if (SkyStrikes.Main != null) SkyStrikes.Main.Scorch(Position, Face.radius * 1.2f, 0.6f);
            var enemies = Enemies;
            if (enemies == null) return;
            Vector3 center = Position;
            float dmg = Damage, push = Push, bias = Face.backBias, dur = Face.pushDuration, hop = Face.pushHop;
            FaceConfig.ForEachInRadius(enemies, center, Face.radius, Face.hitsFlying, (e, d) =>
            {
                Hits++;
                if (dmg > 0f && enemies.Damage(e, dmg)) return;
                if (push <= 0f) return;
                Vector3 radial = e.Position - center;
                radial.y = 0f;
                radial = radial.sqrMagnitude > 1e-4f ? radial.normalized : Vector3.forward;
                enemies.Knockback(e, (radial + Vector3.forward * bias).normalized, push, dur, hop);
            });
        }
    }
}
