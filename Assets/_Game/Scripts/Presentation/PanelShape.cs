using UnityEngine;
using UnityEngine.UI;

namespace RealityStrike.Presentation
{
    // Clipped panels and circular indicators share the canvas material.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PanelShape : MaskableGraphic
    {
        public float Cut;
        public float RingWidth;
        float fraction = 1f;
        public float Fraction
        {
            set
            {
                if (Mathf.Approximately(value, fraction)) return;
                fraction = Mathf.Clamp01(value);
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = rectTransform.rect;
            if (RingWidth > 0)
            {
                float outer = Mathf.Min(r.width, r.height) * .5f;
                float inner = Mathf.Max(0, outer - RingWidth);
                int count = Mathf.CeilToInt(fraction * 64);
                for (int i = 0; i <= count; i++)
                {
                    float a = Mathf.Min(i / 64f, fraction) * Mathf.PI * 2f;
                    var direction = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                    mesh.AddVert(r.center + direction * outer, color, Vector2.zero);
                    mesh.AddVert(r.center + direction * inner, color, Vector2.zero);
                    if (i == 0) continue;
                    int k = i * 2;
                    mesh.AddTriangle(k - 2, k, k - 1);
                    mesh.AddTriangle(k, k + 1, k - 1);
                }
                return;
            }
            float c = Mathf.Min(Cut, Mathf.Min(r.height, r.width) / 2f);
            Point(mesh, r.xMin, r.yMin + c);
            Point(mesh, r.xMin, r.yMax);
            Point(mesh, r.xMax - c, r.yMax);
            Point(mesh, r.xMax, r.yMax - c);
            Point(mesh, r.xMax, r.yMin);
            Point(mesh, r.xMin + c, r.yMin);
            for (int i = 1; i < 5; i++) mesh.AddTriangle(0, i, i + 1);
        }

        void Point(VertexHelper mesh, float x, float y) =>
            mesh.AddVert(new Vector3(x,y), color, Vector2.zero);
    }
}
