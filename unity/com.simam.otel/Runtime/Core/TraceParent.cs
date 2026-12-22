using System;

namespace Simam.Otel
{
    /// <summary>
    /// The W3C <c>traceparent</c> header: <c>00-{trace id}-{span id}-{flags}</c>. Sending it on a web request makes the
    /// server's spans children of ours. See https://www.w3.org/TR/trace-context/.
    /// </summary>
    public readonly struct TraceParent : IEquatable<TraceParent>
    {
        public const string HeaderName = "traceparent";

        private const int Version00Length = 55;
        private const ulong SampledFlag = 0x01;

        public TraceParent(TraceId traceId, SpanId spanId, bool sampled)
        {
            TraceId = traceId;
            SpanId = spanId;
            Sampled = sampled;
        }

        public TraceId TraceId { get; }

        public SpanId SpanId { get; }

        public bool Sampled { get; }

        public static bool TryParse(string header, out TraceParent result)
        {
            result = default;
            if (header == null || header.Length < Version00Length
                || header[2] != '-' || header[35] != '-' || header[52] != '-'
                || !Hex.TryParse(header, 0, 2, out var version) || version == 0xff
                || !Hex.TryParse(header, 3, 16, out var high)
                || !Hex.TryParse(header, 19, 16, out var low)
                || !Hex.TryParse(header, 36, 16, out var span)
                || !Hex.TryParse(header, 53, 2, out var flags))
            {
                return false;
            }

            // Version 00 is exactly this long. A later version may add fields, but only after another dash.
            if (header.Length > Version00Length && (version == 0 || header[Version00Length] != '-'))
            {
                return false;
            }

            var traceId = new TraceId(high, low);
            var spanId = new SpanId(span);
            if (!traceId.IsValid || !spanId.IsValid)
            {
                return false;
            }

            result = new TraceParent(traceId, spanId, (flags & SampledFlag) != 0);
            return true;
        }

        public override string ToString() => "00-" + TraceId + "-" + SpanId + (Sampled ? "-01" : "-00");

        public bool Equals(TraceParent other) =>
            TraceId == other.TraceId && SpanId == other.SpanId && Sampled == other.Sampled;

        public override bool Equals(object obj) => obj is TraceParent other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(TraceId, SpanId, Sampled);

        public static bool operator ==(TraceParent left, TraceParent right) => left.Equals(right);

        public static bool operator !=(TraceParent left, TraceParent right) => !left.Equals(right);
    }
}
