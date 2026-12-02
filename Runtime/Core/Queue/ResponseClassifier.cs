using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Merso.One
{
    /// <summary>What the queue does with a batch after a response. Every event of the batch has exactly one result.</summary>
    public sealed class BatchOutcome
    {
        public readonly List<EventResult> Results = new List<EventResult>();
        public readonly HashSet<string> RetryIds = new HashSet<string>();

        /// <summary>RetryIds wait for RetryPolicy before going out again.</summary>
        public bool Backoff;

        /// <summary>401: nothing is sent until the next Initialize.</summary>
        public bool PauseAuth;

        /// <summary>413: the next batches carry half as many events.</summary>
        public bool Split;

        public int HttpStatus;
        public string ErrorCode;
        public int? RetryAfterSec;

        /// <summary>Short text for the console, without the API key.</summary>
        public string Summary;
    }

    /// <summary>Maps a raw ingest response to the action for each event.</summary>
    public static class ResponseClassifier
    {
        public const string NetworkErrorCode = "NETWORK_ERROR";

        static readonly Regex EventIndex = new Regex(@"^events\.(\d+)(?:\.(.*))?$", RegexOptions.CultureInvariant);

        public static BatchOutcome Classify(TransportResponse response, IReadOnlyList<PendingTrack> batch)
        {
            var outcome = new BatchOutcome();
            if (response == null || response.NetworkError)
            {
                outcome.ErrorCode = NetworkErrorCode;
                outcome.Summary = "network: " + (response?.ErrorMessage ?? "no response");
                RetryAll(outcome, batch, true);
                return outcome;
            }

            var status = response.HttpStatus;
            var body = Parse(response.Body);
            outcome.HttpStatus = status;
            outcome.ErrorCode = Text(Field(Field(body, "error"), "code"));
            outcome.RetryAfterSec = response.RetryAfterSec;
            outcome.Summary = "HTTP " + status + (outcome.ErrorCode != null ? " " + outcome.ErrorCode : "");

            if (status == 200 || status == 202)
            {
                ClassifyAccepted(outcome, batch, body);
            }
            else if (status == 400)
            {
                ClassifyBadRequest(outcome, batch, body);
            }
            else if (status == 401)
            {
                outcome.PauseAuth = true;
                RetryAll(outcome, batch, false);
            }
            else if (status == 403)
            {
                FailAll(outcome, batch, null);
            }
            else if (status == 413)
            {
                if (batch.Count > 1)
                {
                    outcome.Split = true;
                    RetryAll(outcome, batch, false);
                }
                else
                {
                    FailAll(outcome, batch, null);
                }
            }
            else
            {
                RetryAll(outcome, batch, true);
            }

            return outcome;
        }

        static void ClassifyAccepted(BatchOutcome outcome, IReadOnlyList<PendingTrack> batch, JToken body)
        {
            var results = Field(body, "results") as JArray;
            if (results == null && Field(body, "event_id") != null)
            {
                // A single envelope answers with the result itself. The SDK always sends batches.
                results = new JArray(body);
            }

            if (results == null)
            {
                outcome.Summary += " missing results";
                RetryAll(outcome, batch, true);
                return;
            }

            var byId = new Dictionary<string, JToken>();
            foreach (var item in results)
            {
                var id = Text(Field(item, "event_id"));
                if (id != null)
                {
                    byId[id] = item;
                }
            }

            foreach (var track in batch)
            {
                if (!byId.TryGetValue(track.EventId, out var item) || Field(item, "accepted")?.Type != JTokenType.Boolean
                    || !(bool)Field(item, "accepted"))
                {
                    var result = NewResult(track, DeliveryStatus.Retrying, outcome.HttpStatus);
                    result.ErrorCode = Text(Field(Field(item, "error"), "code")) ?? "MISSING_RESULT";
                    outcome.Results.Add(result);
                    outcome.RetryIds.Add(track.EventId);
                    outcome.Backoff = true;
                    continue;
                }

                var duplicate = Field(item, "duplicate")?.Type == JTokenType.Boolean && (bool)Field(item, "duplicate");
                var accepted = NewResult(track, duplicate ? DeliveryStatus.Duplicate : DeliveryStatus.Accepted, outcome.HttpStatus);
                accepted.Mapping = ParseMapping(Text(Field(item, "mapping_status")));
                accepted.Flags = ParseFlags(Field(item, "flags"));
                accepted.ValidationErrors = ParseErrors(Field(item, "validation_errors"));
                outcome.Results.Add(accepted);
            }
        }

        static void ClassifyBadRequest(BatchOutcome outcome, IReadOnlyList<PendingTrack> batch, JToken body)
        {
            var details = Field(Field(body, "error"), "details") as JArray;
            var byIndex = new Dictionary<int, List<ValidationError>>();
            if (details != null)
            {
                foreach (var detail in details)
                {
                    var match = EventIndex.Match(Text(Field(detail, "field")) ?? "");
                    if (!match.Success
                        || !int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
                        || index >= batch.Count)
                    {
                        continue;
                    }

                    if (!byIndex.TryGetValue(index, out var errors))
                    {
                        errors = new List<ValidationError>();
                        byIndex[index] = errors;
                    }

                    errors.Add(new ValidationError
                    {
                        Field = match.Groups[2].Success ? match.Groups[2].Value : "",
                        Message = Text(Field(detail, "message")) ?? "",
                    });
                }
            }

            if (byIndex.Count == 0)
            {
                FailAll(outcome, batch, ParseErrors(details));
                return;
            }

            for (var i = 0; i < batch.Count; i++)
            {
                if (byIndex.TryGetValue(i, out var errors))
                {
                    var failed = NewResult(batch[i], DeliveryStatus.Failed, outcome.HttpStatus);
                    failed.ErrorCode = outcome.ErrorCode;
                    failed.ValidationErrors = errors;
                    outcome.Results.Add(failed);
                }
                else
                {
                    var retry = NewResult(batch[i], DeliveryStatus.Retrying, outcome.HttpStatus);
                    retry.ErrorCode = outcome.ErrorCode;
                    outcome.Results.Add(retry);
                    outcome.RetryIds.Add(batch[i].EventId);
                }
            }
        }

        static void RetryAll(BatchOutcome outcome, IReadOnlyList<PendingTrack> batch, bool backoff)
        {
            outcome.Backoff = backoff;
            foreach (var track in batch)
            {
                var result = NewResult(track, DeliveryStatus.Retrying, outcome.HttpStatus);
                result.ErrorCode = outcome.ErrorCode;
                outcome.Results.Add(result);
                outcome.RetryIds.Add(track.EventId);
            }
        }

        static void FailAll(BatchOutcome outcome, IReadOnlyList<PendingTrack> batch, IReadOnlyList<ValidationError> errors)
        {
            foreach (var track in batch)
            {
                var result = NewResult(track, DeliveryStatus.Failed, outcome.HttpStatus);
                result.ErrorCode = outcome.ErrorCode;
                if (errors != null)
                {
                    result.ValidationErrors = errors;
                }

                outcome.Results.Add(result);
            }
        }

        static EventResult NewResult(PendingTrack track, DeliveryStatus delivery, int httpStatus)
        {
            return new EventResult
            {
                EventId = track.EventId,
                EventName = track.EventName,
                Delivery = delivery,
                Mapping = MappingStatus.Unknown,
                Flags = Array.Empty<string>(),
                ValidationErrors = Array.Empty<ValidationError>(),
                HttpStatus = httpStatus,
            };
        }

        static MappingStatus ParseMapping(string value)
        {
            switch (value)
            {
                case "mapped":
                    return MappingStatus.Mapped;
                case "unmapped":
                    return MappingStatus.Unmapped;
                case "invalid":
                    return MappingStatus.Invalid;
                default:
                    return MappingStatus.Unknown;
            }
        }

        static IReadOnlyList<string> ParseFlags(JToken flags)
        {
            if (!(flags is JObject values))
            {
                return Array.Empty<string>();
            }

            var names = new List<string>();
            foreach (var entry in values.Properties())
            {
                if (entry.Value.Type == JTokenType.Boolean && (bool)entry.Value)
                {
                    names.Add(entry.Name);
                }
            }

            return names;
        }

        static IReadOnlyList<ValidationError> ParseErrors(JToken errors)
        {
            if (!(errors is JArray items))
            {
                return Array.Empty<ValidationError>();
            }

            var parsed = new List<ValidationError>();
            foreach (var item in items)
            {
                parsed.Add(new ValidationError
                {
                    Field = Text(Field(item, "field")) ?? "",
                    Message = Text(Field(item, "message")) ?? "",
                });
            }

            return parsed;
        }

        static JToken Parse(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return null;
            }

            try
            {
                return JToken.Parse(body);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        static JToken Field(JToken token, string name)
        {
            return token is JObject value ? value[name] : null;
        }

        static string Text(JToken token)
        {
            return token != null && token.Type == JTokenType.String ? (string)token : null;
        }
    }
}
