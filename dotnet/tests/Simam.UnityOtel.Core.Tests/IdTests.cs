using System.Text.RegularExpressions;
using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class IdTests
{
    [Fact]
    public void Random_trace_ids_are_valid_distinct_lowercase_hex()
    {
        var ids = Enumerable.Range(0, 1000).Select(_ => TraceId.CreateRandom()).ToList();

        ids.ShouldAllBe(id => id.IsValid && Regex.IsMatch(id.ToString(), "^[0-9a-f]{32}$"));
        ids.Select(id => id.ToString()).Distinct().Count().ShouldBe(1000);
    }

    [Fact]
    public void Random_span_ids_are_valid_distinct_lowercase_hex()
    {
        var ids = Enumerable.Range(0, 1000).Select(_ => SpanId.CreateRandom()).ToList();

        ids.ShouldAllBe(id => id.IsValid && Regex.IsMatch(id.ToString(), "^[0-9a-f]{16}$"));
        ids.Select(id => id.ToString()).Distinct().Count().ShouldBe(1000);
    }

    [Fact]
    public void Default_ids_are_invalid()
    {
        default(TraceId).IsValid.ShouldBeFalse();
        default(SpanId).IsValid.ShouldBeFalse();
    }
}
