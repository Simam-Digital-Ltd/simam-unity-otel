using System.Collections.Generic;

namespace Simam.Otel
{
    /// <summary>
    /// Binary OTLP, the default. Field numbers come from opentelemetry-proto v1.12.0. Keeps its buffer between calls, so
    /// use one instance from one thread.
    /// </summary>
    public sealed class OtlpProtobufEncoder : IOtlpEncoder
    {
        private readonly ProtobufWriter writer = new ProtobufWriter();

        public string ContentType => "application/x-protobuf";

        public byte[] EncodeTraces(OtelResource resource, IReadOnlyList<SpanData> spans)
        {
            writer.Reset();

            var resourceSpans = writer.BeginMessage(1); // ExportTraceServiceRequest.resource_spans

            var resourceStart = writer.BeginMessage(1); // ResourceSpans.resource
            WriteAttributes(1, resource.Attributes);
            writer.EndMessage(resourceStart);

            var scopeSpans = writer.BeginMessage(2); // ResourceSpans.scope_spans

            var scope = writer.BeginMessage(1); // ScopeSpans.scope
            writer.WriteString(1, OtelResource.SdkName);
            writer.WriteString(2, OtelResource.SdkVersion);
            writer.EndMessage(scope);

            for (var i = 0; i < spans.Count; i++) WriteSpan(spans[i]);

            writer.EndMessage(scopeSpans);
            writer.EndMessage(resourceSpans);
            return writer.ToArray();
        }

        private void WriteSpan(SpanData span)
        {
            var start = writer.BeginMessage(2); // ScopeSpans.spans
            writer.WriteId(1, span.TraceId);
            writer.WriteId(2, span.SpanId);
            if (span.ParentSpanId.IsValid) writer.WriteId(4, span.ParentSpanId);
            writer.WriteString(5, span.Name);
            writer.WriteEnum(6, (int)span.Kind);
            writer.WriteFixed64(7, span.StartUnixNano);
            writer.WriteFixed64(8, span.EndUnixNano);
            WriteAttributes(9, span.Attributes);

            var events = span.Events;
            for (var i = 0; i < events.Count; i++)
            {
                var item = writer.BeginMessage(11); // Span.events
                writer.WriteFixed64(1, events[i].TimeUnixNano);
                writer.WriteString(2, events[i].Name);
                WriteAttributes(3, events[i].Attributes);
                writer.EndMessage(item);
            }

            if (span.Status != SpanStatus.Unset)
            {
                var status = writer.BeginMessage(15); // Span.status
                writer.WriteString(2, span.StatusMessage);
                writer.WriteEnum(3, (int)span.Status);
                writer.EndMessage(status);
            }

            writer.EndMessage(start);
        }

        private void WriteAttributes(int field, AttributeSet attributes)
        {
            foreach (var attribute in attributes)
            {
                var pair = writer.BeginMessage(field);
                writer.WriteString(1, attribute.Key);
                var any = writer.BeginMessage(2); // KeyValue.value, an AnyValue
                var value = attribute.Value;
                switch (value.Kind)
                {
                    case AttributeKind.Boolean: writer.WriteInt64Always(2, value.Integer); break;
                    case AttributeKind.Integer: writer.WriteInt64Always(3, value.Integer); break;
                    case AttributeKind.FloatingPoint: writer.WriteFixed64Always(4, (ulong)value.Integer); break; // the raw bits
                    default: writer.WriteStringAlways(1, value.Text); break;
                }

                writer.EndMessage(any);
                writer.EndMessage(pair);
            }
        }
    }
}
