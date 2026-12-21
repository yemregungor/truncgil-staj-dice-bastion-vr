using System.Collections.Generic;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Dice;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Combat
{
    /// <summary>
    /// Zarin carpma hasari. Zar ucarken/yuvarlanirken degdigi her dusmana atis basina bir kez
    /// hasar verir ve onu savurur. Temas fizikten degil mesafeden olculur (Design Session #2).
    /// (c) modunda zar kilitlenene kadar dusmanlara fiziksel olarak da carpar.
    /// 06: eldeki her zar icin ayri; atis basina hasar listesi zar basina.
    /// 09: hasar, zarin bu atista aldigi buff'la carpilir (Blank gelse de buff bosa gitmez).
    /// 10: Heavy buff'ta hasar ve savurma ayrica carpilir. Vurus hissi (zaman durmaz): dusman bir an ezilip genisler,
    /// beyaz parlar, vurus noktasinda kucuk halka; oldurmede ve Heavy'de hafif kamera sarsintisi; her vurusta ses
    /// (ayni atista her vurus biraz daha tiz: kalabaligi bicmenin sesi).
    /// 11: zarin esyalari (Weighted) hasari ve savurmayi ayrica carpar. Heavy hissi (sarsinti) yalnizca Heavy buff'inda.
    /// 13: vurus noktasindaki halka yerine kivilcim (FxSystem: hitCue / killCue); olumde poof FxSystem'de (her sebeple).
    /// 13 (4b): Kutsama'li zarin carpmasi da Kutsama carpaniyla carpilir.
    /// 14: hasar kosunun zar gucuyle de carpilir (dukkan: "Dice power +%10", RunBoosts). Meta'nin "carpma +5"i tabana eklenir
    /// (FlatBonus), carpanlar ondan sonra.
    /// 25 (Storm Giant): Gale Walker'ın rüzgâr kalkanı: havadaki (yere yakın olmayan) zar ona çarpamaz, rüzgârla savrulur
    /// (yatay hızının yarısı kalır, gövdeden dışa ve biraz yukarı itilir; atışta bir kez); yerde yuvarlanan zar çarpar.
    /// Donmuş Walker'ın kalkanı yok. Adım 3 ölçümü: kalkan yalnız ivmeyken (WindLane.Extra, 45–150 m/sn²) düz atılan zar
    /// yine 5'te 4 çarpıyordu (yanına iner, yuvarlanıp değer); kural artık burada, ivme kılavuzda ve görünüşte kalır.
    /// </summary>
    public class DieImpactSystem : MonoBehaviour
    {
        [SerializeField] private ImpactConfig config;
        [SerializeField] private EnemyManager enemies;
        [SerializeField] private DieThrower thrower;
        [Tooltip("Buff'lar (09). Bossa carpan 1.")]
        [SerializeField] private BuffManager buffs;
        [Tooltip("Kutsama (13, 4b). Bossa carpan 1.")]
        [SerializeField] private Blessings blessings;
        [Tooltip("Kosu ici guclendirmeler (14: dukkanin zar gucu). Bossa carpan 1.")]
        [SerializeField] private RunBoosts boosts;
        [Tooltip("Kamera sarsintisi (10). Bos birakilabilir.")]
        [SerializeField] private CameraShake shake;
        [Tooltip("Gorsel tepkiler (13). Bos birakilabilir.")]
        [SerializeField] private FxSystem fx;
        [Tooltip("Vurusta kivilcim (13).")]
        [SerializeField] private FxCue hitCue;
        [Tooltip("Olduren vurusta daha buyuk, altin kivilcim (13).")]
        [SerializeField] private FxCue killCue;
        [Tooltip("Ses calar (10'da gecici sesler, 31'den beri SoundBank). Bos birakilabilir.")]
        [SerializeField] private Sfx sfx;

        private static readonly Color HitRing = new Color(1f, 1f, 1f, 0.9f);
        private static readonly Color KillRing = new Color(1f, 0.85f, 0.3f, 0.95f);
        private static readonly Color WindRing = new Color(0.84f, 0.95f, 1f, 0.9f);

        private readonly List<DieBody> _dice = new List<DieBody>(4);
        private readonly Dictionary<DieBody, HashSet<Enemy>> _hit = new Dictionary<DieBody, HashSet<Enemy>>();
        private readonly Dictionary<DieBody, int> _hits = new Dictionary<DieBody, int>();
        private readonly Dictionary<DieBody, int> _kills = new Dictionary<DieBody, int>();
        private int _enemyMask;

        public ImpactConfig Config => config;
        /// <summary>Carpma hasarinin tabanina ek (14: meta "Impact +5").</summary>
        public float FlatBonus { get; set; }
        /// <summary>15 (#5): kademe kuralının çarpma hasarı çarpanı (Armored 0.7; ArenaDirector). 1: etkisiz.</summary>
        public float RuleMultiplier { get; set; } = 1f;
        /// <summary>Bu zarin son atisinda carptigi dusman sayisi.</summary>
        public int HitsOf(DieBody d) => d != null && _hits.TryGetValue(d, out int n) ? n : 0;
        /// <summary>25 (Storm Giant): rüzgâr kalkanının savuşturduğu zar sayısı (koşu boyunca; test ve denge için).</summary>
        public int WindBlocks { get; private set; }
        /// <summary>Bu zarin son atisinda carpmayla olen dusman sayisi.</summary>
        /// <summary>74 (geliştirici: "steady atışı gösterirken tüm robotlara değerse patlamadan ölüyorlar … sadece plasma blast ile
        /// vurulabilsin"): true dönen düşmana zar çarpmaz (içinden geçer, hasar / savurma yok). Yalnız eğitim yazar.</summary>
        public static System.Predicate<Enemy> Ignore { get; set; }

        public int KillsOf(DieBody d) => d != null && _kills.TryGetValue(d, out int n) ? n : 0;

        private void Awake()
        {
            _enemyMask = LayerMask.GetMask("Enemy");
        }

        private void Start()
        {
            if (thrower == null) return;
            foreach (var d in thrower.Dice) Bind(d);
        }

        private void OnEnable()
        {
            if (enemies != null) enemies.Spawned += OnEnemySpawned;
        }

        private void OnDisable()
        {
            if (enemies != null) enemies.Spawned -= OnEnemySpawned;
        }

        private void OnDestroy()
        {
            foreach (var d in _dice)
            {
                if (d == null) continue;
                d.Launched -= OnLaunched;
                d.Locked -= OnLocked;
            }
            _dice.Clear();
        }

        private void Bind(DieBody die)
        {
            if (die == null || _dice.Contains(die)) return;
            _dice.Add(die);
            _hit[die] = new HashSet<Enemy>();
            _hits[die] = 0;
            _kills[die] = 0;
            die.Launched += OnLaunched;
            die.Locked += OnLocked;
            // (c) modunda zarin katman ayari dusmaninkine baskin gelsin
            var col = die.GetComponent<Collider>();
            if (col != null) col.layerOverridePriority = 1;
        }

        // havuzdan yeniden cikan dusman yeni bir dusmandir
        private void OnEnemySpawned(Enemy e)
        {
            foreach (var set in _hit.Values) set.Remove(e);
        }

        private void OnLaunched(DieBody die)
        {
            _hit[die].Clear();
            _hits[die] = 0;
            _kills[die] = 0;
            die.Body.includeLayers = config.physicalCollision ? _enemyMask : 0;
        }

        // sonuc kesinlesti: dusmanlar artik zari itemez
        private void OnLocked(DieBody die, int face) => die.Body.includeLayers = 0;

        private void FixedUpdate()
        {
            for (int i = 0; i < _dice.Count; i++)
            {
                var die = _dice[i];
                if (die != null && die.State == DieState.Flying) Tick(die);
            }
        }

        private void Tick(DieBody die)
        {
            var rb = die.Body;
            Vector3 v = rb.linearVelocity;
            if (v.sqrMagnitude < config.minSpeed * config.minSpeed) return;

            var hitSet = _hit[die];
            Vector3 p = rb.position;
            float dieBottom = p.y - config.dieHalfHeight;
            float dieTop = p.y + config.dieHalfHeight;
            Vector3 flatVel = new Vector3(v.x, 0f, v.z);
            // (c) modunda fiziksel temas merkezleri birbirinden uzak tutar
            float margin = rb.includeLayers.value != 0 ? config.physicalContactMargin : 0f;
            var list = enemies.Active;
            var items = thrower != null ? thrower.ItemsOf(die) : null;   // 11: Weighted
            float dieBonus = thrower != null ? thrower.UpgradeOf(die).Impact : 0f;   // 28: Market'in zar başına Impact'i
            float damage = (config.damage + FlatBonus + dieBonus) * (buffs != null ? buffs.ImpactMultiplierOf(die) : 1f)
                           * (items != null ? items.ImpactMultiplier : 1f)
                           * (blessings != null ? blessings.MultiplierOf(die) : 1f)
                           * (boosts != null ? boosts.DicePower : 1f)
                           * Mathf.Max(0f, RuleMultiplier);   // 15 (#5): Armored
            float knock = config.knockbackDistance * (buffs != null ? buffs.KnockbackMultiplierOf(die) : 1f)
                          * (items != null ? items.KnockbackMultiplier : 1f);
            bool heavy = buffs != null && buffs.KnockbackMultiplierOf(die) > 1f;

            // geriye dogru: olen dusman listeden cikinca yerine sondaki (zaten bakilmis) gelir
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var e = list[i];
                if (!e.IsAlive || hitSet.Contains(e) || e.InGrace) continue;   // 25: yeni bölünmüş parça
                if (Ignore != null && Ignore(e)) continue;   // 74: eğitimin kısa atışı
                Vector3 ep = e.Position;
                // govde [taban + hover, taban + hover + boy]: zar bunun ustunden gecerse ya da (ucanlarda) altindan
                if (dieBottom > ep.y + e.Config.TopHeight) continue;
                if (dieTop < ep.y + e.Config.hoverHeight) continue;

                float dx = ep.x - p.x, dz = ep.z - p.z;
                float d2 = dx * dx + dz * dz;
                float reach = config.dieContactRadius + e.Config.radius + margin;
                if (d2 > reach * reach) continue;

                Vector3 hitPoint = new Vector3((p.x + ep.x) * 0.5f, 0f, (p.z + ep.z) * 0.5f);
                // 25 (Storm Giant): rüzgâr kalkanı: havadaki zar çarpamaz, savrulur
                if (e.Config.windShieldRadius > 0f && !e.IsFrozen && p.y > die.FlatHeight + 0.25f)
                {
                    hitSet.Add(e);
                    WindBlocks++;
                    Vector3 away = d2 > 1e-6f ? -new Vector3(dx, 0f, dz) / Mathf.Sqrt(d2)
                                 : (flatVel.sqrMagnitude > 1e-6f ? -flatVel.normalized : Vector3.back);
                    rb.linearVelocity = new Vector3(v.x * 0.5f, Mathf.Max(v.y, 0f) + 2f, v.z * 0.5f) + away * 5f;
                    if (fx != null && config.impactRingRadius > 0f) fx.Play(hitCue, hitPoint, config.impactRingRadius, WindRing);
                    continue;
                }
                hitSet.Add(e);
                _hits[die]++;
                Vector3 radial = d2 > 1e-6f ? new Vector3(dx, 0f, dz) / Mathf.Sqrt(d2) : Vector3.forward;
                Vector3 along = flatVel.sqrMagnitude > 1e-6f ? flatVel.normalized : radial;
                Vector3 dir = Vector3.Lerp(radial, along, config.knockbackAlongVelocity);
                if (dir.sqrMagnitude < 1e-4f) dir = radial;

                if (enemies.Damage(e, damage, DamageType.Impact, p))
                {
                    _kills[die]++;
                    if (fx != null && config.impactRingRadius > 0f) fx.Play(killCue, hitPoint, config.impactRingRadius * 1.8f, KillRing);
                    if (shake != null) shake.Shake(heavy ? config.shakeOnHeavy : config.shakeOnKill, config.shakeDuration);
                    if (sfx != null) sfx.PlayAt(SfxId.Kill, hitPoint, heavy ? 0.8f : 1f);   // 31: ekranda sağ / sol
                    Haptics.Play(HapticKind.Light);
                    continue;
                }
                enemies.Flash(e, config.hitFlashDuration);
                enemies.Punch(e, config.punchStrength * (heavy ? config.heavyPunchMultiplier : 1f), config.punchDuration);
                enemies.Knockback(e, dir, knock, config.knockbackDuration, config.knockbackHop);
                if (fx != null && config.impactRingRadius > 0f) fx.Play(hitCue, hitPoint, config.impactRingRadius, HitRing);
                if (heavy && shake != null) shake.Shake(config.shakeOnHeavy, config.shakeDuration);
                if (sfx != null) sfx.PlayAt(SfxId.Hit, hitPoint, Mathf.Min(1.5f, (heavy ? 0.8f : 1f) + 0.08f * (_hits[die] - 1)));
            }
        }
    }
}
