using System;

namespace DragonBreeder.Backend
{
    // Shared across CloudScript calls so a throttled save cannot be bypassed by a menu transition.
    public sealed class CloudRequestBackoff
    {
        private int failures;
        public double BlockedUntil { get; private set; }
        public bool CanSend(double now) => now >= BlockedUntil;
        public double Throttled(double now, double retryAfterSeconds)
        {
            double delay = 3 * Math.Pow(2, Math.Min(failures, 5));
            failures = Math.Min(failures + 1, 6);
            delay = Math.Min(60, delay);
            if (!double.IsNaN(retryAfterSeconds) && !double.IsInfinity(retryAfterSeconds))
                delay = Math.Max(delay, retryAfterSeconds);
            BlockedUntil = Math.Max(BlockedUntil, now + delay);
            return BlockedUntil - now;
        }
        public void Succeeded() => failures = 0;
        public static bool IsThrottleCode(string code) => code == "RATE_LIMITED" ||
            code == "DataUpdateRateExceeded" || code == "APIClientRequestRateLimitExceeded" ||
            code == "APIRequestLimitExceeded";
        public static bool IsRetryableResponse(string code) => code == "NETWORK_ERROR" ||
            code == "CLOUDSCRIPT_ERROR" || code == "INVALID_SERVER_RESPONSE" ||
            code == "EMPTY_SERVER_RESPONSE" || code == "TRANSACTION_PENDING" || code == "SERVER_ERROR";
    }
}
