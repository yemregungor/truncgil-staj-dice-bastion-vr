using UnityEngine;

namespace DiceSiege.Enemies
{
    /// <summary>
    /// 26 (Design Session #26, K5): iskeletli düşmanın (boss) Animator'ını sürer; VAT'lıların EnemyVat'ı gibi. Durum → durum:
    /// Walking → Walk (oynatma hızı = gerçek yürüme hızı / animWalkSpeed: boss parça döktükçe hızlanır), Sieging → Attack
    /// (boss'ta darbeye kadar: klibin vuruş anı strikeWindup'a denk gelecek hızda), Knocked → Hit, eşikte durma → Roar.
    /// Donunca durur. Ölüm: EnemyCorpses görselin kopyasında Death'i oynatır (düşman o an havuza döner).
    /// Parça dökme (Shed, Scrap Golem): eşik i'de shedBones[i] kemiği sıfıra küçülür (LateUpdate: animasyondan sonra).
    /// Renk tonu ve vuruş parlaması Enemy.RefreshTint'ten (SkinnedMeshRenderer'a MaterialPropertyBlock).
    /// </summary>
    [RequireComponent(typeof(Enemy))]
    public class EnemyAnimator : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private string walkState = "Walk";
        [SerializeField] private string attackState = "Attack";
        [SerializeField] private string hitState = "Hit";
        [SerializeField] private string roarState = "Roar";
        [SerializeField] private string deathState = "Death";
        [Tooltip("Walk klibi bu yürüme hızında (m/sn) birebir oynar.")]
        [SerializeField] private float animWalkSpeed = 0.3f;
        [Tooltip("Attack klibinin vuruş anı (sn): darbeye kalan süreye (BossConfig.strikeWindup) göre hızlandırılır.")]
        [SerializeField] private float attackImpactTime = 1.1f;
        [SerializeField] private float crossFade = 0.15f;
        [Tooltip("Eşiklerde sırayla dökülen parçaların kemikleri (eşik i → shedBones[i]).")]
        [SerializeField] private string[] shedBones = new string[0];

        private Enemy _enemy;
        private Transform[] _shed;
        private bool[] _shedOn;
        private int _cur;

        public Animator Animator => animator;
        public string DeathState => deathState;
        public string[] ShedNames => shedBones ?? new string[0];
        /// <summary>Test: dökülen parça sayısı; çalan durum.</summary>
        public int ShedCount { get; private set; }
        public string Current { get; private set; } = "";

        /// <summary>Adı verilen kemiği (alt nesneyi) derinlemesine arar.</summary>
        public static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = FindDeep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        private void Awake()
        {
            _enemy = GetComponent<Enemy>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            int n = shedBones != null ? shedBones.Length : 0;
            _shed = new Transform[n];
            _shedOn = new bool[n];
            for (int i = 0; i < n; i++) _shed[i] = animator != null ? FindDeep(animator.transform, shedBones[i]) : null;
        }

        private void OnEnable()
        {
            if (_shedOn != null) for (int i = 0; i < _shedOn.Length; i++) _shedOn[i] = false;
            ShedCount = 0;
            _cur = 0;
            Current = "";
        }

        /// <summary>Eşik i'nin parçasını döker (kemik gizlenir).</summary>
        public void Shed(int i)
        {
            if (_shedOn == null || i < 0 || i >= _shedOn.Length || _shedOn[i]) return;
            _shedOn[i] = true;
            ShedCount++;
        }

        private void Update()
        {
            var e = _enemy;
            if (animator == null || e == null || !e.IsAlive) return;
            string want;
            float speed = 1f;
            if (e.State == EnemyState.Knocked) want = hitState;
            else if (e.HoldTimer > 0f) want = roarState;
            else if (e.State == EnemyState.Sieging)
            {
                want = attackState;
                var b = e.Config.boss;
                if (b != null) speed = attackImpactTime / Mathf.Max(0.1f, b.strikeWindup);
            }
            else
            {
                want = walkState;
                speed = e.Config.moveSpeed * e.MoveFactor * e.SpeedScale * EnemyManager.WalkAnimScale / Mathf.Max(0.01f, animWalkSpeed);   // 27: hız
            }
            if (e.IsFrozen || EnemyManager.AnimPaused || e.PoseHold) speed = 0f;   // 72: eğitimde donmuş poz   // 54: oyun bitince boss da durur
            animator.speed = speed;
            int h = Animator.StringToHash(want);
            if (h == _cur) return;
            _cur = h;
            Current = want;
            animator.CrossFadeInFixedTime(h, crossFade, 0, 0f);
        }

        private void LateUpdate()
        {
            if (_shed == null) return;
            for (int i = 0; i < _shed.Length; i++)
                if (_shedOn[i] && _shed[i] != null) _shed[i].localScale = Vector3.zero;
        }
    }
}
