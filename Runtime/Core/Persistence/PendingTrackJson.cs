using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json;

namespace Merso.One
{
    /// <summary>JSON Lines for pending events: one event per line, newest last.</summary>
    public static class PendingTrackJson
    {
        const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            NullValueHandling = NullValueHandling.Ignore,
            Culture = CultureInfo.InvariantCulture,
            // Keeps payload strings that look like dates as strings.
            DateParseHandling = DateParseHandling.None,
        };

        public static string ToLine(PendingTrack track)
        {
            return JsonConvert.SerializeObject(new Line
            {
                EventId = track.EventId,
                Type = track.Type.ToString(),
                EventName = track.EventName,
                Payload = CopyPayload(track.Payload),
                CreatedUtc = track.CreatedUtc.ToUniversalTime().ToString(TimeFormat, CultureInfo.InvariantCulture),
                PlayerId = track.PlayerId,
                SessionId = track.SessionId,
            }, Settings);
        }

        public static bool TryParse(string line, out PendingTrack track)
        {
            track = default;
            if (string.IsNullOrWhiteSpace(line))
            {
                return false;
            }

            Line parsed;
            try
            {
                parsed = JsonConvert.DeserializeObject<Line>(line, Settings);
            }
            catch (JsonException)
            {
                return false;
            }

            if (parsed == null
                || string.IsNullOrEmpty(parsed.EventId)
                || string.IsNullOrEmpty(parsed.EventName)
                || !Enum.TryParse(parsed.Type, false, out TelemetryEventType type)
                || !Enum.IsDefined(typeof(TelemetryEventType), type)
                || !DateTime.TryParseExact(
                    parsed.CreatedUtc,
                    TimeFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var created))
            {
                return false;
            }

            track = new PendingTrack(
                parsed.EventId,
                type,
                parsed.EventName,
                parsed.Payload != null && parsed.Payload.Count > 0 ? parsed.Payload : null,
                created,
                parsed.PlayerId,
                parsed.SessionId);
            return true;
        }

        static Dictionary<string, object> CopyPayload(IReadOnlyDictionary<string, object> payload)
        {
            if (payload == null)
            {
                return null;
            }

            var copy = new Dictionary<string, object>(payload.Count);
            foreach (var entry in payload)
            {
                copy[entry.Key] = entry.Value;
            }

            return copy;
        }

        /// <summary>Keeps the newest events that fit in maxBytes (UTF-8). Returns "" for an empty list.</summary>
        public static string WriteLines(IReadOnlyList<PendingTrack> tracks, int maxBytes, out int dropped)
        {
            var lines = new List<string>(tracks.Count);
            var total = 0;
            for (var i = tracks.Count - 1; i >= 0; i--)
            {
                var line = ToLine(tracks[i]);
                var size = Encoding.UTF8.GetByteCount(line) + 1;
                if (total + size > maxBytes)
                {
                    break;
                }

                total += size;
                lines.Add(line);
            }

            dropped = tracks.Count - lines.Count;
            if (lines.Count == 0)
            {
                return "";
            }

            lines.Reverse();
            return string.Join("\n", lines) + "\n";
        }

        /// <summary>Lines that cannot be read are skipped and counted, without losing the rest.</summary>
        public static List<PendingTrack> ReadLines(string text, out int skipped)
        {
            var tracks = new List<PendingTrack>();
            skipped = 0;
            if (string.IsNullOrEmpty(text))
            {
                return tracks;
            }

            foreach (var line in text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                if (TryParse(line.TrimEnd('\r'), out var track))
                {
                    tracks.Add(track);
                }
                else
                {
                    skipped++;
                }
            }

            return tracks;
        }

        // Only built through reflection by Newtonsoft; Preserve keeps IL2CPP stripping from removing it.
        [UnityEngine.Scripting.Preserve]
        sealed class Line
        {
            [JsonProperty("event_id")]
            public string EventId;

            [JsonProperty("type")]
            public string Type;

            [JsonProperty("event_name")]
            public string EventName;

            [JsonProperty("payload")]
            public Dictionary<string, object> Payload;

            [JsonProperty("created_utc")]
            public string CreatedUtc;

            [JsonProperty("player_id")]
            public string PlayerId;

            [JsonProperty("session_id")]
            public string SessionId;
        }
    }
}
