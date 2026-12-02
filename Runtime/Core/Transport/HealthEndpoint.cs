namespace Merso.One
{
    /// <summary>Builds the absolute GET /health URL from the environment's baseUrl.</summary>
    public static class HealthEndpoint
    {
        public static string Build(string baseUrl)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                return null;
            }

            return baseUrl.Trim().TrimEnd('/') + "/health";
        }
    }
}
