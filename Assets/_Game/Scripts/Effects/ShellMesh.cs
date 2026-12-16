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
        internal static readonly Color32 LaserRed = new(255, 42, 34, 255);
        internal static readonly Color32 LaserAmber = new(255, 168, 52, 255);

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

        // Smooth organic swept tube with per-station radius & rounded caps for gloved hands, fingers, thumbs, forearms & curved guards.
        internal void Tube(Color32 color, Vector3[] spine, float[] radii, int segments = 12, bool capStart = true, bool capEnd = true)
        {
            if (spine == null || radii == null || spine.Length < 2 || spine.Length != radii.Length) return;
            int rings = spine.Length;
            Vector3 prevTangent = (spine[1] - spine[0]).normalized;
            if (prevTangent.sqrMagnitude < .0001f) prevTangent = Vector3.forward;
            Vector3 upRef = Mathf.Abs(Vector3.Dot(prevTangent, Vector3.up)) > .92f ? Vector3.right : Vector3.up;
            Vector3 normal = Vector3.Cross(prevTangent, upRef).normalized;
            Vector3 binormal = Vector3.Cross(prevTangent, normal).normalized;

            int baseVert = vertices.Count;
            var ringStart = new int[rings];

            for (int r = 0; r < rings; r++)
            {
                Vector3 tangent;
                if (r == 0) tangent = (spine[1] - spine[0]).normalized;
                else if (r == rings - 1) tangent = (spine[r] - spine[r - 1]).normalized;
                else tangent = ((spine[r + 1] - spine[r]).normalized + (spine[r] - spine[r - 1]).normalized).normalized;
                if (tangent.sqrMagnitude < .0001f) tangent = prevTangent;

                if (r > 0)
                {
                    var rot = Quaternion.FromToRotation(prevTangent, tangent);
                    normal = (rot * normal).normalized;
                    binormal = Vector3.Cross(tangent, normal).normalized;
                }
                prevTangent = tangent;

                ringStart[r] = vertices.Count;
                float rad = radii[r];
                for (int s = 0; s <= segments; s++)
                {
                    float a = (s / (float)segments) * Mathf.PI * 2f;
                    Vector3 radial = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    vertices.Add(spine[r] + radial * rad);
                    normals.Add(radial);
                    colors.Add(color);
                }
            }

            int stride = segments + 1;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a0 = ringStart[r] + s;
                    int a1 = a0 + 1;
                    int b0 = ringStart[r + 1] + s;
                    int b1 = b0 + 1;
                    // Outward-facing clockwise winding in Unity's left-handed frame
                    Triangle(a0, a1, b0);
                    Triangle(a1, b1, b0);
                }
            }

            void AddCap(Vector3 center, float rad, Vector3 axis, int ringIdx, bool flip)
            {
                if (rad <= .0005f) return;
                int pole = vertices.Count;
                vertices.Add(center + axis * (rad * .55f));
                normals.Add(axis);
                colors.Add(color);
                for (int s = 0; s < segments; s++)
                {
                    int i0 = ringIdx + s;
                    int i1 = i0 + 1;
                    if (flip) Triangle(pole, i1, i0);
                    else Triangle(pole, i0, i1);
                }
            }

            if (capStart)
            {
                Vector3 t0 = (spine[0] - spine[1]).normalized;
                AddCap(spine[0], radii[0], t0, ringStart[0], false);
            }
            if (capEnd)
            {
                Vector3 t1 = (spine[rings - 1] - spine[rings - 2]).normalized;
                AddCap(spine[rings - 1], radii[rings - 1], t1, ringStart[rings - 1], true);
            }
        }

        // Ellipsoid / flattened organic tube for palms, glove wrists, forearm cuffs & padded knuckles.
        internal void TubeElliptic(Color32 color, Vector3[] spine, Vector2[] radiiXY, Vector3 rightHint, int segments = 12, bool capStart = true, bool capEnd = true)
        {
            if (spine == null || radiiXY == null || spine.Length < 2 || spine.Length != radiiXY.Length) return;
            int rings = spine.Length;
            Vector3 prevTangent = (spine[1] - spine[0]).normalized;
            if (prevTangent.sqrMagnitude < .0001f) prevTangent = Vector3.forward;
            Vector3 side = (rightHint - prevTangent * Vector3.Dot(rightHint, prevTangent)).normalized;
            if (side.sqrMagnitude < .0001f) side = Vector3.right;
            Vector3 up = Vector3.Cross(prevTangent, side).normalized;

            var ringStart = new int[rings];
            for (int r = 0; r < rings; r++)
            {
                Vector3 tangent = r == 0 ? (spine[1] - spine[0]).normalized
                    : r == rings - 1 ? (spine[r] - spine[r - 1]).normalized
                    : ((spine[r + 1] - spine[r]).normalized + (spine[r] - spine[r - 1]).normalized).normalized;
                if (tangent.sqrMagnitude < .0001f) tangent = prevTangent;
                if (r > 0)
                {
                    var rot = Quaternion.FromToRotation(prevTangent, tangent);
                    side = (rot * side).normalized;
                    up = Vector3.Cross(tangent, side).normalized;
                }
                prevTangent = tangent;

                ringStart[r] = vertices.Count;
                Vector2 rad = radiiXY[r];
                for (int s = 0; s <= segments; s++)
                {
                    float a = (s / (float)segments) * Mathf.PI * 2f;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    Vector3 offset = side * (ca * rad.x) + up * (sa * rad.y);
                    Vector3 n = (side * (ca / Mathf.Max(.001f, rad.x)) + up * (sa / Mathf.Max(.001f, rad.y))).normalized;
                    vertices.Add(spine[r] + offset);
                    normals.Add(n);
                    colors.Add(color);
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a0 = ringStart[r] + s;
                    int a1 = a0 + 1;
                    int b0 = ringStart[r + 1] + s;
                    int b1 = b0 + 1;
                    // Outward-facing clockwise winding in Unity's left-handed frame
                    Triangle(a0, a1, b0);
                    Triangle(a1, b1, b0);
                }
            }

            void Cap(Vector3 center, Vector2 rad, Vector3 axis, int ringIdx, bool flip)
            {
                float d = Mathf.Min(rad.x, rad.y) * .48f;
                int pole = vertices.Count;
                vertices.Add(center + axis * d);
                normals.Add(axis);
                colors.Add(color);
                for (int s = 0; s < segments; s++)
                {
                    int i0 = ringIdx + s;
                    int i1 = i0 + 1;
                    if (flip) Triangle(pole, i1, i0);
                    else Triangle(pole, i0, i1);
                }
            }

            if (capStart) Cap(spine[0], radiiXY[0], (spine[0] - spine[1]).normalized, ringStart[0], false);
            if (capEnd) Cap(spine[rings - 1], radiiXY[rings - 1], (spine[rings - 1] - spine[rings - 2]).normalized, ringStart[rings - 1], true);
        }

        // Mirrored diagonal slide serrations (forward or rear cocking cuts).
        internal void Serrations(Color32 color, float xHalfWidth, float yCenter, float zStart, int count, float spacing,
            float height, float toothDepth, float toothLen, float slantDeg = -18f)
        {
            for (int i = 0; i < count; i++)
            {
                float z = zStart + i * spacing;
                for (int side = -1; side <= 1; side += 2)
                {
                    Panel(color, new Vector3(side * (xHalfWidth + toothDepth * .35f), yCenter, z),
                        new Vector3(toothDepth, height, toothLen), .0007f, new Vector3(slantDeg, 0f, 0f));
                }
            }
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
