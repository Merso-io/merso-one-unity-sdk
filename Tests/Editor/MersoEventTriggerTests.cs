using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Merso.One.Tests
{
    /// <summary>
    /// Each trigger flag, the cooldown, sendOnce and the tag filter go through Fire with a fake clock.
    /// </summary>
    public class MersoEventTriggerTests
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
                    UnityEngine.Object.DestroyImmediate(host);
                }
            }

            hosts.Clear();
        }

        [Test]
        public void Fire_EachActiveFlagSendsOnce()
        {
            foreach (MersoTrigger flag in Enum.GetValues(typeof(MersoTrigger)))
            {
                if (flag == MersoTrigger.None)
                {
                    continue;
                }

                var before = MersoTelemetry.PendingTracks.Count;
                var trigger = NewTrigger(flag);
                var other = Track(new GameObject(flag.ToString()));

                Assert.IsTrue(trigger.Fire(flag, other), flag.ToString());
                Assert.AreEqual(before + 1, MersoTelemetry.PendingTracks.Count, flag.ToString());

                var inactive = flag == MersoTrigger.Start ? MersoTrigger.OnEnable : MersoTrigger.Start;
                Assert.IsFalse(trigger.Fire(inactive, other), flag + " also fired " + inactive);
            }
        }

        [Test]
        public void Fire_NoneDoesNotSend()
        {
            var trigger = NewTrigger(MersoTrigger.Start);
            Assert.IsFalse(trigger.Fire(MersoTrigger.None, null));
            Assert.AreEqual(0, MersoTelemetry.PendingTracks.Count);
        }

        [Test]
        public void Fire_CooldownBlocksUntilTheWindowPasses()
        {
            var trigger = NewTrigger(MersoTrigger.Start, cooldownSec: 5f);
            var now = 10f;
            trigger.clock = () => now;

            Assert.IsTrue(trigger.Fire(MersoTrigger.Start, null));
            now = 14.9f;
            Assert.IsFalse(trigger.Fire(MersoTrigger.Start, null));
            now = 15f;
            Assert.IsTrue(trigger.Fire(MersoTrigger.Start, null));
            Assert.AreEqual(2, MersoTelemetry.PendingTracks.Count);
        }

        [Test]
        public void Fire_SendOnceIgnoresLaterTriggers()
        {
            var trigger = NewTrigger(MersoTrigger.OnEnable, sendOnce: true);

            Assert.IsTrue(trigger.Fire(MersoTrigger.OnEnable, null));
            Assert.IsFalse(trigger.Fire(MersoTrigger.OnEnable, null));
            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count);
        }

        [Test]
        public void Fire_TagFiltersContactsOnly()
        {
            var trigger = NewTrigger(MersoTrigger.TriggerEnter, requiredTag: "Player");
            var player = Track(new GameObject("player"));
            player.tag = "Player";
            var other = Track(new GameObject("other"));

            Assert.IsFalse(trigger.Fire(MersoTrigger.TriggerEnter, null));
            Assert.IsFalse(trigger.Fire(MersoTrigger.TriggerEnter, other));
            Assert.IsTrue(trigger.Fire(MersoTrigger.TriggerEnter, player));
            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count);

            var start = NewTrigger(MersoTrigger.Start, requiredTag: "Player");
            Assert.IsTrue(start.Fire(MersoTrigger.Start, null));
        }

        [Test]
        public void Fire_WithoutEmitter_WarnsAndDoesNotSend()
        {
            var go = Track(new GameObject("trigger"));
            var trigger = go.AddComponent<MersoEventTrigger>();
            SetField(trigger, "triggers", MersoTrigger.Start);

            LogAssert.Expect(LogType.Warning, new Regex("has no Event Emitter"));
            Assert.IsFalse(trigger.Fire(MersoTrigger.Start, null));
            Assert.AreEqual(0, MersoTelemetry.PendingTracks.Count);
        }

        MersoEventTrigger NewTrigger(MersoTrigger triggers, string requiredTag = "", float cooldownSec = 0f, bool sendOnce = false)
        {
            var go = Track(new GameObject("trigger"));
            var emitter = go.AddComponent<MersoEventEmitter>();
            SetField(emitter, "eventId", CatalogEventId.AppBackgrounded);

            var trigger = go.AddComponent<MersoEventTrigger>();
            SetField(trigger, "emitter", emitter);
            SetField(trigger, "triggers", triggers);
            SetField(trigger, "requiredTag", requiredTag);
            SetField(trigger, "cooldownSec", cooldownSec);
            SetField(trigger, "sendOnce", sendOnce);
            return trigger;
        }

        GameObject Track(GameObject go)
        {
            hosts.Add(go);
            return go;
        }

        static void SetField(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, Private);
            Assert.IsNotNull(field, name);
            field.SetValue(target, value);
        }
    }
}
