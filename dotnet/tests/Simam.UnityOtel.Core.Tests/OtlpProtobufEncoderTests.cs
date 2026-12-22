using Google.Protobuf;
using Google.Protobuf.Collections;
using OpenTelemetry.Proto.Collector.Trace.V1;
using OpenTelemetry.Proto.Trace.V1;
using Simam.Otel;

using Span = OpenTelemetry.Proto.Trace.V1.Span;
using ProtoValue = OpenTelemetry.Proto.Common.V1.AnyValue;

namespace Simam.UnityOtel.Core.Tests;

// Every payload is read back with the official OTLP types, so these fail if we and the spec disagree.
public class OtlpProtobufEncoderTests
{
    [Fact]
    public void Uses_the_protobuf_content_type() =>
        new OtlpProtobufEncoder().ContentType.ShouldBe("application/x-protobuf");

    [Fact]
    public void Writes_resource_and_scope()
    {
        var resource = SampleSpans.Resource();

        var decoded = Encode(resource, SampleSpans.Root()).ResourceSpans.ShouldHaveSingleItem();

        decoded.Resource.Attributes.ToDictionary(a => a.Key, a => a.Value.StringValue)
            .ShouldBe(resource.Attributes.ToDictionary(a => a.Key, a => a.Value.AsString()));
        var scope = decoded.ScopeSpans.ShouldHaveSingleItem().Scope;
        scope.Name.ShouldBe("simam.unity.otel");
        scope.Version.ShouldBe(OtelResource.SdkVersion);
    }

    [Fact]
    public void Writes_every_span_field()
    {
        var span = SampleSpans.Full();

        var decoded = DecodeSpans(span).ShouldHaveSingleItem();

        Hex(decoded.TraceId).ShouldBe(SampleSpans.TraceIdHex);
        Hex(decoded.SpanId).ShouldBe(span.SpanId.ToString());
        Hex(decoded.ParentSpanId).ShouldBe(SampleSpans.ParentIdHex);
        decoded.Name.ShouldBe("GET /api/levels/{id}");
        decoded.Kind.ShouldBe(Span.Types.SpanKind.Client);
        decoded.StartTimeUnixNano.ShouldBe(SampleSpans.Start);
        decoded.EndTimeUnixNano.ShouldBe(SampleSpans.End);
        decoded.Status.Code.ShouldBe(Status.Types.StatusCode.Error);
        decoded.Status.Message.ShouldBe("Server said \"no\"\n");
    }

    [Fact]
    public void Writes_each_kind_of_attribute_value()
    {
        var decoded = DecodeSpans(SampleSpans.Full()).Single().Attributes.ToDictionary(a => a.Key, a => a.Value);

        decoded.Count.ShouldBe(7);
        decoded["text"].StringValue.ShouldBe("Fjörd ✓ 🌲");
        decoded["flag"].BoolValue.ShouldBeTrue();
        // Zero-like values must still be present, or the receiver sees "no value" instead of false or "".
        decoded["flag.off"].ValueCase.ShouldBe(ProtoValue.ValueOneofCase.BoolValue);
        decoded["flag.off"].BoolValue.ShouldBeFalse();
        decoded["empty"].ValueCase.ShouldBe(ProtoValue.ValueOneofCase.StringValue);
        decoded["whole"].IntValue.ShouldBe(-42);
        decoded["whole.max"].IntValue.ShouldBe(long.MaxValue);
        decoded["decimal"].DoubleValue.ShouldBe(0.1);
    }

    [Fact]
    public void Writes_events()
    {
        var decoded = DecodeSpans(SampleSpans.Full()).Single().Events.ShouldHaveSingleItem();

        decoded.Name.ShouldBe("retry");
        decoded.TimeUnixNano.ShouldBe(SampleSpans.Start + 5);
        decoded.Attributes.ShouldHaveSingleItem().Value.IntValue.ShouldBe(2);
    }

    [Fact]
    public void Root_span_has_no_parent_id() =>
        DecodeSpans(SampleSpans.Root()).Single().ParentSpanId.IsEmpty.ShouldBeTrue();

    [Fact]
    public void Writes_a_large_batch_in_order()
    {
        // Big enough to grow the buffer and to need multi-byte lengths at every level.
        var names = Enumerable.Range(0, 500).Select(i => $"asset.load {i} {new string('x', i)}").ToList();

        DecodeSpans([.. names.Select(SampleSpans.Root)]).Select(s => s.Name).ShouldBe(names);
    }

    [Fact]
    public void Can_be_reused_for_the_next_batch()
    {
        var encoder = new OtlpProtobufEncoder();
        encoder.EncodeTraces(SampleSpans.Resource(), [SampleSpans.Root("first"), SampleSpans.Root("second")]);

        var next = encoder.EncodeTraces(SampleSpans.Resource(), [SampleSpans.Root("third")]);

        ExportTraceServiceRequest.Parser.ParseFrom(next).ResourceSpans.Single().ScopeSpans.Single().Spans
            .ShouldHaveSingleItem().Name.ShouldBe("third");
    }

    private static ExportTraceServiceRequest Encode(OtelResource resource, params SpanData[] spans)
    {
        var payload = new OtlpProtobufEncoder().EncodeTraces(resource, spans);
        // A wrong field number is an unknown field: discarding those must leave the size unchanged.
        ExportTraceServiceRequest.Parser.WithDiscardUnknownFields(true).ParseFrom(payload).CalculateSize().ShouldBe(payload.Length);
        var decoded = ExportTraceServiceRequest.Parser.ParseFrom(payload);
        return decoded;
    }

    private static RepeatedField<Span> DecodeSpans(params SpanData[] spans) =>
        Encode(SampleSpans.Resource(), spans).ResourceSpans.Single().ScopeSpans.Single().Spans;

    private static string Hex(ByteString bytes) => Convert.ToHexStringLower(bytes.Span);
}
