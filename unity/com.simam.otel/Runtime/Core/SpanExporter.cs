using System;
using System.Collections.Generic;

namespace Simam.Otel
{
    /// <summary>
    /// Sends finished spans in batches. Call <see cref="Tick"/> every frame: it never waits. While nothing answers, spans
    /// stay in memory and the oldest go when there are more than <see cref="QueueCapacity"/>. Main thread only.
    /// </summary>
    public sealed class SpanExporter
    {
        public const int QueueCapacity = 2048;
        public const int BatchSize = 512;

        /// <summary>Batches kept for a collector that is up but busy. Flushing would otherwise add one every time.</summary>
        public const int MaxWaitingBatches = 4;

        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

        private readonly BatchQueue<SpanData> queue = new BatchQueue<SpanData>(QueueCapacity);
        private readonly List<Batch> waiting = new List<Batch>();
        private readonly IOtlpEncoder encoder;
        private readonly OtelResource resource;
        private readonly IExportTransport transport;
        private readonly RetryPolicy retryPolicy;
        private readonly Func<DateTimeOffset> now;
        private readonly ExportWarnings warnings;
        private readonly OtlpCompression compression;

        private DateTimeOffset nextExport;
        private int inFlight;
        private long droppedAfterSending;
        private int unanswered;
        private DateTimeOffset offlineUntil;

        public SpanExporter(IOtlpEncoder encoder, OtelResource resource, IExportTransport transport,
            RetryPolicy retryPolicy, Func<DateTimeOffset> now, ExportWarnings warnings,
            OtlpCompression compression = OtlpCompression.None)
        {
            this.encoder = encoder ?? throw new ArgumentNullException(nameof(encoder));
            this.resource = resource ?? throw new ArgumentNullException(nameof(resource));
            this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
            this.retryPolicy = retryPolicy ?? throw new ArgumentNullException(nameof(retryPolicy));
            this.now = now ?? throw new ArgumentNullException(nameof(now));
            this.warnings = warnings ?? throw new ArgumentNullException(nameof(warnings));
            this.compression = compression;
            nextExport = now() + Interval;
        }

        /// <summary>Spans lost because the queue was full or the collector wouldn't take them.</summary>
        public long DroppedCount => queue.DroppedCount + droppedAfterSending;

        public void Add(SpanData span) => queue.Add(span);

        /// <summary>Sends whatever is due. One request at a time.</summary>
        public void Tick()
        {
            if (inFlight > 0) return;

            var time = now();
            if (time < offlineUntil) return;

            if (waiting.Count > 0)
            {
                // New spans stay in the queue until the collector has taken the old ones.
                if (time >= waiting[0].SendAt) SendWaiting(0);
                return;
            }

            if (queue.Count >= BatchSize || (queue.Count > 0 && time >= nextExport)) SendNext();
        }

        /// <summary>Sends everything now, without waiting for answers. For when the app pauses or quits.</summary>
        public void Flush()
        {
            for (var i = waiting.Count; i > 0; i--) SendWaiting(0);
            for (var i = (queue.Count + BatchSize - 1) / BatchSize; i > 0; i--) SendNext();
        }

        private void SendWaiting(int index)
        {
            var batch = waiting[index];
            waiting.RemoveAt(index);
            Send(batch);
        }

        private void SendNext()
        {
            nextExport = now() + Interval;
            var spans = queue.Take(BatchSize);
            Send(new Batch(spans, ExportPayload.Create(encoder.EncodeTraces(resource, spans), encoder.ContentType, compression)));
        }

        private void Send(Batch batch)
        {
            inFlight++;
            batch.Attempts++;
            transport.Send(batch.Payload, result => OnSent(batch, result));
        }

        private void OnSent(Batch batch, ExportResult result)
        {
            inFlight--;
            if (result.StatusCode == RetryPolicy.NoResponse)
            {
                WaitForConnection(batch);
                return;
            }

            unanswered = 0;
            offlineUntil = default;
            if (result.IsSuccess)
            {
                var answer = encoder.ReadPartialSuccess(result.Body);
                droppedAfterSending += Math.Min(answer.Rejected, batch.Spans.Length);
                warnings.Accepted(answer);
                return;
            }

            if (!retryPolicy.TryGetDelay(result.StatusCode, result.RetryAfter, batch.Attempts, now(), out var delay))
            {
                Drop(batch);
                warnings.Failed(result.StatusCode);
                return;
            }

            if (waiting.Count == MaxWaitingBatches)
            {
                Drop(waiting[0]);
                waiting.RemoveAt(0);
            }

            batch.SendAt = now() + delay;
            waiting.Add(batch);
        }

        // Back in the queue, spans from many short trips offline share one limit and go out together.
        private void WaitForConnection(Batch batch)
        {
            queue.PutBack(batch.Spans);

            // A flush can leave several requests unanswered at once. They count as one try.
            var time = now();
            if (time < offlineUntil) return;
            unanswered++;
            offlineUntil = time + retryPolicy.Backoff(unanswered);
            if (unanswered == RetryPolicy.MaxAttempts) warnings.Failed(RetryPolicy.NoResponse);
        }

        private void Drop(Batch batch) => droppedAfterSending += batch.Spans.Length;

        private sealed class Batch
        {
            public Batch(SpanData[] spans, ExportPayload payload)
            {
                Spans = spans;
                Payload = payload;
            }

            public SpanData[] Spans { get; }

            public ExportPayload Payload { get; }

            public int Attempts { get; set; }

            public DateTimeOffset SendAt { get; set; }
        }
    }
}
