using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Merso.One.Editor
{
    /// <summary>
    /// Typed inspector for MersoEventEmitter. Multi-object editing is blocked: fields only line up
    /// when every selected emitter has the same event.
    /// </summary>
    [CustomEditor(typeof(MersoEventEmitter))]
    sealed class MersoEventEmitterEditor : UnityEditor.Editor
    {
        static readonly string[] CurrencyLabels = { "(select)", "USD", "EUR", "GBP", "JPY", "BRL", "Other..." };
        static readonly Color MissingColor = new Color(1f, 0.45f, 0.45f);

        SerializedProperty eventId;
        SerializedProperty customEventName;
        SerializedProperty customType;
        SerializedProperty fields;
        SerializedProperty onAccepted;
        SerializedProperty onFailed;
        SerializedProperty onResult;

        string sendNowMessage;
        bool sendNowOk;

        void OnEnable()
        {
            eventId = serializedObject.FindProperty("eventId");
            customEventName = serializedObject.FindProperty("customEventName");
            customType = serializedObject.FindProperty("customType");
            fields = serializedObject.FindProperty("fields");
            onAccepted = serializedObject.FindProperty("onAccepted");
            onFailed = serializedObject.FindProperty("onFailed");
            onResult = serializedObject.FindProperty("onResult");
        }

        public override void OnInspectorGUI()
        {
            if (targets.Length > 1)
            {
                EditorGUILayout.HelpBox("Multi-object editing is not supported.", MessageType.Info);
                return;
            }

            serializedObject.Update();

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
            }

            DrawEventPicker();

            var id = (CatalogEventId)eventId.intValue;
            if (id == CatalogEventId.Custom)
            {
                EditorGUILayout.PropertyField(customEventName);
                EditorGUILayout.PropertyField(customType);
                EditorGUILayout.PropertyField(fields, new GUIContent("Fields"), true);
            }
            else
            {
                DrawCatalog(Catalog.Find(id));
            }

            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(onAccepted);
            EditorGUILayout.PropertyField(onFailed);
            EditorGUILayout.PropertyField(onResult);
            DrawSendNow();

            serializedObject.ApplyModifiedProperties();
        }

        void DrawEventPicker()
        {
            var id = (CatalogEventId)eventId.intValue;
            var index = EmitterInspectorModel.IndexOf(id);
            var options = EmitterInspectorModel.Choices;
            var label = index >= 0 ? options[index].Label : id.ToString();

            var rect = EditorGUILayout.GetControlRect();
            var buttonRect = EditorGUI.PrefixLabel(rect, new GUIContent("Event", "Catalog event to send. Custom sends a free event name."));
            if (!EditorGUI.DropdownButton(buttonRect, new GUIContent(label), FocusType.Keyboard))
            {
                return;
            }

            var menu = new GenericMenu();
            for (var i = 0; i < options.Count; i++)
            {
                var choice = options[i];
                menu.AddItem(new GUIContent(choice.Label), choice.Id == id, PickEvent, choice.Id);
            }

            menu.DropDown(buttonRect);
        }

        void PickEvent(object data)
        {
            EmitterInspectorModel.ChangeEvent(serializedObject, (CatalogEventId)data);
            Repaint();
        }

        void DrawCatalog(CatalogEventDefinition definition)
        {
            if (definition == null)
            {
                EditorGUILayout.HelpBox("This event is not in the catalog.", MessageType.Warning);
                return;
            }

            EnsureFields(definition);
            EditorGUILayout.HelpBox(definition.Code, MessageType.Info);

            var missing = new List<string>();
            for (var i = 0; i < fields.arraySize; i++)
            {
                DrawField(fields.GetArrayElementAtIndex(i), definition, i, missing);
            }

            if (missing.Count > 0)
            {
                EditorGUILayout.HelpBox("Missing required field: " + string.Join(", ", missing.ToArray()), MessageType.Error);
            }
        }

        void EnsureFields(CatalogEventDefinition definition)
        {
            if (fields.arraySize != definition.Fields.Count)
            {
                ResyncFields();
                return;
            }

            for (var i = 0; i < definition.Fields.Count; i++)
            {
                var name = fields.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue;
                if (name != definition.Fields[i].Name)
                {
                    ResyncFields();
                    return;
                }
            }
        }

        void ResyncFields()
        {
            var emitter = (MersoEventEmitter)target;
            Undo.RecordObject(emitter, "Sync Merso Event Fields");
            emitter.SyncFieldsToCatalog();
            if (PrefabUtility.IsPartOfPrefabInstance(emitter))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(emitter);
            }

            EditorUtility.SetDirty(emitter);
            Undo.FlushUndoRecordObjects();
            serializedObject.Update();
        }

        void DrawField(SerializedProperty element, CatalogEventDefinition definition, int index, List<string> missing)
        {
            var name = element.FindPropertyRelative("name").stringValue;
            var type = (CatalogFieldType)element.FindPropertyRelative("type").intValue;
            var required = element.FindPropertyRelative("required").boolValue;
            var include = element.FindPropertyRelative("include");
            var dynamic = element.FindPropertyRelative("isDynamic");
            var catalogField = FindCatalogField(definition, name);
            if (catalogField != null)
            {
                type = catalogField.Type;
            }

            var stringValue = element.FindPropertyRelative("stringValue");
            var empty = IsEmpty(type, stringValue.stringValue);
            var invalidCurrency = type == CatalogFieldType.Currency
                && !string.IsNullOrWhiteSpace(stringValue.stringValue)
                && !EmitterInspectorModel.IsIsoCurrency(stringValue.stringValue);
            if (required && empty)
            {
                missing.Add(name);
            }

            var previous = GUI.color;
            if ((required && empty) || invalidCurrency)
            {
                GUI.color = MissingColor;
            }

            var row = EditorGUILayout.GetControlRect();
            var cursor = row;
            if (!required)
            {
                var toggle = new Rect(cursor.x, cursor.y, 16f, cursor.height);
                EditorGUI.PropertyField(toggle, include, GUIContent.none);
                cursor.x += 18f;
                cursor.width -= 18f;
            }

            var dynamicRect = new Rect(cursor.xMax - 84f, cursor.y, 84f, cursor.height);
            var valueRect = new Rect(cursor.x, cursor.y, cursor.width - 88f, cursor.height);
            var content = new GUIContent(required ? name + " *" : name);

            using (new EditorGUI.DisabledScope(!required && !include.boolValue))
            {
                DrawValue(valueRect, content, element, type, catalogField);
            }

            EditorGUI.BeginChangeCheck();
            var on = EditorGUI.ToggleLeft(dynamicRect, new GUIContent("Dynamic", "SendEventWithString, SendEventWithInt, SendEventWithFloat and SendEventWithBool write this field."), dynamic.boolValue);
            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
                EmitterInspectorModel.SetDynamicField((MersoEventEmitter)target, index, on);
                serializedObject.Update();
                if (index < fields.arraySize)
                {
                    stringValue = fields.GetArrayElementAtIndex(index).FindPropertyRelative("stringValue");
                }
            }

            GUI.color = previous;

            if (type == CatalogFieldType.Currency)
            {
                DrawCurrencyCode(stringValue);
            }

            if (invalidCurrency)
            {
                EditorGUILayout.HelpBox("Currency must be a 3-letter ISO code (USD, EUR, ...).", MessageType.Error);
            }
        }

        void DrawValue(Rect rect, GUIContent content, SerializedProperty element, CatalogFieldType type, CatalogFieldDefinition catalogField)
        {
            switch (type)
            {
                case CatalogFieldType.Int:
                    EditorGUI.PropertyField(rect, element.FindPropertyRelative("intValue"), content);
                    break;
                case CatalogFieldType.Float:
                    EditorGUI.PropertyField(rect, element.FindPropertyRelative("floatValue"), content);
                    break;
                case CatalogFieldType.Bool:
                    EditorGUI.PropertyField(rect, element.FindPropertyRelative("boolValue"), content);
                    break;
                case CatalogFieldType.Enum:
                    DrawEnum(rect, content, element.FindPropertyRelative("stringValue"), catalogField);
                    break;
                case CatalogFieldType.Currency:
                    DrawCurrencyPopup(rect, content, element.FindPropertyRelative("stringValue"));
                    break;
                default:
                    EditorGUI.PropertyField(rect, element.FindPropertyRelative("stringValue"), content);
                    break;
            }
        }

        static void DrawEnum(Rect rect, GUIContent content, SerializedProperty stringValue, CatalogFieldDefinition catalogField)
        {
            var values = catalogField != null ? catalogField.EnumValues : null;
            if (values == null || values.Count == 0)
            {
                EditorGUI.PropertyField(rect, stringValue, content);
                return;
            }

            var labels = new string[values.Count];
            for (var i = 0; i < values.Count; i++)
            {
                labels[i] = values[i];
            }

            var index = Array.IndexOf(labels, stringValue.stringValue);
            EditorGUI.BeginProperty(rect, content, stringValue);
            EditorGUI.BeginChangeCheck();
            var next = EditorGUI.Popup(rect, content.text, Mathf.Max(index, 0), labels);
            var changed = EditorGUI.EndChangeCheck();
            EditorGUI.EndProperty();
            if (changed && next >= 0 && next < labels.Length)
            {
                stringValue.stringValue = labels[next];
            }
        }

        static void DrawCurrencyPopup(Rect rect, GUIContent content, SerializedProperty stringValue)
        {
            var stored = EmitterInspectorModel.CurrencyPopupIndex(stringValue.stringValue);
            var display = stored < 0 ? 0 : stored + 1;
            EditorGUI.BeginProperty(rect, content, stringValue);
            EditorGUI.BeginChangeCheck();
            var next = EditorGUI.Popup(rect, content.text, display, CurrencyLabels);
            var changed = EditorGUI.EndChangeCheck();
            EditorGUI.EndProperty();
            if (!changed)
            {
                return;
            }

            if (next <= 0)
            {
                stringValue.stringValue = string.Empty;
            }
            else if (next == CurrencyLabels.Length - 1)
            {
                if (stored >= 0 && stored < EmitterInspectorModel.OtherCurrencyIndex)
                {
                    stringValue.stringValue = string.Empty;
                }
            }
            else
            {
                stringValue.stringValue = EmitterInspectorModel.CurrencyOptions[next - 1];
            }
        }

        static void DrawCurrencyCode(SerializedProperty stringValue)
        {
            var stored = EmitterInspectorModel.CurrencyPopupIndex(stringValue.stringValue);
            if (stored >= 0 && stored < EmitterInspectorModel.OtherCurrencyIndex)
            {
                return;
            }

            EditorGUILayout.PropertyField(stringValue, new GUIContent("Code"));
        }

        void DrawSendNow()
        {
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            {
                if (GUILayout.Button(new GUIContent("Send now", "Sends the event while the editor is in Play mode.")))
                {
                    var id = ((MersoEventEmitter)target).Send();
                    sendNowOk = id != null;
                    sendNowMessage = sendNowOk
                        ? "Sent event_id " + id
                        : "Nothing was sent. Check the required fields and the Console.";
                }
            }

            if (!string.IsNullOrEmpty(sendNowMessage))
            {
                EditorGUILayout.HelpBox(sendNowMessage, sendNowOk ? MessageType.Info : MessageType.Warning);
            }
        }

        static CatalogFieldDefinition FindCatalogField(CatalogEventDefinition definition, string name)
        {
            if (definition == null)
            {
                return null;
            }

            for (var i = 0; i < definition.Fields.Count; i++)
            {
                if (definition.Fields[i].Name == name)
                {
                    return definition.Fields[i];
                }
            }

            return null;
        }

        static bool IsEmpty(CatalogFieldType type, string value)
        {
            switch (type)
            {
                case CatalogFieldType.String:
                case CatalogFieldType.Enum:
                case CatalogFieldType.Currency:
                    return string.IsNullOrWhiteSpace(value);
                default:
                    return false;
            }
        }
    }
}
