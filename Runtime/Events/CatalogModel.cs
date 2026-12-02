using System.Collections.Generic;

namespace Merso.One
{
    /// <summary>Field value type in the catalog. Used by the generated metadata.</summary>
    public enum CatalogFieldType
    {
        String,
        Int,
        Float,
        Bool,
        Currency,
        Enum,
    }

    /// <summary>One field of a catalog event. The emitter and the inspector read this metadata.</summary>
    public sealed class CatalogFieldDefinition
    {
        public CatalogFieldDefinition(string name, CatalogFieldType type, bool required, IReadOnlyList<string> enumValues)
        {
            Name = name;
            Type = type;
            Required = required;
            EnumValues = enumValues;
        }

        public string Name { get; }
        public CatalogFieldType Type { get; }
        public bool Required { get; }

        /// <summary>Wire values when Type is Enum; null otherwise.</summary>
        public IReadOnlyList<string> EnumValues { get; }
    }

    /// <summary>One event from the catalog.</summary>
    public sealed class CatalogEventDefinition
    {
        public CatalogEventDefinition(string code, string eventName, TelemetryEventType eventType, IReadOnlyList<CatalogFieldDefinition> fields)
        {
            Code = code;
            EventName = eventName;
            EventType = eventType;
            Fields = fields;
        }

        public string Code { get; }
        public string EventName { get; }
        public TelemetryEventType EventType { get; }
        public IReadOnlyList<CatalogFieldDefinition> Fields { get; }
    }
}
