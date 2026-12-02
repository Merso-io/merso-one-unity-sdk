using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Merso.One.Tests
{
    public class SessionTrackerTests
    {
        float now;
        readonly List<GameObject> hosts = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            MersoTelemetryTesting.Reset();
            now = 0f;
            MersoSessionTrackerTesting.SetClock(() => now);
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
        public IEnumerator Sequence_StartHeartbeatPauseResumeQuit()
        {
            var tracker = AddTracker("Tracker");
            yield return null;

            Assert.AreEqual(new[] { "SessionStarted" }, Names());
            var started = MersoTelemetry.PendingTracks[0];
            Assert.AreEqual(TelemetryEventType.Session, started.Type);
            Assert.AreEqual(MersoTelemetry.SessionId, started.SessionId);
            Assert.AreEqual("PC", started.Payload["platform"]);
            Assert.IsFalse(string.IsNullOrEmpty((string)started.Payload["device"]));
            Assert.IsFalse(string.IsNullOrEmpty((string)started.Payload["app_version"]));

            now = 30f;
            yield return null;
            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count);

            now = 61f;
            yield return null;
            Assert.AreEqual("SessionHeartbeat", Last().EventName);
            Assert.AreEqual(61, Last().Payload["elapsed_sec"]);

            now = 70f;
            tracker.SendMessage("OnApplicationPause", true);
            Assert.AreEqual("AppBackgrounded", Last().EventName);
            Assert.IsNull(Last().Payload);

            now = 80f;
            tracker.SendMessage("OnApplicationPause", false);
            Assert.AreEqual("AppForegrounded", Last().EventName);

            now = 100f;
            tracker.SendMessage("OnApplicationQuit");
            Assert.AreEqual("SessionEnded", Last().EventName);
            Assert.AreEqual("normal", Last().Payload["reason"]);
            Assert.AreEqual(100, Last().Payload["duration_sec"]);
            Assert.IsFalse(PlayerPrefs.HasKey(MersoSessionTracker.OpenSessionKey));

            CollectionAssert.AreEqual(new[]
            {
                "SessionStarted", "SessionHeartbeat", "AppBackgrounded", "AppForegrounded", "SessionEnded",
            }, Names());
            Assert.IsTrue(MersoTelemetry.PendingTracks.All(t => t.SessionId == started.SessionId));
        }

        [UnityTest]
        public IEnumerator Resume_AfterTimeout_EndsAndStartsANewSession()
        {
            var tracker = AddTracker("Tracker");
            yield return null;
            var firstSession = MersoTelemetry.SessionId;

            now = 10f;
            tracker.SendMessage("OnApplicationPause", true);
            now = 10f + 1801f;
            tracker.SendMessage("OnApplicationPause", false);

            CollectionAssert.AreEqual(new[]
            {
                "SessionStarted", "AppBackgrounded", "SessionEnded", "SessionStarted",
            }, Names());

            var ended = MersoTelemetry.PendingTracks[2];
            Assert.AreEqual("timeout", ended.Payload["reason"]);
            Assert.AreEqual(10, ended.Payload["duration_sec"]);
            Assert.AreEqual(firstSession, ended.SessionId);

            Assert.AreNotEqual(firstSession, MersoTelemetry.SessionId);
            Assert.AreEqual(MersoTelemetry.SessionId, Last().SessionId);
            Assert.AreEqual(MersoTelemetry.SessionId, EnvelopeBuilder.Build(Last()).SessionId);
            Assert.AreEqual(firstSession, EnvelopeBuilder.Build(ended).SessionId);
        }

        [UnityTest]
        public IEnumerator Resume_BeforeTimeout_KeepsTheSession()
        {
            var tracker = AddTracker("Tracker");
            yield return null;
            var session = MersoTelemetry.SessionId;

            now = 10f;
            tracker.SendMessage("OnApplicationPause", true);
            now = 1800f;
            tracker.SendMessage("OnApplicationPause", false);

            Assert.AreEqual("AppForegrounded", Last().EventName);
            Assert.AreEqual(session, MersoTelemetry.SessionId);
        }

        [UnityTest]
        public IEnumerator Start_WithUnclosedSession_SendsCrashWithThePreviousSessionId()
        {
            PlayerPrefs.SetString(MersoSessionTracker.OpenSessionKey, "11111111-1111-4111-8111-111111111111|42");

            AddTracker("Tracker");
            yield return null;

            CollectionAssert.AreEqual(new[] { "SessionEnded", "SessionStarted" }, Names());
            var crash = MersoTelemetry.PendingTracks[0];
            Assert.AreEqual("crash", crash.Payload["reason"]);
            Assert.AreEqual(42, crash.Payload["duration_sec"]);
            Assert.AreEqual("11111111-1111-4111-8111-111111111111", crash.SessionId);
            Assert.AreEqual("11111111-1111-4111-8111-111111111111", EnvelopeBuilder.Build(crash).SessionId);
            Assert.AreEqual(MersoTelemetry.SessionId, MersoTelemetry.PendingTracks[1].SessionId);
            StringAssert.StartsWith(MersoTelemetry.SessionId + "|",
                PlayerPrefs.GetString(MersoSessionTracker.OpenSessionKey));
        }

        [UnityTest]
        public IEnumerator SecondTracker_IsDisabledWithAWarning()
        {
            var first = AddTracker("First").GetComponent<MersoSessionTracker>();
            LogAssert.Expect(LogType.Warning, new Regex("already a MersoSessionTracker"));
            var second = AddTracker("Second").GetComponent<MersoSessionTracker>();
            yield return null;

            Assert.AreSame(first, MersoSessionTracker.Instance);
            Assert.IsFalse(second.enabled);
            Assert.AreEqual(new[] { "SessionStarted" }, Names());
        }

        [UnityTest]
        public IEnumerator Tracker_SurvivesSceneChangesByDefault()
        {
            var tracker = AddTracker("Tracker");
            yield return null;

            Assert.AreEqual("DontDestroyOnLoad", tracker.scene.name);
        }

        GameObject AddTracker(string name)
        {
            var host = new GameObject(name);
            hosts.Add(host);
            host.AddComponent<MersoSessionTracker>();
            return host;
        }

        static string[] Names()
        {
            return MersoTelemetry.PendingTracks.Select(t => t.EventName).ToArray();
        }

        static PendingTrack Last()
        {
            return MersoTelemetry.PendingTracks[MersoTelemetry.PendingTracks.Count - 1];
        }
    }
}
