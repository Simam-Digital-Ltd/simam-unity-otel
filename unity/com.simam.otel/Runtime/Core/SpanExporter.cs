using System;
using System.Collections.Generic;

namespace Simam.Otel
{
    /// <summary>
    /// Sends finished spans in batches. Call <see cref="Tick"/> every frame: it never waits, and it holds a limited
    /// number of spans however long the collector is away. Main thread only.
    /// </summary>
    public sealed class SpanExporter
    {
        public const int QueueCapacity = 2048;
        public const int BatchSize = 512;

        /// <summary>Encoded batches kept for a retry. Flushing while offline would otherwise add one every time.</summary>
        public const int MaxWaitingBatches = 4;

        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

        private readonly BatchQueue<SpanData> queue = new BatchQueue<SpanData>(QueueCapacity);
        private readonly List<Batch> waiting = new List<Batch>();
        private readonly HashSet<int> warnedAbout = new HashSet<int>();
        private readonly IOtlpEncoder encoder;
        private readonly OtelResource resource;
        private readonly IExportTransport transport;
        private readonly RetryPolicy retryPolicy;
        private readonly Func<DateTimeOffset> now;
        private readonly Action<string> warn;

        private DateTimeOffset nextExport;
        private int inFlight;
        private long droppedAfterSending;

        public SpanExporter(IOtlpEncoder encoder, OtelResource resource, IExportTransport transport,
            RetryPolicy retryPolicy, Func<DateTimeOffset> now, Action<string> warn)
        {
            this.encoder = encoder ?? throw new ArgumentNullException(nameof(encoder));
            this.resource = resource ?? throw new ArgumentNullException(nameof(resource));
            this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
            this.retryPolicy = retryPolicy ?? throw new ArgumentNullException(nameof(retryPolicy));
            this.now = now ?? throw new ArgumentNullException(nameof(now));
            this.warn = warn ?? throw new ArgumentNullException(nameof(warn));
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
            Send(new Batch(encoder.EncodeTraces(resource, spans), spans.Length));
        }

        private void Send(Batch batch)
        {
            inFlight++;
            batch.Attempts++;
            transport.Send(batch.Body, encoder.ContentType, result => OnSent(batch, result));
        }

        private void OnSent(Batch batch, ExportResult result)
        {
            inFlight--;
            if (result.StatusCode >= 200 && result.StatusCode < 300) return;

            if (!retryPolicy.TryGetDelay(result.StatusCode, result.RetryAfter, batch.Attempts, now(), out var delay))
            {
                Drop(batch);
                WarnOnce(result.StatusCode);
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

        private void Drop(Batch batch) => droppedAfterSending += batch.SpanCount;

        private void WarnOnce(int statusCode)
        {
            if (!warnedAbout.Add(statusCode)) return;

            if (statusCode == RetryPolicy.NoResponse)
            {
                warn("The collector didn't answer, so some spans were dropped. Check the endpoint and that the collector is running.");
            }
            else if (statusCode == ExportResult.NotSent)
            {
                warn("The spans couldn't be sent. If the endpoint starts with http://, check that Player Settings allows HTTP.");
            }
            else if (statusCode == 401 || statusCode == 403)
            {
                warn("The collector refused the spans (HTTP " + statusCode + "). Check the API key header in the settings.");
            }
            else
            {
                warn("The collector wouldn't take the spans (HTTP " + statusCode + "), so some were dropped.");
            }
        }

        private sealed class Batch
        {
            public Batch(byte[] body, int spanCount)
            {
                Body = body;
                SpanCount = spanCount;
            }

            public byte[] Body { get; }

            public int SpanCount { get; }

            public int Attempts { get; set; }

            public DateTimeOffset SendAt { get; set; }
        }
    }
}
