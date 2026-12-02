using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;

namespace Merso.One
{
    /// <summary>Envelope JSON: compact, without nulls and with a decimal point.</summary>
    public static class TelemetryJson
    {
        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            NullValueHandling = NullValueHandling.Ignore,
            Culture = CultureInfo.InvariantCulture,
        };

        public static string Serialize(Envelope envelope)
        {
            return JsonConvert.SerializeObject(envelope, Settings);
        }

        /// <summary>
        /// Body for POST /v1/ingest. Always a batch, even with a single event,
        /// so the server response is always { "results": [...] }.
        /// </summary>
        public static string SerializeBatch(IReadOnlyList<Envelope> events)
        {
            return JsonConvert.SerializeObject(new IngestBatch(events), Settings);
        }

        sealed class IngestBatch
        {
            public IngestBatch(IReadOnlyList<Envelope> events)
            {
                Events = events;
            }

            [JsonProperty("events")]
            public IReadOnlyList<Envelope> Events { get; }
        }
    }
}
