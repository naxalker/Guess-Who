using System;
using System.Collections.Generic;
using DG.Tweening;
using MessagePipe;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace GuessWho
{
    public enum TimerState
    {
        Normal,
        Warning,
        Critical
    }

    [RequireComponent(typeof(UIDocument))]
    public class GameplayUI : MonoBehaviour
    {
        [SerializeField] private VisualTreeAsset _messageTemplate;

        private TimerState _timerState;
        private Tween _blinkTween;

        private Label _turnTimer;
        private Label _turnLabel;
        private Label _cardsAmountLabel;

        private VisualElement _chatContainer;
        private Button _chatBtn;
        private Button _closeChatBtn;
        private List<TextField> _chatInputFields;
        private List<Button> _sendButtons;
        private ScrollView _chatScroll;
        private Label _statusLabel;
        private Label _connectionBanner;

        private List<Button> _yesButtons;
        private List<Button> _noButtons;
        private List<Button> _hardToSayButtons;

        private List<VisualElement> _playerTurnContainers;
        private List<VisualElement> _opponentTurnContainers;
        private VisualElement _questionContainer; // chat button + question field in the bottom panel

        private Button _guessButton;
        private Button _endTurnButton;
        private Image _cardImage;
        private Label _cardLabel;
        private GuessOverlay _guessOverlay;
        private ResultOverlay _resultOverlay;
        private DialogOverlay _dialog;
        private bool _isLeaving;
        private bool _isLandscape;
        private string _phase;

        // What happened in the current turn, for the status line.
        private string _lastQuestion;
        private string _lastAnswer;

        private bool _opponentDisconnected;
        private bool _reconnecting;

        private ISubscriber<OpponentCardsChangedEvent> _subscriber;
        private MultiplayerController _multiplayerController;
        private CardsSetConfig _cardsSetConfig;
        private SceneLoader _sceneLoader;
        private IDisposable _subscription;

        [Inject]
        private void Construct(
            ISubscriber<OpponentCardsChangedEvent> subscriber,
            MultiplayerController multiplayerController,
            CardsSetConfig cardsSetConfig,
            SceneLoader sceneLoader)
        {
            _subscriber = subscriber;
            _multiplayerController = multiplayerController;
            _cardsSetConfig = cardsSetConfig;
            _sceneLoader = sceneLoader;
        }

        private void Awake()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;

            _turnTimer = root.Q<Label>("timer-label");
            _turnLabel = root.Q<Label>("turn-label");
            _cardsAmountLabel = root.Q<Label>("cards-amount-text");

            _chatContainer = root.Q<VisualElement>(className: "chat-container");
            _chatBtn = root.Q<Button>("chat-btn");
            _closeChatBtn = root.Q<Button>("close-chat-btn");
            _chatInputFields = root.Query<TextField>(className: "message-text-field").ToList();
            _sendButtons = root.Query<Button>(className: "send-btn").ToList();
            _chatScroll = root.Q<ScrollView>("chat-scroll");
            _statusLabel = root.Q<Label>("status-label");
            _connectionBanner = root.Q<Label>("connection-banner");

            _yesButtons = root.Query<Button>("yes-btn").ToList();
            _noButtons = root.Query<Button>("no-btn").ToList();
            _hardToSayButtons = root.Query<Button>("hard-to-say-btn").ToList();

            _playerTurnContainers = root.Query<VisualElement>("player-turn-container").ToList();
            _opponentTurnContainers = root.Query<VisualElement>("opponent-turn-container").ToList();
            _questionContainer = root.Q<VisualElement>("request-container");

            _chatBtn.clicked += ChatButtonClickedHandler;
            _closeChatBtn.clicked += CloseChatButtonClickedHandler;

            foreach (var field in _chatInputFields)
            {
                field.maxLength = 256;
                field.RegisterValueChangedCallback(evt =>
                {
                    foreach (var other in _chatInputFields)
                        if (other != field)
                            other.SetValueWithoutNotify(evt.newValue);
                });

                // Enter sends the question, as in any chat.
                field.RegisterCallback<KeyDownEvent>(evt =>
                {
                    if (evt.keyCode is KeyCode.Return or KeyCode.KeypadEnter)
                        SendButtonClickedHandler();
                }, TrickleDown.TrickleDown);
            }

            foreach (var btn in _sendButtons)
                btn.clicked += SendButtonClickedHandler;

            foreach (var btn in _yesButtons)
                btn.clicked += () => _multiplayerController.SendAnswer(AnswerMessage.Yes);
            foreach (var btn in _noButtons)
                btn.clicked += () => _multiplayerController.SendAnswer(AnswerMessage.No);
            foreach (var btn in _hardToSayButtons)
                btn.clicked += () => _multiplayerController.SendAnswer(AnswerMessage.HardToSay);

            _guessButton = root.Q<Button>("guess-btn");
            _endTurnButton = root.Q<Button>("end-turn-btn");
            _cardImage = root.Q<Image>("card-image");
            _cardLabel = root.Q<Label>("card-label");
            _cardImage.sprite = null;
            _cardLabel.text = "?";

            _guessOverlay = new GuessOverlay(root, _cardsSetConfig);
            _resultOverlay = new ResultOverlay(root, _cardsSetConfig);
            _dialog = new DialogOverlay(root);

            _guessButton.clicked += _guessOverlay.Show;
            _endTurnButton.clicked += EndTurnClickedHandler;
            _guessOverlay.OnGuessConfirmed += GuessConfirmedHandler;
            _resultOverlay.OnRematchClicked += _multiplayerController.SendToggleRematch;
            _resultOverlay.OnMenuClicked += LeaveToMenu;
            root.Q<Button>("exit-btn").clicked += ExitClickedHandler;
            root.Q<Button>("prep-exit-btn").clicked += LeaveToMenu;

            ResponsiveLayout.Attach(root, OrientationChangedHandler);

            _multiplayerController.OnChatMessageReceived += ChatMessageReceivedHandler;
            _multiplayerController.OnTurnChanged += TurnChangedHandler;
            _multiplayerController.OnTurnStageChanged += TurnStageChangedHandler;
            _multiplayerController.OnTurnTimerChanged += TurnTimerChangedHandler;
            _multiplayerController.OnPhaseChanged += PhaseChangedHandler;
            _multiplayerController.OnSecretCardChanged += SecretCardChangedHandler;
            _multiplayerController.OnRematchChanged += _resultOverlay.SetRematch;
            _multiplayerController.OnOpponentLeft += OpponentLeftHandler;
            _multiplayerController.OnOpponentConnectionChanged += OpponentConnectionChangedHandler;
            _multiplayerController.OnConnectionDropped += ConnectionDroppedHandler;
            _multiplayerController.OnConnectionRestored += ConnectionRestoredHandler;
            _multiplayerController.OnConnectionLost += ConnectionLostHandler;
        }

        private void OnDestroy()
        {
            _blinkTween?.Kill();

            _multiplayerController.OnChatMessageReceived -= ChatMessageReceivedHandler;
            _multiplayerController.OnTurnChanged -= TurnChangedHandler;
            _multiplayerController.OnTurnStageChanged -= TurnStageChangedHandler;
            _multiplayerController.OnTurnTimerChanged -= TurnTimerChangedHandler;
            _multiplayerController.OnPhaseChanged -= PhaseChangedHandler;
            _multiplayerController.OnSecretCardChanged -= SecretCardChangedHandler;
            _multiplayerController.OnRematchChanged -= _resultOverlay.SetRematch;
            _multiplayerController.OnOpponentLeft -= OpponentLeftHandler;
            _multiplayerController.OnOpponentConnectionChanged -= OpponentConnectionChangedHandler;
            _multiplayerController.OnConnectionDropped -= ConnectionDroppedHandler;
            _multiplayerController.OnConnectionRestored -= ConnectionRestoredHandler;
            _multiplayerController.OnConnectionLost -= ConnectionLostHandler;
        }

        private void OnEnable()
        {
            _subscription = _subscriber.Subscribe(OnOpponentCardsChanged);
        }

        private void OnDisable()
        {
            _subscription?.Dispose();
        }

        private void ChatButtonClickedHandler() => _chatContainer.SetEnabled(true);

        private void CloseChatButtonClickedHandler() => _chatContainer.SetEnabled(false);

        // Landscape keeps the chat docked in the side column while playing; portrait opens it as a sheet.
        private void OrientationChangedHandler(bool isLandscape)
        {
            _isLandscape = isLandscape;
            UpdateDockedChat();
        }

        private void UpdateDockedChat()
        {
            // Portrait starts with the board visible; the chat opens via its button.
            _chatContainer.SetEnabled(_isLandscape && _phase == GamePhase.Playing);
        }

        private void OnOpponentCardsChanged(OpponentCardsChangedEvent e)
        {
            if (_cardsAmountLabel != null)
                _cardsAmountLabel.text = e.ActiveCardsCount.ToString();
        }

        private void SendButtonClickedHandler()
        {
            string text = _chatInputFields[0].value?.Trim();
            if (string.IsNullOrEmpty(text) || !CanAsk()) return;

            _multiplayerController.SendQuestion(text);
            foreach (var field in _chatInputFields)
                field.SetValueWithoutNotify(string.Empty);
        }

        private bool CanAsk() =>
            _phase == GamePhase.Playing &&
            _multiplayerController.IsPlayerTurn &&
            _multiplayerController.TurnStage == TurnStage.Asking;

        private void EndTurnClickedHandler()
        {
            _endTurnButton.SetEnabled(false);
            _multiplayerController.SendEndTurn();
        }

        private void ChatMessageReceivedHandler(bool isLocalPlayer, string messageType, string message)
        {
            VisualElement messageRow = _messageTemplate.Instantiate();

            VisualElement container = messageRow.Q<VisualElement>("message-container");
            Label label = messageRow.Q<Label>("message-text");

            if (messageType == MessageType.Question)
            {
                label.text = message;
                _lastQuestion = message;
                _lastAnswer = null;
            }
            else
            {
                label.text = FormatAnswer(message);
                _lastAnswer = message;
            }

            container.EnableInClassList("message-player", isLocalPlayer);
            container.EnableInClassList("message-opponent", !isLocalPlayer);

            _chatScroll.Add(messageRow);
            _chatScroll.schedule.Execute(() => _chatScroll.ScrollTo(messageRow)).StartingIn(30);

            Refresh();
        }

        private static string FormatAnswer(string answer) => answer switch
        {
            AnswerMessage.Yes => "✅ Yes",
            AnswerMessage.No => "❌ No",
            AnswerMessage.HardToSay => "❓ Hard to say",
            _ => "",
        };

        private void GuessConfirmedHandler(int cardId)
        {
            _multiplayerController.SendGuess(cardId);
            _guessOverlay.Hide();
        }

        private void PhaseChangedHandler(string gamePhase)
        {
            _phase = gamePhase;
            UpdateDockedChat();

            if (gamePhase == GamePhase.Finished)
            {
                _guessOverlay.Hide();
                _dialog.Hide();
                _chatContainer.SetEnabled(false);
                StopBlink();
                _resultOverlay.SetSecretCard(true, _multiplayerController.GetSecretCardId(true));
                _resultOverlay.SetSecretCard(false, _multiplayerController.GetSecretCardId(false));
                _resultOverlay.Show(
                    _multiplayerController.IsLocalWinner,
                    _multiplayerController.FinishReason,
                    _multiplayerController.GuessedCardId,
                    _multiplayerController.HasOpponent);
            }
            else
            {
                _resultOverlay.Hide();
            }

            if (gamePhase == GamePhase.Preparing)
            {
                _chatScroll.Clear();
                _lastQuestion = null;
                _lastAnswer = null;
                _cardsAmountLabel.text = "24";
            }

            if (gamePhase != GamePhase.Playing)
                _guessOverlay.Hide();

            Refresh();
        }

        private void SecretCardChangedHandler(bool isLocalPlayer, int cardId)
        {
            _resultOverlay.SetSecretCard(isLocalPlayer, cardId);

            if (!isLocalPlayer) return;

            bool known = cardId >= 0 && cardId < _cardsSetConfig.Characters.Count;
            _cardImage.sprite = known ? _cardsSetConfig.Characters[cardId].Image : null;
            _cardLabel.text = known ? _cardsSetConfig.Characters[cardId].Name : "?";
        }

        // Leaving during a match hands the win to the opponent, so it needs a confirmation.
        private void ExitClickedHandler()
        {
            if (_phase != GamePhase.Playing)
            {
                LeaveToMenu();
                return;
            }

            _dialog.Show(
                "Leave the game?",
                "The match is still on. If you leave now, your opponent wins.",
                "Leave", LeaveToMenu,
                "Stay", null,
                danger: true);
        }

        private async void LeaveToMenu()
        {
            if (_isLeaving) return;
            _isLeaving = true;

            try
            {
                await _multiplayerController.LeaveRoomAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Leave room error: {e.Message}");
            }

            await _sceneLoader.LoadScene("MainMenu");
        }

        private void OpponentLeftHandler()
        {
            _opponentDisconnected = false;
            UpdateConnectionBanner();
            _resultOverlay.SetOpponentLeft();
        }

        private void OpponentConnectionChangedHandler(bool connected)
        {
            _opponentDisconnected = !connected;
            UpdateConnectionBanner();
        }

        private void ConnectionDroppedHandler()
        {
            _reconnecting = true;
            UpdateConnectionBanner();
        }

        private void ConnectionRestoredHandler()
        {
            _reconnecting = false;
            UpdateConnectionBanner();
        }

        private void ConnectionLostHandler()
        {
            _reconnecting = false;
            _opponentDisconnected = false;
            UpdateConnectionBanner();
            if (_isLeaving) return;

            _guessOverlay.Hide();
            _resultOverlay.Hide();
            _dialog.Show(
                "Connection lost",
                "We couldn't reach the game server. Check your internet connection and try again.",
                "Main Menu", LeaveToMenu);
        }

        private void UpdateConnectionBanner()
        {
            string text =
                _reconnecting ? "Connection lost. Reconnecting..." :
                _opponentDisconnected ? "Your opponent lost connection. Waiting for them to come back..." :
                null;

            if (text != null) _connectionBanner.text = text;
            _connectionBanner.EnableInClassList("connection-banner--visible", text != null);
        }

        private void TurnChangedHandler(string currentTurn)
        {
            _lastQuestion = null;
            _lastAnswer = null;

            if (!_multiplayerController.IsPlayerTurn)
                _guessOverlay.Hide();

            bool isPlayerTurn = _multiplayerController.IsPlayerTurn;
            _turnLabel.text = isPlayerTurn ? "🎯 Your Turn" : "⏳ Opponent's Turn";
            _turnLabel.EnableInClassList("turn-label--player-turn", isPlayerTurn);
            _turnLabel.EnableInClassList("turn-label-glow--green", isPlayerTurn);
            _turnLabel.EnableInClassList("turn-label--opponent-turn", !isPlayerTurn);
            _turnLabel.EnableInClassList("turn-label-glow--purple", !isPlayerTurn);

            // A short pop draws the eye to the turn change.
            _turnLabel.AddToClassList("turn-label--pop");
            _turnLabel.schedule.Execute(() => _turnLabel.RemoveFromClassList("turn-label--pop")).StartingIn(180);

            Refresh();
        }

        private void TurnStageChangedHandler(string turnStage)
        {
            if (turnStage == TurnStage.Answering && _multiplayerController.IsPlayerTurn)
                _guessOverlay.Hide();

            _endTurnButton.SetEnabled(true);
            Refresh();
        }

        /// <summary>Shows the actions and the hint that fit the current phase, turn and stage.</summary>
        private void Refresh()
        {
            bool playing = _phase == GamePhase.Playing;
            bool isPlayerTurn = _multiplayerController.IsPlayerTurn;
            string stage = _multiplayerController.TurnStage;

            foreach (var container in _playerTurnContainers)
                container.style.display = isPlayerTurn ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var container in _opponentTurnContainers)
            {
                container.style.display = isPlayerTurn ? DisplayStyle.None : DisplayStyle.Flex;
                container.SetEnabled(playing && stage == TurnStage.Answering);
            }

            bool resolving = stage == TurnStage.Resolving;
            _guessButton.SetEnabled(playing && isPlayerTurn && stage != TurnStage.Answering);
            _questionContainer.style.display = resolving ? DisplayStyle.None : DisplayStyle.Flex;
            // The chat button stays usable; only the question field and send button follow the stage.
            bool canAsk = playing && stage == TurnStage.Asking;
            foreach (var field in _chatInputFields) field.SetEnabled(canAsk);
            foreach (var send in _sendButtons) send.SetEnabled(canAsk);
            _endTurnButton.style.display = resolving ? DisplayStyle.Flex : DisplayStyle.None;

            string status = playing ? GetStatusText(isPlayerTurn, stage) : "";
            _statusLabel.text = status;
            _statusLabel.EnableInClassList("status-label--highlight",
                playing && stage != TurnStage.Asking && (isPlayerTurn ? resolving : stage == TurnStage.Answering));
            _statusLabel.parent.style.visibility = string.IsNullOrEmpty(status) ? Visibility.Hidden : Visibility.Visible;
        }

        private string GetStatusText(bool isPlayerTurn, string stage)
        {
            if (isPlayerTurn)
            {
                return stage switch
                {
                    TurnStage.Asking when _lastAnswer == AnswerMessage.HardToSay =>
                        "Your opponent couldn't answer that one. Try another question!",
                    TurnStage.Asking => "Ask a yes/no question, or make a guess if you're sure.",
                    TurnStage.Answering => "Waiting for your opponent to answer...",
                    TurnStage.Resolving =>
                        $"{FormatAnswer(_lastAnswer)}! Flip down the characters that don't fit, then end your turn.",
                    _ => ""
                };
            }

            return stage switch
            {
                TurnStage.Asking => "Your opponent is thinking of a question...",
                TurnStage.Answering => $"Opponent asks: “{_lastQuestion}”",
                TurnStage.Resolving => "Your opponent is flipping cards...",
                _ => ""
            };
        }

        private void TurnTimerChangedHandler(byte seconds)
        {
            _turnTimer.text = TimeSpan.FromSeconds(seconds).ToString(@"m\:ss");

            var state = seconds switch
            {
                <= 10 => TimerState.Critical,
                <= 20 => TimerState.Warning,
                _ => TimerState.Normal
            };

            // The timer stops at zero when the game ends: no point in blinking then.
            if (_phase != GamePhase.Playing) state = TimerState.Normal;

            if (state == _timerState) { return; }
            _timerState = state;

            _turnTimer.EnableInClassList("turn-timer--green", state == TimerState.Normal);
            _turnTimer.EnableInClassList("turn-timer--yellow", state == TimerState.Warning);
            _turnTimer.EnableInClassList("turn-timer--red", state == TimerState.Critical);

            if (state == TimerState.Critical) StartBlink();
            else StopBlink();
        }

        private void StartBlink()
        {
            _blinkTween?.Kill();

            _blinkTween = DOTween.To(
                    () => _turnTimer.resolvedStyle.color.a,
                    a =>
                    {
                        var color = _turnTimer.resolvedStyle.color;
                        color.a = a;
                        _turnTimer.style.color = color;
                    },
                    0.2f,
                    0.5f)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetLink(gameObject);
        }

        private void StopBlink()
        {
            _blinkTween?.Kill();
            _blinkTween = null;
            _turnTimer.style.color = StyleKeyword.Null;
        }
    }
}
