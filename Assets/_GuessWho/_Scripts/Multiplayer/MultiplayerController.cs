using System;
using System.Collections.Generic;
using System.Threading;
using Colyseus;
using Colyseus.Schema;
using Cysharp.Threading.Tasks;
using MessagePipe;
using Unity.Properties;
using UnityEngine;
using VContainer.Unity;

namespace GuessWho
{
    public class MultiplayerController : IInitializable, IDisposable
    {
        public Action<bool, bool> OnPlayerSetReady; // (isLocalPlayer, isReady)
        public Action<string> OnPhaseChanged;
        public Action<byte> OnCountdownChanged;
        public Action<bool, string, string> OnChatMessageReceived; // (isLocalPlayer, messageType, message)
        public Action<string> OnTurnChanged;
        public Action<string> OnTurnStageChanged;
        public Action<byte> OnTurnTimerChanged;
        public Action<bool, int> OnSecretCardChanged; // (isLocalPlayer, cardId); the opponent's card arrives only when the game is finished
        public Action<bool, bool> OnRematchChanged; // (isLocalPlayer, wantsRematch)
        public Action OnOpponentLeft;
        public Action<bool> OnOpponentConnectionChanged; // (isConnected)
        public Action OnConnectionDropped;   // our socket dropped; the SDK is reconnecting
        public Action OnConnectionRestored;
        public Action OnConnectionLost;      // could not reconnect, or the server closed the room

        private const string ServerUrl = "ws://localhost:2567";

        [CreateProperty]
        public string PlayerUsername { get; private set; }
        [CreateProperty]
        public string OpponentUsername { get; private set; }

        private Client _client;
        private Room<GuessWhoState> _room;
        private CancellationTokenSource _cts;
        private bool _isLeaving;
        private IDisposable _subscription;

        private readonly ISubscriber<ActiveCardsCountChangedEvent> _activeCardsCountChangedSubscriber;
        private readonly IPublisher<OpponentCardsChangedEvent> _opponentCardsPublisher;

        public MultiplayerController(
            ISubscriber<ActiveCardsCountChangedEvent> activeCardsCountChangedSubscriber,
            IPublisher<OpponentCardsChangedEvent> opponentCardsPublisher)
        {
            _activeCardsCountChangedSubscriber = activeCardsCountChangedSubscriber;
            _opponentCardsPublisher = opponentCardsPublisher;
        }

        [CreateProperty]
        public string RoomId => _room?.RoomId;
        public bool IsPlayerTurn => _room?.State?.currentTurn == _room?.SessionId;
        public bool IsLocalWinner => _room?.State?.winner == _room?.SessionId;
        public string FinishReason => _room?.State?.finishReason;
        public int GuessedCardId => _room?.State?.guessedCardId ?? -1;
        public bool HasOpponent => _room?.State?.players?.Count == 2;
        public string Phase => _room?.State?.phase;
        public string TurnStage => _room?.State?.turnStage;

        // The opponent's value is meaningful only once the game is finished (the server hides it before that).
        public int GetSecretCardId(bool localPlayer)
        {
            if (_room?.State?.players == null) return -1;

            foreach (var pair in _room.State.players)
            {
                if ((pair.Key == _room.SessionId) == localPlayer)
                    return pair.Value.secretCardId;
            }
            return -1;
        }

        public void Initialize()
        {
            _cts = new CancellationTokenSource();
            _subscription = _activeCardsCountChangedSubscriber.Subscribe(ActiveCardsCountChangedHandler);
        }

        public void Dispose()
        {
            _subscription?.Dispose();
            _cts?.Cancel();
            _cts?.Dispose();
            _room?.Leave();
        }

        public async UniTask<bool> CreateRoomAsync()
        {
            _client = new Client(ServerUrl);
            try
            {
                var options = new Dictionary<string, object>
                {
                    { "username", $"Player_{UnityEngine.Random.Range(100, 999)}" }
                };

                _room = await _client.Create<GuessWhoState>("guess_who", options)
                    .AsUniTask()
                    .AttachExternalCancellation(_cts.Token);

                Debug.Log($"Created room: {_room.RoomId}");

                SetupStateHandlers();

                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"Room creation error: {e.Message}");

                return false;
            }
        }

        public async UniTask<bool> JoinRoomAsync(string roomId)
        {
            _client = new Client(ServerUrl);
            try
            {
                var options = new Dictionary<string, object>
                {
                    { "username", $"Player_{UnityEngine.Random.Range(100, 999)}" }
                };

                _room = await _client.JoinById<GuessWhoState>(roomId, options)
                    .AsUniTask()
                    .AttachExternalCancellation(_cts.Token);

                Debug.Log($"Joined room: {_room.RoomId}");

                SetupStateHandlers();

                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"Join room error: {e.Message}");

                return false;
            }
        }

        public void SendSelectCharacter(int cardId) => _room.Send("select_character", new { cardId });

        public void SendReadyStatus() => _room.Send("toggle_ready", new { });

        public void SendQuestion(string message) => _room.Send("send_question", new { text = message });

        public void SendAnswer(string answer) => _room.Send("send_answer", new { answer });

        public void SendGuess(int cardId) => _room.Send("make_guess", new { cardId });

        public void SendToggleRematch() => _room.Send("toggle_rematch", new { });

        public void SendEndTurn() => _room.Send("end_turn", new { });

        public async UniTask LeaveRoomAsync()
        {
            if (_room == null) return;

            var room = _room;
            _room = null;
            _isLeaving = true;
            try
            {
                await room.Leave().AsUniTask();
            }
            finally
            {
                _isLeaving = false;
                OpponentUsername = null;
            }
        }

        private void SetupStateHandlers()
        {
            var callbacks = Callbacks.Get(_room);
            var room = _room;

            room.OnDrop += _ => OnConnectionDropped?.Invoke();
            room.OnReconnect += () => OnConnectionRestored?.Invoke();
            room.OnLeave += code =>
            {
                // Our own Leave() closes with CONSENTED; anything else means the connection is gone for good.
                if (_isLeaving || code == (int)CloseCode.CONSENTED) return;

                Debug.LogWarning($"Connection to the room lost (code {code})");
                if (_room == room) _room = null;
                OnConnectionLost?.Invoke();
            };

            callbacks.OnAdd(state => state.players, (sessionId, player) =>
            {
                Debug.Log($"Player joined: {sessionId} ({player.username})");

                if (sessionId == _room.SessionId)
                    PlayerUsername = player.username;
                else
                    OpponentUsername = player.username;

                callbacks.Listen(player, p => p.cardsActive, (current, previous) =>
                {
                    if (sessionId != _room.SessionId)
                        _opponentCardsPublisher.Publish(new OpponentCardsChangedEvent { ActiveCardsCount = current });
                });

                callbacks.Listen(player, p => p.isReady, (current, previous) =>
                {
                    OnPlayerSetReady?.Invoke(sessionId == _room.SessionId, current);
                });

                callbacks.Listen(player, p => p.secretCardId, (current, previous) =>
                {
                    OnSecretCardChanged?.Invoke(sessionId == _room.SessionId, current);
                });

                callbacks.Listen(player, p => p.wantsRematch, (current, previous) =>
                {
                    OnRematchChanged?.Invoke(sessionId == _room.SessionId, current);
                });

                callbacks.Listen(player, p => p.connected, (current, previous) =>
                {
                    if (sessionId != _room.SessionId)
                        OnOpponentConnectionChanged?.Invoke(current);
                });
            });

            callbacks.OnRemove(state => state.players, (sessionId, player) =>
            {
                Debug.Log($"Player left: {sessionId}");

                if (sessionId != _room?.SessionId)
                {
                    OpponentUsername = null;
                    OnOpponentLeft?.Invoke();
                }
            });

            callbacks.Listen(state => state.currentTurn, (current, previous) =>
            {
                Debug.Log($"Turn changed: {previous} -> {current}");

                OnTurnChanged?.Invoke(current);
            });

            callbacks.Listen(state => state.turnStage, (current, previous) =>
            {
                Debug.Log($"Turn stage changed: {previous} -> {current}");

                OnTurnStageChanged?.Invoke(current);
            });

            callbacks.Listen(state => state.phase, (current, previous) =>
            {
                Debug.Log($"Phase changed: {previous} -> {current}");

                OnPhaseChanged?.Invoke(current);
            });

            callbacks.Listen(state => state.countdown, (current, previous) =>
            {
                Debug.Log($"Countdown: {current}");

                OnCountdownChanged?.Invoke(current);
            });

            callbacks.Listen(state => state.turnTimer, (current, previous) =>
            {
                OnTurnTimerChanged?.Invoke(current);
            });

            _room.OnMessage<ChatMessage>("chat_message", message =>
            {
                Debug.Log($"[{message.senderId}] {message.type}: {message.text}");
                OnChatMessageReceived?.Invoke(message.senderId == _room.SessionId, message.type, message.text);
            });
        }

        private void ActiveCardsCountChangedHandler(ActiveCardsCountChangedEvent e)
        {
            SendActiveCardsCount(e.ActiveCardsCount).Forget();
        }

        private async UniTaskVoid SendActiveCardsCount(int count)
        {
            if (_room == null) return;
            await _room.Send("update_active_cards", new { count }).AsUniTask();
        }
    }
}