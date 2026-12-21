#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking.PlayerConnection;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace DiceSiege.Utils
{
    /// <summary>
    /// 05 (performans ölçümü, 01.10.2026): yalnız development build'de kurulur. Editör, Profiler'ın oyuncu bağlantısı
    /// üzerinden metin komutu gönderir; bu bileşen görüntü ayarlarını oyun çalışırken açıp kapatır, Claude GPU süresini
    /// Profiler'dan okur. Oyun mantığına dokunmaz. YAYINDAN ÖNCE debug bileşenleriyle birlikte tamamen kaldırılacak.
    ///
    /// Komutlar (boşlukla ayrılmış):
    ///   rs 0.5            render scale
    ///   up Linear|Point|FSR|Auto|STP   büyütme filtresi
    ///   hdr 0|1           HDR
    ///   msaa 1|2|4        MSAA
    ///   post 0|1          kameranın post-processing'i
    ///   go 0|1 yol/ad     sahne nesnesi aç/kapa (yol boşluk içerebilir, sonda)
    ///   layer Ad 0|1      kameranın katman maskesi
    ///   ui 0|1            arayüz (bütün UIDocument kökleri)
    ///   fx 0|1            parçacıklar (FxSystem.ParticlesEnabled)
    ///   cam 0|1           ana kamera
    ///   fps 60            Application.targetFrameRate
    ///   state             durumu döndürür
    /// </summary>
    public sealed class DebugPerfProbe : MonoBehaviour
    {
        public static readonly Guid CommandId = new Guid("6f3c1d2e-8a4b-4c5d-9e7f-0a1b2c3d4e5f");
        public static readonly Guid ReplyId = new Guid("7a4d2e3f-9b5c-4d6e-8f70-1b2c3d4e5f60");

        private Camera _cam;
        private readonly Dictionary<string, GameObject> _objects = new Dictionary<string, GameObject>();
        private bool _uiShown = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Application.isEditor) return;   // editörde gerek yok; yalnız telefondaki development build
            if (FindFirstObjectByType<DebugPerfProbe>() != null) return;
            var go = new GameObject("[DebugPerfProbe]");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugPerfProbe>();
        }

        private void OnEnable() => PlayerConnection.instance.Register(CommandId, OnMessage);
        private void OnDisable() => PlayerConnection.instance.Unregister(CommandId, OnMessage);

        private void OnMessage(MessageEventArgs e)
        {
            string cmd = Encoding.UTF8.GetString(e.data);
            string result;
            try { result = Apply(cmd); }
            catch (Exception ex) { result = "ERR " + ex.Message; }
            Debug.Log("[PERF] " + cmd + " -> " + result);
            PlayerConnection.instance.Send(ReplyId, Encoding.UTF8.GetBytes(cmd + " -> " + result));
        }

        private string Apply(string cmd)
        {
            var p = cmd.Trim().Split(' ');
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_cam == null) _cam = Camera.main;
            switch (p[0])
            {
                case "rs": asset.renderScale = float.Parse(p[1], CultureInfo.InvariantCulture); break;
                case "up": asset.upscalingFilter = (UpscalingFilterSelection)Enum.Parse(typeof(UpscalingFilterSelection), p[1], true); break;
                case "hdr": asset.supportsHDR = p[1] == "1"; break;
                case "msaa": asset.msaaSampleCount = int.Parse(p[1], CultureInfo.InvariantCulture); break;
                case "post": _cam.GetUniversalAdditionalCameraData().renderPostProcessing = p[1] == "1"; break;
                case "go":
                {
                    string path = cmd.Trim().Substring(p[0].Length + 1 + p[1].Length + 1);
                    if (!_objects.TryGetValue(path, out var go) || go == null)
                    {
                        go = GameObject.Find(path);
                        if (go == null) return "not found: " + path;
                        _objects[path] = go;
                    }
                    go.SetActive(p[1] == "1");
                    break;
                }
                case "layer":
                {
                    int layer = LayerMask.NameToLayer(p[1]);
                    if (layer < 0) return "no layer " + p[1];
                    int bit = 1 << layer;
                    _cam.cullingMask = p[2] == "1" ? _cam.cullingMask | bit : _cam.cullingMask & ~bit;
                    break;
                }
                case "ui":
                    _uiShown = p[1] == "1";
                    foreach (var d in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                        if (d.rootVisualElement != null) d.rootVisualElement.style.display = _uiShown ? DisplayStyle.Flex : DisplayStyle.None;
                    break;
                case "fx": DiceSiege.Fx.FxSystem.ParticlesEnabled = p[1] == "1"; break;
                case "cam": _cam.enabled = p[1] == "1"; break;
                case "fps": Application.targetFrameRate = int.Parse(p[1], CultureInfo.InvariantCulture); break;
                case "state": break;
                default: return "unknown command";
            }
            return State(asset);
        }

        private string State(UniversalRenderPipelineAsset asset)
        {
            var acd = _cam != null ? _cam.GetUniversalAdditionalCameraData() : null;
            return "rs=" + asset.renderScale.ToString("0.00", CultureInfo.InvariantCulture)
                + " up=" + asset.upscalingFilter
                + " hdr=" + asset.supportsHDR
                + " msaa=" + asset.msaaSampleCount
                + " post=" + (acd != null && acd.renderPostProcessing)
                + " cam=" + (_cam != null && _cam.enabled)
                + " mask=" + (_cam != null ? _cam.cullingMask : 0)
                + " ui=" + _uiShown
                + " fx=" + DiceSiege.Fx.FxSystem.ParticlesEnabled
                + " fps=" + Application.targetFrameRate
                + " screen=" + Screen.width + "x" + Screen.height;
        }
    }
}
#endif
