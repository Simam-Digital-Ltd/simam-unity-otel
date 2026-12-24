using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class OtlpEndpointTests
{
    [Theory]
    [InlineData("http://localhost:18720", "http://localhost:18720/v1/traces")]
    [InlineData("http://localhost:18720/", "http://localhost:18720/v1/traces")]
    [InlineData("https://collector.example.test/otlp", "https://collector.example.test/otlp/v1/traces")]
    [InlineData(" http://localhost:18720/v1/traces ", "http://localhost:18720/v1/traces")]
    public void Adds_the_traces_path(string endpoint, string expected) => OtlpEndpoint.Traces(endpoint).ShouldBe(expected);

    [Theory]
    [InlineData("http://localhost:18720/", "http://localhost:18720/v1/metrics")]
    [InlineData("https://collector.example.test/otlp/v1/traces", "https://collector.example.test/otlp/v1/metrics")]
    public void Adds_the_metrics_path(string endpoint, string expected) => OtlpEndpoint.Metrics(endpoint).ShouldBe(expected);

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("localhost:18720")]
    [InlineData("ftp://localhost")]
    public void Refuses_anything_but_http(string? endpoint) =>
        Should.Throw<ArgumentException>(() => OtlpEndpoint.Traces(endpoint));
}
