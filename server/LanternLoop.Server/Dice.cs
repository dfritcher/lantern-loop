using System.Security.Cryptography;

namespace LanternLoop.Server;

public interface IDice
{
    int Roll();
}

public sealed class RandomDice : IDice
{
    public int Roll() => RandomNumberGenerator.GetInt32(1, 7);
}
