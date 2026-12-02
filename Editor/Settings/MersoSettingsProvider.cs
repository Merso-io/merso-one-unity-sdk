using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Merso.One.Editor
{
    /// <summary>Project Settings for Merso One: config asset, masked keys, Test connection.</summary>
    sealed class MersoSettingsProvider : SettingsProvider
    {
        public const string SettingsPath = "Project/Merso One";
        public const string ConfigAssetPath = "Assets/Resources/MersoTelemetryConfig.asset";

        static readonly string[] KnownEnvironments = { "Dev", "Prod" };
        static readonly Regex CatalogVersionPattern = new Regex(
            "\"catalog_version\"\\s*:\\s*\"([^\"]+)\"",
            RegexOptions.CultureInvariant);

        SerializedObject serialized;
        SerializedProperty environments;
        SerializedProperty activeEnvironment;
        bool[] revealApiKey = Array.Empty<bool>();
        ConnectionTestReport lastReport;
        string catalogVersionCache;
        double catalogVersionCachedAt;

        MersoSettingsProvider(string path, SettingsScope scope)
            : base(path, scope)
        {
        }

        [SettingsProvider]
        public static SettingsProvider Create()
        {
            return new MersoSettingsProvider(SettingsPath, SettingsScope.Project)
            {
                keywords = new[]
                {
                    "Merso", "Telemetry", "API", "ingest", "health", "connection",
                },
            };
        }

        public override void OnActivate(string searchContext, UnityEngine.UIElements.VisualElement rootElement)
        {
            BindConfig(EnsureConfigAsset());
        }

        public override void OnDeactivate()
        {
            ConnectionTester.Cancel();
            serialized = null;
            environments = null;
            activeEnvironment = null;
        }

        public override void OnGUI(string searchContext)
        {
            if (serialized == null || serialized.targetObject == null)
            {
                BindConfig(EnsureConfigAsset());
            }

            if (serialized == null)
            {
                EditorGUILayout.HelpBox(
                    "Could not create or load Assets/Resources/MersoTelemetryConfig.asset.",
                    MessageType.Error);
                return;
            }

            serialized.Update();

            EditorGUILayout.LabelField("Versions", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.TextField("SDK", SdkVersion.Current);
                EditorGUILayout.TextField("Catalog", ReadCatalogVersionCached());
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Configuration", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serialized.FindProperty("enabled"));
            EditorGUILayout.Space();

            DrawEnvironments();
            DrawActiveEnvironment();

            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(serialized.FindProperty("batchSize"));
            EditorGUILayout.PropertyField(serialized.FindProperty("flushIntervalSec"));
            EditorGUILayout.PropertyField(serialized.FindProperty("maxQueueSize"));
            EditorGUILayout.PropertyField(serialized.FindProperty("requestTimeoutSec"));
            EditorGUILayout.PropertyField(serialized.FindProperty("strictValidation"));
            EditorGUILayout.PropertyField(serialized.FindProperty("logLevel"));

            serialized.ApplyModifiedProperties();
            DrawResolvedUrlWarning();

            EditorGUILayout.Space();
            DrawTestConnection();
        }

        void DrawEnvironments()
        {
            EditorGUILayout.LabelField("Environments", EditorStyles.boldLabel);
            EnsureRevealFlags(environments.arraySize);

            for (var i = 0; i < environments.arraySize; i++)
            {
                var element = environments.GetArrayElementAtIndex(i);
                var name = element.FindPropertyRelative("name");
                var overrideProp = element.FindPropertyRelative("baseUrlOverride");
                var apiKey = element.FindPropertyRelative("apiKey");

                var index = Array.IndexOf(KnownEnvironments, name.stringValue);
                index = EditorGUILayout.Popup("Environment", index < 0 ? 0 : index, KnownEnvironments);
                name.stringValue = KnownEnvironments[index];

                EditorGUILayout.PropertyField(overrideProp);

                var resolved = ResolveDisplayUrl(name.stringValue, overrideProp.stringValue);
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.TextField("Resolved base URL", resolved ?? "(no URL)");
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (revealApiKey[i])
                    {
                        apiKey.stringValue = EditorGUILayout.TextField("API Key", apiKey.stringValue);
                    }
                    else
                    {
                        apiKey.stringValue = EditorGUILayout.PasswordField("API Key", apiKey.stringValue);
                    }

                    if (GUILayout.Button(revealApiKey[i] ? "Hide" : "Show", GUILayout.Width(70)))
                    {
                        revealApiKey[i] = !revealApiKey[i];
                    }
                }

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

        void DrawResolvedUrlWarning()
        {
            var config = (MersoTelemetryConfig)serialized.targetObject;
            if (!config.TryGetActiveEnvironment(out var env))
            {
                return;
            }

            var url = env.ResolveBaseUrl();
            if (ConnectionErrorMapper.IsCleartextHttp(url))
            {
                EditorGUILayout.HelpBox(ConnectionErrorMapper.HttpCleartextWarning, MessageType.Warning);
            }
        }

        void DrawTestConnection()
        {
            EditorGUILayout.LabelField("Connection", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(ConnectionTester.IsRunning))
            {
                if (GUILayout.Button("Test connection"))
                {
                    serialized.ApplyModifiedProperties();
                    var config = (MersoTelemetryConfig)serialized.targetObject;
                    if (!config.TryGetActiveEnvironment(out var env))
                    {
                        lastReport = new ConnectionTestReport
                        {
                            Succeeded = false,
                            IngestLine = "There is no active environment.",
                            MessageType = MessageType.Error,
                        };
                    }
                    else
                    {
                        lastReport = new ConnectionTestReport
                        {
                            InProgress = true,
                            HealthLine = "Starting...",
                            MessageType = MessageType.Info,
                        };
                        ConnectionTester.Run(
                            env.ResolveBaseUrl(),
                            env.apiKey,
                            config.RequestTimeoutSec,
                            report =>
                            {
                                lastReport = report;
                                Repaint();
                            });
                    }
                }
            }

            if (lastReport != null && !string.IsNullOrEmpty(lastReport.Summary))
            {
                EditorGUILayout.HelpBox(lastReport.Summary, lastReport.MessageType);
            }
        }

        void BindConfig(MersoTelemetryConfig config)
        {
            if (config == null)
            {
                serialized = null;
                return;
            }

            serialized = new SerializedObject(config);
            environments = serialized.FindProperty("environments");
            activeEnvironment = serialized.FindProperty("activeEnvironment");
            EnsureRevealFlags(environments != null ? environments.arraySize : 0);
        }

        void EnsureRevealFlags(int count)
        {
            if (revealApiKey.Length == count)
            {
                return;
            }

            var next = new bool[count];
            Array.Copy(revealApiKey, next, Math.Min(revealApiKey.Length, count));
            revealApiKey = next;
        }

        string ReadCatalogVersionCached()
        {
            var now = EditorApplication.timeSinceStartup;
            if (catalogVersionCache != null && now - catalogVersionCachedAt < 5.0)
            {
                return catalogVersionCache;
            }

            catalogVersionCache = ReadCatalogVersion();
            catalogVersionCachedAt = now;
            return catalogVersionCache;
        }

        internal static MersoTelemetryConfig EnsureConfigAsset()
        {
            var existing = AssetDatabase.LoadAssetAtPath<MersoTelemetryConfig>(ConfigAssetPath);
            if (existing != null)
            {
                return existing;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            {
                if (!AssetDatabase.IsValidFolder("Assets"))
                {
                    return null;
                }

                AssetDatabase.CreateFolder("Assets", "Resources");
            }

            var config = ScriptableObject.CreateInstance<MersoTelemetryConfig>();
            AssetDatabase.CreateAsset(config, ConfigAssetPath);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<MersoTelemetryConfig>(ConfigAssetPath);
        }

        internal static MersoTelemetryConfig LoadConfigAsset()
        {
            return AssetDatabase.LoadAssetAtPath<MersoTelemetryConfig>(ConfigAssetPath);
        }

        static string ResolveDisplayUrl(string environmentName, string baseUrlOverride)
        {
            if (!string.IsNullOrWhiteSpace(baseUrlOverride))
            {
                return baseUrlOverride.Trim().TrimEnd('/');
            }

            var compiled = MersoTelemetryEndpoints.ForName(environmentName);
            return string.IsNullOrWhiteSpace(compiled) ? null : compiled;
        }

        static string ReadCatalogVersion()
        {
            try
            {
                var info = PackageInfo.FindForAssembly(typeof(MersoTelemetry).Assembly);
                if (info == null || string.IsNullOrEmpty(info.resolvedPath))
                {
                    return "(catalog not found)";
                }

                var path = Path.Combine(info.resolvedPath, "Editor", "Codegen", "catalog.json");
                if (!File.Exists(path))
                {
                    return "(catalog not found)";
                }

                var text = File.ReadAllText(path);
                var match = CatalogVersionPattern.Match(text);
                return match.Success ? match.Groups[1].Value : "(no catalog_version)";
            }
            catch (Exception)
            {
                return "(could not read the catalog)";
            }
        }
    }
}
