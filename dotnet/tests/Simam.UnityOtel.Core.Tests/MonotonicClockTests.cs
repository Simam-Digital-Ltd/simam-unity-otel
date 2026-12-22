using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class MonotonicClockTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
    private long _ticks = 1_000;

    [Fact]
    public void Adds_elapsed_ticks_to_the_start_time()
    {
        var clock = Clock(frequency: 1_000);
        _ticks += 1_500;

        clock.UtcNow.ShouldBe(Start.AddSeconds(1.5));
        clock.NowUnixNano.ShouldBe(UnixTime.ToNanoseconds(Start) + 1_500_000_000);
    }

    [Fact]
    public void Keeps_sub_microsecond_precision_after_a_week()
    {
        // ticks * 1e9 overflows a long after 15 minutes at 10 MHz, so this guards the arithmetic.
        var clock = Clock(frequency: 10_000_000);
        _ticks += (7L * 24 * 3600 * 10_000_000) + 3;

        clock.NowUnixNano.ShouldBe(UnixTime.ToNanoseconds(Start.AddDays(7)) + 300);
    }

    [Fact]
    public void Catches_up_after_the_device_slept()
    {
        var clock = Clock(frequency: 1_000);
        clock.CatchUp(Start.AddMinutes(10));
        _ticks += 1_000;

        clock.UtcNow.ShouldBe(Start.AddMinutes(10).AddSeconds(1));
    }

    [Fact]
    public void Never_goes_backwards()
    {
        var clock = Clock(frequency: 1_000);
        _ticks += 5_000;
        clock.CatchUp(Start.AddHours(-1));

        clock.UtcNow.ShouldBe(Start.AddSeconds(5));
    }

    private MonotonicClock Clock(long frequency) => new(Start, () => _ticks, frequency);
}
