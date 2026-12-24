using Microsoft.AspNetCore.Http.HttpResults;

namespace Simam.UnityOtel.SampleApi;

/// <summary>
/// The API behind "Lantern Grove", an invented XR training app. It keeps nothing: a session is only a random id in the
/// URL, and each answer depends on the request alone.
/// </summary>
internal static class LanternGrove
{
    private static readonly Dictionary<string, Level> Levels = new Level[]
    {
        new("lantern-path", "The Lantern Path", ["gate", "bridge", "clearing"]),
        new("moth-garden", "The Moth Garden", ["arch", "pond"]),
    }.ToDictionary(level => level.Id);

    public static void MapLanternGrove(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/levels/{id}", GetLevel);
        app.MapPost("/api/sessions/{id:guid}/checkpoints", ReachCheckpoint);
    }

    private static Results<Ok<Level>, NotFound> GetLevel(string id) =>
        Levels.TryGetValue(id, out var level) ? TypedResults.Ok(level) : TypedResults.NotFound();

    private static Results<Ok<Progress>, ProblemHttpResult> ReachCheckpoint(Guid id, CheckpointReached request)
    {
        if (request.LevelId is null || !Levels.TryGetValue(request.LevelId, out var level))
            return TypedResults.Problem("There is no level with that id.", statusCode: StatusCodes.Status400BadRequest);

        var index = level.Checkpoints.IndexOf(request.Checkpoint!);
        if (index < 0)
            return TypedResults.Problem("That level has no such checkpoint.", statusCode: StatusCodes.Status400BadRequest);

        return TypedResults.Ok(new Progress(id, level.Checkpoints[index], level.Checkpoints.ElementAtOrDefault(index + 1)));
    }
}

/// <summary>A level, with its checkpoints in the order they are reached.</summary>
internal sealed record Level(string Id, string Title, IList<string> Checkpoints);

internal sealed record CheckpointReached(string? LevelId, string? Checkpoint);

/// <summary>The checkpoint just reached and the next one, which is null after the last.</summary>
internal sealed record Progress(Guid SessionId, string Reached, string? Next);
