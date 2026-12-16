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

            // Must still hit cleanly well past the 5-second Drone Rush window.
            // Outer shield hit (x=590) deals 20 dmg; center crit (x=500) deals 25 dmg.
            Assert.IsTrue(r.Play(0,0,1,0,1,590,500,12.0,2));
            Assert.AreEqual(80,r.State.seats[2].health);
            Assert.AreEqual(100,r.State.seats[1].health);
            Assert.AreEqual(20,r.State.seats[0].score);
            Assert.AreEqual("Host",r.State.lastTag);
            Assert.AreEqual("Bravo",r.State.lastHit);

            for (int i=2;i<=5;i++)
                Assert.IsTrue(r.Play(0,0,i,0,1,500,500,12.0+i*.3,2));
            Assert.AreEqual(0,r.State.seats[2].health);
            Assert.IsTrue(r.State.seats[2].Out);
            Assert.AreEqual(RoomPhase.Running,r.State.phase);

            for (int i=1;i<=4;i++)
                Assert.IsTrue(r.Play(1,0,i,0,1,500,500,15.0+i*.3,0));
            Assert.AreEqual(0,r.State.seats[0].health);
            Assert.AreEqual(RoomPhase.Finished,r.State.phase);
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
