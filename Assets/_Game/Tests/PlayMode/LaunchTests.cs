using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using RealityStrike.Application;
using RealityStrike.Effects;
using RealityStrike.Presentation;

namespace RealityStrike.Tests
{
    public class LaunchTests
    {
        [UnityTest]
        public IEnumerator RoomsMenu()
        {
            SceneManager.LoadScene("MainMenu");
            yield return WaitForScene("MainMenu");
            Click("WI-FI ROOMS");
            yield return WaitForScene("NetworkSandbox");
            Assert.AreEqual(4,Object.FindObjectsByType<InputField>(FindObjectsInactive.Exclude).Length);
            yield return Preview("WiFi");
            Click("JOIN ROOM");
            yield return null;
            Click("BACK");
            yield return WaitForScene("MainMenu");
        }

        static IEnumerator WaitForScene(string name)
        {
            var deadline = Time.realtimeSinceStartup + 20;
            while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual(name, SceneManager.GetActiveScene().name);
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        static void Click(string caption)
        {
            Canvas.ForceUpdateCanvases();
            var button = Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude)
                .FirstOrDefault(b => b.name == caption || b.GetComponentInChildren<Text>()?.text == caption);
            Assert.IsNotNull(button, caption);
            var system = EventSystem.current;
            var e = new PointerEventData(system) { position = button.transform.position };
            var hits = new List<RaycastResult>();
            system.RaycastAll(e,hits);
            Assert.IsNotEmpty(hits,$"{caption} at {e.position}, screen {Screen.width}x{Screen.height}");
            Assert.AreEqual(button.gameObject,hits[0].gameObject,caption);
            ExecuteEvents.Execute(hits[0].gameObject,e,ExecuteEvents.pointerClickHandler);
        }

        // Only render the synthetic Editor scene. Never sample a handset camera.
        internal static IEnumerator Preview(string name, float waitSeconds = .45f)
        {
#if UNITY_EDITOR
            if (!System.Environment.GetCommandLineArgs().Contains("-trainingPreview")) yield break;
            var view = Camera.main;
            var canvas = GameObject.Find("Interface").GetComponent<Canvas>();
            var backdrop = GameObject.Find("Live texture")?.GetComponent<RawImage>();
            var output = RenderTexture.GetTemporary(1640,720,24);
            var saved = RenderTexture.active;
            var pixels = new Texture2D(output.width,output.height,TextureFormat.RGB24,false);
            try
            {
                view.targetTexture = output;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = view;
                canvas.planeDistance = view.nearClipPlane + .03f;
                canvas.sortingOrder = 10;
                if (backdrop)
                {
                    backdrop.texture = Texture2D.grayTexture;
                    backdrop.rectTransform.sizeDelta = new Vector2(1800,1000);
                    backdrop.enabled = true;
                }
                yield return new WaitForSeconds(waitSeconds);
                RenderTexture.active = output;
                pixels.ReadPixels(new Rect(0,0,output.width,output.height),0,0);
                pixels.Apply();
                System.IO.File.WriteAllBytes("Logs/M1-" + name + ".png", pixels.EncodeToPNG());
            }
            finally
            {
                if (backdrop) backdrop.enabled = false;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 0;
                canvas.worldCamera = null;
                view.targetTexture = null;
                RenderTexture.active = saved;
                RenderTexture.ReleaseTemporary(output);
                Object.Destroy(pixels);
            }
#endif
            yield return null;
        }

        [UnityTest]
        public IEnumerator PreviewEquipAndSwitchWithoutResettingRound()
        {
            const string key = "training.blaster.v1";
            int original = PlayerPrefs.GetInt(key,-1);
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return WaitForScene("MainMenu");
                Click("LOADOUT");
                yield return null;
                foreach (var caption in new[]{"SUNBEAM","COMET M","STRIKER L","VIPER 2011"})
                {
                    Click(caption);
                    yield return null;
                    Assert.AreEqual(caption,Object.FindAnyObjectByType<BlasterView>().Title);
                    Click("TEST FIRE");
                    yield return Preview("Loadout-" + caption.Replace(" ",""));
                }
                Click("EQUIP");
                yield return null;
                Assert.AreEqual(3,PlayerPrefs.GetInt(key));
                Click("CAMERA TRAINING");
                yield return WaitForScene("ARGameplay");
                var game = Object.FindAnyObjectByType<TrainingController>();
                Assert.AreEqual(3,game.SelectedModel);
                Assert.AreEqual(3,game.AliveDroneCount); // Wave 1 spawns 3 world-anchored drones!
                yield return Preview("Viper");
                // Test firing Viper 2011 + verify camera stays untouched & muzzle flash/recoil fires cleanly
                var pose = Camera.main.transform.rotation;
                var model = Object.FindAnyObjectByType<BlasterView>();
                var glove = model.GetComponentInChildren<TacticalHandRig>().GetComponentInChildren<SkinnedMeshRenderer>();
                Assert.IsNotNull(glove);
                Assert.AreEqual(2, glove.sharedMesh.blendShapeCount);
                var shell = model.transform.GetChild(0);
                var rest = shell.localRotation;
                game.Fire(game.TargetScreen);
                yield return null;
                Assert.Greater(Quaternion.Angle(rest,shell.localRotation),4f);
                Assert.Less(Quaternion.Angle(pose,Camera.main.transform.rotation),.001f);
                yield return Preview("ViperFire", 0.01f);
                Assert.AreEqual(10,game.Round.Score);
                Assert.AreEqual(29,game.Round.Ammo);
                Assert.AreEqual(2,game.AliveDroneCount);
                // Turn view right to bring off-screen right-side drone (68 deg) into screen & verify it becomes visible!
                game.TurnViewForTest(68f, 0f);
                yield return null;
                yield return null;
                var rightDroneScreen = game.GetSoloDroneScreen(2);
                Assert.Greater(rightDroneScreen.z, 0f);
                Assert.True(Camera.main.pixelRect.Contains(rightDroneScreen), $"Expected right drone on screen after turning right, got {rightDroneScreen}");
                yield return Preview("DroneRight");
                game.Fire(rightDroneScreen);
                Assert.AreEqual(20,game.Round.Score);
                // Test ADS iron sights
                game.ToggleAim();
                yield return new WaitForSeconds(.28f);
                yield return Preview("ViperADS");
                game.ToggleAim();
                // Test canted tactical reload animation mid-way
                Click("Reload");
                Click("Swap");
                Assert.AreEqual(3,game.SelectedModel);
                yield return Preview("ViperReload", .995f);
                yield return new WaitForSeconds(.85f);
                // Cycle through loadout models without resetting round (2 shots fired -> reserve 90 -> 88!)
                Click("Swap");
                Assert.AreEqual(0,game.SelectedModel);
                Assert.AreEqual(88,game.Round.Reserve);
                yield return Preview("Sunbeam");
                Click("Swap");
                Assert.AreEqual(1,game.SelectedModel);
                yield return Preview("Striker");
                game.ToggleAim();
                yield return new WaitForSeconds(.28f);
                yield return Preview("StrikerADS");
                game.ToggleAim();
                Click("Swap");
                Assert.AreEqual(2,game.SelectedModel);
                yield return Preview("Comet");
                Click("Swap");
                Assert.AreEqual(3,game.SelectedModel);
                var trigger = GameObject.Find("Fire");
                var pointer = new PointerEventData(EventSystem.current) { pointerId = 9 };
                ExecuteEvents.Execute(trigger,pointer,ExecuteEvents.pointerDownHandler);
                yield return new WaitForSeconds(.85f);
                ExecuteEvents.Execute(trigger,pointer,ExecuteEvents.pointerUpHandler);
                int afterHold = game.Round.Ammo;
                Assert.Less(afterHold,28);
                yield return new WaitForSeconds(.3f);
                Assert.AreEqual(afterHold,game.Round.Ammo);
                game.ExitToMenu();
                yield return WaitForScene("MainMenu");
            }
            finally
            {
                if (original<0) PlayerPrefs.DeleteKey(key); else PlayerPrefs.SetInt(key,original);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator CameraRoundSupportsTouchPauseReloadReplayAndExit()
        {
            yield return SceneManager.LoadSceneAsync("Bootstrap");
            yield return WaitForScene(Bootstrapper.Destination);
            yield return Preview("Menu");
            Click("HOW TO PLAY");
            yield return null;
            Click("GOT IT");
            yield return null;
            Click("CAMERA TRAINING");
            yield return WaitForScene("ARGameplay");
            var game = Object.FindAnyObjectByType<TrainingController>();
            Assert.True(game.Playing);
            yield return Preview("Round");
            var system = EventSystem.current;
            var e = new PointerEventData(system) { position = game.TargetScreen };
            var hits = new List<RaycastResult>();
            system.RaycastAll(e,hits);
            Assert.IsNotEmpty(hits);
            ExecuteEvents.Execute(hits[0].gameObject,e,ExecuteEvents.pointerDownHandler);
            Assert.AreEqual(10,game.Round.Score);
            Assert.AreEqual(29,game.Round.Ammo);
            Click("Reload");
            Assert.True(game.Round.Reloading);
            Click("Pause");
            var time = game.Round.SecondsLeft;
            game.FireCenter();
            yield return null;
            Assert.AreEqual(time,game.Round.SecondsLeft);
            Assert.IsFalse(game.Playing);
            Click("RESUME");
            yield return new WaitForSeconds(1.65f);
            Assert.AreEqual(30,game.Round.Ammo);
            Assert.AreEqual(89,game.Round.Reserve);
            var readout = GameObject.Find("Reload").GetComponentsInChildren<Text>()
                .Single(text => text.text.Contains("/"));
            Assert.AreEqual("30  /  89",readout.text);
            Click("Pause");
            yield return null;
            Click("RESTART");
            yield return null;
            Assert.AreEqual("30  /  90",readout.text);
            Click("Fire");
            Assert.AreEqual(29,game.Round.Ammo);
            try
            {
                Time.timeScale = 25f;
                var deadline = Time.realtimeSinceStartup + 24f;
                while (game.Playing && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.True(game.Round.Finished);
                Assert.AreEqual(0,game.Round.Health);
            }
            finally { Time.timeScale = 1; }
            // A panel enabled in Update receives its canvas depth at the end of the frame.
            yield return null;
            Click("PLAY AGAIN");
            yield return null;
            Assert.AreEqual(100,game.Round.Health);
            Assert.AreEqual(0,game.Round.Score);
            Click("Pause");
            yield return null;
            Click("MAIN MENU");
            yield return WaitForScene(Bootstrapper.Destination);
            Assert.IsNull(Object.FindAnyObjectByType<TrainingController>());
            Assert.AreEqual(1,Camera.allCamerasCount);
        }

        [UnityTest]
        public IEnumerator ARChoiceUsesEditorPreviewWithoutStartingHardware()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return WaitForScene("MainMenu");
            Click("AR TRAINING");
            yield return WaitForScene("ARGameplay");
            var game = Object.FindAnyObjectByType<TrainingController>();
            Assert.True(game.Playing);
            game.Fire(new Vector2(-1,-1));
            Assert.AreEqual(29,game.Round.Ammo);
            Assert.AreEqual(0,game.Round.Score);
            game.ExitToMenu();
            yield return WaitForScene("MainMenu");
        }

        [UnityTest]
        public IEnumerator BulletTouchSymbolAppearsOnHitForAboutOneSecond()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return WaitForScene("MainMenu");
            Click("CAMERA TRAINING");
            yield return WaitForScene("ARGameplay");
            var game = Object.FindAnyObjectByType<TrainingController>();
            Assert.True(game.Playing);
            game.Fire(game.TargetScreen);
            yield return null;
            var markers = Object.FindObjectsByType<ImpactMarker>(FindObjectsInactive.Exclude);
            Assert.IsNotEmpty(markers, "Expected bullet-touch ImpactMarker on shot");
            yield return new WaitForSeconds(1.1f);
            Assert.IsEmpty(Object.FindObjectsByType<ImpactMarker>(FindObjectsInactive.Exclude),
                "Expected bullet-touch ImpactMarker to expire after ~1s");
            game.ExitToMenu();
            yield return WaitForScene("MainMenu");
        }
    }
}
