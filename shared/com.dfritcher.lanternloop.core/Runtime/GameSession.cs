using System;
using System.Threading.Tasks;

namespace LanternLoop.Core
{
    /// <summary>
    /// Client side of the promise: a roll is paid exactly once.
    /// The request ID is saved before sending and cleared only after a result arrives,
    /// so every retry, even after the app is killed, asks about the same roll.
    /// </summary>
    public sealed class GameSession
    {
        private readonly IGameApi _api;
        private readonly ISaveStore _save;
        private readonly Func<int, Task> _waitBeforeRetry;
        private readonly int _maxAttempts;
        private bool _busy;

        public GameSession(IGameApi api, ISaveStore save, Func<int, Task> waitBeforeRetry, int maxAttempts = 3)
        {
            if (maxAttempts < 1) throw new ArgumentOutOfRangeException(nameof(maxAttempts));
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _waitBeforeRetry = waitBeforeRetry ?? throw new ArgumentNullException(nameof(waitBeforeRetry));
            _maxAttempts = maxAttempts;
        }

        public PlayerDto Player { get; private set; }

        public bool HasPendingRoll => !string.IsNullOrEmpty(_save.PendingRequestId);

        /// <summary>
        /// Loads the player, finishing any interrupted roll first.
        /// Returns that roll's result, or null if nothing was waiting.
        /// </summary>
        public Task<RollResult> StartAsync() => RunAsync(async () =>
        {
            if (string.IsNullOrEmpty(_save.PlayerId))
            {
                await CreatePlayerAsync();
                return null;
            }

            try
            {
                RollResult recovered = HasPendingRoll ? await SendPendingRollAsync() : null;
                Player = await WithRetriesAsync(() => _api.GetPlayerAsync(_save.PlayerId));
                return recovered;
            }
            catch (PlayerNotFoundException)
            {
                _save.PendingRequestId = null;
                await CreatePlayerAsync();
                return null;
            }
        });

        /// <summary>Rolls, or finishes the interrupted roll if there is one.</summary>
        public Task<RollResult> RollAsync() => RunAsync(async () =>
        {
            if (Player == null) throw new InvalidOperationException("Call StartAsync first.");
            if (!HasPendingRoll) _save.PendingRequestId = Guid.NewGuid().ToString("N");
            return await SendPendingRollAsync();
        });

        private async Task CreatePlayerAsync()
        {
            Player = await WithRetriesAsync(_api.CreatePlayerAsync);
            _save.PlayerId = Player.playerId;
        }

        private async Task<RollResult> SendPendingRollAsync()
        {
            string requestId = _save.PendingRequestId;
            RollResult result = await WithRetriesAsync(() => _api.RollAsync(_save.PlayerId, requestId));
            Player = result.player;
            _save.PendingRequestId = null;
            return result;
        }

        private async Task<T> WithRetriesAsync<T>(Func<Task<T>> send)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return await send();
                }
                catch (ConnectionLostException) when (attempt < _maxAttempts)
                {
                    await _waitBeforeRetry(attempt);
                }
            }
        }

        // A double tap must not start a second request while one is in flight.
        private async Task<RollResult> RunAsync(Func<Task<RollResult>> action)
        {
            if (_busy) throw new InvalidOperationException("A request is already in progress.");
            _busy = true;
            try
            {
                return await action();
            }
            finally
            {
                _busy = false;
            }
        }
    }
}
