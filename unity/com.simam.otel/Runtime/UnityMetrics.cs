using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace Simam.Otel
{
    /// <summary>Takes the readings from Unity: frame times every frame, memory just before each export.</summary>
    internal sealed class UnityMetrics : IDisposable
    {
        private readonly FrameStats frames = new FrameStats();
        private readonly Gauge memoryUsed = new Gauge(MetricNames.MemoryUsed, "By", "Memory Unity is using.");
        private readonly Gauge memoryReserved = new Gauge(MetricNames.MemoryReserved, "By", "Memory Unity has reserved from the system.");
        private readonly Gauge managedMemoryUsed = new Gauge(MetricNames.ManagedMemoryUsed, "By", "Memory C# objects are using.");

        // These counters work in release builds; the methods on Profiler can return 0 there.
        private ProfilerRecorder usedRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
        private ProfilerRecorder reservedRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Reserved Memory");

        private readonly Counter spansDropped = new Counter(MetricNames.SpansDropped, "{span}", "Spans that never reached the collector.");
        private readonly Func<long> countDroppedSpans;

        private double targetFrameSeconds;
        private bool skipNextFrame = true;

        public UnityMetrics(ulong startUnixNano, Func<long> countDroppedSpans)
        {
            this.countDroppedSpans = countDroppedSpans;
            All = new Metric[]
            {
                frames.Duration, frames.Dropped, memoryUsed, memoryReserved, managedMemoryUsed, Reconnects, spansDropped,
            };
            foreach (var metric in All) metric.StartUnixNano = startUnixNano;
            targetFrameSeconds = FindTargetFrameSeconds();
        }

        public IReadOnlyList<Metric> All { get; }

        public Counter Reconnects { get; } =
            new Counter(MetricNames.Reconnects, "{reconnect}", "Times the game got its connection back.");

        public Histogram FrameDuration => frames.Duration;

        /// <summary>The next frame spans the time the app was paused, or began before telemetry did.</summary>
        public void SkipNextFrame() => skipNextFrame = true;

        public void OnFrame(float seconds)
        {
            if (skipNextFrame)
            {
                skipNextFrame = false;
                return;
            }

            var dropped = -1;
#if SIMAM_OTEL_XR
            if (XrDisplay.TryGetRunning(out var display) && display.TryGetDroppedFrameCount(out var count)) dropped = count;
#endif
            frames.Record(seconds, targetFrameSeconds, dropped);
        }

        public void TakeReadings()
        {
            // The refresh rate can change, and a headset may have started since last time.
            targetFrameSeconds = FindTargetFrameSeconds();
            SetIfKnown(memoryUsed, usedRecorder);
            SetIfKnown(memoryReserved, reservedRecorder);
            managedMemoryUsed.Set(GC.GetTotalMemory(false));
            spansDropped.RaiseTo(countDroppedSpans());
        }

        public void Dispose()
        {
            usedRecorder.Dispose();
            reservedRecorder.Dispose();
        }

        private static void SetIfKnown(Gauge gauge, ProfilerRecorder recorder)
        {
            if (recorder.Valid && recorder.LastValue > 0) gauge.Set(recorder.LastValue);
        }

        /// <summary>How long a frame should take, or 0 when nothing says.</summary>
        private static double FindTargetFrameSeconds()
        {
#if SIMAM_OTEL_XR
            if (XrDisplay.TryGetRunning(out var display))
            {
                return display.TryGetDisplayRefreshRate(out var hertz) && hertz > 0 ? 1d / hertz : 0;
            }
#endif
            var refreshRate = Screen.currentResolution.refreshRateRatio.value;
            if (QualitySettings.vSyncCount > 0) return refreshRate > 0 ? QualitySettings.vSyncCount / refreshRate : 0;
            return Application.targetFrameRate > 0 ? 1d / Application.targetFrameRate : 0;
        }
    }
}
