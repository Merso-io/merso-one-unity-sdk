using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Merso.One.Editor
{
    /// <summary>
    /// Warns before a player build when the Merso config looks unsafe for that build.
    /// Does not fail the build.
    /// </summary>
    public sealed class MersoBuildValidator : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var isDevelopment = (report.summary.options & BuildOptions.Development) != 0;
            Warn(MersoSettingsProvider.LoadConfigAsset(), isDevelopment);
        }

        /// <summary>
        /// Logs the build warnings. <paramref name="config"/> null means the Resources asset is missing.
        /// </summary>
        public static void Warn(MersoTelemetryConfig config, bool isDevelopmentBuild)
        {
            if (config == null)
            {
                Debug.LogWarning(
                    "Merso: Assets/Resources/MersoTelemetryConfig.asset is missing. "
                    + "Create one from Project Settings > Merso One.");
                return;
            }

            if (!config.TryGetActiveEnvironment(out var environment))
            {
                Debug.LogWarning(
                    "Merso: the active environment '" + config.ActiveEnvironment
                    + "' is not in the configuration.");
                return;
            }

            if (string.IsNullOrWhiteSpace(environment.apiKey))
            {
                Debug.LogWarning(
                    "Merso: the API key for environment '" + environment.name + "' is empty.");
            }

            var baseUrl = environment.ResolveBaseUrl();
            if (ConnectionErrorMapper.IsCleartextHttp(baseUrl))
            {
                Debug.LogWarning("Merso: " + ConnectionErrorMapper.HttpCleartextWarning);
            }

            if (!isDevelopmentBuild
                && string.Equals(config.ActiveEnvironment, "Dev", System.StringComparison.Ordinal))
            {
                Debug.LogWarning(
                    "Merso: a production build is compiling with the Dev environment active.");
            }
        }
    }
}
