using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class TracerTests
{
    private readonly List<SpanData> _ended = [];
    private ulong _now = 100;

    [Fact]
    public void A_span_is_handed_over_once_when_it_ends()
    {
        var span = Tracer().StartSpan("checkpoint");
        _ended.ShouldBeEmpty();

        _now = 250;
        span.End();
        _now = 900;
        span.End();
        span.Dispose();

        var data = _ended.ShouldHaveSingleItem();
        data.Name.ShouldBe("checkpoint");
        data.StartUnixNano.ShouldBe(100ul);
        data.EndUnixNano.ShouldBe(250ul);
        data.ParentSpanId.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void A_child_joins_its_parents_trace()
    {
        var tracer = Tracer();
        var parent = tracer.StartSpan("parent");
        var child = tracer.StartSpan("child", SpanKind.Client, parent.Context);
        child.End();

        _ended[0].TraceId.ShouldBe(parent.Context.TraceId);
        _ended[0].ParentSpanId.ShouldBe(parent.Context.SpanId);
        _ended[0].SpanId.ShouldNotBe(parent.Context.SpanId);
        _ended[0].Kind.ShouldBe(SpanKind.Client);
    }

    [Fact]
    public void Changes_after_the_end_are_ignored()
    {
        // The span may already be waiting to be encoded.
        var span = Tracer().StartSpan("done");
        span.End();
        span.SetAttribute("late", 1);
        span.AddEvent("late");
        span.SetError("late");

        _ended[0].Attributes.Count.ShouldBe(0);
        _ended[0].Events.ShouldBeEmpty();
        _ended[0].Status.ShouldBe(SpanStatus.Unset);
    }

    [Fact]
    public void Records_attributes_events_and_errors()
    {
        var span = Tracer().StartSpan("load");
        span.SetAttribute("level", 3);
        _now = 180;
        span.AddEvent("halfway");
        span.SetError("no lantern");
        span.End();

        _ended[0].Attributes.Count.ShouldBe(1);
        _ended[0].Events.ShouldHaveSingleItem().TimeUnixNano.ShouldBe(180ul);
        _ended[0].Status.ShouldBe(SpanStatus.Error);
        _ended[0].StatusMessage.ShouldBe("no lantern");
    }

    [Fact]
    public void An_unsampled_trace_is_not_recorded_but_still_propagates()
    {
        // The API then sees sampled = 0 and makes the same decision, so no half traces.
        var tracer = Tracer(ratio: 0);
        var root = tracer.StartSpan("root");
        var child = tracer.StartSpan("child", SpanKind.Client, root.Context);
        child.End();
        root.End();

        _ended.ShouldBeEmpty();
        root.IsRecording.ShouldBeFalse();
        child.Context.Sampled.ShouldBeFalse();
        child.Context.TraceId.ShouldBe(root.Context.TraceId);
        child.Context.ToString().ShouldEndWith("-00");
    }

    [Fact]
    public void A_sampled_parent_wins_over_the_ratio()
    {
        var parent = Tracer().StartSpan("parent");
        Tracer(ratio: 0).StartSpan("child", SpanKind.Internal, parent.Context).IsRecording.ShouldBeTrue();
    }

    [Fact]
    public void The_ratio_samples_about_that_share_of_traces()
    {
        var tracer = Tracer(ratio: 0.25);
        var sampled = Enumerable.Range(0, 20_000).Count(_ => tracer.StartSpan("x").IsRecording);

        sampled.ShouldBeInRange(4_500, 5_500);
    }

    [Fact]
    public void The_none_span_does_nothing()
    {
        Span.None.SetAttribute("a", 1);
        Span.None.AddEvent("b");
        Span.None.SetError("c");
        Span.None.End();

        Span.None.IsRecording.ShouldBeFalse();
        Span.None.Context.TraceId.IsValid.ShouldBeFalse();
    }

    private Tracer Tracer(double ratio = 1) => new(() => _now, ratio, _ended.Add);
}
