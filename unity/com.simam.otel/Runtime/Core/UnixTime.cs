using System;

namespace Simam.Otel
{
    /// <summary>OTLP timestamps: nanoseconds since 1970, in UTC.</summary>
    public static class UnixTime
    {
        private const long NanosecondsPerTick = 100;

        public static ulong ToNanoseconds(DateTimeOffset time)
        {
            var ticks = time.UtcTicks - DateTimeOffset.UnixEpoch.Ticks;
            return ticks <= 0 ? 0 : (ulong)ticks * NanosecondsPerTick;
        }
    }
}
