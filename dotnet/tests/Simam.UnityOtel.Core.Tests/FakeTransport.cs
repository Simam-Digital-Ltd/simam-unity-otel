using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

/// <summary>Remembers what was sent, and answers when told to.</summary>
internal sealed class FakeTransport : IExportTransport
{
    private readonly List<Action<ExportResult>?> _pending = [];

    public List<byte[]> Sent { get; } = [];

    public IEnumerable<int> Sizes => Sent.Select(b => b.Length);

    public string? ContentType { get; private set; }

    public int? AnswerAtOnce { get; set; }

    public void Send(byte[] body, string contentType, Action<ExportResult> done)
    {
        ContentType = contentType;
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
