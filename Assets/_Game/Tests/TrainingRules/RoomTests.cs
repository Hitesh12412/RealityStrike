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
            Assert.IsTrue(r.Advance(34));
            Assert.AreEqual(RoomPhase.Finished,r.State.phase);
            Assert.IsTrue(r.Reset());
            Assert.IsFalse(r.Ready(1,0,true));
            Assert.IsFalse(r.State.CanStart);
        }

        [TestCase("192.168.0.1",true)]
        [TestCase("10.2.3.4",true)]
        [TestCase("172.32.2.3",false)]
        [TestCase("192.168.0.256",false)]
        [TestCase("8.8.8.8",false)]
        [TestCase("10.0.1",false)]
        public void ValidateAddress(string value,bool expected) => Assert.AreEqual(expected,RoomRules.LanAddress(value));
    }
}
