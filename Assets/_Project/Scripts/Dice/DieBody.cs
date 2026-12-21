using System;
using DiceSiege.Combat;
using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Dice
{
    public enum DieState { Held, Flying, Correcting, Settled }

    /// <summary>31 (ses): zarın çarpma türü.</summary>
    public enum DieImpact { Ground, Side, Roll }

    /// <summary>Tek bir atisin olcum raporu.</summary>
    public struct ThrowReport
    {
        public float Power01;
        public float LandDistance;
        public float RestDistance;
        public float TurnsAir;
        public float TurnsGround;
        /// <summary>Fizik tabanli kilit ani (sn). Kilitlenmediyse -1.</summary>
        public float LockTime;
        /// <summary>Ust yuzun son degistigi an (sn). Olcum icin gercek deger.</summary>
        public float FinalFaceChangeTime;
        /// <summary>Sonucun kesinlestigi an (sn).</summary>
        public float ResolveTime;
        public bool Forced;
        public bool Corrected;
        /// <summary>Kilitten SONRA yuz degistiyse true. Hic olmamali.</summary>
        public bool FaceChangedAfterLock;
        /// <summary>Atis aninda ustte duran yuz.</summary>
        public int StartFace;
        public int TopFace;
        public Vector3 Position;
        /// <summary>15: Steady atis (zar duz kaydi, ust yuz korundu).</summary>
        public bool Steady;
    }

    /// <summary>
    /// Zarin durumu, atis olcumleri, fizik tabanli sonuc kilidi, durma yardimi ve yamuk duzeltme.
    /// Zaman Time.time yerine fizik adimlarindan birikir: elle adimlanan testlerde de dogru calisir.
    /// 15 (Design Session #13): Steady atista ucus boyunca yatay donus sifirlanir ve atistaki ust yuz yukarida tutulur
    /// (zar duz kayar, yalniz dikey eksende doner): eldeki yuz kesin gelir. Wild atis degismedi.
    /// 10: ilk yere degisten kilide kadar zemin sonumu (yuvarlanma kisa, nisan anlamli); Sticky buff'ta daha guclusu.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class DieBody : MonoBehaviour
    {
        /// <summary>Yerel yuz yonleri. Sira: sag, sol, ust, alt, ileri, geri. Indeks = yuz slotu.</summary>
        public static readonly Vector3[] FaceDirs =
        {
            Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back
        };

        // Tek fizik adiminda yercekimi disinda bu kadar hiz degisimi = bir yuzeye carpti.
        // Carpisma bildirimi yerine bu kullaniliyor: ContinuousSpeculative hizli donen
        // zarda temas olmadan 'hayalet' bildirim uretebiliyor, sekerken gercek temasi kacirabiliyor.
        private const float ImpactDeltaV = 1.0f;
        // 31: çarpma sesi için en az hız değişimi (m/sn)
        private const float ImpactSoundDeltaV = 0.9f;
        private static readonly Collider[] OverlapBuffer = new Collider[8];

        [SerializeField] private DieConfig config;

        public DieState State { get; private set; } = DieState.Held;
        public Rigidbody Body { get; private set; }
        public DieConfig Config => config;
        public ThrowReport LastReport { get; private set; }

        /// <summary>Sonuc fiziksel olarak kesinlesti. Zar hala kayiyor olabilir.</summary>
        public event Action<DieBody, int> Locked;
        /// <summary>Zar durdu, duz yatiyor, sonuc kesin.</summary>
        public event Action<DieBody, ThrowReport> Resolved;
        /// <summary>Zar elden cikti (her atista bir kez).</summary>
        public event Action<DieBody> Launched;
        /// <summary>Zar ele alindi (donus, yeniden baslatma; 09: buff sifirlanir).</summary>
        public event Action<DieBody> Held;
        /// <summary>25: zar puskuren lav bacasindan firladi.</summary>
        public event Action<DieBody, LavaVent> VentLaunched;
        /// <summary>25: bu atista bacadan kac kez firladi (test).</summary>
        public int VentLaunches { get; private set; }

        /// <summary>
        /// 31 (ses): uçuşta bir çarpma (hız değişimi m/sn, tür). Yere / yana değme fizik adımındaki beklenmedik hız değişiminden;
        /// yerde takla atarken üst yüzün her değişimi de bir "yuvarlanma" çarpması (Wild tıkırtısı). Zar başına en az 50 ms arayla.
        /// </summary>
        public event Action<DieBody, float, DieImpact> Impacted;
        /// <summary>31 (ses): iki zar çarpıştı (yalnız birinden; göreli hız m/sn).</summary>
        public event Action<DieBody, DieBody, float> DieContact;
        /// <summary>31: atışın gücü (0–1).</summary>
        public float Power => _power;
        /// <summary>31: uçuşta ve yere değmiş (kayıyor / yuvarlanıyor).</summary>
        public bool Grounded => State == DieState.Flying && _landed;


        private Collider _col;
        private Vector3[] _hull;
        private float _flatHeight;
        private float _edgeHeight;
        private float _baseLinearDamping;
        private float _baseAngularDamping;

        private Vector3 _origin;
        private float _power;
        private float _age;
        private bool _landed;
        private float _landDistance;
        private Vector3 _prevVelocity;
        private float _radAir, _radGround;
        private int _lastFace;
        private float _lastFaceChange;
        private int _stableFrames;
        private bool _locked;
        private int _lockFrames;
        private float _lockTime;
        private int _lockFace;
        private bool _faceChangedAfterLock;
        private bool _forced;
        private bool _announced;
        private int _startFace;
        // 10: Sticky buff (bu atista zar yere degince hemen durur)
        private bool _stick;
        private float _stickLinear, _stickAngular;
        // 15: Steady atis (ucusta duz tutulur, bu yerel yon yukarida kalir)
        private bool _steady;
        // 25: zemin yuzeyi (buz yamasi vb.): sonum ve surtunme
        private SurfaceZone _surface;
        private PhysicsMaterial _baseMaterial, _surfaceMat;
        private float _surfaceMatFriction = -1f;
        private Vector3 _steadyUpLocal = Vector3.up;
        // 25 (Volcanic World): son fırlatan baca ve püskürmesi (bir zar aynı püskürmede bir kez fırlar)
        private LavaVent _ventLast;
        private int _ventLastId = -1;
        // 25 (Storm Giant): son fizik adımında uygulanan rüzgâr ivmesi (yere değme tespiti hesaba katar)
        private Vector3 _windLast;
        // 31: son çarpma sesinin zamanı (bu atışta, _age)
        private float _lastImpact = -1f;


        private int _corrStage;
        private float _baseMass;
        private float _corrTimer;
        private Quaternion _snapFromRot, _snapToRot;
        private Vector3 _snapFromPos, _snapToPos;

        /// <summary>Sonuc fiziksel olarak kilitlendi (bu atista).</summary>
        public bool IsLocked => _locked && State != DieState.Held;

        /// <summary>15: bu atis Steady (zar duz kayiyor, atistaki ust yuz gelecek).</summary>
        public bool IsSteady => _steady && State != DieState.Held;

        /// <summary>Duz yatarken merkezin zemine yuksekligi.</summary>
        public float FlatHeight => _flatHeight;
        /// <summary>25: zarin su an uzerinde oldugu yuzey alani (yoksa null).</summary>
        public SurfaceZone Surface => _surface;
        /// <summary>Yuz degistirmek icin asilmasi gereken enerji engeli (J).</summary>
        public float TipEnergy => Body.mass * Physics.gravity.magnitude * (_edgeHeight - _flatHeight);

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            _col = GetComponent<Collider>();
            _baseMaterial = _col != null ? _col.sharedMaterial : null;
            _baseLinearDamping = Body.linearDamping;
            _baseAngularDamping = Body.angularDamping;
            _baseMass = Body.mass;
            CacheHull();
            if (config == null) Debug.LogError("[DieBody] DieConfig is not assigned", this);
        }

        private void CacheHull()
        {
            Vector3 s = transform.lossyScale;
            var mc = _col as MeshCollider;
            if (mc != null && mc.sharedMesh != null)
            {
                var v = mc.sharedMesh.vertices;
                _hull = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++) _hull[i] = Vector3.Scale(v[i], s);
            }
            else
            {
                Vector3 e = Vector3.Scale(_col is BoxCollider b ? b.size * 0.5f : Vector3.one * 0.5f, s);
                _hull = new Vector3[8];
                for (int i = 0; i < 8; i++)
                    _hull[i] = new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            }
            _flatHeight = Support(Vector3.up);
            _edgeHeight = Support(new Vector3(1f, 1f, 0f).normalized);
        }

        private float Support(Vector3 localDir)
        {
            float m = float.MinValue;
            for (int i = 0; i < _hull.Length; i++)
            {
                float d = Vector3.Dot(_hull[i], localDir);
                if (d > m) m = d;
            }
            return m;
        }

        // ------------------------------------------------------------------ durum gecisleri

        /// <summary>Zari elde tutar: kinematik, verilen pozisyonda.</summary>
        public void Hold(Vector3 position, Quaternion rotation)
        {
            State = DieState.Held;
            _steady = false;
            ClearSurface();
            RestoreDamping();
            Body.mass = _baseMass;
            // eldeki zar baska zarlara carpmaz: kinematik govde ucan zari iterdi (06)
            Body.excludeLayers = 1 << gameObject.layer;
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.isKinematic = true;
            Body.detectCollisions = true;   // 26: yutulan zar (Park) çarpışmıyordu
            Body.position = position;
            Body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            Held?.Invoke(this);
        }

        /// <summary>
        /// 26 (Cinder Colossus yutar): zarın fiziği durur: kinematik, çarpışmaz, durum Settled (sonucu zaten açıklandı; hâlâ
        /// yuvarlanıyor ya da düzeltiliyor olabilir, tik'leri biter). Ele dönüş (Hold) çarpışmayı geri açar.
        /// 26 (The Gambler çalar): eldeki zar da park edilir (elde değil sayılır, seçilemez).
        /// İlk sürümde DieThrower gövdeyi doğrudan kinematik yapıyordu: yuvarlanan zarın tik'i hız yazıyordu (Unity uyarısı) ve
        /// düzeltmenin sonu gövdeyi yeniden kinematik olmayan yapıyordu.
        /// </summary>
        public void Park()
        {
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.isKinematic = true;
            Body.detectCollisions = false;
            State = DieState.Settled;
            ClearSurface();
            RestoreDamping();
        }

        /// <summary>
        /// Zari atar. steady (15): ucus boyunca duz tutulur, atistaki ust yuz yukarida kalir; angularVelocity'nin
        /// yalniz dikey bileseni kullanilir.
        /// </summary>
        public void Launch(Vector3 velocity, Vector3 angularVelocity, float power01, bool steady = false)
        {
            _origin = Body.position;
            _power = power01;
            _age = 0f;
            _landed = false;
            _landDistance = 0f;
            _radAir = _radGround = 0f;
            _lastFace = TopFace(out _);
            _startFace = _lastFace;
            _steady = steady;
            _steadyUpLocal = FaceDirs[_startFace];
            if (steady) angularVelocity = new Vector3(0f, angularVelocity.y, 0f);

            _lastFaceChange = 0f;
            _stableFrames = 0;
            _locked = false;
            _lockFrames = 0;
            _lockTime = -1f;
            _lockFace = -1;
            _faceChangedAfterLock = false;
            _forced = false;
            _announced = false;
            _stick = false;
            _ventLast = null;
            _ventLastId = -1;
            VentLaunches = 0;
            _windLast = Vector3.zero;
            _lastImpact = -1f;

            ClearSurface();
            RestoreDamping();
            Body.mass = _baseMass;
            Body.excludeLayers = 0;
            Body.isKinematic = false;
            Body.maxAngularVelocity = 50f;
            Body.linearVelocity = velocity;
            Body.angularVelocity = angularVelocity;
            _prevVelocity = velocity;
            State = DieState.Flying;
            Launched?.Invoke(this);

        }

        // 31 (ses): zar ↔ zar çarpışması. Sonuç / iniş tespiti bunu kullanmaz (hayalet temas olabilir); yalnız ses.
        private void OnCollisionEnter(Collision c)
        {
            if (State != DieState.Flying || c.rigidbody == null) return;
            var other = c.rigidbody.GetComponent<DieBody>();
            if (other == null || other.GetInstanceID() < GetInstanceID()) return;   // çiftten yalnız biri bildirir
            DieContact?.Invoke(this, other, c.relativeVelocity.magnitude);
        }

        private void FixedUpdate()
        {
            if (State == DieState.Flying) TickFlying(Time.fixedDeltaTime);
            else if (State == DieState.Correcting) TickCorrecting(Time.fixedDeltaTime);
        }

        // ------------------------------------------------------------------ ucus

        private void TickFlying(float dt)
        {
            _age += dt;
            UpdateSurface();
            if (LavaVent.Count > 0 && !_locked) TryVentLaunch();
            if (_steady) KeepLevel();
            Vector3 v = Body.linearVelocity;
            Vector3 w = Body.angularVelocity;
            // 25 (Storm Giant): rüzgâr koridorundaki, sonucu henüz kesinleşmemiş zar rüzgâr yönünde ivmelenir (havada tam,
            // yere yakın az; WindLane). Kilitlenen zar etkilenmez (açıklanan sonuç değişmesin).
            Vector3 windPrev = _windLast;
            _windLast = Vector3.zero;
            if (WindLane.Count > 0 && !_locked)
            {
                Vector3 p = Body.position;
                Vector3 wind = WindLane.AccelAt(p, p.y < _flatHeight + 0.25f);
                if (wind.sqrMagnitude > 1e-6f)
                {
                    Body.AddForce(wind, ForceMode.Acceleration);
                    _windLast = wind;
                }
            }

            Vector3 dv = v - (_prevVelocity + (Physics.gravity + windPrev) * dt);
            float dvm = dv.magnitude;
            if (!_landed && dvm > ImpactDeltaV)
            {
                _landed = true;
                _landDistance = FlatDistance(_origin, Body.position);
                if (!_locked) ApplyGroundDamping();
            }
            // 31 (ses): çarpma. Yere: yukarı doğru hız değişimi (sekme). Yana: yatay hızın yön değiştirmesi ya da tersine dönmesi
            // (duvar / engel / zar). Sönüm ve sürtünme yalnız hızı azaltır (hıza ters, küçük): çarpma sayılmaz.
            if (_age - _lastImpact > 0.05f)
            {
                Vector3 hv = new Vector3(_prevVelocity.x, 0f, _prevVelocity.z);
                Vector3 hdv = new Vector3(dv.x, 0f, dv.z);
                float hs = hv.magnitude;
                Vector3 hn = hs > 0.01f ? hv / hs : Vector3.zero;
                float along = Vector3.Dot(hdv, hn);
                float perp = (hdv - along * hn).magnitude;
                bool ground = dv.y > ImpactSoundDeltaV;
                bool side = perp > 1.5f || along < -2f;
                if (ground || side)
                {
                    _lastImpact = _age;
                    Impacted?.Invoke(this, ground ? Mathf.Max(dv.y, perp) : Mathf.Max(perp, -along), ground ? DieImpact.Ground : DieImpact.Side);
                }
            }
            _prevVelocity = v;

            float rad = w.magnitude * dt;
            if (_landed) _radGround += rad; else _radAir += rad;

            int face = TopFace(out float topDot);
            if (face != _lastFace)
            {
                _lastFace = face;
                _lastFaceChange = _age;
                // 31 (ses): yerde takla: her yeni üst yüz bir tık (Wild tıkırtısı; Steady düz kaydığı için yüz değişmez)
                if (_landed && !_steady && _age - _lastImpact > 0.05f)
                {
                    _lastImpact = _age;
                    Impacted?.Invoke(this, Mathf.Min(6f, w.magnitude * 0.35f), DieImpact.Roll);
                }
            }

            if (!_locked)
            {
                if (CanLock(topDot, v, w))
                {
                    if (++_lockFrames >= config.lockFramesNeeded) EngageLock(face);
                }
                else _lockFrames = 0;
            }
            else if (face != _lockFace)
            {
                _faceChangedAfterLock = true;
            }

            // Sonuc kesinlestiyse, secilen ana gore oyuncuya ACIKLA. Zar izlenmeye devam eder:
            // fiziksel olarak durunca yamuksa duzeltilir. Duzeltme en yakin yuzu yukari cevirdigi
            // icin aciklanan yuzu degistirmez.
            if (_locked && !_announced && config.resolveMode != ResolveMode.AtRest)
            {
                bool ready = config.resolveMode == ResolveMode.AtLock || topDot >= config.cockedDot;
                if (ready) Announce(false);
            }

            bool slow = HorizontalSpeed(v) < config.linearStopThreshold && w.magnitude < config.angularStopThreshold;
            _stableFrames = slow ? _stableFrames + 1 : 0;
            bool stable = _stableFrames >= config.stableFramesNeeded;
            if (!stable && _age < config.hardTimeout) return;

            _forced = !stable;
            if (topDot >= config.cockedDot) Finish(false);
            else BeginCorrection();
        }

        /// <summary>
        /// 25 (Volcanic World): zemine yakin, sonucu henuz kesinlesmemis zar puskuren bir bacanin ustundeyse havaya firlar,
        /// gittigi yone biraz hizlanir ve rastgele doner (yeniden yuvarlanir). Steady'nin "ust yuz gelir" guvencesi bozulur.
        /// Kilitlenmis zar firlamaz (aciklanan sonuc degismesin). Yere ilk degis ve kilit sayaclari sifirlanir: yeni inisle
        /// zemin sonumu yeniden uygulanir.
        /// </summary>
        private void TryVentLaunch()
        {
            Vector3 p = Body.position;
            if (p.y > _flatHeight + 0.35f) return;
            var vent = LavaVent.EruptingAt(p);
            if (vent == null || (vent == _ventLast && vent.EruptionId == _ventLastId)) return;
            _ventLast = vent;
            _ventLastId = vent.EruptionId;
            _steady = false;
            _stick = false;
            _landed = false;
            _lockFrames = 0;
            _stableFrames = 0;
            RestoreDamping();
            Vector3 v = Body.linearVelocity;
            var h = new Vector3(v.x, 0f, v.z);
            Vector3 dir;
            if (h.sqrMagnitude > 0.01f) dir = h.normalized;
            else
            {
                Vector2 r = UnityEngine.Random.insideUnitCircle.normalized;
                dir = new Vector3(r.x, 0f, r.y);
            }
            Body.linearVelocity = h * vent.KeepHorizontal + dir * vent.LaunchForward + Vector3.up * vent.LaunchUp;
            Body.angularVelocity = UnityEngine.Random.onUnitSphere * vent.LaunchSpin;
            _prevVelocity = Body.linearVelocity;
            VentLaunches++;
            VentLaunched?.Invoke(this, vent);
        }

        /// <summary>
        /// 15: Steady atista zari duz tutar: yatay donusu sifirlar, atistaki ust yuzu yukari cevirir (her fizik adiminda
        /// kucuk bir duzeltme; carpisma ve sekmede de). Dikey eksendeki donus serbest.
        /// </summary>
        private void KeepLevel()
        {
            Vector3 w = Body.angularVelocity;
            Body.angularVelocity = new Vector3(0f, w.y, 0f);
            Vector3 up = Body.rotation * _steadyUpLocal;
            if (Vector3.Dot(up, Vector3.up) < 0.99999f) Body.rotation = Quaternion.FromToRotation(up, Vector3.up) * Body.rotation;
        }

        /// <summary>
        /// Zar fiziksel olarak yuz degistirebilir mi? Devrilmek icin agirlik merkezini
        /// su anki yuksekliginden kenar ustu yuksekligine kaldirmasi gerekir. Toplam enerjisi
        /// bu engelin bir kesrinden azsa sonuc kesindir.
        /// </summary>
        private bool CanLock(float topDot, Vector3 v, Vector3 w)
        {
            if (topDot < config.lockFlatDot) return false;
            float g = Physics.gravity.magnitude;
            if (g < 0.01f) return false;

            Vector3 downLocal = Quaternion.Inverse(Body.rotation) * Vector3.down;
            float currentHeight = Support(downLocal);
            float barrier = _edgeHeight - currentHeight;
            if (barrier <= 0f) return false;

            var ps = gameObject.scene.GetPhysicsScene();
            if (!ps.Raycast(Body.position, Vector3.down, out RaycastHit hit,
                    currentHeight + config.groundGapTolerance + 0.5f, config.groundMask, QueryTriggerInteraction.Ignore))
                return false;
            float gap = hit.distance - currentHeight;
            if (gap > config.groundGapTolerance) return false;

            float m = Body.mass;
            Vector3 wTip = w - Vector3.up * Vector3.Dot(w, Vector3.up);   // dikey eksende donus devirmez
            Vector3 it = Body.inertiaTensor;
            float inertia = (it.x + it.y + it.z) / 3f;
            float energy = 0.5f * m * v.sqrMagnitude
                         + 0.5f * inertia * wTip.sqrMagnitude
                         + m * g * Mathf.Max(0f, gap);
            return energy < config.lockEnergyFraction * m * g * barrier;
        }

        private void EngageLock(int face)
        {
            _locked = true;
            _lockTime = _age;
            _lockFace = face;
            // 06: kilitli zar agirlasir. Baska bir zarin carpmasi onu devirecek enerjiyi tasiyamaz;
            // kendi hareketi degismez (yercekimi, surtunme ve sonum kutleden bagimsiz).
            Body.mass = _baseMass * Mathf.Max(1f, config.lockedMassMultiplier);
            if (config.settleAssist)
            {
                Body.linearDamping = config.assistLinearDamping;
                Body.angularDamping = config.assistAngularDamping;
            }
            Locked?.Invoke(this, face);
        }

        // ------------------------------------------------------------------ yamuk duzeltme

        private void BeginCorrection()
        {
            State = DieState.Correcting;
            _corrStage = 1;
            _corrTimer = 0f;
            _stableFrames = 0;
            ClearSurface();
            RestoreDamping();

            int face = TopFace(out _);
            Vector3 faceWorld = Body.rotation * FaceDirs[face];
            Vector3 axis = Vector3.Cross(faceWorld, Vector3.up);   // faceWorld'u yukariya ceviren eksen
            float angle = Vector3.Angle(faceWorld, Vector3.up) * Mathf.Deg2Rad;
            if (axis.sqrMagnitude > 1e-6f) Body.angularVelocity = axis.normalized * angle * config.nudgeStrength;
            Body.AddForce(Vector3.up * config.nudgeLift, ForceMode.VelocityChange);
        }

        private void TickCorrecting(float dt)
        {
            _age += dt;
            _corrTimer += dt;

            if (_corrStage == 1)
            {
                TopFace(out float dot);
                bool slow = HorizontalSpeed(Body.linearVelocity) < config.linearStopThreshold
                            && Body.angularVelocity.magnitude < config.angularStopThreshold;
                _stableFrames = slow ? _stableFrames + 1 : 0;
                if (dot >= config.cockedDot && _stableFrames >= config.stableFramesNeeded) { Finish(true); return; }
                if (_corrTimer < config.nudgeWindow) return;
                BeginSnap();
                return;
            }

            float t = Mathf.Clamp01(_corrTimer / Mathf.Max(0.01f, config.snapDuration));
            float s = t * t * (3f - 2f * t);
            Body.MoveRotation(Quaternion.Slerp(_snapFromRot, _snapToRot, s));
            Body.MovePosition(Vector3.Lerp(_snapFromPos, _snapToPos, s));
            if (t < 1f) return;

            Body.position = _snapToPos;
            Body.rotation = _snapToRot;
            transform.SetPositionAndRotation(_snapToPos, _snapToRot);
            Depenetrate();
            Body.isKinematic = false;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Finish(true);
        }

        private void BeginSnap()
        {
            _corrStage = 2;
            _corrTimer = 0f;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Body.isKinematic = true;

            int face = TopFace(out _);
            _snapFromRot = Body.rotation;
            _snapFromPos = Body.position;
            Vector3 faceWorld = Body.rotation * FaceDirs[face];
            _snapToRot = Quaternion.FromToRotation(faceWorld, Vector3.up) * Body.rotation;
            _snapToPos = _snapFromPos;

            // isin zarin icinden basliyor: zarin kendi collider'ina carpmaz
            var ps = gameObject.scene.GetPhysicsScene();
            if (ps.Raycast(Body.position, Vector3.down, out RaycastHit hit, 10f, config.groundMask, QueryTriggerInteraction.Ignore))
                _snapToPos.y = hit.point.y + _flatHeight;
        }

        // ------------------------------------------------------------------ zar - zar (06)

        /// <summary>
        /// Zar kendi basina duz yere oturmus mu: dik ve altinda (baska zar degil) zemin var.
        /// Degilse bir seye (baska zara) yaslaniyor ya da ustunde duruyor demektir (06).
        /// </summary>
        public bool IsGroundedFlat()
        {
            TopFace(out float dot);
            if (dot < config.cockedDot) return false;
            int mask = config.groundMask & ~(1 << gameObject.layer);
            var ps = gameObject.scene.GetPhysicsScene();
            if (!ps.Raycast(Body.position, Vector3.down, out RaycastHit hit, _flatHeight + 0.5f, mask, QueryTriggerInteraction.Ignore))
                return false;
            return hit.distance - _flatHeight <= config.groundGapTolerance + 0.02f;
        }


        /// <summary>Duzeltme sonrasi duvara/cisme gomulduyse disari iter.</summary>
        private void Depenetrate()
        {
            var ps = gameObject.scene.GetPhysicsScene();
            Vector3 pos = Body.position;
            Quaternion rot = Body.rotation;
            Vector3 half = Vector3.one * _flatHeight;
            for (int iter = 0; iter < 3; iter++)
            {
                int n = ps.OverlapBox(pos, half, OverlapBuffer, rot, config.groundMask, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < n; i++)
                {
                    var c = OverlapBuffer[i];
                    if (c == null || c == _col) continue;
                    if (Physics.ComputePenetration(_col, pos, rot, c, c.transform.position, c.transform.rotation,
                            out Vector3 dir, out float dist))
                    {
                        pos += dir * (dist + 0.002f);
                        moved = true;
                    }
                }
                if (!moved) break;
            }
            Body.position = pos;
            transform.position = pos;
        }

        // ------------------------------------------------------------------ sonuc

        /// <summary>Zarin fiziksel yerlesmesi bitti. Sonuc henuz aciklanmadiysa simdi aciklanir.</summary>
        private void Finish(bool corrected)
        {
            State = DieState.Settled;
            ClearSurface();
            RestoreDamping();
            if (!_announced) Announce(corrected);
        }

        /// <summary>Sonucu oyuna aciklar (bir kez). Zar hala yerlesiyor olabilir.</summary>
        private void Announce(bool corrected)
        {
            if (_announced) return;
            _announced = true;
            int face = TopFace(out _);
            var report = new ThrowReport
            {
                Power01 = _power,
                LandDistance = _landed ? _landDistance : FlatDistance(_origin, Body.position),
                RestDistance = FlatDistance(_origin, Body.position),
                TurnsAir = _radAir / (2f * Mathf.PI),
                TurnsGround = _radGround / (2f * Mathf.PI),
                LockTime = _lockTime,
                FinalFaceChangeTime = _lastFaceChange,
                ResolveTime = _age,
                Forced = _forced,
                Corrected = corrected,
                FaceChangedAfterLock = _faceChangedAfterLock,
                StartFace = _startFace,
                TopFace = face,
                Position = Body.position,
                Steady = _steady
            };
            LastReport = report;
            Resolved?.Invoke(this, report);
        }

        // ------------------------------------------------------------------ yardimcilar

        /// <summary>Su an yukari bakan yuz ve ne kadar duz oldugu (dot, 1 = tam duz).</summary>
        public int TopFace(out float dot)
        {
            var rot = Body != null ? Body.rotation : transform.rotation;
            int best = 0;
            float bestDot = -2f;
            for (int i = 0; i < FaceDirs.Length; i++)
            {
                float d = Vector3.Dot(rot * FaceDirs[i], Vector3.up);
                if (d > bestDot) { bestDot = d; best = i; }
            }
            dot = bestDot;
            return best;
        }

        public int TopFaceIndex() => TopFace(out _);

        /// <summary>
        /// 10: ilk yere degisten kilide kadar zemin sonumu (yuvarlanmayi kisaltir, Design Session #9).
        /// Sticky alindiysa daha guclusu. Kilitte durma yardimi, duzeltmede taban deger devralir.
        /// </summary>
        private void ApplyGroundDamping()
        {
            float lin = config.groundLinearDamping, ang = config.groundAngularDamping;
            if (_surface != null)
            {
                lin *= _surface.DieDamping;
                ang *= _surface.DieAngularDamping;
            }
            if (_stick)
            {
                lin = Mathf.Max(lin, _stickLinear);
                ang = Mathf.Max(ang, _stickAngular);
            }
            Body.linearDamping = Mathf.Max(_baseLinearDamping, lin);
            Body.angularDamping = Mathf.Max(_baseAngularDamping, ang);
        }

        /// <summary>
        /// 10 (Sticky buff): bu atista zar yere degince (degmisse hemen) cok guclu sonumle oldugu yerde durur.
        /// Sonuc kilitlendiyse etkisiz. Yeni atista sifirlanir.
        /// </summary>
        public void Stick(float linearDamping, float angularDamping)
        {
            if (State != DieState.Flying) return;
            _stick = true;
            _stickLinear = linearDamping;
            _stickAngular = angularDamping;
            if (_landed && !_locked) ApplyGroundDamping();
        }

        /// <summary>Ayarlari degistirir (10: gecici eski / yeni fizik karsilastirmasi). Null yok sayilir.</summary>
        public void SetConfig(DieConfig c)
        {
            if (c != null) config = c;
        }

        // ------------------------------------------------------------------ 25: zemin yuzeyi

        /// <summary>
        /// Zarin altindaki yuzey alanini okur (SurfaceZone, fizik sorgusu yok). Degisince surtunmeyi (yuzeyin malzemesi,
        /// Minimum birlesim) ve yere degdiyse yer sonumunu gunceller.
        /// </summary>
        private void UpdateSurface()
        {
            var z = SurfaceZone.Count > 0 ? SurfaceZone.At(Body.position) : null;
            if (z == _surface) return;
            _surface = z;
            if (_col != null) _col.sharedMaterial = z != null ? SurfaceMaterial(z) : _baseMaterial;
            if (_landed) ApplyGroundDamping();
        }

        private void ClearSurface()
        {
            if (_surface == null) return;
            _surface = null;
            if (_col != null) _col.sharedMaterial = _baseMaterial;
        }

        private PhysicsMaterial SurfaceMaterial(SurfaceZone z)
        {
            if (_surfaceMat == null)
            {
                _surfaceMat = new PhysicsMaterial("DieSurface")
                {
                    bounciness = _baseMaterial != null ? _baseMaterial.bounciness : 0.3f,
                    bounceCombine = _baseMaterial != null ? _baseMaterial.bounceCombine : PhysicsMaterialCombine.Maximum,
                    frictionCombine = PhysicsMaterialCombine.Minimum
                };
            }
            if (!Mathf.Approximately(_surfaceMatFriction, z.DieFriction))
            {
                _surfaceMat.dynamicFriction = z.DieFriction;
                _surfaceMat.staticFriction = z.DieFriction;
                _surfaceMatFriction = z.DieFriction;
            }
            return _surfaceMat;
        }

        private void RestoreDamping()
        {
            if (Body == null) return;
            Body.linearDamping = _baseLinearDamping;
            Body.angularDamping = _baseAngularDamping;
        }

        // Dikey hiz 3x yercekiminde temas cozucunun gurultusunu tasir (~0.1 m/s). Gercek
        // sallanma zaten acisal hizda gorunur; bu yuzden durma kontrolu yatay hizla yapilir.
        private static float HorizontalSpeed(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
