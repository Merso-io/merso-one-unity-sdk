using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Merso.One.Tests
{
    /// <summary>Records every request and answers only when the test calls Complete.</summary>
    sealed class FakeTransport : ITransport
    {
        static readonly Regex EventId = new Regex("\"event_id\":\"([^\"]+)\"");

        public sealed class Request
        {
            public string Url;
            public string ApiKey;
            public string Body;
            public Action<TransportResponse> OnComplete;

            public List<string> EventIds()
            {
                var ids = new List<string>();
                foreach (Match match in EventId.Matches(Body))
                {
                    ids.Add(match.Groups[1].Value);
                }

                return ids;
            }
        }

        public readonly List<Request> Requests = new List<Request>();

        public void Send(string url, string apiKey, string jsonBody, Action<TransportResponse> onComplete)
        {
            Requests.Add(new Request { Url = url, ApiKey = apiKey, Body = jsonBody, OnComplete = onComplete });
        }

        /// <summary>Answers 202 with one accepted, mapped result per event of the request, like the engine.</summary>
        public void CompleteAccepted(int index)
        {
            var body = new StringBuilder("{\"results\":[");
            var ids = Requests[index].EventIds();
            for (var i = 0; i < ids.Count; i++)
            {
                if (i > 0)
                {
                    body.Append(',');
                }

                body.Append("{\"event_id\":\"").Append(ids[i])
                    .Append("\",\"accepted\":true,\"duplicate\":false,\"mapping_status\":\"mapped\"}");
            }

            body.Append("]}");
            Complete(index, 202, body.ToString());
        }

        public void Complete(int index, int httpStatus, string body = null)
        {
            Complete(index, new TransportResponse { HttpStatus = httpStatus, Body = body });
        }

        public void Complete(int index, TransportResponse response)
        {
            Requests[index].OnComplete(response);
        }
    }
}
