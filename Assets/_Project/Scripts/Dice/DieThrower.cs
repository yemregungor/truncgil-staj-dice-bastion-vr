using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Data;
using DiceSiege.UI;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Dice
{
    /// <summary>
    /// 28 (Design Session #28, K2): bir zarın Market yükseltmeleri (MetaSystem yazar): çarpma hasarı (+), ele dönüş süresi
    /// çarpanı (1 = değişmez), yüz etkileri gücü çarpanı (1 = değişmez), Steady eşiği (+, güç).
    /// </summary>
    public struct DieUpgrade
    {
        public float Impact;
        public float ReturnMultiplier;
        public float Power;
        public float Steady;

        public static DieUpgrade None => new DieUpgrade { ReturnMultiplier = 1f, Power = 1f };
    }

    /// <summary>
    /// Zar eli ve surukle-birak firlatma (06: birden fazla zar).
    /// Ekranin alt yarisinda bas, geriye cek, birak. Dokunulan yere ekranda en yakin HAZIR zar atilir.
    /// Zar, sonucu aciklandiktan returnDelay sonra (ve fiziksel olarak yerlesince) kendi slotuna doner.
    /// Zarlar birbirine carpar; sonucu kilitlenen zar agirlasir (DieConfig.lockedMassMultiplier),
    /// baska zarin carpmasi onu deviremez. Eldeki zar hicbir zara carpmaz (Design Session #5).
    /// R: tum zarlari ele al.
    /// 11: her zara esya yuvalari (DieItems) eklenir; yeniden baslatmada yuzlerle birlikte esyalar da silinir.
    /// 13 (4b): zar masada tutulabilir (HoldOnTable: Taret, Vortex; zar etkinin kendisi): sure bitene ya da ReleaseHold'a
    /// kadar ele donmez. Yeni atis ve ele alma tutmayi siler.
    /// 14: meta ile 3. / 4. el slotu. Baslangicta maxDice kadar zar olusur (sistemler hepsine baglanir); elde Count kadari
    /// etkin, gerisi gizli. Fazladan zarlar extraLoadout ile baslar (6 x Blank). ReturnTimeMultiplier: meta "ele donus -%10".
    /// 15 (Design Session #13): iki atis. Guc ThrowConfig.steadyMaxPower'a kadar Steady: zar yalniz dikey eksende doner ve
    /// duz kayar, eldeki ust yuz kesin gelir (DieBody). Ustu Wild: bugunku takla, yuz sansa kalir.
    /// Esik zar basina: taban + SteadyBonus (meta Steady Hand) + zarin esyalari (Steady Grip), en cok ThrowConfig.steadyCapPower.
    /// </summary>
    public class DieThrower : MonoBehaviour
    {
        private static readonly string[] Labels = { "A", "B", "C", "D", "E", "F" };

        [Header("Referanslar")]
        [SerializeField] private ThrowConfig config;
        [SerializeField] private DieBody diePrefab;
        [SerializeField] private Transform throwOrigin;
        [SerializeField] private Transform diceParent;
        [SerializeField] private Camera cam;
        [SerializeField] private LineRenderer arrow;
        [Tooltip("32: dalga arası hazırlıkta (iki dalga arasındaki geri sayım) zar atılmaz. Boşsa sahnede aranır.")]
        [SerializeField] private WaveSpawner waves;

        [Header("El")]
        [Tooltip("Zar basina baslangic dizilimi. Zar sayisi = dizi uzunlugu (GDD: 2, meta ile 4).")]
        [SerializeField] private DieLoadoutConfig[] loadouts;
        [Tooltip("Slotlar arasi mesafe (x). 1.8 ile 4 slot: +-0.9 / +-2.7.")]
        [SerializeField] private float slotSpacing = 1.8f;
        [Tooltip("14: olusturulan zar sayisi (meta ile elde en fazla bu kadar). Baslangicta elde loadouts kadar.")]
        [SerializeField, Range(1, 6)] private int maxDice = 4;
        [Tooltip("14: loadouts'tan fazla zarlarin dizilimi (GDD: bos, 6 x Blank; her draft bir boslugu doldurur).")]
        [SerializeField] private DieLoadoutConfig extraLoadout;

        [Header("Kisit")]
        [Tooltip("Atis yonunun ileri eksenden sapabilecegi en buyuk aci.")]
        [SerializeField] private float maxSideAngleDeg = 75f;

        [Header("Ele donus (06)")]
        [Tooltip("Yaninda duz yere oturmamis baska bir zar varken ele donus en fazla bu kadar bekler (sn).")]
        [SerializeField] private float maxReturnWait = 3f;
        [Tooltip("Bu mesafeden (merkezler arasi, m) yakin zar 'dayaniyor olabilir' sayilir.")]
        [SerializeField] private float supportDistance = 1.6f;
        [Tooltip("75 (1.9, dönüş animasyonu A): ele uçuşun ince izi (M_FxLine). Boşsa iz yok.")]
        [SerializeField] private Material returnTrailMaterial;

        /// <summary>
        /// 75 (1.9; geliştirici: "Direkt beliriyor … A yı seçelim"): zar ele anında belirmez; düştüğü yerden yay çizerek, dönerek
        /// <see cref="ReturnFlySeconds"/> sn'de ele uçar (ince iz), elde küçük basılma (+ yuva parlaması HandSlots'ta, tık sesi
        /// DiceAudio'da). Uçuş eski dönüş anından önce başlar ve o anda biter: atış döngüsü uzamaz. Araştırma: NN/g 200–300 ms,
        /// Material 3 medium1 250 ms, ease-out ağırlıklı; Disney arc.
        /// </summary>
        public const float ReturnFlySeconds = 0.25f;
        private const float SquashSeconds = 0.12f;
        private float[] _flyStart, _flyDur, _squashAt;
        private Vector3[] _flyFrom, _baseScale;
        private Quaternion[] _flyFromRot, _flyToRot;
        private TrailRenderer[] _flyTrail;
        /// <summary>Test: zar ele uçuyor mu, toplam uçuş.</summary>
        public bool IsFlyingHome(int i) => _flyStart != null && i >= 0 && i < _flyStart.Length && _flyStart[i] >= 0f;
        public int HomeFlights { get; private set; }

        [Header("Debug")]
        [SerializeField] private bool logThrows = true;

        private readonly List<DieBody> _dice = new List<DieBody>(4);
        private readonly List<DieFaces> _faces = new List<DieFaces>(4);
        private readonly List<DieItems> _items = new List<DieItems>(4);
        private float[] _returnAt;
        private float[] _resolvedAt;
        private float[] _waitSince;
        private float[] _holdUntil;
        private float[] _frozenUntil;   // 26 (Glacier Maw): eldeki zar donmuş, atılamaz
        private float _pendingFreeze, _pendingUntil = -1f;   // 26: elde zar yokken nefes: ele ilk dönen donar
        private float[] _swallowedUntil;   // 26 (Cinder Colossus): yutulan zar (-1: yutulmadı); ele dönünce silinir
        private List<Renderer>[] _hidden;   // 26: yutulan zarın gizlenen görünümleri
        private bool[] _stolen;   // 26 (The Gambler): elden çalınan zar (BossSystem tutar, atar ya da geri verir)
        private float[] _yaw;

        private int _active = -1;
        private int _count;
        private Vector2 _startScreen;
        private Vector3 _lastDir = Vector3.forward;
        private Plane _ground = new Plane(Vector3.up, Vector3.zero);

        /// <summary>Olusturulan tum zarlar (etkin olmayanlar dahil; sistemler Start'ta hepsine baglanir). Oyundaki zarlar ilk Count tanesi.</summary>
        public IReadOnlyList<DieBody> Dice => _dice;
        public ThrowConfig Config => config;
        /// <summary>Eldeki (etkin) zar sayisi (14: meta ile 2 → 4).</summary>
        public int Count => _count;
        /// <summary>Baslangic zar sayisi (loadouts).</summary>
        public int BaseCount => loadouts != null && loadouts.Length > 0 ? loadouts.Length : 1;
        /// <summary>Olusturulan zar sayisi (Count'un ust siniri).</summary>
        public int MaxCount => _dice.Count;
        /// <summary>Ele donus suresi carpani (14: meta "Dice return -%10"). 1: config'teki.</summary>
        public float ReturnTimeMultiplier { get; set; } = 1f;
        /// <summary>15 (#5): kademe kuralının ele dönüş çarpanı (Heavy Dice 1.3; ArenaDirector). Meta çarpanıyla çarpılır.</summary>
        public float RuleReturnMultiplier { get; set; } = 1f;
        /// <summary>15 (#5): kademe kuralının Steady eşiğine eklediği (Shaky Hands −0.1; ArenaDirector).</summary>
        public float SteadyRuleBonus { get; set; }
        /// <summary>Ele donus suresi (sn).</summary>
        public float ReturnDelay => config.returnDelay * Mathf.Clamp(ReturnTimeMultiplier * RuleReturnMultiplier, 0.1f, 3f);

        /// <summary>28: bu zarın ele dönüş süresi (Market'in zar başına Recharge'ı dahil).</summary>
        public float ReturnDelayOf(int i) => config.returnDelay
            * Mathf.Clamp(ReturnTimeMultiplier * RuleReturnMultiplier * UpgradeOf(i).ReturnMultiplier, 0.1f, 3f);

        private DieUpgrade[] _upgrades;

        /// <summary>28: zarın Market yükseltmeleri (yoksa etkisiz).</summary>
        public DieUpgrade UpgradeOf(int i) => _upgrades != null && i >= 0 && i < _upgrades.Length ? _upgrades[i] : DieUpgrade.None;
        public DieUpgrade UpgradeOf(DieBody d) => UpgradeOf(IndexOf(d));

        private Data.Faces.FaceConfig[] _permanent;
        private bool[] _permanentOn;
        private int[] _permanentBonus;   // 75 (4.4): Hangar yuva seviyesinden gelen ek seviye (Sv2 → +1, Sv3 → +2)

        /// <summary>
        /// 28 (Design Session #28, K8): zarın kalıcı yüzü (Hangar; HangarSystem koşu başında yazar). Koşu başında
        /// (<see cref="ResetLoadouts"/>) zarın ilk Blank'inin yerine Sv1 olarak gelir. null: yok.
        /// </summary>
        public void SetPermanentFace(int i, Data.Faces.FaceConfig face)
        {
            if (_permanent == null || i < 0 || i >= _permanent.Length) return;
            _permanent[i] = face is Data.Faces.BlankFace ? null : face;
        }

        /// <summary>75 (4.4): kalıcı yüz + yuvanın ek seviyesi (yüz Market seviyesinin bu kadar üstünde başlar, tavanı aşmaz).</summary>
        public void SetPermanentFace(int i, Data.Faces.FaceConfig face, int bonus)
        {
            SetPermanentFace(i, face);
            if (_permanentBonus != null && i >= 0 && i < _permanentBonus.Length) _permanentBonus[i] = Mathf.Max(0, bonus);
        }

        public int PermanentBonusOf(int i) => _permanentBonus != null && i >= 0 && i < _permanentBonus.Length ? _permanentBonus[i] : 0;

        public Data.Faces.FaceConfig PermanentFaceOf(int i) => _permanent != null && i >= 0 && i < _permanent.Length ? _permanent[i] : null;

        /// <summary>28: son koşu başında eldeki zarlara yerleşen kalıcı yüz sayısı (draft'ın doluluk tabanı bunları saymaz).</summary>
        public int PermanentFaceCount
        {
            get
            {
                if (_permanentOn == null) return 0;
                int n = 0;
                for (int i = 0; i < _count && i < _permanentOn.Length; i++) if (_permanentOn[i]) n++;
                return n;
            }
        }

        private Data.Faces.FaceConfig _taster;

        /// <summary>
        /// 28 (K10): Günlük Sandık'ın tadım yüzü (DailySystem koşu başında yazar; null: yok). <see cref="ResetLoadouts"/>'ta en çok
        /// Blank'i olan zarın ilk Blank'ine Sv1 gelir.
        /// </summary>
        public void SetTasterFace(Data.Faces.FaceConfig face) => _taster = face is Data.Faces.BlankFace ? null : face;

        /// <summary>28: son koşu başında tadım yüzünün yerleştiği zar (yoksa −1).</summary>
        public int TasterDie { get; private set; } = -1;

        /// <summary>28: son koşu başında eldeki zarlara yerleşen kalıcı + tadım yüzü (draft'ın doluluk tabanı bunları saymaz).</summary>
        public int BonusFaceCount => PermanentFaceCount + (TasterDie >= 0 && TasterDie < _count ? 1 : 0);

        /// <summary>28: MetaSystem yazar (açılış, alım, koşu başı).</summary>
        public void SetUpgrade(int i, DieUpgrade u)
        {
            if (_upgrades == null || i < 0 || i >= _upgrades.Length) return;
            if (u.ReturnMultiplier <= 0f) u.ReturnMultiplier = 1f;
            if (u.Power <= 0f) u.Power = 1f;
            _upgrades[i] = u;
        }
        /// <summary>Eldeki zar sayisi degisti (14).</summary>
        public event System.Action<DieThrower> CountChanged;

        /// <summary>59: nişan çizgisinin rengi (zayıf / tam güç). Varsayılan 22'nin kehribarı; StyleSystem değiştirir.</summary>
        public Color AimColorLow { get; set; } = new Color32(240, 162, 28, 200);
        public Color AimColorHigh { get; set; } = new Color32(255, 186, 60, 245);
        private bool _inputLocked;

        /// <summary>
        /// True iken dokunma zar atmaz (07: dalga bitti, draft). Donen zarlar yine ele gelir.
        /// 32: dalga arası hazırlıkta da (<see cref="PrepLocked"/>) true okunur; yazılan değer yalnız draft / koşu kilidi.
        /// </summary>
        public bool InputLocked { get => _inputLocked || PrepLocked; set => _inputLocked = value; }

        /// <summary>
        /// 32 (geliştirici: "3 sn panel, zar kilitli"): iki dalga arasındaki hazırlık geri sayımı.
        /// 74 (geliştirici: "Level başlarken dalgayı beklerken 3 sn bekliyor ya o sırada zarı atabiliyoruz atamamamız lazım"): koşu
        /// başındaki ilk geri sayımda (dalga 0) da kilitli (eski atış dersi artık eğitimde; eğitim sırasında dalga üretici durur).
        /// </summary>
        public bool PrepLocked => waves != null && waves.Running && waves.Phase == WavePhase.Countdown;
        /// <summary>Nisan aliniyor mu (surukleme olu bolgeyi gecti). 09: yorunge kilavuzu okur.</summary>
        public bool IsAiming { get; private set; }

        /// <summary>72 (eğitim): bırakılan atış kabul edilsin mi (zar, güç). Null: hepsi. false dönerse zar elde kalır.</summary>
        public System.Func<int, float, bool> ThrowFilter { get; set; }
        /// <summary>72 (eğitim): zara dokunup çekmeden bıraktı (ölü bölge içinde).</summary>
        public event System.Action<int> TapReleased;
        /// <summary>Nisan alinan zar (yoksa -1).</summary>
        public int AimDie => IsAiming ? _active : -1;
        public Vector3 AimDirection { get; private set; } = Vector3.forward;
        public float AimPower { get; private set; }
        /// <summary>15: nisan alinan atis Steady mi (eldeki ust yuz kesin gelir). Nisan yoksa false.</summary>
        public bool AimSteady => IsAiming && IsSteady(_active, AimPower);
        /// <summary>15: meta'dan (Steady Hand) gelen Steady esigi artisi (guc). Tum zarlara.</summary>
        public float SteadyBonus { get; set; }

        /// <summary>15: bu zarin Steady esigi: taban + meta + zarin esyalari + kademe kurali (Shaky Hands, eksi), 0 ile tavan arasi.</summary>
        public float SteadyLimitOf(int i) => config.SteadyLimit(SteadyBonus + SteadyRuleBonus + ItemSteadyBonus(i) + UpgradeOf(i).Steady);

        /// <summary>15: bu zar bu gucte Steady atar mi.</summary>
        public bool IsSteady(int i, float power) => config.IsSteady(power, SteadyBonus + SteadyRuleBonus + ItemSteadyBonus(i) + UpgradeOf(i).Steady);

        private float ItemSteadyBonus(int i)
        {
            var it = ItemsAt(i);
            return it != null ? it.SteadyRangeBonus : 0f;
        }
        /// <summary>Tum zarlar elde mi.</summary>
        public bool AllInHand
        {
            get
            {
                for (int i = 0; i < _count; i++) if (_dice[i].State != DieState.Held) return false;
                return true;
            }
        }

        private void Awake()
        {
            if (cam == null) cam = Camera.main;
            if (waves == null) waves = FindFirstObjectByType<WaveSpawner>();   // 32
            int n = Mathf.Max(BaseCount, maxDice);
            _count = BaseCount;
            _returnAt = new float[n];
            _resolvedAt = new float[n];
            _waitSince = new float[n];
            _holdUntil = new float[n];
            _flyStart = new float[n]; _flyDur = new float[n]; _squashAt = new float[n];   // 75 (1.9)
            _flyFrom = new Vector3[n]; _baseScale = new Vector3[n];
            _flyFromRot = new Quaternion[n]; _flyToRot = new Quaternion[n];
            _flyTrail = new TrailRenderer[n];
            _frozenUntil = new float[n];
            _swallowedUntil = new float[n];
            _hidden = new List<Renderer>[n];
            _stolen = new bool[n];
            _yaw = new float[n];
            _upgrades = new DieUpgrade[n];
            for (int i = 0; i < n; i++) _upgrades[i] = DieUpgrade.None;
            _permanent = new Data.Faces.FaceConfig[n];
            _permanentOn = new bool[n];
            _permanentBonus = new int[n];   // 75 (4.4)
            for (int i = 0; i < n; i++)
            {
                var d = Instantiate(diePrefab, SlotPosition(i, _count), Quaternion.identity, diceParent);
                d.name = diePrefab.name + "_" + Label(i);
                var f = d.GetComponent<DieFaces>();
                var lo = LoadoutFor(i);
                if (f != null && lo != null) f.Load(lo);
                var items = d.GetComponent<DieItems>();
                if (items == null) items = d.gameObject.AddComponent<DieItems>();
                d.Resolved += OnResolved;
                _dice.Add(d);
                _faces.Add(f);
                _items.Add(items);
                _returnAt[i] = -1f;
                _resolvedAt[i] = -1f;
                _waitSince[i] = -1f;
                _holdUntil[i] = -1f;
                _swallowedUntil[i] = -1f;
                _flyStart[i] = -1f;
                _squashAt[i] = -1f;
                _baseScale[i] = d.transform.localScale;
                _flyTrail[i] = MakeFlyTrail(d);
                _hidden[i] = new List<Renderer>(4);
                if (i >= _count) d.gameObject.SetActive(false);   // 14: meta ile acilir
            }
        }

        private void Start()
        {
            for (int i = 0; i < _count; i++) ReturnToHand(i);
            if (arrow != null) arrow.enabled = false;
        }

        private DieLoadoutConfig LoadoutFor(int i) =>
            loadouts != null && i < loadouts.Length && loadouts[i] != null ? loadouts[i] : extraLoadout;

        /// <summary>
        /// Eldeki zar sayisini degistirir (14: meta 3. / 4. el slotu; kosu disinda ya da kosu basinda). Fazlasi gizlenir,
        /// eklenen zarlar kendi dizilimleriyle (yeniden baslatmada sifirlanir) ele gelir. Tum zarlar ele alinir.
        /// </summary>
        public void SetCount(int n)
        {
            n = Mathf.Clamp(n, 1, _dice.Count);
            if (n == _count) return;
            CancelDrag();
            _count = n;
            for (int i = 0; i < _dice.Count; i++)
            {
                bool on = i < n;
                if (_dice[i].gameObject.activeSelf != on) _dice[i].gameObject.SetActive(on);
            }
            ResetToHand();
            if (logThrows) Debug.Log("[HAND] " + n + " dice");
            CountChanged?.Invoke(this);
        }

        private void OnDestroy()
        {
            foreach (var d in _dice) if (d != null) d.Resolved -= OnResolved;
        }

        // ------------------------------------------------------------------ el bilgisi

        public static string Label(int i) => i >= 0 && i < Labels.Length ? Labels[i] : (i + 1).ToString();
        public int IndexOf(DieBody d) => _dice.IndexOf(d);
        public string LabelOf(DieBody d) => Label(IndexOf(d));
        public DieFaces FacesOf(DieBody d)
        {
            int i = IndexOf(d);
            return i >= 0 ? _faces[i] : null;
        }
        public DieFaces FacesAt(int i) => i >= 0 && i < _faces.Count ? _faces[i] : null;
        /// <summary>Zarin esya yuvalari (11).</summary>
        public DieItems ItemsOf(DieBody d)
        {
            int i = IndexOf(d);
            return i >= 0 ? _items[i] : null;
        }
        public DieItems ItemsAt(int i) => i >= 0 && i < _items.Count ? _items[i] : null;
        /// <summary>Bu zarin son atisinin ileri eksenden sapmasi (derece). Olcum icin.</summary>
        public float YawOf(DieBody d)
        {
            int i = IndexOf(d);
            return i >= 0 ? _yaw[i] : 0f;
        }
        public Vector3 SlotPosition(int i) => SlotPosition(i, _count);

        private Vector3 SlotPosition(int i, int n)
        {
            return throwOrigin.position + Vector3.right * ((i - (n - 1) * 0.5f) * slotSpacing);
        }

        /// <summary>
        /// Ele donus ilerlemesi: -1 elde; 0..1 sonuc aciklandiktan sonra returnDelay boyunca;
        /// 0 sonuc henuz aciklanmadi. Gecici gorsel icin.
        /// </summary>
        public float ReturnProgress(int i)
        {
            if (i < 0 || i >= _dice.Count || _dice[i].State == DieState.Held) return -1f;
            if (_resolvedAt[i] < 0f) return 0f;
            float wait = Mathf.Max(ReturnDelayOf(i), _holdUntil[i] - _resolvedAt[i]);   // 4b: masada tutuluyorsa
            return Mathf.Clamp01((Time.time - _resolvedAt[i]) / Mathf.Max(0.01f, wait));
        }

        // ------------------------------------------------------------------ masada tutma (13, 4b)

        /// <summary>
        /// Zari masada tutar (Taret, Vortex): en fazla seconds boyunca ele donmez (etki erken biterse ReleaseHold).
        /// Sure bir guvenlik siniri: etki ReleaseHold'u unutsa da zar sonsuza dek kalmaz. Eldeki zara etkisi yok.
        /// </summary>
        public void HoldOnTable(DieBody die, float seconds)
        {
            int i = IndexOf(die);
            if (i < 0 || _dice[i].State == DieState.Held) return;
            _holdUntil[i] = Mathf.Max(_holdUntil[i], Time.time + Mathf.Max(0f, seconds));
        }

        /// <summary>Masada tutmayi bitirir; zar normal ele donus kuralina doner.</summary>
        public void ReleaseHold(DieBody die)
        {
            int i = IndexOf(die);
            if (i >= 0) _holdUntil[i] = -1f;
        }

        /// <summary>Zar su an masada tutuluyor mu.</summary>
        /// <summary>
        /// 26 (Glacier Maw'ın dondurucu nefesi): eldeki zarı süre boyunca dondurur: seçilemez, atılamaz. Elde değilse false.
        /// </summary>
        public bool FreezeDie(int i, float seconds)
        {
            if (i < 0 || i >= _count || _dice[i].State != DieState.Held || seconds <= 0f) return false;
            _frozenUntil[i] = Mathf.Max(_frozenUntil[i], Time.time + seconds);
            if (_active == i) CancelDrag();
            FrozenDice++;
            return true;
        }

        /// <summary>
        /// 26: nefes elde zar bulamazsa (hepsi masada / havada): window saniye içinde ele ilk dönen zar donar. Elde donmamış zar
        /// varsa hemen o donar. Bir şey donduysa ya da sıraya girdiyse true.
        /// </summary>
        public bool FreezeAnyOrNext(float seconds, float window)
        {
            for (int i = 0; i < _count; i++)
                if (_dice[i].State == DieState.Held && !IsFrozen(i) && FreezeDie(i, seconds)) return true;
            if (seconds <= 0f || window <= 0f) return false;
            _pendingFreeze = seconds;
            _pendingUntil = Time.time + window;
            return true;
        }

        /// <summary>26: zar donmuş mu (eldeyken).</summary>
        public bool IsFrozen(int i) => i >= 0 && i < _count && _frozenUntil != null && _frozenUntil[i] > Time.time;

        /// <summary>26: donmanın kalan süresi (sn); donmamışsa 0.</summary>
        public float FrozenLeft(int i) => IsFrozen(i) ? _frozenUntil[i] - Time.time : 0f;

        /// <summary>26: koşu boyunca dondurulan zar sayısı (test).</summary>
        public int FrozenDice { get; private set; }

        // ------------------------------------------------------------------ yutma (26, Cinder Colossus)

        /// <summary>
        /// 26: zar yutulabilir mi: masada, sonucu açıklanmış (henüz yuvarlanıyor olabilir; etkisi oldu), masada tutulmuyor
        /// (Taret / Vortex), yutulmamış. İlk sürümde yalnız Settled'dı: sonuç erken açıklanınca zar yerleşmeden ele dönüyordu.
        /// </summary>
        public bool CanSwallow(int i) =>
            i >= 0 && i < _count && _dice[i].State != DieState.Held && _resolvedAt[i] >= 0f && _holdUntil[i] <= Time.time
            && _swallowedUntil[i] < 0f;

        /// <summary>
        /// 26 ("Dice Eater"): masadaki zarı yutar: görünmez, çarpışmaz, seconds boyunca ele dönmez (HoldOnTable; eldeki halka
        /// dönüşü gösterir). Süre bitince ya da ReleaseSwallowed (boss tükürdü) ile ele döner. Yutulamazsa false.
        /// </summary>
        public bool SwallowDie(int i, float seconds)
        {
            if (seconds <= 0f || !CanSwallow(i)) return false;
            var d = _dice[i];
            _swallowedUntil[i] = Time.time + seconds;
            HoldOnTable(d, seconds);
            d.Park();   // fizik durur, çarpışmaz (DieBody)
            var list = _hidden[i];
            list.Clear();
            foreach (var r in d.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; list.Add(r); }
            SwallowedDice++;
            return true;
        }

        /// <summary>26: yutulan zarların hepsi hemen ele döner (boss tükürdü). Dönen zar sayısı.</summary>
        public int ReleaseSwallowed()
        {
            int n = 0;
            for (int i = 0; i < _count; i++)
                if (_swallowedUntil[i] >= 0f) { ReturnToHand(i); n++; }
            return n;
        }

        /// <summary>26: zar yutulmuş mu (ele dönene kadar).</summary>
        public bool IsSwallowed(int i) => i >= 0 && i < _count && _swallowedUntil != null && _swallowedUntil[i] >= 0f;

        /// <summary>26: şu an yutulmuş zar sayısı.</summary>
        public int SwallowedCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _count; i++) if (_swallowedUntil[i] >= 0f) n++;
                return n;
            }
        }

        /// <summary>26: koşu boyunca yutulan zar sayısı (test).</summary>
        public int SwallowedDice { get; private set; }

        // ------------------------------------------------------------------ çalma (26, The Gambler)

        /// <summary>
        /// 26 ("Kumarbaz"): eldeki zarı çalar: elde değil sayılır (seçilemez, atılamaz), kinematik, çarpışmaz; yerini BossSystem
        /// verir (PoseStolen). seconds yalnız eldeki dönüş halkası için (ele dönüşü BossSystem yapar: ReturnStolen).
        /// Elde değilse, donmuşsa ya da zaten çalınmışsa false.
        /// </summary>
        public bool StealDie(int i, float seconds)
        {
            if (i < 0 || i >= _count || _stolen[i] || _dice[i].State != DieState.Held || IsFrozen(i)) return false;
            if (_active == i) CancelDrag();
            _stolen[i] = true;
            _returnAt[i] = -1f;                                   // kendiliğinden ele dönmez
            _resolvedAt[i] = Time.time;                           // eldeki halka: çalınmadan beri
            _holdUntil[i] = Time.time + Mathf.Max(0.1f, seconds);
            _waitSince[i] = -1f;
            _dice[i].Park();
            StolenDice++;
            return true;
        }

        /// <summary>26: zar çalınmış mı (ele dönene kadar).</summary>
        public bool IsStolen(int i) => i >= 0 && i < _count && _stolen != null && _stolen[i];

        /// <summary>26: çalınan zarın yeri ve dönüşü (boss'un şapkasının üstünde, atışta yay).</summary>
        public void PoseStolen(int i, Vector3 position, Quaternion rotation)
        {
            if (!IsStolen(i)) return;
            var b = _dice[i].Body;
            b.position = position;
            b.rotation = rotation;
            _dice[i].transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>26: çalınan zar ele döner (geri kazanıldı ya da boss attı).</summary>
        public void ReturnStolen(int i)
        {
            if (IsStolen(i)) ReturnToHand(i);
        }

        /// <summary>26: koşu boyunca çalınan zar sayısı (test).</summary>
        public int StolenDice { get; private set; }

        private void Unswallow(int i)
        {
            if (_swallowedUntil[i] < 0f) return;
            _swallowedUntil[i] = -1f;
            foreach (var r in _hidden[i]) if (r != null) r.enabled = true;
            _hidden[i].Clear();
        }

        public bool IsHeldOnTable(DieBody die)
        {
            int i = IndexOf(die);
            return i >= 0 && _holdUntil[i] > Time.time;
        }

        // ------------------------------------------------------------------ dongu

        private void Update()
        {
#if UNITY_EDITOR
            if (Input.GetKeyDown(KeyCode.R)) ResetToHand();   // test tuşu (37: yalnız editörde)
#endif
            UpdateReturns();
            UpdateFlights();   // 75 (1.9)
            if (InputLocked)
            {
                if (_active >= 0) CancelDrag();
                return;
            }

            if (_active >= 0 && _dice[_active].State != DieState.Held) CancelDrag();

            if (_active < 0 && Input.GetMouseButtonDown(0))
            {
                Vector2 p = Input.mousePosition;
                // arayuz elemanina (dugme) dokunus zar atmaz (07)
                if ((!config.bottomHalfOnly || p.y < Screen.height * 0.5f) && !UiInput.IsPointerOverUI(p))
                {
                    int pick = PickDie(p);
                    if (pick >= 0)
                    {
                        _active = pick;
                        _startScreen = p;
                    }
                }
            }
            if (_active < 0) { IsAiming = false; return; }

            Vector2 cur = Input.mousePosition;
            float dragCm = (cur - _startScreen).magnitude / Dpi() * 2.54f;
            bool armed = dragCm >= config.deadZoneCm;
            float t = Mathf.Clamp01((dragCm - config.deadZoneCm)
                                    / Mathf.Max(0.01f, config.maxDragCm - config.deadZoneCm));
            float power = config.EvaluatePower(t);
            Vector3 dir = ThrowDirection(_startScreen, cur);

            IsAiming = armed;
            AimDirection = dir;
            AimPower = power;
            UpdateArrow(armed, dir, power);

            if (Input.GetMouseButtonUp(0))
            {
                int i = _active;
                _active = -1;
                IsAiming = false;
                if (arrow != null) arrow.enabled = false;
                if (armed)
                {
                    if (ThrowFilter == null || ThrowFilter(i, power)) Throw(i, dir, power);   // 72: eğitimde reddedilen atış
                }
                else TapReleased?.Invoke(i);   // 72
            }
        }

        /// <summary>Dokunulan noktaya ekranda (x) en yakin hazir zar. Hazir zar yoksa -1.</summary>
        private int PickDie(Vector2 screen)
        {
            int best = -1;
            float bestDx = float.MaxValue;
            for (int i = 0; i < _count; i++)
            {
                if (_dice[i].State != DieState.Held || IsFrozen(i)) continue;   // 26: donmuş zar seçilmez
                float dx = Mathf.Abs(cam.WorldToScreenPoint(_dice[i].Body.position).x - screen.x);
                if (dx < bestDx) { bestDx = dx; best = i; }
            }
            return best;
        }

        private void UpdateReturns()
        {
            for (int i = 0; i < _count; i++)
            {
                if (_flyStart[i] >= 0f) continue;   // 75 (1.9): ele uçuyor
                // 75 (1.9): uçuş, eski dönüş anından uçuş süresi kadar önce başlar (döngü uzamaz)
                if (_returnAt[i] < 0f || Time.time < _returnAt[i] - FlyFor(i)) continue;
                if (_holdUntil[i] > Time.time) continue;   // 4b: taret / girdap
                // sonuc erken aciklanmis olabilir: zar ancak fiziksel olarak da yerlesince ele doner
                if (_dice[i].State != DieState.Settled) continue;
                if (MustWait(i))
                {
                    if (_waitSince[i] < 0f) _waitSince[i] = Time.time;
                    if (Time.time - _waitSince[i] < maxReturnWait) continue;
                }
                StartFly(i);
            }
        }

        // ------------------------------------------------------------------ 75 (1.9): ele uçuş

        private float FlyFor(int i) => Mathf.Min(ReturnFlySeconds, ReturnDelayOf(i));

        private TrailRenderer MakeFlyTrail(DieBody d)
        {
            if (returnTrailMaterial == null) return null;
            var go = new GameObject("ReturnTrail");
            go.transform.SetParent(d.transform, false);
            var t = go.AddComponent<TrailRenderer>();
            t.sharedMaterial = returnTrailMaterial;
            t.time = 0.14f;
            t.minVertexDistance = 0.05f;
            t.widthMultiplier = 0.26f;
            t.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.8f, 0.35f), 0f), new GradientColorKey(new Color(1f, 0.6f, 0.15f), 1f) },
                      new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
            t.colorGradient = g;
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.receiveShadows = false;
            t.emitting = false;
            return t;
        }

        /// <summary>Zar fizikten çıkar (Park) ve ele uçmaya başlar; geç yerleşen zarda süre kısalır (en az 0,12 sn).</summary>
        private void StartFly(int i)
        {
            var d = _dice[i];
            float fly = FlyFor(i);
            float dur = Mathf.Clamp(_returnAt[i] - Time.time, Mathf.Min(0.12f, fly), fly);
            d.Park();
            _flyStart[i] = Time.time;
            _flyDur[i] = Mathf.Max(0.01f, dur);
            _flyFrom[i] = d.Body.position;
            _flyFromRot[i] = d.Body.rotation;
            _flyToRot[i] = config.randomHandOrientation ? RandomCubeRotation() : Quaternion.identity;
            HomeFlights++;
            var t = _flyTrail[i];
            if (t != null) { t.Clear(); t.emitting = true; }
        }

        private void UpdateFlights()
        {
            float now = Time.time;
            for (int i = 0; i < _count; i++)
            {
                var d = _dice[i];
                if (_flyStart[i] >= 0f)
                {
                    if (d.State == DieState.Held) { EndFlyFx(i); continue; }   // başka yoldan ele alındı
                    float u = Mathf.Clamp01((now - _flyStart[i]) / _flyDur[i]);
                    float e = 1f - (1f - u) * (1f - u) * (1f - u);   // ease-out (ele oturur)
                    Vector3 to = SlotPosition(i);
                    Vector3 from = _flyFrom[i];
                    float h = Mathf.Clamp(0.6f + 0.12f * Vector3.Distance(from, to), 0.8f, 3f);
                    Vector3 ctrl = (from + to) * 0.5f + Vector3.up * h;
                    Vector3 p = (1f - e) * (1f - e) * from + 2f * (1f - e) * e * ctrl + e * e * to;
                    Quaternion r = Quaternion.AngleAxis((1f - e) * 300f, Vector3.right) * Quaternion.Slerp(_flyFromRot[i], _flyToRot[i], e);
                    d.Body.position = p;
                    d.Body.rotation = r;
                    d.transform.SetPositionAndRotation(p, r);
                    if (u >= 1f) ReturnToHand(i, _flyToRot[i]);
                }
                if (_squashAt[i] >= 0f)
                {
                    float t = (now - _squashAt[i]) / SquashSeconds;
                    if (t >= 1f || d.State != DieState.Held) { _squashAt[i] = -1f; d.transform.localScale = _baseScale[i]; continue; }
                    float k = Mathf.Sin(t * Mathf.PI);
                    var b = _baseScale[i];
                    d.transform.localScale = new Vector3(b.x * (1f + 0.06f * k), b.y * (1f - 0.12f * k), b.z * (1f + 0.06f * k));
                }
            }
        }

        private void EndFlyFx(int i)
        {
            _flyStart[i] = -1f;
            var t = _flyTrail != null ? _flyTrail[i] : null;
            if (t != null) t.emitting = false;
        }

        /// <summary>
        /// Yaninda duz yere oturmamis (egik ya da ustunde duran) baska bir zar varsa bekle:
        /// bu zar giderse o zar dayanaksiz kalir ve aciklanmis yuzu degisebilir (06).
        /// </summary>
        private bool MustWait(int i)
        {
            var di = _dice[i];
            for (int j = 0; j < _count; j++)
            {
                if (j == i) continue;
                var dj = _dice[j];
                if (dj.State == DieState.Held) continue;
                if ((dj.Body.position - di.Body.position).sqrMagnitude > supportDistance * supportDistance) continue;
                if (!dj.IsGroundedFlat()) return true;
            }
            return false;
        }

        private void Throw(int i, Vector3 dir, float power)
        {
            if (IsFrozen(i)) return;   // 26
            _yaw[i] = Vector3.SignedAngle(Vector3.forward, dir, Vector3.up);
            Vector3 v = LaunchVelocity(dir, power);

            bool steady = IsSteady(i, power);
            Vector3 w;
            if (steady)
            {
                // 15: Steady: yalniz dikey eksende donus (zar duz kayar, ust yuz korunur; DieBody duz tutar)
                w = Vector3.up * ((Random.value < 0.5f ? -1f : 1f) * Random.Range(config.steadySpinMin, config.steadySpinMax));
            }
            else
            {
                // Wild: one dogru takla: ust yuz atis yonune dogru devrilir
                Vector3 axis = Vector3.Cross(Vector3.up, dir).normalized;
                float spin = config.SpinFor(power);
                // gurultu gucle olceklenir: kisa atis temiz (kontrollu), tam guc kumar.
                // 10: gucten bagimsiz kucuk bir taban gurultu: zemin sonumuyle kisa atis sonucu tahmin edilebilir olmasin
                w = axis * spin + Random.onUnitSphere * (spin * config.spinNoise * power)
                    + Random.onUnitSphere * config.spinNoiseFloor;
            }

            _returnAt[i] = -1f;
            _resolvedAt[i] = -1f;
            _waitSince[i] = -1f;
            _holdUntil[i] = -1f;
            _dice[i].Launch(v, w, power, steady);
        }

        private Vector3 ThrowDirection(Vector2 start, Vector2 cur)
        {
            if (TryGround(start, out var a) && TryGround(cur, out var b))
            {
                Vector3 d = a - b;   // sapan: cekilen yonun tersi
                d.y = 0f;
                if (d.sqrMagnitude > 1e-6f)
                {
                    float ang = Vector3.SignedAngle(Vector3.forward, d.normalized, Vector3.up);
                    ang = Mathf.Clamp(ang, -maxSideAngleDeg, maxSideAngleDeg);
                    _lastDir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                }
            }
            return _lastDir;
        }

        private bool TryGround(Vector2 screen, out Vector3 point)
        {
            var ray = cam.ScreenPointToRay(screen);
            if (_ground.Raycast(ray, out float enter)) { point = ray.GetPoint(enter); return true; }
            point = default;
            return false;
        }

        private float Dpi()
        {
#if UNITY_EDITOR
            // Editorde Screen.dpi monitoru olcer; Game view'i telefon gibi olcmek icin:
            return Screen.width / Mathf.Max(0.5f, config.editorPhoneWidthInches);
#else
            return Screen.dpi > 1f ? Screen.dpi : config.fallbackDpi;
#endif
        }

        private void UpdateArrow(bool armed, Vector3 dir, float power)
        {
            if (arrow == null) return;
            arrow.enabled = armed;
            if (!armed) return;

            Vector3 basePos = _dice[_active].transform.position;
            basePos.y = 0.06f;
            float len = config.arrowBaseLength + config.arrowMaxExtra * power;
            arrow.positionCount = 2;
            arrow.SetPosition(0, basePos + dir * 0.6f);
            arrow.SetPosition(1, basePos + dir * (0.6f + len));
            // 22: kehribar, güç arttıkça açık kehribar ve opak
            Color c = Color.Lerp(AimColorLow, AimColorHigh, power);   // 59: renkler kozmetikle değişebilir
            arrow.startColor = c;
            arrow.endColor = new Color(c.r, c.g, c.b, 0.25f);
        }

        /// <summary>Ayarlari degistirir (10: gecici eski / yeni fizik karsilastirmasi). Null yok sayilir.</summary>
        public void SetConfig(ThrowConfig c)
        {
            if (c != null) config = c;
        }

        /// <summary>Bu yon ve gucte atisin baslangic hizi (atis ve 09 kilavuzu ayni formulu kullanir).</summary>
        public Vector3 LaunchVelocity(Vector3 dir, float power)
        {
            float speed = config.SpeedFor(power) * PlanetPhysics.ThrowSpeedScale;   // 25: gezegenin fiziği (Crystal Rock)
            float rad = config.launchAngleDeg * Mathf.Deg2Rad;
            return dir * (Mathf.Cos(rad) * speed) + Vector3.up * (Mathf.Sin(rad) * speed);
        }

        private void CancelDrag()
        {
            _active = -1;
            IsAiming = false;
            if (arrow != null) arrow.enabled = false;
        }

        private void OnDisable() => CancelDrag();

        /// <summary>
        /// Tum zarlarin yuzlerini baslangic dizilimine dondurur, esyalari siler (yeniden baslatma, 07 / 11: draft degisiklikleri silinir).
        /// 28 (K8): kalici yuz varsa zarin ilk Blank'inin yerine Sv1 (Blank yoksa yerlesmez).
        /// </summary>
        public void ResetLoadouts()
        {
            for (int i = 0; i < _faces.Count; i++)
            {
                var lo = LoadoutFor(i);
                if (_faces[i] != null && lo != null) _faces[i].Load(lo);
                if (_permanentOn != null && i < _permanentOn.Length) _permanentOn[i] = false;
                var face = PermanentFaceOf(i);
                if (face == null || _faces[i] == null) continue;
                for (int s = 0; s < DieFaces.SlotCount; s++)
                {
                    var cur = _faces[i].Face(s);
                    if (cur != null && !(cur is Data.Faces.BlankFace)) continue;
                    _faces[i].SetSlot(s, face, 1);
                    _faces[i].SetSlotBonus(s, PermanentBonusOf(i));   // 75 (4.4): yuva seviyesi
                    _permanentOn[i] = true;
                    if (logThrows) Debug.Log("[HANGAR] die " + Label(i) + ": " + face.displayName + " on slot " + s);
                    break;
                }
            }
            PlaceTaster();
            foreach (var it in _items) if (it != null) it.Clear();
        }

        /// <summary>28 (K10): tadım yüzü eldeki zarlardan en çok Blank'i olanın ilk Blank'ine (eşitlikte öndeki zar).</summary>
        private void PlaceTaster()
        {
            TasterDie = -1;
            if (_taster == null) return;
            int best = -1, bestBlanks = 0;
            for (int i = 0; i < _count && i < _faces.Count; i++)
            {
                if (_faces[i] == null) continue;
                int blanks = 0;
                for (int s = 0; s < DieFaces.SlotCount; s++)
                {
                    var f = _faces[i].Face(s);
                    if (f == null || f is Data.Faces.BlankFace) blanks++;
                }
                if (blanks > bestBlanks)
                {
                    best = i;
                    bestBlanks = blanks;
                }
            }
            if (best < 0) return;
            for (int s = 0; s < DieFaces.SlotCount; s++)
            {
                var f = _faces[best].Face(s);
                if (f != null && !(f is Data.Faces.BlankFace)) continue;
                _faces[best].SetSlot(s, _taster, 1);
                TasterDie = best;
                if (logThrows) Debug.Log("[DAILY] taster " + _taster.displayName + " on die " + Label(best) + " slot " + s);
                return;
            }
        }

        /// <summary>Atislari iptal eder, tum zarlari hemen ele alir (R tusu, yeniden baslatma).</summary>
        public void ResetToHand()
        {
            CancelDrag();
            _pendingUntil = -1f;
            for (int i = 0; i < _count; i++) ReturnToHand(i);
        }

        private void ReturnToHand(int i) => ReturnToHand(i, config.randomHandOrientation ? RandomCubeRotation() : Quaternion.identity);

        private void ReturnToHand(int i, Quaternion rotation)
        {
            bool flew = _flyStart != null && _flyStart[i] >= 0f;   // 75 (1.9): uçuş bitti → elde basılma
            if (_flyStart != null) EndFlyFx(i);
            if (_squashAt != null) _squashAt[i] = flew ? Time.time : -1f;
            if (_baseScale != null && !flew && _dice[i] != null) _dice[i].transform.localScale = _baseScale[i];
            Unswallow(i);   // 26
            _stolen[i] = false;
            _frozenUntil[i] = -1f;
            _returnAt[i] = -1f;
            _resolvedAt[i] = -1f;
            _waitSince[i] = -1f;
            _holdUntil[i] = -1f;
            _dice[i].Hold(SlotPosition(i), rotation);
            if (_pendingUntil > Time.time && FreezeDie(i, _pendingFreeze)) _pendingUntil = -1f;   // 26
        }

        /// <summary>
        /// 30 (Design Session #30, K3): eldeki zarın verilen yüzü üstte dursun (ilk açılışta A zarında Plasma Blast: kısa çekişte
        /// Steady bu yüzü getirir). Zar elde değilse false.
        /// </summary>
        public bool PoseTopFace(int i, int slot)
        {
            if (i < 0 || i >= _count || slot < 0 || slot >= DieBody.FaceDirs.Length || _dice[i].State != DieState.Held) return false;
            _dice[i].Hold(SlotPosition(i), Quaternion.FromToRotation(DieBody.FaceDirs[slot], Vector3.up));
            if (logThrows) Debug.Log("[THROW] die " + Label(i) + ": slot " + slot + " on top");
            return true;
        }

        /// <summary>Kupun 24 duz durusundan biri: rastgele yuz ustte, rastgele 90 derecelik yon.</summary>
        private static Quaternion RandomCubeRotation()
        {
            Vector3 face = DieBody.FaceDirs[Random.Range(0, DieBody.FaceDirs.Length)];
            Quaternion up = Quaternion.FromToRotation(face, Vector3.up);
            return Quaternion.Euler(0f, 90f * Random.Range(0, 4), 0f) * up;
        }

        private void OnResolved(DieBody die, ThrowReport r)
        {
            int i = IndexOf(die);
            if (i < 0) return;
            if (logThrows)
            {
                var faces = _faces[i];
                string lockTxt = r.LockTime >= 0f ? r.LockTime.ToString("F2") + " s" : "none";
                string face = faces != null ? faces.NameOf(r.TopFace) : r.TopFace.ToString();
                string start = faces != null ? faces.NameOf(r.StartFace) : r.StartFace.ToString();
                Debug.Log(string.Format(
                    "[THROW {0}] {13} power {1:F0}% | land {2:F1} | rest {3:F1} | turns {4:F1} air / {5:F1} ground | lock {6} | resolve {7:F2} s | {8} (start {9}){10}{11}{12}",
                    Label(i), r.Power01 * 100f, r.LandDistance, r.RestDistance, r.TurnsAir, r.TurnsGround,
                    lockTxt, r.ResolveTime, face.ToUpperInvariant(), start,
                    r.Corrected ? " | CORRECTED" : "",
                    r.Forced ? " | timeout" : "",
                    r.FaceChangedAfterLock ? " | !! LOCK ERROR" : "",
                    r.Steady ? "STEADY" : "WILD"));
            }
            _resolvedAt[i] = Time.time;
            _returnAt[i] = Time.time + ReturnDelayOf(i);   // 28: zar başına Recharge
        }
    }
}
