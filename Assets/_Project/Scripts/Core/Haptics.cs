using UnityEngine;

namespace DiceSiege.Core
{
    /// <summary>Titreşim türü (31, K8).</summary>
    public enum HapticKind { Light, Medium, Heavy, Success, Warning }

    /// <summary>
    /// Dokunsal geri bildirim (31, K8): Android'de <c>VibrationEffect</c> (API 26+: süre + şiddet; altında yalnız süre),
    /// editörde ve diğer platformlarda yalnız sayar (test). Aynı anda titreşim yağmuru olmasın diye en az aralık; ağır olan
    /// hafifi bastırır. Ayarlar'da kapatılabilir (<see cref="AudioPrefs.HapticsOn"/>, GDD 11). iOS App Store zamanında.
    /// </summary>
    public static class Haptics
    {
        public static bool Enabled = true;
        /// <summary>Editörde çağrıları günlüğe yaz (test).</summary>
        public static bool LogInEditor;
        /// <summary>İki titreşim arasında en az (sn, gerçek zaman); bu sürede yalnız daha önemli olan (orta > hafif; ağır / başarı / uyarı > orta) geçer.</summary>
        public static float MinInterval = 0.07f;

        private static float _last = -1f;
        private static HapticKind _lastKind;
        /// <summary>Test: tür başına istek sayısı (çalınan).</summary>
        public static readonly int[] Counts = new int[5];

        public static void Play(HapticKind kind)
        {
            if (!Enabled) return;
            float now = Time.unscaledTime;
            // aralık içinde yalnız daha önemli olan geçer (ör. son öldürmenin hafif tıkı zaferin titreşimini yutmasın)
            if (_last >= 0f && now - _last < MinInterval && Rank(kind) <= Rank(_lastKind)) return;
            _last = now;
            _lastKind = kind;
            Counts[(int)kind]++;
#if UNITY_ANDROID && !UNITY_EDITOR
            Android(kind);
#else
            if (LogInEditor) Debug.Log("[HAPTIC] " + kind);
#endif
        }

        private static int Rank(HapticKind k) => k == HapticKind.Light ? 0 : k == HapticKind.Medium ? 1 : 2;

        public static void ResetCounts()
        {
            for (int i = 0; i < Counts.Length; i++) Counts[i] = 0;
            _last = -1f;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject _vibrator;
        private static int _sdk = -1;
        private static bool _failed;

        private static void Android(HapticKind kind)
        {
            if (_failed) return;
            try
            {
                if (_vibrator == null)
                {
                    using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    {
                        var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    }
                    using (var ver = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = ver.GetStatic<int>("SDK_INT");
                    if (_vibrator == null || !_vibrator.Call<bool>("hasVibrator")) { _failed = true; return; }
                }
                // Unity VIBRATE iznini koddaki Handheld.Vibrate çağrısını görünce manifeste ekler; bu dal hiç çalışmaz
                if (_sdk < -1000) Handheld.Vibrate();
                switch (kind)
                {
                    case HapticKind.Light: OneShot(12, 70); break;
                    case HapticKind.Medium: OneShot(22, 150); break;
                    case HapticKind.Heavy: OneShot(40, 255); break;
                    case HapticKind.Success: Wave(new long[] { 0, 18, 70, 28 }, new[] { 0, 120, 0, 220 }); break;
                    case HapticKind.Warning: Wave(new long[] { 0, 45, 60, 45 }, new[] { 0, 255, 0, 255 }); break;
                }
            }
            catch (System.Exception e)
            {
                _failed = true;
                Debug.LogWarning("[HAPTIC] disabled: " + e.Message);
            }
        }

        private static void OneShot(long ms, int amplitude)
        {
            if (_sdk >= 26)
                using (var ve = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var eff = ve.CallStatic<AndroidJavaObject>("createOneShot", ms, amplitude))
                    _vibrator.Call("vibrate", eff);
            else _vibrator.Call("vibrate", ms);
        }

        private static void Wave(long[] timings, int[] amplitudes)
        {
            if (_sdk >= 26)
                using (var ve = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var eff = ve.CallStatic<AndroidJavaObject>("createWaveform", timings, amplitudes, -1))
                    _vibrator.Call("vibrate", eff);
            else _vibrator.Call("vibrate", timings, -1);
        }
#endif
    }
}
