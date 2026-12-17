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
        // Assertions in nested coroutines may bypass the outer finally block.
        [UnityTearDown]
        public IEnumerator CloseTestPeers()
        {
            foreach (var room in Object.FindObjectsByType<LanRoomService>(FindObjectsInactive.Include))
            {
                room.Close();
                Object.Destroy(room.gameObject);
            }
            yield return null;
        }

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

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator DuelRoomHealthReductionAndAds()
        {
            yield return SceneManager.LoadSceneAsync("NetworkSandbox");
            var host=Object.FindAnyObjectByType<LanRoomService>();
            var client=new GameObject("DuelClient").AddComponent<LanRoomService>();
            Object.DontDestroyOnLoad(client.gameObject);
            try
            {
                const string ip="127.0.0.1";
                const ushort port=35781;
                host.Open(true,ip,port,"HostOne","123456",2,true);
                Assert.IsNotNull(host.State,host.Error);
                client.Open(false,ip,port,"RivalTwo","123456");
                yield return Until(()=>client.State?.seats.Length==2,client,"duel roster");
                host.Ready(true);
                client.Ready(true);
                yield return Until(()=>host.State.CanStart,host,"duel ready");
                host.Begin();
                yield return Until(()=>client.State?.phase==RoomPhase.Aligning,client,"duel align");
                yield return Until(()=>Object.FindAnyObjectByType<TrainingController>()!=null,host,"duel scene");
                var game=Object.FindAnyObjectByType<TrainingController>();
                Assert.IsNotNull(game);
                yield return null;
                var feed = Object.FindAnyObjectByType<AR.TrainingCamera>().Poses;
                void ShowPlayer(float x = .5f) => feed.Preview(PoseTests.Standing(x), new[] { Vector3.one });
                ShowPlayer();
                client.Align(true);
                yield return Until(()=>client.State?.phase==RoomPhase.Countdown,client,"duel countdown");
                yield return Until(()=>client.State?.phase==RoomPhase.Running,client,"duel running");
                yield return Until(()=>game.Playing,host,"duel playable");

                ShowPlayer();
                yield return null;
                // There is no fixed collider behind the player.
                var rigs = Object.FindObjectsByType<InvisibleBodyRig>(FindObjectsInactive.Exclude);
                Assert.AreEqual(1, rigs.Length, "Expected one invisible body rig for rival");
                Assert.IsEmpty(rigs[0].GetComponentsInChildren<MeshRenderer>(true), "Body hitbox boxes must remain strictly invisible!");

                Assert.IsEmpty(rigs[0].GetComponentsInChildren<Collider>(true));
                ShowPlayer();
                var handPt = game.GetRivalBodyPartScreen(0, BodyPart.LeftHand);
                game.Fire(handPt);
                yield return Until(() => client.State?.seats[1].health == 90, client, "hand 10 dmg hit");
                Assert.AreEqual(10, client.State.seats[0].score);
                Assert.AreEqual("L HAND|10", client.State.lastZone);

                // 2. Toggle ADS (preserves camera pose) & fire center TORSO -> 25 damage (90 -> 65)
                var camRot = Camera.main.transform.rotation;
                game.ToggleAim();
                yield return new WaitForSeconds(.28f);
                var blaster = Object.FindAnyObjectByType<Effects.BlasterView>();
                Assert.Greater(blaster.AimBlend, .5f);
                Assert.Less(Quaternion.Angle(camRot, Camera.main.transform.rotation), .001f);

                ShowPlayer();
                game.FireCenter();
                yield return Until(() => client.State?.seats[1].health == 65, client, "torso 25 dmg hit");
                Assert.AreEqual(35, client.State.seats[0].score);
                yield return LaunchTests.Preview("CameraDuel");

                // Reuse the original reticle after a sidestep, then with the player out of view.
                yield return new WaitForSeconds(.32f);
                ShowPlayer(.72f);
                game.FireCenter();
                Assert.AreEqual(65, host.State.seats[1].health);
                yield return new WaitForSeconds(.32f);
                game.ToggleAim();
                var moved = Camera.main.ViewportToScreenPoint(new Vector3(.72f, .5f, 1));
                ShowPlayer(.72f);
                game.Fire(moved);
                yield return Until(() => client.State?.seats[1].health == 40, client, "new position");
                yield return new WaitForSeconds(.32f);
                ShowPlayer(.72f);
                feed.Preview(System.Array.Empty<float>(), System.Array.Empty<Vector3>());
                game.Fire(moved);
                Assert.AreEqual(40, host.State.seats[1].health);
                yield return new WaitForSeconds(.32f);
                ShowPlayer();
                game.RecenterDuelTargets();
                yield return Until(() => client.State?.phase == RoomPhase.Aligning, client, "reacquire");
                yield return new WaitForSeconds(.3f);
                client.Align(true);
                ShowPlayer();
                yield return Until(() => game.Playing, host, "reacquired");
                game.FireCenter();
                Assert.AreEqual(40, host.State.seats[1].health, "A stale observation must miss");
                yield return new WaitForSeconds(5.2f);
                ShowPlayer();
                var headPt = game.GetRivalBodyPartScreen(0, BodyPart.Head);
                game.Fire(headPt);
                yield return Until(() => client.State?.seats[1].health == 0, client, "post-5s head 40 dmg hit");
                Assert.AreEqual("HEAD|40", client.State.lastZone);
            }
            finally
            {
                client.Close();
                host.Close();
                Object.Destroy(client.gameObject);
                Object.Destroy(host.gameObject);
            }
        }
#endif
    }
}
