#if UNITY_EDITOR
using System.Linq;
using NUnit.Framework;
using RealityStrike.AR;
using RealityStrike.Domain;
using RealityStrike.Presentation;
using UnityEngine;

namespace RealityStrike.Tests
{
    public sealed class PoseTests
    {
        internal static float[] Standing(float x) => new float[]
        {
            x, .78f, 1,
            x-.055f,.64f,1, x+.055f,.64f,1,
            x-.080f,.52f,1, x+.080f,.52f,1,
            x-.115f,.40f,1, x+.115f,.40f,1,
            x-.044f,.34f,1, x+.044f,.34f,1,
            x-.045f,.20f,1, x+.045f,.20f,1,
            x-.045f,.04f,1, x+.045f,.04f,1
        };

        [TestCase(0, "345012")]
        [TestCase(90, "031425")]
        [TestCase(180, "210543")]
        [TestCase(270, "524130")]
        public void PreviewMatchesRotationAndCrop(int rotation, string order)
        {
            var sampler = new PreviewSampler();
            Color32[] pixels = { new(9,0,0,0), new(0,0,0,0), new(1,0,0,0), new(2,0,0,0), new(9,0,0,0),
                new(9,0,0,0), new(3,0,0,0), new(4,0,0,0), new(5,0,0,0), new(9,0,0,0) };
            foreach (bool mirrored in new[] { true, false })
            {
                bool swap = rotation % 180 != 0;
                sampler.Sample(pixels, 5, 2, swap ? 2 : 3, swap ? 3 : 2, rotation,
                    new Rect(.2f, mirrored ? 1 : 0, .6f, mirrored ? -1 : 1));
                for (int i = 0; i < order.Length; i++)
                    Assert.AreEqual((order[i] - '0' + (mirrored ? 3 : 0)) % 6, sampler.Bytes[4*i]);
            }
        }

        [Test]
        public void MissingJointsAndEmptyFramesRemoveOldZones()
        {
            using var feed = new DuelPoseFeed();
            var body = new ObservedBody();
            var rect = new Rect(0, 0, 1600, 900);
            var joints = Standing(.5f);
            void UpdatePose()
            {
                feed.Preview(joints, new[] { Vector3.right });
                body.Read(feed, 0, rect);
            }
            UpdatePose();
            foreach (var zone in BodyHitbox.Zones)
                Assert.AreEqual(zone.Part, body.At(body.PartCenter(zone.Part)));
            Vector2 lastHand = body.PartCenter(BodyPart.RightHand);
            joints[6*3+2] = .1f;
            UpdatePose();
            Assert.AreEqual(BodyPart.None, body.At(lastHand));
            joints = Standing(.77f);
            UpdatePose();
            Assert.AreEqual(BodyPart.None, body.At(rect.center));
            Assert.AreEqual(BodyPart.Torso, body.At(body.Center));
            joints = System.Array.Empty<float>();
            UpdatePose();
            Assert.IsFalse(body.Valid);
            Assert.AreEqual(BodyPart.None, body.At(body.Center));
        }

        [Test]
        public void DifferentShirtsStayPairedAfterPlayersCross()
        {
            using var feed = new DuelPoseFeed();
            var rect = new Rect(0, 0, 1600, 900);
            var a = new ObservedBody();
            var b = new ObservedBody();
            var rig = InvisibleBodyRig.Create(5, "Blue");
            try
            {
                var poses = Standing(.25f).Concat(Standing(.75f)).ToArray();
                feed.Preview(poses, new[] { Vector3.forward, Vector3.right });
                a.Read(feed, 0, rect);
                rig.Pair(a, 0);
                feed.Preview(poses, new[] { Vector3.right, Vector3.forward });
                a.Read(feed, 0, rect);
                b.Read(feed, 1, rect);
                Assert.IsTrue(float.IsInfinity(rig.MatchCost(a, 1)));
                Assert.AreEqual(0, rig.MatchCost(b, 1));
                rig.Bind(null, 2);
                Assert.IsFalse(rig.gameObject.activeSelf);
            }
            finally { Object.DestroyImmediate(rig.gameObject); }
        }
    }
}
#endif
