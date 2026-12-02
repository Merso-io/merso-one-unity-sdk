using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Merso.One.Samples
{
    /// <summary>
    /// Paints the latest <see cref="EventResult"/> on the demo card and shows a "Sending" state while
    /// events are in flight. Call <see cref="ShowPending"/> from code or <see cref="ShowSending"/> from a
    /// UnityEvent when an event is sent. Each final result (Accepted, Duplicate or Failed) clears one pending event.
    /// </summary>
    public sealed class ResultPanel : MonoBehaviour
    {
        const float DotInterval = 0.35f;

        static readonly Color Success = new Color(0f, 0.831f, 0.510f, 1f);
        static readonly Color Warning = new Color(0.961f, 0.620f, 0.043f, 1f);
        static readonly Color Danger = new Color(0.937f, 0.267f, 0.267f, 1f);
        static readonly Color Info = new Color(0.220f, 0.741f, 0.973f, 1f);
        static readonly Color Dim = new Color(0.612f, 0.639f, 0.686f, 1f);
        static readonly Color Text = new Color(0.941f, 0.957f, 0.973f, 1f);

        [SerializeField] TMP_Text eventNameLabel;
        [SerializeField] TMP_Text eventIdLabel;
        [SerializeField] TMP_Text deliveryLabel;
        [SerializeField] Image deliveryChip;
        [SerializeField] TMP_Text mappingLabel;
        [SerializeField] Image mappingChip;

        int pending;
        int dots;
        float dotTimer;

        /// <summary>Events sent and not yet answered by the server.</summary>
        public int Pending => pending;

        /// <summary>UnityEvent target with no arguments. Used by the Inspector scene, where the event id is not available.</summary>
        public void ShowSending()
        {
            ShowPending(null);
        }

        /// <summary>Code target. Shows the event name while it is in flight.</summary>
        public void ShowPending(string eventName)
        {
            pending++;

            if (eventNameLabel != null)
            {
                eventNameLabel.text = string.IsNullOrEmpty(eventName) ? "Sending event" : eventName;
                eventNameLabel.color = Text;
            }

            Paint(mappingChip, mappingLabel, Dim, "—");
            Paint(deliveryChip, deliveryLabel, Info, "Sending");
            dotTimer = 0f;
            dots = 0;
        }

        /// <summary>UnityEvent target. Safe to call with a null result: the card stays unchanged.</summary>
        public void Show(EventResult result)
        {
            if (result == null)
            {
                return;
            }

            if (IsFinal(result.Delivery) && pending > 0)
            {
                pending--;
            }

            if (eventNameLabel != null)
            {
                eventNameLabel.text = string.IsNullOrEmpty(result.EventName) ? "—" : result.EventName;
                eventNameLabel.color = Text;
            }

            if (eventIdLabel != null)
            {
                eventIdLabel.text = string.IsNullOrEmpty(result.EventId) ? "—" : result.EventId;
                eventIdLabel.color = Dim;
            }

            if (pending == 0)
            {
                Paint(deliveryChip, deliveryLabel, DeliveryColor(result.Delivery), result.Delivery.ToString());
            }

            Paint(mappingChip, mappingLabel, MappingColor(result.Mapping), result.Mapping.ToString());
        }

        void Update()
        {
            if (pending <= 0)
            {
                return;
            }

            dotTimer += Time.unscaledDeltaTime;
            if (dotTimer >= DotInterval)
            {
                dotTimer = 0f;
                dots = (dots + 1) % 4;
            }

            if (deliveryLabel != null)
            {
                deliveryLabel.text = "Sending" + new string('.', dots);
                deliveryLabel.color = Info;
            }

            if (deliveryChip != null)
            {
                var pulse = Mathf.PingPong(Time.unscaledTime * 1.5f, 1f);
                deliveryChip.color = new Color(Info.r, Info.g, Info.b, Mathf.Lerp(0.10f, 0.26f, pulse));
            }

            if (eventIdLabel != null)
            {
                eventIdLabel.text = pending == 1
                    ? "Waiting for the server"
                    : pending + " events waiting for the server";
                eventIdLabel.color = Dim;
            }
        }

        static bool IsFinal(DeliveryStatus delivery)
        {
            return delivery == DeliveryStatus.Accepted
                || delivery == DeliveryStatus.Duplicate
                || delivery == DeliveryStatus.Failed;
        }

        static void Paint(Image chip, TMP_Text label, Color tone, string text)
        {
            if (chip != null)
            {
                chip.color = new Color(tone.r, tone.g, tone.b, 0.16f);
            }

            if (label != null)
            {
                label.color = tone;
                label.text = text;
            }
        }

        static Color DeliveryColor(DeliveryStatus delivery)
        {
            switch (delivery)
            {
                case DeliveryStatus.Accepted:
                case DeliveryStatus.Duplicate:
                    return Success;
                case DeliveryStatus.Failed:
                    return Danger;
                case DeliveryStatus.Retrying:
                    return Warning;
                default:
                    return Info;
            }
        }

        static Color MappingColor(MappingStatus mapping)
        {
            switch (mapping)
            {
                case MappingStatus.Mapped:
                    return Success;
                case MappingStatus.Unmapped:
                    return Warning;
                case MappingStatus.Invalid:
                    return Danger;
                default:
                    return Dim;
            }
        }
    }
}
