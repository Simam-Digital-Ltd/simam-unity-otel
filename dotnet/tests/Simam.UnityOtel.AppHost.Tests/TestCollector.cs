using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Google.Protobuf;
using OpenTelemetry.Proto.Collector.Trace.V1;
using OtlpSpan = OpenTelemetry.Proto.Trace.V1.Span;

namespace Simam.UnityOtel.AppHost.Tests;

/// <summary>Stands in for the Aspire dashboard: takes OTLP/HTTP exports and keeps the spans.</summary>
internal sealed class TestCollector : IAsyncDisposable
{
    private readonly ConcurrentQueue<OtlpSpan> spans = new();
    private readonly WebApplication app;

    private TestCollector(WebApplication app) => this.app = app;

    public string Url => app.Urls.Single();

    public static async Task<TestCollector> StartAsync(CancellationToken token)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var collector = new TestCollector(builder.Build());
        collector.app.MapPost("/v1/traces", collector.TakeAsync);
        collector.app.MapPost("/v1/{signal}", () => Results.Ok());
        await collector.app.StartAsync(token);
        return collector;
    }

    /// <summary>Waits for the spans of one trace. Everything else is ignored.</summary>
    public async Task<IReadOnlyList<OtlpSpan>> WaitForTraceAsync(string traceId, int count, CancellationToken token)
    {
        while (true)
        {
            var found = spans.Where(s => Convert.ToHexStringLower(s.TraceId.Span) == traceId).ToList();
            if (found.Count >= count) return found;
            await Task.Delay(50, token);
        }
    }

    public ValueTask DisposeAsync() => app.DisposeAsync();

    private async Task<IResult> TakeAsync(HttpRequest request)
    {
        using var body = new MemoryStream();
        await request.Body.CopyToAsync(body, request.HttpContext.RequestAborted);
        var export = ExportTraceServiceRequest.Parser.ParseFrom(body.ToArray());
        foreach (var span in export.ResourceSpans.SelectMany(r => r.ScopeSpans).SelectMany(s => s.Spans)) spans.Enqueue(span);
        return Results.Bytes(new ExportTraceServiceResponse().ToByteArray(), "application/x-protobuf");
    }
}
