using System;

namespace Simam.Otel
{
    /// <summary>Posts an encoded batch to the collector. The Unity side uses UnityWebRequest.</summary>
    public interface IExportTransport
    {
        /// <summary>Starts sending and returns. Calls <paramref name="done"/> once, on the main thread.</summary>
        void Send(ExportPayload payload, Action<ExportResult> done);
    }

    /// <summary>What the collector answered.</summary>
    public readonly struct ExportResult
    {
        /// <summary>Pass this as the status when the platform refused to send the request. It isn't retried.</summary>
        public const int NotSent = -1;

        public ExportResult(int statusCode, string retryAfter, byte[] body = null)
        {
            Body = body;
            StatusCode = statusCode;
            RetryAfter = retryAfter;
        }

        /// <summary>The HTTP status, <see cref="RetryPolicy.NoResponse"/> or <see cref="NotSent"/>.</summary>
        public int StatusCode { get; }

        /// <summary>The Retry-After header, or null.</summary>
        public string RetryAfter { get; }

        /// <summary>The body of the answer, or null.</summary>
        public byte[] Body { get; }

        public bool IsSuccess => StatusCode >= 200 && StatusCode < 300;
    }
}
