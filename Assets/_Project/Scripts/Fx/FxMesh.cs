using System.Collections.Generic;
using UnityEngine;

namespace DiceSiege.Fx
{
    /// <summary>
    /// 22 (Design Session #22, K1 "A · Engine projeksiyonu"): sahadaki düz, sert kenarlı ışık şekillerinin ağ kurucusu
    /// (el yuvası pad'i, kılavuz, efekt halkaları). Çizgiler şerit olarak kurulur, uv.y 0 / 1 kenar: T_Fx_Line dokusu
    /// (M_FxLine) kenarı 1–2 piksel yumuşatır; dolgular v = 0.5'i (dolu) örnekler. Renkler Linear renk uzayına çevrilir
    /// (Mesh.colors dönüştürülmez; çevrilmezse soluk görünür).
    /// </summary>
    public sealed class FxMesh
    {
        public readonly List<Vector3> V = new List<Vector3>(256);
        public readonly List<Color> C = new List<Color>(256);
        public readonly List<Vector2> UV = new List<Vector2>(256);
        public readonly List<int> T = new List<int>(768);

        public int Count => V.Count;

        public void Clear() { V.Clear(); C.Clear(); UV.Clear(); T.Clear(); }

        /// <summary>sRGB rengi köşe rengi olarak (Linear projede doğrusal), verilen alfa ile.</summary>
        public static Color Lin(Color c, float a)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.linear;
            c.a = a;
            return c;
        }

        /// <summary>Dışbükey çokgen dolgusu (ağırlık merkezinden yelpaze).</summary>
        public void Fill(IList<Vector3> poly, Color linColor)
        {
            int n = poly.Count;
            Vector3 c = Vector3.zero;
            for (int i = 0; i < n; i++) c += poly[i];
            c /= n;
            int center = V.Count;
            Add(c, linColor, 0.5f);
            int ring = V.Count;
            for (int i = 0; i < n; i++) Add(poly[i], linColor, 0.5f);
            for (int i = 0; i < n; i++) Tri(center, ring + i, ring + (i + 1) % n);
        }

        /// <summary>
        /// Çizgi şeridi (XZ düzleminde, y noktalardan). closed: kapalı dışbükey şekil (gönyeler ağırlık merkezine göre dışa).
        /// Köşe başına iki köşe noktası (iç / dış); renkleri sonradan değiştirmek için dönen başlangıç indeksi kullanılır.
        /// </summary>
        public int Strip(IList<Vector3> pts, float width, Color linColor, bool closed)
        {
            int n = pts.Count;
            int start = V.Count;
            float h = width * 0.5f;
            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < n; i++) centroid += pts[i];
            centroid /= Mathf.Max(1, n);
            for (int i = 0; i < n; i++)
            {
                Vector3 prev = closed ? pts[(i - 1 + n) % n] : pts[Mathf.Max(0, i - 1)];
                Vector3 next = closed ? pts[(i + 1) % n] : pts[Mathf.Min(n - 1, i + 1)];
                Vector3 d0 = pts[i] - prev; d0.y = 0f;
                Vector3 d1 = next - pts[i]; d1.y = 0f;
                if (d0.sqrMagnitude < 1e-8f) d0 = d1;
                if (d1.sqrMagnitude < 1e-8f) d1 = d0;
                d0.Normalize(); d1.Normalize();
                Vector3 n0 = new Vector3(d0.z, 0f, -d0.x), n1 = new Vector3(d1.z, 0f, -d1.x);
                Vector3 m = n0 + n1;
                if (m.sqrMagnitude < 1e-6f) m = n1;
                m.Normalize();
                float scale = h / Mathf.Max(0.3f, Mathf.Abs(Vector3.Dot(m, n1)));
                if (closed)
                {
                    Vector3 out0 = pts[i] - centroid; out0.y = 0f;
                    if (Vector3.Dot(m, out0) < 0f) m = -m;
                }
                Add(pts[i] - m * scale, linColor, 0f);
                Add(pts[i] + m * scale, linColor, 1f);
            }
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int a = start + i * 2, b = start + ((i + 1) % n) * 2;
                Tri(a, b, a + 1);
                Tri(a + 1, b, b + 1);
            }
            return start;
        }

        public void Add(Vector3 p, Color c, float v)
        {
            V.Add(p); C.Add(c); UV.Add(new Vector2(0.5f, v));
        }

        public void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }

        public void Apply(Mesh m, Bounds bounds)
        {
            m.Clear();
            m.SetVertices(V);
            m.SetColors(C);
            m.SetUVs(0, UV);
            m.SetTriangles(T, 0);
            m.bounds = bounds;
        }

        /// <summary>Kesik köşeli kare (sol üst + sağ alt köşe kesik, arayüzle aynı), XZ; ekranda saat yönü, sol üstteki kesikten başlar (+z ekranda yukarı).</summary>
        public static Vector3[] Chamfer(Vector3 c, float size, float cut, float y)
        {
            float h = size * 0.5f;
            return new[]
            {
                new Vector3(c.x - h + cut, y, c.z + h),   // üst kenar, sol kesikten sonra
                new Vector3(c.x + h, y, c.z + h),
                new Vector3(c.x + h, y, c.z - h + cut),
                new Vector3(c.x + h - cut, y, c.z - h),
                new Vector3(c.x - h, y, c.z - h),
                new Vector3(c.x - h, y, c.z + h - cut),
            };
        }

        /// <summary>Kapalı çokgenin çevresinde baştan itibaren 0..1 kesir uzunluğundaki parça (açık çizgi).</summary>
        public static List<Vector3> Partial(IList<Vector3> closedPoly, float fraction, List<Vector3> into)
        {
            into.Clear();
            int n = closedPoly.Count;
            float total = 0f;
            for (int i = 0; i < n; i++) total += Vector3.Distance(closedPoly[i], closedPoly[(i + 1) % n]);
            float want = total * Mathf.Clamp01(fraction);
            into.Add(closedPoly[0]);
            for (int i = 0; i < n && want > 1e-4f; i++)
            {
                Vector3 a = closedPoly[i], b = closedPoly[(i + 1) % n];
                float len = Vector3.Distance(a, b);
                if (len >= want) { into.Add(Vector3.Lerp(a, b, want / len)); break; }
                into.Add(b);
                want -= len;
            }
            return into;
        }
    }
}
