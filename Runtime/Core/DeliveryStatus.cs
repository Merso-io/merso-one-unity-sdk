namespace Merso.One
{
    /// <summary>SDK delivery status for an event (local, not decided by the server).</summary>
    public enum DeliveryStatus
    {
        Queued,
        Sending,
        Accepted,
        Duplicate,
        Retrying,
        Failed
    }
}
