using System.Collections.Generic;
using Newtonsoft.Json;

namespace Merso.One
{
    /// <summary>
    /// Body accepted by the server's envelopeSchema. JSON names use snake_case.
    /// event_type is sent in uppercase (SESSION, …), not with the C# enum name.
    /// </summary>
    public sealed class Envelope
    {
        [JsonProperty("event_id")]
        public string EventId;

        [JsonProperty("event_type")]
        public string EventType;

        [JsonProperty("event_name")]
        public string EventName;

        [JsonProperty("player_id")]
        public string PlayerId;

        [JsonProperty("session_id")]
        public string SessionId;

        [JsonProperty("timestamp")]
        public string Timestamp;

        [JsonProperty("sdk_version")]
        public string SdkVersion;

        [JsonProperty("platform")]
        public string Platform;

        [JsonProperty("payload")]
        public IReadOnlyDictionary<string, object> Payload;
    }

    /// <summary>event_type value required by the server.</summary>
    public static class TelemetryEventTypeWire
    {
        public static string ToServer(TelemetryEventType type)
        {
            switch (type)
            {
                case TelemetryEventType.Session:
                    return "SESSION";
                case TelemetryEventType.Behavioral:
                    return "BEHAVIORAL";
                case TelemetryEventType.Progression:
                    return "PROGRESSION";
                case TelemetryEventType.Transactional:
                    return "TRANSACTIONAL";
                default:
                    return null;
            }
        }
    }
}
