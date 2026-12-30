using LanternLoop.Core;

namespace LanternLoop.Server;

public static class GameServer
{
    /// <summary>Asks the server to finish the roll and then drop the connection. For demos and tests.</summary>
    public const string FaultHeader = "X-Demo-Fault";
    public const string DropReply = "drop-reply";

    public static WebApplication Build(string[] args, IDice? dice = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        string database = builder.Configuration["Database"] ?? "lantern-loop.db";
        bool allowFaults = builder.Configuration.GetValue("AllowDemoFaults", true);

        builder.Services.AddSingleton(new GameStore(database, dice ?? new RandomDice()));
        builder.Services.ConfigureHttpJsonOptions(json => json.SerializerOptions.IncludeFields = true);
        // Lets a browser build hosted on another site, such as GitHub Pages, call this server.
        builder.Services.AddCors(cors => cors.AddDefaultPolicy(policy =>
            policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

        var app = builder.Build();
        app.UseCors();

        app.MapGet("/health", () => Results.Text("ok"));

        app.MapPost("/players", (GameStore store) => Results.Ok(store.CreatePlayer()));

        app.MapGet("/players/{playerId}", (string playerId, GameStore store) =>
            store.FindPlayer(playerId) is { } player ? Results.Ok(player) : Results.NotFound());

        app.MapPost("/players/{playerId}/rolls",
            (string playerId, RollRequest request, HttpContext http, GameStore store, ILoggerFactory logs) =>
        {
            if (!Guid.TryParseExact(request.requestId, "N", out _))
                return Results.BadRequest("requestId must be a GUID with no dashes.");

            var result = store.Roll(playerId, request.requestId);
            if (result is null) return Results.NotFound();

            logs.CreateLogger("LanternLoop.Rolls").LogInformation(
                "Roll {RequestId} die {Die} reward {Reward} replayed {Replayed}",
                result.requestId, result.die, result.reward, result.replayed);

            if (allowFaults && http.Request.Headers[FaultHeader] == DropReply)
            {
                http.Abort();
                return Results.Empty;
            }

            return Results.Ok(result);
        });

        return app;
    }
}
