using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace DiceSiege.UI
{
    /// <summary>
    /// 69 (Design Session #1, K1–K2, K4): arayüz kartındaki kısa döngü video (oyunun kendi görüntüsünden çekildi, ses yok).
    /// VideoPlayer bir RenderTexture'a çizer, RenderTexture verilen elemanın arka planı olur. Süre durmuşken de akar
    /// (<see cref="VideoTimeUpdateMode.UnscaledGameTime"/>). Video hazır olana kadar eleman koyu kalır; hata olursa video yok sayılır
    /// (kart yine çalışır). Aynı anda tek video: yeni Play eskisini durdurur.
    /// </summary>
    public sealed class CardVideo
    {
        private readonly GameObject _go;
        private readonly VideoPlayer _player;
        private RenderTexture _rt;
        private VisualElement _target;

        /// <summary>Oynayan klip (yoksa null).</summary>
        public VideoClip Clip => _player != null && _player.isPlaying ? _player.clip : null;
        /// <summary>Klibin şu anki zamanı (sn; oynamıyorsa 0).</summary>
        public double Time => _player != null && _player.isPrepared ? _player.time : 0d;
        public bool IsPlaying => _player != null && _player.isPlaying;
        /// <summary>Test: son hata.</summary>
        public string LastError { get; private set; } = "";

        public CardVideo(Transform parent, string name)
        {
            _go = new GameObject(name);
            if (parent != null) _go.transform.SetParent(parent, false);
            _player = _go.AddComponent<VideoPlayer>();
            _player.playOnAwake = false;
            _player.isLooping = true;
            _player.renderMode = VideoRenderMode.RenderTexture;
            _player.audioOutputMode = VideoAudioOutputMode.None;
            _player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            _player.skipOnDrop = true;
            _player.waitForFirstFrame = true;
            _player.errorReceived += OnError;
            _player.prepareCompleted += OnPrepared;
        }

        /// <summary>Klibi elemanın arka planında döngüyle oynatır.</summary>
        public void Play(VideoClip clip, VisualElement target)
        {
            if (_player == null || clip == null || target == null) return;
            Stop();
            _target = target;
            int w = Mathf.Max(16, (int)clip.width), h = Mathf.Max(16, (int)clip.height);
            if (_rt == null || _rt.width != w || _rt.height != h)
            {
                if (_rt != null) { _rt.Release(); Object.Destroy(_rt); }
                _rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "CardVideoRT" };
                _rt.Create();
            }
            ClearRt();
            _player.targetTexture = _rt;
            _player.clip = clip;
            target.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(_rt));
            _player.Prepare();
        }

        /// <summary>Uygulama arka plandan dönünce ya da oynatma durduysa yeniden başlatır (hazırsa).</summary>
        public void Resume()
        {
            if (_player != null && _target != null && _player.isPrepared && !_player.isPlaying) _player.Play();
        }

        public void Stop()
        {
            if (_player == null) return;
            if (_player.isPlaying || _player.isPrepared) _player.Stop();
            if (_target != null) _target.style.backgroundImage = StyleKeyword.Null;
            _target = null;
        }

        public void Dispose()
        {
            Stop();
            if (_rt != null) { _rt.Release(); Object.Destroy(_rt); _rt = null; }
            if (_go != null) Object.Destroy(_go);
        }

        private void OnPrepared(VideoPlayer vp)
        {
            if (_target == null) return;
            vp.Play();
        }

        private void OnError(VideoPlayer vp, string message)
        {
            LastError = message;
            Debug.LogWarning("[UI] card video: " + message);
        }

        private void ClearRt()
        {
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            GL.Clear(true, true, new Color(0.05f, 0.06f, 0.09f, 1f));
            RenderTexture.active = prev;
        }
    }
}
