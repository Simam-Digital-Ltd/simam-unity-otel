using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Simam.UnityOtel.SampleApi.Tests;

/// <summary>Calls the endpoints over real HTTP, on a port the system picks.</summary>
public sealed class LanternGroveTests : IAsyncLifetime
{
    private const string Checkpoints = "/api/sessions/7b0c7a52-3f0e-4a57-9f0c-2f4f1d1f6a10/checkpoints";

    private readonly HttpClient client = new();
    private WebApplication? app;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        app = builder.Build();
        app.MapLanternGrove();
        await app.StartAsync(Token);
        client.BaseAddress = new Uri(app.Urls.Single());
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        if (app is not null) await app.DisposeAsync();
    }

    [Fact]
    public async Task Gets_a_level_with_its_checkpoints_in_order()
    {
        var level = await client.GetFromJsonAsync<JsonElement>("/api/levels/lantern-path", Token);

        level.GetProperty("id").GetString().ShouldBe("lantern-path");
        level.GetProperty("title").GetString().ShouldBe("The Lantern Path");
        level.GetProperty("checkpoints").EnumerateArray().Select(c => c.GetString())
            .ShouldBe(["gate", "bridge", "clearing"]);
    }

    [Fact]
    public async Task An_unknown_level_is_not_found()
    {
        var response = await client.GetAsync("/api/levels/nowhere", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("gate", "bridge")]
    [InlineData("clearing", null)]
    public async Task Reaching_a_checkpoint_answers_with_the_next_one(string reached, string? next)
    {
        var response = await PostAsync(Checkpoints, "lantern-path", reached);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var progress = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        progress.GetProperty("reached").GetString().ShouldBe(reached);
        progress.GetProperty("next").GetString().ShouldBe(next);
    }

    [Theory]
    [InlineData("nowhere", "gate")]
    [InlineData("lantern-path", "moon")]
    [InlineData(null, null)]
    public async Task A_checkpoint_that_does_not_exist_is_refused(string? levelId, string? checkpoint)
    {
        var response = await PostAsync(Checkpoints, levelId, checkpoint);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_session_id_must_be_a_random_id_and_not_a_name()
    {
        var response = await PostAsync("/api/sessions/robin/checkpoints", "lantern-path", "gate");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private Task<HttpResponseMessage> PostAsync(string path, string? levelId, string? checkpoint) =>
        client.PostAsJsonAsync(new Uri(path, UriKind.Relative), new { levelId, checkpoint }, Token);
}
