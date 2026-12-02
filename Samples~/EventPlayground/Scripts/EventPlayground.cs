using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Merso.One.Samples.PlaygroundUi;

namespace Merso.One.Samples
{
    /// <summary>
    /// Picks a catalog event, builds a form from its fields and sends it with
    /// <see cref="MersoTelemetry.Track"/> followed by <see cref="MersoTelemetry.Flush"/>.
    /// </summary>
    public sealed class EventPlayground : MonoBehaviour
    {
        const float DotInterval = 0.35f;

        [SerializeField] TMP_Dropdown typeDropdown;
        [SerializeField] TMP_Dropdown eventDropdown;
        [SerializeField] RectTransform fieldContent;
        [SerializeField] PlaygroundFieldRow rowPrefab;
        [SerializeField] TMP_Text payloadLabel;
        [SerializeField] TMP_Text environmentLabel;
        [SerializeField] TMP_Text warningLabel;
        [SerializeField] Button sendButton;
        [SerializeField] TMP_Text deliveryLabel;
        [SerializeField] Image deliveryChip;
        [SerializeField] TMP_Text mappingLabel;
        [SerializeField] Image mappingChip;
        [SerializeField] TMP_Text resultBody;

        readonly List<PlaygroundFieldRow> rows = new List<PlaygroundFieldRow>();
        readonly List<TelemetryEventType> types = new List<TelemetryEventType>();
        readonly List<CatalogEventDefinition> visible = new List<CatalogEventDefinition>();

        string pendingId;
        string pendingName = string.Empty;
        bool waiting;
        int dots;
        float dotTimer;

        void Awake()
        {
            MersoTelemetry.Initialize();
            PaintEnvironment();

            var typeOptions = new List<string>();
            var behavioral = 0;
            foreach (TelemetryEventType type in Enum.GetValues(typeof(TelemetryEventType)))
            {
                if (type == TelemetryEventType.Behavioral)
                {
                    behavioral = types.Count;
                }

                types.Add(type);
                typeOptions.Add(type.ToString());
            }

            typeDropdown.ClearOptions();
            typeDropdown.AddOptions(typeOptions);
            typeDropdown.SetValueWithoutNotify(behavioral);
            typeDropdown.RefreshShownValue();
            typeDropdown.onValueChanged.AddListener(OnTypeChanged);
            eventDropdown.onValueChanged.AddListener(OnEventChanged);
            sendButton.onClick.AddListener(Send);
            FillEvents();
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

        void OnTypeChanged(int index)
        {
            FillEvents();
        }

        void OnEventChanged(int index)
        {
            Rebuild();
        }

        /// <summary>
        /// Fills the event dropdown with the catalog events of the selected type, keeping catalog order.
        /// Behavioral opens on LevelFailed, which is the event the scene used to start on.
        /// </summary>
        void FillEvents()
        {
            var type = types[Mathf.Clamp(typeDropdown.value, 0, types.Count - 1)];
            visible.Clear();
            var options = new List<TMP_Dropdown.OptionData>();
            var selected = 0;
            for (var i = 0; i < CatalogDefinitions.Events.Count; i++)
            {
                var definition = CatalogDefinitions.Events[i];
                if (definition.EventType != type)
                {
                    continue;
                }

                if (definition.EventName == "LevelFailed")
                {
                    selected = visible.Count;
                }

                visible.Add(definition);
                options.Add(new TMP_Dropdown.OptionData(definition.EventName));
            }

            eventDropdown.ClearOptions();
            eventDropdown.AddOptions(options);
            eventDropdown.SetValueWithoutNotify(options.Count == 0 ? 0 : selected);
            eventDropdown.RefreshShownValue();
            Rebuild();
        }

        void Rebuild()
        {
            for (var i = rows.Count - 1; i >= 0; i--)
            {
                if (rows[i] != null)
                {
                    Destroy(rows[i].gameObject);
                }
            }

            rows.Clear();

            var definition = Current();
            if (definition == null)
            {
                RefreshJson();
                return;
            }

            for (var i = 0; i < definition.Fields.Count; i++)
            {
                var row = Instantiate(rowPrefab, fieldContent);
                row.gameObject.SetActive(true);
                row.Bind(definition.Fields[i], RefreshJson);
                rows.Add(row);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(fieldContent);
            RefreshJson();
        }

        void RefreshJson()
        {
            List<KeyValuePair<string, object>> pairs;
            string error;
            Collect(false, out pairs, out error);
            payloadLabel.text = pairs.Count == 0 && !string.IsNullOrEmpty(error)
                ? "{\n}"
                : Format(pairs);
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

            var definition = Current();
            var payload = new Dictionary<string, object>(pairs.Count);
            for (var i = 0; i < pairs.Count; i++)
            {
                payload[pairs[i].Key] = pairs[i].Value;
            }

            pendingName = definition.EventName;
            pendingId = MersoTelemetry.Track(
                definition.EventType,
                definition.EventName,
                payload.Count > 0 ? payload : null);
            waiting = true;
            dots = 0;
            dotTimer = 0f;
            Paint(mappingChip, mappingLabel, Dim, "—");
            Paint(deliveryChip, deliveryLabel, Info, "Sending");
            resultBody.text = pendingName + "\nWaiting for the server\n" + pendingId;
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
            for (var i = 0; i < rows.Count; i++)
            {
                object value;
                string rowError;
                var read = rows[i].Read(report, out value, out rowError);
                if (read == PlaygroundFieldRow.ReadResult.Invalid)
                {
                    invalid++;
                    if (error == null)
                    {
                        error = rowError;
                    }
                }
                else if (read == PlaygroundFieldRow.ReadResult.Ok)
                {
                    pairs.Add(new KeyValuePair<string, object>(Current().Fields[i].Name, value));
                }
            }

            if (!report || invalid == 0)
            {
                return invalid == 0;
            }

            error = invalid == 1
                ? "Fill the highlighted field before sending."
                : "Fill the " + invalid.ToString(CultureInfo.InvariantCulture) + " highlighted fields before sending.";
            return false;
        }

        CatalogEventDefinition Current()
        {
            var index = eventDropdown.value;
            if (index < 0 || index >= visible.Count)
            {
                return null;
            }

            return visible[index];
        }

        void PaintEnvironment()
        {
            var config = MersoTelemetry.Config;
            MersoTelemetryEnvironment environment;
            if (config == null || !config.TryGetActiveEnvironment(out environment))
            {
                environmentLabel.text = "NO CONFIG";
                warningLabel.gameObject.SetActive(true);
                warningLabel.text = "Missing Resources/MersoTelemetryConfig. Events are not sent.";
                return;
            }

            environmentLabel.text = string.IsNullOrEmpty(environment.name)
                ? "ENV"
                : environment.name.ToUpperInvariant();
            var hasKey = !string.IsNullOrWhiteSpace(environment.apiKey);
            warningLabel.gameObject.SetActive(!hasKey);
            if (!hasKey)
            {
                warningLabel.text = "No API key in " + environment.name + ". The event will not reach Accepted.";
            }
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
