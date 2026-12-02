namespace Merso.One
{
    /// <summary>A payload validation error. Same shape as the server: { field, message }.</summary>
    public sealed class ValidationError
    {
        public string Field;
        public string Message;
    }
}
