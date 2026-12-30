using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;

namespace LanternLoop.Core.Tests
{
    public class GameSessionTests
    {
        private FakeServer _server;
        private MemorySave _save;

        [SetUp]
        public void SetUp()
        {
            _server = new FakeServer();
            _save = new MemorySave();
        }

        private GameSession NewSession() => new GameSession(_server, _save, _ => Task.CompletedTask);

        // The fake answers at once, so waiting here cannot block the Editor.
        private static T Finish<T>(Task<T> task) => task.GetAwaiter().GetResult();

        [Test]
        public void First_start_creates_and_remembers_a_player()
        {
            GameSession session = NewSession();
            Finish(session.StartAsync());

            Assert.That(session.Player, Is.Not.Null);
            Assert.That(_save.PlayerId, Is.EqualTo(session.Player.playerId));
        }

        [Test]
        public void Lost_reply_is_retried_with_the_same_id_and_paid_once()
        {
            GameSession session = NewSession();
            Finish(session.StartAsync());
            _server.RepliesToLose = 1;

            RollResult result = Finish(session.RollAsync());

            Assert.That(_server.RequestIds, Has.Count.EqualTo(2));
            Assert.That(_server.RequestIds[1], Is.EqualTo(_server.RequestIds[0]));
            Assert.That(result.replayed, Is.True);
            Assert.That(session.Player.coins, Is.EqualTo(FakeServer.Reward));
            Assert.That(session.HasPendingRoll, Is.False);
        }

        [Test]
        public void Killed_app_recovers_the_roll_on_next_launch()
        {
            GameSession first = NewSession();
            Finish(first.StartAsync());
            _server.RepliesToLose = 3;
            Assert.That(() => Finish(first.RollAsync()), Throws.TypeOf<ConnectionLostException>());
            Assert.That(first.HasPendingRoll, Is.True);

            GameSession relaunched = NewSession();
            RollResult recovered = Finish(relaunched.StartAsync());

            Assert.That(recovered.replayed, Is.True);
            Assert.That(relaunched.Player.coins, Is.EqualTo(FakeServer.Reward));
            Assert.That(relaunched.HasPendingRoll, Is.False);
        }

        [Test]
        public void Rolling_again_after_giving_up_finishes_the_old_roll()
        {
            GameSession session = NewSession();
            Finish(session.StartAsync());
            _server.RepliesToLose = 3;
            Assert.That(() => Finish(session.RollAsync()), Throws.TypeOf<ConnectionLostException>());

            Finish(session.RollAsync());

            Assert.That(new HashSet<string>(_server.RequestIds), Has.Count.EqualTo(1));
            Assert.That(session.Player.coins, Is.EqualTo(FakeServer.Reward));
        }

        [Test]
        public void Separate_rolls_use_separate_ids()
        {
            GameSession session = NewSession();
            Finish(session.StartAsync());

            Finish(session.RollAsync());
            Finish(session.RollAsync());

            Assert.That(_server.RequestIds[1], Is.Not.EqualTo(_server.RequestIds[0]));
            Assert.That(session.Player.coins, Is.EqualTo(FakeServer.Reward * 2));
        }

        [Test]
        public void Server_reset_starts_a_new_player_and_drops_the_old_roll()
        {
            _save.PlayerId = "gone";
            _save.PendingRequestId = "old";

            GameSession session = NewSession();
            Finish(session.StartAsync());

            Assert.That(session.Player.playerId, Is.Not.EqualTo("gone"));
            Assert.That(session.HasPendingRoll, Is.False);
        }

        [Test]
        public void Double_tap_is_refused_while_a_roll_is_in_flight()
        {
            GameSession session = NewSession();
            Finish(session.StartAsync());
            _server.Gate = new TaskCompletionSource<bool>();

            Task<RollResult> inFlight = session.RollAsync();
            Assert.That(() => Finish(session.RollAsync()), Throws.TypeOf<InvalidOperationException>());

            _server.Gate.SetResult(true);
            Assert.That(inFlight.IsCompleted, Is.True);
            Assert.That(session.Player.coins, Is.EqualTo(FakeServer.Reward));
        }

        private sealed class MemorySave : ISaveStore
        {
            public string PlayerId { get; set; }
            public string PendingRequestId { get; set; }
        }

        /// <summary>Completes the work first, then loses the reply: the hardest case for a client.</summary>
        private sealed class FakeServer : IGameApi
        {
            public const int Reward = 10;
            public readonly List<string> RequestIds = new List<string>();
            public int RepliesToLose;
            public TaskCompletionSource<bool> Gate;

            private readonly HashSet<string> _completed = new HashSet<string>();
            private string _playerId;
            private int _coins;

            public Task<PlayerDto> CreatePlayerAsync()
            {
                _playerId = Guid.NewGuid().ToString("N");
                return Task.FromResult(Snapshot());
            }

            public Task<PlayerDto> GetPlayerAsync(string playerId)
            {
                if (playerId != _playerId) throw new PlayerNotFoundException();
                return Task.FromResult(Snapshot());
            }

            public async Task<RollResult> RollAsync(string playerId, string requestId)
            {
                if (playerId != _playerId) throw new PlayerNotFoundException();
                RequestIds.Add(requestId);
                if (Gate != null) await Gate.Task;

                bool isNew = _completed.Add(requestId);
                if (isNew) _coins += Reward;

                if (RepliesToLose > 0)
                {
                    RepliesToLose--;
                    throw new ConnectionLostException("Reply lost.");
                }

                return new RollResult { requestId = requestId, reward = Reward, replayed = !isNew, player = Snapshot() };
            }

            private PlayerDto Snapshot() => new PlayerDto { playerId = _playerId, coins = _coins };
        }
    }
}
