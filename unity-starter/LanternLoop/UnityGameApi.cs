using System;
using System.Text;
using System.Threading.Tasks;
using LanternLoop.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace LanternLoop.Client
{
    /// <summary>Talks to the server with UnityWebRequest, which also works in browser builds.</summary>
    public sealed class UnityGameApi : IGameApi
    {
        private const int TimeoutSeconds = 10;
        private readonly string _baseUrl;

        public UnityGameApi(string baseUrl) => _baseUrl = baseUrl.TrimEnd('/');

        /// <summary>Demo only: the server finishes the next roll, then drops the connection.</summary>
        public bool DropNextReply { get; set; }

        public Task<PlayerDto> CreatePlayerAsync() => SendAsync<PlayerDto>("POST", "/players");

        public Task<PlayerDto> GetPlayerAsync(string playerId) => SendAsync<PlayerDto>("GET", "/players/" + playerId);

        public Task<RollResult> RollAsync(string playerId, string requestId)
        {
            bool drop = DropNextReply;
            DropNextReply = false;
            string body = JsonUtility.ToJson(new RollRequest { requestId = requestId });
            return SendAsync<RollResult>("POST", "/players/" + playerId + "/rolls", body, drop);
        }

        private async Task<T> SendAsync<T>(string method, string path, string body = null, bool drop = false)
        {
            using (var request = new UnityWebRequest(_baseUrl + path, method))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = TimeoutSeconds;
                if (body != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                if (drop) request.SetRequestHeader("X-Demo-Fault", "drop-reply");

                await request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                    return JsonUtility.FromJson<T>(request.downloadHandler.text);
                if (request.responseCode == 404) throw new PlayerNotFoundException();
                // A 5xx can come from a host's proxy after the server did the work, so it counts as "unknown".
                if (request.responseCode == 0 || request.responseCode >= 500 || request.responseCode == 200)
                    throw new ConnectionLostException(request.error);
                throw new InvalidOperationException("Server refused the request: " + request.responseCode);
            }
        }
    }
}
