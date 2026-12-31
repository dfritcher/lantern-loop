using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LanternLoop.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanternLoop.Client
{
    /// <summary>Shows the session. Rules, retries and recovery live in LanternLoop.Core.</summary>
    [RequireComponent(typeof(PanelRenderer))]
    public sealed class GameScreen : MonoBehaviour
    {
        [SerializeField] private string serverUrl = "http://localhost:5080";

        private readonly List<VisualElement> _spaces = new List<VisualElement>();
        private UnityGameApi _api;
        private GameSession _session;
        private Label _coins;
        private Label _rolls;
        private Label _message;
        private Button _roll;
        private Toggle _drop;
        private PanelRenderer _panel;
        private int _uiVersion;
        private bool _started;

        private void Awake()
        {
            _api = new UnityGameApi(serverUrl);
            _session = new GameSession(_api, new PlayerPrefsSave(), WaitBeforeRetryAsync);
            _panel = GetComponent<PanelRenderer>();
            _panel.RegisterUIReloadCallback(OnUIReload);
        }

        private void OnDestroy() => _panel.UnregisterUIReloadCallback(OnUIReload);

        // Unity calls this when the UI is ready, and again if the UXML is reloaded.
        private async void OnUIReload(PanelRenderer panel, VisualElement root, int version)
        {
            if (version == _uiVersion) return;
            _uiVersion = version;

            _coins = root.Q<Label>("coins");
            _rolls = root.Q<Label>("rolls");
            _message = root.Q<Label>("message");
            _roll = root.Q<Button>("roll");
            _drop = root.Q<Toggle>("dropConnection");
            BuildBoard(root.Q<VisualElement>("board"));
            _roll.clicked += OnRollClicked;
            Refresh();

            if (_started) return;
            _started = true;
            await RunAsync("Connecting...", ConnectAsync);
        }

        private async void OnRollClicked()
        {
            if (_session.Player == null)
            {
                await RunAsync("Connecting...", ConnectAsync);
                return;
            }

            await RunAsync("Rolling...", async () =>
            {
                _api.DropNextReply = _drop.value;
                _drop.value = false;
                RollResult result = await _session.RollAsync();
                return result.replayed
                    ? $"The connection dropped after the server finished this roll. Paid once: +{result.reward}."
                    : $"You rolled {result.die} and earned {result.reward}.";
            });
        }

        private async Task<string> ConnectAsync()
        {
            RollResult recovered = await _session.StartAsync();
            return recovered == null
                ? "Ready to roll."
                : $"Finished your interrupted roll: +{recovered.reward}.";
        }

        private async Task RunAsync(string busyText, Func<Task<string>> action)
        {
            _roll.SetEnabled(false);
            _message.text = busyText;
            string message;
            try
            {
                message = await action();
            }
            catch (ConnectionLostException)
            {
                message = _session.HasPendingRoll
                    ? "Can't reach the server. Your roll is saved."
                    : "Can't reach the server.";
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                message = "Something went wrong. See the log.";
            }

            if (this == null) return; // The scene closed while we were waiting.
            _message.text = message;
            _roll.SetEnabled(true);
            Refresh();
        }

        private void Refresh()
        {
            PlayerDto player = _session.Player;
            _roll.text = player == null ? "Reconnect" : _session.HasPendingRoll ? "Finish roll" : "Roll";
            if (player == null) return;

            _coins.text = $"{player.coins} coins";
            _rolls.text = $"Rolls: {player.rollCount}";
            for (int i = 0; i < _spaces.Count; i++)
                _spaces[i].EnableInClassList("space--current", i == player.position);
        }

        private async Task WaitBeforeRetryAsync(int attempt)
        {
            _message.text = "Connection lost. Asking about the same roll again...";
            await Awaitable.WaitForSecondsAsync(attempt);
        }

        // Twenty spaces fit exactly around the edge of a 6 x 6 grid, clockwise from the top left.
        private void BuildBoard(VisualElement board)
        {
            const int size = 6;
            board.Clear();
            _spaces.Clear();
            var ordered = new VisualElement[Board.SpaceCount];

            for (int row = 0; row < size; row++)
            {
                var line = new VisualElement();
                line.AddToClassList("board-row");
                board.Add(line);
                for (int column = 0; column < size; column++)
                {
                    var cell = new VisualElement();
                    cell.AddToClassList("cell");
                    line.Add(cell);

                    int space = SpaceAt(row, column, size);
                    if (space < 0) continue;
                    cell.AddToClassList("space");
                    cell.Add(new Label(space == 0 ? "Start" : Board.RewardAt(space).ToString()));
                    ordered[space] = cell;
                }
            }
            _spaces.AddRange(ordered);
        }

        private static int SpaceAt(int row, int column, int size)
        {
            int last = size - 1;
            if (row == 0) return column;
            if (column == last) return last + row;
            if (row == last) return last * 3 - column;
            if (column == 0) return last * 4 - row;
            return -1;
        }
    }
}
