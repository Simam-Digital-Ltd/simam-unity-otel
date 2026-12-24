using System.Text.Json;
using OpenTelemetry.Proto.Collector.Metrics.V1;
using OpenTelemetry.Proto.Metrics.V1;
using Simam.Otel;
using ProtoMetric = OpenTelemetry.Proto.Metrics.V1.Metric;
using Counter = Simam.Otel.Counter;
using Gauge = Simam.Otel.Gauge;
using Histogram = Simam.Otel.Histogram;
using Metric = Simam.Otel.Metric;

namespace Simam.UnityOtel.Core.Tests;

public class MetricEncoderTests
{
    private const ulong Start = SampleSpans.Start;
    private const ulong Now = SampleSpans.End;

    [Fact]
    public void Protobuf_writes_a_counter_as_a_rising_total()
    {
        var metric = Decode(Counted(7));

        metric.Name.ShouldBe("frames");
        metric.Unit.ShouldBe("{frame}");
        metric.Description.ShouldBe("Frames.");
        metric.Sum.IsMonotonic.ShouldBeTrue();
        metric.Sum.AggregationTemporality.ShouldBe(AggregationTemporality.Cumulative);
        var point = metric.Sum.DataPoints.ShouldHaveSingleItem();
        point.AsInt.ShouldBe(7);
        point.StartTimeUnixNano.ShouldBe(Start);
        point.TimeUnixNano.ShouldBe(Now);
    }

    [Fact]
    public void Protobuf_keeps_a_zero_total() =>
        Decode(Counted(0)).Sum.DataPoints.Single().ValueCase.ShouldBe(NumberDataPoint.ValueOneofCase.AsInt);

    [Fact]
    public void Protobuf_writes_a_gauge()
    {
        var gauge = new Gauge("memory", "By", "Memory.");
        gauge.Set(5_000_000_000);

        var point = Decode(gauge).Gauge.DataPoints.ShouldHaveSingleItem();
        point.AsInt.ShouldBe(5_000_000_000);
        point.TimeUnixNano.ShouldBe(Now);
    }

    [Fact]
    public void Protobuf_writes_a_histogram()
    {
        var histogram = Decode(Timed()).Histogram;

        histogram.AggregationTemporality.ShouldBe(AggregationTemporality.Cumulative);
        var point = histogram.DataPoints.ShouldHaveSingleItem();
        point.ExplicitBounds.ShouldBe([0.01, 0.02]);
        point.BucketCounts.ShouldBe([1ul, 0ul, 2ul]);
        point.Count.ShouldBe(3ul);
        point.Sum.ShouldBe(0.5, 1e-9);
        point.HasMin.ShouldBeTrue();
        point.Min.ShouldBe(0);
        point.Max.ShouldBe(0.3);
        point.StartTimeUnixNano.ShouldBe(Start);
        point.TimeUnixNano.ShouldBe(Now);
    }

    [Fact]
    public void Both_encoders_leave_out_metrics_without_data()
    {
        var unused = new Gauge("unused", "By", "");

        Metrics(new OtlpProtobufEncoder().EncodeMetrics(SampleSpans.Resource(), [unused, Counted(1)], Now)).ShouldHaveSingleItem();
        Json(unused, Counted(1)).GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public void Json_follows_the_otlp_rules()
    {
        var gauge = new Gauge("memory", "By", "Memory.");
        gauge.Set(12);
        var metrics = Json(Counted(7), gauge, Timed());

        var sum = metrics[0].GetProperty("sum");
        sum.GetProperty("aggregationTemporality").GetInt32().ShouldBe(2);
        sum.GetProperty("isMonotonic").GetBoolean().ShouldBeTrue();
        sum.GetProperty("dataPoints")[0].GetProperty("asInt").GetString().ShouldBe("7");
        sum.GetProperty("dataPoints")[0].GetProperty("startTimeUnixNano").GetString().ShouldBe("1766400000123456700");

        metrics[1].GetProperty("name").GetString().ShouldBe("memory");
        metrics[1].GetProperty("unit").GetString().ShouldBe("By");
        metrics[1].GetProperty("gauge").GetProperty("dataPoints")[0].GetProperty("asInt").GetString().ShouldBe("12");

        var point = metrics[2].GetProperty("histogram").GetProperty("dataPoints")[0];
        point.GetProperty("count").GetString().ShouldBe("3");
        point.GetProperty("bucketCounts").EnumerateArray().Select(b => b.GetString()).ShouldBe(["1", "0", "2"]);
        point.GetProperty("explicitBounds").EnumerateArray().Select(b => b.GetDouble()).ShouldBe([0.01, 0.02]);
        point.GetProperty("min").GetDouble().ShouldBe(0);
        point.GetProperty("max").GetDouble().ShouldBe(0.3);
    }

    private static Counter Counted(long value)
    {
        var counter = new Counter("frames", "{frame}", "Frames.") { StartUnixNano = Start };
        counter.Add(value);
        return counter;
    }

    private static Histogram Timed()
    {
        var histogram = new Histogram("time", "s", "Time.", [0.01, 0.02]) { StartUnixNano = Start };
        foreach (var value in new[] { 0, 0.2, 0.3 }) histogram.Record(value);
        return histogram;
    }

    private static ProtoMetric Decode(Metric metric)
    {
        var payload = new OtlpProtobufEncoder().EncodeMetrics(SampleSpans.Resource(), [metric], Now);
        // A wrong field number is an unknown field: discarding those must leave the content unchanged.
        ExportMetricsServiceRequest.Parser.WithDiscardUnknownFields(true).ParseFrom(payload)
            .ShouldBe(ExportMetricsServiceRequest.Parser.ParseFrom(payload));
        return Metrics(payload).ShouldHaveSingleItem();
    }

    private static Google.Protobuf.Collections.RepeatedField<ProtoMetric> Metrics(byte[] payload)
    {
        var resource = ExportMetricsServiceRequest.Parser.ParseFrom(payload).ResourceMetrics.ShouldHaveSingleItem();
        resource.Resource.Attributes.ShouldContain(a => a.Key == "service.name" && a.Value.StringValue == "lantern-grove");
        var scope = resource.ScopeMetrics.ShouldHaveSingleItem();
        scope.Scope.Name.ShouldBe("simam.unity.otel");
        return scope.Metrics;
    }

    private static JsonElement Json(params Metric[] metrics)
    {
        var root = JsonDocument.Parse(new OtlpJsonEncoder().EncodeMetrics(SampleSpans.Resource(), metrics, Now)).RootElement;
        var scope = root.GetProperty("resourceMetrics")[0].GetProperty("scopeMetrics")[0];
        scope.GetProperty("scope").GetProperty("name").GetString().ShouldBe("simam.unity.otel");
        return scope.GetProperty("metrics");
    }
}
