using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEngine;
using RealityStrike.Application;
using RealityStrike.Presentation;

namespace RealityStrike.Tests
{
    public class SetupTests
    {
        [Test]
        public void LaunchScenesAreIncluded()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).ToArray();
            Assert.AreEqual(7, scenes.Length);
            Assert.AreEqual("Assets/_Game/Scenes/Bootstrap.unity", scenes[0].path);
            Assert.AreEqual("Assets/_Game/Scenes/" + Bootstrapper.Destination + ".unity", scenes[1].path);
            foreach (var scene in scenes)
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path));
            var panel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Launch.prefab");
            Assert.IsNotNull(panel.GetComponentInChildren<SafeArea>());
        }

        [TestCase(BuildTargetGroup.Android, "ARCoreLoader")]
        [TestCase(BuildTargetGroup.iOS, "ARKitLoader")]
        public void ProvidersWaitForExplicitStart(BuildTargetGroup group, string loader)
        {
            var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);
            Assert.IsFalse(settings.InitManagerOnStart);
            Assert.IsTrue(settings.Manager.activeLoaders.Any(l => l && l.GetType().Name == loader));
        }
    }
}
