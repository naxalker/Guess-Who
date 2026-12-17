using System;
using UnityEngine.UIElements;

namespace GuessWho
{
    /// <summary>
    /// Tags a UI Toolkit root with "landscape" or "portrait" depending on its aspect ratio,
    /// so USS can switch layouts (e.g. <c>.landscape #spacer { ... }</c>).
    /// </summary>
    public static class ResponsiveLayout
    {
        public const string LandscapeClass = "landscape";
        public const string PortraitClass = "portrait";

        // Width/height above which the horizontal (desktop / tablet landscape) layout is used.
        private const float LandscapeAspect = 1.0f;

        public static void Attach(VisualElement root, Action<bool> onOrientationChanged = null)
        {
            bool? current = null;

            void Apply(float width, float height)
            {
                if (width <= 0 || height <= 0) return;

                bool isLandscape = width / height > LandscapeAspect;
                if (current == isLandscape) return;

                current = isLandscape;
                root.EnableInClassList(LandscapeClass, isLandscape);
                root.EnableInClassList(PortraitClass, !isLandscape);
                onOrientationChanged?.Invoke(isLandscape);
            }

            root.RegisterCallback<GeometryChangedEvent>(evt => Apply(evt.newRect.width, evt.newRect.height));
            Apply(root.layout.width, root.layout.height);
        }

        public static bool IsLandscape(VisualElement root) => root.ClassListContains(LandscapeClass);
    }
}
