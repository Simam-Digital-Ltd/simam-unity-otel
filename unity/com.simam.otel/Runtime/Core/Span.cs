using System;

namespace Simam.Otel
{
    /// <summary>
    /// A piece of work being timed. End it (or dispose it) to send it. Main thread only.
    /// </summary>
    public sealed class Span : IDisposable
    {
        /// <summary>A span that does nothing. You get it when telemetry isn't running, so callers need no null checks.</summary>
        public static readonly Span None = new Span(default, null, null, null);

        private readonly Func<ulong> clock;
        private readonly Action<SpanData> onEnd;
        private SpanData data;

        internal Span(TraceParent context, SpanData data, Func<ulong> clock, Action<SpanData> onEnd)
        {
            Context = context;
            this.data = data;
            this.clock = clock;
            this.onEnd = onEnd;
        }

        /// <summary>Send this as the <c>traceparent</c> header, or use it as the parent of another span.</summary>
        public TraceParent Context { get; }

        /// <summary>False once ended, and always false if the trace wasn't sampled.</summary>
        public bool IsRecording => data != null;

        public void SetAttribute(string key, AttributeValue value) => data?.Attributes.Set(key, value);

        public void AddEvent(string name, AttributeSet attributes = null) => data?.AddEvent(name, clock(), attributes);

        /// <summary>Marks the span as failed. The message is sent as it is, so keep personal details out of it.</summary>
        public void SetError(string message = null)
        {
            if (data == null) return;
            data.Status = SpanStatus.Error;
            data.StatusMessage = message;
        }

        public void End()
        {
            if (data == null) return;
            var ended = data;
            data = null;
            ended.EndUnixNano = clock();
            onEnd(ended);
        }

        public void Dispose() => End();
    }
}
