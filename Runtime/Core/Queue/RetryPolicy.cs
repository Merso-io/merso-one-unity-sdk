using System;

namespace Merso.One
{
    /// <summary>Wait before a retry: min(60 s, 1 s × 2^attempt) ± 20 %. Retry-After wins when present.</summary>
    public static class RetryPolicy
    {
        /// <summary>After this many attempts the event is reported once. It keeps retrying; persistence moves it to disk.</summary>
        public const int MaxAttempts = 10;

        public const double MaxDelaySec = 60;
        public const double Jitter = 0.2;

        /// <param name="attempt">Consecutive failures before this one, starting at 0.</param>
        /// <param name="random01">A value in [0, 1]. Injected so tests are deterministic.</param>
        public static double DelaySeconds(int attempt, int? retryAfterSec, double random01)
        {
            if (retryAfterSec.HasValue && retryAfterSec.Value >= 0)
            {
                return retryAfterSec.Value;
            }

            var baseDelay = Math.Min(MaxDelaySec, Math.Pow(2, Math.Max(0, Math.Min(attempt, 30))));
            var random = Math.Max(0, Math.Min(1, random01));
            return baseDelay * (1 - Jitter + 2 * Jitter * random);
        }
    }
}
