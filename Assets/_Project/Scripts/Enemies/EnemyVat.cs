using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Enemies
{
    /// <summary>
    /// 16 (Adım 4): düşmanın pişirilmiş vertex animasyonunu (VAT) sürer. Durum → klip: Walking → yürüme,
    /// Sieging → saldırı, Knocked → isabet; vuruş parlamasının başında isabet bir kez oynar. Donunca animasyon durur.
    /// Ölüm klibini EnemyCorpses oynatır (düşman o an havuza döner).
    /// Renk tonu ve vuruş parlaması Enemy.RefreshTint'ten SetTint ile gelir; hepsi tek MaterialPropertyBlock'ta,
    /// örnek başına özellikler olarak (GPU instancing bozulmaz).
    /// </summary>
    [RequireComponent(typeof(Enemy))]
    public class EnemyVat : MonoBehaviour
    {
        public static readonly int VatClipId = Shader.PropertyToID("_VatClip");
        public static readonly int VatStateId = Shader.PropertyToID("_VatState");
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private VatAnimation vat;
        [SerializeField] private MeshRenderer target;
        [SerializeField] private string walkClip = "Walk";
        [SerializeField] private string attackClip = "Attack";
        [SerializeField] private string hitClip = "Hit";
        [SerializeField] private string deathClip = "Death";
        [Tooltip("Yürüme animasyonunun hız çarpanı (tipin yürüme hızına göre ayarlanır).")]
        [SerializeField] private float walkSpeed = 1f;
        [Tooltip("Tipin sabit renk çarpanı (ör. elit daha koyu); donma tonu bunun üstüne çarpılır.")]
        [SerializeField] private Color baseTint = Color.white;
        [Tooltip("34: saldırı klibinde darbenin anı (0–1; klibin en hızlı karesinden ölçüldü). Yakın dövüşçü kuşatırken klip " +
                 "kuşatma aralığına uyar: hasar başına bir döngü, darbe anı hasar anında. Menzilli ve boss'ta kapalı.")]
        [SerializeField, Range(0f, 1f)] private float attackImpact = 0.37f;

        private Enemy _enemy;
        private MaterialPropertyBlock _block;
        private int _walk = -1, _attack = -1, _hit = -1;
        private int _clip = -1;
        private float _time0, _frame0, _speed = 1f;
        private bool _oneShot, _wasFlashing;
        private Color _tint = Color.white, _emission = Color.black;

        public VatAnimation Vat => vat;
        public MeshRenderer Renderer => target;
        public string DeathClip => deathClip;
        /// <summary>43: saldırı klibinde darbenin anı (0–1).</summary>
        public float AttackImpact => attackImpact;
        /// <summary>43: saldırı klibi yakın dövüş hasar ritmine senkron mu (ilk darbenin zamanlaması buna göre).</summary>
        public bool SyncsAttack => SyncAttack;
        /// <summary>Test için: çalan klibin adı.</summary>
        public string CurrentClip => vat != null && _clip >= 0 ? vat.clips[_clip].name : "";

        private void Awake()
        {
            _enemy = GetComponent<Enemy>();
            _block = new MaterialPropertyBlock();
            _tint = baseTint;
            if (vat != null)
            {
                _walk = vat.IndexOf(walkClip);
                _attack = vat.IndexOf(attackClip);
                _hit = vat.IndexOf(hitClip);
            }
        }

        private void OnEnable()
        {
            _clip = -1;
            _oneShot = false;
            _wasFlashing = false;
            _speed = 1f;
        }

        public void SetTint(Color tint, Color emission)
        {
            _tint = tint * baseTint;
            _emission = emission;
            Apply();
        }

        private void Update()
        {
            if (vat == null || target == null || _enemy == null) return;
            float now = Time.timeSinceLevelLoad;
            var state = _enemy.State;

            bool flashing = _enemy.FlashTimer > 0f;
            if (flashing && !_wasFlashing && state != EnemyState.Knocked && _hit >= 0) Play(_hit, 0f, true, now);
            _wasFlashing = flashing;

            int want = state == EnemyState.Sieging ? _attack : state == EnemyState.Knocked ? _hit : _walk;
            if (want < 0) want = _walk;
            if (_oneShot)
            {
                if (now - _time0 < vat.clips[_clip].Length / Mathf.Max(0.01f, _speed)) want = _clip;
                else _oneShot = false;
            }
            if (want != _clip && want >= 0)
            {
                float frame0 = want == _walk ? Random.Range(0f, vat.clips[want].frames) : want == _attack ? AttackPhase() : 0f;
                Play(want, frame0, false, now);
            }

            float speed = _enemy.IsFrozen || EnemyManager.AnimPaused || _enemy.PoseHold ? 0f : ClipSpeed(_clip);   // 72: eğitimde donmuş poz   // 25: Glacier; 27: hız; 34: saldırı senkronu; 54: oyun bitti
            if (!Mathf.Approximately(speed, _speed))
            {
                _frame0 = CurrentFrame(now);
                _time0 = now;
                _speed = speed;
                Apply();
            }
        }

        private void Play(int clip, float frame0, bool oneShot, float now)
        {
            _clip = clip;
            _frame0 = frame0;
            _time0 = now;
            _oneShot = oneShot;
            _speed = _enemy != null && (_enemy.IsFrozen || EnemyManager.AnimPaused || _enemy.PoseHold) ? 0f : ClipSpeed(clip);
            Apply();
        }

        private float ClipSpeed(int clip)
        {
            if (clip == _walk) return walkSpeed * (_enemy != null ? _enemy.MoveFactor : 1f) * EnemyManager.WalkAnimScale;
            if (clip == _attack && SyncAttack) return vat.clips[_attack].Length / _enemy.Config.siegeInterval;
            return 1f;
        }

        /// <summary>34: yakın dövüş kuşatması mı (saldırı klibi hasar ritmine uyar).</summary>
        private bool SyncAttack
        {
            get
            {
                var cfg = _enemy != null ? _enemy.Config : null;
                return cfg != null && !cfg.IsRanged && cfg.boss == null && cfg.siegeInterval > 0.05f && _attack >= 0;
            }
        }

        /// <summary>
        /// 34: saldırı klibinin başlangıç karesi: darbe anı (attackImpact) bir sonraki hasarla çakışsın. Kuşatma sayacı aralığa
        /// varınca hasar verilir; klip aralık başına bir döngü döner, o an darbe karesinde olur. İsabet klibinden dönüşte de.
        /// </summary>
        private float AttackPhase()
        {
            if (!SyncAttack) return 0f;
            float u = attackImpact + _enemy.SiegeTimer / _enemy.Config.siegeInterval;
            u -= Mathf.Floor(u);
            return u * vat.clips[_attack].frames;
        }

        private float CurrentFrame(float now)
        {
            if (_clip < 0) return 0f;
            var c = vat.clips[_clip];
            return _frame0 + (now - _time0) * _speed * c.fps;
        }

        private void Apply()
        {
            if (target == null || vat == null || _clip < 0) return;
            if (_block == null) _block = new MaterialPropertyBlock();
            var c = vat.clips[_clip];
            _block.SetVector(VatClipId, new Vector4(c.startRow, c.frames, c.fps, c.loop ? 1f : 0f));
            _block.SetVector(VatStateId, new Vector4(_time0, _frame0, _speed, 0f));
            _block.SetColor(BaseColorId, _tint);
            _block.SetColor(EmissionColorId, _emission);
            target.SetPropertyBlock(_block);
        }
    }
}
