using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class UnixTimeTests
{
    [Fact]
    public void Converts_to_nanoseconds_and_ignores_the_time_zone()
    {
        var time = new DateTimeOffset(1970, 1, 1, 1, 0, 1, TimeSpan.FromHours(1)).AddTicks(7);
        UnixTime.ToNanoseconds(time).ShouldBe(1_000_000_700UL);
    }

    [Fact]
    public void Times_before_1970_become_zero() =>
        UnixTime.ToNanoseconds(DateTimeOffset.UnixEpoch.AddDays(-1)).ShouldBe(0UL);
}
