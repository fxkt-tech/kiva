using System.Collections.Generic;

namespace Kiva.Core
{
    public interface IScreen
    {
        bool IsOpen { get; }
        void Back();
    }

    // The scene's root screen at the bottom, overlays such as the settings sheet above it.
    // Cancel goes to the topmost screen that is still open.
    public sealed class ScreenStack
    {
        readonly List<IScreen> screens = new List<IScreen>();

        public int Count => screens.Count;

        public IScreen Top
        {
            get
            {
                for (int i = screens.Count - 1; i >= 0; i--)
                    if (screens[i] != null && screens[i].IsOpen) return screens[i];
                return null;
            }
        }

        // Pushing a screen that is already listed moves it to the top.
        public void Push(IScreen screen)
        {
            if (screen == null) return;
            screens.Remove(screen);
            screens.Add(screen);
        }

        public void Remove(IScreen screen) => screens.Remove(screen);

        public void Clear() => screens.Clear();

        public bool Back()
        {
            var top = Top;
            if (top == null) return false;
            top.Back();
            return true;
        }
    }
}
