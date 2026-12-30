using System.Net;
using System.Net.Http.Json;
using LanternLoop.Core;
using LanternLoop.Server;
using Microsoft.AspNetCore.Builder;
using NUnit.Framework;

namespace LanternLoop.Tests;

/// <summary>Runs the real server on a free local port with a real database file.</summary>
public class ServerTests
{
    private string _database;
    private WebApplication _server;
    private HttpClient _http;
    private HttpGameApi _api;

    [SetUp]
    public async Task SetUp()
    {
        _database = Path.Combine(Path.GetTempPath(), $"lantern-{Guid.NewGuid():N}.db");
        await StartServerAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await StopServerAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (string suffix in new[] { "", "-wal", "-shm" }) File.Delete(_database + suffix);
    }

    [Test]
    public async Task Dropped_connection_pays_exactly_once()
    {
        var save = new MemorySave();
        var session = new GameSession(_api, save, _ => Task.CompletedTask);
        await session.StartAsync();
        _api.RepliesToDrop = 1;

        RollResult result = await session.RollAsync();
        PlayerDto onServer = await _api.GetPlayerAsync(save.PlayerId);

        Assert.That(result.replayed, Is.True, "The first attempt should have been completed by the server.");
        Assert.That(onServer.rollCount, Is.EqualTo(1));
        Assert.That(onServer.coins, Is.EqualTo(result.reward));
    }

    [Test]
    public async Task Roll_survives_a_killed_app_and_a_restarted_server()
    {
        var save = new MemorySave();
        var session = new GameSession(_api, save, _ => Task.CompletedTask);
        await session.StartAsync();
        _api.RepliesToDrop = 3;
        Assert.That(async () => await session.RollAsync(), Throws.TypeOf<ConnectionLostException>());

        await StopServerAsync();
        await StartServerAsync();
        var relaunched = new GameSession(_api, save, _ => Task.CompletedTask);
        RollResult recovered = await relaunched.StartAsync();

        Assert.That(recovered.replayed, Is.True);
        Assert.That(relaunched.Player.rollCount, Is.EqualTo(1));
        Assert.That(relaunched.Player.coins, Is.EqualTo(recovered.reward));
    }

    [Test]
    public async Task Twenty_copies_of_one_request_at_once_pay_once()
    {
        PlayerDto player = await _api.CreatePlayerAsync();
        string requestId = Guid.NewGuid().ToString("N");

        RollResult[] results = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(_ => _api.RollAsync(player.playerId, requestId)));
        PlayerDto after = await _api.GetPlayerAsync(player.playerId);

        Assert.That(results.Count(r => !r.replayed), Is.EqualTo(1));
        Assert.That(results.Select(r => r.die).Distinct().Count(), Is.EqualTo(1));
        Assert.That(after.rollCount, Is.EqualTo(1));
    }

    [Test]
    public async Task Different_rolls_at_once_are_all_counted()
    {
        PlayerDto player = await _api.CreatePlayerAsync();

        RollResult[] results = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => _api.RollAsync(player.playerId, Guid.NewGuid().ToString("N"))));
        PlayerDto after = await _api.GetPlayerAsync(player.playerId);

        Assert.That(after.rollCount, Is.EqualTo(20));
        Assert.That(after.coins, Is.EqualTo(results.Sum(r => r.reward)));
    }

    [Test]
    public async Task Two_players_can_use_the_same_request_id()
    {
        PlayerDto a = await _api.CreatePlayerAsync();
        PlayerDto b = await _api.CreatePlayerAsync();
        string requestId = Guid.NewGuid().ToString("N");

        RollResult first = await _api.RollAsync(a.playerId, requestId);
        RollResult second = await _api.RollAsync(b.playerId, requestId);

        Assert.That(first.replayed, Is.False);
        Assert.That(second.replayed, Is.False);
    }

    [Test]
    public async Task Bad_request_id_is_refused_and_unknown_player_is_not_found()
    {
        PlayerDto player = await _api.CreatePlayerAsync();
        using var bad = await _http.PostAsJsonAsync($"players/{player.playerId}/rolls", new { requestId = "nope" });
        using var missing = await _http.GetAsync("players/unknown");

        Assert.That(bad.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    private async Task StartServerAsync()
    {
        _server = GameServer.Build(["--Urls=http://127.0.0.1:0", $"--Database={_database}"]);
        await _server.StartAsync();
        _http = new HttpClient { BaseAddress = new Uri(_server.Urls.First()) };
        _api = new HttpGameApi(_http);
    }

    private async Task StopServerAsync()
    {
        _http.Dispose();
        await _server.StopAsync();
        await _server.DisposeAsync();
    }

    private sealed class MemorySave : ISaveStore
    {
        public string PlayerId { get; set; }
        public string PendingRequestId { get; set; }
    }
}
