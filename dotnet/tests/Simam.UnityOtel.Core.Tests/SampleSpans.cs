using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

/// <summary>Invented spans from the fictional training app "Lantern Grove".</summary>
internal static class SampleSpans
{
    public const string TraceIdHex = "4bf92f3577b34da6a3ce929d0e0e4736";
    public const string ParentIdHex = "00f067aa0ba902b7";
    public const ulong Start = 1_766_400_000_123_456_700;
    public const ulong End = Start + 250_000_000;

    public static OtelResource Resource() => OtelResource.Create("lantern-grove", "1.2.0");

    public static TraceParent Parent()
    {
        TraceParent.TryParse($"00-{TraceIdHex}-{ParentIdHex}-01", out var parent).ShouldBeTrue();
        return parent;
    }

    /// <summary>A failed web request that uses every field the encoders write.</summary>
    public static SpanData Full()
    {
        var parent = Parent();
        var span = new SpanData(parent.TraceId, SpanId.CreateRandom(), parent.SpanId, "GET /api/levels/{id}", SpanKind.Client, Start)
        {
            EndUnixNano = End,
            Status = SpanStatus.Error,
            StatusMessage = "Server said \"no\"\n",
        };
        span.Attributes.Set("text", "Fjörd ✓ 🌲");
        span.Attributes.Set("flag", true);
        span.Attributes.Set("flag.off", false);
        span.Attributes.Set("whole", -42L);
        span.Attributes.Set("whole.max", long.MaxValue);
        span.Attributes.Set("decimal", 0.1);
        span.Attributes.Set("empty", "");
        var details = new AttributeSet();
        details.Set("attempt", 2L);
        span.AddEvent("retry", Start + 5, details);
        return span;
    }

    public static SpanData Root(string name = "scene.load") =>
        new(TraceId.CreateRandom(), SpanId.CreateRandom(), default, name, SpanKind.Internal, Start) { EndUnixNano = End };
}
