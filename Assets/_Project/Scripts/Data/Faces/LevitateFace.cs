using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Levitate (25, Design Session #25 K5: gezegen kuralına bağlı yüz, Crystal Rock Level 25'te açılır): düşük yerçekimi
    /// düşmanlara geçer. Zarın indiği yerde yarıçaptaki düşmanlar havaya kalkar (hızla yükselir, süzülür, düşer): süre
    /// boyunca yürüyemez, vuramaz (zaman kazandırır); inince hasar alırlar (kalkan önce emer). Yükseklik savrulma direnciyle
    /// azalır; direnci tam olan (boss) havalanmaz, yalnız hasar alır. Uçanlar da kalkar (19). Buff süreyi uzatır.
    /// Sayılar ilk değerler (Zorluk + Denge DS'i).
    /// 35: kendi görseli: dökümde yukarı akan akış + yükselen halkalar (cue: FX_LevitateLift); kalkan her düşmanın ayağında
    /// süre boyunca dönen kesik halka + yükselen zerreler (hoverCue: FX_LevitateHover, düşmanı izler); inişte toz halkası
    /// (landCue: FX_LandDust).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Levitate", fileName = "Face_Levitate")]
    public class LevitateFace : FaceConfig
    {
        [Header("Levitate")]
        public float radius = 2.2f;
        [Tooltip("Havada kalma süresi (sn). Buff'la çarpılır.")]
        public float duration = 2.5f;
        [Tooltip("Yükseklik (m).")]
        public float height = 1.2f;
        [Tooltip("İnişte (her düşmanın yerinde).")]
        public FxCue landCue;
        [Tooltip("35: havadayken (her düşmanın ayağında, onu izler; süre = havada kalma).")]
        public FxCue hoverCue;

        public override void Resolve(in FaceContext ctx)
        {
            var enemies = ctx.Enemies;
            float dmg = basePower * ctx.PowerMultiplier;
            float dur = duration * ctx.Buff;
            float h = height;
            var cue = landCue;
            var hover = hoverCue;
            var fx = ctx.Fx;
            var col = color;
            if (enemies != null)
                ForEachInRadius(enemies, ctx.Position, radius, true, (e, d) =>
                {
                    if (!enemies.Levitate(e, dur, h, dmg, cue, col)) { enemies.Damage(e, dmg); return; }   // boss: yalnız hasar
                    if (fx != null && hover != null) fx.Attach(hover, e.Body.position, e.Config.radius, col, dur, e.Body.transform);   // 35
                });
            ctx.Play(this.cue, ctx.Position, radius, color);
        }

        public override string Describe(int level) =>
            Text("Lifts enemies for {0} s, {1} m\nThey can't move\n{2} damage on landing", Num(duration), Num(radius), Num(PowerAt(level)));
    }
}
