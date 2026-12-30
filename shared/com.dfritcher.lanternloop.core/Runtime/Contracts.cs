using System;

namespace LanternLoop.Core
{
    // Public camelCase fields let Unity's JsonUtility and the server share these types.

    [Serializable]
    public sealed class PlayerDto
    {
        public string playerId;
        public int position;
        public int coins;
        public int rollCount;
    }

    [Serializable]
    public sealed class RollRequest
    {
        public string requestId;
    }

    [Serializable]
    public sealed class RollResult
    {
        public string requestId;
        public int die;
        public int from;
        public int reward;

        /// <summary>True when the server had already completed this request.</summary>
        public bool replayed;

        /// <summary>The player as they were straight after this roll.</summary>
        public PlayerDto player;
    }
}
