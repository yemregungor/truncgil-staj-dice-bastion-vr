using DiceSiege.Combat;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Bomba Fitili (13, 4b; GDD 4: 2 sn sonra 60): zarın indiği yere bomba bırakılır, zar normal ele döner
    /// (Design Session #11 karar 3). Fitil yanarken tik sesi hızlanır, halka küçülür, bomba sarı yanıp söner;
    /// süre dolunca büyük patlama (uçanlara da). Buff hasarı büyütür. Echo: ikinci bomba.
    /// 34: Plasma Blast'tan ayrıldı: renk uyarı sarısı, panel sarı / siyah çerçeveli grafit, kendi patlaması (FX_FusionBlast),
    /// gövde uyarı kuşaklı (FxPrefabBuilder.BuildFusionBomb).
    /// Dalga temizlenince / koşu değişince bomba patlamadan söner.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Bomb Fuse", fileName = "Face_BombFuse")]
    public class BombFuseFace : FaceConfig
    {
        [Header("Bomb Fuse")]
        [Tooltip("Fitil (sn, GDD: 2).")]
        public float fuse = 2f;
        public float radius = 2.5f;
        public bool hitsFlying = true;
        [Tooltip("Tik aralığı (sn): başta → sonda (hızlanır).")]
        public Vector2 tickInterval = new Vector2(0.5f, 0.12f);
        [Tooltip("Halkanın yarıçapı patlama yarıçapının bu oranından bu oranına küçülür.")]
        public Vector2 tickRingScale = new Vector2(1f, 0.3f);

        [Header("Görünüş")]
        [Tooltip("Bomba gövdesi (sahne nesnesi, FxSystem havuzunda).")]
        public GameObject bombPrefab;
        [Tooltip("Fitilin ucunda döngülü kıvılcım.")]
        public FxCue fuseCue;
        [Tooltip("Her tikte (ses + küçülen halka).")]
        public FxCue tickCue;
        [Tooltip("Patlama.")]
        public FxCue explodeCue;
        [Tooltip("Fitil ucunun gövdeye göre yüksekliği (m).")]
        public float fuseTipHeight = 0.75f;
        public Color flashColor = new Color(1f, 0.85f, 0.3f, 1f);   // 34: kırmızıdan sarıya (varlıkta da)

        public override void Resolve(in FaceContext ctx)
        {
            ctx.Play(cue, ctx.Position, radius * tickRingScale.x, color);
            var e = new BombEffect
            {
                Duration = fuse,
                EndOnWaveClear = true,
                Face = this,
                Position = ctx.Position,
                Damage = basePower * ctx.PowerMultiplier,
                Enemies = ctx.Enemies,
                Fx = ctx.Fx
            };
            if (ctx.Effects != null) ctx.Effects.Run(e);
            else e.Explode();   // test / EffectRunner yoksa hemen
        }

        public override string Describe(int level) =>
            Text("{0} damage after {1} s\n{2} m, hits flyers", Num(PowerAt(level)), Num(fuse), Num(radius));
    }

    /// <summary>Yerde yanan bir bomba (13, 4b). Her tetiklemede yeni nesne.</summary>
    public sealed class BombEffect : TimedEffect
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public BombFuseFace Face;
        public Vector3 Position;
        public float Damage;
        public EnemyManager Enemies;
        public FxSystem Fx;

        private GameObject _body;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _block;
        private Color[] _baseColors;
        private int _fuseFx;
        private float _nextTick;
        private float _flash;

        /// <summary>Patladı mı, ne zaman (Elapsed, test).</summary>
        public bool Exploded { get; private set; }
        public float ExplodedAt { get; private set; } = -1f;
        public int TickCount { get; private set; }

        protected internal override void OnBegin()
        {
            if (Fx != null && Face.bombPrefab != null)
            {
                _body = Fx.TakeProp(Face.bombPrefab, Position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                _renderers = _body.GetComponentsInChildren<Renderer>();
                _baseColors = new Color[_renderers.Length];
                for (int i = 0; i < _renderers.Length; i++)
                {
                    var m = _renderers[i].sharedMaterial;
                    _baseColors[i] = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.black;
                }
                _block = new MaterialPropertyBlock();
                if (Face.fuseCue != null)
                    _fuseFx = Fx.Attach(Face.fuseCue, Position + Vector3.up * Face.fuseTipHeight, 0.3f, Face.color, 1e6f, _body.transform);
            }
            _nextTick = 0f;
        }

        protected internal override void OnUpdate(float dt)
        {
            float u = Duration > 0f ? Mathf.Clamp01(Elapsed / Duration) : 1f;
            _nextTick -= dt;
            if (_nextTick <= 0f)
            {
                TickCount++;
                if (Fx != null)
                    Fx.Play(Face.tickCue, Position, Face.radius * Mathf.Lerp(Face.tickRingScale.x, Face.tickRingScale.y, u), Face.color);
                _flash = 1f;
                _nextTick += Mathf.Lerp(Face.tickInterval.x, Face.tickInterval.y, u);
            }
            _flash = Mathf.Max(0f, _flash - dt * 7f);
            ApplyFlash(u);
        }

        private void ApplyFlash(float u)
        {
            if (_body == null) return;
            // yanıp sönme ve fitilin sonuna doğru şişme
            _body.transform.localScale = Face.bombPrefab.transform.localScale * (1f + 0.08f * _flash + 0.12f * u * u);
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, Color.Lerp(_baseColors[i], Face.flashColor, _flash * 0.8f));
                _block.SetColor(EmissionId, Face.flashColor * (_flash * 2f));
                _renderers[i].SetPropertyBlock(_block);
            }
        }

        protected internal override void OnEnd(bool cancelled)
        {
            if (Fx != null)
            {
                Fx.Kill(_fuseFx);
                if (_body != null)
                {
                    if (_renderers != null) foreach (var r in _renderers) r.SetPropertyBlock(null);
                    Fx.ReturnProp(_body);
                }
            }
            _fuseFx = 0;
            _body = null;
            if (!cancelled) Explode();
        }

        /// <summary>Patlama: alan hasarı + görünüş.</summary>
        internal void Explode()
        {
            if (Exploded) return;
            Exploded = true;
            ExplodedAt = Elapsed;
            var enemies = Enemies;
            float dmg = Damage;
            if (enemies != null)
                FaceConfig.ForEachInRadius(enemies, Position, Face.radius, Face.hitsFlying, (e, d) => enemies.Damage(e, dmg));
            if (Fx != null) Fx.Play(Face.explodeCue, Position, Face.radius, Face.color);
            if (SkyStrikes.Main != null)
            {
                SkyStrikes.Main.Scorch(Position, Face.radius * 1.1f, 0f, 2.4f);   // 75 (2. tur): yanık + kızgın kenar; 1.8: kor uzun
                SkyStrikes.Main.Aftermath(Position, Face.radius * 0.6f, Face.color, 2);   // 75 (1.8, kademeli A): büyük sonrası (duman, kor)
            }
        }
    }
}
