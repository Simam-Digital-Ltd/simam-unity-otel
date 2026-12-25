using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace Simam.UnityOtel.SampleApi.Tests;

public class WebClientsTests
{
    [Theory]
    [InlineData("http://localhost:8720", true)]
    [InlineData("http://elsewhere.example", false)]
    public async Task Only_a_listed_page_may_send_a_traceparent(string origin, bool allowed)
    {
        var token = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection([new("WebClients:Origins:0", "http://localhost:8720")]);
        builder.AddWebClients();
        await using var app = builder.Build();
        app.UseCors();
        app.MapLanternGrove();
        await app.StartAsync(token);

        // What a browser asks before it lets the page send the real request.
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var question = new HttpRequestMessage(HttpMethod.Options, "/api/levels/lantern-path");
        question.Headers.Add("Origin", origin);
        question.Headers.Add("Access-Control-Request-Method", "GET");
        question.Headers.Add("Access-Control-Request-Headers", "traceparent");
        using var answer = await client.SendAsync(question, token);

        answer.Headers.Contains("Access-Control-Allow-Origin").ShouldBe(allowed);
        if (allowed) answer.Headers.GetValues("Access-Control-Allow-Headers").Single().ShouldContain("traceparent");
    }
}
