using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace Merso.One.Editor
{
    /// <summary>Result of an Editor "Test connection" run (health + ingest).</summary>
    public sealed class ConnectionTestReport
    {
        public bool InProgress;
        public bool Succeeded;
        public string Warning;
        public string HealthLine;
        public string IngestLine;
        public MappingStatus? Mapping;
        public MessageType MessageType = MessageType.None;

        public string Summary
        {
            get
            {
                var parts = new List<string>(4);
                if (!string.IsNullOrEmpty(Warning))
                {
                    parts.Add(Warning);
                }

                if (!string.IsNullOrEmpty(HealthLine))
                {
                    parts.Add(HealthLine);
                }

                if (!string.IsNullOrEmpty(IngestLine))
                {
                    parts.Add(IngestLine);
                }

                return parts.Count == 0 ? "" : string.Join("\n", parts);
            }
        }
    }

    /// <summary>
    /// Runs GET /health and POST /v1/ingest from the Editor. Uses UnityWebRequest directly because
    /// <see cref="UnityWebRequestTransport"/> refuses Edit Mode.
    /// </summary>
    public static class ConnectionTester
    {
        public const string TestEventName = "MersoSdkConnectionTest";
        public const string TestPlayerId = "merso_sdk_test";

        static UnityWebRequest activeRequest;
        static Action onTick;
        static bool subscribed;

        public static bool IsRunning => activeRequest != null || onTick != null;

        public static void Cancel()
        {
            if (activeRequest != null)
            {
                activeRequest.Abort();
                activeRequest.Dispose();
                activeRequest = null;
            }

            onTick = null;
            Unsubscribe();
        }

        public static void Run(string baseUrl, string apiKey, int timeoutSec, Action<ConnectionTestReport> onUpdate)
        {
            if (onUpdate == null)
            {
                return;
            }

            Cancel();

            var report = new ConnectionTestReport { InProgress = true, MessageType = MessageType.Info };
            if (ConnectionErrorMapper.IsCleartextHttp(baseUrl))
            {
                report.Warning = ConnectionErrorMapper.HttpCleartextWarning;
            }

            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                Fail(report, onUpdate, health: "The active environment has no base URL.");
                return;
            }

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Fail(report, onUpdate, ingest: "The active environment API key is empty.");
                return;
            }

            var healthUrl = HealthEndpoint.Build(baseUrl);
            var ingestUrl = IngestEndpoint.Build(baseUrl);
            if (string.IsNullOrEmpty(healthUrl) || string.IsNullOrEmpty(ingestUrl))
            {
                Fail(report, onUpdate, health: "Could not build the health or ingest URL.");
                return;
            }

            if (!IsAbsoluteHttp(healthUrl) || !IsAbsoluteHttp(ingestUrl))
            {
                Fail(report, onUpdate, health: "The URL must be an absolute http or https URL.");
                return;
            }

            var timeout = timeoutSec < 1 ? 1 : timeoutSec;
            report.HealthLine = "Health: checking...";
            onUpdate(report);

            StartGet(healthUrl, timeout, healthResponse =>
            {
                if (healthResponse.NetworkError || healthResponse.HttpStatus == 0)
                {
                    Fail(
                        report,
                        onUpdate,
                        health: "Health: " + ConnectionErrorMapper.MapHttpOrNetwork(true, 0));
                    return;
                }

                if (healthResponse.HttpStatus < 200 || healthResponse.HttpStatus >= 300)
                {
                    Fail(
                        report,
                        onUpdate,
                        health: "Health: " + ConnectionErrorMapper.MapHttpOrNetwork(
                            false,
                            healthResponse.HttpStatus));
                    return;
                }

                report.HealthLine = "Health: OK (" + healthResponse.HttpStatus + ")";
                report.IngestLine = "Ingest: sending a test event...";
                onUpdate(report);

                var track = BuildTestTrack();
                var body = TelemetryJson.SerializeBatch(new[] { EnvelopeBuilder.Build(track) });
                StartPost(ingestUrl, apiKey, body, timeout, ingestResponse =>
                {
                    if (ingestResponse.NetworkError || ingestResponse.HttpStatus == 0)
                    {
                        Fail(
                            report,
                            onUpdate,
                            ingest: "Ingest: " + ConnectionErrorMapper.MapHttpOrNetwork(true, 0));
                        return;
                    }

                    if (ingestResponse.HttpStatus != 200 && ingestResponse.HttpStatus != 202)
                    {
                        Fail(
                            report,
                            onUpdate,
                            ingest: "Ingest: " + ConnectionErrorMapper.MapHttpOrNetwork(
                                false,
                                ingestResponse.HttpStatus));
                        return;
                    }

                    var outcome = ResponseClassifier.Classify(
                        ingestResponse,
                        new List<PendingTrack> { track });
                    var mapping = outcome.Results.Count > 0
                        ? outcome.Results[0].Mapping
                        : MappingStatus.Unknown;
                    report.Mapping = mapping;
                    report.IngestLine = "Ingest: OK · mapping_status = " + FormatMapping(mapping);
                    report.InProgress = false;
                    report.Succeeded = true;
                    report.MessageType = report.Warning != null ? MessageType.Warning : MessageType.Info;
                    onUpdate(report);
                });
            });
        }

        static void Fail(
            ConnectionTestReport report,
            Action<ConnectionTestReport> onUpdate,
            string health = null,
            string ingest = null)
        {
            report.InProgress = false;
            report.Succeeded = false;
            if (health != null)
            {
                report.HealthLine = health;
            }

            if (ingest != null)
            {
                report.IngestLine = ingest;
            }

            report.MessageType = MessageType.Error;
            onUpdate(report);
        }

        static PendingTrack BuildTestTrack()
        {
            return new PendingTrack(
                Guid.NewGuid().ToString(),
                TelemetryEventType.Behavioral,
                TestEventName,
                new Dictionary<string, object>
                {
                    ["source"] = "unity_editor_test_connection",
                },
                DateTime.UtcNow,
                TestPlayerId,
                Guid.NewGuid().ToString());
        }

        static string FormatMapping(MappingStatus mapping)
        {
            switch (mapping)
            {
                case MappingStatus.Mapped:
                    return "mapped";
                case MappingStatus.Unmapped:
                    return "unmapped";
                case MappingStatus.Invalid:
                    return "invalid";
                default:
                    return "unknown";
            }
        }

        static void StartGet(string url, int timeoutSec, Action<TransportResponse> onComplete)
        {
            var request = UnityWebRequest.Get(url);
            request.timeout = timeoutSec;
            Pump(request, onComplete);
        }

        static void StartPost(
            string url,
            string apiKey,
            string jsonBody,
            int timeoutSec,
            Action<TransportResponse> onComplete)
        {
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
            var upload = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody ?? ""));
            upload.contentType = "application/json";
            request.uploadHandler = upload;
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("X-API-Key", apiKey ?? "");
            request.timeout = timeoutSec;
            Pump(request, onComplete);
        }

        static void Pump(UnityWebRequest request, Action<TransportResponse> onComplete)
        {
            activeRequest = request;
            var operation = request.SendWebRequest();
            onTick = () =>
            {
                if (!operation.isDone)
                {
                    return;
                }

                var response = Map(request);
                activeRequest = null;
                onTick = null;
                Unsubscribe();
                request.Dispose();
                onComplete(response);
            };
            Subscribe();
        }

        static void Subscribe()
        {
            if (subscribed)
            {
                return;
            }

            EditorApplication.update += OnEditorUpdate;
            subscribed = true;
        }

        static void Unsubscribe()
        {
            if (!subscribed)
            {
                return;
            }

            EditorApplication.update -= OnEditorUpdate;
            subscribed = false;
        }

        static void OnEditorUpdate()
        {
            onTick?.Invoke();
        }

        static TransportResponse Map(UnityWebRequest request)
        {
            if (request.result == UnityWebRequest.Result.Success
                || request.result == UnityWebRequest.Result.ProtocolError)
            {
                return new TransportResponse
                {
                    HttpStatus = (int)request.responseCode,
                    Body = request.downloadHandler != null ? request.downloadHandler.text : null,
                    NetworkError = false,
                    ErrorMessage = request.result == UnityWebRequest.Result.ProtocolError ? request.error : null,
                };
            }

            return new TransportResponse
            {
                HttpStatus = 0,
                Body = request.downloadHandler != null ? request.downloadHandler.text : null,
                NetworkError = true,
                ErrorMessage = string.IsNullOrEmpty(request.error) ? "Error de red" : request.error,
            };
        }

        static bool IsAbsoluteHttp(string url)
        {
            return Uri.TryCreate(url, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }
    }
}
