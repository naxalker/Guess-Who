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
        private Label _lastMessageLabel;

        private List<Button> _yesButtons;
        private List<Button> _noButtons;
        private List<Button> _hardToSayButtons;

        private List<VisualElement> _playerTurnContainer;
        private List<VisualElement> _opponentTurnContainers;

        private Button _guessButton;
        private Image _cardImage;
        private Label _cardLabel;
        private GuessOverlay _guessOverlay;
        private ResultOverlay _resultOverlay;
        private bool _isLeaving;
        private bool _isLandscape;
        private string _phase;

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
            _lastMessageLabel = root.Q<Label>("last-message-label");

            _yesButtons = root.Query<Button>("yes-btn").ToList();
            _noButtons = root.Query<Button>("no-btn").ToList();
            _hardToSayButtons = root.Query<Button>("hard-to-say-btn").ToList();

            _playerTurnContainer = root.Query<VisualElement>("player-turn-container").ToList();
            _opponentTurnContainers = root.Query<VisualElement>("opponent-turn-container").ToList();

            _chatBtn.clicked += ChatButtonClickedHandler;
            _closeChatBtn.clicked += CloseChatButtonClickedHandler;

            foreach (var field in _chatInputFields)
            {
                field.RegisterValueChangedCallback(evt =>
                {
                    foreach (var other in _chatInputFields)
                        if (other != field)
                            other.SetValueWithoutNotify(evt.newValue);
                });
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
            _cardImage = root.Q<Image>("card-image");
            _cardLabel = root.Q<Label>("card-label");
            _cardLabel.text = "?";

            _guessOverlay = new GuessOverlay(root, _cardsSetConfig);
            _resultOverlay = new ResultOverlay(root, _cardsSetConfig);

            _guessButton.clicked += _guessOverlay.Show;
            _guessOverlay.OnGuessConfirmed += GuessConfirmedHandler;
            _resultOverlay.OnRematchClicked += _multiplayerController.SendToggleRematch;
            _resultOverlay.OnMenuClicked += LeaveToMenu;
            root.Q<Button>("exit-btn").clicked += LeaveToMenu;

            ResponsiveLayout.Attach(root, OrientationChangedHandler);

            _multiplayerController.OnChatMessageReceived += ChatMessageReceivedHandler;
            _multiplayerController.OnTurnChanged += TurnChangedHandler;
            _multiplayerController.OnTurnStageChanged += TurnStageChangedHandler;
            _multiplayerController.OnTurnTimerChanged += TurnTimerChangedHandler;
            _multiplayerController.OnPhaseChanged += PhaseChangedHandler;
            _multiplayerController.OnSecretCardChanged += SecretCardChangedHandler;
            _multiplayerController.OnRematchChanged += _resultOverlay.SetRematch;
            _multiplayerController.OnOpponentLeft += _resultOverlay.SetOpponentLeft;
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
            _multiplayerController.OnOpponentLeft -= _resultOverlay.SetOpponentLeft;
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
            _multiplayerController.SendQuestion(_chatInputFields[0].value);
            _chatInputFields[0].SetValueWithoutNotify(string.Empty);
        }

        private void ChatMessageReceivedHandler(bool isLocalPlayer, string messageType, string message)
        {
            VisualElement messageRow = _messageTemplate.Instantiate();

            VisualElement container = messageRow.Q<VisualElement>("message-container");
            Label label = messageRow.Q<Label>("message-text");

            if (messageType == MessageType.Question)
            {
                label.text = message;
            }
            else
            {
                label.text = message switch
                {
                    AnswerMessage.Yes => "✅ " + "Yes",
                    AnswerMessage.No => "❌ " + "No",
                    AnswerMessage.HardToSay => "❓ " + "Hard to say",
                    _ => "",
                };
            }

            container.EnableInClassList("message-player", isLocalPlayer);
            container.EnableInClassList("message-opponent", !isLocalPlayer);

            _chatScroll.Add(messageRow);

            _lastMessageLabel.text = $"{(isLocalPlayer ? "You" : "Opponent")}: {label.text}";
        }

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
                _chatContainer.SetEnabled(false);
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
                _lastMessageLabel.text = "";
            }
        }

        private void SecretCardChangedHandler(bool isLocalPlayer, int cardId)
        {
            _resultOverlay.SetSecretCard(isLocalPlayer, cardId);

            if (!isLocalPlayer) return;

            bool known = cardId >= 0 && cardId < _cardsSetConfig.Characters.Count;
            _cardImage.sprite = known ? _cardsSetConfig.Characters[cardId].Image : null;
            _cardLabel.text = known ? _cardsSetConfig.Characters[cardId].Name : "?";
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

        private void TurnChangedHandler(string currentTurn)
        {
            if (!_multiplayerController.IsPlayerTurn)
                _guessOverlay.Hide();

            _playerTurnContainer.ForEach(ve => ve.style.display = _multiplayerController.IsPlayerTurn ? DisplayStyle.Flex : DisplayStyle.None);
            _opponentTurnContainers.ForEach(ve => ve.style.display = _multiplayerController.IsPlayerTurn ? DisplayStyle.None : DisplayStyle.Flex);

            _turnLabel.text = _multiplayerController.IsPlayerTurn ? "🎯 Your Turn" : "⏳ Opponent's Turn";
            _turnLabel.EnableInClassList("turn-label--player-turn", _multiplayerController.IsPlayerTurn);
            _turnLabel.EnableInClassList("turn-label-glow--green", _multiplayerController.IsPlayerTurn);
            _turnLabel.EnableInClassList("turn-label--opponent-turn", !_multiplayerController.IsPlayerTurn);
            _turnLabel.EnableInClassList("turn-label-glow--purple", !_multiplayerController.IsPlayerTurn);
        }

        private void TurnStageChangedHandler(string turnStage)
        {
            if (_multiplayerController.IsPlayerTurn)
            {
                switch (turnStage)
                {
                    case TurnStage.Asking:
                        _playerTurnContainer.ForEach(ve => ve.SetEnabled(true));
                        break;
                    case TurnStage.Answering:
                        _playerTurnContainer.ForEach(ve => ve.SetEnabled(false));
                        _guessOverlay.Hide();
                        break;
                    case TurnStage.Resolving:
                        break;
                }
            }
            else
            {
                switch (turnStage)
                {
                    case TurnStage.Asking:
                        _opponentTurnContainers.ForEach(ve => ve.SetEnabled(false));
                        break;
                    case TurnStage.Answering:
                        _opponentTurnContainers.ForEach(ve => ve.SetEnabled(true));
                        break;
                    case TurnStage.Resolving:
                        _opponentTurnContainers.ForEach(ve => ve.SetEnabled(false));
                        break;
                }
            }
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