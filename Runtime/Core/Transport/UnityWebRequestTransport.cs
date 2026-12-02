using System;
using System.Collections;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Merso.One
{
    /// <summary>
    /// POST /v1/ingest with UnityWebRequest. Runs in a coroutine of the runner so it also works on WebGL.
    /// The callback is invoked only once. Outside Play Mode there is no coroutine, so it responds immediately.
    /// </summary>
    public sealed class UnityWebRequestTransport : ITransport
    {
        readonly int timeoutSec;

        public UnityWebRequestTransport(int timeoutSec)
        {
            this.timeoutSec = timeoutSec < 1 ? 1 : timeoutSec;
        }

        public void Send(string url, string apiKey, string jsonBody, Action<TransportResponse> onComplete)
        {
            if (onComplete == null)
            {
                return;
            }

            if (!Application.isPlaying || MersoTelemetryRunner.Instance == null)
            {
                onComplete(Network("The transport requires Play Mode."));
                return;
            }

            MersoTelemetryRunner.Instance.StartCoroutine(SendRoutine(url, apiKey, jsonBody, onComplete));
        }

        IEnumerator SendRoutine(string url, string apiKey, string jsonBody, Action<TransportResponse> onComplete)
        {
            yield return null;

            if (!IsAbsoluteHttp(url))
            {
                Complete(onComplete, Network("The ingest URL must be an absolute http or https URL."));
                yield break;
            }

            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
            var upload = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody ?? ""));
            upload.contentType = "application/json";
            request.uploadHandler = upload;
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("X-API-Key", apiKey ?? "");
            request.timeout = timeoutSec;

            var operation = request.SendWebRequest();
            var deadline = Time.realtimeSinceStartup + timeoutSec;
            while (!operation.isDone)
            {
                if (Time.realtimeSinceStartup >= deadline)
                {
                    request.Abort();
                    break;
                }

                yield return null;
            }

            while (!operation.isDone)
            {
                yield return null;
            }

            Complete(onComplete, Map(request));
            request.Dispose();
        }

        static void Complete(Action<TransportResponse> onComplete, TransportResponse response)
        {
            try
            {
                onComplete(response);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        static TransportResponse Map(UnityWebRequest request)
        {
            var retryAfter = ReadRetryAfter(request);
            if (request.result == UnityWebRequest.Result.Success || request.result == UnityWebRequest.Result.ProtocolError)
            {
                return new TransportResponse
                {
                    HttpStatus = (int)request.responseCode,
                    Body = request.downloadHandler != null ? request.downloadHandler.text : null,
                    NetworkError = false,
                    ErrorMessage = request.result == UnityWebRequest.Result.ProtocolError ? request.error : null,
                    RetryAfterSec = retryAfter,
                };
            }

            return new TransportResponse
            {
                HttpStatus = 0,
                Body = request.downloadHandler != null ? request.downloadHandler.text : null,
                NetworkError = true,
                ErrorMessage = string.IsNullOrEmpty(request.error) ? "Error de red" : request.error,
                RetryAfterSec = retryAfter,
            };
        }

        static int? ReadRetryAfter(UnityWebRequest request)
        {
            var header = request.GetResponseHeader("Retry-After");
            if (string.IsNullOrEmpty(header))
            {
                return null;
            }

            if (int.TryParse(header.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
            {
                return seconds;
            }

            return null;
        }

        static bool IsAbsoluteHttp(string url)
        {
            return Uri.TryCreate(url, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }

        static TransportResponse Network(string message)
        {
            return new TransportResponse
            {
                HttpStatus = 0,
                NetworkError = true,
                ErrorMessage = message,
            };
        }
    }
}
