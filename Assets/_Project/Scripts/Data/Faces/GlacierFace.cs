using DiceSiege.Combat;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Glacier (25, Design Session #25 K5: gezegen kuralına bağlı yüz, Frost Moon Level 9'da açılır): zarın indiği yere
    /// süreli bir buz yaması bırakır (SurfaceZone, Ice). Yamadaki düşmanlar yavaşlar (soğuk direnciyle azalır: Shardback
    /// hiç, Frost Infantry yarı), sonraki zarlar yamada uzağa kayar (gezegen kuralıyla sinerji). İndiği anda alandakilere
    /// küçük hasar. Buff süreyi uzatır. Dalga temizlenince erir. Yamalar üst üste binebilir. Sayılar ilk değerler
    /// (Zorluk + Denge Design Session'ı).
    /// 35: kendi görseli: dökümde zeminden fırlayan buz sivrileri (cue: FX_GlacierSpikes, kısa süre durup kırılır); yama
    /// süresince kenarında küçük kristaller, soğuk sis ve parıltı (loopCue: FX_GlacierLoop).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Glacier", fileName = "Face_Glacier")]
    public class GlacierFace : FaceConfig
    {
        [Header("Glacier")]
        [Tooltip("Yamanın yarıçapı (m).")]
        public float radius = 2.5f;
        [Tooltip("Yamanın süresi (sn). Buff'la çarpılır.")]
        public float duration = 8f;
        [Tooltip("Yamadaki düşmanın yavaşlaması (0.5: yarı hız).")]
        [Range(0f, 1f)] public float slow = 0.5f;
        [Tooltip("İndiği anki hasar uçanlara da işler mi (19: yüz etkileri uçanları da etkiler).")]
        public bool hitsFlying = true;
        [Tooltip("Yamanın görünüşü (düzenlerdeki buz yamalarıyla aynı: M_FxLine).")]
        public Material zoneMaterial;
        [Tooltip("35: yama süresince (kenarda kristaller, sis, parıltı).")]
        public FxCue loopCue;

        public override void Resolve(in FaceContext ctx)
        {
            var enemies = ctx.Enemies;
            float dmg = basePower * ctx.PowerMultiplier;
            if (enemies != null && dmg > 0f)
                ForEachInRadius(enemies, ctx.Position, radius, hitsFlying, (e, d) => enemies.Damage(e, dmg));
            ctx.Play(cue, ctx.Position, radius, color);
            var fx = new GlacierEffect { Duration = duration * ctx.Buff, EndOnWaveClear = true, Face = this, Position = ctx.Position, Fx = ctx.Fx };
            if (ctx.Effects != null) ctx.Effects.Run(fx);
        }

        public override string Describe(int level) =>
            Text("Ice patch for {0} s, {1} m\nEnemies on it {2}% slower\n{3} damage",
                 Num(duration), Num(radius), Num(slow * 100f), Num(PowerAt(level)));
    }

    /// <summary>Glacier'ın bıraktığı buz yaması (25). Her tetiklemede yeni nesne; yama kendi süresi sonunda söner.</summary>
    public sealed class GlacierEffect : TimedEffect
    {
        public GlacierFace Face;
        public Vector3 Position;
        public FxSystem Fx;

        private SurfaceZone _zone;
        private int _loop;

        /// <summary>Kurulan yama (test); söndüyse null.</summary>
        public SurfaceZone Zone => _zone;

        protected internal override void OnBegin()
        {
            var go = new GameObject("Glacier");
            go.transform.position = new Vector3(Position.x, 0f, Position.z);
            _zone = go.AddComponent<SurfaceZone>();
            float d = Face.radius * 2f;
            _zone.Configure(SurfaceZone.Shape.Ellipse, new Vector2(d, d), Face.zoneMaterial, Duration, Face.slow);
            // yüzün renginde (düzenlerdeki buz yamalarından ayrılsın: bu yama düşmanı da yavaşlatır)
            var c = Face.color;
            _zone.SetLook(new Color(c.r, c.g, c.b, 0.16f), new Color(Mathf.Lerp(c.r, 1f, 0.35f), Mathf.Lerp(c.g, 1f, 0.35f), Mathf.Lerp(c.b, 1f, 0.35f), 0.95f));
            if (Fx != null && Face.loopCue != null) _loop = Fx.Attach(Face.loopCue, go.transform.position, Face.radius, c, Duration);   // 35
        }

        protected internal override void OnEnd(bool cancelled)
        {
            // süre dolunca yama kendi söner (SurfaceZone.lifetime); dalga temizlendi / koşu değişti: hemen kalkar
            if (cancelled && _zone != null) Object.Destroy(_zone.gameObject);
            _zone = null;
            if (Fx != null) Fx.Stop(_loop);   // 35: kristaller küçülerek söner
            _loop = 0;
        }
    }
}
