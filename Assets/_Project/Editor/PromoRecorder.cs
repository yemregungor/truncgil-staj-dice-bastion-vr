using System;
using System.IO;
using System.Reflection;
using DiceSiege.Dice;
using DiceSiege.Run;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    /// <summary>
    /// 67: tanıtım videosu çekim yardımcısı (yalnız editör, build'e girmez).
    /// Kayıt: Unity Recorder ile Game view, 1080 × 1920, sabit 60 fps, MP4 (H.264 yüksek ya da BitrateMbps ile özel bit hızı), ses açık.
    /// Çıktı varsayılan olarak <c>Docs/Store/videos/raw/</c> (Temp/ Unity kapanınca silindiği için orası kullanılmaz).
    /// Ek yardımcılar: zarı bir noktaya fırlatma (oyunun kendi atış fiziğiyle), açılan draft'ı kendiliğinden kapatma.
    /// Play modunda, test kaydıyla kullanılır (gerçek progress.json'a dokunulmaz).
    /// </summary>
    public static class PromoRecorder
    {
        public const string DefaultFolder = "Docs/Store/videos/raw";

        /// <summary>70: 0 = Recorder'ın "High" ön ayarı; &gt; 0 = özel bit hızı (Mbps), ör. 24.</summary>
        public static float BitrateMbps = 0f;

        private static RecorderController _controller;
        private static RecorderControllerSettings _settings;

        /// <summary>Son kaydın tam yolu (.mp4).</summary>
        public static string LastOutput { get; private set; }

        public static bool IsRecording
        {
            get { return _controller != null && _controller.IsRecording(); }
        }

        /// <summary>
        /// Kaydı başlatır; <paramref name="seconds"/> kadar kare kaydedip kendisi durur.
        /// Play modunda değilse ya da kayıt sürüyorsa false.
        /// </summary>
        public static bool Begin(string name, float seconds, int fps = 60, int width = 1080, int height = 1920, string folder = null)
        {
            if (!EditorApplication.isPlaying || IsRecording) return false;

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", folder ?? DefaultFolder));
            Directory.CreateDirectory(dir);
            string basePath = Path.Combine(dir, name);

            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = name;
            movie.Enabled = true;
            var enc = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
            };
            if (BitrateMbps > 0f)
            {
                // 70: mağaza / Shorts videosu için sabit yüksek bit hızı (High ön ayarı hızlı sahnelerde bulanıklaşıyordu)
                enc.EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.Custom;
                enc.TargetBitRate = BitrateMbps;
            }
            movie.EncoderSettings = enc;
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = width, OutputHeight = height };
            movie.AudioInputSettings.PreserveAudio = true;
            movie.OutputFile = basePath;

            _settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            _settings.AddRecorderSettings(movie);
            int frames = Mathf.Max(1, Mathf.RoundToInt(seconds * fps));
            _settings.SetRecordModeToFrameInterval(0, frames - 1);
            _settings.FrameRatePlayback = FrameRatePlayback.Constant;
            _settings.FrameRate = fps;
            _settings.CapFrameRate = true;

            _controller = new RecorderController(_settings);
            _controller.PrepareRecording();
            bool ok = _controller.StartRecording();
            LastOutput = basePath + ".mp4";
            return ok;
        }

        /// <summary>Kaydı erken durdurur.</summary>
        public static void End()
        {
            if (_controller != null && _controller.IsRecording()) _controller.StopRecording();
        }

        // ---------------------------------------------------------------- atış

        private static MethodInfo _throw;

        /// <summary>Zarı oyunun kendi atış yoluyla fırlatır (yön yatay, güç 0–1).</summary>
        public static void Throw(DieThrower th, int die, Vector3 dir, float power)
        {
            if (_throw == null)
                _throw = typeof(DieThrower).GetMethod("Throw", BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { typeof(int), typeof(Vector3), typeof(float) }, null);
            _throw.Invoke(th, new object[] { die, dir, power });
        }

        /// <summary>
        /// Zarı yere değeceği nokta <paramref name="target"/>'a en yakın olacak güçle fırlatır
        /// (ThrowGuide.Predict ile 0.05–1 arası aranır). Bulunan gücü döner; zar ya da rehber yoksa −1.
        /// </summary>
        public static float ThrowAt(int die, Vector3 target)
        {
            var th = UnityEngine.Object.FindFirstObjectByType<DieThrower>();
            var guide = UnityEngine.Object.FindFirstObjectByType<ThrowGuide>();
            if (th == null || guide == null || die < 0 || die >= th.Dice.Count) return -1f;

            Vector3 start = th.Dice[die].transform.position;
            Vector3 dir = target - start;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return -1f;
            dir.Normalize();

            float best = 0.5f, bestErr = float.MaxValue;
            for (float p = 0.05f; p <= 1.0001f; p += 0.01f)
            {
                Vector3 contact;
                bool wall;
                if (!guide.Predict(start, th.LaunchVelocity(dir, p), out contact, out wall)) continue;
                contact.y = target.y;
                float err = (contact - target).sqrMagnitude;
                if (err < bestErr) { bestErr = err; best = p; }
            }
            Throw(th, die, dir, best);
            return best;
        }

        // ---------------------------------------------------------------- draft

        private static bool _autoDraft;

        /// <summary>Açılan draft'ı (başlangıç draft'ı dahil) ilk geçerli yerleşimle kapatır; yoksa geçer.</summary>
        public static bool AutoDraft
        {
            get { return _autoDraft; }
            set
            {
                if (_autoDraft == value) return;
                _autoDraft = value;
                if (value) EditorApplication.update += ResolveDraft;
                else EditorApplication.update -= ResolveDraft;
            }
        }

        private static void ResolveDraft()
        {
            if (!EditorApplication.isPlaying) { AutoDraft = false; return; }
            var dc = UnityEngine.Object.FindFirstObjectByType<DraftController>();
            if (dc == null || !dc.IsOpen) return;

            int cards = dc.Offer != null ? dc.Offer.Count : 0;
            int dice = dc.Thrower != null ? dc.Thrower.Count : 0;
            for (int c = 0; c < cards; c++)
                for (int d = 0; d < dice; d++)
                    for (int s = 0; s < 6; s++)
                        if (dc.SetPending(c, d, s) && dc.Confirm()) return;
            if (dc.CanSkip) dc.Skip();
        }
    }
}
