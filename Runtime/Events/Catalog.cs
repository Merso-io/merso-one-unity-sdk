using System.Collections.Generic;

namespace Merso.One
{
    /// <summary>
    /// Looks up a catalog event definition by name or by the generated CatalogEventId.
    /// The emitter and the custom inspector use it to read an event's fields.
    /// </summary>
    public static class Catalog
    {
        static Dictionary<string, CatalogEventDefinition> byName;

        /// <summary>The definition with that canonical event name, or null if it is not in the catalog.</summary>
        public static CatalogEventDefinition Find(string eventName)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                return null;
            }

            if (byName == null)
            {
                byName = new Dictionary<string, CatalogEventDefinition>(CatalogDefinitions.Events.Count);
                foreach (var definition in CatalogDefinitions.Events)
                {
                    byName[definition.EventName] = definition;
                }
            }

            return byName.TryGetValue(eventName, out var found) ? found : null;
        }

        /// <summary>
        /// The definition for a CatalogEventId, or null for Custom (a free event name).
        /// Each enum member name is the canonical event name, so the lookup is by name.
        /// </summary>
        public static CatalogEventDefinition Find(CatalogEventId id)
        {
            return id == CatalogEventId.Custom ? null : Find(id.ToString());
        }
    }
}
