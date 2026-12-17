using UnityEngine.UIElements;

namespace GuessWho
{
    /// <summary>
    /// Shows and hides full-screen overlays. Overlays are hidden with <c>:disabled { display: none }</c>,
    /// so the fade and pop-in (USS transitions on <c>.overlay--visible</c>) start one frame after enabling.
    /// </summary>
    public static class OverlayAnimator
    {
        private const string VisibleClass = "overlay--visible";

        public static void Show(VisualElement overlay)
        {
            overlay.RemoveFromClassList(VisibleClass);
            overlay.SetEnabled(true);
            overlay.schedule.Execute(() =>
            {
                if (overlay.enabledSelf) overlay.AddToClassList(VisibleClass);
            }).StartingIn(16);
        }

        public static void Hide(VisualElement overlay)
        {
            overlay.RemoveFromClassList(VisibleClass);
            overlay.SetEnabled(false);
        }
    }
}
