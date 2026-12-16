#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RealityStrike.Effects
{
    // Each rigid group is baked into a single mesh. Only the resulting assets ship.
    internal sealed class ShellMesh
    {
        internal static readonly Color32 Ink = new(14, 28, 44, 0);
        internal static readonly Color32 Teal = new(24, 73, 83, 0);
        internal static readonly Color32 Ivory = new(255, 247, 220, 0);
        internal static readonly Color32 Mango = new(255, 110, 25, 0);
        internal static readonly Color32 Mint = new(58, 250, 232, 255);
        internal static readonly Color32 Ice = new(206, 255, 250, 255);
        internal static readonly Color32 Ember = new(255, 89, 44, 255);

        const string Art = "Assets/_Game/Art/";
        readonly List<Vector3> vertices = new();
        readonly List<Vector3> normals = new();
        readonly List<Color32> colors = new();
        readonly List<int> indices = new();

        // Revolve a chamfered profile around Z. The front of the model faces local -Z.
        internal void Ring(Color32 color, float inner, float outer, float front, float back,
            float bevel = .002f, float angle = 0f, float arc = 360f, int segmentsOverride = 0)
        {
            float b = Mathf.Min(bevel, .45f * (outer - inner), .45f * (back - front));
            float hole = inner == 0f ? 0f : b;
            var profile = new Vector2[]
            {
                new(inner + hole, front), new(outer - b, front), new(outer, front + b),
                new(outer, back - b), new(outer - b, back), new(inner + hole, back),
                new(inner, back - hole), new(inner, front + hole)
            };
            int segments = segmentsOverride > 0 ? segmentsOverride : Mathf.Max(1, Mathf.CeilToInt(arc / (outer > .06f ? 7.5f : 15f)));
            var radials = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float a = (angle + arc * i / segments) * Mathf.Deg2Rad;
                radials[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            }

            Vector3 Point(Vector2 p, Vector3 radial) => radial * p.x + Vector3.forward * p.y;
            void Vertex(Vector3 position, Vector3 normal)
            {
                vertices.Add(position);
                normals.Add(normal);
                colors.Add(color);
            }

            for (int j = 0; j < profile.Length; j++)
            {
                Vector2 p = profile[j], q = profile[(j + 1) % profile.Length];
                if (p == q || (p.x == 0 && q.x == 0)) continue;
                Vector2 d = (q - p).normalized;
                foreach (var radial in radials)
                {
                    var normal = radial * d.y - Vector3.forward * d.x;
                    Vertex(Point(p, radial), normal);
                    Vertex(Point(q, radial), normal);
                }
                int start = vertices.Count - 2 * radials.Length;
                for (int i = 0; i < segments; i++)
                {
                    int k = start + 2 * i;
                    if (p.x > 0) Triangle(k, k + 2, k + 1);
                    if (q.x > 0) Triangle(k + 1, k + 2, k + 3);
                }
            }
            if (arc >= 360) return;
            for (int end = 0; end < 2; end++)
            {
                Vector3 radial = radials[end * segments];
                Vector3 tangent = Vector3.Cross(Vector3.forward, radial);
                int start = vertices.Count;
                foreach (var p in profile) Vertex(Point(p, radial), end == 0 ? -tangent : tangent);
                for (int i = 1; i < profile.Length - 1; i++)
                {
                    if (end == 0) Triangle(start, start + i, start + i + 1);
                    else Triangle(start, start + i + 1, start + i);
                }
            }
        }

        void Triangle(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        internal void Sectors(int count, Color32 color, float inner, float outer, float front, float back,
            float center, float arc, float bevel = .002f)
        {
            for (int i = 0; i < count; i++)
                Ring(color, inner, outer, front, back, bevel, center - arc / 2f + i * 360f / count, arc);
        }

        // A hard-surface panel with flat bevels along all twelve edges.
        internal void Panel(Color32 color, Vector3 center, Vector3 size, float bevel, Vector3 tilt = default)
        {
            var rotate = Quaternion.Euler(tilt);
            var half = size * .5f;
            var inset = half - Vector3.one * Mathf.Min(bevel, .92f * Mathf.Min(half.x, half.y, half.z));
            var axes = new[] { Vector3.right, Vector3.up, Vector3.forward };
            void Face(Vector3 normal, params Vector3[] points)
            {
                int k = vertices.Count;
                bool reverse = Vector3.Dot(Vector3.Cross(points[1] - points[0], points[2] - points[0]), normal) < 0;
                foreach (var point in points)
                {
                    vertices.Add(center + rotate * point);
                    normals.Add(rotate * normal.normalized);
                    colors.Add(color);
                }
                for (int i = 2; i < points.Length; i++)
                    Triangle(k, k + (reverse ? i : i - 1), k + (reverse ? i - 1 : i));
            }

            for (int i = 0; i < 3; i++)
            {
                int j = (i + 1) % 3, k = (i + 2) % 3;
                for (int s = -1; s <= 1; s += 2)
                {
                    var n = axes[i] * s;
                    var p = n * half[i];
                    var u = axes[j] * inset[j];
                    var v = axes[k] * inset[k];
                    Face(n, p-u-v, p+u-v, p+u+v, p-u+v);
                    for (int t = -1; t <= 1; t += 2)
                    {
                        var a = p + t * u;
                        var b = n * inset[i] + axes[j] * (t * half[j]);
                        Face(n + t * axes[j], a-v, b-v, b+v, a+v);
                    }
                }
            }
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                var n = new Vector3(x, y, z);
                Face(n, Vector3.Scale(n, new Vector3(half.x, inset.y, inset.z)),
                    Vector3.Scale(n, new Vector3(inset.x, half.y, inset.z)),
                    Vector3.Scale(n, new Vector3(inset.x, inset.y, half.z)));
            }
        }

        internal void Arch(Color32 color, Vector3 center, float inner, float outer, float width,
            float angle, float arc, float bevel)
        {
            int start = vertices.Count;
            Ring(color, inner, outer, -width * .5f, width * .5f, bevel, angle, arc);
            var rotation = Quaternion.Euler(0, -90f, 0);
            for (int i = start; i < vertices.Count; i++)
            {
                vertices[i] = center + rotation * vertices[i];
                normals[i] = rotation * normals[i];
            }
        }

        // Loft a solid prop silhouette through chamfered cross sections.
        internal void Loft(Color32 color, params (float z,float top,float bottom,float radius)[] sections)
        {
            Vector3[] last = null;
            void Face(params Vector3[] points)
            {
                int start = vertices.Count;
                var n = Vector3.Cross(points[1]-points[0],points[2]-points[0]).normalized;
                foreach (var p in points)
                {
                    vertices.Add(p);
                    normals.Add(n);
                    colors.Add(color);
                }
                for (int i=2;i<points.Length;i++) Triangle(start,start+i-1,start+i);
            }
            foreach (var (z,t,b,r) in sections)
            {
                float d = Mathf.Min(r*.34f,(t-b)*.19f);
                Vector3[] ring = {
                    new(r,t-d,z),new(r-d,t,z),new(-r+d,t,z),new(-r,t-d,z),
                    new(-r,b+d,z),new(-r+d,b,z),new(r-d,b,z),new(r,b+d,z)
                };
                if (last == null) Face(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Reverse(ring)));
                else for (int i=0;i<8;i++)
                {
                    int j=(i+1)%8;
                    Face(last[i],last[j],ring[j],ring[i]);
                }
                last=ring;
            }
            Face(last);
        }

        internal Transform Bake(Transform parent, string name)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Art"))
                AssetDatabase.CreateFolder("Assets/_Game", "Art");
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            string path = Art + name + ".asset";
            var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!savedMesh)
            {
                AssetDatabase.CreateAsset(mesh, path);
                savedMesh = mesh;
            }
            else
            {
                EditorUtility.CopySerialized(mesh, savedMesh);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(savedMesh);
            }

            const string materialPath = Art + "StudioShell.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Game/Scripts/Effects/StudioShell.shader");
                if (!shader || ShaderUtil.ShaderHasError(shader))
                    throw new System.InvalidOperationException("StudioShell shader unavailable");
                material = new Material(shader) { name = "StudioShell" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = savedMesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return part.transform;
        }
    }
}
#endif
