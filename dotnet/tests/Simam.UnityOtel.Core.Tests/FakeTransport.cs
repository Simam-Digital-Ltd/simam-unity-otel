using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

/// <summary>Remembers what was sent, and answers when told to.</summary>
internal sealed class FakeTransport : IExportTransport
{
    private readonly List<Action<ExportResult>?> _pending = [];

    public List<byte[]> Sent { get; } = [];

    public IEnumerable<int> Sizes => Sent.Select(b => b.Length);

    public string? ContentType { get; private set; }

    public string? ContentEncoding { get; private set; }

    public int? AnswerAtOnce { get; set; }

    public void Send(ExportPayload payload, Action<ExportResult> done)
    {
        ContentType = payload.ContentType;
        ContentEncoding = payload.ContentEncoding;
        Sent.Add(payload.Body);
        _pending.Add(done);
        if (AnswerAtOnce is { } status) Complete(_pending.Count - 1, status);
    }

    public void Complete(int index, int status, string? retryAfter = null, byte[]? body = null)
    {
        var done = _pending[index];
        _pending[index] = null;
        done?.Invoke(new ExportResult(status, retryAfter, body));
    }
}
