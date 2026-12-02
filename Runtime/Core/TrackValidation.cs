using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Merso.One
{
    /// <summary>
    /// Local checks for Track. They only warn: the server flags the event with the same flags.
    /// The regexes are the ones in the engine's src/validator/conventions.ts.
    /// </summary>
    public static class TrackValidation
    {
        public const string NonPascalEventName = "non_pascal_event_name";
        public const string NestedPayload = "nested_payload";
        public const string NonSnakeCaseKeys = "non_snake_case_keys";

        static readonly Regex PascalCaseName = new Regex("^[A-Z][a-zA-Z0-9]*$", RegexOptions.CultureInvariant);
        static readonly Regex SnakeCaseKey = new Regex("^[a-z][a-z0-9]*(_[a-z0-9]+)*$", RegexOptions.CultureInvariant);

        /// <summary>Returns the flags the server would set on this event, in a fixed order and without repeats.</summary>
        public static IReadOnlyList<string> Check(string eventName, IEnumerable<KeyValuePair<string, object>> payload)
        {
            var flags = new List<string>(3);
            if (eventName == null || !PascalCaseName.IsMatch(eventName))
            {
                flags.Add(NonPascalEventName);
            }

            if (payload == null)
            {
                return flags;
            }

            var nested = false;
            var nonSnake = false;
            foreach (var entry in payload)
            {
                nonSnake |= entry.Key == null || !SnakeCaseKey.IsMatch(entry.Key);
                nested |= !IsFlatValue(entry.Value);
            }

            if (nested)
            {
                flags.Add(NestedPayload);
            }

            if (nonSnake)
            {
                flags.Add(NonSnakeCaseKeys);
            }

            return flags;
        }

        /// <summary>Values that JSON writes as null, string, number or boolean.</summary>
        static bool IsFlatValue(object value)
        {
            if (value == null || value is string || value is bool || value is char || value is Enum)
            {
                return true;
            }

            if (value is DateTime || value is DateTimeOffset || value is Guid)
            {
                return true;
            }

            switch (Type.GetTypeCode(value.GetType()))
            {
                case TypeCode.SByte:
                case TypeCode.Byte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.UInt64:
                case TypeCode.Single:
                case TypeCode.Double:
                case TypeCode.Decimal:
                    return true;
            }

            // Dictionaries, lists, arrays and objects end up as an object or array in the JSON.
            return false;
        }
    }
}
