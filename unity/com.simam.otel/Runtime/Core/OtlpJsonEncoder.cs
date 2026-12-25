using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Simam.Otel
{
    /// <summary>
    /// OTLP as JSON, for collectors that prefer it and for reading payloads while debugging. Follows the OTLP rules, which
    /// differ from ordinary protobuf JSON: ids are hex, enums are numbers, 64-bit integers are strings.
    /// </summary>
    public sealed class OtlpJsonEncoder : IOtlpEncoder
    {
        private readonly StringBuilder json = new StringBuilder(4096);

        public string ContentType => "application/json";

        public byte[] EncodeTraces(OtelResource resource, IReadOnlyList<SpanData> spans)
        {
            json.Clear();
            WriteOpening(resource, "resourceSpans", "scopeSpans", "spans");
            for (var i = 0; i < spans.Count; i++)
            {
                if (i > 0) json.Append(',');
                WriteSpan(spans[i]);
            }

            json.Append("]}]}]}");
            return Encoding.UTF8.GetBytes(json.ToString());
        }

        public byte[] EncodeMetrics(OtelResource resource, IReadOnlyList<Metric> metrics, ulong timeUnixNano)
        {
            json.Clear();
            WriteOpening(resource, "resourceMetrics", "scopeMetrics", "metrics");
            var first = true;
            for (var i = 0; i < metrics.Count; i++)
            {
                if (!metrics[i].HasData) continue;
                if (!first) json.Append(',');
                first = false;
                WriteMetric(metrics[i], timeUnixNano);
            }

            json.Append("]}]}]}");
            return Encoding.UTF8.GetBytes(json.ToString());
        }

        public PartialSuccess ReadPartialSuccess(byte[] response) => PartialSuccess.FromJson(response);

        private void WriteOpening(OtelResource resource, string resourceItems, string scopeItems, string items)
        {
            json.Append("{\"").Append(resourceItems).Append("\":[{\"resource\":{");
            WriteAttributes(resource.Attributes);
            json.Append("},\"").Append(scopeItems).Append("\":[{\"scope\":{\"name\":");
            WriteText(OtelResource.SdkName);
            json.Append(",\"version\":");
            WriteText(OtelResource.SdkVersion);
            json.Append("},\"").Append(items).Append("\":[");
        }

        private void WriteMetric(Metric metric, ulong time)
        {
            const string Cumulative = "\"aggregationTemporality\":2";

            json.Append("{\"name\":");
            WriteText(metric.Name);
            json.Append(",\"description\":");
            WriteText(metric.Description ?? string.Empty);
            json.Append(",\"unit\":");
            WriteText(metric.Unit ?? string.Empty);

            switch (metric)
            {
                case Counter counter:
                    json.Append(",\"sum\":{").Append(Cumulative).Append(",\"isMonotonic\":true,\"dataPoints\":[{\"startTimeUnixNano\":\"");
                    json.Append(metric.StartUnixNano).Append("\",\"timeUnixNano\":\"").Append(time);
                    json.Append("\",\"asInt\":\"").Append(counter.Value).Append("\"}]}");
                    break;
                case Gauge gauge:
                    json.Append(",\"gauge\":{\"dataPoints\":[{\"timeUnixNano\":\"").Append(time);
                    json.Append("\",\"asInt\":\"").Append(gauge.Value).Append("\"}]}");
                    break;
                case Histogram histogram:
                    json.Append(",\"histogram\":{").Append(Cumulative).Append(",\"dataPoints\":[");
                    WriteHistogramPoint(histogram, time);
                    json.Append("]}");
                    break;
            }

            json.Append('}');
        }

        private void WriteHistogramPoint(Histogram histogram, ulong time)
        {
            json.Append("{\"startTimeUnixNano\":\"").Append(histogram.StartUnixNano);
            json.Append("\",\"timeUnixNano\":\"").Append(time);
            json.Append("\",\"count\":\"").Append(histogram.Count).Append("\",\"sum\":");
            WriteDouble(histogram.Sum);
            json.Append(",\"min\":");
            WriteDouble(histogram.Min);
            json.Append(",\"max\":");
            WriteDouble(histogram.Max);

            json.Append(",\"bucketCounts\":[");
            var counts = histogram.BucketCounts;
            for (var i = 0; i < counts.Count; i++)
            {
                if (i > 0) json.Append(',');
                json.Append('"').Append(counts[i]).Append('"');
            }

            json.Append("],\"explicitBounds\":[");
            var bounds = histogram.Bounds;
            for (var i = 0; i < bounds.Count; i++)
            {
                if (i > 0) json.Append(',');
                WriteDouble(bounds[i]);
            }

            json.Append("]}");
        }

        private void WriteSpan(SpanData span)
        {
            json.Append("{\"traceId\":\"").Append(span.TraceId.ToString());
            json.Append("\",\"spanId\":\"").Append(span.SpanId.ToString()).Append('"');
            if (span.ParentSpanId.IsValid)
            {
                json.Append(",\"parentSpanId\":\"").Append(span.ParentSpanId.ToString()).Append('"');
            }

            json.Append(",\"name\":");
            WriteText(span.Name);
            json.Append(",\"kind\":").Append((int)span.Kind);
            json.Append(",\"startTimeUnixNano\":\"").Append(span.StartUnixNano);
            json.Append("\",\"endTimeUnixNano\":\"").Append(span.EndUnixNano).Append("\",");
            WriteAttributes(span.Attributes);

            var events = span.Events;
            if (events.Count > 0)
            {
                json.Append(",\"events\":[");
                for (var i = 0; i < events.Count; i++)
                {
                    if (i > 0) json.Append(',');
                    json.Append("{\"timeUnixNano\":\"").Append(events[i].TimeUnixNano).Append("\",\"name\":");
                    WriteText(events[i].Name);
                    json.Append(',');
                    WriteAttributes(events[i].Attributes);
                    json.Append('}');
                }

                json.Append(']');
            }

            if (span.Status != SpanStatus.Unset)
            {
                json.Append(",\"status\":{\"code\":").Append((int)span.Status).Append(",\"message\":");
                WriteText(span.StatusMessage ?? string.Empty);
                json.Append('}');
            }

            json.Append('}');
        }

        private void WriteAttributes(AttributeSet attributes)
        {
            json.Append("\"attributes\":[");
            var first = true;
            foreach (var attribute in attributes)
            {
                if (!first) json.Append(',');
                first = false;
                json.Append("{\"key\":");
                WriteText(attribute.Key);
                json.Append(",\"value\":{");
                WriteValue(attribute.Value);
                json.Append("}}");
            }

            json.Append(']');
        }

        private void WriteValue(AttributeValue value)
        {
            switch (value.Kind)
            {
                case AttributeKind.Boolean:
                    json.Append("\"boolValue\":").Append(value.AsString());
                    break;
                case AttributeKind.Integer:
                    json.Append("\"intValue\":\"").Append(value.AsString()).Append('"');
                    break;
                case AttributeKind.FloatingPoint:
                    json.Append("\"doubleValue\":");
                    WriteDouble(value.FloatingPoint);
                    break;
                default:
                    json.Append("\"stringValue\":");
                    WriteText(value.Text);
                    break;
            }
        }

        private void WriteDouble(double value)
        {
            if (double.IsNaN(value)) json.Append("\"NaN\"");
            else if (double.IsPositiveInfinity(value)) json.Append("\"Infinity\"");
            else if (double.IsNegativeInfinity(value)) json.Append("\"-Infinity\"");
            else json.Append(value.ToString("R", CultureInfo.InvariantCulture));
        }

        private void WriteText(string text)
        {
            json.Append('"');
            foreach (var c in text)
            {
                if (c == '"' || c == '\\') json.Append('\\').Append(c);
                else if (c < ' ') json.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else json.Append(c);
            }

            json.Append('"');
        }
    }
}
