using System.Collections.Generic;

namespace Simam.Otel
{
    /// <summary>Turns spans and metrics into the body of an OTLP/HTTP request.</summary>
    public interface IOtlpEncoder
    {
        /// <summary>The Content-Type header to send with the body.</summary>
        string ContentType { get; }

        /// <summary>The body for <c>POST /v1/traces</c>.</summary>
        byte[] EncodeTraces(OtelResource resource, IReadOnlyList<SpanData> spans);

        /// <summary>The body for <c>POST /v1/metrics</c>. Leaves out metrics without data.</summary>
        byte[] EncodeMetrics(OtelResource resource, IReadOnlyList<Metric> metrics, ulong timeUnixNano);

        /// <summary>Reads the collector's answer to a request it accepted. Any answer will do, null included.</summary>
        PartialSuccess ReadPartialSuccess(byte[] response);
    }
}
