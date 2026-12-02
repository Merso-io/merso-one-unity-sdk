using UnityEngine;

namespace Merso.One
{
    /// <summary>
    /// Surfaces the global MersoTelemetry.OnEventResult as inspector UnityEvents, so a scene can react
    /// to every event result without code. Optional: add it to one GameObject. For a single event, a
    /// MersoEventEmitter already exposes its own onAccepted/onFailed/onResult.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Merso/Telemetry Events")]
    public sealed class MersoTelemetryEvents : MonoBehaviour
    {
        [Tooltip("Raised for every event result the SDK reports, with the full EventResult.")]
        public EventResultEvent onResult = new EventResultEvent();

        void OnEnable()
        {
            MersoTelemetry.OnEventResult += HandleResult;
        }

        void OnDisable()
        {
            MersoTelemetry.OnEventResult -= HandleResult;
        }

        void HandleResult(EventResult result)
        {
            onResult.Invoke(result);
        }
    }
}
