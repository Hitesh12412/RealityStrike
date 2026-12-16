using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using RealityStrike.Domain;
using RealityStrike.Networking;

namespace RealityStrike.Tests
{
    // Optional integration test. Supply host and invite through the local environment only.
    public class DeviceRoomTests
    {
        [UnityTest]
        public IEnumerator JoinPhoneHost()
        {
            var address=Environment.GetEnvironmentVariable("RS_TEST_ADDRESS");
            if (string.IsNullOrEmpty(address)) Assert.Ignore("Requires a live phone host.");
            var peer=new GameObject("Editor participant").AddComponent<LanRoomService>();
            try
            {
                peer.Open(false,address,7777,"Studio",Environment.GetEnvironmentVariable("RS_TEST_PIN"));
                var deadline=Time.realtimeSinceStartup+15;
                while (peer.Busy && peer.State==null && Time.realtimeSinceStartup<deadline) yield return null;
                Assert.IsNotNull(peer.State,peer.Error);
                Assert.AreEqual(2,peer.State.seats.Length);
                peer.Ready(true);
                Debug.Log("Phone test joined and requested ready");
                deadline=Time.realtimeSinceStartup+90;
                bool played=false;
                while (peer.State!=null && Time.realtimeSinceStartup<deadline)
                {
                    if (peer.State.phase==RoomPhase.Aligning) peer.Align(true);
                    if (peer.State.phase==RoomPhase.Running && !played)
                    {
                        played=true;
                        Debug.Log("Phone test running");
                    }
                    if (peer.State.phase==RoomPhase.Finished) break;
                    yield return null;
                }
                Assert.IsTrue(played);
                Assert.AreEqual(RoomPhase.Finished,peer.State?.phase);
            }
            finally
            {
                peer.Close();
                UnityEngine.Object.Destroy(peer.gameObject);
            }
        }
    }
}
