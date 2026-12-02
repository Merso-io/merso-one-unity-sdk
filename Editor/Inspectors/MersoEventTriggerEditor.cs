using UnityEditor;
using UnityEngine;
#if MERSO_UGUI
using UnityEngine.EventSystems;
using UnityEngine.UI;
#endif

namespace Merso.One.Editor
{
    /// <summary>
    /// Inspector for MersoEventTrigger. Warns when the emitter, a collider, or the EventSystem is missing.
    /// Multi-object editing is blocked, same as the emitter inspector.
    /// </summary>
    [CustomEditor(typeof(MersoEventTrigger))]
    sealed class MersoEventTriggerEditor : UnityEditor.Editor
    {
        SerializedProperty emitter;
        SerializedProperty triggers;
        SerializedProperty requiredTag;
        SerializedProperty cooldownSec;
        SerializedProperty sendOnce;

        void OnEnable()
        {
            emitter = serializedObject.FindProperty("emitter");
            triggers = serializedObject.FindProperty("triggers");
            requiredTag = serializedObject.FindProperty("requiredTag");
            cooldownSec = serializedObject.FindProperty("cooldownSec");
            sendOnce = serializedObject.FindProperty("sendOnce");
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

            EditorGUILayout.PropertyField(emitter);
            EditorGUILayout.PropertyField(triggers);
            EditorGUILayout.PropertyField(requiredTag);
            EditorGUILayout.PropertyField(cooldownSec);
            EditorGUILayout.PropertyField(sendOnce);

            if (emitter.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox("Assign a Merso Event Emitter, or put one on this GameObject.", MessageType.Warning);
            }

            DrawWarnings((MersoEventTrigger)target, (MersoTrigger)triggers.intValue);

            serializedObject.ApplyModifiedProperties();
        }

        static void DrawWarnings(MersoEventTrigger component, MersoTrigger mask)
        {
            if (component == null)
            {
                return;
            }

#if MERSO_PHYSICS
            WarnCollider(component, mask, MersoTrigger.TriggerEnter, true, "Trigger Enter needs a Collider with Is Trigger enabled.");
            WarnCollider(component, mask, MersoTrigger.CollisionEnter, false, "Collision Enter needs a Collider with Is Trigger disabled.");
#endif
#if MERSO_PHYSICS2D
            WarnCollider2D(component, mask, MersoTrigger.TriggerEnter2D, true, "Trigger Enter 2D needs a Collider 2D with Is Trigger enabled.");
            WarnCollider2D(component, mask, MersoTrigger.CollisionEnter2D, false, "Collision Enter 2D needs a Collider 2D with Is Trigger disabled.");
#endif
#if MERSO_UGUI
            if ((mask & MersoTrigger.PointerClick) != 0 && IsInLoadedScene(component))
            {
                if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
                {
                    EditorGUILayout.HelpBox("Pointer Click needs an EventSystem in the scene.", MessageType.Warning);
                }

                var graphic = component.GetComponentInParent<GraphicRaycaster>(true);
                var physicsRay = false;
#if MERSO_PHYSICS
                physicsRay = UnityEngine.Object.FindObjectOfType<PhysicsRaycaster>() != null;
#endif
                if (graphic == null && !physicsRay)
                {
                    EditorGUILayout.HelpBox(
                        "Pointer Click needs a GraphicRaycaster on a parent Canvas, or a PhysicsRaycaster on a camera.",
                        MessageType.Warning);
                }
            }
#endif
        }

#if MERSO_PHYSICS
        static void WarnCollider(MersoEventTrigger component, MersoTrigger mask, MersoTrigger flag, bool wantsTrigger, string message)
        {
            if ((mask & flag) == 0)
            {
                return;
            }

            var colliders = component.GetComponents<Collider>();
            var found = false;
            for (var i = 0; i < colliders.Length; i++)
            {
                if (colliders[i].isTrigger == wantsTrigger)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                EditorGUILayout.HelpBox(message, MessageType.Warning);
            }
        }
#endif

#if MERSO_PHYSICS2D
        static void WarnCollider2D(MersoEventTrigger component, MersoTrigger mask, MersoTrigger flag, bool wantsTrigger, string message)
        {
            if ((mask & flag) == 0)
            {
                return;
            }

            var colliders = component.GetComponents<Collider2D>();
            var found = false;
            for (var i = 0; i < colliders.Length; i++)
            {
                if (colliders[i].isTrigger == wantsTrigger)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                EditorGUILayout.HelpBox(message, MessageType.Warning);
            }
        }
#endif

#if MERSO_UGUI
        static bool IsInLoadedScene(Component component)
        {
            var scene = component.gameObject.scene;
            return scene.IsValid() && scene.isLoaded;
        }
#endif
    }
}
