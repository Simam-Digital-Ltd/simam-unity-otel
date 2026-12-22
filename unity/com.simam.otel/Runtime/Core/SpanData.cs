using System;
using System.Collections.Generic;

namespace Simam.Otel
{
    /// <summary>The numbers are OTLP's own.</summary>
    public enum SpanKind
    {
        Unspecified = 0,
        Internal = 1,
        Server = 2,
        Client = 3,
        Producer = 4,
        Consumer = 5,
    }

    /// <summary>The numbers are OTLP's own.</summary>
    public enum SpanStatus
    {
        Unset = 0,
        Ok = 1,
        Error = 2,
    }

    /// <summary>One finished (or soon to be finished) piece of work, ready to encode.</summary>
    public sealed class SpanData
    {
        private static readonly AttributeSet NoAttributes = new AttributeSet();

        private List<SpanEvent> events;

        /// <summary>Starts a span. Leave <paramref name="parentSpanId"/> as the default for a root span.</summary>
        public SpanData(TraceId traceId, SpanId spanId, SpanId parentSpanId, string name, SpanKind kind, ulong startUnixNano)
        {
            if (!traceId.IsValid) throw new ArgumentException("A span needs a trace id.", nameof(traceId));
            if (!spanId.IsValid) throw new ArgumentException("A span needs a span id.", nameof(spanId));

            TraceId = traceId;
            SpanId = spanId;
            ParentSpanId = parentSpanId;
            Name = name ?? string.Empty;
            Kind = kind;
            StartUnixNano = startUnixNano;
        }

        public TraceId TraceId { get; }

        public SpanId SpanId { get; }

        public SpanId ParentSpanId { get; }

        public string Name { get; }

        public SpanKind Kind { get; }

        public ulong StartUnixNano { get; }

        public ulong EndUnixNano { get; set; }

        public SpanStatus Status { get; set; }

        public string StatusMessage { get; set; }

        public AttributeSet Attributes { get; } = new AttributeSet();

        public IReadOnlyList<SpanEvent> Events => events ?? (IReadOnlyList<SpanEvent>)Array.Empty<SpanEvent>();

        public void AddEvent(string name, ulong timeUnixNano, AttributeSet attributes = null)
        {
            events ??= new List<SpanEvent>();
            events.Add(new SpanEvent(name ?? string.Empty, timeUnixNano, attributes ?? NoAttributes));
        }
    }

    /// <summary>Something that happened at one moment during a span.</summary>
    public sealed class SpanEvent
    {
        internal SpanEvent(string name, ulong timeUnixNano, AttributeSet attributes)
        {
            Name = name;
            TimeUnixNano = timeUnixNano;
            Attributes = attributes;
        }

        public string Name { get; }

        public ulong TimeUnixNano { get; }

        public AttributeSet Attributes { get; }
    }
}
