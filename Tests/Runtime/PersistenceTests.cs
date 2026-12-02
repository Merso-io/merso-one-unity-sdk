using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Merso.One.Tests
{
    public class PersistenceTests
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
        public IEnumerator Pause_WritesThePendingEvents()
        {
            MersoTelemetryTesting.Reset();
            // Reset destroys the runner at the end of the frame; Initialize must find a fresh one.
            yield return null;

            var store = new MemoryEventStore();
            MersoTelemetryTesting.SetEventStore(store);
            // Without an API key nothing is sent, so the event only leaves memory through the pause.
            config = ScriptableObject.CreateInstance<MersoTelemetryConfig>();
            MersoTelemetry.Initialize(config);
            var id = MersoTelemetry.Track(TelemetryEventType.Session, "AppBackgrounded");
            yield return null;

            MersoTelemetryRunner.Instance.SendMessage("OnApplicationPause", true);

            Assert.AreEqual(1, store.Saved.Count);
            Assert.AreEqual(id, store.Saved[0].EventId);
            Assert.AreEqual(MersoTelemetry.SessionId, store.Saved[0].SessionId);
        }
    }
}
