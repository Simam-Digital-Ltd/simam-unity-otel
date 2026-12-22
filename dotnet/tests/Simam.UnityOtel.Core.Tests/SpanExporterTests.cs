using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class SpanExporterTests
{
    private readonly FakeTransport _transport = new();
    private readonly List<string> _warnings = [];
    private readonly SpanExporter _exporter;
    private DateTimeOffset _now = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);

    public SpanExporterTests() =>
        _exporter = new SpanExporter(new CountingEncoder(), OtelResource.Create("lantern-grove", "1.0"), _transport,
            new RetryPolicy(() => 1), () => _now, _warnings.Add);

    [Fact]
    public void Sends_nothing_when_there_is_nothing_to_send()
    {
        Advance(60);
        _exporter.Flush();
        _transport.Sent.ShouldBeEmpty();
    }

    [Fact]
    public void Waits_for_the_interval_then_sends_one_batch()
    {
        Add(3);
        Advance(4);
        _transport.Sent.ShouldBeEmpty();

        Advance(1);
        _transport.Sizes.ShouldBe([3]);
    }

    [Fact]
    public void A_full_batch_goes_at_once_and_only_one_request_is_in_flight()
    {
        Add(600);
        _exporter.Tick();
        _exporter.Tick();
        _transport.Sizes.ShouldBe([512]);

        _transport.Complete(0, 200);
        Advance(5);
        _transport.Sizes.ShouldBe([512, 88]);
    }

    [Fact]
    public void Resends_the_same_batch_after_the_delay_before_anything_new()
    {
        Add(2);
        Advance(5);
        _transport.Complete(0, 503, retryAfter: "20");
        Add(1);

        Advance(19);
        _transport.Sizes.ShouldBe([2]);

        Advance(1);
        _transport.Sizes.ShouldBe([2, 2]);

        _transport.Complete(1, 200);
        Advance(5);
        _transport.Sizes.ShouldBe([2, 2, 1]);
        _exporter.DroppedCount.ShouldBe(0);
        _warnings.ShouldBeEmpty();
    }

    [Fact]
    public void A_permanent_failure_drops_the_batch_and_warns_once()
    {
        for (var i = 0; i < 2; i++)
        {
            Add(2);
            Advance(5);
            _transport.Complete(i, 401);
        }

        _exporter.DroppedCount.ShouldBe(4);
        _warnings.ShouldHaveSingleItem().ShouldContain("401");
    }

    [Fact]
    public void A_request_the_platform_refused_is_not_retried()
    {
        Add(2);
        Advance(5);
        _transport.Complete(0, ExportResult.NotSent);
        Advance(60);

        _transport.Sent.Count.ShouldBe(1);
        _warnings.ShouldHaveSingleItem().ShouldContain("Player Settings");
    }

    [Fact]
    public void Gives_up_after_five_attempts()
    {
        Add(2);
        for (var i = 0; i < 10; i++)
        {
            Advance(60);
            if (_transport.Sent.Count > i) _transport.Complete(i, RetryPolicy.NoResponse);
        }

        _transport.Sent.Count.ShouldBe(5);
        _exporter.DroppedCount.ShouldBe(2);
        _warnings.Count.ShouldBe(1);
    }

    [Fact]
    public void Flush_sends_everything_now()
    {
        Add(600);
        _exporter.Flush();
        _transport.Sizes.ShouldBe([512, 88]);
    }

    [Fact]
    public void Flush_resends_waiting_batches()
    {
        Add(2);
        Advance(5);
        _transport.Complete(0, 503);
        _exporter.Flush();
        _transport.Sizes.ShouldBe([2, 2]);
    }

    [Fact]
    public void Repeated_flushes_while_offline_cannot_grow_memory_without_limit()
    {
        // A headset taken on and off without a network flushes on every pause.
        for (var i = 0; i < 20; i++)
        {
            Add(1);
            _exporter.Flush();
            for (var s = 0; s < _transport.Sent.Count; s++) _transport.Complete(s, RetryPolicy.NoResponse);
        }

        var before = _transport.Sent.Count;
        _exporter.Flush();
        (_transport.Sent.Count - before).ShouldBeLessThanOrEqualTo(SpanExporter.MaxWaitingBatches);
        _exporter.DroppedCount.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Counts_spans_dropped_by_a_full_queue()
    {
        Add(SpanExporter.QueueCapacity + 5);
        _exporter.DroppedCount.ShouldBe(5);
    }

    [Fact]
    public void Copes_with_a_transport_that_answers_immediately()
    {
        _transport.AnswerAtOnce = 503;
        Add(1);
        Advance(5);
        _exporter.Flush();
        _transport.Sizes.ShouldBe([1, 1]);
    }

    private void Add(int count)
    {
        for (var i = 0; i < count; i++)
        {
            _exporter.Add(new SpanData(TraceId.CreateRandom(), SpanId.CreateRandom(), default, "x", SpanKind.Internal, 1));
        }
    }

    private void Advance(int seconds)
    {
        _now = _now.AddSeconds(seconds);
        _exporter.Tick();
    }

    /// <summary>One byte per span, so a request's size says how many spans it holds.</summary>
    private sealed class CountingEncoder : IOtlpEncoder
    {
        public string ContentType => "test/count";

        public byte[] EncodeTraces(OtelResource resource, IReadOnlyList<SpanData> spans) => new byte[spans.Count];
    }

    private sealed class FakeTransport : IExportTransport
    {
        private readonly List<Action<ExportResult>?> _pending = [];

        public List<byte[]> Sent { get; } = [];

        public IEnumerable<int> Sizes => Sent.Select(b => b.Length);

        public int? AnswerAtOnce { get; set; }

        public void Send(byte[] body, string contentType, Action<ExportResult> done)
        {
            contentType.ShouldBe("test/count");
            Sent.Add(body);
            _pending.Add(done);
            if (AnswerAtOnce is { } status) Complete(_pending.Count - 1, status);
        }

        public void Complete(int index, int status, string? retryAfter = null)
        {
            var done = _pending[index];
            _pending[index] = null;
            done?.Invoke(new ExportResult(status, retryAfter));
        }
    }
}
