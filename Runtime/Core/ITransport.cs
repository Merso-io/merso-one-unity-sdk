using System;

namespace Merso.One
{
    /// <summary>
    /// HTTP transport. The real implementation is UnityWebRequestTransport.
    /// Tests use a fake implementation.
    /// </summary>
    public interface ITransport
    {
        void Send(string url, string apiKey, string jsonBody, Action<TransportResponse> onComplete);
    }
}
