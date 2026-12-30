using System;
using System.Threading.Tasks;

namespace LanternLoop.Core
{
    public interface IGameApi
    {
        Task<PlayerDto> CreatePlayerAsync();
        Task<PlayerDto> GetPlayerAsync(string playerId);
        Task<RollResult> RollAsync(string playerId, string requestId);
    }

    /// <summary>No usable answer arrived. The server may or may not have done the work.</summary>
    public sealed class ConnectionLostException : Exception
    {
        public ConnectionLostException(string message, Exception inner = null) : base(message, inner) { }
    }

    /// <summary>The server does not know this player, for example after a demo reset.</summary>
    public sealed class PlayerNotFoundException : Exception
    {
        public PlayerNotFoundException() : base("The server does not know this player.") { }
    }
}
