using System;

namespace Merso.One
{
    /// <summary>
    /// Argument checks for the generated wrappers. They only run when the active config has
    /// StrictValidation on, so a release build can turn them off. Before Initialize there is no config,
    /// so they do nothing.
    /// </summary>
    internal static class GeneratedValidation
    {
        static bool Strict => MersoTelemetry.Config != null && MersoTelemetry.Config.StrictValidation;

        /// <summary>A required string must have text.</summary>
        public static void RequireText(string value, string field, string eventName)
        {
            if (Strict && string.IsNullOrEmpty(value))
            {
                throw new ArgumentException(
                    "Merso: '" + eventName + "." + field + "' is required and cannot be empty.", field);
            }
        }

        /// <summary>A float must be a real number, not NaN or infinity.</summary>
        public static void Finite(float value, string field, string eventName)
        {
            if (Strict && (float.IsNaN(value) || float.IsInfinity(value)))
            {
                throw new ArgumentException(
                    "Merso: '" + eventName + "." + field + "' must be a finite number.", field);
            }
        }

        /// <summary>Money must not be negative.</summary>
        public static void NonNegative(float value, string field, string eventName)
        {
            if (Strict && value < 0f)
            {
                throw new ArgumentException(
                    "Merso: '" + eventName + "." + field + "' cannot be negative.", field);
            }
        }
    }
}
