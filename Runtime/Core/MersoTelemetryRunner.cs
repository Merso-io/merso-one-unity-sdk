using System;
using UnityEngine;

namespace Merso.One
{
    /// <summary>
    /// Hidden object that lives across scenes and forwards the app lifecycle.
    /// The queue subscribes to these events.
    /// </summary>
    public sealed class MersoTelemetryRunner : MonoBehaviour
    {
        public static MersoTelemetryRunner Instance { get; private set; }

        public event Action Updated;
        public event Action<bool> ApplicationPaused;
        public event Action<bool> ApplicationFocused;
        public event Action ApplicationQuitting;

        public static MersoTelemetryRunner Ensure()
        {
            if (Instance != null)
            {
                return Instance;
            }

            var host = new GameObject(nameof(MersoTelemetryRunner));
            host.hideFlags = HideFlags.HideAndDontSave;
            return host.AddComponent<MersoTelemetryRunner>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            hideFlags = HideFlags.HideAndDontSave;
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        void Update()
        {
            Updated?.Invoke();
        }

        void OnApplicationPause(bool paused)
        {
            ApplicationPaused?.Invoke(paused);
        }

        void OnApplicationFocus(bool hasFocus)
        {
            ApplicationFocused?.Invoke(hasFocus);
        }

        void OnApplicationQuit()
        {
            ApplicationQuitting?.Invoke();
        }
    }
}
