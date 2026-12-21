using System;
using System.Collections;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Data.Items;
using DiceSiege.Dice;
using DiceSiege.Economy;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Combat
{
    /// <summary>Bir yüzün tetiklenmesinin sonucu.</summary>
    public struct FaceResult
    {
        /// <summary>Yüzü tetikleyen zar (06: elde birden fazla zar).</summary>
        public DieBody Die;
        public FaceConfig Face;
        public int Level;
        public Vector3 Position;
        /// <summary>Zarın bu atışta aldığı buff (yoksa null, 09).</summary>
        public BuffConfig Buff;
        public float BuffMultiplier;
        /// <summary>Zarın bu atıştaki Kutsama çarpanı (yoksa 1; 13, 4b).</summary>
        public float Blessing;
        /// <summary>Zarın bu atışta aldığı davranış buff'ı (Sticky / Echo / Heavy; yoksa null, 10).</summary>
        public BuffConfig Behaviour;
        /// <summary>Echo'nun ikinci tetiklemesi mi (10).</summary>
        public bool IsEcho;
        /// <summary>İkinci tetiklemeyi bir eşya verdiyse o eşya (11: Lucky Echo; yoksa null).</summary>
        public DieItemConfig EchoItem;
        /// <summary>75 (2.0): Overdrive / Çift tetiklemesi (zarın kendi sonucu değil; Çift aranırken sayılmaz).</summary>
        public bool IsBonus;
    }

    /// <summary>
    /// Sonuç açıklanınca üstteki yüzün etkisini zarın konumunda çalıştırır.
    /// Güç = taban × seviye × buff (ileride × koşu güçlendirmeleri, GDD 3.2). Buff, zarın bu atışta yolda
    /// aldığı buff'tır (09, Design Session #8; önceden durma noktasındaki bölge çarpanı).
    /// 10: Echo buff'ı: etki kısa bir gecikmeyle aynı yerde ikinci kez çalışır (Balatro'nun Red Seal'ı gibi).
    /// Sahada düşman kalmadıysa ikinci tetikleme atlanır.
    /// 11: zar eşyaları. Yüz tetiklenince eşyaların sonuç etkileri de çalışır (Blank Spark). Echo buff'ı yoksa
    /// Lucky Echo zar atar: tutarsa aynı ikinci tetikleme. Blank'te etkisi olan eşya yoksa ikinci tetikleme olmaz
    /// (hiçbir şey yapmayan halka yanıltır).
    /// 13: görünüş FxSystem'den (yüzün tarifi); ikinci tetikleme EffectRunner'da (koşu yeniden başlayınca / bitince iptal).
    /// 4b: Kutsama çarpanı buff'la çarpılır (güç ve imza değeri). İkinci tetikleme süreli yüzde yüzün kendi kuralı
    /// (Taret: atış ×2, Vortex: süre ×2; ikisi de aynı zarın çalışan etkisini bulur).
    /// 14: güç ayrıca koşunun zar gücüyle çarpılır (dükkan: "Dice power +%10", RunBoosts); imza değeri (buff) değişmez.
    /// </summary>
    public class FaceResolver : MonoBehaviour
    {
        [SerializeField] private DieThrower thrower;
        [SerializeField] private EnemyManager enemies;
        [Tooltip("Buff'lar (09). Boşsa çarpan 1.")]
        [SerializeField] private BuffManager buffs;
        [Tooltip("Shield yüzü için (07).")]
        [SerializeField] private Castle castle;
        [Tooltip("Kutsama (13, 4b). Boşsa çarpan 1.")]
        [SerializeField] private Blessings blessings;
        [Tooltip("Koşunun altını (14: Altın Yüz). Boş bırakılabilir.")]
        [SerializeField] private RunWallet wallet;
        [Tooltip("Koşu içi güçlendirmeler (14: dükkanın zar gücü). Boşsa çarpan 1.")]
        [SerializeField] private RunBoosts boosts;
        [Tooltip("Görsel tepkiler (13). Boş bırakılabilir.")]
        [SerializeField] private FxSystem fx;
        [Tooltip("Süreli / gecikmeli etkiler (13): ikinci tetikleme, 4b'de süreli yüzler.")]
        [SerializeField] private EffectRunner effects;
        [Tooltip("İkinci tetiklemede kısa halka (13). Boş: sadece halka.")]
        [SerializeField] private FxCue echoCue;
        [Tooltip("75 (2.0): gökten gelen yüzlerin görünüşü; hasar iniş anında (SkyStrikes.FallTime). Boş: anında.")]
        [SerializeField] private SkyStrikes sky;

        private readonly System.Collections.Generic.List<DieBody> _dice = new System.Collections.Generic.List<DieBody>(4);

        public event Action<FaceResult> FaceTriggered;

        /// <summary>
        /// 75 (2.0): bir yüzü zarın kendi sonucundan bağımsız, verilen yerde tetikler (Çift'in ikinci tetiklemesi, Overdrive'ın yörünge
        /// saldırısı). Güç: yüzün seviyesi × koşunun zar gücü × zarın Market Power'ı × extra (buff ve Kutsama yok). Eşyaların sonuç
        /// etkileri çalışmaz. FaceTriggered IsBonus ile gelir.
        /// </summary>
        public void TriggerBonus(DieBody die, FaceConfig face, int level, Vector3 position, float extra = 1f)
        {
            if (face == null) return;
            position.y = 0f;
            float runPower = boosts != null ? boosts.DicePower : 1f;
            if (thrower != null && die != null) runPower *= thrower.UpgradeOf(die).Power;
            var ctx = new FaceContext
            {
                Position = position,
                Level = level,
                PowerMultiplier = face.LevelMultiplier(level) * runPower * Mathf.Max(0f, extra),
                BuffMultiplier = 1f,
                Enemies = enemies,
                Castle = castle,
                Die = die,
                Fx = fx,
                Effects = effects,
                Thrower = thrower,
                Blessings = blessings,
                Wallet = wallet
            };
            face.Resolve(ctx);
            FaceTriggered?.Invoke(new FaceResult
            {
                Die = die, Face = face, Level = level, Position = position, BuffMultiplier = 1f, Blessing = 1f, IsBonus = true
            });
        }

        private void Start()
        {
            FaceTriggered += FlashDie;   // 75 (2.0, parlak zarlar)
            if (thrower == null) return;
            foreach (var d in thrower.Dice)
            {
                if (d == null || _dice.Contains(d)) continue;
                _dice.Add(d);
                d.Resolved += OnResolved;
            }
        }



        /// <summary>75 (2.0, "gösterişli zarlar" K3 A): yüz tetiklenince zarın halesi o yüzün renginde kısa bir an parlar ve büyür.</summary>
        private static void FlashDie(FaceResult r)
        {
            if (r.Die == null || r.Face == null || r.Face is BlankFace) return;
            var decor = r.Die.GetComponent<DieDecor>();
            if (decor != null) decor.Flash(r.Face.color);
        }

        private void OnDestroy()
        {
            FaceTriggered -= FlashDie;
            foreach (var d in _dice) if (d != null) d.Resolved -= OnResolved;
            _dice.Clear();
        }

        private void OnResolved(DieBody die, ThrowReport report)
        {
            var faces = thrower != null ? thrower.FacesOf(die) : null;
            if (faces == null) return;
            var slot = faces.Slot(report.TopFace);
            if (slot.face == null) return;

            Vector3 p = report.Position;
            p.y = 0f;
            var buff = buffs != null ? buffs.BuffOf(die) : null;
            var behaviour = buffs != null ? buffs.BehaviourOf(die) : null;
            float blessing = blessings != null ? blessings.MultiplierOf(die) : 1f;
            float buffMult = buff != null ? buff.multiplier : 1f;
            float bm = buffMult * blessing;
            float runPower = boosts != null ? boosts.DicePower : 1f;   // 14: dükkan
            runPower *= thrower != null ? thrower.UpgradeOf(die).Power : 1f;   // 28: Market'in zar başına Power'ı

            var ctx = new FaceContext
            {
                Position = p,
                Level = slot.level,
                PowerMultiplier = slot.face.LevelMultiplier(slot.level) * bm * runPower,
                BuffMultiplier = bm,
                Enemies = enemies,
                Castle = castle,
                Die = die,
                Fx = fx,
                Effects = effects,
                Thrower = thrower,
                Blessings = blessings,
                Wallet = wallet
            };
            var result = new FaceResult
            {
                Die = die,
                Face = slot.face,
                Level = slot.level,
                Position = p,
                Buff = buff,
                BuffMultiplier = buffMult,
                Blessing = blessing,
                Behaviour = behaviour
            };
            var items = thrower.ItemsOf(die);
            // 75 (2.0): gökten gelen yüz: iz düşer, hasar iniş anında
            float lead = sky != null && effects != null ? sky.LeadFor(slot.face) : 0f;
            if (sky != null) sky.Strike(slot.face, p, 0f);   // yerden / Çekirdeğe gelenler de (gecikmesiz)
            if (lead > 0f)
            {
                var face0 = slot.face;
                effects.Schedule(lead, () =>
                {
                    Trigger(face0, ctx, items);
                    FaceTriggered?.Invoke(result);
                });
            }
            else
            {
                Trigger(slot.face, ctx, items);
                FaceTriggered?.Invoke(result);
            }

            bool hasEffect = !(slot.face is BlankFace) || (items != null && items.ActsOn(slot.face));
            if (!hasEffect) return;
            if (behaviour != null && behaviour.kind == BuffKind.Echo)
                ScheduleEcho(slot.face, ctx, items, result, behaviour.echoDelay + lead, behaviour.color);
            else if (items != null && items.TryRollEcho(out var src))
            {
                result.EchoItem = src;
                ScheduleEcho(slot.face, ctx, items, result, src.EchoDelay + lead, src.color);
            }
        }

        /// <summary>Yüzün etkisi, sonra eşyaların sonuç etkileri (11).</summary>
        private static void Trigger(FaceConfig face, in FaceContext ctx, DieItems items)
        {
            face.Resolve(ctx);
            if (items != null) items.OnFaceResolved(ctx, face);
        }

        private void ScheduleEcho(FaceConfig face, FaceContext ctx, DieItems items, FaceResult result, float delay, Color color)
        {
            if (effects != null) effects.Schedule(delay, () => Echo(face, ctx, items, result, color));
            else StartCoroutine(EchoLater(face, ctx, items, result, delay, color));   // yedek (sahnede EffectRunner yoksa)
        }

        private IEnumerator EchoLater(FaceConfig face, FaceContext ctx, DieItems items, FaceResult result, float delay, Color color)
        {
            yield return new WaitForSeconds(Mathf.Max(0f, delay));
            Echo(face, ctx, items, result, color);
        }

        private void Echo(FaceConfig face, FaceContext ctx, DieItems items, FaceResult result, Color color)
        {
            if (enemies != null && enemies.ActiveCount == 0 && face.NeedsEnemies) return;
            ctx.Play(echoCue, ctx.Position, 0.7f, color);
            Trigger(face, ctx, items);
            result.IsEcho = true;
            FaceTriggered?.Invoke(result);
        }
    }
}
