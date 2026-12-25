using System;
using System.Globalization;

namespace Simam.Otel
{
    /// <summary>
    /// When to resend a failed export, by the OTLP/HTTP rules: only 408, 429, 502, 503, 504 or no response at all.
    /// Honours Retry-After; otherwise waits longer each time, with jitter so that clients don't all return at once.
    /// </summary>
    public sealed class RetryPolicy
    {
        /// <summary>Pass this as the status when the request never got a response.</summary>
        public const int NoResponse = 0;

        /// <summary>A batch the collector keeps failing on is dropped after this many tries.</summary>
        public const int MaxAttempts = 5;

        private readonly Func<double> random;

        public RetryPolicy()
            : this(new Random().NextDouble)
        {
        }

        /// <summary>Uses <paramref name="random"/> (0 to 1) for the jitter.</summary>
        public RetryPolicy(Func<double> random) => this.random = random ?? throw new ArgumentNullException(nameof(random));

        /// <summary>
        /// Returns false if the batch should be dropped. <paramref name="attempt"/> is how many times it has been sent.
        /// </summary>
        public bool TryGetDelay(int statusCode, string retryAfter, int attempt, DateTimeOffset now, out TimeSpan delay)
        {
            delay = default;
            if (attempt >= MaxAttempts || !IsTemporary(statusCode)) return false;

            if (!TryParseRetryAfter(retryAfter, now, out delay)) delay = Backoff(attempt);
            return true;
        }

        /// <summary>
        /// How long to wait after nothing answered for the <paramref name="attempt"/>th time in a row: 1 second, then twice
        /// as long each time up to 16.
        /// </summary>
        public TimeSpan Backoff(int attempt)
        {
            var seconds = Math.Pow(2, Math.Min(attempt, MaxAttempts) - 1);
            return TimeSpan.FromSeconds(seconds * (0.5 + (random() / 2)));
        }

        private static bool IsTemporary(int statusCode)
        {
            switch (statusCode)
            {
                case NoResponse:
                case 408:
                case 429:
                case 502:
                case 503:
                case 504:
                    return true;
                default:
                    return false;
            }
        }

        private static bool TryParseRetryAfter(string header, DateTimeOffset now, out TimeSpan delay)
        {
            if (int.TryParse(header, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
            {
                delay = TimeSpan.FromSeconds(seconds);
                return true;
            }

            if (DateTimeOffset.TryParseExact(header, "r", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) && date > now)
            {
                delay = date - now;
                return true;
            }

            delay = default;
            return false;
        }
    }
}
