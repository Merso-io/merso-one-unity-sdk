using System;

namespace Merso.One.Editor
{
    /// <summary>Maps network and HTTP outcomes from Test connection to short messages.</summary>
    public static class ConnectionErrorMapper
    {
        public const string NetworkMessage = "Cannot connect to the URL";
        public const string UnauthorizedMessage = "Invalid or inactive API key";
        public const string ForbiddenMessage =
            "The server rejected the request. Check the URL and any proxy or firewall";
        public const string NotFoundMessage = "Wrong URL (is the base domain missing?)";
        public const string HttpCleartextWarning = "Warning: iOS and Android block HTTP";

        public static string MapHttpOrNetwork(bool networkError, int httpStatus)
        {
            if (networkError || httpStatus == 0)
            {
                return NetworkMessage;
            }

            switch (httpStatus)
            {
                case 401:
                    return UnauthorizedMessage;
                case 403:
                    return ForbiddenMessage;
                case 404:
                    return NotFoundMessage;
                default:
                    return "HTTP error " + httpStatus;
            }
        }

        public static bool IsCleartextHttp(string url)
        {
            return !string.IsNullOrWhiteSpace(url)
                && url.TrimStart().StartsWith("http://", StringComparison.OrdinalIgnoreCase);
        }
    }
}
