using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using RealityStrike.Domain;
using RealityStrike.Networking;
using RealityStrike.Presentation;
using UnityEngine.SceneManagement;

namespace RealityStrike.Tests
{
    public class LanTests
    {
        static IEnumerator Until(System.Func<bool> condition,LanRoomService peer,string step)
        {
            float deadline=Time.realtimeSinceStartup+12;
            while (!condition() && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsTrue(condition(),step+" "+peer.Error);
        }

        [UnityTest]
        public IEnumerator DirectRoom()
        {
            yield return SceneManager.LoadSceneAsync("NetworkSandbox");
            var host=Object.FindAnyObjectByType<LanRoomService>();
            var client=new GameObject("TestClient").AddComponent<LanRoomService>();
            Object.DontDestroyOnLoad(client.gameObject);
            try
            {
                const string ip="127.0.0.1";
                const ushort port=35779;
                host.Open(true,ip,port,"One","123456");
                Assert.IsNotNull(host.State,host.Error);
                client.Open(false,ip,port,"Two","999999");
                yield return Until(()=>!client.Busy,client,"rejection");
                StringAssert.Contains("PIN",client.Error);
                yield return null;
                client.Open(false,ip,port,"Two","123456");
                yield return Until(()=>client.State?.seats.Length==2,client,"roster");
                Assert.AreEqual("Two",host.State.seats[1].alias);
                Assert.AreEqual("One",client.State.seats[0].alias);
                host.Ready(true);
                client.Ready(true);
                yield return Until(()=>host.State.CanStart,host,"ready");
                host.Begin();
                yield return Until(()=>client.State?.phase==RoomPhase.Countdown,client,"countdown");
                yield return Until(()=>client.State?.phase==RoomPhase.Running,client,"start");
                Assert.AreEqual(host.State.endTime,client.State.endTime,.01);
                var game=Object.FindAnyObjectByType<TrainingController>();
                Assert.IsNotNull(game,"Gameplay scene must open on Start");
                yield return Until(()=>game.Playing,host,"playable");
                yield return null;
                game.Fire(game.TargetScreen);
                yield return Until(()=>client.State?.seats[0].score==10,client,"host score");
                yield return new WaitForSeconds(.6f);
                var state=client.State;
                client.Play(1,Mathf.RoundToInt((float)state.X(client.Now)*1000),
                    Mathf.RoundToInt((float)state.Y(client.Now)*1000));
                yield return Until(()=>host.State.seats[1].score==10,host,"client score");
                game.Reload();
                yield return Until(()=>client.State?.seats[0].ammo==30 && client.State.seats[0].reserve==89,client,"reload");
                yield return LaunchTests.Preview("DroneRush");
                client.Close();
                yield return Until(()=>host.State.phase==RoomPhase.Aborted,host,"abort");
                yield return null;
                host.ResetLobby();
                yield return Until(()=>SceneManager.GetActiveScene().name=="NetworkSandbox",host,"rematch");
                yield return null;
                Assert.AreEqual(0,host.State.seats[0].score);
                client.Open(false,ip,port,"Two","123456");
                yield return Until(()=>client.State?.seats.Length==2,client,"rejoin");
                host.Close();
                yield return Until(()=>!client.Busy,client,"shutdown");
                Assert.IsNotEmpty(client.Error);
            }
            finally
            {
                client.Close();
                host.Close();
                Object.Destroy(client.gameObject);
                Object.Destroy(host.gameObject);
            }
        }
    }
}
