using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Merso.One.Tests
{
    public class ResponseClassifierTests
    {
        const string First = "11111111-1111-4111-8111-111111111111";
        const string Second = "22222222-2222-4222-8222-222222222222";

        static readonly IReadOnlyList<PendingTrack> Batch = new[]
        {
            new PendingTrack(First, TelemetryEventType.Session, "SessionStarted", null, DateTime.UtcNow),
            new PendingTrack(Second, TelemetryEventType.Behavioral, "BossEncounterStarted", null, DateTime.UtcNow),
        };

        [Test]
        public void Accepted202_ReadsMappingFlagsAndValidationErrors()
        {
            var outcome = Classify(202,
                "{\"results\":[" +
                "{\"event_id\":\"" + First + "\",\"accepted\":true,\"duplicate\":false,\"mapping_status\":\"invalid\"," +
                "\"validation_errors\":[{\"field\":\"device\",\"message\":\"Invalid input: expected string, received undefined\"}]}," +
                "{\"event_id\":\"" + Second + "\",\"accepted\":true,\"duplicate\":false,\"mapping_status\":\"mapped\"," +
                "\"flags\":{\"non_pascal_event_name\":true,\"clock_drift\":false,\"unknown_enum_fields\":[\"tier\"]}}]}");

            Assert.IsFalse(outcome.Backoff);
            Assert.IsEmpty(outcome.RetryIds);
            Assert.AreEqual(2, outcome.Results.Count);

            var first = outcome.Results[0];
            Assert.AreEqual(First, first.EventId);
            Assert.AreEqual("SessionStarted", first.EventName);
            Assert.AreEqual(DeliveryStatus.Accepted, first.Delivery);
            Assert.AreEqual(MappingStatus.Invalid, first.Mapping);
            Assert.AreEqual(1, first.ValidationErrors.Count);
            Assert.AreEqual("device", first.ValidationErrors[0].Field);
            Assert.AreEqual(202, first.HttpStatus);

            var second = outcome.Results[1];
            Assert.AreEqual(MappingStatus.Mapped, second.Mapping);
            CollectionAssert.AreEqual(new[] { "non_pascal_event_name" }, second.Flags);
        }

        [Test]
        public void Duplicate202_IsADuplicate()
        {
            var outcome = Classify(202,
                "{\"results\":[" + Accepted(First, true) + "," + Accepted(Second, false) + "]}");

            Assert.AreEqual(DeliveryStatus.Duplicate, outcome.Results[0].Delivery);
            Assert.AreEqual(DeliveryStatus.Accepted, outcome.Results[1].Delivery);
        }

        [Test]
        public void SingleEnvelope200Duplicate_IsADuplicate()
        {
            var single = new[] { Batch[0] };
            var outcome = ResponseClassifier.Classify(
                new TransportResponse { HttpStatus = 200, Body = Accepted(First, true) }, single);

            Assert.AreEqual(DeliveryStatus.Duplicate, outcome.Results[0].Delivery);
        }

        [Test]
        public void NotAccepted202_RetriesOnlyThatEventWithBackoff()
        {
            var outcome = Classify(202,
                "{\"results\":[" + Accepted(First, false) + "," +
                "{\"event_id\":\"" + Second + "\",\"accepted\":false,\"duplicate\":false," +
                "\"error\":{\"code\":\"INTERNAL_ERROR\",\"message\":\"Internal server error\"}}]}");

            Assert.AreEqual(DeliveryStatus.Accepted, outcome.Results[0].Delivery);
            Assert.AreEqual(DeliveryStatus.Retrying, outcome.Results[1].Delivery);
            Assert.AreEqual("INTERNAL_ERROR", outcome.Results[1].ErrorCode);
            CollectionAssert.AreEquivalent(new[] { Second }, outcome.RetryIds);
            Assert.IsTrue(outcome.Backoff);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("not json")]
        [TestCase("{\"ok\":true}")]
        public void Unreadable202_RetriesEverything(string body)
        {
            var outcome = Classify(202, body);

            CollectionAssert.AreEquivalent(new[] { First, Second }, outcome.RetryIds);
            Assert.IsTrue(outcome.Backoff);
        }

        [Test]
        public void BadRequest_WithIndex_FailsOnlyThatEvent()
        {
            var outcome = Classify(400,
                "{\"error\":{\"code\":\"VALIDATION_FAILED\",\"message\":\"Validation failed\"," +
                "\"details\":[{\"field\":\"events.1.player_id\",\"message\":\"Required\"}]}}");

            Assert.AreEqual(DeliveryStatus.Retrying, outcome.Results[0].Delivery);
            Assert.AreEqual(DeliveryStatus.Failed, outcome.Results[1].Delivery);
            Assert.AreEqual("VALIDATION_FAILED", outcome.Results[1].ErrorCode);
            Assert.AreEqual("player_id", outcome.Results[1].ValidationErrors[0].Field);
            Assert.AreEqual("Required", outcome.Results[1].ValidationErrors[0].Message);
            CollectionAssert.AreEquivalent(new[] { First }, outcome.RetryIds);
            Assert.IsFalse(outcome.Backoff);
        }

        [Test]
        public void BadRequest_WithoutIndex_FailsTheWholeBatch()
        {
            var outcome = Classify(400, "{\"error\":{\"code\":\"INVALID_JSON\",\"message\":\"Body must be valid JSON\"}}");

            Assert.AreEqual(DeliveryStatus.Failed, outcome.Results[0].Delivery);
            Assert.AreEqual(DeliveryStatus.Failed, outcome.Results[1].Delivery);
            Assert.AreEqual("INVALID_JSON", outcome.ErrorCode);
            Assert.IsEmpty(outcome.RetryIds);
        }

        [Test]
        public void Unauthorized_PausesAndKeepsTheEvents()
        {
            var outcome = Classify(401, "{\"error\":{\"code\":\"INVALID_API_KEY\",\"message\":\"Invalid API key\"}}");

            Assert.IsTrue(outcome.PauseAuth);
            Assert.IsFalse(outcome.Backoff);
            Assert.AreEqual("INVALID_API_KEY", outcome.ErrorCode);
            CollectionAssert.AreEquivalent(new[] { First, Second }, outcome.RetryIds);
            Assert.AreEqual(DeliveryStatus.Retrying, outcome.Results[0].Delivery);
        }

        [Test]
        public void Forbidden_FailsTheBatch()
        {
            var outcome = Classify(403, "<html>blocked</html>");

            Assert.AreEqual(DeliveryStatus.Failed, outcome.Results[0].Delivery);
            Assert.AreEqual(DeliveryStatus.Failed, outcome.Results[1].Delivery);
            Assert.IsEmpty(outcome.RetryIds);
        }

        [Test]
        public void TooLarge_SplitsWhenThereIsMoreThanOneEvent()
        {
            var outcome = Classify(413, "{\"error\":{\"code\":\"BATCH_TOO_LARGE\",\"message\":\"Batch cannot exceed 100 events\"}}");

            Assert.IsTrue(outcome.Split);
            Assert.IsFalse(outcome.Backoff);
            CollectionAssert.AreEquivalent(new[] { First, Second }, outcome.RetryIds);
        }

        [Test]
        public void TooLarge_SingleEventFails()
        {
            var outcome = ResponseClassifier.Classify(new TransportResponse { HttpStatus = 413 }, new[] { Batch[0] });

            Assert.IsFalse(outcome.Split);
            Assert.AreEqual(DeliveryStatus.Failed, outcome.Results[0].Delivery);
        }

        [TestCase(429, "RATE_LIMITED")]
        [TestCase(500, "INTERNAL_ERROR")]
        [TestCase(503, "DB_UNAVAILABLE")]
        public void ServerSideFailures_RetryWithBackoff(int status, string code)
        {
            var outcome = Classify(status, "{\"error\":{\"code\":\"" + code + "\",\"message\":\"x\"}}");

            Assert.IsTrue(outcome.Backoff);
            Assert.AreEqual(code, outcome.ErrorCode);
            Assert.AreEqual(code, outcome.Results[0].ErrorCode);
            CollectionAssert.AreEquivalent(new[] { First, Second }, outcome.RetryIds);
        }

        [Test]
        public void RetryAfter_IsPassedThrough()
        {
            var outcome = ResponseClassifier.Classify(
                new TransportResponse { HttpStatus = 429, RetryAfterSec = 7 }, Batch);

            Assert.AreEqual(7, outcome.RetryAfterSec);
        }

        [Test]
        public void NetworkError_RetriesWithBackoff()
        {
            var outcome = ResponseClassifier.Classify(
                new TransportResponse { NetworkError = true, ErrorMessage = "timeout" }, Batch);

            Assert.IsTrue(outcome.Backoff);
            Assert.AreEqual(ResponseClassifier.NetworkErrorCode, outcome.ErrorCode);
            Assert.AreEqual(0, outcome.Results[0].HttpStatus);
            CollectionAssert.AreEquivalent(new[] { First, Second }, outcome.RetryIds);
        }

        static BatchOutcome Classify(int status, string body)
        {
            return ResponseClassifier.Classify(new TransportResponse { HttpStatus = status, Body = body }, Batch);
        }

        static string Accepted(string id, bool duplicate)
        {
            return "{\"event_id\":\"" + id + "\",\"accepted\":true,\"duplicate\":" + (duplicate ? "true" : "false") +
                   ",\"mapping_status\":\"mapped\"}";
        }
    }
}
