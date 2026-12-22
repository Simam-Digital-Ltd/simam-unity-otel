using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class HttpClientSpanTests
{
    private readonly List<SpanData> _ended = [];

    [Fact]
    public void Follows_the_http_client_conventions()
    {
        var span = Run("GET", "https://api.example.test/levels/7", 200, template: "/levels/{id}");

        span.Name.ShouldBe("GET /levels/{id}");
        span.Kind.ShouldBe(SpanKind.Client);
        span.Status.ShouldBe(SpanStatus.Unset);
        Attributes(span).ShouldBe(new Dictionary<string, string>
        {
            ["http.request.method"] = "GET",
            ["url.template"] = "/levels/{id}",
            ["url.full"] = "https://api.example.test/levels/7",
            ["server.address"] = "api.example.test",
            ["server.port"] = "443",
            ["http.response.status_code"] = "200",
        }, ignoreOrder: true);
    }

    [Fact]
    public void Never_puts_the_path_in_the_name() =>
        Run("GET", "https://api.example.test/players/ada", 200).Name.ShouldBe("GET");

    [Fact]
    public void Never_sends_credentials_query_or_fragment()
    {
        var span = Run("GET", "http://ada:secret@api.example.test:5720/levels?player=ada#token", 200);

        Attributes(span)["url.full"].ShouldBe("http://api.example.test:5720/levels");
        Attributes(span)["server.port"].ShouldBe("5720");
        Attributes(span).Values.ShouldAllBe(v => !v.Contains("ada") && !v.Contains("secret") && !v.Contains("token"));
    }

    [Theory]
    [InlineData("file:///C:/Users/ada/game/data.json")]
    [InlineData("jar:file:///data/app/com.example.game/base.apk!/assets/data.json")]
    [InlineData("/api/levels?player=ada")]
    [InlineData("not a url")]
    [InlineData(null)]
    public void Leaves_out_urls_that_are_not_http(string? url)
    {
        // A local file path can hold the player's user name.
        var attributes = Attributes(Run("GET", url, 200));

        attributes.ShouldNotContainKey("url.full");
        attributes.ShouldNotContainKey("server.address");
    }

    [Theory]
    [InlineData(404)]
    [InlineData(503)]
    public void Client_and_server_errors_mark_the_span(int status)
    {
        var span = Run("GET", "https://api.example.test/", status);

        span.Status.ShouldBe(SpanStatus.Error);
        span.StatusMessage.ShouldBeNull();
        Attributes(span)["error.type"].ShouldBe(status.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void A_request_without_a_response_has_an_error_type_and_no_status_code()
    {
        var span = Run("GET", "https://api.example.test/", 0, HttpOutcome.Timeout);

        span.Status.ShouldBe(SpanStatus.Error);
        Attributes(span)["error.type"].ShouldBe("timeout");
        Attributes(span).ShouldNotContainKey("http.response.status_code");
    }

    [Fact]
    public void A_request_the_game_cancelled_is_not_an_error()
    {
        var span = Run("GET", "https://api.example.test/", 0, HttpOutcome.Cancelled);

        span.Status.ShouldBe(SpanStatus.Unset);
        Attributes(span).ShouldNotContainKey("error.type");
    }

    [Fact]
    public void An_unknown_method_becomes_other()
    {
        var span = Run("LANTERN", "https://api.example.test/", 200, template: "/x");

        span.Name.ShouldBe("HTTP /x");
        Attributes(span)["http.request.method"].ShouldBe("_OTHER");
        Attributes(span)["http.request.method_original"].ShouldBe("LANTERN");
    }

    private SpanData Run(string method, string? url, int status, HttpOutcome outcome = HttpOutcome.Completed, string? template = null)
    {
        var tracer = new Tracer(() => 1, 1, _ended.Add);
        var span = HttpClientSpan.Start(tracer, method, url, template, default);
        HttpClientSpan.End(span, status, outcome);
        return _ended.ShouldHaveSingleItem();
    }

    private static Dictionary<string, string> Attributes(SpanData span) =>
        span.Attributes.ToDictionary(a => a.Key, a => a.Value.ToString()!);
}
