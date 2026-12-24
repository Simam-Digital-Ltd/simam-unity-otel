using System;

namespace Simam.Otel
{
    /// <summary>How long frames take, and how many refreshes they missed.</summary>
    public sealed class FrameStats
    {
        /// <summary>
        /// Longer than this is a hang, a loading stall or a hidden browser tab (which runs about once a second). The
        /// histogram still shows it, but it isn't counted as a run of dropped frames.
        /// </summary>
        private const double LongestDroppedRun = 0.5;

        // Just above one frame at 120, 90, 72, 60, 45, 36 and 30 Hz, so on-time and late frames fall in different buckets.
        private static readonly double[] Bounds =
            { 0.005, 0.009, 0.012, 0.0145, 0.0175, 0.023, 0.0285, 0.035, 0.05, 0.1, 0.25, 0.5, 1 };

        public Histogram Duration { get; } =
            new Histogram(MetricNames.FrameDuration, "s", "Time from one frame to the next.", Bounds);

        public Counter Dropped { get; } =
            new Counter(MetricNames.FramesDropped, "{frame}", "Display refreshes that had no new frame.");

        /// <param name="seconds">How long the frame took.</param>
        /// <param name="targetSeconds">How long it should take, or 0 if unknown: then drops aren't reported.</param>
        /// <param name="droppedReported">The headset's own count for this frame, or -1 if it has none.</param>
        public void Record(double seconds, double targetSeconds, int droppedReported = -1)
        {
            Duration.Record(seconds);

            if (droppedReported >= 0)
            {
                Dropped.Add(droppedReported);
            }
            else if (targetSeconds > 0)
            {
                var missed = seconds > LongestDroppedRun ? 0 : (long)Math.Round(seconds / targetSeconds) - 1;
                Dropped.Add(Math.Max(0, missed));
            }
        }
    }
}
