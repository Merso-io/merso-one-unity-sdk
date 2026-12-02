using NUnit.Framework;

namespace Merso.One.Tests
{
    public class TransportSerializationTests
    {
        [Test]
        public void IngestEndpoint_TrimsAndAppendsThePath()
        {
            Assert.AreEqual(
                "https://telemetry.dev.merso.io/v1/ingest",
                IngestEndpoint.Build(" https://telemetry.dev.merso.io/ "));
            Assert.AreEqual(
                "https://telemetry.dev.merso.io/v1/ingest",
                IngestEndpoint.Build("https://telemetry.dev.merso.io"));
            Assert.IsNull(IngestEndpoint.Build("  "));
        }

        [Test]
        public void HealthEndpoint_TrimsAndAppendsThePath()
        {
            Assert.AreEqual(
                "https://telemetry.dev.merso.io/health",
                HealthEndpoint.Build(" https://telemetry.dev.merso.io/ "));
            Assert.AreEqual(
                "https://telemetry.dev.merso.io/health",
                HealthEndpoint.Build("https://telemetry.dev.merso.io"));
            Assert.IsNull(HealthEndpoint.Build("  "));
        }

        [Test]
        public void SerializeBatch_OneEvent_IsAnEventsArrayWithoutNulls()
        {
            var json = TelemetryJson.SerializeBatch(new[] { Sample("SESSION", "SessionStarted") });

            StringAssert.StartsWith("{\"events\":[", json);
            StringAssert.Contains("\"event_type\":\"SESSION\"", json);
            StringAssert.DoesNotContain("game_id", json);
            StringAssert.DoesNotContain("platform", json);
            StringAssert.DoesNotContain("payload", json);
        }

        [Test]
        public void SerializeBatch_KeepsEventOrder()
        {
            var json = TelemetryJson.SerializeBatch(new[]
            {
                Sample("BEHAVIORAL", "FirstEvent"),
                Sample("PROGRESSION", "SecondEvent"),
            });

            Assert.Less(json.IndexOf("FirstEvent"), json.IndexOf("SecondEvent"));
        }

        [Test]
        public void Send_OutsidePlayMode_ReportsNetworkErrorWithoutThrowing()
        {
            TransportResponse response = null;
            new UnityWebRequestTransport(1).Send(
                "http://127.0.0.1/v1/ingest",
                "secret-key",
                "{}",
                result => response = result);

            Assert.IsNotNull(response);
            Assert.IsTrue(response.NetworkError);
            Assert.AreEqual(0, response.HttpStatus);
            StringAssert.Contains("Play Mode", response.ErrorMessage);
            StringAssert.DoesNotContain("secret-key", response.ErrorMessage);
        }

        static Envelope Sample(string type, string name)
        {
            return new Envelope
            {
                EventId = "11111111-1111-4111-8111-111111111111",
                EventType = type,
                EventName = name,
                PlayerId = "player",
                SessionId = "session",
                Timestamp = "2026-11-23T09:00:00.000Z",
            };
        }
    }
}
