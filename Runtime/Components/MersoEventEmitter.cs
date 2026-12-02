using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Merso.One
{
    /// <summary>
    /// Sends a configured catalog event with no code: pick the event in the inspector, fill its fields
    /// and wire SendEvent() to a UnityEvent (for example Button.onClick). Send() is the code API and
    /// returns the event_id; Unity's persistent listener only lists void methods, so it does not appear
    /// in the inspector. The fields come from the catalog, so they stay in sync with it.
    /// The custom inspector shows only the fields that apply to the selected event.
    /// </summary>
    [AddComponentMenu("Merso/Event Emitter")]
    public sealed class MersoEventEmitter : MonoBehaviour
    {
        [Tooltip("The catalog event to send. Custom sends a free event name.")]
        [SerializeField] CatalogEventId eventId = CatalogEventId.Custom;

        [Tooltip("Event name sent when Event Id is Custom.")]
        [SerializeField] string customEventName = string.Empty;

        [Tooltip("Event type sent when Event Id is Custom.")]
        [SerializeField] TelemetryEventType customType = TelemetryEventType.Behavioral;

        [SerializeField] List<FieldValue> fields = new List<FieldValue>();

        [Space]
        [Tooltip("Raised when the event is accepted by the server (or counted as a duplicate).")]
        public UnityEvent onAccepted = new UnityEvent();

        [Tooltip("Raised when the event is dropped by the server or after it exhausts retries.")]
        public UnityEvent onFailed = new UnityEvent();

        [Tooltip("Raised on every result for this emitter's events, with the full EventResult.")]
        public EventResultEvent onResult = new EventResultEvent();

        readonly HashSet<string> pending = new HashSet<string>();
        bool subscribed;

        public CatalogEventId EventId => eventId;
        public IReadOnlyList<FieldValue> Fields => fields;

        void OnEnable()
        {
            EnsureSubscribed();
        }

        void OnDisable()
        {
            if (subscribed)
            {
                MersoTelemetry.OnEventResult -= HandleResult;
                subscribed = false;
            }
        }

        /// <summary>Rebuilds the field list from the catalog when the chosen event changes, keeping matching values.</summary>
        void OnValidate()
        {
            SyncFieldsToCatalog();
        }

        /// <summary>Sends the event with the configured field values. Returns the event_id, or null if it was not sent.</summary>
        public string Send()
        {
            if (!TryResolve(out var type, out var eventName))
            {
                return null;
            }

            Dictionary<string, object> payload;
            try
            {
                payload = BuildPayload(eventName);
            }
            catch (ArgumentException exception)
            {
                Debug.LogWarning("Merso: Event Emitter on '" + gameObject.name + "' could not build '"
                    + eventName + "': " + exception.Message, this);
                return null;
            }

            if (payload == null)
            {
                return null;
            }

            EnsureSubscribed();
            var id = MersoTelemetry.Track(type, eventName, payload.Count > 0 ? payload : null);
            pending.Add(id);
            return id;
        }

        /// <summary>Writes the value into the field marked dynamic, then sends. Works with Slider/InputField events.</summary>
        public string SendWithString(string value)
        {
            return FillDynamic(field => field.stringValue = value) ? Send() : null;
        }

        public string SendWithInt(int value)
        {
            return FillDynamic(field => field.intValue = value) ? Send() : null;
        }

        public string SendWithFloat(float value)
        {
            return FillDynamic(field => field.floatValue = value) ? Send() : null;
        }

        public string SendWithBool(bool value)
        {
            return FillDynamic(field => field.boolValue = value) ? Send() : null;
        }

        /// <summary>
        /// Same as Send(), for a persistent UnityEvent such as Button.onClick.
        /// Those listeners only list void methods, so Send() itself never appears there.
        /// </summary>
        public void SendEvent()
        {
            Send();
        }

        /// <summary>Same as SendWithString, as a void method a persistent UnityEvent can call.</summary>
        public void SendEventWithString(string value)
        {
            SendWithString(value);
        }

        /// <summary>Same as SendWithInt, as a void method a persistent UnityEvent can call.</summary>
        public void SendEventWithInt(int value)
        {
            SendWithInt(value);
        }

        /// <summary>Same as SendWithFloat, as a void method a persistent UnityEvent can call.</summary>
        public void SendEventWithFloat(float value)
        {
            SendWithFloat(value);
        }

        /// <summary>Same as SendWithBool, as a void method a persistent UnityEvent can call.</summary>
        public void SendEventWithBool(bool value)
        {
            SendWithBool(value);
        }

        /// <summary>Sets a field's value from code: emitter.Set("level_id", "lvl_3").Send();</summary>
        public MersoEventEmitter Set(string fieldName, object value)
        {
            var field = fields.Find(f => f.name == fieldName);
            if (field == null)
            {
                Debug.LogWarning("Merso: '" + fieldName + "' is not a field of the event on '"
                    + gameObject.name + "'.", this);
                return this;
            }

            field.Assign(value);
            field.include = true;
            return this;
        }

        bool TryResolve(out TelemetryEventType type, out string eventName)
        {
            if (eventId == CatalogEventId.Custom)
            {
                type = customType;
                eventName = customEventName;
                if (string.IsNullOrWhiteSpace(eventName))
                {
                    Debug.LogWarning("Merso: Event Emitter on '" + gameObject.name
                        + "' has no custom event name.", this);
                    return false;
                }

                return true;
            }

            var definition = Catalog.Find(eventId);
            type = definition.EventType;
            eventName = definition.EventName;
            return true;
        }

        Dictionary<string, object> BuildPayload(string eventName)
        {
            var payload = new Dictionary<string, object>(fields.Count);
            foreach (var field in fields)
            {
                if (field.required)
                {
                    if (field.IsMissing())
                    {
                        Debug.LogWarning("Merso: '" + eventName + "' on '" + gameObject.name
                            + "' is missing required field '" + field.name + "'.", this);
                        return null;
                    }
                }
                else if (!field.include || field.IsMissing())
                {
                    // An optional field is sent only when it is included and has a value.
                    continue;
                }

                payload[field.name] = field.ToPayloadValue();
            }

            return payload;
        }

        bool FillDynamic(Action<FieldValue> set)
        {
            var field = fields.Find(f => f.isDynamic);
            if (field == null)
            {
                Debug.LogWarning("Merso: Event Emitter on '" + gameObject.name
                    + "' has no field marked dynamic.", this);
                return false;
            }

            set(field);
            field.include = true;
            return true;
        }

        /// <summary>
        /// Rebuilds fields from the catalog, keeping values whose name and type still match.
        /// The custom inspector calls this inside one undo step. OnValidate calls it for every other edit.
        /// </summary>
        internal void SyncFieldsToCatalog()
        {
            var definition = Catalog.Find(eventId);
            if (definition == null)
            {
                // Custom keeps whatever fields were added by hand.
                return;
            }

            var previous = fields ?? new List<FieldValue>();
            var rebuilt = new List<FieldValue>(definition.Fields.Count);
            foreach (var catalogField in definition.Fields)
            {
                var value = previous.Find(f => f.name == catalogField.Name && f.type == catalogField.Type)
                    ?? new FieldValue { stringValue = string.Empty };
                value.name = catalogField.Name;
                value.type = catalogField.Type;
                value.required = catalogField.Required;
                rebuilt.Add(value);
            }

            fields = rebuilt;
        }

        void EnsureSubscribed()
        {
            if (subscribed)
            {
                return;
            }

            MersoTelemetry.OnEventResult += HandleResult;
            subscribed = true;
        }

        void HandleResult(EventResult result)
        {
            if (result == null || !pending.Contains(result.EventId))
            {
                return;
            }

            onResult.Invoke(result);

            switch (result.Delivery)
            {
                case DeliveryStatus.Accepted:
                case DeliveryStatus.Duplicate:
                    onAccepted.Invoke();
                    pending.Remove(result.EventId);
                    break;
                case DeliveryStatus.Failed:
                    onFailed.Invoke();
                    pending.Remove(result.EventId);
                    break;
                default:
                    // Queued, Sending or Retrying: not final, keep waiting for the next result.
                    break;
            }
        }
    }
}
