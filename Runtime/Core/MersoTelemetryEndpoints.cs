namespace Merso.One
{
    /// <summary>
    /// Compiled package URLs. They change automatically when the package is updated.
    /// There is no endpoint that returns them: whoever injects them from their backend copies them from here.
    /// </summary>
    public static class MersoTelemetryEndpoints
    {
        public const string Dev = "https://telemetry.dev.merso.io";

        public const string Prod = "https://telemetry.merso.io";

        public static string ForName(string environmentName)
        {
            if (environmentName == "Dev")
            {
                return Dev;
            }

            if (environmentName == "Prod")
            {
                return Prod;
            }

            return null;
        }
    }
}
