using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Merso.One
{
    /// <summary>
    /// Accepted events waiting for the server. Sends them in batches with at most one request in flight.
    /// Owned by MersoTelemetry and used from the main thread. The only exception is EnqueueFromAnyThread.
    /// An event leaves the list when ResponseClassifier gives it a final result (Accepted, Duplicate or Failed).
    /// The list is copied to an IEventStore before each send and after each response.
    /// </summary>
    public sealed class EventQueue
    {
        const int DefaultBatchSize = 50;
        const int DefaultMaxQueueSize = 1000;
        const float DefaultFlushIntervalSec = 10f;
        const string OfflineSkip = "offline simulated (Event Debugger)";

        readonly List<PendingTrack> pending = new List<PendingTrack>();
        readonly ConcurrentQueue<PendingTrack> inbox = new ConcurrentQueue<PendingTrack>();
        readonly Dictionary<string, int> attempts = new Dictionary<string, int>();
        readonly Func<ITransport> createTransport;
        readonly Func<IEventStore> createStore;
        readonly Random random = new Random();
        ITransport transport;
        IEventStore store;
        MersoTelemetryConfig config;
        bool dirty;
        bool loaded;
        bool inFlight;
        bool flushRequested;
        bool resendNow;
        bool backingOff;
        bool authPaused;
        int consecutiveFailures;
        int batchLimit;
        float clock;
        float retryAt;
        float timer;
        string lastSkipReason;

        public EventQueue(Func<ITransport> createTransport, Func<IEventStore> createStore = null)
        {
            this.createTransport = createTransport;
            this.createStore = createStore;
        }

        /// <summary>One result per event and per response, including Retrying.</summary>
        public event Action<EventResult> ResultReady;

        /// <summary>Setting a config (Initialize) also lifts a 401 pause and the 413 batch limit.</summary>
        public MersoTelemetryConfig Config
        {
            get => config;
            set
            {
                config = value;
                authPaused = false;
                batchLimit = 0;
            }
        }

        public IReadOnlyList<PendingTrack> Items => pending;

        public void SetTransport(ITransport value)
        {
            transport = value;
        }

        public void SetStore(IEventStore value)
        {
            store = value;
        }

        IEventStore Store
        {
            get
            {
                if (store == null)
                {
                    store = createStore != null ? createStore() : new MemoryEventStore();
                }

                return store;
            }
        }

        /// <summary>
        /// Puts the events stored by a previous launch at the front of the queue, once per queue.
        /// Events already in memory (same event_id) are not duplicated.
        /// </summary>
        public void LoadPersisted()
        {
            if (loaded)
            {
                return;
            }

            loaded = true;
            DrainInbox();
            var known = new HashSet<string>();
            foreach (var track in pending)
            {
                known.Add(track.EventId);
            }

            var restored = new List<PendingTrack>();
            foreach (var track in Store.Load())
            {
                if (known.Add(track.EventId))
                {
                    restored.Add(track);
                }
            }

            if (restored.Count == 0)
            {
                return;
            }

            pending.InsertRange(0, restored);
            dirty = true;
            DropOldestOverLimit();
            MersoTelemetry.Log(MersoLogLevel.Info, "Merso: " + restored.Count + " events restored from disk.");
        }

        /// <summary>Writes the pending list to the store if it changed since the last write.</summary>
        public void Persist()
        {
            DrainInbox();
            if (!dirty)
            {
                return;
            }

            dirty = false;
            Store.Save(pending);
        }

        /// <summary>Accepts an event from any thread. It joins Items on the next DrainInbox.</summary>
        public void EnqueueFromAnyThread(PendingTrack track)
        {
            inbox.Enqueue(track);
        }

        /// <summary>Simulates no connectivity (Event Debugger): events are kept and persisted, not sent.</summary>
        public bool SimulateOffline { get; set; }

        /// <summary>Accepts an event on the main thread.</summary>
        public void Add(PendingTrack track)
        {
            pending.Add(track);
            dirty = true;
            DropOldestOverLimit();
            DiagnosticsBuffer.RecordQueued(track);
        }

        /// <summary>Moves events received from other threads into Items. Main thread only.</summary>
        public void DrainInbox()
        {
            while (inbox.TryDequeue(out var track))
            {
                Add(track.HasIdentity ? track : track.WithIdentity(Identity.PlayerId, track.SessionId ?? Identity.SessionId));
            }
        }

        /// <summary>
        /// Called every frame by the runner. Sends when the batch is full, the interval has passed,
        /// or a backoff has ended.
        /// </summary>
        public void Tick(float deltaSeconds)
        {
            DrainInbox();
            clock += deltaSeconds;
            if (inFlight || authPaused)
            {
                return;
            }

            if (backingOff)
            {
                if (clock < retryAt && !flushRequested)
                {
                    return;
                }
            }
            else
            {
                timer += deltaSeconds;
                var due = timer >= FlushIntervalSec;
                var full = pending.Count >= BatchSize;
                if (!due && !full && !resendNow && !flushRequested)
                {
                    return;
                }
            }

            SendNow();
        }

        /// <summary>Sends now, even below batchSize and during a backoff. A 401 pause still holds.</summary>
        public void Flush()
        {
            DrainInbox();
            if (authPaused)
            {
                return;
            }

            if (inFlight)
            {
                flushRequested = true;
                return;
            }

            SendNow();
        }

        int BatchSize => config != null ? config.BatchSize : DefaultBatchSize;

        int MaxQueueSize => config != null ? config.MaxQueueSize : DefaultMaxQueueSize;

        float FlushIntervalSec => config != null ? config.FlushIntervalSec : DefaultFlushIntervalSec;

        void SendNow()
        {
            timer = 0f;
            flushRequested = false;
            resendNow = false;
            backingOff = false;
            TrySend();
        }

        void TrySend()
        {
            if (inFlight || pending.Count == 0)
            {
                return;
            }

            if (SimulateOffline)
            {
                // The events stay in the queue and on disk, so persistence can be exercised.
                Persist();
                if (lastSkipReason != OfflineSkip)
                {
                    lastSkipReason = OfflineSkip;
                    MersoTelemetry.Log(MersoLogLevel.Warning, "Merso: not sending, " + OfflineSkip + ".");
                }

                return;
            }

            var skip = SkipReason(out var environment);
            if (skip != null)
            {
                if (skip != lastSkipReason)
                {
                    lastSkipReason = skip;
                    MersoTelemetry.Log(MersoLogLevel.Warning, "Merso: not sending, " + skip + ".");
                }

                return;
            }

            lastSkipReason = null;

            var url = IngestEndpoint.Build(environment.ResolveBaseUrl());
            var size = batchLimit > 0 ? Math.Min(batchLimit, BatchSize) : BatchSize;
            var count = Math.Min(size, pending.Count);
            var batch = pending.GetRange(0, count);
            var envelopes = new List<Envelope>(count);
            foreach (var track in batch)
            {
                envelopes.Add(EnvelopeBuilder.Build(track));
            }

            if (transport == null)
            {
                transport = createTransport();
            }

            DiagnosticsBuffer.RecordSending(batch, envelopes);

            // The batch in flight is on disk before it leaves: a crash now does not lose it.
            Persist();
            inFlight = true;
            transport.Send(
                url,
                environment.apiKey,
                TelemetryJson.SerializeBatch(envelopes),
                response => OnResponse(batch, response));
        }

        string SkipReason(out MersoTelemetryEnvironment environment)
        {
            environment = null;
            if (config == null)
            {
                return "no configuration is initialized";
            }

            if (!config.Enabled)
            {
                return "sending is disabled";
            }

            if (!config.TryGetActiveEnvironment(out environment))
            {
                return "the active environment does not exist";
            }

            if (string.IsNullOrWhiteSpace(environment.ResolveBaseUrl()))
            {
                return "the active environment has no URL";
            }

            if (string.IsNullOrWhiteSpace(environment.apiKey))
            {
                return "the active environment has no API key";
            }

            return null;
        }

        void OnResponse(List<PendingTrack> batch, TransportResponse response)
        {
            inFlight = false;
            var outcome = ResponseClassifier.Classify(response, batch);

            var finished = new HashSet<string>();
            var failed = 0;
            foreach (var result in outcome.Results)
            {
                if (result.Delivery == DeliveryStatus.Retrying)
                {
                    continue;
                }

                finished.Add(result.EventId);
                attempts.Remove(result.EventId);
                if (result.Delivery == DeliveryStatus.Failed)
                {
                    failed++;
                }
            }

            if (finished.Count > 0 && pending.RemoveAll(track => finished.Contains(track.EventId)) > 0)
            {
                dirty = true;
            }

            if (failed > 0)
            {
                MersoTelemetry.Log(
                    MersoLogLevel.Warning,
                    "Merso: dropping " + failed + " events (" + outcome.Summary + ")." + DescribeErrors(outcome));
            }

            if (outcome.Split)
            {
                batchLimit = Math.Max(1, batch.Count / 2);
            }

            if (outcome.PauseAuth)
            {
                authPaused = true;
                flushRequested = false;
                MersoTelemetry.Log(
                    MersoLogLevel.Error,
                    "Merso: invalid API key (" + outcome.Summary + "). Sending stays paused until the next Initialize.");
            }
            else if (outcome.Backoff)
            {
                ScheduleRetry(outcome);
            }
            else
            {
                consecutiveFailures = 0;
                if (outcome.RetryIds.Count > 0)
                {
                    resendNow = true;
                }
            }

            // Removes final events from disk and keeps retryable ones written, also after a 401.
            Persist();

            foreach (var result in outcome.Results)
            {
                DiagnosticsBuffer.RecordResult(result, response);
                ResultReady?.Invoke(result);
            }
        }

        void ScheduleRetry(BatchOutcome outcome)
        {
            var delay = RetryPolicy.DelaySeconds(consecutiveFailures, outcome.RetryAfterSec, random.NextDouble());
            consecutiveFailures++;
            backingOff = true;
            flushRequested = false;
            retryAt = clock + (float)delay;

            foreach (var id in outcome.RetryIds)
            {
                attempts.TryGetValue(id, out var count);
                count++;
                attempts[id] = count;
                if (count == RetryPolicy.MaxAttempts)
                {
                    MersoTelemetry.Log(
                        MersoLogLevel.Warning,
                        "Merso: event " + id + " has had " + count + " attempts. It stays in memory and will be retried.");
                }
            }

            MersoTelemetry.Log(
                MersoLogLevel.Warning,
                "Merso: send failed (" + outcome.Summary + "). Retrying in " + delay.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s.");
        }

        void DropOldestOverLimit()
        {
            var limit = MaxQueueSize;
            var dropped = 0;
            while (pending.Count > limit)
            {
                attempts.Remove(pending[0].EventId);
                pending.RemoveAt(0);
                dropped++;
            }

            if (dropped > 0)
            {
                MersoTelemetry.Log(
                    MersoLogLevel.Warning,
                    "Merso: the queue is full. Dropping " + dropped + " oldest events.");
            }
        }

        static string DescribeErrors(BatchOutcome outcome)
        {
            foreach (var result in outcome.Results)
            {
                if (result.Delivery == DeliveryStatus.Failed && result.ValidationErrors.Count > 0)
                {
                    var first = result.ValidationErrors[0];
                    return " Primer error: " + first.Field + " " + first.Message;
                }
            }

            return "";
        }
    }
}
