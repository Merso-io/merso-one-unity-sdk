using System;
using System.Globalization;

namespace Merso.One
{
    public static class EnvelopeBuilder
    {
        /// <summary>Builds the envelope with the timestamp captured when Track was called.</summary>
        public static Envelope Build(PendingTrack track)
        {
            return Build(track, track.CreatedUtc);
        }

        public static Envelope Build(PendingTrack track, DateTime utcNow)
        {
            var moment = utcNow.Kind == DateTimeKind.Utc ? utcNow : utcNow.ToUniversalTime();
            return new Envelope
            {
                EventId = track.EventId,
                EventType = TelemetryEventTypeWire.ToServer(track.Type),
                EventName = track.EventName,
                PlayerId = string.IsNullOrEmpty(track.PlayerId) ? Identity.PlayerId : track.PlayerId,
                SessionId = string.IsNullOrEmpty(track.SessionId) ? Identity.SessionId : track.SessionId,
                Timestamp = moment.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
                SdkVersion = Merso.One.SdkVersion.Current,
                Platform = PlatformResolver.Current,
                Payload = track.Payload,
            };
        }
    }
}
