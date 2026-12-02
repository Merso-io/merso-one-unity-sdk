using System;
using System.Collections.Generic;

namespace Merso.One
{
    /// <summary>
    /// One event in the Event Debugger: its last known delivery state, the server's mapping,
    /// the envelope that was sent and the raw server reply. The core updates it through its lifecycle
    /// (Queued, Sending, then the result), keyed by event_id.
    /// </summary>
    public sealed class DiagnosticsEntry
    {
        public DateTime Time;
        public string EventId;
        public string EventName;
        public TelemetryEventType Type;
        public DeliveryStatus Delivery;
        public MappingStatus Mapping;
        public IReadOnlyList<string> Flags = Array.Empty<string>();
        public IReadOnlyList<ValidationError> ValidationErrors = Array.Empty<ValidationError>();
        public int HttpStatus;
        public string ErrorCode;
        public string EnvelopeJson;
        public string ResponseBody;
    }

    /// <summary>
    /// Ring buffer of the last 500 events for the Event Debugger window. It only records in the
    /// Editor and in development builds; a release build keeps it empty at almost no cost. The core
    /// (EventQueue) feeds it; the window reads Snapshot() and repaints on Changed.
    /// </summary>
    public static class DiagnosticsBuffer
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public const bool Enabled = true;
#else
        public const bool Enabled = false;
#endif

        public const int Capacity = 500;

        static readonly object Gate = new object();
        static readonly LinkedList<DiagnosticsEntry> order = new LinkedList<DiagnosticsEntry>();
        static readonly Dictionary<string, LinkedListNode<DiagnosticsEntry>> byId =
            new Dictionary<string, LinkedListNode<DiagnosticsEntry>>();

        /// <summary>Raised on the calling (main) thread after any change, so the window can repaint.</summary>
        public static event Action Changed;

        public static int Count
        {
            get
            {
                lock (Gate)
                {
                    return order.Count;
                }
            }
        }

        /// <summary>The event entered the queue.</summary>
        public static void RecordQueued(PendingTrack track)
        {
            if (!Enabled)
            {
                return;
            }

            lock (Gate)
            {
                var entry = Touch(track.EventId);
                entry.Time = DateTime.Now;
                entry.EventName = track.EventName;
                entry.Type = track.Type;
                entry.Delivery = DeliveryStatus.Queued;
            }

            Raise();
        }

        /// <summary>The batch left for the server; stores each event's envelope JSON.</summary>
        public static void RecordSending(IReadOnlyList<PendingTrack> batch, IReadOnlyList<Envelope> envelopes)
        {
            if (!Enabled)
            {
                return;
            }

            lock (Gate)
            {
                for (var i = 0; i < batch.Count; i++)
                {
                    var entry = Touch(batch[i].EventId);
                    entry.EventName = batch[i].EventName;
                    entry.Type = batch[i].Type;
                    entry.Delivery = DeliveryStatus.Sending;
                    if (i < envelopes.Count)
                    {
                        entry.EnvelopeJson = TelemetryJson.Serialize(envelopes[i]);
                    }
                }
            }

            Raise();
        }

        /// <summary>A server response or network failure gave a result for an event.</summary>
        public static void RecordResult(EventResult result, TransportResponse response)
        {
            if (!Enabled || result == null)
            {
                return;
            }

            lock (Gate)
            {
                var entry = Touch(result.EventId);
                entry.EventName = result.EventName ?? entry.EventName;
                entry.Delivery = result.Delivery;
                entry.Mapping = result.Mapping;
                entry.Flags = result.Flags ?? Array.Empty<string>();
                entry.ValidationErrors = result.ValidationErrors ?? Array.Empty<ValidationError>();
                entry.HttpStatus = result.HttpStatus;
                entry.ErrorCode = result.ErrorCode;
                if (response != null)
                {
                    entry.ResponseBody = response.Body;
                }
            }

            Raise();
        }

        /// <summary>A copy of the entries in insertion order (oldest first). Safe to read from the UI.</summary>
        public static IReadOnlyList<DiagnosticsEntry> Snapshot()
        {
            lock (Gate)
            {
                return new List<DiagnosticsEntry>(order);
            }
        }

        public static void Clear()
        {
            lock (Gate)
            {
                order.Clear();
                byId.Clear();
            }

            Raise();
        }

        /// <summary>Returns the entry for event_id, creating it (and evicting the oldest past Capacity). Gate held.</summary>
        static DiagnosticsEntry Touch(string eventId)
        {
            if (eventId != null && byId.TryGetValue(eventId, out var existing))
            {
                return existing.Value;
            }

            var entry = new DiagnosticsEntry { EventId = eventId, Time = DateTime.Now };
            var node = order.AddLast(entry);
            if (eventId != null)
            {
                byId[eventId] = node;
            }

            while (order.Count > Capacity)
            {
                var oldest = order.First;
                order.RemoveFirst();
                if (oldest.Value.EventId != null)
                {
                    byId.Remove(oldest.Value.EventId);
                }
            }

            return entry;
        }

        static void Raise()
        {
            if (!Enabled)
            {
                return;
            }

            Changed?.Invoke();
        }
    }
}
