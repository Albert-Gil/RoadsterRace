using System.Collections;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Game.Flow;
using RoadsterRace.Runtime;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RoadsterRace.Tests.PlayMode
{
    public sealed class BootstrapSceneTests
    {
        [UnityTest]
        public IEnumerator BootstrapSceneLoadsWithOneLdrCameraAndNoPostProcessing()
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            yield return null;
            yield return null;

            Assert.AreEqual("Bootstrap", SceneManager.GetActiveScene().name);
            Camera[] cameras = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            Assert.AreEqual(1, cameras.Length);
            Assert.IsFalse(cameras[0].allowHDR);
            var cameraData = cameras[0].GetComponent<UniversalAdditionalCameraData>();
            Assert.IsNotNull(cameraData);
            Assert.IsFalse(cameraData.renderPostProcessing);
            BootstrapInfo app = Object.FindObjectsByType<BootstrapInfo>(FindObjectsSortMode.None).Single();
            Assert.AreEqual(GamePhase.Diagnostics, app.Flow.Current, "the test scene, until there is a Home screen");
            Assert.AreEqual(GamePhase.Welcome, app.Flow.Origin);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
