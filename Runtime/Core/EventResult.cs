using System.Collections.Generic;

namespace Merso.One
{
    /// <summary>
    /// Result of an event. The mapping fields come from the server (ingest.service.ts);
    /// the SDK computes Delivery.
    /// </summary>
    public sealed class EventResult
    {
        public string EventId;
        public string EventName;
        public DeliveryStatus Delivery;
        public MappingStatus Mapping;
        public IReadOnlyList<string> Flags;
        public IReadOnlyList<ValidationError> ValidationErrors;
        public int HttpStatus;
        public string ErrorCode;
    }
}
