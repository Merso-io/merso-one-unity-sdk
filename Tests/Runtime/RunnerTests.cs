using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Merso.One.Tests
{
    public class RunnerTests
    {
        MersoTelemetryConfig config;

        [TearDown]
        public void TearDown()
        {
            MersoTelemetryTesting.Reset();
            if (config != null)
            {
                Object.Destroy(config);
                config = null;
            }
        }

        [UnityTest]
        public IEnumerator Runner_SurvivesTheActiveSceneChanging()
        {
            config = ScriptableObject.CreateInstance<MersoTelemetryConfig>();
            MersoTelemetry.Initialize(config);

            var runner = MersoTelemetryRunner.Instance;
            Assert.IsNotNull(runner);
            var id = runner.GetInstanceID();
            Assert.AreEqual("DontDestroyOnLoad", runner.gameObject.scene.name);

            var next = SceneManager.CreateScene("MersoTelemetry_Ddol");
            SceneManager.SetActiveScene(next);
            yield return null;

            Assert.IsNotNull(MersoTelemetryRunner.Instance);
            Assert.AreEqual(id, MersoTelemetryRunner.Instance.GetInstanceID());
            Assert.AreEqual("DontDestroyOnLoad", MersoTelemetryRunner.Instance.gameObject.scene.name);
        }
    }
}
