using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class FrameStatsTests
{
    private const double At90Hz = 1d / 90;
    private readonly FrameStats _stats = new();

    [Theory]
    [InlineData(1.0, 0)]
    [InlineData(1.4, 0)] // Timer noise, not a missed refresh.
    [InlineData(2.0, 1)]
    [InlineData(4.1, 3)]
    public void Counts_the_refreshes_a_late_frame_missed(double refreshes, long expected)
    {
        _stats.Record(refreshes * At90Hz, At90Hz);

        _stats.Dropped.Value.ShouldBe(expected);
        _stats.Dropped.HasData.ShouldBeTrue();
        _stats.Duration.Count.ShouldBe(1ul);
    }

    [Fact]
    public void Says_nothing_about_drops_when_the_target_is_unknown()
    {
        // Zero would claim that nothing was dropped.
        _stats.Record(0.2, 0);

        _stats.Dropped.HasData.ShouldBeFalse();
        _stats.Duration.Count.ShouldBe(1ul);
    }

    [Fact]
    public void A_hang_or_a_hidden_browser_tab_is_not_a_run_of_dropped_frames()
    {
        // Browsers run a hidden tab about once a second, which would look like 89 drops every second.
        _stats.Record(1, At90Hz);

        _stats.Dropped.Value.ShouldBe(0);
        _stats.Duration.Max.ShouldBe(1);
    }

    [Fact]
    public void Uses_the_headsets_own_count_when_it_has_one()
    {
        _stats.Record(4 * At90Hz, At90Hz, droppedReported: 1);
        _stats.Dropped.Value.ShouldBe(1);
    }

    [Theory]
    [InlineData(120)]
    [InlineData(90)]
    [InlineData(72)]
    [InlineData(60)]
    [InlineData(30)]
    public void On_time_and_late_frames_land_in_different_buckets(int hertz)
    {
        _stats.Record(1d / hertz, 1d / hertz);
        _stats.Record(2d / hertz, 1d / hertz);

        _stats.Duration.BucketCounts.Count(c => c > 0).ShouldBe(2);
    }
}
