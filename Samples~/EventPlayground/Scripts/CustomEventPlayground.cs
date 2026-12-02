using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Merso.One.Samples.PlaygroundUi;

namespace Merso.One.Samples
{
    /// <summary>
    /// Free-form playground: you choose the event name, the event type and any key/value fields.
    /// Local <see cref="TrackValidation"/> flags are shown before sending, the payload JSON can be
    /// copied, and the event goes out with <see cref="MersoTelemetry.Track"/> plus
    /// <see cref="MersoTelemetry.Flush"/>.
    /// </summary>
    public sealed class CustomEventPlayground : MonoBehaviour
    {
        const float DotInterval = 0.35f;
        const float CopiedSeconds = 1.5f;

        [SerializeField] TMP_InputField nameInput;
        [SerializeField] TMP_Dropdown typeDropdown;
        [SerializeField] RectTransform fieldContent;
        [SerializeField] CustomFieldRow rowPrefab;
        [SerializeField] Button addFieldButton;
        [SerializeField] TMP_Text payloadLabel;
        [SerializeField] Button copyButton;
        [SerializeField] TMP_Text copyLabel;
        [SerializeField] TMP_Text checksLabel;
        [SerializeField] TMP_Text environmentLabel;
        [SerializeField] TMP_Text warningLabel;
        [SerializeField] Button sendButton;
        [SerializeField] TMP_Text deliveryLabel;
        [SerializeField] Image deliveryChip;
        [SerializeField] TMP_Text mappingLabel;
        [SerializeField] Image mappingChip;
        [SerializeField] TMP_Text resultBody;

        readonly List<CustomFieldRow> rows = new List<CustomFieldRow>();
        readonly List<TelemetryEventType> types = new List<TelemetryEventType>();

        string pendingId;
        bool waiting;
        int dots;
        float dotTimer;
        float copiedTimer;

        void Awake()
        {
            MersoTelemetry.Initialize();
            PaintEnvironment();

            var options = new List<string>();
            var behavioral = 0;
            foreach (TelemetryEventType type in Enum.GetValues(typeof(TelemetryEventType)))
            {
                if (type == TelemetryEventType.Behavioral)
                {
                    behavioral = types.Count;
                }

                types.Add(type);
                options.Add(type.ToString());
            }

            typeDropdown.ClearOptions();
            typeDropdown.AddOptions(options);
            typeDropdown.SetValueWithoutNotify(behavioral);
            typeDropdown.RefreshShownValue();

            var placeholder = nameInput.placeholder as TMP_Text;
            if (placeholder != null)
            {
                placeholder.text = "PascalCaseName";
                placeholder.color = Dim;
            }

            nameInput.onValueChanged.AddListener(delegate { RefreshJson(); });
            addFieldButton.onClick.AddListener(AddRow);
            copyButton.onClick.AddListener(CopyJson);
            sendButton.onClick.AddListener(Send);
            AddRow();
            ShowIdle();
        }

        void OnEnable()
        {
            MersoTelemetry.OnEventResult += HandleResult;
        }

        void OnDisable()
        {
            MersoTelemetry.OnEventResult -= HandleResult;
        }

        void Update()
        {
            if (copiedTimer > 0f)
            {
                copiedTimer -= Time.unscaledDeltaTime;
                if (copiedTimer <= 0f)
                {
                    copyLabel.text = "Copy JSON";
                }
            }

            if (!waiting)
            {
                return;
            }

            dotTimer += Time.unscaledDeltaTime;
            if (dotTimer >= DotInterval)
            {
                dotTimer = 0f;
                dots = (dots + 1) % 4;
            }

            deliveryLabel.text = "Sending" + new string('.', dots);
            deliveryLabel.color = Info;
            if (deliveryChip != null)
            {
                var pulse = Mathf.PingPong(Time.unscaledTime * 1.5f, 1f);
                deliveryChip.color = new Color(Info.r, Info.g, Info.b, Mathf.Lerp(0.10f, 0.26f, pulse));
            }
        }

        void AddRow()
        {
            var row = Instantiate(rowPrefab, fieldContent);
            row.gameObject.SetActive(true);
            row.Init(RefreshJson, RemoveRow);
            rows.Add(row);
            LayoutRebuilder.ForceRebuildLayoutImmediate(fieldContent);
            RefreshJson();
        }

        void RemoveRow(CustomFieldRow row)
        {
            rows.Remove(row);
            if (row != null)
            {
                Destroy(row.gameObject);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(fieldContent);
            RefreshJson();
        }

        void RefreshJson()
        {
            List<KeyValuePair<string, object>> pairs;
            string error;
            Collect(false, out pairs, out error);
            payloadLabel.text = Format(pairs);
            RefreshChecks(pairs);
        }

        void RefreshChecks(List<KeyValuePair<string, object>> pairs)
        {
            var eventName = nameInput.text.Trim();
            if (eventName.Length == 0)
            {
                checksLabel.text = "Enter an event name to check it.";
                checksLabel.color = Dim;
                return;
            }

            var flags = TrackValidation.Check(eventName, pairs);
            if (flags.Count == 0)
            {
                checksLabel.text = "No flags. The name and keys follow the conventions.";
                checksLabel.color = Success;
                return;
            }

            var builder = new StringBuilder();
            for (var i = 0; i < flags.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append("\n");
                }

                builder.Append(flags[i]);
                builder.Append(": ");
                builder.Append(Hint(flags[i]));
            }

            checksLabel.text = builder.ToString();
            checksLabel.color = Warning;
        }

        static string Hint(string flag)
        {
            switch (flag)
            {
                case TrackValidation.NonPascalEventName:
                    return "use PascalCase for the event name, for example LevelFailed";
                case TrackValidation.NonSnakeCaseKeys:
                    return "use snake_case for field names, for example level_id";
                case TrackValidation.NestedPayload:
                    return "send flat values only, no objects or lists";
                default:
                    return string.Empty;
            }
        }

        void CopyJson()
        {
            GUIUtility.systemCopyBuffer = payloadLabel.text;
            copyLabel.text = "Copied";
            copiedTimer = CopiedSeconds;
        }

        public void Send()
        {
            List<KeyValuePair<string, object>> pairs;
            string error;
            if (!Collect(true, out pairs, out error))
            {
                waiting = false;
                Paint(deliveryChip, deliveryLabel, Danger, "Blocked");
                Paint(mappingChip, mappingLabel, Dim, "—");
                resultBody.text = error;
                resultBody.color = Danger;
                return;
            }

            var eventName = nameInput.text.Trim();
            var payload = new Dictionary<string, object>(pairs.Count);
            for (var i = 0; i < pairs.Count; i++)
            {
                payload[pairs[i].Key] = pairs[i].Value;
            }

            var type = types[Mathf.Clamp(typeDropdown.value, 0, types.Count - 1)];
            pendingId = MersoTelemetry.Track(type, eventName, payload.Count > 0 ? payload : null);
            waiting = true;
            dots = 0;
            dotTimer = 0f;
            Paint(mappingChip, mappingLabel, Dim, "—");
            Paint(deliveryChip, deliveryLabel, Info, "Sending");
            resultBody.text = eventName + "\nWaiting for the server\n" + pendingId;
            resultBody.color = Dim;
            MersoTelemetry.Flush();
        }

        void HandleResult(EventResult result)
        {
            if (result == null || result.EventId != pendingId)
            {
                return;
            }

            var final = result.Delivery == DeliveryStatus.Accepted
                || result.Delivery == DeliveryStatus.Duplicate
                || result.Delivery == DeliveryStatus.Failed;
            if (final)
            {
                waiting = false;
            }

            Paint(deliveryChip, deliveryLabel, DeliveryColor(result.Delivery), result.Delivery.ToString());
            Paint(mappingChip, mappingLabel, MappingColor(result.Mapping), result.Mapping.ToString());
            resultBody.text = ResultText(result);
            resultBody.color = Body;
        }

        bool Collect(bool report, out List<KeyValuePair<string, object>> pairs, out string error)
        {
            pairs = new List<KeyValuePair<string, object>>();
            error = null;
            var invalid = 0;
            var seen = new HashSet<string>();
            for (var i = 0; i < rows.Count; i++)
            {
                string key;
                object value;
                string rowError;
                var read = rows[i].TryRead(report, out key, out value, out rowError);
                if (read == CustomFieldRow.ReadResult.Invalid)
                {
                    invalid++;
                }
                else if (read == CustomFieldRow.ReadResult.Ok)
                {
                    if (seen.Add(key))
                    {
                        pairs.Add(new KeyValuePair<string, object>(key, value));
                    }
                    else
                    {
                        rowError = "Duplicate field name";
                        rows[i].SetError(rowError);
                        invalid++;
                    }
                }

                if (rowError != null && error == null)
                {
                    error = rowError;
                }
            }

            if (!report)
            {
                return invalid == 0;
            }

            if (nameInput.text.Trim().Length == 0)
            {
                error = "Enter an event name before sending.";
                return false;
            }

            if (invalid == 0)
            {
                return true;
            }

            error = invalid == 1
                ? "Fix the highlighted field before sending."
                : "Fix the " + invalid.ToString(CultureInfo.InvariantCulture) + " highlighted fields before sending.";
            return false;
        }

        void PaintEnvironment()
        {
            var config = MersoTelemetry.Config;
            MersoTelemetryEnvironment environment;
            warningLabel.gameObject.SetActive(true);
            if (config == null || !config.TryGetActiveEnvironment(out environment))
            {
                environmentLabel.text = "NO CONFIG";
                warningLabel.text = "Missing Resources/MersoTelemetryConfig. Events are not sent.";
                return;
            }

            var label = string.IsNullOrEmpty(environment.name) ? "ENV" : environment.name.ToUpperInvariant();
            environmentLabel.text = label;
            warningLabel.text = string.IsNullOrWhiteSpace(environment.apiKey)
                ? "No API key in " + environment.name + ". The event will not reach Accepted."
                : "Custom events are not in the catalog and are sent to your real " + label + " project.";
        }

        void ShowIdle()
        {
            Paint(deliveryChip, deliveryLabel, Dim, "—");
            Paint(mappingChip, mappingLabel, Dim, "—");
            resultBody.text = "Flags\n—\n\nValidation\n—";
            resultBody.color = Dim;
        }
    }
}
