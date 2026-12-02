namespace Merso.One
{
    /// <summary>Raw transport response, before classification.</summary>
    public sealed class TransportResponse
    {
        public int HttpStatus;
        public string Body;
        public bool NetworkError;
        public string ErrorMessage;

        /// <summary>
        /// Seconds from Retry-After, if the server sends it as an integer.
        /// An HTTP date is ignored. The current engine does not send this header; do not depend on it.
        /// </summary>
        public int? RetryAfterSec;
    }
}
