using LanternLoop.Core;
using Microsoft.Data.Sqlite;

namespace LanternLoop.Server;

/// <summary>
/// Server side of the promise. The roll and the player's new balance commit together,
/// and (player_id, request_id) is unique, so one request can only ever pay once.
/// </summary>
public sealed class GameStore
{
    private readonly string _connectionString;
    private readonly IDice _dice;

    public GameStore(string databasePath, IDice dice)
    {
        _dice = dice;
        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath }.ToString();

        using var db = Open();
        Execute(db, null, """
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS players (
                player_id  TEXT PRIMARY KEY,
                position   INTEGER NOT NULL DEFAULT 0,
                coins      INTEGER NOT NULL DEFAULT 0,
                roll_count INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS rolls (
                player_id     TEXT NOT NULL REFERENCES players(player_id),
                request_id    TEXT NOT NULL,
                die           INTEGER NOT NULL,
                from_position INTEGER NOT NULL,
                to_position   INTEGER NOT NULL,
                reward        INTEGER NOT NULL,
                coins_after   INTEGER NOT NULL,
                roll_number   INTEGER NOT NULL,
                created_utc   TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                PRIMARY KEY (player_id, request_id)
            );
            """);
    }

    public PlayerDto CreatePlayer()
    {
        var player = new PlayerDto { playerId = Guid.NewGuid().ToString("N") };
        using var db = Open();
        Execute(db, null, "INSERT INTO players (player_id) VALUES ($player)", ("$player", player.playerId));
        return player;
    }

    public PlayerDto? FindPlayer(string playerId)
    {
        using var db = Open();
        return FindPlayer(db, null, playerId);
    }

    /// <summary>Returns null when the player does not exist.</summary>
    public RollResult? Roll(string playerId, string requestId)
    {
        using var db = Open();

        // Take the write lock before reading, so two copies of one request cannot both see "not done yet".
        using var transaction = db.BeginTransaction(deferred: false);

        var player = FindPlayer(db, transaction, playerId);
        if (player is null) return null;

        var earlier = FindRoll(db, transaction, playerId, requestId);
        if (earlier is not null) return earlier;

        int die = _dice.Roll();
        Move move = Board.Resolve(player.position, die);
        player.position = move.To;
        player.coins += move.Reward;
        player.rollCount++;

        Execute(db, transaction, """
            INSERT INTO rolls (player_id, request_id, die, from_position, to_position, reward, coins_after, roll_number)
            VALUES ($player, $request, $die, $from, $to, $reward, $coins, $number)
            """,
            ("$player", playerId), ("$request", requestId), ("$die", die), ("$from", move.From),
            ("$to", move.To), ("$reward", move.Reward), ("$coins", player.coins), ("$number", player.rollCount));

        Execute(db, transaction, """
            UPDATE players SET position = $to, coins = $coins, roll_count = $number WHERE player_id = $player
            """,
            ("$player", playerId), ("$to", move.To), ("$coins", player.coins), ("$number", player.rollCount));

        transaction.Commit();

        return new RollResult
        {
            requestId = requestId, die = die, from = move.From, reward = move.Reward, replayed = false, player = player
        };
    }

    private static PlayerDto? FindPlayer(SqliteConnection db, SqliteTransaction? transaction, string playerId)
    {
        using var command = Command(db, transaction,
            "SELECT position, coins, roll_count FROM players WHERE player_id = $player", ("$player", playerId));
        using var row = command.ExecuteReader();
        if (!row.Read()) return null;

        return new PlayerDto
        {
            playerId = playerId, position = row.GetInt32(0), coins = row.GetInt32(1), rollCount = row.GetInt32(2)
        };
    }

    private static RollResult? FindRoll(SqliteConnection db, SqliteTransaction transaction, string playerId, string requestId)
    {
        using var command = Command(db, transaction, """
            SELECT die, from_position, to_position, reward, coins_after, roll_number
            FROM rolls WHERE player_id = $player AND request_id = $request
            """, ("$player", playerId), ("$request", requestId));
        using var row = command.ExecuteReader();
        if (!row.Read()) return null;

        return new RollResult
        {
            requestId = requestId,
            die = row.GetInt32(0),
            from = row.GetInt32(1),
            reward = row.GetInt32(3),
            replayed = true,
            player = new PlayerDto
            {
                playerId = playerId, position = row.GetInt32(2), coins = row.GetInt32(4), rollCount = row.GetInt32(5)
            }
        };
    }

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(_connectionString);
        db.Open();
        return db;
    }

    private static void Execute(SqliteConnection db, SqliteTransaction? transaction, string sql,
        params (string Name, object Value)[] values)
    {
        using var command = Command(db, transaction, sql, values);
        command.ExecuteNonQuery();
    }

    private static SqliteCommand Command(SqliteConnection db, SqliteTransaction? transaction, string sql,
        params (string Name, object Value)[] values)
    {
        var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value);
        return command;
    }
}
