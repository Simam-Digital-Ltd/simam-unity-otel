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
            WriteResource(resource);
            var scopeSpans = writer.BeginMessage(2); // ResourceSpans.scope_spans
            WriteScope();

            for (var i = 0; i < spans.Count; i++) WriteSpan(spans[i]);

            writer.EndMessage(scopeSpans);
            writer.EndMessage(resourceSpans);
            return writer.ToArray();
        }

        public byte[] EncodeMetrics(OtelResource resource, IReadOnlyList<Metric> metrics, ulong timeUnixNano)
        {
            writer.Reset();
            var resourceMetrics = writer.BeginMessage(1); // ExportMetricsServiceRequest.resource_metrics
            WriteResource(resource);
            var scopeMetrics = writer.BeginMessage(2); // ResourceMetrics.scope_metrics
            WriteScope();

            for (var i = 0; i < metrics.Count; i++)
            {
                if (metrics[i].HasData) WriteMetric(metrics[i], timeUnixNano);
            }

            writer.EndMessage(scopeMetrics);
            writer.EndMessage(resourceMetrics);
            return writer.ToArray();
        }

        public PartialSuccess ReadPartialSuccess(byte[] response) => PartialSuccess.FromProtobuf(response);

        // Field 1 of both ResourceSpans and ResourceMetrics.
        private void WriteResource(OtelResource resource)
        {
            var start = writer.BeginMessage(1);
            WriteAttributes(1, resource.Attributes);
            writer.EndMessage(start);
        }

        // Field 1 of both ScopeSpans and ScopeMetrics.
        private void WriteScope()
        {
            var start = writer.BeginMessage(1);
            writer.WriteString(1, OtelResource.SdkName);
            writer.WriteString(2, OtelResource.SdkVersion);
            writer.EndMessage(start);
        }

        private void WriteMetric(Metric metric, ulong time)
        {
            const int Cumulative = 2;

            var start = writer.BeginMessage(2); // ScopeMetrics.metrics
            writer.WriteString(1, metric.Name);
            writer.WriteString(2, metric.Description);
            writer.WriteString(3, metric.Unit);

            switch (metric)
            {
                case Counter counter:
                    var sum = writer.BeginMessage(7); // Metric.sum
                    WriteNumberPoint(metric.StartUnixNano, time, counter.Value);
                    writer.WriteEnum(2, Cumulative);
                    writer.WriteInt64Always(3, 1); // is_monotonic
                    writer.EndMessage(sum);
                    break;
                case Gauge gauge:
                    var latest = writer.BeginMessage(5); // Metric.gauge
                    WriteNumberPoint(0, time, gauge.Value);
                    writer.EndMessage(latest);
                    break;
                case Histogram histogram:
                    var buckets = writer.BeginMessage(9); // Metric.histogram
                    WriteHistogramPoint(histogram, time);
                    writer.WriteEnum(2, Cumulative);
                    writer.EndMessage(buckets);
                    break;
            }

            writer.EndMessage(start);
        }

        private void WriteNumberPoint(ulong startTime, ulong time, long value)
        {
            var point = writer.BeginMessage(1); // data_points
            writer.WriteFixed64(2, startTime);
            writer.WriteFixed64(3, time);
            writer.WriteFixed64Always(6, (ulong)value); // as_int
            writer.EndMessage(point);
        }

        private void WriteHistogramPoint(Histogram histogram, ulong time)
        {
            var point = writer.BeginMessage(1); // Histogram.data_points
            writer.WriteFixed64(2, histogram.StartUnixNano);
            writer.WriteFixed64(3, time);
            writer.WriteFixed64(4, histogram.Count);
            writer.WriteDoubleAlways(5, histogram.Sum);

            var counts = histogram.BucketCounts;
            writer.BeginPackedFixed64(6, counts.Count);
            for (var i = 0; i < counts.Count; i++) writer.WritePackedItem(counts[i]);

            var bounds = histogram.Bounds;
            writer.BeginPackedFixed64(7, bounds.Count);
            for (var i = 0; i < bounds.Count; i++) writer.WritePackedItem(bounds[i]);

            writer.WriteDoubleAlways(11, histogram.Min);
            writer.WriteDoubleAlways(12, histogram.Max);
            writer.EndMessage(point);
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
