using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Dice;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// İkiz (13, 4b; GDD 4: 2 mini zar, her biri rastgele yüz %70; Design Session #11 karar 7: "Görsel bölünme"):
    /// zar ikiye bölünür, iki mini zar kısa bir yay çizip iki yana iner (görsel, fizik değil; üstlerinde seçilen yüzün
    /// ikonu). Her biri zarın kendi yüzlerinden adil seçilmiş birini (her slot eşit şans; Blank ve CanTwin olmayanlar
    /// hariç) o noktada tetikler. Güç = seçilen slotun seviyesi × buff × Kutsama × %70 (İkiz'in seviyesiyle büyür).
    /// Uygun yüz yoksa fallback'ten (draft havuzundan) Sv1. Echo: iki mini zar daha. Peglin'in Matryorbshka'sı,
    /// Ball x Pit'in Egg Sac'i gibi: inşa anlamlı kalır (Fireball dolu zarda İkiz = iki Fireball).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Twin", fileName = "Face_Twin")]
    public class TwinFace : FaceConfig
    {
        [Header("Twin")]
        [Tooltip("Mini zar sayısı (GDD: 2).")]
        [Min(1)] public int count = 2;
        [Tooltip("Mini zarların zardan uzaklığı (m).")]
        public float spread = 1.3f;
        [Tooltip("Sıçrama süresi (sn).")]
        public float hopTime = 0.4f;
        [Tooltip("Sıçrama yüksekliği (m).")]
        public float hopHeight = 1.2f;
        [Tooltip("Zarda uygun yüz yoksa buradan (Sv1).")]
        public FaceConfig[] fallback;

        [Header("Görünüş")]
        [Tooltip("Mini zar (sahne nesnesi, FxSystem havuzunda); materyali seçilen yüzünki olur.")]
        public GameObject miniDiePrefab;

        public override bool CanTwin => false;

        // tek iş parçacığı: paylaşılan geçici liste güvenli (asset'e durum yazılmaz)
        private static readonly List<FaceSlot> Candidates = new List<FaceSlot>(6);

        public override void Resolve(in FaceContext ctx)
        {
            float scale = basePower * ctx.PowerMultiplier;   // %70 × İkiz'in seviyesi × buff × Kutsama
            var faces = ctx.Thrower != null && ctx.Die != null ? ctx.Thrower.FacesOf(ctx.Die) : null;
            CollectCandidates(faces);

            var e = new TwinEffect
            {
                Duration = hopTime,
                EndOnWaveClear = true,
                Face = this,
                Context = ctx,
                Minis = new TwinEffect.Mini[count]
            };
            float half = ctx.Enemies != null ? ctx.Enemies.LaneHalfWidth : 4.5f;
            for (int k = 0; k < count; k++)
            {
                var pick = Pick();
                // iki yana (x); 2'den fazlaysa çember üstüne eşit aralıkla
                Vector3 off = count == 2
                    ? Vector3.right * (k == 0 ? -spread : spread)
                    : Quaternion.Euler(0f, 360f * k / count, 0f) * Vector3.right * spread;
                Vector3 to = ctx.Position + off;
                to.x = Mathf.Clamp(to.x, -half, half);
                to.y = 0f;
                e.Minis[k] = new TwinEffect.Mini
                {
                    Face = pick.face,
                    Level = pick.level,
                    PowerMultiplier = pick.face != null ? pick.face.LevelMultiplier(pick.level) * scale : 0f,
                    From = ctx.Position,
                    To = to,
                    Spin = Random.onUnitSphere * Random.Range(360f, 720f)
                };
            }
            Candidates.Clear();
            ctx.Play(cue, ctx.Position, 0.6f, color);
            if (ctx.Effects != null) ctx.Effects.Run(e);
            else e.Land();
        }

        private void CollectCandidates(DieFaces faces)
        {
            Candidates.Clear();
            if (faces != null)
                for (int i = 0; i < DieFaces.SlotCount; i++)
                {
                    var s = faces.Slot(i);
                    if (IsEligible(s.face)) Candidates.Add(s);
                }
            if (Candidates.Count > 0 || fallback == null) return;
            foreach (var f in fallback)
                if (IsEligible(f)) Candidates.Add(new FaceSlot { face = f, level = f.MarketLevel });   // 64: Market seviyesi
        }

        /// <summary>İkiz'in tetikleyebileceği yüz mü (Blank ve CanTwin olmayanlar hariç).</summary>
        public static bool IsEligible(FaceConfig f) => f != null && !(f is BlankFace) && f.CanTwin;

        private static FaceSlot Pick() =>
            Candidates.Count > 0 ? Candidates[Random.Range(0, Candidates.Count)] : default;

        public override string Describe(int level) =>
            Text("Splits into {0} mini dice\nEach: random face of this dice, {1}% power", count, Num(PowerAt(level) * 100f));
    }

    /// <summary>Uçan mini zarlar (13, 4b). Her tetiklemede yeni nesne.</summary>
    public sealed class TwinEffect : TimedEffect
    {
        public struct Mini
        {
            public FaceConfig Face;
            public int Level;
            public float PowerMultiplier;
            public Vector3 From, To, Spin;
            public GameObject Body;
        }

        private const float StartHeight = 0.3f;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int GlowId = Shader.PropertyToID("_GlowColor");
        private static MaterialPropertyBlock _block;
        private float _halfHeight;

        public TwinFace Face;
        public FaceContext Context;
        public Mini[] Minis;

        /// <summary>İndi mi (test).</summary>
        public bool Landed { get; private set; }

        protected internal override void OnBegin()
        {
            var fx = Context.Fx;
            if (fx == null || Face.miniDiePrefab == null) return;
            _halfHeight = HalfHeight(Face.miniDiePrefab);
            for (int k = 0; k < Minis.Length; k++)
            {
                if (Minis[k].Face == null) continue;
                var go = fx.TakeProp(Face.miniDiePrefab, Minis[k].From + Vector3.up * StartHeight, Random.rotation);
                if (go == null) continue;
                var r = go.GetComponentInChildren<MeshRenderer>();
                if (r != null && Minis[k].Face.faceMaterial != null) Dress(r, Minis[k].Face);
                Minis[k].Body = go;
            }
        }

        protected internal override void OnUpdate(float dt)
        {
            float u = Duration > 0f ? Mathf.Clamp01(Elapsed / Duration) : 1f;
            for (int k = 0; k < Minis.Length; k++)
            {
                var b = Minis[k].Body;
                if (b == null) continue;
                Vector3 p = Vector3.Lerp(Minis[k].From, Minis[k].To, u);
                float h = Mathf.Lerp(StartHeight, _halfHeight, u);
                p.y = h + Face.hopHeight * 4f * u * (1f - u);
                b.transform.position = p;
                b.transform.Rotate(Minis[k].Spin * dt, Space.World);
            }
        }

        protected internal override void OnEnd(bool cancelled)
        {
            var fx = Context.Fx;
            for (int k = 0; k < Minis.Length; k++)
            {
                if (fx != null && Minis[k].Body != null) fx.ReturnProp(Minis[k].Body);
                Minis[k].Body = null;
            }
            if (!cancelled) Land();
        }

        /// <summary>
        /// 34: mini zar = küçültülmüş gerçek zar (6 panel + kehribar gövde; 20'nin modeli): seçilen yüz altı panelde, gövde
        /// prefab'ınki; paneller zarın taban ışımasıyla (DieFaces.baseGlow 0.35), çerçeve yüz renginde. Eski küp prefab'ında
        /// (tek materyal) yalnız materyal değişir.
        /// </summary>
        private static void Dress(MeshRenderer r, FaceConfig face)
        {
            var src = r.sharedMaterials;
            int panels = src.Length >= 7 ? 6 : 1;
            if (panels == 6)
            {
                var mats = new Material[src.Length];
                for (int i = 0; i < src.Length; i++) mats[i] = i < 6 ? face.faceMaterial : src[i];
                r.sharedMaterials = mats;
            }
            else r.sharedMaterial = face.faceMaterial;
            if (_block == null) _block = new MaterialPropertyBlock();
            _block.Clear();
            _block.SetColor(EmissionId, Color.white * 0.35f);
            _block.SetColor(GlowId, face.color * 0.6f);
            for (int i = 0; i < panels; i++) r.SetPropertyBlock(_block, i);
        }

        /// <summary>Prefab'ın yere oturduğu yükseklik (mesh'in yarı boyu × ölçek).</summary>
        private static float HalfHeight(GameObject prefab)
        {
            var mf = prefab.GetComponentInChildren<MeshFilter>();
            float ext = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.extents.y : 0.5f;
            return ext * prefab.transform.localScale.y;
        }

        /// <summary>Mini zarlar indi: her biri kendi yüzünü o noktada tetikler.</summary>
        internal void Land()
        {
            if (Landed) return;
            Landed = true;
            for (int k = 0; k < Minis.Length; k++)
            {
                var m = Minis[k];
                if (m.Face == null) continue;
                var c = Context;
                c.Position = m.To;
                c.Level = m.Level;
                c.PowerMultiplier = m.PowerMultiplier;
                m.Face.Resolve(c);
            }
        }
    }
}
