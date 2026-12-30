using System;

namespace LanternLoop.Core
{
    /// <summary>The rules of the board. No Unity, network or random code belongs here.</summary>
    public static class Board
    {
        public const int StartBonus = 50;

        // Coins paid for landing on each space. Space 0 is the start.
        private static readonly int[] Rewards =
        {
            0, 10, 15, 10, 20, 0, 25, 10, 15, 30,
            0, 20, 10, 25, 15, 0, 30, 10, 20, 40
        };

        public static int SpaceCount => Rewards.Length;

        public static int RewardAt(int space)
        {
            if (space < 0 || space >= SpaceCount) throw new ArgumentOutOfRangeException(nameof(space));
            return Rewards[space];
        }

        public static Move Resolve(int from, int die)
        {
            if (from < 0 || from >= SpaceCount) throw new ArgumentOutOfRangeException(nameof(from));
            if (die < 1 || die > 6) throw new ArgumentOutOfRangeException(nameof(die));

            int distance = from + die;
            int to = distance % SpaceCount;
            bool reachedStart = distance >= SpaceCount;
            int reward = Rewards[to] + (reachedStart ? StartBonus : 0);
            return new Move(from, to, reward);
        }
    }

    public readonly struct Move
    {
        public readonly int From;
        public readonly int To;
        public readonly int Reward;

        public Move(int from, int to, int reward)
        {
            From = from;
            To = to;
            Reward = reward;
        }
    }
}
