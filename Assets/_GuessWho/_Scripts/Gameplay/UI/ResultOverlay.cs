using System;
using UnityEngine.UIElements;

namespace GuessWho
{
    /// <summary>
    /// End-of-game screen: winner, both secret characters, rematch and exit.
    /// </summary>
    public class ResultOverlay
    {
        public event Action OnRematchClicked;
        public event Action OnMenuClicked;

        private readonly VisualElement _container;
        private readonly Label _title;
        private readonly Label _reason;
        private readonly Label _rematchStatus;
        private readonly Button _rematchButton;
        private readonly Button _menuButton;
        private readonly VisualElement _opponentCard;
        private readonly VisualElement _playerCard;
        private readonly CardsSetConfig _cardsSetConfig;

        private bool _localWantsRematch;
        private bool _opponentWantsRematch;
        private bool _opponentLeft;
        private string _finishReason;

        public ResultOverlay(VisualElement root, CardsSetConfig cardsSetConfig)
        {
            _cardsSetConfig = cardsSetConfig;
            _container = root.Q<VisualElement>("result-container");
            _title = root.Q<Label>("result-title");
            _reason = root.Q<Label>("result-reason");
            _rematchStatus = root.Q<Label>("rematch-status");
            _rematchButton = root.Q<Button>("rematch-btn");
            _opponentCard = root.Q<VisualElement>("opponent-result-card");
            _playerCard = root.Q<VisualElement>("player-result-card");

            _menuButton = root.Q<Button>("menu-btn");

            _rematchButton.clicked += () => OnRematchClicked?.Invoke();
            _menuButton.clicked += () => OnMenuClicked?.Invoke();
        }

        public void Show(bool isWinner, string finishReason, int guessedCardId, bool hasOpponent)
        {
            _title.text = isWinner ? "🏆 YOU WIN!" : "😢 YOU LOSE";
            _title.EnableInClassList("result-title--win", isWinner);
            _title.EnableInClassList("result-title--lose", !isWinner);

            string guessedName = GetName(guessedCardId);
            _reason.text = finishReason switch
            {
                FinishReason.CorrectGuess when isWinner => $"You guessed right — it's {guessedName}!",
                FinishReason.CorrectGuess => $"Your opponent guessed {guessedName}.",
                FinishReason.WrongGuess when isWinner => $"Your opponent guessed {guessedName} — wrong!",
                FinishReason.WrongGuess => $"Wrong guess: it wasn't {guessedName}.",
                FinishReason.OpponentLeft => "Your opponent left the game.",
                _ => ""
            };

            _finishReason = finishReason;
            _localWantsRematch = false;
            _opponentWantsRematch = false;
            _opponentLeft = !hasOpponent;
            RefreshRematch();

            OverlayAnimator.Show(_container);
        }

        public void Hide() => OverlayAnimator.Hide(_container);

        public void SetSecretCard(bool isLocalPlayer, int cardId)
        {
            var card = isLocalPlayer ? _playerCard : _opponentCard;
            var image = card.Q<Image>("result-character-image");
            var label = card.Q<Label>("result-character-label");

            bool known = cardId >= 0 && cardId < _cardsSetConfig.Characters.Count;
            image.sprite = known ? _cardsSetConfig.Characters[cardId].Image : null;
            label.text = known ? _cardsSetConfig.Characters[cardId].Name : "?";

            // A player who left takes their secret with them: show only the cards we know.
            card.style.display = known ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void SetRematch(bool isLocalPlayer, bool wantsRematch)
        {
            if (isLocalPlayer) _localWantsRematch = wantsRematch;
            else _opponentWantsRematch = wantsRematch;
            RefreshRematch();
        }

        public void SetOpponentLeft()
        {
            _opponentLeft = true;
            RefreshRematch();
        }

        private void RefreshRematch()
        {
            // Without an opponent there is nobody to play again with: the menu becomes the main action.
            _rematchButton.style.display = _opponentLeft ? DisplayStyle.None : DisplayStyle.Flex;
            _rematchButton.text = _localWantsRematch ? "Cancel" : "Play Again";
            _rematchButton.EnableInClassList("overlay-green-btn--waiting", _localWantsRematch);

            _menuButton.EnableInClassList("secondary-btn", !_opponentLeft);
            _menuButton.EnableInClassList("green-btn", _opponentLeft);
            _menuButton.EnableInClassList("overlay-green-btn", _opponentLeft);

            _rematchStatus.text =
                _opponentLeft ? (_finishReason == FinishReason.OpponentLeft ? "" : "Your opponent has left the room.") :
                _localWantsRematch ? "Waiting for your opponent..." :
                _opponentWantsRematch ? "Your opponent wants a rematch!" :
                "";
            _rematchStatus.style.display = string.IsNullOrEmpty(_rematchStatus.text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private string GetName(int cardId) =>
            cardId >= 0 && cardId < _cardsSetConfig.Characters.Count ? _cardsSetConfig.Characters[cardId].Name : "?";
    }
}
