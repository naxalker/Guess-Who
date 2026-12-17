using System;
using UnityEngine.UIElements;

namespace GuessWho
{
    /// <summary>
    /// A small modal with a title, a message and one or two buttons (leave confirmation, connection lost).
    /// </summary>
    public class DialogOverlay
    {
        private readonly VisualElement _container;
        private readonly Label _title;
        private readonly Label _message;
        private readonly Button _primaryButton;
        private readonly Button _secondaryButton;

        private Action _onPrimary;
        private Action _onSecondary;

        public DialogOverlay(VisualElement root)
        {
            _container = root.Q<VisualElement>("dialog-container");
            _title = root.Q<Label>("dialog-title");
            _message = root.Q<Label>("dialog-message");
            _primaryButton = root.Q<Button>("dialog-primary-btn");
            _secondaryButton = root.Q<Button>("dialog-secondary-btn");

            _primaryButton.clicked += () => Close(_onPrimary);
            _secondaryButton.clicked += () => Close(_onSecondary);
        }

        public bool IsVisible => _container.enabledSelf;

        /// <param name="danger">Paints the primary button red, for destructive actions such as leaving a match.</param>
        public void Show(string title, string message, string primaryText, Action onPrimary,
            string secondaryText = null, Action onSecondary = null, bool danger = false)
        {
            _title.text = title;
            _message.text = message;

            _primaryButton.text = primaryText;
            _primaryButton.EnableInClassList("danger-btn", danger);
            _onPrimary = onPrimary;

            _secondaryButton.style.display = secondaryText == null ? DisplayStyle.None : DisplayStyle.Flex;
            _secondaryButton.text = secondaryText ?? "";
            _onSecondary = onSecondary;

            OverlayAnimator.Show(_container);
        }

        public void Hide() => OverlayAnimator.Hide(_container);

        private void Close(Action callback)
        {
            Hide();
            callback?.Invoke();
        }
    }
}
