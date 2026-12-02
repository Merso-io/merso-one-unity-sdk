using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Merso.One.Tests
{
    public class TrackTests
    {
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
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Track_EmptyEventName_Throws(string eventName)
        {
            Assert.Throws<ArgumentException>(() => MersoTelemetry.Track(TelemetryEventType.Behavioral, eventName));
            Assert.AreEqual(0, MersoTelemetry.PendingTracks.Count);
        }

        [Test]
        public void Track_BeforeInitialize_GoesToTheBuffer()
        {
            var id = MersoTelemetry.Track(TelemetryEventType.Behavioral, "BossEncounterStarted",
                new Dictionary<string, object> { ["boss_id"] = "dragon_02", ["attempt_no"] = 3 });

            Assert.IsFalse(MersoTelemetry.IsInitialized);
            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count);
            Assert.AreEqual(id, MersoTelemetry.PendingTracks[0].EventId);
            Assert.AreEqual(3, MersoTelemetry.PendingTracks[0].Payload["attempt_no"]);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Track_CustomName_BuildsAnEnvelope()
        {
            MersoTelemetry.Track(TelemetryEventType.Behavioral, "BossEncounterStarted",
                new Dictionary<string, object> { ["boss_id"] = "dragon_02" });

            var envelope = EnvelopeBuilder.Build(MersoTelemetry.PendingTracks[0]);

            Assert.AreEqual("BEHAVIORAL", envelope.EventType);
            Assert.AreEqual("BossEncounterStarted", envelope.EventName);
            Assert.AreEqual(MersoTelemetry.PendingTracks[0].EventId, envelope.EventId);
        }

        [Test]
        public void Track_NonPascalName_WarnsOnce()
        {
            LogAssert.Expect(LogType.Warning, new Regex("non_pascal_event_name.*boss_started"));

            MersoTelemetry.Track(TelemetryEventType.Behavioral, "boss_started");
            MersoTelemetry.Track(TelemetryEventType.Behavioral, "boss_started");

            Assert.AreEqual(2, MersoTelemetry.PendingTracks.Count);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Track_NestedPayload_WarnsOnce()
        {
            LogAssert.Expect(LogType.Warning, new Regex("nested_payload"));

            for (var i = 0; i < 3; i++)
            {
                MersoTelemetry.Track(TelemetryEventType.Behavioral, "InventoryOpened",
                    new Dictionary<string, object> { ["items"] = new List<string> { "sword" } });
            }

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Track_NonSnakeCaseKeys_WarnsOnce()
        {
            LogAssert.Expect(LogType.Warning, new Regex("non_snake_case_keys"));

            MersoTelemetry.Track(TelemetryEventType.Behavioral, "BossEncounterStarted",
                new Dictionary<string, object> { ["bossId"] = "dragon_02" });
            MersoTelemetry.Track(TelemetryEventType.Behavioral, "BossEncounterStarted",
                new Dictionary<string, object> { ["bossId"] = "dragon_03" });

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Track_WarningsStillKeepTheEvent()
        {
            LogAssert.Expect(LogType.Warning, new Regex("non_pascal_event_name"));
            LogAssert.Expect(LogType.Warning, new Regex("nested_payload"));
            LogAssert.Expect(LogType.Warning, new Regex("non_snake_case_keys"));

            var id = MersoTelemetry.Track(TelemetryEventType.Behavioral, "boss-started",
                new Dictionary<string, object> { ["Stats"] = new Dictionary<string, object> { ["hp"] = 10 } });

            Assert.AreEqual(id, MersoTelemetry.PendingTracks[0].EventId);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Check_MatchesTheServerConventions()
        {
            CollectionAssert.IsEmpty(TrackValidation.Check("LevelFailed2", new Dictionary<string, object>
            {
                ["level_id"] = "w1_l3",
                ["attempt_no"] = 3,
                ["time_sec"] = 12.5f,
                ["is_boss"] = true,
                ["reason"] = null,
            }));

            CollectionAssert.AreEqual(new[] { TrackValidation.NonPascalEventName },
                TrackValidation.Check("levelFailed", null));
            CollectionAssert.AreEqual(new[] { TrackValidation.NestedPayload },
                TrackValidation.Check("LevelFailed", new Dictionary<string, object> { ["ids"] = new[] { 1, 2 } }));
            CollectionAssert.AreEqual(new[] { TrackValidation.NonSnakeCaseKeys },
                TrackValidation.Check("LevelFailed", new Dictionary<string, object> { ["level__id"] = "x" }));
            CollectionAssert.AreEqual(new[] { TrackValidation.NonSnakeCaseKeys },
                TrackValidation.Check("LevelFailed", new Dictionary<string, object> { ["_level"] = "x" }));
        }
    }
}
