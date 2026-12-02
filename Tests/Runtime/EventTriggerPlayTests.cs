using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Merso.One.Tests
{
    /// <summary>
    /// PlayMode. Start and a physics trigger volume call Send without a UnityEvent.
    /// </summary>
    public class EventTriggerPlayTests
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
        public IEnumerator Start_LeavesTheEventInTheQueue()
        {
            var go = new GameObject("trigger-start");
            hosts.Add(go);
            var emitter = go.AddComponent<MersoEventEmitter>();
            SetField(emitter, "eventId", CatalogEventId.AppForegrounded);
            var trigger = go.AddComponent<MersoEventTrigger>();
            SetField(trigger, "emitter", emitter);
            SetField(trigger, "triggers", MersoTrigger.Start);

            yield return null;

            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count);
            Assert.AreEqual("AppForegrounded", MersoTelemetry.PendingTracks[0].EventName);
        }

#if MERSO_PHYSICS
        [UnityTest]
        public IEnumerator TriggerEnter_LeavesTheEventInTheQueue()
        {
            var zone = new GameObject("zone");
            hosts.Add(zone);
            var emitter = zone.AddComponent<MersoEventEmitter>();
            SetField(emitter, "eventId", CatalogEventId.AppBackgrounded);
            var trigger = zone.AddComponent<MersoEventTrigger>();
            SetField(trigger, "emitter", emitter);
            SetField(trigger, "triggers", MersoTrigger.TriggerEnter);
            var box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = Vector3.one;
            var zoneBody = zone.AddComponent<Rigidbody>();
            zoneBody.isKinematic = true;
            zoneBody.useGravity = false;

            var mover = new GameObject("mover");
            hosts.Add(mover);
            mover.transform.position = new Vector3(0f, 2f, 0f);
            mover.AddComponent<BoxCollider>();
            var body = mover.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.velocity = Vector3.down * 4f;

            for (var i = 0; i < 60 && MersoTelemetry.PendingTracks.Count == 0; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.Greater(MersoTelemetry.PendingTracks.Count, 0, "TriggerEnter did not send.");
            Assert.AreEqual("AppBackgrounded", MersoTelemetry.PendingTracks[0].EventName);
        }
#endif

        static void SetField(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, Private);
            Assert.IsNotNull(field, name);
            field.SetValue(target, value);
        }
    }
}
