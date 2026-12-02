using System;
using UnityEditor;
using UnityEngine;

namespace Merso.One.Editor
{
    /// <summary>
    /// Inspector for MersoTelemetryConfig. Environment names and the active environment are
    /// dropdowns (Dev, Prod) instead of free text, so a typo cannot leave the SDK without a URL or key.
    /// </summary>
    [CustomEditor(typeof(MersoTelemetryConfig))]
    sealed class MersoTelemetryConfigEditor : UnityEditor.Editor
    {
        static readonly string[] KnownEnvironments = { "Dev", "Prod" };

        SerializedProperty environments;
        SerializedProperty activeEnvironment;

        void OnEnable()
        {
            environments = serializedObject.FindProperty("environments");
            activeEnvironment = serializedObject.FindProperty("activeEnvironment");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
            }

            EditorGUILayout.PropertyField(serializedObject.FindProperty("enabled"));
            EditorGUILayout.Space();

            DrawEnvironments();
            DrawActiveEnvironment();
            EditorGUILayout.Space();

            EditorGUILayout.PropertyField(serializedObject.FindProperty("batchSize"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("flushIntervalSec"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("maxQueueSize"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("requestTimeoutSec"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("strictValidation"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("logLevel"));

            serializedObject.ApplyModifiedProperties();
        }

        void DrawEnvironments()
        {
            EditorGUILayout.LabelField("Environments", EditorStyles.boldLabel);

            for (var i = 0; i < environments.arraySize; i++)
            {
                var element = environments.GetArrayElementAtIndex(i);
                var name = element.FindPropertyRelative("name");

                var index = Array.IndexOf(KnownEnvironments, name.stringValue);
                index = EditorGUILayout.Popup("Environment", index < 0 ? 0 : index, KnownEnvironments);
                name.stringValue = KnownEnvironments[index];

                EditorGUILayout.PropertyField(element.FindPropertyRelative("baseUrlOverride"));
                EditorGUILayout.PropertyField(element.FindPropertyRelative("apiKey"));
                EditorGUILayout.Space();
            }
        }

        void DrawActiveEnvironment()
        {
            var names = new string[environments.arraySize];
            for (var i = 0; i < names.Length; i++)
            {
                names[i] = environments.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue;
            }

            if (names.Length == 0)
            {
                EditorGUILayout.HelpBox("There are no environments.", MessageType.Warning);
                return;
            }

            var index = Array.IndexOf(names, activeEnvironment.stringValue);
            index = EditorGUILayout.Popup("Active environment", index < 0 ? 0 : index, names);
            activeEnvironment.stringValue = names[index];
        }
    }
}
