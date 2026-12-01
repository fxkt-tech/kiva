using UnityEngine;
using UnityEngine.InputSystem;

namespace Kiva.Core
{
    // Gameplay controls from the startup asset Input/KivaControls. UI navigation keeps using the
    // EventSystem's own actions; the gameplay map is enabled only while a level is running
    // and not paused, so keys pressed in menus never reach the player.
    //
    // The actions are a runtime copy of the asset, so binding overrides made during play
    // never touch the project's asset.
    public static class GameInput
    {
        public const string AssetPath = "Input/KivaControls";
        static InputActionAsset asset;
        static InputActionMap gameplay;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Reset();

        public static InputActionAsset Asset
        {
            get
            {
                if (!asset)
                {
                    var source = GameAssets.Get<InputActionAsset>(AssetPath);
                    if (!source) return null;
                    asset = Object.Instantiate(source);
                    asset.name = source.name;
                    asset.hideFlags = HideFlags.DontSave;
                    gameplay = asset.FindActionMap("Gameplay", true);
                }
                return asset;
            }
        }

        public static InputActionMap Gameplay => Asset ? gameplay : null;

        public static bool GameplayEnabled => asset && gameplay.enabled;

        public static InputAction Action(string name) => Gameplay?.FindAction(name, true);

        public static void SetGameplayEnabled(bool value)
        {
            var map = Gameplay;
            if (map == null) return;
            if (value) map.Enable();
            else map.Disable();
        }

        // Drop the runtime copy; the next access loads a fresh one. Input tests call this so
        // their actions bind to the test fixture's devices.
        public static void Reset()
        {
            if (asset)
            {
                asset.Disable();
                if (Application.isPlaying) Object.Destroy(asset);
                else Object.DestroyImmediate(asset);
            }
            asset = null;
            gameplay = null;
        }
    }
}
