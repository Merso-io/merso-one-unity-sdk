using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Merso.One.Tests
{
    public class EventQueueTests
    {
        const string Key = "test-key";
        const string IngestUrl = "https://telemetry.dev.merso.io/v1/ingest";

        FakeTransport transport;
        MersoTelemetryConfig config;

        [SetUp]
        public void SetUp()
        {
            MersoTelemetryTesting.Reset();
            transport = new FakeTransport();
            MersoTelemetryTesting.SetTransport(transport);
            config = ScriptableObject.CreateInstance<MersoTelemetryConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            MersoTelemetryTesting.Reset();
            if (config != null)
            {
                UnityEngine.Object.DestroyImmediate(config);
                config = null;
            }
        }

        [Test]
        public void FullBatch_SendsOneRequestWithTheFirstBatchOnly()
        {
            Start(batchSize: 3);
            var ids = new[] { TrackOne(), TrackOne(), TrackOne(), TrackOne(), TrackOne() };

            MersoTelemetryTesting.Tick(0f);

            Assert.AreEqual(1, transport.Requests.Count);
            var request = transport.Requests[0];
            Assert.AreEqual(IngestUrl, request.Url);
            Assert.AreEqual(Key, request.ApiKey);
            StringAssert.StartsWith("{\"events\":[", request.Body);
            Assert.IsTrue(request.Body.Contains(ids[0]));
            Assert.IsTrue(request.Body.Contains(ids[1]));
            Assert.IsTrue(request.Body.Contains(ids[2]));
            Assert.IsFalse(request.Body.Contains(ids[3]));

            transport.CompleteAccepted(0);

            Assert.AreEqual(2, MersoTelemetry.PendingTracks.Count);
            Assert.AreEqual(ids[3], MersoTelemetry.PendingTracks[0].EventId);
        }

        [Test]
        public void BelowBatchSize_WaitsForTheInterval()
        {
            Start(batchSize: 50);
            TrackOne();
            TrackOne();
            TrackOne();

            MersoTelemetryTesting.Tick(1f);
            Assert.AreEqual(0, transport.Requests.Count);

            MersoTelemetryTesting.Tick(config.FlushIntervalSec);
            Assert.AreEqual(1, transport.Requests.Count);
        }

        [Test]
        public void Flush_SendsBelowBatchSizeWithoutWaiting()
        {
            Start(batchSize: 50);
            var first = TrackOne();
            var second = TrackOne();

            MersoTelemetry.Flush();

            Assert.AreEqual(1, transport.Requests.Count);
            Assert.IsTrue(transport.Requests[0].Body.Contains(first));
            Assert.IsTrue(transport.Requests[0].Body.Contains(second));

            transport.CompleteAccepted(0);
            Assert.AreEqual(0, MersoTelemetry.PendingTracks.Count);
        }

        [Test]
        public void OneRequestInFlight_NextBatchWaitsForTheResponse()
        {
            Start(batchSize: 1);
            TrackOne();
            MersoTelemetryTesting.Tick(0f);
            var second = TrackOne();

            MersoTelemetryTesting.Tick(0f);
            MersoTelemetry.Flush();
            Assert.AreEqual(1, transport.Requests.Count);

            transport.CompleteAccepted(0);
            MersoTelemetryTesting.Tick(0f);

            Assert.AreEqual(2, transport.Requests.Count);
            Assert.IsTrue(transport.Requests[1].Body.Contains(second));
        }

        [Test]
        public void Overflow_DropsTheOldestEvents()
        {
            Start(batchSize: 50, maxQueueSize: 3);
            var ids = new string[5];
            for (var i = 0; i < ids.Length; i++)
            {
                ids[i] = TrackOne();
            }

            var pending = MersoTelemetry.PendingTracks;
            Assert.AreEqual(3, pending.Count);
            Assert.AreEqual(ids[2], pending[0].EventId);
            Assert.AreEqual(ids[4], pending[2].EventId);
        }

        [Test]
        public void TrackBeforeInitialize_GoesOutOnTheFirstFlush()
        {
            var id = TrackOne();
            Assert.IsFalse(MersoTelemetry.IsInitialized);

            Start(batchSize: 50);
            MersoTelemetry.Flush();

            Assert.AreEqual(1, transport.Requests.Count);
            Assert.IsTrue(transport.Requests[0].Body.Contains(id));
        }

        [Test]
        public void Disabled_DoesNotSend()
        {
            Start(enabled: false);
            TrackOne();

            MersoTelemetry.Flush();
            MersoTelemetryTesting.Tick(config.FlushIntervalSec);

            Assert.AreEqual(0, transport.Requests.Count);
            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count);
        }

        [Test]
        public void MissingApiKey_DoesNotSend()
        {
            Start(apiKey: "");
            TrackOne();

            MersoTelemetry.Flush();

            Assert.AreEqual(0, transport.Requests.Count);
            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count);
        }

        [Test]
        public void NetworkError_RetriesTheSameEventAfterTheBackoff()
        {
            Start();
            var id = TrackOne();
            MersoTelemetry.Flush();

            transport.Complete(0, new TransportResponse { NetworkError = true, ErrorMessage = "timeout" });

            // The first retry waits 1 s ± 20 %.
            MersoTelemetryTesting.Tick(0.7f);
            Assert.AreEqual(1, transport.Requests.Count);

            MersoTelemetryTesting.Tick(0.6f);
            Assert.AreEqual(2, transport.Requests.Count);
            CollectionAssert.AreEqual(new[] { id }, transport.Requests[1].EventIds());
            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count);
        }

        [Test]
        public void ServerError_BackoffGrowsAndKeepsTheEventId()
        {
            Start();
            var id = TrackOne();
            MersoTelemetry.Flush();

            transport.Complete(0, 500);
            MersoTelemetryTesting.Tick(1.3f);
            Assert.AreEqual(2, transport.Requests.Count);

            // The second retry waits 2 s ± 20 %.
            transport.Complete(1, 503);
            MersoTelemetryTesting.Tick(1.5f);
            Assert.AreEqual(2, transport.Requests.Count);

            MersoTelemetryTesting.Tick(1f);
            Assert.AreEqual(3, transport.Requests.Count);
            CollectionAssert.AreEqual(new[] { id }, transport.Requests[2].EventIds());
        }

        [Test]
        public void BadRequest_DropsOnlyTheFlaggedEventAndResendsTheRest()
        {
            Start();
            var ids = new[] { TrackOne(), TrackOne(), TrackOne() };
            MersoTelemetry.Flush();

            transport.Complete(0, 400,
                "{\"error\":{\"code\":\"VALIDATION_FAILED\",\"message\":\"Validation failed\"," +
                "\"details\":[{\"field\":\"events.1.player_id\",\"message\":\"Required\"}]}}");

            Assert.AreEqual(2, MersoTelemetry.PendingTracks.Count);
            MersoTelemetryTesting.Tick(0f);

            Assert.AreEqual(2, transport.Requests.Count);
            CollectionAssert.AreEqual(new[] { ids[0], ids[2] }, transport.Requests[1].EventIds());
        }

        [Test]
        public void Unauthorized_PausesWithoutLosingEventsUntilInitialize()
        {
            Start();
            var id = TrackOne();
            MersoTelemetry.Flush();

            LogAssert.Expect(LogType.Error, new Regex("invalid API key"));
            transport.Complete(0, 401, "{\"error\":{\"code\":\"INVALID_API_KEY\",\"message\":\"Invalid API key\"}}");

            MersoTelemetryTesting.Tick(120f);
            MersoTelemetry.Flush();
            Assert.AreEqual(1, transport.Requests.Count);
            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count);

            MersoTelemetry.Initialize(config);
            MersoTelemetry.Flush();

            Assert.AreEqual(2, transport.Requests.Count);
            CollectionAssert.AreEqual(new[] { id }, transport.Requests[1].EventIds());
        }

        [Test]
        public void TooLarge_SplitsTheBatchInHalf()
        {
            Start(batchSize: 4);
            var ids = new[] { TrackOne(), TrackOne(), TrackOne(), TrackOne() };
            MersoTelemetryTesting.Tick(0f);
            Assert.AreEqual(4, transport.Requests[0].EventIds().Count);

            transport.Complete(0, 413, "{\"error\":{\"code\":\"BATCH_TOO_LARGE\",\"message\":\"Batch cannot exceed 100 events\"}}");
            MersoTelemetryTesting.Tick(0f);

            Assert.AreEqual(2, transport.Requests.Count);
            CollectionAssert.AreEqual(new[] { ids[0], ids[1] }, transport.Requests[1].EventIds());

            transport.CompleteAccepted(1);
            MersoTelemetry.Flush();

            CollectionAssert.AreEqual(new[] { ids[2], ids[3] }, transport.Requests[2].EventIds());
        }

        [Test]
        public void OnEventResult_ReportsMappingAndValidationErrors()
        {
            Start();
            var results = new List<EventResult>();
            MersoTelemetry.OnEventResult += results.Add;
            var id = MersoTelemetry.Track(TelemetryEventType.Session, "session_started");
            MersoTelemetry.Flush();

            transport.Complete(0, 202,
                "{\"results\":[{\"event_id\":\"" + id + "\",\"accepted\":true,\"duplicate\":false,\"mapping_status\":\"invalid\"," +
                "\"validation_errors\":[{\"field\":\"device\",\"message\":\"Invalid input: expected string, received undefined\"}]}]}");

            Assert.AreEqual(1, results.Count);
            Assert.AreEqual(id, results[0].EventId);
            Assert.AreEqual(DeliveryStatus.Accepted, results[0].Delivery);
            Assert.AreEqual(MappingStatus.Invalid, results[0].Mapping);
            Assert.AreEqual("device", results[0].ValidationErrors[0].Field);
            Assert.AreEqual(0, MersoTelemetry.PendingTracks.Count);
        }

        [Test]
        public void Envelope_KeepsTheTimeOfTrack()
        {
            Start();
            var id = TrackOne();
            var created = MersoTelemetry.PendingTracks[0].CreatedUtc;

            MersoTelemetry.Flush();

            Assert.AreEqual(1, transport.Requests.Count);
            Assert.IsTrue(transport.Requests[0].Body.Contains(id));
            Assert.IsTrue(transport.Requests[0].Body.Contains(
                created.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)));
        }

        [Test]
        public void TrackFromAnotherThread_AppearsOnTheNextRead()
        {
            Start();
            string id = null;
            var worker = new Thread(() => { id = TrackOne(); });

            worker.Start();
            worker.Join();

            Assert.IsNotNull(id);
            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count);
            Assert.AreEqual(id, MersoTelemetry.PendingTracks[0].EventId);
            Assert.AreEqual(MersoTelemetry.PlayerId, MersoTelemetry.PendingTracks[0].PlayerId);
            Assert.AreEqual(MersoTelemetry.SessionId, MersoTelemetry.PendingTracks[0].SessionId);
        }

        [Test]
        public void Track_CapturesTheIdentityOfThatMoment()
        {
            Start();
            var player = MersoTelemetry.PlayerId;
            TrackOne();
            MersoTelemetry.SetPlayerId("studio-player-9");

            MersoTelemetry.Flush();

            Assert.AreEqual(MersoTelemetry.SessionId, MersoTelemetry.PendingTracks[0].SessionId);
            StringAssert.Contains("\"player_id\":\"" + player + "\"", transport.Requests[0].Body);
            StringAssert.DoesNotContain("studio-player-9", transport.Requests[0].Body);
        }

        [Test]
        public void Send_WritesTheBatchInFlightToTheStore()
        {
            var store = UseStore();
            Start();
            var id = TrackOne();

            MersoTelemetry.Flush();

            Assert.AreEqual(1, store.Saved.Count);
            Assert.AreEqual(id, store.Saved[0].EventId);
        }

        [Test]
        public void Accepted_RemovesTheEventFromTheStore()
        {
            var store = UseStore();
            Start();
            TrackOne();
            MersoTelemetry.Flush();

            transport.CompleteAccepted(0);

            Assert.AreEqual(0, store.Saved.Count);
        }

        [Test]
        public void RetryableFailure_KeepsTheEventInTheStore()
        {
            var store = UseStore();
            Start();
            var id = TrackOne();
            MersoTelemetry.Flush();

            transport.Complete(0, 503);

            Assert.AreEqual(1, store.Saved.Count);
            Assert.AreEqual(id, store.Saved[0].EventId);
        }

        [Test]
        public void Initialize_LoadsStoredEventsFirstWithoutDuplicates()
        {
            var store = UseStore();
            TrackOne();
            var live = MersoTelemetry.PendingTracks[0];
            var old = StoredTrack("old-id");
            store.Save(new[] { old, live });

            Start();

            var pending = MersoTelemetry.PendingTracks;
            Assert.AreEqual(2, pending.Count);
            Assert.AreEqual("old-id", pending[0].EventId);
            Assert.AreEqual(live.EventId, pending[1].EventId);
        }

        [Test]
        public void StoredEvent_KeepsItsOriginalPlayerAndSession()
        {
            var store = UseStore();
            store.Save(new[] { StoredTrack("old-id") });

            Start();
            MersoTelemetry.Flush();

            Assert.AreNotEqual("old-session", MersoTelemetry.SessionId);
            StringAssert.Contains("\"session_id\":\"old-session\"", transport.Requests[0].Body);
            StringAssert.Contains("\"player_id\":\"old-player\"", transport.Requests[0].Body);
        }

        static MemoryEventStore UseStore()
        {
            var store = new MemoryEventStore();
            MersoTelemetryTesting.SetEventStore(store);
            return store;
        }

        static PendingTrack StoredTrack(string id)
        {
            return new PendingTrack(
                id,
                TelemetryEventType.Session,
                "SessionStarted",
                null,
                DateTime.UtcNow.AddMinutes(-5),
                "old-player",
                "old-session");
        }

        void Start(int batchSize = 50, int maxQueueSize = 1000, bool enabled = true, string apiKey = Key)
        {
            var serialized = new UnityEditor.SerializedObject(config);
            serialized.FindProperty("batchSize").intValue = batchSize;
            serialized.FindProperty("maxQueueSize").intValue = maxQueueSize;
            serialized.FindProperty("enabled").boolValue = enabled;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            config.Environments[0].apiKey = apiKey;

            MersoTelemetry.Initialize(config);
        }

        static string TrackOne()
        {
            return MersoTelemetry.Track(TelemetryEventType.Behavioral, "BossEncounterStarted");
        }
    }
}
