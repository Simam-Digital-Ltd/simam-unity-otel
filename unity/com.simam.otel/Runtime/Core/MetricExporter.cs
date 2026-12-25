using System;
using System.Collections.Generic;

namespace Simam.Otel
{
    /// <summary>
    /// Sends the metrics every 10 seconds. Failed exports aren't kept: the next one carries the same totals and more.
    /// Main thread only.
    /// </summary>
    public sealed class MetricExporter
    {
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

        private readonly IOtlpEncoder encoder;
        private readonly OtelResource resource;
        private readonly IExportTransport transport;
        private readonly RetryPolicy retryPolicy;
        private readonly Func<DateTimeOffset> now;
        private readonly ExportWarnings warnings;
        private readonly IReadOnlyList<Metric> metrics;
        private readonly Action beforeExport;
        private readonly OtlpCompression compression;

        private DateTimeOffset nextExport;
        private int inFlight;
        private int failures;

        /// <param name="encoder">Turns the metrics into bytes.</param>
        /// <param name="resource">What is sending them.</param>
        /// <param name="transport">Posts them to the collector's metrics address.</param>
        /// <param name="retryPolicy">Says how long to hold off after a failure.</param>
        /// <param name="now">The time now.</param>
        /// <param name="warnings">Told when the collector keeps failing.</param>
        /// <param name="metrics">The metrics to send.</param>
        /// <param name="beforeExport">Called just before each export, to take readings such as memory.</param>
        /// <param name="compression">Whether to compress the requests.</param>
        public MetricExporter(IOtlpEncoder encoder, OtelResource resource, IExportTransport transport, RetryPolicy retryPolicy,
            Func<DateTimeOffset> now, ExportWarnings warnings, IReadOnlyList<Metric> metrics, Action beforeExport,
            OtlpCompression compression = OtlpCompression.None)
        {
            this.encoder = encoder ?? throw new ArgumentNullException(nameof(encoder));
            this.resource = resource ?? throw new ArgumentNullException(nameof(resource));
            this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
            this.retryPolicy = retryPolicy ?? throw new ArgumentNullException(nameof(retryPolicy));
            this.now = now ?? throw new ArgumentNullException(nameof(now));
            this.warnings = warnings ?? throw new ArgumentNullException(nameof(warnings));
            this.metrics = metrics ?? throw new ArgumentNullException(nameof(metrics));
            this.beforeExport = beforeExport ?? throw new ArgumentNullException(nameof(beforeExport));
            this.compression = compression;
            nextExport = now() + Interval;
        }

        /// <summary>Sends the metrics if they're due. Call it every frame.</summary>
        public void Tick()
        {
            if (inFlight == 0 && now() >= nextExport) Send();
        }

        /// <summary>Sends the metrics now, without waiting for an answer. For when the app pauses or quits.</summary>
        public void Flush() => Send();

        private void Send()
        {
            var time = now();
            nextExport = time + Interval;
            beforeExport();
            if (!AnyData()) return;

            inFlight++;
            var body = encoder.EncodeMetrics(resource, metrics, UnixTime.ToNanoseconds(time));
            transport.Send(ExportPayload.Create(body, encoder.ContentType, compression), OnSent);
        }

        private void OnSent(ExportResult result)
        {
            inFlight--;
            if (result.IsSuccess)
            {
                failures = 0;
                warnings.Accepted(encoder.ReadPartialSuccess(result.Body));
                return;
            }

            failures++;
            var time = now();
            if (!retryPolicy.TryGetDelay(result.StatusCode, result.RetryAfter, failures, time, out var delay))
            {
                warnings.Failed(result.StatusCode);
            }
            else if (time + delay > nextExport)
            {
                nextExport = time + delay;
            }
        }

        private bool AnyData()
        {
            for (var i = 0; i < metrics.Count; i++)
            {
                if (metrics[i].HasData) return true;
            }

            return false;
        }
    }
}
