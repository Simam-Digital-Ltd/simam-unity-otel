using System.Diagnostics;
using Simam.UnityOtel.SampleApi;

namespace Simam.UnityOtel.SampleApi.Tests;

public class TraceEchoTests
{
    [Fact]
    public void Continues_the_trace_from_an_incoming_traceparent()
    {
        const string traceparent = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01";
        using var activity = new Activity("GET /api/ping").SetParentId(traceparent).Start();

        var echo = TraceEcho.From(activity);

        echo.TraceId.ShouldBe("4bf92f3577b34da6a3ce929d0e0e4736");
        echo.SpanId.ShouldNotBe("00f067aa0ba902b7");
    }
}
