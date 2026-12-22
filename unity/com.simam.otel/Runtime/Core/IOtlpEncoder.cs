using System.Collections.Generic;

namespace Simam.Otel
{
    /// <summary>Turns spans into the body of an OTLP/HTTP request.</summary>
    public interface IOtlpEncoder
    {
        /// <summary>The Content-Type header to send with the body.</summary>
        string ContentType { get; }

        /// <summary>The body for <c>POST /v1/traces</c>.</summary>
        byte[] EncodeTraces(OtelResource resource, IReadOnlyList<SpanData> spans);
    }
}
