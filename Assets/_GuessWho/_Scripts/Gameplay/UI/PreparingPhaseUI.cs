using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace GuessWho
{
    [RequireComponent(typeof(UIDocument))]
    public class PreparingPhaseUI : MonoBehaviour
    {
        private (Button button, int index) _selectedCharacter;
        private Label _selectedCharacterLabel;
        private Button _readyButton;
        private VisualElement _playerContainer;
        private VisualElement _opponentContainer;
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

            var characterButtons = root.Q<VisualElement>("characters-container").Query<Button>(className: "character-btn").ToList();
            for (int i = 0; i < characterButtons.Count; i++)
            {
                int index = i;
                characterButtons[i].Q<Label>().text = _cardsSetConfig.Characters[i].Name;
                characterButtons[i].Q<Image>().sprite = _cardsSetConfig.Characters[i].Image;
                characterButtons[i].clicked += () => CharacterButtonClickedHandler(characterButtons[index], index);
            }

            _selectedCharacterLabel = root.Q<Label>("selected-character-label");
            _selectedCharacterLabel.text = "SELECT YOUR SECRET CHARACTER";

            _charactersContainer = root.Q<VisualElement>("characters-container");

            _readyButton = root.Q<Button>("ready-btn");
            _readyButton.clicked += ReadyButtonClickedHandler;

            _multiplayerController.OnPlayerSetReady += PlayerSetReadyHandler;
            _multiplayerController.OnPhaseChanged += PhaseChangedHandler;
            _multiplayerController.OnCountdownChanged += CountdownChangedHandler;
        }

        private void OnDestroy()
        {
            _multiplayerController.OnPlayerSetReady -= PlayerSetReadyHandler;
            _multiplayerController.OnPhaseChanged -= PhaseChangedHandler;
            _multiplayerController.OnCountdownChanged -= CountdownChangedHandler;
        }

        private void CharacterButtonClickedHandler(Button button, int index)
        {
            _multiplayerController.SendSelectCharacter(index);

            _selectedCharacter.button?.RemoveFromClassList("character-btn--selected");
            button.AddToClassList("character-btn--selected");
            _selectedCharacter = (button, index);

            _selectedCharacterLabel.text = $"YOUR SECRET: {_cardsSetConfig.Characters[index].Name.ToUpper()}";

            _readyButton.SetEnabled(true);
            _readyButton.text = "Ready!";
        }

        private void ReadyButtonClickedHandler() => _multiplayerController.SendReadyStatus();

        private void PlayerSetReadyHandler(bool isLocalPlayer, bool isReady)
        {
            if (isLocalPlayer)
            {
                _playerContainer.EnableInClassList("player-container--ready", isReady);
                _readyButton.EnableInClassList("green-btn--pressed", isReady);
                _readyButton.text = isReady ? "Ready - Click to cancel" : "Ready!";
                _charactersContainer.SetEnabled(!isReady);
            }
            else
            {
                _opponentContainer.EnableInClassList("player-container--ready", isReady);
            }
        }

        private void PhaseChangedHandler(string gamePhase)
        {
            if (gamePhase == GamePhase.Preparing)
                ResetSelection();

            _preparingContainer.SetEnabled(gamePhase == GamePhase.Preparing);
            _countdownContainer.SetEnabled(gamePhase == GamePhase.Countdown);
            _gameContainer.SetEnabled(gamePhase == GamePhase.Playing);
        }

        private void ResetSelection()
        {
            _selectedCharacter.button?.RemoveFromClassList("character-btn--selected");
            _selectedCharacter = default;

            _selectedCharacterLabel.text = "SELECT YOUR SECRET CHARACTER";
            _readyButton.SetEnabled(false);
            _readyButton.text = "Select Card";
            _readyButton.RemoveFromClassList("green-btn--pressed");
            _charactersContainer.SetEnabled(true);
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
