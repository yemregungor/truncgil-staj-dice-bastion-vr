using DiceSiege.Combat;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Gale (25, Design Session #25 K5: gezegen kuralına bağlı yüz, Storm Giant Level 33'te açılır): zarın indiği yerden
    /// kapıya doğru kısa bir rüzgâr koridoru açar (WindLane, süreli). İçindeki düşmanlar ilerleyemez, rüzgâr yönünde yavaşça
    /// geri itilir (savrulma direnciyle azalır; tam dirençli boss etkilenmez; barikattaki düşman da itilir) → kümelenirler
    /// (alan yüzleriyle sinerji). Koridordan geçen zarlar kapıya doğru itilir (gezegen kuralıyla aynı). İndiği anda
    /// yarıçaptakilere küçük hasar. Buff süreyi uzatır. Dalga temizlenince söner. Glacier yavaşlatır, Levitate yerinde tutar,
    /// Gale geri götürür. Sayılar ilk değerler (Zorluk + Denge DS'i).
    /// 35: kendi görseli: dökümde esinti (cue: FX_GaleGust), koridor boyunca akan rüzgâr çizgileri ve toz (loopCue: FX_GaleLane;
    /// yarıçap = genişlik / 2, prefab 1 : 2 en / boy için), koridorun kenarı koyu alt çizgili (her zeminde seçilsin).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Gale", fileName = "Face_Gale")]
    public class GaleFace : FaceConfig
    {
        [Header("Gale")]
        [Tooltip("Koridorun genişliği (m).")]
        public float width = 3f;
        [Tooltip("Koridorun uzunluğu (m), indiği yerden kapıya doğru.")]
        public float length = 6f;
        [Tooltip("Süre (sn). Buff'la çarpılır.")]
        public float duration = 5f;
        [Tooltip("Düşmanların geri itilme hızı (m/sn).")]
        public float enemyPush = 1.2f;
        [Tooltip("Koridordaki havadaki zara ivme (m/sn², kapıya doğru).")]
        public float diceAccel = 10f;
        [Tooltip("İndiği anki hasarın yarıçapı (m).")]
        public float radius = 1.5f;
        public bool hitsFlying = true;
        [Tooltip("Koridorun görünüşü (M_FxLine).")]
        public Material laneMaterial;
        [Tooltip("35: koridor boyunca (rüzgâr çizgileri, toz).")]
        public FxCue loopCue;

        public override void Resolve(in FaceContext ctx)
        {
            var enemies = ctx.Enemies;
            float dmg = basePower * ctx.PowerMultiplier;
            if (enemies != null && dmg > 0f)
                ForEachInRadius(enemies, ctx.Position, radius, hitsFlying, (e, d) => enemies.Damage(e, dmg));
            ctx.Play(cue, ctx.Position, radius, color);
            var fx = new GaleEffect { Duration = duration * ctx.Buff, EndOnWaveClear = true, Face = this, Position = ctx.Position, Fx = ctx.Fx };
            if (ctx.Effects != null) ctx.Effects.Run(fx);
        }

        public override string Describe(int level) =>
            Text("Gale lane for {0} s, {1} x {2} m\nEnemies in it are blown back\n{3} damage",
                 Num(duration), Num(width), Num(length), Num(PowerAt(level)));
    }

    /// <summary>Gale'in rüzgâr koridoru (25). Her tetiklemede yeni nesne; koridor kendi süresi sonunda söner.</summary>
    public sealed class GaleEffect : TimedEffect
    {
        public GaleFace Face;
        public Vector3 Position;
        public FxSystem Fx;

        private WindLane _lane;
        private int _loop;

        /// <summary>Açılan koridor (test); söndüyse null.</summary>
        public WindLane Lane => _lane;

        protected internal override void OnBegin()
        {
            var go = new GameObject("Gale");
            // indiği yerin biraz önünden başlar, kapıya (+z) doğru uzanır
            go.transform.position = new Vector3(Position.x, 0f, Position.z + Face.length * 0.5f - 0.75f);
            _lane = go.AddComponent<WindLane>();
            _lane.Configure(new Vector2(Face.width, Face.length), Face.diceAccel, Face.laneMaterial, Duration, Face.enemyPush, 0f);
            // yüzün renginde kenar ve oklar (düzenlerdeki koridorlardan ayrılsın: bu koridor düşmanı da iter)
            var c = Face.color;
            _lane.SetLook(new Color(Mathf.Lerp(c.r, 1f, 0.55f), Mathf.Lerp(c.g, 1f, 0.55f), Mathf.Lerp(c.b, 1f, 0.55f), 0.42f),
                          new Color(c.r, c.g, c.b, 0.6f), new Color(Mathf.Lerp(c.r, 1f, 0.3f), Mathf.Lerp(c.g, 1f, 0.3f), Mathf.Lerp(c.b, 1f, 0.3f), 0.75f));
            // 35: kenar koyu alt çizgili ve kalın (Home Moon'un gri zemininde koridor seçilmiyordu)
            _lane.SetOutline(new Color(0.05f, 0.04f, 0.03f, 0.5f), 1.8f);
            if (Fx != null && Face.loopCue != null) _loop = Fx.Attach(Face.loopCue, go.transform.position, Face.width * 0.5f, c, Duration);
        }

        protected internal override void OnEnd(bool cancelled)
        {
            // süre dolunca koridor kendi söner (WindLane.lifetime); dalga temizlendi / koşu değişti: hemen kalkar
            if (cancelled && _lane != null) Object.Destroy(_lane.gameObject);
            _lane = null;
            if (Fx != null) Fx.Stop(_loop);   // 35
            _loop = 0;
        }
    }
}
