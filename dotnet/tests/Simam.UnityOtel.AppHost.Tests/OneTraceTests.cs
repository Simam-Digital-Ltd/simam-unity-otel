using System.Net;
using System.Net.Http.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Simam.Otel;
using OtlpSpanKind = OpenTelemetry.Proto.Trace.V1.Span.Types.SpanKind;

namespace Simam.UnityOtel.AppHost.Tests;

public class OneTraceTests
{
    private const string Api = "uotel-api";

    /// <summary>
    /// The point of this repository: what the player did and what the API did about it are one trace. The client side
    /// is the package's own code, and the API's spans are read from what it really exports.
    /// </summary>
    [Fact]
    public async Task The_apis_spans_are_children_of_the_clients_spans()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(4));
        var token = timeout.Token;

        await using var collector = await TestCollector.StartAsync(token);
        await using var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Simam_UnityOtel_AppHost>(
            ["DcpPublisher:DependencyCheckTimeout=90"], token); // Seconds. The default is too short on a busy PC.
        SendTelemetryTo(collector, builder);
        await using var app = await builder.BuildAsync(token);
        await app.StartAsync(token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync(Api, token);
        using var client = app.CreateHttpClient(Api);

        var tracer = new Tracer(() => 1, samplingRatio: 1, _ => { });
        var root = tracer.StartSpan("open level");
        var getLevel = await SendAsync(client, tracer, root, HttpMethod.Get, "/api/levels/lantern-path", null, token);
        var checkpoint = await SendAsync(client, tracer, root, HttpMethod.Post,
            $"/api/sessions/{Guid.NewGuid()}/checkpoints", new { levelId = "lantern-path", checkpoint = "gate" }, token);

        var spans = await collector.WaitForTraceAsync(root.Context.TraceId.ToString(), 2, token);
        spans.ShouldAllBe(s => s.Kind == OtlpSpanKind.Server);
        spans.Select(s => (s.Name, Parent: Convert.ToHexStringLower(s.ParentSpanId.Span))).ShouldBe(
        [
            ("GET /api/levels/{id}", getLevel.SpanId.ToString()),
            ("POST /api/sessions/{id:guid}/checkpoints", checkpoint.SpanId.ToString()),
        ], ignoreOrder: true);
    }

    private static async Task<TraceParent> SendAsync(HttpClient client, Tracer tracer, Span parent, HttpMethod method,
        string path, object? body, CancellationToken token)
    {
        using var span = HttpClientSpan.Start(tracer, method.Method, new Uri(client.BaseAddress!, path).ToString(), null, parent.Context);
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        request.Headers.Add(TraceParent.HeaderName, span.Context.ToString());

        using var response = await client.SendAsync(request, token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return span.Context;
    }

    // The testing builder runs without the dashboard, so the API exports to the test instead.
    private static void SendTelemetryTo(TestCollector collector, IDistributedApplicationTestingBuilder builder)
    {
        var api = (IResourceWithEnvironment)builder.Resources.Single(r => r.Name == Api);
        builder.CreateResourceBuilder(api)
            .WithEnvironment("OTEL_EXPORTER_OTLP_ENDPOINT", collector.Url)
            .WithEnvironment("OTEL_EXPORTER_OTLP_PROTOCOL", "http/protobuf")
            .WithEnvironment("OTEL_BSP_SCHEDULE_DELAY", "200");
    }
}
