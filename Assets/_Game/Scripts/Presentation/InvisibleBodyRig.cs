using RealityStrike.AR;
using RealityStrike.Domain;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("RealityStrike.PlayMode")]

namespace RealityStrike.Presentation
{
    // Screen-space capsules are rebuilt from ONE camera image. Never interpolate the
    // collision geometry or complete a missing joint from a previous observation.
    internal sealed class ObservedBody
    {
        struct Segment
        {
            public Vector2 From, To;
            public float Radius;
            public BodyPart Part;

            public bool Contains(Vector2 point)
            {
                Vector2 line = To - From;
                float t = Mathf.Clamp01(Vector2.Dot(point - From, line) / Mathf.Max(.001f, line.sqrMagnitude));
                return (point - (From + t * line)).sqrMagnitude <= Radius * Radius;
            }
        }

        readonly Segment[] segments = new Segment[14];
        readonly Vector2[] points = new Vector2[13];
        readonly bool[] seen = new bool[13];
        int count;
        public bool Valid => count > 0;
        public Vector2 Center { get; private set; }
        public Vector2 Tag { get; private set; }
        public float Span { get; private set; }
        public Vector3 Shirt { get; private set; }

        public void Read(DuelPoseFeed feed, int person, Rect screen)
        {
            count = 0;
            Shirt = Vector3.zero;
            if (person >= feed.Count) return;
            for (int j = 0; j < points.Length; j++)
            {
                int i = person * DuelPoseFeed.Stride + j * 3;
                float x = feed.Joints[i], y = feed.Joints[i + 1];
                seen[j] = feed.Joints[i + 2] >= .30f && x > 0 && x < 1 && y > 0 && y < 1;
                points[j] = screen.min + new Vector2(x * screen.width, y * screen.height);
            }
            if (!seen[1] || !seen[2]) return;
            Span = Vector2.Distance(points[1], points[2]);
            if (Span < screen.height * .037f || Span > screen.height * .95f) return;
            Vector2 shoulders = (points[1] + points[2]) * .5f;
            Vector2 hips = (points[7] + points[8]) * .5f;
            float length = Vector2.Distance(shoulders, hips);
            bool torso = seen[7] && seen[8] && length > .42f * Span && length < 3.4f * Span;
            bool nose = seen[0] && Vector2.Distance(points[0], shoulders) < 1.35f * Span;
            if (!torso && !nose) return;

            Center = torso ? Vector2.Lerp(shoulders, hips, .37f) : shoulders;
            Tag = (nose ? points[0] : shoulders) + Vector2.up * (.42f * Span + screen.height * .042f);
            if (nose) Add(BodyPart.Head, points[0], points[0], .245f);
            if (torso)
            {
                Shirt = feed.ShirtColors[person];
                Vector2 mid = Vector2.Lerp(shoulders, hips, .65f);
                Add(BodyPart.Torso, shoulders, mid, .39f, true);
                Add(BodyPart.Pelvis, mid, hips, .34f, true);
            }
            else
            {
                // A close crop can show just the face and shoulders.
                Add(BodyPart.Torso, points[1], points[2], .13f);
            }

            for (int side = 0; side < 2; side++)
            {
                var arm = side == 0 ? BodyPart.LeftArm : BodyPart.RightArm;
                var leg = side == 0 ? BodyPart.LeftLeg : BodyPart.RightLeg;
                if (seen[5 + side] && seen[3 + side])
                    Add(side == 0 ? BodyPart.LeftHand : BodyPart.RightHand, points[5 + side], points[5 + side], .14f);
                Link(arm, 1 + side, 3 + side, .135f);
                Link(arm, 3 + side, 5 + side, .115f);
                Link(leg, 7 + side, 9 + side, .175f);
                Link(leg, 9 + side, 11 + side, .13f);
            }
        }

        void Link(BodyPart part, int a, int b, float radius)
        {
            if (seen[a] && seen[b] && Vector2.Distance(points[a], points[b]) < Span * 2.4f)
                Add(part, points[a], points[b], radius);
        }

        void Add(BodyPart part, Vector2 from, Vector2 to, float radius, bool flatEnds = false)
        {
            if (flatEnds)
            {
                // Keep a rounded chest from swallowing the pelvis or extending above the shoulders.
                Vector2 inset = Vector2.ClampMagnitude((to - from) * .48f, Span * radius * .72f);
                from += inset;
                to -= inset;
            }
            segments[count++] = new Segment { From = from, To = to, Radius = Span * radius, Part = part };
        }

        public BodyPart At(Vector2 point)
        {
            for (int i = 0; i < count; ++i)
                if (segments[i].Contains(point)) return segments[i].Part;
            return BodyPart.None;
        }

#if UNITY_EDITOR
        public Vector2 PartCenter(BodyPart part)
        {
            for (int i = 0; i < count; ++i)
                if (segments[i].Part == part) return (segments[i].From + segments[i].To) * .5f;
            return Vector2.zero;
        }
#endif
    }

    public sealed class InvisibleBodyRig : MonoBehaviour
    {
        public ulong OwnerSeatId { get; private set; }
        internal ObservedBody Body { get; private set; }
        internal bool Paired { get; private set; }
        Vector3 shirt;
        Vector2 lastCenter;
        float lastSeen = float.NegativeInfinity;
        float lastSpan;

        public static InvisibleBodyRig Create(ulong seatId, string alias, Transform parent = null)
        {
            var root = new GameObject("InvisibleBody_" + alias);
            root.transform.SetParent(parent, false);
            var rig = root.AddComponent<InvisibleBodyRig>();
            rig.OwnerSeatId = seatId;
            rig.Bind(null, 0);
            return rig;
        }

        internal void ResetPair()
        {
            Paired = false;
            lastSeen = float.NegativeInfinity;
            Bind(null, 0);
        }

        internal void Pair(ObservedBody body, float now)
        {
            shirt = body.Shirt;
            Paired = true;
            Bind(body, now);
        }

        internal void Bind(ObservedBody body, float now)
        {
            Body = body;
            if (body != null)
            {
                lastCenter = body.Center;
                lastSpan = body.Span;
                lastSeen = now;
            }
            if (gameObject.activeSelf != (body != null)) gameObject.SetActive(body != null);
        }

        // Used only in rooms with multiple rivals. History can disambiguate two
        // observations but never supplies a body on a frame with none.
        internal float MatchCost(ObservedBody body, float now)
        {
            if (!Paired || !body.Valid || body.Shirt == Vector3.zero) return float.PositiveInfinity;
            float color = Vector3.Distance(shirt, body.Shirt);
            if (color > .26f) return float.PositiveInfinity;
            if (now - lastSeen > .30f) return color;
            float delta = Vector2.Distance(body.Center, lastCenter) / Mathf.Max(lastSpan, body.Span);
            return color + .055f * Mathf.Min(2f, delta);
        }
    }
}
