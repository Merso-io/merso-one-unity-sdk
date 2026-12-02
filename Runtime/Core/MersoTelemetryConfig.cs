using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Merso.One
{
    public enum MersoLogLevel
    {
        Verbose = 0,
        Info = 1,
        Warning = 2,
        Error = 3,
        None = 4,
    }

    [Serializable]
    public sealed class MersoTelemetryEnvironment
    {
        public string name = "Dev";

        [Tooltip("Empty: uses the compiled URL for Dev or Prod. With text, this URL is used instead and does not change when the package is updated.")]
        [FormerlySerializedAs("baseUrl")]
        public string baseUrlOverride = "";

        public string apiKey = "";

        /// <summary>
        /// Override when it has text. Otherwise, the constant from <see cref="MersoTelemetryEndpoints"/> for Dev or Prod.
        /// Null if the environment has neither a constant nor an override.
        /// </summary>
        public string ResolveBaseUrl()
        {
            if (!string.IsNullOrWhiteSpace(baseUrlOverride))
            {
                return baseUrlOverride.Trim().TrimEnd('/');
            }

            var compiled = MersoTelemetryEndpoints.ForName(name);
            return string.IsNullOrWhiteSpace(compiled) ? null : compiled;
        }
    }

    /// <summary>
    /// SDK configuration. Loaded from Resources/MersoTelemetryConfig or passed to Initialize.
    /// </summary>
    [CreateAssetMenu(fileName = "MersoTelemetryConfig", menuName = "Merso/Telemetry Config")]
    public sealed class MersoTelemetryConfig : ScriptableObject
    {
        public const int ServerMaxBatchSize = 100;
        public const string ResourceName = "MersoTelemetryConfig";

        [SerializeField] List<MersoTelemetryEnvironment> environments = DefaultEnvironments();
        [SerializeField] string activeEnvironment = "Dev";
        [SerializeField] bool enabled = true;
        [SerializeField] int batchSize = 50;
        [SerializeField] float flushIntervalSec = 10f;
        [SerializeField] int maxQueueSize = 1000;
        [SerializeField] int requestTimeoutSec = 10;
        [SerializeField] bool strictValidation = true;
        [SerializeField] MersoLogLevel logLevel = MersoLogLevel.Warning;

        public IReadOnlyList<MersoTelemetryEnvironment> Environments => environments;
        public string ActiveEnvironment => activeEnvironment;
        public bool Enabled => enabled;
        public int BatchSize => Mathf.Clamp(batchSize, 1, ServerMaxBatchSize);
        public float FlushIntervalSec => Mathf.Max(0.1f, flushIntervalSec);
        public int MaxQueueSize => Mathf.Max(1, maxQueueSize);
        public int RequestTimeoutSec => Mathf.Max(1, requestTimeoutSec);
        public bool StrictValidation => strictValidation;
        public MersoLogLevel LogLevel => logLevel;

        public bool TryGetActiveEnvironment(out MersoTelemetryEnvironment environment)
        {
            if (environments != null)
            {
                for (var i = 0; i < environments.Count; i++)
                {
                    var candidate = environments[i];
                    if (candidate != null && candidate.name == activeEnvironment)
                    {
                        environment = candidate;
                        return true;
                    }
                }
            }

            environment = null;
            return false;
        }

        void Reset()
        {
            environments = DefaultEnvironments();
            activeEnvironment = "Dev";
            enabled = true;
            batchSize = 50;
            flushIntervalSec = 10f;
            maxQueueSize = 1000;
            requestTimeoutSec = 10;
            strictValidation = true;
            logLevel = MersoLogLevel.Warning;
        }

        void OnValidate()
        {
            batchSize = Mathf.Clamp(batchSize, 1, ServerMaxBatchSize);
            flushIntervalSec = Mathf.Max(0.1f, flushIntervalSec);
            maxQueueSize = Mathf.Max(1, maxQueueSize);
            requestTimeoutSec = Mathf.Max(1, requestTimeoutSec);
            if (string.IsNullOrEmpty(activeEnvironment))
            {
                activeEnvironment = "Dev";
            }
        }

        static List<MersoTelemetryEnvironment> DefaultEnvironments()
        {
            return new List<MersoTelemetryEnvironment>
            {
                new MersoTelemetryEnvironment { name = "Dev" },
                new MersoTelemetryEnvironment { name = "Prod" },
            };
        }
    }
}
