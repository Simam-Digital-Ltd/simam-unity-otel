using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

// The rules come from https://opentelemetry.io/docs/specs/otlp/ (failures, throttling).
public class RetryPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0)] // no response at all
    [InlineData(408)]
    [InlineData(429)]
    [InlineData(502)]
    [InlineData(503)]
    [InlineData(504)]
    public void Retries_temporary_failures(int status) =>
        Policy().TryGetDelay(status, null, 1, Now, out _).ShouldBeTrue();

    [Theory]
    [InlineData(200)] // includes a partial success, which must never be resent
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(404)]
    [InlineData(413)]
    [InlineData(415)]
    [InlineData(500)]
    [InlineData(501)]
    public void Never_retries_anything_else(int status) =>
        Policy().TryGetDelay(status, "5", 1, Now, out _).ShouldBeFalse();

    [Fact]
    public void Gives_up_after_five_attempts()
    {
        Policy().TryGetDelay(503, null, 4, Now, out _).ShouldBeTrue();
        Policy().TryGetDelay(503, null, 5, Now, out _).ShouldBeFalse();
        Policy().TryGetDelay(503, "1", 5, Now, out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(4, 8)]
    public void Waits_twice_as_long_each_time(int attempt, double seconds) =>
        Delay(Policy(random: 1), null, attempt).ShouldBe(TimeSpan.FromSeconds(seconds));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 16)]
    [InlineData(500, 16)]
    public void The_wait_while_offline_stops_growing(int attempt, double seconds) =>
        Policy(random: 1).Backoff(attempt).ShouldBe(TimeSpan.FromSeconds(seconds));

    [Fact]
    public void Jitter_can_halve_the_wait() =>
        Delay(Policy(random: 0), null, 3).ShouldBe(TimeSpan.FromSeconds(2));

    [Fact]
    public void Honours_Retry_After_in_seconds() =>
        Delay(Policy(), "17", 1).ShouldBe(TimeSpan.FromSeconds(17));

    [Fact]
    public void Honours_Retry_After_as_a_date() =>
        Delay(Policy(), "Tue, 22 Dec 2026 09:00:45 GMT", 1).ShouldBe(TimeSpan.FromSeconds(45));

    [Theory]
    [InlineData("soon")]
    [InlineData("-5")]
    [InlineData("Tue, 22 Dec 2026 08:00:00 GMT")] // already past
    public void Falls_back_to_its_own_wait_when_Retry_After_is_unusable(string header) =>
        Delay(Policy(random: 1), header, 1).ShouldBe(TimeSpan.FromSeconds(1));

    private static RetryPolicy Policy(double random = 0.5) => new(() => random);

    private static TimeSpan Delay(RetryPolicy policy, string? retryAfter, int attempt)
    {
        policy.TryGetDelay(503, retryAfter, attempt, Now, out var delay).ShouldBeTrue();
        return delay;
    }
}
