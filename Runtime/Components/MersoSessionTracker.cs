using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Merso.One
{
    /// <summary>
    /// Sends the five SESSION events with no code: add it to a scene and it tracks
    /// SessionStarted, SessionHeartbeat, AppBackgrounded, AppForegrounded and SessionEnded.
    /// Time comes from Time.realtimeSinceStartup, so timeScale does not affect it.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Merso/Session Tracker")]
    public sealed class MersoSessionTracker : MonoBehaviour
    {
        /// <summary>PlayerPrefs key of the open session: "session_id|elapsed_sec". Deleted on a normal quit.</summary>
        public const string OpenSessionKey = "merso.open_session";

        public const string ReasonNormal = "normal";
        public const string ReasonTimeout = "timeout";
        public const string ReasonCrash = "crash";

        const string Unknown = "unknown";

        static readonly Func<float> RealtimeClock = () => Time.realtimeSinceStartup;
        static Func<float> clock = RealtimeClock;

        // The session outlives the component, so a tracker in the next scene does not start it again.
        static string activeSessionId;
        static float activeSessionStart;

        [SerializeField] float heartbeatIntervalSec = 60f;
        [SerializeField] float sessionTimeoutSec = 1800f;
        [SerializeField] bool dontDestroyOnLoad = true;

        float lastHeartbeat;
        float pausedAt;
        bool paused;
        bool ended;

        public static MersoSessionTracker Instance { get; private set; }

        public float HeartbeatIntervalSec => Mathf.Max(1f, heartbeatIntervalSec);
        public float SessionTimeoutSec => Mathf.Max(1f, sessionTimeoutSec);
        public bool DontDestroyOnLoadEnabled => dontDestroyOnLoad;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("Merso: there is already a MersoSessionTracker on '" + Instance.name
                    + "'. The one on '" + name + "' is disabled.", this);
                enabled = false;
                return;
            }

            Instance = this;
            if (dontDestroyOnLoad && Application.isPlaying)
            {
                if (transform.parent == null)
                {
                    DontDestroyOnLoad(gameObject);
                }
                else
                {
                    Debug.LogWarning("Merso: MersoSessionTracker on '" + name
                        + "' is not a root object, so it cannot survive a scene change.", this);
                }
            }
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        void Start()
        {
            if (Instance != this)
            {
                return;
            }

            var now = clock();
            if (activeSessionId == Identity.SessionId)
            {
                lastHeartbeat = now;
                return;
            }

            CloseUnfinishedSession();
            StartSession(now);
        }

        void Update()
        {
            if (Instance != this || paused || ended)
            {
                return;
            }

            var now = clock();
            if (now - lastHeartbeat < HeartbeatIntervalSec)
            {
                return;
            }

            lastHeartbeat = now;
            var elapsed = Seconds(now - activeSessionStart);
            MersoTelemetry.Track(TelemetryEventType.Session, "SessionHeartbeat",
                new Dictionary<string, object> { ["elapsed_sec"] = elapsed });
            SaveOpenSession(elapsed);
        }

        void OnApplicationPause(bool pause)
        {
            if (Instance != this || ended || activeSessionId == null)
            {
                return;
            }

            if (pause)
            {
                Background();
            }
            else
            {
                Foreground();
            }
        }

        void OnApplicationQuit()
        {
            if (Instance != this || ended || activeSessionId == null)
            {
                return;
            }

            ended = true;
            var end = paused ? pausedAt : clock();
            EndSession(ReasonNormal, Seconds(end - activeSessionStart));
            PlayerPrefs.DeleteKey(OpenSessionKey);
            PlayerPrefs.Save();
        }

        void Background()
        {
            if (paused)
            {
                return;
            }

            paused = true;
            pausedAt = clock();
            SaveOpenSession(Seconds(pausedAt - activeSessionStart));
            MersoTelemetry.Track(TelemetryEventType.Session, "AppBackgrounded");
            MersoTelemetry.Flush();
        }

        void Foreground()
        {
            if (!paused)
            {
                return;
            }

            paused = false;
            var now = clock();
            if (now - pausedAt > SessionTimeoutSec)
            {
                // The session ends when the app went to the background, not when it came back.
                EndSession(ReasonTimeout, Seconds(pausedAt - activeSessionStart));
                Identity.StartNewSession();
                StartSession(now);
                return;
            }

            lastHeartbeat = now;
            MersoTelemetry.Track(TelemetryEventType.Session, "AppForegrounded");
        }

        void StartSession(float now)
        {
            activeSessionId = Identity.SessionId;
            activeSessionStart = now;
            lastHeartbeat = now;
            SaveOpenSession(0);
            MersoTelemetry.Track(TelemetryEventType.Session, "SessionStarted", new Dictionary<string, object>
            {
                ["device"] = OrUnknown(SystemInfo.deviceModel),
                ["platform"] = OrUnknown(PlatformResolver.Current),
                ["app_version"] = OrUnknown(Application.version),
            });
        }

        /// <summary>A marker left by the previous launch means it never reached OnApplicationQuit.</summary>
        static void CloseUnfinishedSession()
        {
            var marker = PlayerPrefs.GetString(OpenSessionKey, string.Empty);
            if (string.IsNullOrEmpty(marker))
            {
                return;
            }

            var parts = marker.Split('|');
            var previous = parts[0];
            if (string.IsNullOrEmpty(previous) || previous == Identity.SessionId)
            {
                return;
            }

            var duration = 0;
            if (parts.Length > 1)
            {
                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out duration);
            }

            MersoTelemetry.Track(TelemetryEventType.Session, "SessionEnded",
                EndedPayload(ReasonCrash, Math.Max(0, duration)), previous);
        }

        static void EndSession(string reason, int durationSec)
        {
            MersoTelemetry.Track(TelemetryEventType.Session, "SessionEnded", EndedPayload(reason, durationSec));
        }

        static Dictionary<string, object> EndedPayload(string reason, int durationSec)
        {
            return new Dictionary<string, object>
            {
                ["duration_sec"] = durationSec,
                ["reason"] = reason,
            };
        }

        static void SaveOpenSession(int elapsedSec)
        {
            PlayerPrefs.SetString(OpenSessionKey,
                activeSessionId + "|" + elapsedSec.ToString(CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }

        static int Seconds(float value)
        {
            return Mathf.Max(0, Mathf.FloorToInt(value));
        }

        static string OrUnknown(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? Unknown : value;
        }

        internal static void SetClockForTests(Func<float> next)
        {
            clock = next ?? RealtimeClock;
        }

        internal static void ResetForTests()
        {
            clock = RealtimeClock;
            activeSessionId = null;
            activeSessionStart = 0f;
            PlayerPrefs.DeleteKey(OpenSessionKey);
            if (Instance != null)
            {
                var host = Instance.gameObject;
                Instance = null;
                if (Application.isPlaying)
                {
                    Destroy(host);
                }
                else
                {
                    DestroyImmediate(host);
                }
            }
        }
    }

    /// <summary>Test access to MersoSessionTracker. Not part of the game API.</summary>
    public static class MersoSessionTrackerTesting
    {
        /// <summary>Replaces Time.realtimeSinceStartup. MersoTelemetryTesting.Reset() restores it.</summary>
        public static void SetClock(Func<float> clock)
        {
            MersoSessionTracker.SetClockForTests(clock);
        }
    }
}
