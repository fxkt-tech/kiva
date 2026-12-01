using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Object = UnityEngine.Object;

namespace Kiva.Core
{
    // Startup content. Before the first scene loads, everything labelled "core" (interface
    // prefabs, fonts, input actions, mech and module definitions…) is loaded asynchronously
    // and kept for the whole session; then the audio and interface managers are created.
    // Scene entry points await WhenReadyAsync before they use any of it.
    public static class GameAssets
    {
        public const string CoreLabel = "core";
        static AssetScope core;
        static bool ready;

        // Set by Kiva.EditorTools so edit-mode code and tests can resolve addresses from the
        // Addressables settings without entering play mode. Returns (address, asset) pairs
        // for a label or an address.
        public static Func<string, IEnumerable<(string address, Object asset)>> EditorLoader { get; set; }

        public static bool Ready => ready || EditorMode;

        static bool EditorMode => EditorLoader != null && !Application.isPlaying;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            core?.Dispose();
            core = null;
            ready = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() => _ = BootAsync();

        static async Awaitable BootAsync()
        {
            try
            {
                var scope = core = new AssetScope();
                await Addressables.InitializeAsync().Task;
                await scope.LoadAsync(CoreLabel);
                if (scope != core) return;
                ready = true;
                AudioManager.Spawn();
                UIManager.Spawn();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public static async Awaitable WhenReadyAsync()
        {
            while (!Ready) await Awaitable.NextFrameAsync();
        }

        // A startup asset by address; null when it does not exist.
        public static T Get<T>(string address) where T : Object
        {
            if (EditorMode)
            {
                core ??= new AssetScope();
                core.LoadNow(address);
            }
            else if (!ready)
            {
                Debug.LogError($"启动资源尚未加载完成，无法读取 {address}。");
                return null;
            }
            return core.Get<T>(address);
        }

        public static T[] GetAll<T>(string folder) where T : Object
        {
            if (EditorMode)
            {
                core ??= new AssetScope();
                core.LoadNow(CoreLabel);
            }
            return core != null ? core.GetAll<T>(folder) : Array.Empty<T>();
        }

        // Whether any Addressables entry has this address, without loading it.
        public static bool Has(string address)
        {
            if (string.IsNullOrEmpty(address)) return false;
            if (EditorMode)
            {
                foreach (var _ in EditorLoader(address)) return true;
                return false;
            }
            foreach (var locator in Addressables.ResourceLocators)
                if (locator.Locate(address, typeof(Object), out _)) return true;
            return false;
        }
    }
}
