using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace GuessWho
{
    [RequireComponent(typeof(UIDocument))]
    public class PreparingPhaseUI : MonoBehaviour
    {
        private (Button button, int index) _selectedCharacter = (null, -1);
        private bool _isLocalReady;
        private bool _isOpponentReady;
        private string _phase;

        private Label _selectedCharacterLabel;
        private Button _readyButton;
        private Label _roomCodeLabel;
        private Button _copyCodeButton;
        private Label _statusLabel;
        private VisualElement _playerContainer;
        private VisualElement _opponentContainer;
        private Label _opponentNickname;
        private VisualElement _charactersContainer;
        private VisualElement _preparingContainer;
        private VisualElement _countdownContainer;
        private VisualElement _gameContainer;
        private VisualElement _countdown;
        private Label _countdownLabel;

        private CardsSetConfig _cardsSetConfig;
        private MultiplayerController _multiplayerController;

        [Inject]
        private void Construct(CardsSetConfig cardsSetConfig, MultiplayerController multiplayerController)
        {
            _cardsSetConfig = cardsSetConfig;
            _multiplayerController = multiplayerController;
        }

        private void Awake()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;

            root.dataSource = _multiplayerController;
            _gameContainer = root.Q<VisualElement>("game-container");
            _preparingContainer = root.Q<VisualElement>("preparing-container");
            _countdownContainer = root.Q<VisualElement>("countdown-container");
            _countdown = root.Q<VisualElement>("countdown");
            _countdownLabel = root.Q<Label>("countdown-label");

            _playerContainer = root.Q<VisualElement>("player-container");
            _opponentContainer = root.Q<VisualElement>("opponent-container");
            _opponentNickname = _opponentContainer.Q<Label>("nickname");

            _roomCodeLabel = root.Q<Label>("room-code");
            _copyCodeButton = root.Q<Button>("copy-code-btn");
            _copyCodeButton.clicked += CopyCodeClickedHandler;
            _statusLabel = root.Q<Label>("prep-status-label");

            _charactersContainer = root.Q<VisualElement>("characters-container");
            var characterButtons = _charactersContainer.Query<Button>(className: "character-btn").ToList();
            for (int i = 0; i < characterButtons.Count; i++)
            {
                int index = i;
                characterButtons[i].Q<Label>().text = _cardsSetConfig.Characters[i].Name;
                characterButtons[i].Q<Image>().sprite = _cardsSetConfig.Characters[i].Image;
                characterButtons[i].clicked += () => CharacterButtonClickedHandler(characterButtons[index], index);
            }

            _selectedCharacterLabel = root.Q<Label>("selected-character-label");

            _readyButton = root.Q<Button>("ready-btn");
            _readyButton.clicked += ReadyButtonClickedHandler;

            _multiplayerController.OnPlayerSetReady += PlayerSetReadyHandler;
            _multiplayerController.OnPhaseChanged += PhaseChangedHandler;
            _multiplayerController.OnCountdownChanged += CountdownChangedHandler;
            _multiplayerController.OnOpponentLeft += Refresh;

            Refresh();
        }

        private void OnDestroy()
        {
            _multiplayerController.OnPlayerSetReady -= PlayerSetReadyHandler;
            _multiplayerController.OnPhaseChanged -= PhaseChangedHandler;
            _multiplayerController.OnCountdownChanged -= CountdownChangedHandler;
            _multiplayerController.OnOpponentLeft -= Refresh;
        }

        private void CharacterButtonClickedHandler(Button button, int index)
        {
            if (_isLocalReady) return;

            _multiplayerController.SendSelectCharacter(index);

            _selectedCharacter.button?.RemoveFromClassList("character-btn--selected");
            button.AddToClassList("character-btn--selected");
            _selectedCharacter = (button, index);

            Refresh();
        }

        private void ReadyButtonClickedHandler() => _multiplayerController.SendReadyStatus();

        private void CopyCodeClickedHandler()
        {
            if (string.IsNullOrEmpty(_multiplayerController.RoomId)) return;

            GUIUtility.systemCopyBuffer = _multiplayerController.RoomId;
            _copyCodeButton.text = "Copied!";
            _copyCodeButton.AddToClassList("copy-code-btn--done");
            _copyCodeButton.schedule.Execute(() =>
            {
                _copyCodeButton.text = "Copy";
                _copyCodeButton.RemoveFromClassList("copy-code-btn--done");
            }).StartingIn(1500);
        }

        private void PlayerSetReadyHandler(bool isLocalPlayer, bool isReady)
        {
            if (isLocalPlayer)
            {
                _isLocalReady = isReady;
                _playerContainer.EnableInClassList("player-container--ready", isReady);
            }
            else
            {
                _isOpponentReady = isReady;
                _opponentContainer.EnableInClassList("player-container--ready", isReady);
            }

            Refresh();
        }

        private void PhaseChangedHandler(string gamePhase)
        {
            // A rematch starts over with no secret character.
            if (gamePhase == GamePhase.Preparing && _phase == GamePhase.Finished)
                ResetSelection();

            _phase = gamePhase;

            bool beforeGame = gamePhase is GamePhase.Waiting or GamePhase.Preparing;
            _preparingContainer.SetEnabled(beforeGame);
            _countdownContainer.SetEnabled(gamePhase == GamePhase.Countdown);
            _gameContainer.SetEnabled(gamePhase == GamePhase.Playing);

            Refresh();
        }

        private void Refresh()
        {
            bool waiting = _phase == GamePhase.Waiting || !_multiplayerController.HasOpponent;
            bool hasSelection = _selectedCharacter.index >= 0;

            _roomCodeLabel.text = _multiplayerController.RoomId ?? "------";

            _opponentContainer.EnableInClassList("player-container--waiting", waiting);
            if (waiting)
            {
                _isOpponentReady = false;
                _opponentContainer.RemoveFromClassList("player-container--ready");
            }
            _opponentNickname.text = waiting ? "Waiting..." : _multiplayerController.OpponentUsername;

            _statusLabel.text = waiting
                ? "Share this code with a friend to start the game"
                : _isOpponentReady ? "Your opponent is ready!"
                : _isLocalReady ? "Waiting for your opponent to get ready..."
                : "Your opponent has joined! Pick your secret character.";

            _selectedCharacterLabel.text = hasSelection
                ? $"YOUR SECRET: {_cardsSetConfig.Characters[_selectedCharacter.index].Name.ToUpper()}"
                : "SELECT YOUR SECRET CHARACTER";

            _charactersContainer.SetEnabled(!_isLocalReady);

            _readyButton.SetEnabled(hasSelection && !waiting);
            _readyButton.EnableInClassList("green-btn--pressed", _isLocalReady);
            _readyButton.text =
                !hasSelection ? "Select a Character" :
                waiting ? "Waiting for Opponent..." :
                _isLocalReady ? "Ready! Tap to Cancel" :
                "Ready!";
        }

        private void ResetSelection()
        {
            _selectedCharacter.button?.RemoveFromClassList("character-btn--selected");
            _selectedCharacter = (null, -1);
            _isLocalReady = false;
            _isOpponentReady = false;
            _playerContainer.RemoveFromClassList("player-container--ready");
            _opponentContainer.RemoveFromClassList("player-container--ready");
        }

        private void CountdownChangedHandler(byte countdown)
        {
            _countdownLabel.text = countdown == 1 ? "GO!" : (countdown - 1).ToString();

            _countdown.AddToClassList("countdown--shrunk");

            _countdown.schedule.Execute(() =>
            {
                _countdown.RemoveFromClassList("countdown--shrunk");
            }).StartingIn(50);
        }
    }
}
