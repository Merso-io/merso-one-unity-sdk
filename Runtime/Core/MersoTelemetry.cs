using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Merso.One
{
    /// <summary>
    /// An event accepted by Track, waiting to be sent.
    /// CreatedUtc, PlayerId and SessionId are captured when Track is called, not when the batch is sent,
    /// so an event stored on disk keeps them in a later launch.
    /// </summary>
    public readonly struct PendingTrack
    {
        public PendingTrack(
            string eventId,
            TelemetryEventType type,
            string eventName,
            IReadOnlyDictionary<string, object> payload,
            DateTime createdUtc,
            string playerId = null,
            string sessionId = null)
        {
            EventId = eventId;
            Type = type;
            EventName = eventName;
            Payload = payload;
            CreatedUtc = createdUtc;
            PlayerId = playerId;
            SessionId = sessionId;
        }

        public string EventId { get; }
        public TelemetryEventType Type { get; }
        public string EventName { get; }
        public IReadOnlyDictionary<string, object> Payload { get; }
        public DateTime CreatedUtc { get; }

        /// <summary>Null when Track ran off the main thread; the queue fills it on the main thread.</summary>
        public string PlayerId { get; }

        /// <summary>session_id when Track was called. Null means the current one when the envelope is built.</summary>
        public string SessionId { get; }

        public bool HasIdentity => !string.IsNullOrEmpty(PlayerId) && !string.IsNullOrEmpty(SessionId);

        public PendingTrack WithIdentity(string playerId, string sessionId)
        {
            return new PendingTrack(EventId, Type, EventName, Payload, CreatedUtc, playerId, sessionId);
        }
    }

    /// <summary>
    /// Static facade of the SDK.
    /// Holds configuration and the buffer before Initialize, then identity, transport, the send queue,
    /// retries and the copy on disk. The typed catalog wrappers live in Events/Generated/MersoEvents.g.cs.
    /// </summary>
    public static partial class MersoTelemetry
    {
        static EventQueue queue = CreateQueue();
        static readonly HashSet<string> WarnedConventions = new HashSet<string>();
        static MersoTelemetryConfig config;
        static bool initialized;
        static Func<MersoTelemetryConfig> configLoader = LoadConfigFromResources;
        static MersoTelemetryRunner subscribedRunner;
        static int mainThreadId = -1;

        public static bool IsInitialized => initialized;

        public static MersoTelemetryConfig Config => config;

        public static IReadOnlyList<PendingTrack> PendingTracks
        {
            get
            {
                queue.DrainInbox();
                return queue.Items;
            }
        }

        public static string PlayerId => Identity.PlayerId;

        public static string SessionId => Identity.SessionId;

        /// <summary>
        /// Result of each event after every server response or network failure, on the main thread.
        /// Retrying is not final: the same event_id can be reported again.
        /// </summary>
        public static event Action<EventResult> OnEventResult;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoInitialize()
        {
            if (initialized)
            {
                return;
            }

            MarkMainThread();
            Initialize(null);
        }

        /// <summary>
        /// Activates the SDK with the given config. If null, looks for Resources/MersoTelemetryConfig.
        /// Without a config it logs a warning, does not throw and leaves IsInitialized as false.
        /// </summary>
        public static void Initialize(MersoTelemetryConfig next = null)
        {
            if (next == null)
            {
                next = configLoader();
            }

            if (next == null)
            {
                Log(MersoLogLevel.Warning, "Merso: Resources/MersoTelemetryConfig was not found. The SDK will not send events.");
                return;
            }

            if (mainThreadId < 0)
            {
                MarkMainThread();
            }

            config = next;
            queue.Config = config;
            var firstTime = !initialized;
            if (firstTime)
            {
                queue.LoadPersisted();
            }

            if (Application.isPlaying)
            {
                SubscribeToRunner();
            }

            initialized = true;

            if (!config.Enabled)
            {
                Log(MersoLogLevel.Warning, "Merso: sending is disabled in the configuration.");
            }
            else if (firstTime && PendingTracks.Count > 0)
            {
                Log(MersoLogLevel.Info, "Merso: " + PendingTracks.Count + " events waiting to be sent.");
            }
        }

        /// <summary>
        /// Stores an event and returns its event_id. The runner sends it in batches.
        /// If Track is called before Initialize, the event stays in PendingTracks and goes out on the first flush.
        /// </summary>
        public static string Track(TelemetryEventType type, string eventName, IDictionary<string, object> payload = null)
        {
            return Track(type, eventName, payload, null);
        }

        /// <summary>
        /// Same as Track, but the event keeps the given session_id instead of the current one.
        /// MersoSessionTracker uses it to close a previous session (crash).
        /// </summary>
        internal static string Track(TelemetryEventType type, string eventName, IDictionary<string, object> payload, string sessionId)
        {
            // An empty name is a programming error. Conventions (PascalCase, snake_case, flat payload)
            // only warn, once per event name and flag; the server flags the rest.
            if (string.IsNullOrWhiteSpace(eventName))
            {
                throw new ArgumentException("Merso: Track needs an eventName.", nameof(eventName));
            }

            WarnConventions(eventName, payload);

            var id = Guid.NewGuid().ToString("D");
            var track = new PendingTrack(id, type, eventName, CopyPayload(payload), DateTime.UtcNow, null, sessionId);
            if (IsOffMainThread())
            {
                // PlayerPrefs only works on the main thread. DrainInbox adds the identity.
                queue.EnqueueFromAnyThread(track);
            }
            else
            {
                queue.Add(track.WithIdentity(Identity.PlayerId, sessionId ?? Identity.SessionId));
            }

            return id;
        }

        /// <summary>Sends the pending events now, without waiting for the batch or the interval. Call it from the main thread.</summary>
        public static void Flush()
        {
            queue.Flush();
        }

        /// <summary>
        /// Diagnostics: when true, the queue keeps and persists events but does not send them,
        /// to try offline behaviour from the Event Debugger. Turning it off resumes sending.
        /// </summary>
        public static bool SimulateOffline
        {
            get => queue.SimulateOffline;
            set => queue.SimulateOffline = value;
        }

        public static void SetPlayerId(string playerId)
        {
            Identity.SetPlayerId(playerId);
        }

        static MersoTelemetryConfig LoadConfigFromResources()
        {
            return Resources.Load<MersoTelemetryConfig>(MersoTelemetryConfig.ResourceName);
        }

        static EventQueue CreateQueue()
        {
            var created = new EventQueue(
                () => new UnityWebRequestTransport(config != null ? config.RequestTimeoutSec : 10),
                EventStores.CreateDefault);
            created.ResultReady += RaiseEventResult;
            return created;
        }

        static void RaiseEventResult(EventResult result)
        {
            var handler = OnEventResult;
            if (handler == null)
            {
                return;
            }

            try
            {
                handler(result);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        static void SubscribeToRunner()
        {
            var runner = MersoTelemetryRunner.Ensure();
            if (ReferenceEquals(runner, subscribedRunner))
            {
                return;
            }

            subscribedRunner = runner;
            runner.Updated += OnUpdated;
            runner.ApplicationPaused += OnApplicationPaused;
            runner.ApplicationQuitting += OnApplicationQuitting;
        }

        static void OnUpdated()
        {
            queue.Tick(Time.unscaledDeltaTime);
        }

        static void OnApplicationPaused(bool paused)
        {
            if (paused)
            {
                queue.Persist();
                queue.Flush();
            }
        }

        static void OnApplicationQuitting()
        {
            // The app does not wait for the response; the events are already on disk for the next launch.
            queue.Persist();
            queue.Flush();
        }

        static void MarkMainThread()
        {
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        static bool IsOffMainThread()
        {
            return mainThreadId >= 0 && Thread.CurrentThread.ManagedThreadId != mainThreadId;
        }

        internal static void SetConfigLoaderForTests(Func<MersoTelemetryConfig> loader)
        {
            configLoader = loader ?? LoadConfigFromResources;
        }

        internal static void SetTransportForTests(ITransport transport)
        {
            queue.SetTransport(transport);
        }

        internal static void TickForTests(float deltaSeconds)
        {
            queue.Tick(deltaSeconds);
        }

        internal static void SetEventStoreForTests(IEventStore store)
        {
            queue.SetStore(store);
        }

        internal static void ResetStateForTests()
        {
            configLoader = LoadConfigFromResources;
            OnEventResult = null;
            queue = CreateQueue();
            queue.SetStore(new MemoryEventStore());
            lock (WarnedConventions)
            {
                WarnedConventions.Clear();
            }

            config = null;
            initialized = false;
            subscribedRunner = null;
            MarkMainThread();
            Identity.ResetForTests();
            MersoSessionTracker.ResetForTests();
            if (MersoTelemetryRunner.Instance != null)
            {
                var host = MersoTelemetryRunner.Instance.gameObject;
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(host);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(host);
                }
            }
        }

        static void WarnConventions(string eventName, IDictionary<string, object> payload)
        {
            foreach (var flag in TrackValidation.Check(eventName, payload))
            {
                bool first;
                lock (WarnedConventions)
                {
                    // Track may run on a worker thread.
                    first = WarnedConventions.Add(flag + "|" + eventName);
                }

                if (first)
                {
                    Log(MersoLogLevel.Warning, "Merso: " + flag + " in event '" + eventName + "'. The server will flag it.");
                }
            }
        }

        static IReadOnlyDictionary<string, object> CopyPayload(IDictionary<string, object> payload)
        {
            if (payload == null || payload.Count == 0)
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

        internal static void Log(MersoLogLevel level, string message)
        {
            var minimum = config != null ? config.LogLevel : MersoLogLevel.Warning;
            if (level < minimum)
            {
                return;
            }

            if (level >= MersoLogLevel.Error)
            {
                Debug.LogError(message);
            }
            else if (level == MersoLogLevel.Warning)
            {
                Debug.LogWarning(message);
            }
            else
            {
                Debug.Log(message);
            }
        }
    }

    /// <summary>Test access to static state. Not part of the game API.</summary>
    public static class MersoTelemetryTesting
    {
        public static void Reset()
        {
            MersoTelemetry.ResetStateForTests();
        }

        /// <summary>
        /// Replaces the loading of Resources/MersoTelemetryConfig. Reset() restores it.
        /// This way a test does not depend on whether the project has the asset or not.
        /// </summary>
        public static void SetConfigLoader(Func<MersoTelemetryConfig> loader)
        {
            MersoTelemetry.SetConfigLoaderForTests(loader);
        }

        /// <summary>Replaces the transport. Reset() restores the real one.</summary>
        public static void SetTransport(ITransport transport)
        {
            MersoTelemetry.SetTransportForTests(transport);
        }

        /// <summary>Advances the queue as the runner does each frame.</summary>
        public static void Tick(float deltaSeconds)
        {
            MersoTelemetry.TickForTests(deltaSeconds);
        }

        /// <summary>Replaces where pending events are stored. Reset() installs an empty MemoryEventStore.</summary>
        public static void SetEventStore(IEventStore store)
        {
            MersoTelemetry.SetEventStoreForTests(store);
        }
    }
}
