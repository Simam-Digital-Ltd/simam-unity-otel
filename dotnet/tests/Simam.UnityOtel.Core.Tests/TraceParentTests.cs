using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class TraceParentTests
{
    private const string Valid = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01";

    [Fact]
    public void Parses_ids_and_the_sampled_flag()
    {
        TraceParent.TryParse(Valid, out var parsed).ShouldBeTrue();

        parsed.TraceId.ToString().ShouldBe("4bf92f3577b34da6a3ce929d0e0e4736");
        parsed.SpanId.ToString().ShouldBe("00f067aa0ba902b7");
        parsed.Sampled.ShouldBeTrue();
    }

    [Theory]
    [InlineData("00")]
    [InlineData("02")]
    public void Is_not_sampled_when_the_sampled_bit_is_clear(string flags)
    {
        TraceParent.TryParse(Valid[..^2] + flags, out var parsed).ShouldBeTrue();
        parsed.Sampled.ShouldBeFalse();
    }

    [Theory]
    [InlineData(Valid)]
    [InlineData("00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00")]
    public void Formats_back_to_the_same_header(string header)
    {
        TraceParent.TryParse(header, out var parsed).ShouldBeTrue();
        parsed.ToString().ShouldBe(header);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7")]       // no flags
    [InlineData("ff-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01")]    // forbidden version
    [InlineData("0G-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01")]    // version not hex
    [InlineData("00-4BF92F3577B34DA6A3CE929D0E0E4736-00f067aa0ba902b7-01")]    // uppercase
    [InlineData("00-00000000000000000000000000000000-00f067aa0ba902b7-01")]    // zero trace id
    [InlineData("00-4bf92f3577b34da6a3ce929d0e0e4736-0000000000000000-01")]    // zero parent id
    [InlineData("00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-0x")]    // flags not hex
    [InlineData("00_4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01")]    // wrong separator
    [InlineData("00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01-x")]  // version 00 has no extra fields
    [InlineData("01-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01x")]   // extra data without a dash
    public void Rejects_headers_the_W3C_rules_forbid(string? header) =>
        TraceParent.TryParse(header, out _).ShouldBeFalse();

    [Fact]
    public void Accepts_extra_fields_from_a_later_version() =>
        TraceParent.TryParse("01-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01-later", out _).ShouldBeTrue();
}
