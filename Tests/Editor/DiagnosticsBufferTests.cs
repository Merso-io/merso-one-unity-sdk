using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Merso.One.Tests
{
    /// <summary>
    /// The diagnostics buffer keeps the last 500 events, updates a row through its lifecycle and
    /// is fed by the queue end to end.
    /// </summary>
    public class DiagnosticsBufferTests
    {
        const string Key = "test-key";

        FakeTransport transport;
        MersoTelemetryConfig config;

        [SetUp]
        public void SetUp()
        {
            MersoTelemetryTesting.Reset();
            DiagnosticsBuffer.Clear();
            transport = new FakeTransport();
            MersoTelemetryTesting.SetTransport(transport);
            config = ScriptableObject.CreateInstance<MersoTelemetryConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            MersoTelemetryTesting.Reset();
            DiagnosticsBuffer.Clear();
            if (config != null)
            {
                UnityEngine.Object.DestroyImmediate(config);
                config = null;
            }
        }

        [Test]
        public void DiscardsTheOldestBeyondCapacity()
        {
            for (var i = 0; i < DiagnosticsBuffer.Capacity + 1; i++)
            {
                DiagnosticsBuffer.RecordQueued(Track("evt-" + i, "Event" + i));
            }

            var snapshot = DiagnosticsBuffer.Snapshot();
            Assert.AreEqual(DiagnosticsBuffer.Capacity, snapshot.Count);
            Assert.AreEqual("evt-1", snapshot[0].EventId, "the oldest (evt-0) should be gone");
            Assert.IsFalse(snapshot.Any(e => e.EventId == "evt-0"));
        }

        [Test]
        public void ResultUpdatesTheSameRow()
        {
            DiagnosticsBuffer.RecordQueued(Track("a", "LevelUp"));
            DiagnosticsBuffer.RecordResult(
                new EventResult
                {
                    EventId = "a",
                    EventName = "LevelUp",
                    Delivery = DeliveryStatus.Accepted,
                    Mapping = MappingStatus.Mapped,
                },
                new TransportResponse { Body = "{\"results\":[]}" });

            var snapshot = DiagnosticsBuffer.Snapshot();
            Assert.AreEqual(1, snapshot.Count, "queued and result share one row");
            Assert.AreEqual(DeliveryStatus.Accepted, snapshot[0].Delivery);
            Assert.AreEqual(MappingStatus.Mapped, snapshot[0].Mapping);
            StringAssert.Contains("results", snapshot[0].ResponseBody);
        }

        [Test]
        public void SendingStoresTheEnvelopeJson()
        {
            var track = Track("b", "PurchaseCompleted");
            DiagnosticsBuffer.RecordSending(new[] { track }, new[] { EnvelopeBuilder.Build(track) });

            var entry = DiagnosticsBuffer.Snapshot().Single();
            Assert.AreEqual(DeliveryStatus.Sending, entry.Delivery);
            StringAssert.Contains("PurchaseCompleted", entry.EnvelopeJson);
        }

        [Test]
        public void ClearEmptiesTheBuffer()
        {
            DiagnosticsBuffer.RecordQueued(Track("c", "LevelUp"));
            DiagnosticsBuffer.Clear();

            Assert.AreEqual(0, DiagnosticsBuffer.Count);
        }

        [Test]
        public void QueueFeedsTheBufferEndToEnd()
        {
            Start();
            MersoTelemetry.Track(TelemetryEventType.Behavioral, "BossEncounterStarted");

            MersoTelemetry.Flush();
            transport.CompleteAccepted(0);

            var entry = DiagnosticsBuffer.Snapshot().Single(e => e.EventName == "BossEncounterStarted");
            Assert.AreEqual(DeliveryStatus.Accepted, entry.Delivery);
            Assert.AreEqual(MappingStatus.Mapped, entry.Mapping);
            Assert.IsNotNull(entry.EnvelopeJson);
            StringAssert.Contains("BossEncounterStarted", entry.EnvelopeJson);
            StringAssert.Contains("mapped", entry.ResponseBody);
        }

        [Test]
        public void SimulateOffline_KeepsEventsUnsent()
        {
            Start();
            MersoTelemetry.SimulateOffline = true;
            MersoTelemetry.Track(TelemetryEventType.Behavioral, "BossEncounterStarted");

            MersoTelemetry.Flush();

            Assert.AreEqual(0, transport.Requests.Count, "nothing is sent while offline is simulated");
            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count, "the event stays in the queue");
        }

        void Start()
        {
            var serialized = new UnityEditor.SerializedObject(config);
            serialized.FindProperty("enabled").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            config.Environments[0].apiKey = Key;
            MersoTelemetry.Initialize(config);
        }

        static PendingTrack Track(string eventId, string eventName)
        {
            return new PendingTrack(eventId, TelemetryEventType.Progression, eventName,
                new Dictionary<string, object>(), DateTime.UtcNow, "player", "session");
        }
    }
}
