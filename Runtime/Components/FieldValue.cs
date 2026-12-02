using System;

namespace Merso.One
{
    /// <summary>
    /// One field of a MersoEventEmitter, edited from the inspector. It keeps a typed value per
    /// catalog field type; the default inspector shows them all, the custom inspector hides the
    /// ones that do not apply. A field marked dynamic is the one SendWithString/Int/Float/Bool fills.
    /// </summary>
    [Serializable]
    public sealed class FieldValue
    {
        public string name;
        public CatalogFieldType type;
        public bool required;

        /// <summary>
        /// Optional fields are only sent when this is checked; a required field is always sent.
        /// Set(name, value) and the SendWithX methods turn it on, so a value given in code is included.
        /// </summary>
        public bool include;

        /// <summary>When true, the SendWithX(value) methods write into this field before sending.</summary>
        public bool isDynamic;

        public string stringValue;
        public int intValue;
        public float floatValue;
        public bool boolValue;

        /// <summary>A required text/enum/currency field with no value is missing; numbers and bools always have one.</summary>
        public bool IsMissing()
        {
            switch (type)
            {
                case CatalogFieldType.String:
                case CatalogFieldType.Enum:
                case CatalogFieldType.Currency:
                    return string.IsNullOrWhiteSpace(stringValue);
                default:
                    return false;
            }
        }

        /// <summary>Value written to the payload. Throws for a currency code that is not 3 letters.</summary>
        public object ToPayloadValue()
        {
            switch (type)
            {
                case CatalogFieldType.Int:
                    return intValue;
                case CatalogFieldType.Float:
                    return floatValue;
                case CatalogFieldType.Bool:
                    return boolValue;
                case CatalogFieldType.Currency:
                    return Currency.FromCode(stringValue).ToWireValue();
                default:
                    return stringValue;
            }
        }

        /// <summary>Sets the typed value from a boxed object, used by the code API emitter.Set(name, value).</summary>
        public void Assign(object value)
        {
            switch (type)
            {
                case CatalogFieldType.Int:
                    intValue = Convert.ToInt32(value);
                    break;
                case CatalogFieldType.Float:
                    floatValue = Convert.ToSingle(value);
                    break;
                case CatalogFieldType.Bool:
                    boolValue = Convert.ToBoolean(value);
                    break;
                case CatalogFieldType.Currency:
                    stringValue = value is Currency currency ? currency.ToWireValue() : Convert.ToString(value);
                    break;
                default:
                    stringValue = value as string ?? Convert.ToString(value);
                    break;
            }
        }
    }
}
