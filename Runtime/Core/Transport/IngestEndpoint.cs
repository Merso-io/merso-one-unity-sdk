namespace Merso.One
{
    /// <summary>Builds the absolute POST /v1/ingest URL from the environment's baseUrl.</summary>
    public static class IngestEndpoint
    {
        public static string Build(string baseUrl)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                return null;
            }

            return baseUrl.Trim().TrimEnd('/') + "/v1/ingest";
        }
    }
}
