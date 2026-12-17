using System;
using UnityEngine.UIElements;

namespace GuessWho
{
    /// <summary>
    /// "Who is it?" picker: the player selects the opponent's character and confirms the guess.
    /// </summary>
    public class GuessOverlay
    {
        private const string SelectedClass = "character-btn--selected";

        public event Action<int> OnGuessConfirmed;

        private readonly VisualElement _container;
        private readonly Button _confirmButton;
        private readonly CardsSetConfig _cardsSetConfig;

        private Button _selectedButton;
        private int _selectedIndex = -1;

        public GuessOverlay(VisualElement root, CardsSetConfig cardsSetConfig)
        {
            _cardsSetConfig = cardsSetConfig;
            _container = root.Q<VisualElement>("guess-container");
            _confirmButton = root.Q<Button>("guess-confirm-btn");

            var grid = root.Q<VisualElement>("guess-characters");
            for (int i = 0; i < cardsSetConfig.Characters.Count; i++)
                grid.Add(CreateCharacterButton(i));

            root.Q<Button>("guess-cancel-btn").clicked += Hide;
            _confirmButton.clicked += ConfirmClickedHandler;
        }

        public bool IsVisible => _container.enabledSelf;

        public void Show()
        {
            ClearSelection();
            OverlayAnimator.Show(_container);
        }

        public void Hide() => OverlayAnimator.Hide(_container);

        private Button CreateCharacterButton(int index)
        {
            var character = _cardsSetConfig.Characters[index];

            var button = new Button();
            button.AddToClassList("character-btn");
            button.style.justifyContent = Justify.FlexEnd;
            button.style.alignItems = Align.Center;

            var image = new Image { sprite = character.Image, pickingMode = PickingMode.Ignore };
            image.AddToClassList("character-image");
            button.Add(image);

            var label = new Label(character.Name) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("character-label");
            button.Add(label);

            button.clicked += () => Select(button, index);
            return button;
        }

        private void Select(Button button, int index)
        {
            _selectedButton?.RemoveFromClassList(SelectedClass);
            _selectedButton = button;
            _selectedIndex = index;
            button.AddToClassList(SelectedClass);

            _confirmButton.text = $"It's {_cardsSetConfig.Characters[index].Name}!";
            _confirmButton.SetEnabled(true);
        }

        private void ClearSelection()
        {
            _selectedButton?.RemoveFromClassList(SelectedClass);
            _selectedButton = null;
            _selectedIndex = -1;

            _confirmButton.text = "Select a character";
            _confirmButton.SetEnabled(false);
        }

        private void ConfirmClickedHandler()
        {
            if (_selectedIndex < 0) return;

            _confirmButton.SetEnabled(false);
            OnGuessConfirmed?.Invoke(_selectedIndex);
        }
    }
}
