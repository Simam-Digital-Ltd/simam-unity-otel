using Google.Protobuf;
using OpenTelemetry.Proto.Collector.Metrics.V1;
using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class MetricExporterTests
{
    private readonly FakeTransport _transport = new();
    private readonly List<string> _warnings = [];
    private readonly Counter _counter = new("c", "{x}", "");
    private readonly MetricExporter _exporter;
    private DateTimeOffset _now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private int _collections;

    public MetricExporterTests() =>
        _exporter = new MetricExporter(new OtlpProtobufEncoder(), SampleSpans.Resource(), _transport, new RetryPolicy(() => 1),
            () => _now, new ExportWarnings(_warnings.Add), [_counter], () => _collections++);

    [Fact]
    public void Sends_the_running_total_every_interval()
    {
        _counter.Add(2);
        Advance(9);
        _transport.Sent.ShouldBeEmpty();
        _collections.ShouldBe(0);

        Advance(1);
        _transport.Complete(0, 200);
        _counter.Add(3);
        Advance(10);

        Totals.ShouldBe([2, 5]);
        _collections.ShouldBe(2);
    }

    [Fact]
    public void A_lost_export_is_made_good_by_the_next_one()
    {
        _counter.Add(2);
        Advance(10);
        _transport.Complete(0, 503);
        _counter.Add(3);
        Advance(10);

        Totals.ShouldBe([2, 5]);
        _warnings.ShouldBeEmpty();
    }

    [Fact]
    public void Waits_as_long_as_the_collector_asks()
    {
        _counter.Add(1);
        Advance(10);
        _transport.Complete(0, 429, retryAfter: "60");
        Advance(59);
        _transport.Sent.Count.ShouldBe(1);
        Advance(1);
        _transport.Sent.Count.ShouldBe(2);
    }

    [Fact]
    public void Sends_one_request_at_a_time()
    {
        _counter.Add(1);
        Advance(10);
        Advance(10);
        _transport.Sent.Count.ShouldBe(1);
    }

    [Fact]
    public void Sends_nothing_without_data()
    {
        Advance(10);
        _exporter.Flush();
        _transport.Sent.ShouldBeEmpty();
    }

    [Fact]
    public void Warns_once_about_a_refusal_and_keeps_trying()
    {
        _counter.Add(1);
        for (var i = 0; i < 3; i++)
        {
            Advance(10);
            _transport.Complete(i, 401);
        }

        _transport.Sent.Count.ShouldBe(3);
        _warnings.ShouldHaveSingleItem().ShouldContain("401");
    }

    [Fact]
    public void Warns_once_when_the_collector_stays_away()
    {
        _counter.Add(1);
        for (var i = 0; i < 12; i++)
        {
            Advance(20);
            _transport.Complete(i, RetryPolicy.NoResponse);
        }

        _transport.Sent.Count.ShouldBe(12);
        _warnings.Count.ShouldBe(1);
    }

    [Fact]
    public void Says_so_when_some_data_points_were_turned_down()
    {
        _counter.Add(1);
        Advance(10);
        var answer = new ExportMetricsServiceResponse { PartialSuccess = new() { RejectedDataPoints = 1, ErrorMessage = "too old" } };
        _transport.Complete(0, 200, body: answer.ToByteArray());

        _warnings.ShouldHaveSingleItem().ShouldContain("too old");
    }

    [Fact]
    public void Flush_sends_now_even_with_a_request_in_flight()
    {
        _counter.Add(1);
        Advance(10);
        _counter.Add(1);
        _exporter.Flush();
        Totals.ShouldBe([1, 2]);
    }

    private IEnumerable<long> Totals => _transport.Sent.Select(b => ExportMetricsServiceRequest.Parser.ParseFrom(b)
        .ResourceMetrics.Single().ScopeMetrics.Single().Metrics.Single().Sum.DataPoints.Single().AsInt);

    private void Advance(int seconds)
    {
        _now = _now.AddSeconds(seconds);
        _exporter.Tick();
    }
}
