using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TestTools;

namespace Merso.One.Tests
{
    /// <summary>
    /// PlayMode. A UnityEvent wired to Send() (as a Button.onClick would be) leaves the
    /// configured event in the queue.
    /// </summary>
    public class EventEmitterPlayTests
    {
        static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        readonly List<GameObject> hosts = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            MersoTelemetryTesting.Reset();
            MersoTelemetryTesting.SetConfigLoader(() => null);
        }

        [TearDown]
        public void TearDown()
        {
            MersoTelemetryTesting.Reset();
            foreach (var host in hosts)
            {
                if (host != null)
                {
                    Object.Destroy(host);
                }
            }

            hosts.Clear();
        }

        [UnityTest]
        public IEnumerator ButtonClick_LeavesTheEventInTheQueue()
        {
            var go = new GameObject("emitter");
            hosts.Add(go);
            var emitter = go.AddComponent<MersoEventEmitter>();
            yield return null;

            SetField(emitter, "eventId", CatalogEventId.LevelUp);
            typeof(MersoEventEmitter).GetMethod("OnValidate", Private).Invoke(emitter, null);
            emitter.Set("new_level", 5).Set("xp_total", 1200);

            // Stand-in for Button.onClick: a UnityEvent that calls Send().
            var click = new UnityEvent();
            click.AddListener(() => emitter.Send());
            click.Invoke();
            yield return null;

            var queued = MersoTelemetry.PendingTracks.Single();
            Assert.AreEqual("LevelUp", queued.EventName);
            Assert.AreEqual(5, queued.Payload["new_level"]);
            Assert.AreEqual(1200, queued.Payload["xp_total"]);
        }

        static void SetField(object target, string name, object value)
        {
            target.GetType().GetField(name, Private).SetValue(target, value);
        }
    }
}
