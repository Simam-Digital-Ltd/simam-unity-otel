using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class MetricTests
{
    [Fact]
    public void A_counter_only_goes_up()
    {
        var counter = new Counter("c", "{x}", "");
        counter.HasData.ShouldBeFalse();
        counter.Add(0);
        counter.HasData.ShouldBeTrue();
        counter.Add(3);
        counter.Add(2);

        counter.Value.ShouldBe(5);
        Should.Throw<ArgumentOutOfRangeException>(() => counter.Add(-1));
    }

    [Fact]
    public void A_gauge_keeps_the_latest_value()
    {
        var gauge = new Gauge("g", "By", "");
        gauge.HasData.ShouldBeFalse();
        gauge.Set(10);
        gauge.Set(4);

        gauge.Value.ShouldBe(4);
        gauge.HasData.ShouldBeTrue();
    }

    [Fact]
    public void A_histogram_puts_a_value_on_a_bound_in_the_lower_bucket()
    {
        // OTLP buckets are (lower, upper].
        var histogram = new Histogram("h", "s", "", [1, 2]);
        foreach (var value in new[] { 0.5, 1, 1.5, 2, 9 }) histogram.Record(value);

        histogram.BucketCounts.ShouldBe([2ul, 2ul, 1ul]);
        histogram.Count.ShouldBe(5ul);
        histogram.Sum.ShouldBe(14);
        histogram.Min.ShouldBe(0.5);
        histogram.Max.ShouldBe(9);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void A_histogram_ignores_values_that_would_spoil_the_sum(double value)
    {
        var histogram = new Histogram("h", "s", "", [1]);
        histogram.Record(value);
        histogram.HasData.ShouldBeFalse();
    }

    [Fact]
    public void A_counter_can_follow_a_total_kept_elsewhere()
    {
        var counter = new Counter("c", "{x}", "");
        counter.RaiseTo(0);
        counter.HasData.ShouldBeFalse();

        counter.RaiseTo(4);
        counter.RaiseTo(4);
        counter.Value.ShouldBe(4);
        counter.HasData.ShouldBeTrue();
    }

    [Fact]
    public void Histogram_bounds_must_rise() =>
        Should.Throw<ArgumentException>(() => new Histogram("h", "s", "", [2, 2]));
}
