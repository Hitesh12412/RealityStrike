using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RealityStrike.Effects
{
#if UNITY_EDITOR
    public enum HandStance { PistolDualGrip, RifleGrip }
#endif

    // The same pieces fit newly generated prefabs and the older three-mesh hand rig.
    static class TacticalHandBuilder
    {
#if UNITY_EDITOR
        public static TacticalHandRig Build(HandStance stance, string prefix, Transform weaponShell)
        {
            Transform Pivot(string label, Transform parent)
            {
                var pivot = new GameObject(prefix + label).transform;
                pivot.SetParent(parent, false);
                return pivot;
            }

            var root = Pivot("HandRig", weaponShell);
            var rig = root.gameObject.AddComponent<TacticalHandRig>();
            var right = Pivot("RightHandPivot", root);
            var left = Pivot("LeftHandPivot", root);
            var index = Pivot("TriggerFingerPivot", right);
            rig.Configure(right, left, index, stance == HandStance.PistolDualGrip);
            return rig;
        }
#endif

        public static T Part<T>(Transform parent, string name, Material material, Mesh mesh) where T : Renderer
        {
            var part = new GameObject(name) { layer = parent.gameObject.layer };
            part.transform.SetParent(parent, false);
            if (typeof(T) == typeof(MeshRenderer))
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<T>();
            if (renderer is SkinnedMeshRenderer skin)
            {
                skin.sharedMesh = mesh;
                skin.localBounds = mesh.bounds;
            }
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return renderer;
        }

        // Model coordinates below are millimetres. Both hands pivot at the centre
        // of their grip, so an object can be carried without sliding over the palm.
        public static readonly Vector3 LeftWrist = new(-.066f, -.054f, -.089f);
        public static readonly Vector3 RightWrist = new(.054f, -.054f, -.089f);
        public static readonly Vector3 IndexJoint = new(.046f, .065f, .023f);

        // RGB is the dyed material. Alpha selects a finish in StudioShell.
        static readonly Color32 Leather = new(45, 46, 47, 168);
        static readonly Color32 Suede = new(61, 60, 56, 168);
        static readonly Color32 Palm = new(35, 36, 37, 168);
        static readonly Color32 Rubber = new(25, 27, 29, 168);
        static readonly Color32 Guard = new(39, 41, 43, 0);
        static readonly Color32 Binding = new(19, 20, 21, 168);
        static readonly Color32 Stitch = new(109, 102, 86, 168);
        static readonly Color32 Cloth = new(54, 60, 59, 168);
        static readonly Color32 Tab = new(176, 107, 47, 168);

        // Sweep an oval along a curved centre line. Sharing vertices around each
        // section gives smooth highlights across bends, even on the finger caps.
        sealed class Surface
        {
            readonly List<Vector3> points = new(4096);
            readonly List<Color32> paint = new(4096);
            readonly List<int> triangles = new(24000);

            static Color32 Shade(Color32 c, float value) =>
                new((byte)(c.r * value), (byte)(c.g * value), (byte)(c.b * value), c.a);

            void Face(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            public int Sweep(Color32 color, int sides, Vector3 across,
                params (Vector3 center, float width, float height, float shade)[] path)
            {
                int start = points.Count;
                Vector3 tangent = Vector3.zero;
                for (int row = 0; row < path.Length; row++)
                {
                    var (p, w, h, shade) = path[row];
                    Vector3 incoming = row == 0 ? Vector3.zero : (p - path[row - 1].center).normalized;
                    Vector3 outgoing = row == path.Length - 1 ? Vector3.zero : (path[row + 1].center - p).normalized;
                    tangent = (incoming + outgoing).normalized;
                    across = (across - tangent * Vector3.Dot(across, tangent)).normalized;
                    var second = Vector3.Cross(tangent, across);
                    int ring = points.Count;
                    for (int i = 0; i < sides; i++)
                    {
                        float angle = i * (2 * Mathf.PI / sides);
                        var radial = across * (w * Mathf.Cos(angle)) + second * (h * Mathf.Sin(angle));
                        points.Add(.001f * (p + radial));
                        paint.Add(Shade(color, shade));
                        if (row == 0) continue;
                        int a = ring + i, b = ring + (i + 1) % sides;
                        Face(a - sides, b - sides, a);
                        Face(a, b - sides, b);
                    }
                }
                int end = points.Count - sides;
                for (int i = 1; i < sides - 1; i++)
                {
                    Face(start, start + i + 1, start + i);
                    Face(end, end + i, end + i + 1);
                }
                return start;
            }

            // Follow a meridian on the actual curved surface. The contrasting
            // thread sits on a raised welt, including where the glove bends.
            public void Seam(int start, int sides, int column, int length)
            {
                var edge = new Vector3[length];
                var thread = new Vector3[length];
                for (int i = 0; i < length; i++)
                {
                    int ring = start + sides * i;
                    var point = points[ring + column];
                    var opposite = points[ring + (column + sides / 2) % sides];
                    var normal = (point - opposite).normalized;
                    edge[i] = point * 1000 + normal * .4f;
                    thread[i] = edge[i] + normal * 1.32f;
                }
                Cord(Binding, 1.65f, edge);
                for (int i = 1; i < length; i++)
                {
                    var a = thread[i - 1];
                    var b = thread[i];
                    int count = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 8));
                    for (int j = 0; j < count; j++)
                        Cord(Stitch, .76f, Vector3.Lerp(a, b, (j + .12f) / count),
                            Vector3.Lerp(a, b, (j + .78f) / count));
                }
            }

            public void Cord(Color32 color, float radius, params Vector3[] path)
            {
                var sections = new (Vector3, float, float, float)[path.Length];
                for (int i = 0; i < path.Length; i++)
                    sections[i] = (path[i], radius, radius, 1);
                var t = (path[1] - path[0]).normalized;
                Sweep(color, 6, Mathf.Abs(t.y) < .8f ? Vector3.up : Vector3.right, sections);
            }

            // Roll a shallow protective pad up from the leather, with a shadowed welt.
            public void Pad(Color32 color, Vector3 center, Vector3 axis, Vector3 across, float width, float depth)
            {
                Sweep(color, 12, across,
                    (center - axis, width * .28f, depth * .32f, .52f),
                    (center - axis * .82f, width * .76f, depth * .8f, .82f),
                    (center - axis * .44f, width, depth, 1f),
                    (center + axis * .4f, width, depth, 1f),
                    (center + axis * .83f, width * .72f, depth * .83f, .88f),
                    (center + axis, width * .28f, depth * .32f, .6f));
            }

            public Mesh Create(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(points);
                mesh.SetColors(paint);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }

        // Taper, joint creases, fingertip roll and a reinforced strip over the proximal phalanx.
        static void Finger(Surface s, Vector3 root, Vector3 joint, Vector3 bend, Vector3 tip,
            float radius, Vector3 across, Vector3 outside)
        {
            var end = (tip - bend).normalized;
            float r = radius;
            s.Sweep(Leather, 12, across,
                (root, r * .92f, r, .7f),
                (Vector3.Lerp(root, joint, .28f), r, r * 1.06f, 1),
                (Vector3.Lerp(root, joint, .72f), r * .92f, r * .94f, .83f),
                (joint, r, r, 1),
                (Vector3.Lerp(joint, bend, .42f), r * .94f, r * .91f, .91f),
                (Vector3.Lerp(joint, bend, .66f), r * .83f, r * .85f, .62f),
                (bend, r * .9f, r * .92f, .98f),
                (Vector3.Lerp(bend, tip, .63f), r * .86f, r * .89f, .92f),
                (tip, r * .8f, r * .82f, .91f),
                (tip + end * (r * .43f), r * .66f, r * .68f, .86f),
                (tip + end * (r * .73f), r * .34f, r * .38f, .79f),
                (tip + end * (r * .81f), r * .12f, r * .12f, .64f));
            var digit = (joint - root).normalized;
            outside = (outside - Vector3.Dot(outside, digit) * digit).normalized;
            Vector3 pad = Vector3.Lerp(root, joint, .56f) + outside * (r * .92f);
            s.Pad(Rubber, pad, (joint - root) * .39f, across, r * .79f, r * .25f);
            s.Pad(Suede, pad + outside * (r * .14f), (joint - root) * .29f, across, r * .62f, r * .2f);
        }

        public static Mesh Index()
        {
            var s = new Surface();
            Finger(s, new(0, 0, -10), new(3, 4, 28), new(-12, 6, 53), new(-41, 7, 52),
                14.6f, Vector3.up, Vector3.right);
            return s.Create("Index");
        }

        static Surface Glove(bool left, bool open, bool pinch = false)
        {
            var s = new Surface();
            int side = left ? -1 : 1;
            float offset = left ? 12 : 0;
            Vector3 P(float x, float y, float z) => new((x + offset) * side, y, z);
            Vector3 outside = side * Vector3.right;
            // Broad palm, thenar web and the heel narrowing into the cuff.
            int palm = s.Sweep(Leather, 24, outside,
                (P(54, -59, -99), 33, 38, .52f),
                (P(54, -51, -86), 39, 43, .84f),
                (P(52, -40, -74), 40, 48, .97f),
                (P(46, -28, -61), 38, 55, .9f),
                (P(43, -13, -43), 34, 64, 1),
                (P(43, 0, -19), 31, 66, 1),
                (P(45, 9, 2), 26, 60, .85f),
                (P(44, 14, 17), 21, 52, .7f),
                (P(42, 15, 23), 14, 39, .45f));
            s.Pad(Palm, P(28, -7, -61), new(0, 45, 21), outside, 25, 32);

            // A gusset under the thumb and a rolled seam along the back panel.
            s.Pad(Suede, P(48, 21, -46), new(0, 31, 30), outside, 26, 23);
            s.Seam(palm + 24, 24, left ? 19 : 5, 6);

            // The curved backing links the knuckle guards to the back of the glove.
            float top = left ? 40 : 58;
            float front = left ? 12 : 7;
            s.Sweep(Palm, 16, Vector3.forward,
                (P(50, top - 100, front - 39), 15, 11, .72f),
                (P(56, top - 88, front - 35), 31, 19, .94f),
                (P(56, top - 52, front - 28), 34, 23, 1),
                (P(55, top - 24, front - 22), 36, 23, 1),
                (P(50, top + 1, front - 13), 32, 20, .96f),
                (P(47, top + 11, front - 11), 25, 15, .82f),
                (P(47, top + 16, front - 9), 13, 8, .65f));
            for (int i = 0; i < 4; i++)
            {
                float y = top - 29 * i;
                float z = front - i * 6;
                float radius = i == 3 ? 12.8f : i == 1 ? 15.4f : 14.4f;
                Vector3 knuckle = P(i == 0 ? 67 : 73, y, z - 17);
                s.Pad(Binding, knuckle, new(0, 5, 29), Vector3.up, radius * 1.08f, 11);
                s.Pad(Suede, knuckle + outside * 5, new(0, 5, 27), Vector3.up, radius, 10);
                s.Pad(Guard, knuckle + outside * 9, new(0, 4, 20), Vector3.up, radius * .83f, 9);
                if (!left && i == 0) continue; // separately articulated index
                float fan = open ? 1.6f - i : 0;
                Vector3 root = P(46, y, z);
                Vector3 pip = P(open ? 53 : 42, y + fan * 4 - 1, z + 35);
                Vector3 dip = P(open ? 48 : 16, y + fan * 9 - 4, z + (open ? 66 : 51));
                Vector3 tip = P(open ? 36 : left ? -10 : -20, y + fan * 13 - 6,
                    z + (open ? 89 : left ? 49 : 42) - (i == 3 ? 7 : 0));
                Finger(s, root, pip, dip, tip, radius, Vector3.up, outside);
            }

            if (left)
            {
                var joint = pinch ? P(32, 66, -34) : P(37, 61, -14);
                var bend = pinch ? P(24, 88, -3) : P(open ? 29 : 32, open ? 97 : 82, 30);
                var tip = pinch ? P(19, 80, 33) : P(open ? 13 : 28, open ? 115 : 86, 72);
                Finger(s, P(34, 28, -49), joint, bend, tip, 18, Vector3.right, Vector3.up);
                s.Pad(Palm, (joint + bend) * .5f + outside * 15, (bend - joint) * .46f, outside, 5, 12);
            }
            else
            {
                // The right thumb crosses the web to the opposite side of the grip.
                int thumb = s.Sweep(Leather, 16, Vector3.up,
                    (P(40, -15, -75), 30, 31, .86f),
                    (P(18, 19, -63), 30, 27, 1),
                    (P(-4, 43, -45), 24, 24, 1),
                    (P(-26, 58, -31), 19, 21, .87f),
                    (P(-37, 77, -14), 18, 18, 1),
                    (P(-41, 91, 14), 16, 17, .95f),
                    (P(-41, 94, 26), 15, 15, .7f),
                    (P(-40, 97, 37), 16, 15, .92f),
                    (P(-37, 100, 56), 14, 14, .86f),
                    (P(-35, 99, 64), 11, 11, .81f),
                    (P(-34, 98, 68), 5, 6, .78f));
                s.Pad(Suede, P(-4, 53, -58), new(-30, 24, 20), Vector3.right, 16, 10);
                s.Pad(Palm, P(-47, 92, 5), new(-3, 9, 20), Vector3.right, 12, 11);
                s.Seam(thumb, 16, 3, 9);
            }
            return s;
        }

        public static Mesh Right() => Glove(false, false).Create("Right glove");

        public static Mesh Left()
        {
            // One continuous hand mesh, one draw call. Only the fingers and
            // thumb move between the closed and open shapes during a reach.
            var glove = Glove(true, false).Create("Support glove");
            var closed = glove.vertices;
            var restNormals = glove.normals;
            var bounds = glove.bounds;
            void AddPose(string name, Surface pose)
            {
                var sculpt = pose.Create(name);
                var delta = sculpt.vertices;
                var normals = sculpt.normals;
                for (int i = 0; i < delta.Length; i++)
                {
                    delta[i] -= closed[i];
                    normals[i] -= restNormals[i];
                }
                bounds.Encapsulate(sculpt.bounds);
                glove.AddBlendShapeFrame(name, 100, delta, normals, null);
                Object.Destroy(sculpt);
            }
            AddPose("Release", Glove(true, true));
            AddPose("Pinch", Glove(true, false, true));
            glove.bounds = bounds;
            return glove;
        }

        // Both sleeves use one mesh. The wrist is the origin, +Z points down the
        // forearm. Uneven folds give the fabric a different silhouette to leather.
        public static Mesh Sleeve()
        {
            var s = new Surface();
            var x = Vector3.right;
            s.Sweep(Cloth, 24, x,
                (new(0, 0, 15), 43, 40, .52f),
                (new(0, 0, 38), 47, 44, .71f),
                (new(0, 1, 46), 52, 47, .97f),
                (new(-2, 1, 54), 54, 50, 1.12f),
                (new(-3, 0, 63), 49, 45, .75f),
                (new(1, 0, 69), 53, 48, 1),
                (new(3, 2, 83), 57, 52, 1.1f),
                (new(0, 2, 98), 53, 49, .81f),
                (new(1, 0, 116), 61, 55, 1),
                (new(3, 0, 155), 64, 58, 1),
                (new(1, -1, 189), 63, 57, .88f),
                (new(-2, -2, 207), 68, 61, 1.08f),
                (new(0, 0, 310), 76, 69, 1),
                (new(0, 0, 540), 86, 80, .72f));
            s.Sweep(Binding, 28, x,
                (new(0, 0, -26), 37, 34, .67f),
                (new(0, 0, -19), 45, 42, 1),
                (new(0, 0, 4), 48, 45, 1),
                (new(0, 0, 35), 52, 48, 1),
                (new(0, 0, 41), 49, 45, .72f));
            s.Sweep(Palm, 28, x,
                (new(0, 0, -10), 47, 44, .73f),
                (new(0, 0, -7), 50, 47, 1.24f),
                (new(0, 0, 24), 54, 50, 1.04f),
                (new(0, 0, 28), 51, 47, .82f));
            for (int i = -5; i <= 5; i++)
            {
                float a = i * .17f;
                Vector3 edge = new(51 * Mathf.Sin(a), 48 * Mathf.Cos(a), 0);
                s.Cord(Suede, .94f, edge, edge * 1.052f + new Vector3(0, 0, 19));
            }
            s.Pad(Rubber, new(0, 49, 10), new(29, 0, 0), Vector3.forward, 14, 5);
            for (int i = -1; i <= 1; i++)
                s.Cord(i == 1 ? Tab : Suede, 1.6f, new(-5 + i * 10, 54, 3), new(2 + i * 10, 54, 17));
            return s.Create("Field sleeve");
        }
    }
}
