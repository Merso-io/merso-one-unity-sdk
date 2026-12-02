using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Merso.One.Samples
{
    /// <summary>
    /// Colors and formatting shared by the two Event Playground scenes
    /// (<see cref="EventPlayground"/> and <see cref="CustomEventPlayground"/>).
    /// </summary>
    internal static class PlaygroundUi
    {
        public static readonly Color Success = new Color(0f, 0.831f, 0.510f, 1f);
        public static readonly Color Warning = new Color(0.961f, 0.620f, 0.043f, 1f);
        public static readonly Color Danger = new Color(0.937f, 0.267f, 0.267f, 1f);
        public static readonly Color Info = new Color(0.220f, 0.741f, 0.973f, 1f);
        public static readonly Color Dim = new Color(0.612f, 0.639f, 0.686f, 1f);
        public static readonly Color Body = new Color(0.941f, 0.957f, 0.973f, 1f);

        public static void Paint(Image chip, TMP_Text label, Color tone, string text)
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

        public static Color DeliveryColor(DeliveryStatus delivery)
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

        public static Color MappingColor(MappingStatus mapping)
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

        public static string ResultText(EventResult result)
        {
            var builder = new StringBuilder();
            builder.Append(result.EventName);
            builder.Append("\n");
            builder.Append(string.IsNullOrEmpty(result.EventId) ? "—" : result.EventId);
            builder.Append("\n\nFlags\n");
            if (result.Flags == null || result.Flags.Count == 0)
            {
                builder.Append("—");
            }
            else
            {
                for (var i = 0; i < result.Flags.Count; i++)
                {
                    if (i > 0)
                    {
                        builder.Append(", ");
                    }

                    builder.Append(result.Flags[i]);
                }
            }

            builder.Append("\n\nValidation\n");
            if (result.ValidationErrors == null || result.ValidationErrors.Count == 0)
            {
                builder.Append("—");
            }
            else
            {
                for (var i = 0; i < result.ValidationErrors.Count; i++)
                {
                    if (i > 0)
                    {
                        builder.Append("\n");
                    }

                    var entry = result.ValidationErrors[i];
                    builder.Append(string.IsNullOrEmpty(entry.Field) ? "event" : entry.Field);
                    builder.Append(": ");
                    builder.Append(entry.Message);
                }
            }

            if (!string.IsNullOrEmpty(result.ErrorCode))
            {
                builder.Append("\n\n");
                builder.Append(result.ErrorCode);
                if (result.HttpStatus > 0)
                {
                    builder.Append(" (");
                    builder.Append(result.HttpStatus.ToString(CultureInfo.InvariantCulture));
                    builder.Append(")");
                }
            }

            return builder.ToString();
        }

        /// <summary>Pretty JSON for the payload preview. Numbers use the invariant culture.</summary>
        public static string Format(List<KeyValuePair<string, object>> pairs)
        {
            if (pairs.Count == 0)
            {
                return "{\n}";
            }

            var builder = new StringBuilder();
            builder.Append("{\n");
            for (var i = 0; i < pairs.Count; i++)
            {
                builder.Append("  \"");
                builder.Append(Escape(pairs[i].Key));
                builder.Append("\": ");
                builder.Append(FormatValue(pairs[i].Value));
                if (i < pairs.Count - 1)
                {
                    builder.Append(',');
                }

                builder.Append('\n');
            }

            builder.Append('}');
            return builder.ToString();
        }

        static string FormatValue(object value)
        {
            if (value is bool flag)
            {
                return flag ? "true" : "false";
            }

            if (value is int || value is long || value is float || value is double)
            {
                return System.Convert.ToString(value, CultureInfo.InvariantCulture);
            }

            return "\"" + Escape(value == null ? string.Empty : value.ToString()) + "\"";
        }

        static string Escape(string value)
        {
            return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
