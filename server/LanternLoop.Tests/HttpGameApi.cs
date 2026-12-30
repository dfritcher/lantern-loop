using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LanternLoop.Core;
using LanternLoop.Server;

namespace LanternLoop.Tests;

/// <summary>A plain .NET client, so the real GameSession can be tested against the real server.</summary>
public sealed class HttpGameApi(HttpClient http) : IGameApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { IncludeFields = true };

    public int RepliesToDrop;

    public Task<PlayerDto> CreatePlayerAsync() => SendAsync<PlayerDto>(HttpMethod.Post, "players");

    public Task<PlayerDto> GetPlayerAsync(string playerId) => SendAsync<PlayerDto>(HttpMethod.Get, $"players/{playerId}");

    public Task<RollResult> RollAsync(string playerId, string requestId)
    {
        bool drop = RepliesToDrop > 0;
        if (drop) RepliesToDrop--;
        return SendAsync<RollResult>(HttpMethod.Post, $"players/{playerId}/rolls",
            new RollRequest { requestId = requestId }, drop);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object body = null, bool drop = false)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body, options: Json);
        if (drop) request.Headers.Add(GameServer.FaultHeader, GameServer.DropReply);

        try
        {
            using var response = await http.SendAsync(request);
            if (response.StatusCode == HttpStatusCode.NotFound) throw new PlayerNotFoundException();
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>(Json);
        }
        catch (HttpRequestException error)
        {
            throw new ConnectionLostException("No reply from the server.", error);
        }
    }
}
