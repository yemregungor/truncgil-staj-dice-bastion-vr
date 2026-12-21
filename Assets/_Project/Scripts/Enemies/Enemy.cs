using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Enemies
{
    public enum EnemyState { Pooled, Walking, Sieging, Knocked }

    /// <summary>
    /// Tek bir düşmanın çalışma anı durumu. Kendi Update'i yok: EnemyManager sürer.
    /// Pivot ayak hizasında (y=0), uçanlarda da. Görsel alt nesnede, Blender modeli oraya gelecek.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Enemy : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        /// <summary>16: palet shader'ında _BaseColor çarpan (beyaz = değişiklik yok); vuruş parlaması eklenen emission'la.</summary>
        private static readonly Color FlashEmission = new Color(0.85f, 0.85f, 0.85f);
        private static readonly Color FrozenTint = new Color(0.55f, 0.9f, 1f);
        private static MaterialPropertyBlock _flashBlock, _frozenBlock;

        public EnemyConfig Config { get; private set; }
        public Rigidbody Body { get; private set; }
        public EnemyState State { get; internal set; } = EnemyState.Pooled;
        public float Hp { get; internal set; }
        /// <summary>27: doğuştaki can (gezegenin can ayarı ve kuralların çarpanıyla; can çubuğu buna göre).</summary>
        public float MaxHp { get; internal set; }
        public bool IsAlive => State != EnemyState.Pooled && Hp > 0f;
        public bool IsFrozen => FrozenTimer > 0f;
        public Vector3 Position => Body.position;

        internal Vector3 Target;
        internal float SiegeTimer;
        /// <summary>27: komşulardan uzaklaşma (yana, m/sn); EnemyManager her fizik adımında hesaplar.</summary>
        internal float SepX;
        /// <summary>19: menzilli kuşatmada bu aralıktaki sıradaki atış (0: sol namlu, 1: sağ ...).</summary>
        internal int ShotIndex;
        /// <summary>EnemyManager aktif listesindeki yeri. Havuzdaysa -1.</summary>
        internal int Index = -1;
        /// <summary>36: kale hattındaki kuşatma yuvası (EnemyManager); yoksa -1. SlotX: yuvadaki hedefin x'i (itme bundan en çok slotDrift kaydırır).</summary>
        internal int Slot = -1;
        internal float SlotX;

        // yol (zigzag için): başlangıç, yön, uzunluk, alınan yol, faz
        internal Vector3 PathOrigin, PathDir;
        internal float PathLength, PathS, PathPhase;

        // savrulma
        internal Vector3 KnockFrom, KnockTo;
        internal float KnockTime, KnockDuration, KnockHop;
        /// <summary>25 (Levitate): savrulma yerine havada asılı kalma (yükselir, süzülür, düşer); inince LandDamage.</summary>
        internal bool KnockFloat;
        internal float LandDamage;
        internal FxCue LandCue;
        internal Color LandColor;
        /// <summary>25: Levitate ile havada mı.</summary>
        public bool IsLevitating => State == EnemyState.Knocked && KnockFloat;

        // durumlar
        internal float FrozenTimer;
        internal float FlashTimer;
        /// <summary>25: yeni doğan parça (Shard) bu süre zarın çarpmasından etkilenmez (onu öldüren zar hemen ezmesin).</summary>
        internal float GraceTimer;
        /// <summary>25: yürüme hızı çarpanı (Glacier gibi yavaşlatan alanlar; 1 = normal). Yürüme animasyonu da buna uyar.</summary>
        public float MoveFactor { get; internal set; } = 1f;
        /// <summary>25: zarın çarpmasına kapalı mı (yeni bölünmüş parça).</summary>
        public bool InGrace => GraceTimer > 0f;
        /// <summary>25 (Crystal Rock): kristal kalkan: hasarı önce o emer (EnemyManager.Damage). ShieldMax görünüş için.</summary>
        public float Shield { get; internal set; }
        public float ShieldMax { get; internal set; }
        /// <summary>
        /// 26 (Prism Titan): kalkan yalnız zarın çarpmasıyla (DamageType.Impact) aşınır; yüz etkileri, taret ve diğer hasarlar
        /// kalkanlıyken hiç işlemez (Dreadbloon). Kalkan kırılınca kapanır.
        /// </summary>
        public bool ShieldImpactOnly { get; internal set; }
        /// <summary>25: kalkan aurasının (Prism Warden) sıradaki atımına kalan süre.</summary>
        internal float AuraTimer;
        /// <summary>26 (boss): hasar canı bu değerin altına indiremez (sıradaki eşik; tek vuruş eşiği geçemez). 0: yok.</summary>
        internal float HpFloor;
        /// <summary>26 (boss): eşik hareketi sürerken hasar almaz.</summary>
        public bool Invulnerable { get; internal set; }
        /// <summary>26 (boss): eşikte duruyor: yürümez, vurmaz (donma gibi, tonsuz). Savrulma yine tamamlanır.</summary>
        public float HoldTimer { get; internal set; }
        /// <summary>72 (eğitim): yerinde donmuş poz; animasyon durur (EnemyVat / EnemyAnimator). Doğuşta sıfırlanır.</summary>
        public bool PoseHold { get; set; }
        /// <summary>26 (boss): barikata indirdiği darbe sayısı (üç darbe kuralı).</summary>
        public int BossStrikes { get; internal set; }
        /// <summary>26: kuşatma / darbe sayacı (boss'ta darbeye kalan süre; BossSystem işareti için).</summary>
        public float SiegeProgress => SiegeTimer;
        /// <summary>26: kendi yürüme hızı çarpanı (Scrap Golem parça döktükçe hızlanır). 1 = normal.</summary>
        public float SpeedScale { get; internal set; } = 1f;
        /// <summary>26: görselin kendi boy çarpanı (parça döktükçe küçülür). 1 = prefab'daki boy.</summary>
        public float VisualFactor { get; private set; } = 1f;
        private Vector3 _baseVisualScale = Vector3.one;
        private Renderer[] _renderers;
        private EnemyVat _vat;   // 16: VAT'lı görselin rengi EnemyVat'ın blok'undan geçer
        /// <summary>43: VAT görseli (EnemyManager kuşatmanın ilk darbesini saldırı klibine göre zamanlar). Yoksa null.</summary>
        internal EnemyVat Vat => _vat;

        // 10: vurulunca ezilme (görsel alt nesne kısa bir an genişleyip basıklaşır)
        internal Transform Visual;
        internal Vector3 VisualScale = Vector3.one;
        internal float PunchTimer, PunchDuration, PunchAmount;

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _vat = GetComponent<EnemyVat>();
            Visual = transform.Find("Visual");
            if (Visual != null) VisualScale = _baseVisualScale = Visual.localScale;
        }

        /// <summary>26: görselin boyunu k ile çarpar (birikir; havuzdan çıkınca sıfırlanır).</summary>
        internal void ScaleVisual(float k)
        {
            VisualFactor *= k;
            VisualScale = _baseVisualScale * VisualFactor;
            if (Visual != null && PunchTimer <= 0f) Visual.localScale = VisualScale;
        }

        /// <summary>Ezilme bitti ya da iptal: görsel eski boyuna döner.</summary>
        internal void ResetPunch()
        {
            PunchTimer = 0f;
            if (Visual != null) Visual.localScale = VisualScale;
        }

        /// <summary>Havuzdan çıkarır. Nesne pasifken çağrılır.</summary>
        internal void Activate(EnemyConfig config, Vector3 position, Vector3 target)
        {
            Config = config;
            Hp = MaxHp = config.maxHp;
            Target = target;
            Slot = -1;   // 36: yuvayı EnemyManager doğuştan sonra yazar
            SlotX = target.x;
            SiegeTimer = 0f;
            ShotIndex = 0;
            FrozenTimer = 0f;
            FlashTimer = 0f;
            GraceTimer = 0f;
            MoveFactor = 1f;
            Shield = ShieldMax = config.spawnShield;
            ShieldImpactOnly = false;
            KnockFloat = false;
            LandDamage = 0f;
            AuraTimer = config.shieldAuraInterval * 0.5f;
            HpFloor = 0f;
            Invulnerable = false;
            HoldTimer = 0f;
            PoseHold = false;   // 72
            BossStrikes = 0;
            SpeedScale = 1f;
            VisualFactor = 1f;
            VisualScale = _baseVisualScale;
            ResetPunch();
            State = EnemyState.Walking;
            RefreshTint();

            ResetPath(position, Random.value);
            Quaternion rot = PathDir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(PathDir) : Quaternion.identity;
            transform.SetPositionAndRotation(position, rot);
            gameObject.SetActive(true);
        }

        /// <summary>Yolu verilen noktadan hedefe yeniden kurar (doğuş, savrulma sonrası).</summary>
        internal void ResetPath(Vector3 from, float phase)
        {
            from.y = 0f;
            Vector3 d = Target - from;
            d.y = 0f;
            PathOrigin = from;
            PathLength = d.magnitude;
            PathDir = PathLength > 1e-4f ? d / PathLength : Vector3.back;
            PathS = 0f;
            PathPhase = phase;
        }

        /// <summary>Renk: vuruş parlaması &gt; donmuş &gt; normal.</summary>
        internal void RefreshTint()
        {
            if (_renderers == null) return;
            MaterialPropertyBlock block = null;
            Color tint = Color.white, emission = Color.black;
            if (FlashTimer > 0f) { block = Block(ref _flashBlock, Color.white, FlashEmission); emission = FlashEmission; }
            else if (FrozenTimer > 0f) { block = Block(ref _frozenBlock, FrozenTint); tint = FrozenTint; }
            foreach (var r in _renderers)
            {
                if (_vat != null && r == _vat.Renderer) _vat.SetTint(tint, emission);
                else r.SetPropertyBlock(block);
            }
        }

        private static MaterialPropertyBlock Block(ref MaterialPropertyBlock b, Color c, Color emission = default)
        {
            if (b != null) return b;
            b = new MaterialPropertyBlock();
            b.SetColor(BaseColorId, c);
            b.SetColor(EmissionColorId, emission);
            return b;
        }
    }
}
