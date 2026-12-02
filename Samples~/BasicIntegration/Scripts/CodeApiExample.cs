using System.Collections.Generic;
using UnityEngine;

namespace Merso.One.Samples
{
    /// <summary>
    /// Same three events as the Inspector scene, sent through the generated wrappers
    /// (MersoTelemetry.Behavioral / MersoTelemetry.Transactional). Buttons call the Send methods.
    /// Only results for those calls reach the panel, so session events stay in the Event Debugger.
    /// </summary>
    public sealed class CodeApiExample : MonoBehaviour
    {
        [SerializeField] ResultPanel results;

        readonly HashSet<string> sent = new HashSet<string>();

        void OnEnable()
        {
            MersoTelemetry.OnEventResult += HandleResult;
        }

        void OnDisable()
        {
            MersoTelemetry.OnEventResult -= HandleResult;
        }

        public void SendLevelFailed()
        {
            Track(MersoTelemetry.Behavioral.LevelFailed("lvl_demo", 1), "LevelFailed");
        }

        public void SendPurchaseUIShown()
        {
            Track(MersoTelemetry.Transactional.PurchaseUIShown("offer_demo", 499, Currency.Usd, "demo_button"), "PurchaseUIShown");
        }

        public void SendPurchaseCompleted()
        {
            Track(MersoTelemetry.Transactional.PurchaseCompleted("txn_demo", 499, Currency.Usd), "PurchaseCompleted");
        }

        void Track(string eventId, string eventName)
        {
            if (string.IsNullOrEmpty(eventId))
            {
                return;
            }

            sent.Add(eventId);
            if (results != null)
            {
                results.ShowPending(eventName);
            }
        }

        void HandleResult(EventResult result)
        {
            if (result == null || results == null || !sent.Contains(result.EventId))
            {
                return;
            }

            results.Show(result);
        }
    }
}
