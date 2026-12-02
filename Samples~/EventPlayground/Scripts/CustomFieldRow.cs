using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Merso.One.Samples
{
    /// <summary>
    /// One user-defined key/value pair in the Custom Event scene. The key is free text and the
    /// value is read as Text, Int, Float or Bool. Numbers use the invariant culture.
    /// </summary>
    public sealed class CustomFieldRow : MonoBehaviour
    {
        static readonly string[] KindNames = { "Text", "Int", "Float", "Bool" };

        [SerializeField] TMP_InputField keyInput;
        [SerializeField] TMP_Dropdown typeChoice;
        [SerializeField] TMP_InputField valueInput;
        [SerializeField] Toggle boolToggle;
        [SerializeField] Button removeButton;
        [SerializeField] TMP_Text errorLabel;

        Action changed;
        Action<CustomFieldRow> removed;

        public enum ReadResult
        {
            Skip,
            Ok,
            Invalid,
        }

        enum Kind
        {
            Text,
            Int,
            Float,
            Bool,
        }

        public void Init(Action onChanged, Action<CustomFieldRow> onRemoved)
        {
            changed = onChanged;
            removed = onRemoved;

            typeChoice.ClearOptions();
            typeChoice.AddOptions(new List<string>(KindNames));
            typeChoice.SetValueWithoutNotify(0);
            typeChoice.RefreshShownValue();
            boolToggle.SetIsOnWithoutNotify(false);
            errorLabel.text = string.Empty;
            errorLabel.color = PlaygroundUi.Danger;
            var keyPlaceholder = keyInput.placeholder as TMP_Text;
            if (keyPlaceholder != null)
            {
                keyPlaceholder.text = "field_name";
                keyPlaceholder.color = PlaygroundUi.Dim;
            }

            ApplyKind();

            keyInput.onValueChanged.AddListener(delegate { Notify(); });
            valueInput.onValueChanged.AddListener(delegate { Notify(); });
            boolToggle.onValueChanged.AddListener(delegate { Notify(); });
            typeChoice.onValueChanged.AddListener(delegate
            {
                ApplyKind();
                Notify();
            });
            removeButton.onClick.AddListener(delegate
            {
                if (removed != null)
                {
                    removed(this);
                }
            });
        }

        /// <summary>
        /// Reads the row. A completely empty row is ignored. Missing names and values are only
        /// marked once <paramref name="forceErrors"/> is set, so a new row does not start red;
        /// number parse errors show as soon as something is typed.
        /// </summary>
        public ReadResult TryRead(bool forceErrors, out string key, out object value, out string error)
        {
            key = keyInput.text.Trim();
            value = null;
            error = null;
            var kind = CurrentKind();
            var hasValue = kind == Kind.Bool || !string.IsNullOrWhiteSpace(valueInput.text);

            if (key.Length == 0 && !hasValue)
            {
                SetError(null);
                return ReadResult.Skip;
            }

            if (key.Length == 0)
            {
                error = "Enter a field name";
                SetError(forceErrors ? error : null);
                return ReadResult.Invalid;
            }

            switch (kind)
            {
                case Kind.Int:
                    if (!hasValue)
                    {
                        error = "Enter a whole number, for example 1";
                        SetError(forceErrors ? error : null);
                        return ReadResult.Invalid;
                    }

                    if (!int.TryParse(valueInput.text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var whole))
                    {
                        error = "Use a whole number, for example 1";
                        SetError(error);
                        return ReadResult.Invalid;
                    }

                    value = whole;
                    break;
                case Kind.Float:
                    if (!hasValue)
                    {
                        error = "Enter a number with a dot, for example 1.5";
                        SetError(forceErrors ? error : null);
                        return ReadResult.Invalid;
                    }

                    if (!float.TryParse(
                        valueInput.text,
                        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
                        CultureInfo.InvariantCulture,
                        out var fraction))
                    {
                        error = "Use a dot, for example 1.5";
                        SetError(error);
                        return ReadResult.Invalid;
                    }

                    value = fraction;
                    break;
                case Kind.Bool:
                    value = boolToggle.isOn;
                    break;
                default:
                    if (!hasValue)
                    {
                        error = "Enter a value";
                        SetError(forceErrors ? error : null);
                        return ReadResult.Invalid;
                    }

                    value = valueInput.text.Trim();
                    break;
            }

            SetError(null);
            return ReadResult.Ok;
        }

        public void SetError(string message)
        {
            errorLabel.text = string.IsNullOrEmpty(message) ? string.Empty : message;
            errorLabel.color = PlaygroundUi.Danger;
        }

        Kind CurrentKind()
        {
            return (Kind)Mathf.Clamp(typeChoice.value, 0, KindNames.Length - 1);
        }

        void ApplyKind()
        {
            var kind = CurrentKind();
            valueInput.gameObject.SetActive(kind != Kind.Bool);
            boolToggle.gameObject.SetActive(kind == Kind.Bool);
            var placeholder = valueInput.placeholder as TMP_Text;
            if (placeholder != null)
            {
                placeholder.text = kind == Kind.Int ? "0" : kind == Kind.Float ? "0.0" : "value";
                placeholder.color = PlaygroundUi.Dim;
            }
        }

        void Notify()
        {
            if (changed != null)
            {
                changed();
            }
        }
    }
}
