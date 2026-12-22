using System;

namespace Simam.Otel
{
    /// <summary>Starts spans and decides which traces are recorded.</summary>
    public sealed class Tracer
    {
        private readonly Func<ulong> clock;
        private readonly Action<SpanData> onEnd;
        private readonly double samplingRatio;

        /// <param name="clock">The time now, in nanoseconds since 1970.</param>
        /// <param name="samplingRatio">The share of new traces to record, from 0 to 1.</param>
        /// <param name="onEnd">Gets each recorded span when it ends.</param>
        public Tracer(Func<ulong> clock, double samplingRatio, Action<SpanData> onEnd)
        {
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.onEnd = onEnd ?? throw new ArgumentNullException(nameof(onEnd));
            this.samplingRatio = samplingRatio;
        }

        /// <summary>
        /// Starts a span. Without a <paramref name="parent"/> it begins a new trace; with one it joins the parent's
        /// trace and follows its sampling decision.
        /// </summary>
        public Span StartSpan(string name, SpanKind kind = SpanKind.Internal, TraceParent parent = default)
        {
            var hasParent = parent.TraceId.IsValid;
            var traceId = hasParent ? parent.TraceId : TraceId.CreateRandom();
            var sampled = hasParent ? parent.Sampled : IsSampled(traceId);
            var context = new TraceParent(traceId, SpanId.CreateRandom(), sampled);
            var data = sampled ? new SpanData(traceId, context.SpanId, parent.SpanId, name, kind, clock()) : null;
            return new Span(context, data, clock, onEnd);
        }

        // Uses the id's own randomness: the low 63 bits as a fraction of their range.
        private bool IsSampled(TraceId traceId) =>
            samplingRatio >= 1 || (traceId.Low >> 1) < samplingRatio * 9223372036854775808d;
    }
}
