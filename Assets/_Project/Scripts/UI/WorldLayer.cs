using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 22 (Design Session #22): dünyadaki şeylerin üstündeki yazılar (hasar sayıları, el yuvası harfleri ve eşya çipleri)
    /// için arayüzün en altındaki katman. Ekranlar (HUD şeridi, draft, duraklatma) bunun üstünde çizilir. Konum kameradan
    /// izdüşümle (RuntimePanelUtils.CameraTransformWorldToPanel), HUD'daki uçan pullar gibi. Belge yeniden kurulursa
    /// katman da yeniden eklenir.
    /// </summary>
    public static class WorldLayer
    {
        private const string Name = "world-layer";
        private static VisualElement _layer;
        private static UIDocument _doc;

        /// <summary>Katman (yoksa kurar). Arayüz belgesi yoksa null.</summary>
        public static VisualElement Get()
        {
            if (_layer != null && _layer.panel != null) return _layer;
            if (_doc == null) _doc = Object.FindFirstObjectByType<UIDocument>();
            var root = _doc != null ? _doc.rootVisualElement : null;
            if (root == null) return null;
            _layer = root.Q(Name);
            if (_layer == null)
            {
                _layer = new VisualElement { name = Name, pickingMode = PickingMode.Ignore };
                _layer.AddToClassList("world-layer");
                root.Insert(0, _layer);
            }
            return _layer;
        }

        /// <summary>Dünya noktası → katman koordinatı (sol üst köken). Kamera arkasındaysa false.</summary>
        public static bool ToPanel(Vector3 world, Camera cam, out Vector2 p)
        {
            p = default;
            var layer = Get();
            if (layer == null || layer.panel == null || cam == null) return false;
            if (cam.WorldToViewportPoint(world).z <= 0f) return false;
            p = RuntimePanelUtils.CameraTransformWorldToPanel(layer.panel, world, cam);
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _layer = null;
            _doc = null;
        }
    }
}
