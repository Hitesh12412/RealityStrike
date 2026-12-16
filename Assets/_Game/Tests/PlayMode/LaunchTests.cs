using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using RealityStrike.Application;

namespace RealityStrike.Tests
{
    public class LaunchTests
    {
        [UnityTest]
        public IEnumerator BootstrapOpensLaunchPanel()
        {
            yield return SceneManager.LoadSceneAsync("Bootstrap");
            var deadline = Time.realtimeSinceStartup + 15;
            while (SceneManager.GetActiveScene().name != Bootstrapper.Destination &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual(Bootstrapper.Destination, SceneManager.GetActiveScene().name);
            yield return null;
            var panel = Object.FindFirstObjectByType<Presentation.SafeArea>();
            Assert.IsNotNull(panel);
            Assert.IsTrue(panel.GetComponentsInChildren<Text>().Any(t =>
                t.font != null && t.text.Contains("LAUNCH OK")));
        }
    }
}
