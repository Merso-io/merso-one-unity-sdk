using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Merso.One.Samples
{
    /// <summary>
    /// One catalog field in the Event Playground. Shows the control that matches the field type
    /// and reads the value back with invariant-culture numbers.
    /// </summary>
    public sealed class PlaygroundFieldRow : MonoBehaviour
    {
        static readonly string[] Currencies = { "USD", "EUR", "GBP", "JPY", "BRL" };

        static readonly Color Danger = new Color(0.937f, 0.267f, 0.267f, 1f);
        static readonly Color Dim = new Color(0.612f, 0.639f, 0.686f, 1f);

        [SerializeField] TMP_Text nameLabel;
        [SerializeField] TMP_InputField textInput;
        [SerializeField] TMP_Dropdown choice;
        [SerializeField] Toggle boolToggle;
        [SerializeField] Toggle includeToggle;
        [SerializeField] GameObject includeGroup;
        [SerializeField] TMP_Text errorLabel;

        CatalogFieldDefinition field;
        Action onChanged;

        public enum ReadResult
        {
            Skip,
            Ok,
            Invalid,
        }

        public void Bind(CatalogFieldDefinition definition, Action changed)
        {
            field = definition;
            onChanged = changed;

            nameLabel.text = definition.Required ? definition.Name + " *" : definition.Name;
            errorLabel.text = string.Empty;
            errorLabel.color = Danger;

            var kind = KindOf(definition);
            textInput.gameObject.SetActive(kind == Kind.Text);
            choice.gameObject.SetActive(kind == Kind.Choice);
            boolToggle.gameObject.SetActive(kind == Kind.Bool);
            includeGroup.SetActive(!definition.Required);
            includeToggle.SetIsOnWithoutNotify(false);

            if (kind == Kind.Text)
            {
                textInput.SetTextWithoutNotify(string.Empty);
                textInput.contentType = TMP_InputField.ContentType.Standard;
                var placeholder = textInput.placeholder as TMP_Text;
                if (placeholder != null)
                {
                    placeholder.text = definition.Type == CatalogFieldType.Float
                        ? "0.0"
                        : definition.Type == CatalogFieldType.Int ? "0" : "text";
                    placeholder.color = Dim;
                }

                textInput.onValueChanged.AddListener(delegate { Notify(); });
            }
            else if (kind == Kind.Choice)
            {
                choice.ClearOptions();
                var options = new List<string>();
                if (definition.Type == CatalogFieldType.Currency)
                {
                    options.AddRange(Currencies);
                }
                else if (definition.EnumValues != null)
                {
                    for (var i = 0; i < definition.EnumValues.Count; i++)
                    {
                        options.Add(definition.EnumValues[i]);
                    }
                }

                choice.AddOptions(options);
                choice.SetValueWithoutNotify(0);
                choice.RefreshShownValue();
                choice.onValueChanged.AddListener(delegate { Notify(); });
            }
            else
            {
                boolToggle.SetIsOnWithoutNotify(false);
                boolToggle.onValueChanged.AddListener(delegate { Notify(); });
            }

            includeToggle.onValueChanged.AddListener(delegate { Notify(); });
        }

        /// <summary>
        /// Reads the current control. Optional fields with Include off return <see cref="ReadResult.Skip"/>.
        /// Empty required fields stay unmarked until <paramref name="forceErrors"/> is set, so the form
        /// does not open covered in errors.
        /// </summary>
        public ReadResult Read(bool forceErrors, out object value, out string error)
        {
            value = null;
            error = null;

            if (field == null)
            {
                error = "Missing field";
                Paint(error);
                return ReadResult.Invalid;
            }

            if (!field.Required && !includeToggle.isOn)
            {
                Paint(null);
                return ReadResult.Skip;
            }

            switch (field.Type)
            {
                case CatalogFieldType.Int:
                    if (!int.TryParse(textInput.text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var whole))
                    {
                        error = "Use a whole number, for example 1";
                        Paint(forceErrors || HasUserInput() ? error : null);
                        return ReadResult.Invalid;
                    }

                    value = whole;
                    break;
                case CatalogFieldType.Float:
                    if (!float.TryParse(
                        textInput.text,
                        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
                        CultureInfo.InvariantCulture,
                        out var fraction))
                    {
                        error = "Use a dot, for example 1.5";
                        Paint(forceErrors || HasUserInput() ? error : null);
                        return ReadResult.Invalid;
                    }

                    value = fraction;
                    break;
                case CatalogFieldType.Bool:
                    value = boolToggle.isOn;
                    break;
                case CatalogFieldType.Enum:
                case CatalogFieldType.Currency:
                    if (choice.options.Count == 0)
                    {
                        error = "No options";
                        Paint(error);
                        return ReadResult.Invalid;
                    }

                    value = choice.options[choice.value].text;
                    break;
                default:
                    if (string.IsNullOrWhiteSpace(textInput.text))
                    {
                        error = "Enter a value";
                        Paint(forceErrors || HasUserInput() ? error : null);
                        return ReadResult.Invalid;
                    }

                    value = textInput.text.Trim();
                    break;
            }

            Paint(null);
            return ReadResult.Ok;
        }

        bool HasUserInput()
        {
            if (!field.Required && includeToggle.isOn)
            {
                return true;
            }

            return field.Type != CatalogFieldType.Bool
                && field.Type != CatalogFieldType.Enum
                && field.Type != CatalogFieldType.Currency
                && !string.IsNullOrWhiteSpace(textInput.text);
        }

        void Notify()
        {
            if (onChanged != null)
            {
                onChanged();
            }
        }

        void Paint(string error)
        {
            errorLabel.text = string.IsNullOrEmpty(error) ? string.Empty : error;
            errorLabel.color = Danger;
        }

        enum Kind
        {
            Text,
            Choice,
            Bool,
        }

        static Kind KindOf(CatalogFieldDefinition definition)
        {
            if (definition.Type == CatalogFieldType.Bool)
            {
                return Kind.Bool;
            }

            if (definition.Type == CatalogFieldType.Enum || definition.Type == CatalogFieldType.Currency)
            {
                return Kind.Choice;
            }

            return Kind.Text;
        }
    }
}
