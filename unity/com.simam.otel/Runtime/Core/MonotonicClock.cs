using System;

namespace Simam.Otel
{
    /// <summary>
    /// One wall-clock reading plus ticks that only go up. The device clock can jump while a span is open, and a span
    /// that ends before it starts shows as lasting for days.
    /// </summary>
    public sealed class MonotonicClock
    {
        private const long NanosecondsPerSecond = 1_000_000_000;

        private readonly Func<long> getTicks;
        private readonly long ticksPerSecond;
        private ulong startUnixNano;
        private long startTicks;

        public MonotonicClock(DateTimeOffset start, Func<long> getTicks, long ticksPerSecond)
        {
            if (ticksPerSecond < 1) throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
            this.getTicks = getTicks ?? throw new ArgumentNullException(nameof(getTicks));
            this.ticksPerSecond = ticksPerSecond;
            startUnixNano = UnixTime.ToNanoseconds(start);
            startTicks = getTicks();
        }

        public ulong NowUnixNano
        {
            get
            {
                // Whole seconds first: ticks * 1e9 would overflow after about 15 minutes.
                var elapsed = getTicks() - startTicks;
                var nanoseconds = (elapsed / ticksPerSecond * NanosecondsPerSecond)
                    + (elapsed % ticksPerSecond * NanosecondsPerSecond / ticksPerSecond);
                return startUnixNano + (ulong)nanoseconds;
            }
        }

        public DateTimeOffset UtcNow => DateTimeOffset.UnixEpoch.AddTicks((long)(NowUnixNano / 100));

        /// <summary>
        /// Call when the app resumes: on some devices the ticks stop while asleep. Only ever moves the clock forward.
        /// </summary>
        public void CatchUp(DateTimeOffset wallClock)
        {
            var wall = UnixTime.ToNanoseconds(wallClock);
            if (wall <= NowUnixNano) return;
            startUnixNano = wall;
            startTicks = getTicks();
        }
    }
}
