using System.Text.Json;
using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

// OTLP JSON differs from ordinary protobuf JSON: hex ids, integer enums. https://opentelemetry.io/docs/specs/otlp/
public class OtlpJsonEncoderTests
{
    [Fact]
    public void Uses_the_json_content_type() => new OtlpJsonEncoder().ContentType.ShouldBe("application/json");

    [Fact]
    public void Writes_resource_and_scope()
    {
        var resourceSpans = Encode(SampleSpans.Root()).GetProperty("resourceSpans").EnumerateArray().ShouldHaveSingleItem();

        Attributes(resourceSpans.GetProperty("resource"))["service.name"].GetProperty("stringValue").GetString().ShouldBe("lantern-grove");
        var scope = resourceSpans.GetProperty("scopeSpans")[0].GetProperty("scope");
        scope.GetProperty("name").GetString().ShouldBe("simam.unity.otel");
        scope.GetProperty("version").GetString().ShouldBe(OtelResource.SdkVersion);
    }

    [Fact]
    public void Writes_ids_as_hex_enums_as_numbers_and_times_as_strings()
    {
        var span = SampleSpans.Full();

        var json = EncodeSpan(span);

        json.GetProperty("traceId").GetString().ShouldBe(SampleSpans.TraceIdHex);
        json.GetProperty("spanId").GetString().ShouldBe(span.SpanId.ToString());
        json.GetProperty("parentSpanId").GetString().ShouldBe(SampleSpans.ParentIdHex);
        json.GetProperty("kind").GetInt32().ShouldBe(3);
        json.GetProperty("startTimeUnixNano").GetString().ShouldBe("1766400000123456700");
        json.GetProperty("endTimeUnixNano").GetString().ShouldBe("1766400000373456700");
        json.GetProperty("status").GetProperty("code").GetInt32().ShouldBe(2);
        json.GetProperty("status").GetProperty("message").GetString().ShouldBe("Server said \"no\"\n");
    }

    [Fact]
    public void Writes_each_kind_of_attribute_value()
    {
        var attributes = Attributes(EncodeSpan(SampleSpans.Full()));

        attributes["text"].GetProperty("stringValue").GetString().ShouldBe("Fjörd ✓ 🌲");
        attributes["flag"].GetProperty("boolValue").GetBoolean().ShouldBeTrue();
        attributes["flag.off"].GetProperty("boolValue").GetBoolean().ShouldBeFalse();
        attributes["whole"].GetProperty("intValue").GetString().ShouldBe("-42");
        attributes["decimal"].GetProperty("doubleValue").GetDouble().ShouldBe(0.1);
        attributes["empty"].GetProperty("stringValue").GetString().ShouldBe("");
    }

    [Theory]
    [InlineData(double.NaN, "NaN")]
    [InlineData(double.PositiveInfinity, "Infinity")]
    [InlineData(double.NegativeInfinity, "-Infinity")]
    public void Writes_numbers_JSON_has_no_literal_for_as_strings(double value, string expected)
    {
        var span = SampleSpans.Root();
        span.Attributes.Set("odd", value);

        Attributes(EncodeSpan(span))["odd"].GetProperty("doubleValue").GetString().ShouldBe(expected);
    }

    [Fact]
    public void Escapes_every_control_character()
    {
        var nasty = string.Concat(Enumerable.Range(0, 32).Select(i => (char)i)) + "\\\"/";
        EncodeSpan(SampleSpans.Root(nasty)).GetProperty("name").GetString().ShouldBe(nasty);
    }

    [Fact]
    public void Writes_events()
    {
        var item = EncodeSpan(SampleSpans.Full()).GetProperty("events").EnumerateArray().ShouldHaveSingleItem();

        item.GetProperty("name").GetString().ShouldBe("retry");
        item.GetProperty("timeUnixNano").GetString().ShouldBe("1766400000123456705");
        Attributes(item)["attempt"].GetProperty("intValue").GetString().ShouldBe("2");
    }

    [Fact]
    public void Root_span_has_no_parent_id() =>
        EncodeSpan(SampleSpans.Root()).TryGetProperty("parentSpanId", out _).ShouldBeFalse();

    [Fact]
    public void Writes_several_spans() =>
        Encode(SampleSpans.Root("a"), SampleSpans.Root("b")).GetProperty("resourceSpans")[0].GetProperty("scopeSpans")[0]
            .GetProperty("spans").EnumerateArray().Select(s => s.GetProperty("name").GetString()).ShouldBe(["a", "b"]);

    private static JsonElement Encode(params SpanData[] spans) =>
        JsonDocument.Parse(new OtlpJsonEncoder().EncodeTraces(SampleSpans.Resource(), spans)).RootElement;

    private static JsonElement EncodeSpan(SpanData span) =>
        Encode(span).GetProperty("resourceSpans")[0].GetProperty("scopeSpans")[0].GetProperty("spans")[0];

    private static Dictionary<string, JsonElement> Attributes(JsonElement owner) =>
        owner.GetProperty("attributes").EnumerateArray().ToDictionary(a => a.GetProperty("key").GetString()!, a => a.GetProperty("value"));
}
