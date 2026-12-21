using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Dice;
using DiceSiege.Enemies;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 75 (2.0, Design Session #3; geliştirici: "tüm efektleri teker teker gördüğüm video kartları … 5 snlik … her efekt için ayrı
    /// … sen onları kodla ayarla"): yalnız editör vitrin çekimi. Bir seviye açıkken (test kaydı, dalgalar durdurulmuş) her çekim:
    /// sahayı temizler, ortaya robot kümesi koyar, A zarının üst yüzüne istenen yüzü koyar, kısa atışla (Steady, yüz korunur)
    /// kümenin önüne atar ve <see cref="PromoRecorder"/> ile 5 sn kaydeder. Özel çekimler: Overdrive (çubuk dolu), Çift (iki zar
    /// aynı yüz), kombo (kalabalık + Fusion Bomb). Kayıt Docs/Store/videos/fx75/ altına (Temp/ Unity kapanınca silinir).
    /// Kullanım (Play, test kaydı): FxShowcase.Prepare(); FxShowcase.Queue("before", ids…) → durum <see cref="Status"/>.
    /// Mağaza build'ine girmez (Editor klasörü).
    /// </summary>
    public static class FxShowcase
    {
        // 6.4 (2.0 mağaza çekimi): klasör ve küme büyüklüğü dışarıdan ayarlanabilir
        public static string Folder = "Docs/Store/videos/fx75";
        public static float ShotSeconds = 5f;
        public static int Width = 720, Height = 1280, Fps = 30;
        /// <summary>6.4: &gt; 0 ise kümedeki robot sayısı (mağaza karesi için kalabalık); 0 = çekime göre 7 / 11.</summary>
        public static int Crowd = 0;

        private class Shot
        {
            public string Name;
            public string Face;
            public string Kind;   // face | overdrive | doubles | combo
        }

        private static readonly Queue<Shot> _queue = new Queue<Shot>();
        private static Shot _cur;
        private static double _t0, _waitHand;
        private static int _step;
        private static string _tag;
        private static Vector3 _target;
        private static readonly List<string> _done = new List<string>();

        public static string Status => _cur != null ? "çekiliyor " + _cur.Name + " (" + _queue.Count + " kaldı)" : _queue.Count > 0 ? "sırada " + _queue.Count : "boş · bitti: " + string.Join(", ", _done.ToArray());
        public static bool Busy => _cur != null || _queue.Count > 0;

        /// <summary>Bütün çekimlerin kimlikleri (sıralı).</summary>
        public static readonly string[] All =
        {
            "Fireball", "ChainLightning", "FrostNova", "Shockwave", "Shield", "Turret", "BombFuse", "Vortex", "Levitate",
            "Eruption", "Twin", "Blessing", "overdrive", "doubles", "combo"
        };

        /// <summary>Seviye sürerken: dalgaları durdurur, sahayı temizler, Çekirdek hasar almaz, botu kapatır.</summary>
        public static string Prepare()
        {
            if (!EditorApplication.isPlaying) return "play değil";
            var waves = Object.FindFirstObjectByType<WaveSpawner>();
            var enemies = Object.FindFirstObjectByType<EnemyManager>();
            if (waves != null) waves.Running = false;
            if (enemies != null) { enemies.DespawnAll(); enemies.SiegeDamageScale = 0f; }
            var bot = Object.FindFirstObjectByType<DiceSiege.Utils.DebugAutoPlayer>();
            if (bot != null) bot.enabled = false;
            PromoRecorder.AutoDraft = true;
            return "hazır";
        }

        public static void Queue(string tag, params string[] ids)
        {
            _tag = tag;
            foreach (var id in (ids == null || ids.Length == 0 ? All : ids))
            {
                string kind = id == "overdrive" || id == "doubles" || id == "combo" ? id : "face";
                _queue.Enqueue(new Shot { Name = tag + "_" + id, Face = kind == "face" ? id : null, Kind = kind });
            }
            _waitHand = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        public static void Cancel()
        {
            _queue.Clear();
            _cur = null;
            PromoRecorder.End();
            EditorApplication.update -= Tick;
        }

        private static FaceConfig FaceById(string id)
        {
            foreach (var g in AssetDatabase.FindAssets("Face_" + id + " t:FaceConfig"))
            {
                var f = AssetDatabase.LoadAssetAtPath<FaceConfig>(AssetDatabase.GUIDToAssetPath(g));
                if (f != null && f.name == "Face_" + id) return f;
            }
            return null;
        }

        private static EnemyConfig Robot(string name)
        {
            foreach (var g in AssetDatabase.FindAssets(name + " t:EnemyConfig"))
            {
                var e = AssetDatabase.LoadAssetAtPath<EnemyConfig>(AssetDatabase.GUIDToAssetPath(g));
                if (e != null && e.name == name) return e;
            }
            return null;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) { Cancel(); return; }
            if (EditorApplication.isPaused) return;
            double now = EditorApplication.timeSinceStartup;
            if (_cur == null)
            {
                if (_queue.Count == 0) { EditorApplication.update -= Tick; return; }
                if (PromoRecorder.IsRecording) return;
                var hand = Object.FindFirstObjectByType<DieThrower>();
                if (hand != null && !hand.AllInHand && now - _waitHand < 8.0) return;   // zarlar ele dönsün (en çok 8 sn)
                _cur = _queue.Dequeue();
                _t0 = now;
                _step = 0;
                Setup(_cur);
                return;
            }
            double t = now - _t0;
            var th = Object.FindFirstObjectByType<DieThrower>();
            switch (_step)
            {
                case 0:
                    if (t < 0.4) return;
                    PromoRecorder.Begin(_cur.Name, ShotSeconds, Fps, Width, Height, Folder);
                    _step = 1;
                    break;
                case 1:
                    if (t < 1.1) return;
                    if (th != null)
                    {
                        PromoRecorder.ThrowAt(0, _target);
                        if (_cur.Kind == "doubles") PromoRecorder.ThrowAt(1, _target + new Vector3(0.9f, 0f, 0.3f));
                    }
                    _step = 2;
                    break;
                case 2:
                    if (t < HoldTime(_cur)) return;
                    ReleaseRobots();   // vuruştan sonra yürümeye başlar
                    _step = 3;
                    break;
                case 3:
                    if (t < ShotSeconds + 0.7 || PromoRecorder.IsRecording) return;
                    _done.Add(_cur.Name);
                    Debug.Log("[SHOWCASE] " + _cur.Name + " -> " + PromoRecorder.LastOutput);
                    _cur = null;
                    _waitHand = now;
                    break;
            }
        }

        private static readonly List<Enemy> _held = new List<Enemy>();

        // robotlar vuruşa kadar yerinde: gecikmeli yüzlerde (bomba fitili, lav kızarması) patlamaya kadar
        private static double HoldTime(Shot s)
        {
            if (s.Kind == "combo" || s.Face == "BombFuse") return 4.4;
            if (s.Face == "Eruption") return 3.2;
            return 2.3;
        }

        private static void ReleaseRobots()
        {
            foreach (var e in _held) if (e != null && e.IsAlive) e.PoseHold = false;
            _held.Clear();
        }

        private static void Setup(Shot s)
        {
            var th = Object.FindFirstObjectByType<DieThrower>();
            var enemies = Object.FindFirstObjectByType<EnemyManager>();
            var effects = Object.FindFirstObjectByType<EffectRunner>();
            var guide = Object.FindFirstObjectByType<ThrowGuide>();
            var od = OverdriveSystem.Main;
            if (effects != null) effects.CancelAll();
            var buffs = Object.FindFirstObjectByType<BuffManager>();
            if (buffs != null) { buffs.ClearField(); buffs.enabled = false; }   // güç alanları ve ipuçları görüntüyü kalabalıklaştırmasın
            if (enemies != null) enemies.DespawnAll();
            if (th == null || enemies == null) return;

            // atış: A zarı, düz ileri, Steady sınırının %85'i (üst yüz korunur); düşeceği nokta kılavuzla
            int dice = th.Dice.Count;
            Vector3 start = th.Dice[0].transform.position;
            float power = th.SteadyLimitOf(0) * 0.85f;
            Vector3 contact = start + new Vector3(0f, 0f, 5f);
            if (guide != null && guide.Predict(start, th.LaunchVelocity(Vector3.forward, power), out var c, out _)) contact = c;
            contact.y = 0f;
            _target = contact;

            // küme: düşeceği noktanın çevresinde, vuruşa kadar yerinde bekler (eğitimdeki gibi PoseHold)
            _held.Clear();
            // karışık küme: çarpma (10 hasar) Infantry'yi tek vuruşta öldürür; elitler yüzün etkisini görünür kılar
            var infantry = Robot("Infantry");
            var elite = Robot("EliteInfantry") ?? infantry;
            int n = Crowd > 0 ? Crowd : s.Kind == "combo" ? 11 : 7;
            for (int i = 0; i < n; i++)
            {
                float a = i * 137.5f * Mathf.Deg2Rad;
                float r = 0.55f * Mathf.Sqrt(i + 0.5f);
                var p = contact + new Vector3(Mathf.Cos(a) * r, 0f, 0.9f + Mathf.Sin(a) * r * 0.8f);
                var e = enemies.SpawnAt(i % 2 == 1 ? elite : infantry, p, 0f);
                if (e != null) { e.PoseHold = true; _held.Add(e); }
            }

            // yüz
            string faceId = s.Kind == "face" ? s.Face : s.Kind == "doubles" ? "Fireball" : s.Kind == "combo" ? "BombFuse" : "Fireball";
            var face = FaceById(faceId);
            for (int d = 0; d < dice && d < 2; d++)
            {
                var df = th.FacesAt(d);
                if (df == null || face == null) continue;
                if (d == 0 || s.Kind == "doubles")
                {
                    df.SetSlot(0, face, 3);
                    th.PoseTopFace(d, 0);
                }
            }
            // Overdrive çubuğu: yalnız Overdrive çekiminde dolu; ötekilerde sıfır (önceki çekimin öldürmeleri doldurmasın)
            if (od != null)
            {
                od.ResetBar();
                if (s.Kind == "overdrive") od.AddFraction(1f, Vector3.zero);
            }
        }
    }
}
