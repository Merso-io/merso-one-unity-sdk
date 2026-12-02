using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Merso.One.Editor
{
    /// <summary>
    /// Window that shows, in real time, what the SDK sends and what the server answers. It reads
    /// DiagnosticsBuffer (Runtime) and repaints when it changes. The buffer only records in the Editor
    /// and in development builds.
    /// </summary>
    public sealed class MersoEventDebugger : EditorWindow
    {
        enum StatusFilter
        {
            All,
            Mapped,
            UnmappedOrFlagged,
            InvalidOrFailed,
        }

        static readonly Color Green = new Color(0.56f, 0.86f, 0.56f);
        static readonly Color Yellow = new Color(0.95f, 0.86f, 0.49f);
        static readonly Color Red = new Color(0.94f, 0.55f, 0.52f);

        [SerializeField] string search = string.Empty;
        [SerializeField] StatusFilter statusFilter = StatusFilter.All;
        [SerializeField] string selectedId;

        Vector2 tableScroll;
        Vector2 detailScroll;
        bool repaintQueued;

        [MenuItem("Window/Merso/Event Debugger")]
        public static void Open()
        {
            var window = GetWindow<MersoEventDebugger>();
            window.titleContent = new GUIContent("Merso Events");
            window.minSize = new Vector2(560f, 320f);
            window.Show();
        }

        void OnEnable()
        {
            DiagnosticsBuffer.Changed += OnBufferChanged;
        }

        void OnDisable()
        {
            DiagnosticsBuffer.Changed -= OnBufferChanged;
        }

        void OnBufferChanged()
        {
            // Changed can fire several times per frame; coalesce into one repaint.
            if (repaintQueued)
            {
                return;
            }

            repaintQueued = true;
            EditorApplication.delayCall += () =>
            {
                repaintQueued = false;
                if (this != null)
                {
                    Repaint();
                }
            };
        }

        void OnGUI()
        {
            DrawToolbar();

            if (!DiagnosticsBuffer.Enabled)
            {
                EditorGUILayout.HelpBox(
                    "The diagnostics buffer is off in this build. It only records in the Editor and in development builds.",
                    MessageType.Info);
                return;
            }

            var entries = Filter(DiagnosticsBuffer.Snapshot());
            DrawTable(entries);
            DrawDetail(Selected(entries));
        }

        void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                statusFilter = (StatusFilter)EditorGUILayout.EnumPopup(statusFilter, EditorStyles.toolbarPopup, GUILayout.Width(150f));
                search = GUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.MinWidth(120f));

                GUILayout.FlexibleSpace();

                var offline = GUILayout.Toggle(MersoTelemetry.SimulateOffline, "Simulate offline", EditorStyles.toolbarButton, GUILayout.Width(120f));
                if (offline != MersoTelemetry.SimulateOffline)
                {
                    MersoTelemetry.SimulateOffline = offline;
                }

                using (new EditorGUI.DisabledScope(!Application.isPlaying))
                {
                    if (GUILayout.Button("Flush now", EditorStyles.toolbarButton, GUILayout.Width(80f)))
                    {
                        MersoTelemetry.Flush();
                    }
                }

                if (GUILayout.Button("Clear", EditorStyles.toolbarButton, GUILayout.Width(55f)))
                {
                    DiagnosticsBuffer.Clear();
                    selectedId = null;
                }
            }
        }

        void DrawTable(IReadOnlyList<DiagnosticsEntry> entries)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("Time", EditorStyles.miniBoldLabel, GUILayout.Width(70f));
                GUILayout.Label("Event", EditorStyles.miniBoldLabel, GUILayout.MinWidth(140f));
                GUILayout.Label("Delivery", EditorStyles.miniBoldLabel, GUILayout.Width(80f));
                GUILayout.Label("Mapping", EditorStyles.miniBoldLabel, GUILayout.Width(80f));
                GUILayout.Label("Flags", EditorStyles.miniBoldLabel, GUILayout.MinWidth(80f));
            }

            using (var scope = new EditorGUILayout.ScrollViewScope(tableScroll, GUILayout.ExpandHeight(true)))
            {
                tableScroll = scope.scrollPosition;
                if (entries.Count == 0)
                {
                    EditorGUILayout.LabelField(
                        Application.isPlaying ? "No events yet." : "Enter Play Mode to see events in real time.",
                        EditorStyles.centeredGreyMiniLabel);
                }

                // Newest first.
                for (var i = entries.Count - 1; i >= 0; i--)
                {
                    DrawRow(entries[i]);
                }
            }
        }

        void DrawRow(DiagnosticsEntry entry)
        {
            var selected = entry.EventId == selectedId;
            var previous = GUI.backgroundColor;
            GUI.backgroundColor = ColorFor(entry);

            using (new EditorGUILayout.HorizontalScope(selected ? EditorStyles.selectionRect : EditorStyles.helpBox))
            {
                GUI.backgroundColor = previous;
                if (GUILayout.Button(entry.Time.ToString("HH:mm:ss"), EditorStyles.label, GUILayout.Width(70f)))
                {
                    selectedId = entry.EventId;
                }

                GUILayout.Label(entry.EventName ?? "(unnamed)", GUILayout.MinWidth(140f));
                GUILayout.Label(entry.Delivery.ToString(), GUILayout.Width(80f));
                GUILayout.Label(entry.Mapping.ToString(), GUILayout.Width(80f));
                GUILayout.Label(entry.Flags != null && entry.Flags.Count > 0 ? string.Join(", ", entry.Flags) : "—", GUILayout.MinWidth(80f));
            }

            GUI.backgroundColor = previous;
        }

        void DrawDetail(DiagnosticsEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            using (var scope = new EditorGUILayout.ScrollViewScope(detailScroll, EditorStyles.helpBox, GUILayout.Height(170f)))
            {
                detailScroll = scope.scrollPosition;

                EditorGUILayout.LabelField(entry.EventName + "  ·  " + entry.Delivery + "  ·  " + entry.Mapping
                    + (entry.HttpStatus > 0 ? "  ·  HTTP " + entry.HttpStatus : ""), EditorStyles.boldLabel);
                if (!string.IsNullOrEmpty(entry.ErrorCode))
                {
                    EditorGUILayout.LabelField("error_code", entry.ErrorCode);
                }

                if (entry.ValidationErrors != null && entry.ValidationErrors.Count > 0)
                {
                    EditorGUILayout.LabelField("validation_errors", EditorStyles.miniBoldLabel);
                    foreach (var error in entry.ValidationErrors)
                    {
                        EditorGUILayout.LabelField("• " + error.Field + ": " + error.Message);
                    }
                }

                EditorGUILayout.LabelField("Envelope", EditorStyles.miniBoldLabel);
                EditorGUILayout.SelectableLabel(entry.EnvelopeJson ?? "(not sent yet)",
                    EditorStyles.textArea, GUILayout.Height(entry.EnvelopeJson != null ? 48f : 18f));

                EditorGUILayout.LabelField("Server response", EditorStyles.miniBoldLabel);
                EditorGUILayout.SelectableLabel(string.IsNullOrEmpty(entry.ResponseBody) ? "(no response)" : entry.ResponseBody,
                    EditorStyles.textArea, GUILayout.Height(48f));
            }
        }

        DiagnosticsEntry Selected(IReadOnlyList<DiagnosticsEntry> entries)
        {
            foreach (var entry in entries)
            {
                if (entry.EventId == selectedId)
                {
                    return entry;
                }
            }

            return null;
        }

        List<DiagnosticsEntry> Filter(IReadOnlyList<DiagnosticsEntry> source)
        {
            var result = new List<DiagnosticsEntry>(source.Count);
            foreach (var entry in source)
            {
                if (!string.IsNullOrEmpty(search)
                    && (entry.EventName == null || entry.EventName.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0))
                {
                    continue;
                }

                if (!MatchesStatus(entry))
                {
                    continue;
                }

                result.Add(entry);
            }

            return result;
        }

        bool MatchesStatus(DiagnosticsEntry entry)
        {
            switch (statusFilter)
            {
                case StatusFilter.Mapped:
                    return entry.Mapping == MappingStatus.Mapped;
                case StatusFilter.UnmappedOrFlagged:
                    return entry.Mapping == MappingStatus.Unmapped || (entry.Flags != null && entry.Flags.Count > 0);
                case StatusFilter.InvalidOrFailed:
                    return entry.Mapping == MappingStatus.Invalid || entry.Delivery == DeliveryStatus.Failed;
                default:
                    return true;
            }
        }

        static Color ColorFor(DiagnosticsEntry entry)
        {
            if (entry.Mapping == MappingStatus.Invalid || entry.Delivery == DeliveryStatus.Failed)
            {
                return Red;
            }

            if (entry.Mapping == MappingStatus.Unmapped || (entry.Flags != null && entry.Flags.Count > 0))
            {
                return Yellow;
            }

            if (entry.Mapping == MappingStatus.Mapped)
            {
                return Green;
            }

            return GUI.backgroundColor;
        }
    }
}
