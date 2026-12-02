using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Merso.One.Editor
{
    internal readonly struct EventChoice
    {
        public readonly CatalogEventId Id;
        public readonly string Label;

        public EventChoice(CatalogEventId id, string label)
        {
            Id = id;
            Label = label;
        }
    }

    /// <summary>
    /// Inspector decisions that do not draw: grouped event labels, one dynamic field,
    /// missing required fields, and the undo step that changes the event.
    /// </summary>
    internal static class EmitterInspectorModel
    {
        public static readonly string[] CurrencyOptions = { "USD", "EUR", "GBP", "JPY", "BRL", "Other..." };

        public const int OtherCurrencyIndex = 5;

        static EventChoice[] choices;

        public static IReadOnlyList<EventChoice> Choices
        {
            get
            {
                if (choices == null)
                {
                    var built = new EventChoice[CatalogDefinitions.Events.Count + 1];
                    built[0] = new EventChoice(CatalogEventId.Custom, "Custom");
                    for (var i = 0; i < CatalogDefinitions.Events.Count; i++)
                    {
                        var definition = CatalogDefinitions.Events[i];
                        var id = (CatalogEventId)Enum.Parse(typeof(CatalogEventId), definition.EventName);
                        built[i + 1] = new EventChoice(id, definition.EventType + "/" + definition.EventName);
                    }

                    choices = built;
                }

                return choices;
            }
        }

        public static int IndexOf(CatalogEventId id)
        {
            var options = Choices;
            for (var i = 0; i < options.Count; i++)
            {
                if (options[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        public static CatalogEventId IdAt(int index)
        {
            return Choices[index].Id;
        }

        /// <summary>Index written to SerializedProperty.enumValueIndex for this catalog id.</summary>
        public static int EnumValueIndex(CatalogEventId id)
        {
            var values = (CatalogEventId[])Enum.GetValues(typeof(CatalogEventId));
            return Array.IndexOf(values, id);
        }

        /// <summary>Marks one field dynamic and clears the flag on the others.</summary>
        public static void SetSingleDynamic(IReadOnlyList<FieldValue> fields, int index)
        {
            for (var i = 0; i < fields.Count; i++)
            {
                fields[i].isDynamic = i == index;
            }
        }

        public static List<string> MissingRequired(IReadOnlyList<FieldValue> fields)
        {
            var missing = new List<string>();
            if (fields == null)
            {
                return missing;
            }

            for (var i = 0; i < fields.Count; i++)
            {
                var field = fields[i];
                if (field.required && field.IsMissing())
                {
                    missing.Add(field.name);
                }
            }

            return missing;
        }

        /// <summary>Popup index for a stored currency code. -1 when empty, OtherCurrencyIndex for a free code.</summary>
        public static int CurrencyPopupIndex(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return -1;
            }

            var normalized = code.Trim().ToUpperInvariant();
            for (var i = 0; i < OtherCurrencyIndex; i++)
            {
                if (CurrencyOptions[i] == normalized)
                {
                    return i;
                }
            }

            return OtherCurrencyIndex;
        }

        public static bool IsIsoCurrency(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return false;
            }

            try
            {
                Currency.FromCode(code);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        /// <summary>
        /// Writes the event id and rebuilds fields as one undo step. Prefab instances keep the result as overrides.
        /// </summary>
        public static void ChangeEvent(SerializedObject serializedObject, CatalogEventId id)
        {
            serializedObject.Update();
            var eventId = serializedObject.FindProperty("eventId");
            if ((CatalogEventId)eventId.intValue == id)
            {
                return;
            }

            var emitter = (MersoEventEmitter)serializedObject.targetObject;
            Undo.RecordObject(emitter, "Change Merso Event");
            eventId.enumValueIndex = EnumValueIndex(id);
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            emitter.SyncFieldsToCatalog();
            if (PrefabUtility.IsPartOfPrefabInstance(emitter))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(emitter);
            }

            EditorUtility.SetDirty(emitter);
            Undo.FlushUndoRecordObjects();
            serializedObject.Update();
        }

        /// <summary>Sets or clears the dynamic flag as one undo step. Enabling a field clears the others.</summary>
        public static void SetDynamicField(MersoEventEmitter emitter, int index, bool enabled)
        {
            Undo.RecordObject(emitter, "Set Dynamic Field");
            if (enabled)
            {
                SetSingleDynamic(emitter.Fields, index);
            }
            else if (index >= 0 && index < emitter.Fields.Count)
            {
                emitter.Fields[index].isDynamic = false;
            }

            if (PrefabUtility.IsPartOfPrefabInstance(emitter))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(emitter);
            }

            EditorUtility.SetDirty(emitter);
            Undo.FlushUndoRecordObjects();
        }
    }
}
