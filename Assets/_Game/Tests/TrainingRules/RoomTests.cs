using NUnit.Framework;
using RealityStrike.Domain;

namespace RealityStrike.Tests
{
    public class RoomTests
    {
        [Test]
        public void Admission()
        {
            var r=new RoomRules("123456",2);
            Assert.IsNull(r.Admit(0,RoomRules.Protocol,"Host","123456"));
            Assert.IsNotNull(r.Admit(1,"old","Guest","123456"));
            Assert.IsNotNull(r.Admit(1,RoomRules.Protocol,"Guest","654321"));
            Assert.IsNotNull(r.Admit(1,RoomRules.Protocol,"host","123456"));
            Assert.IsNotNull(r.Admit(1,RoomRules.Protocol,"<>","123456"));
            Assert.IsNull(r.Admit(1,RoomRules.Protocol,"Guest","123456"));
            Assert.IsNotNull(r.Admit(2,RoomRules.Protocol,"Extra","123456"));
        }

        [Test]
        public void Round()
        {
            var r=new RoomRules("123456",4);
            r.Admit(0,RoomRules.Protocol,"Host","123456");
            r.Ready(0,0,true);
            Assert.IsFalse(r.Start(1));
            r.Admit(1,RoomRules.Protocol,"Guest","123456");
            Assert.IsFalse(r.Start(1));
            Assert.IsTrue(r.Ready(1,0,true));
            Assert.IsTrue(r.Start(1));
            Assert.IsFalse(r.Ready(1,0,false));
            Assert.IsNotNull(r.Admit(2,RoomRules.Protocol,"Late","123456"));
            Assert.IsFalse(r.Advance(3));
            Assert.IsTrue(r.Advance(4));
            Assert.AreEqual(RoomPhase.Running,r.State.phase);
            Assert.IsTrue(r.Advance(4+RoomRules.Duration));
            Assert.AreEqual(RoomPhase.Finished,r.State.phase);
            Assert.IsTrue(r.Reset());
            Assert.IsFalse(r.Ready(1,0,true));
            Assert.IsFalse(r.State.CanStart);
        }

        [Test]
        public void SharedDroneCanScoreOnceAndReloadIsTimed()
        {
            var r=new RoomRules("123456",2);
            r.Admit(0,RoomRules.Protocol,"Host","123456");
            r.Admit(1,RoomRules.Protocol,"Friend","123456");
            r.Ready(0,0,true);
            r.Ready(1,0,true);
            r.Start(0);
            r.Advance(3);
            Assert.IsTrue(r.Play(1,0,1,0,1,500,500,3));
            Assert.IsFalse(r.Play(0,0,1,0,1,500,500,3));
            Assert.IsFalse(r.Play(1,0,1,1,1,500,500,4));
            Assert.IsFalse(r.Play(1,1,2,1,1,500,500,4));
            Assert.IsFalse(r.Play(1,0,2,1,1,2000,500,4));
            var guest=r.State.seats[1];
            Assert.AreEqual(10,guest.score);
            Assert.AreEqual(29,guest.ammo);
            Assert.IsTrue(r.Play(1,0,3,1,-1,0,0,4));
            Assert.IsFalse(r.Play(1,0,4,1,1,500,500,5));
            r.Advance(5.5);
            Assert.AreEqual(30,guest.ammo);
            Assert.AreEqual(89,guest.reserve);
            r.Advance(9);
            Assert.AreEqual(90,guest.health);
            Assert.AreEqual(90,r.State.seats[0].health);
        }

        [TestCase("192.168.0.1",true)]
        [TestCase("10.2.3.4",true)]
        [TestCase("172.32.2.3",false)]
        [TestCase("192.168.0.256",false)]
        [TestCase("8.8.8.8",false)]
        [TestCase("10.0.1",false)]
        public void ValidateAddress(string value,bool expected) => Assert.AreEqual(expected,RoomRules.LanAddress(value));

        [Test]
        public void DuelHealthReductionWorksPastFiveSecondsAndSupportsTargetedMultiPlayer()
        {
            var r=new RoomRules("123456",3,true);
            Assert.IsNull(r.Admit(0,RoomRules.Protocol,"Host","123456"));
            Assert.IsNull(r.Admit(1,RoomRules.Protocol,"Alpha","123456"));
            Assert.IsNull(r.Admit(2,RoomRules.Protocol,"Bravo","123456"));
            r.Ready(0,0,true);
            r.Ready(1,0,true);
            r.Ready(2,0,true);
            Assert.IsTrue(r.Start(0));
            Assert.AreEqual(RoomPhase.Aligning,r.State.phase);
            r.Align(0,0,true,1);
            r.Align(1,0,true,1);
            r.Align(2,0,true,1);
            Assert.AreEqual(RoomPhase.Countdown,r.State.phase);
            r.Advance(4);
            Assert.AreEqual(RoomPhase.Running,r.State.phase);

            // Must still hit cleanly well past the 5-second Drone Rush window using invisible body-part boxes.
            // Right Hand (x=+0.42m, y=-0.24m) => 10 dmg; Torso (0,0) => 25 dmg; Head (0,+0.47m) => 40 dmg; Leg (+0.12,-0.68) => 12 dmg.
            int rx = BodyHitbox.EncodeMeters(0.42f), ry = BodyHitbox.EncodeMeters(-0.24f);
            Assert.IsTrue(r.Play(0,0,1,0,3,rx,ry,12.0,2));
            Assert.AreEqual(90,r.State.seats[2].health);
            Assert.AreEqual(100,r.State.seats[1].health);
            Assert.AreEqual(10,r.State.seats[0].score);
            Assert.AreEqual("Host",r.State.lastTag);
            Assert.AreEqual("Bravo",r.State.lastHit);
            Assert.AreEqual("R HAND|10",r.State.lastZone);

            // Miss outside all boxes deals 0 damage
            Assert.IsTrue(r.Play(0,0,2,0,3,BodyHitbox.EncodeMeters(0.9f),BodyHitbox.EncodeMeters(0.9f),12.4,2));
            Assert.AreEqual(90,r.State.seats[2].health);

            // Headshot (40 dmg), Leg (12 dmg), Stomach (20 dmg), Torso (25 dmg => 0 HP)
            Assert.IsTrue(r.Play(0,0,3,0,3,BodyHitbox.EncodeMeters(0f),BodyHitbox.EncodeMeters(0.47f),12.8,2));
            Assert.AreEqual(50,r.State.seats[2].health);
            Assert.AreEqual("HEAD|40",r.State.lastZone);

            Assert.IsTrue(r.Play(0,0,4,0,3,BodyHitbox.EncodeMeters(-0.12f),BodyHitbox.EncodeMeters(-0.68f),13.2,2));
            Assert.AreEqual(38,r.State.seats[2].health);
            Assert.AreEqual("L LEG|12",r.State.lastZone);

            Assert.IsTrue(r.Play(0,0,5,0,3,BodyHitbox.EncodeMeters(0f),BodyHitbox.EncodeMeters(-0.25f),13.6,2));
            Assert.AreEqual(18,r.State.seats[2].health);
            Assert.AreEqual("STOMACH|20",r.State.lastZone);

            Assert.IsTrue(r.Play(0,0,6,0,3,500,500,14.0,2));
            Assert.AreEqual(0,r.State.seats[2].health);
            Assert.IsTrue(r.State.seats[2].Out);
            Assert.AreEqual(RoomPhase.Running,r.State.phase);

            // Finish host with 4 center torso shots (25 dmg each)
            for (int i=1;i<=4;i++)
                Assert.IsTrue(r.Play(1,0,i,0,1,500,500,15.0+i*.3,0));
            Assert.AreEqual(0,r.State.seats[0].health);
            Assert.AreEqual(RoomPhase.Finished,r.State.phase);
        }

        [Test]
        public void DuelMissNeverSelectsTheFirstRival()
        {
            var room = new RoomRules("123456", 2, true);
            room.Admit(0, RoomRules.Protocol, "Host", "123456");
            room.Admit(1, RoomRules.Protocol, "Guest", "123456");
            room.Ready(0, 0, true);
            room.Ready(1, 0, true);
            room.Start(0);
            room.Align(0, 0, true, 0);
            room.Align(1, 0, true, 0);
            room.Advance(3);

            // Even a valid zone is a miss without a distinct identified rival.
            Assert.IsTrue(room.Play(0, 0, 1, 0, 1, 500, 500, 4));
            Assert.IsTrue(room.Play(0, 0, 2, 0, 1, 500, 500, 5, 0));
            Assert.IsTrue(room.Play(0, 0, 3, 0, 1, 500, 500, 6, 7));
            Assert.AreEqual(27, room.State.seats[0].ammo);
            Assert.AreEqual(0, room.State.seats[0].score);
            Assert.AreEqual(100, room.State.seats[1].health);
            Assert.IsNull(room.State.lastHit);
        }

        [Test]
        public void BodyHitboxZonesReturnExactDamage()
        {
            Assert.IsTrue(BodyHitbox.EvaluateMeters(0f, 0.47f, out var p, out int d, out var l));
            Assert.AreEqual(BodyPart.Head, p); Assert.AreEqual(40, d); Assert.AreEqual("HEAD", l);
            Assert.IsTrue(BodyHitbox.EvaluateMeters(0f, 0.06f, out p, out d, out l));
            Assert.AreEqual(BodyPart.Torso, p); Assert.AreEqual(25, d);
            Assert.IsTrue(BodyHitbox.EvaluateMeters(0f, -0.25f, out p, out d, out l));
            Assert.AreEqual(BodyPart.Pelvis, p); Assert.AreEqual(20, d);
            Assert.IsTrue(BodyHitbox.EvaluateMeters(-0.31f, 0.04f, out p, out d, out l));
            Assert.AreEqual(BodyPart.LeftArm, p); Assert.AreEqual(10, d);
            Assert.IsTrue(BodyHitbox.EvaluateMeters(0.42f, -0.24f, out p, out d, out l));
            Assert.AreEqual(BodyPart.RightHand, p); Assert.AreEqual(10, d);
            Assert.IsTrue(BodyHitbox.EvaluateMeters(-0.42f, -0.24f, out p, out d, out l));
            Assert.AreEqual(BodyPart.LeftHand, p); Assert.AreEqual(10, d);
            Assert.IsTrue(BodyHitbox.EvaluateMeters(0.12f, -0.68f, out p, out d, out l));
            Assert.AreEqual(BodyPart.RightLeg, p); Assert.AreEqual(12, d);
            Assert.IsFalse(BodyHitbox.EvaluateMeters(0.95f, 0.95f, out p, out d, out _));
            Assert.AreEqual(BodyPart.None, p); Assert.AreEqual(0, d);
        }

        [Test]
        public void AtomicLootCollectionAndArenaMoveSync()
        {
            var r=new RoomRules("123456",2,true);
            r.Admit(0,RoomRules.Protocol,"Host","123456");
            r.Admit(1,RoomRules.Protocol,"Guest","123456");
            r.Ready(0,0,true);
            r.Ready(1,0,true);
            r.Start(0);
            r.Align(0,0,true,1);
            r.Align(1,0,true,1);
            r.Advance(4);

            Assert.AreEqual(2,r.State.loot.Length);
            Assert.IsTrue(r.Move(1,0,1.5f,0f,4.2f));
            Assert.AreEqual(1.5f,r.State.seats[1].px,.01f);
            Assert.IsFalse(r.Move(1,0,999f,0f,0f));

            // Ammo pack (id=1): first collector gets +30 reserve; second is rejected atomically.
            Assert.IsTrue(r.CollectLoot(0,0,1,5));
            Assert.AreEqual(120,r.State.seats[0].reserve);
            Assert.IsFalse(r.CollectLoot(1,0,1,5));

            // Health pack (id=2): full health rejected; damaged player heals +25 capped at 100.
            Assert.IsFalse(r.CollectLoot(1,0,2,5));
            r.Play(0,0,1,0,1,500,500,6,1);
            r.Play(0,0,2,0,1,500,500,6.3,1);
            Assert.AreEqual(50,r.State.seats[1].health);
            Assert.IsTrue(r.CollectLoot(1,0,2,7));
            Assert.AreEqual(75,r.State.seats[1].health);

            // Respawns after 10 seconds
            r.Advance(17.5);
            Assert.IsTrue(r.State.loot[0].active);
            Assert.IsTrue(r.State.loot[1].active);
        }
    }
}
