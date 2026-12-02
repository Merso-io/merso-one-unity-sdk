using UnityEditor;
using UnityEngine;

namespace Merso.One.Editor
{
    /// <summary>
    /// Hierarchy shortcuts for the runtime components. Assets &gt; Create &gt; Merso &gt; Telemetry Config
    /// already comes from <see cref="MersoTelemetryConfig"/>'s CreateAssetMenu.
    /// </summary>
    static class MersoMenus
    {
        const int Priority = 10;

        [MenuItem("GameObject/Merso/Session Tracker", false, Priority)]
        static void CreateSessionTracker(MenuCommand command)
        {
            Create(command, "Merso Session Tracker", typeof(MersoSessionTracker));
        }

        [MenuItem("GameObject/Merso/Session Tracker", true)]
        static bool ValidateSessionTracker()
        {
            return true;
        }

        [MenuItem("GameObject/Merso/Event Emitter", false, Priority + 1)]
        static void CreateEventEmitter(MenuCommand command)
        {
            Create(command, "Merso Event Emitter", typeof(MersoEventEmitter));
        }

        [MenuItem("GameObject/Merso/Event Emitter", true)]
        static bool ValidateEventEmitter()
        {
            return true;
        }

        [MenuItem("GameObject/Merso/Event Trigger", false, Priority + 2)]
        static void CreateEventTrigger(MenuCommand command)
        {
            // The trigger's Reset looks for an emitter on the same object, so the emitter goes first.
            var go = Create(command, "Merso Event Trigger", typeof(MersoEventEmitter));
            Undo.AddComponent<MersoEventTrigger>(go);
        }

        [MenuItem("GameObject/Merso/Event Trigger", true)]
        static bool ValidateEventTrigger()
        {
            return true;
        }

        static GameObject Create(MenuCommand command, string objectName, System.Type component)
        {
            var go = new GameObject(objectName);
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create " + objectName);
            Undo.AddComponent(go, component);
            Selection.activeGameObject = go;
            return go;
        }
    }
}
