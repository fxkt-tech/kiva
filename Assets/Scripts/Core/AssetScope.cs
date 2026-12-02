using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using Object = UnityEngine.Object;

namespace Kiva.Core
{
    // A set of Addressables loads with one owner. Load labels or addresses asynchronously,
    // read the results synchronously by address, and Dispose to release them all.
    //
    // An address is the asset's path under Assets/Content (or Assets/LocalAssets/Content)
    // without its extension, e.g. "Laevat/Locomotion/walk_loop". Each asset carries its
    // folder label: the first two path segments ("Laevat/Locomotion"), or the first one for
    // files at the top of a character folder ("Laevat"). Startup assets are labelled "core".
    public sealed class AssetScope : IDisposable
    {
        readonly Dictionary<string, Object> assets = new(StringComparer.Ordinal);
        readonly List<AsyncOperationHandle> handles = new();
        readonly HashSet<string> requested = new(StringComparer.Ordinal);
        readonly HashSet<string> loading = new(StringComparer.Ordinal);
        bool disposed;

        public bool IsDisposed => disposed;

        // Loads every asset under the given labels or addresses. Unknown keys load nothing,
        // so missing local content behaves like a missing file did under Resources.
        public async Awaitable LoadAsync(params string[] keys) => await LoadAsync(null, keys);

        // Report, when given, hears how many of the assets this call had to load have arrived,
        // one call per asset, so a loading screen can show the real amount of work left.
        public async Awaitable LoadAsync(Action<float> report, params string[] keys)
        {
            var missing = Unrequested(keys);
            if (missing.Count > 0 && !disposed)
            {
                if (UseEditorLoader)
                {
                    LoadFromEditor(missing);
                    report?.Invoke(1f);
                    return;
                }
                foreach (var key in missing) loading.Add(key);
                try
                {
                    var locate = Addressables.LoadResourceLocationsAsync((IEnumerable<object>)missing,
                        Addressables.MergeMode.Union, typeof(Object));
                    var locations = await locate.Task;
                    var pending = Begin(locations);
                    Addressables.Release(locate);
                    int arrived = 0;
                    foreach (var (address, handle) in pending)
                    {
                        await handle.Task;
                        if (disposed) return;
                        if (handle.Status == AsyncOperationStatus.Succeeded) assets[address] = handle.Result;
                        if (pending.Count > 0) report?.Invoke((float)++arrived / pending.Count);
                    }
                }
                finally
                {
                    foreach (var key in missing) loading.Remove(key);
                }
            }
            // Another caller may still be loading some of these keys.
            while (!disposed && Pending(keys)) await Awaitable.NextFrameAsync();
            report?.Invoke(1f);
        }

        public async Awaitable<T> LoadAsync<T>(string address) where T : Object
        {
            await LoadAsync(new[] { address });
            return Get<T>(address);
        }

        // Blocks until loaded. For editor tools and tests that cannot wait a frame;
        // game code uses LoadAsync.
        public void LoadNow(params string[] keys)
        {
            var missing = Unrequested(keys);
            if (missing.Count == 0 || disposed) return;
            if (UseEditorLoader)
            {
                LoadFromEditor(missing);
                return;
            }
            var locate = Addressables.LoadResourceLocationsAsync((IEnumerable<object>)missing,
                Addressables.MergeMode.Union, typeof(Object));
            var pending = Begin(locate.WaitForCompletion());
            Addressables.Release(locate);
            foreach (var (address, handle) in pending)
            {
                var asset = handle.WaitForCompletion();
                if (asset) assets[address] = asset;
            }
        }

        public T Get<T>(string address) where T : Object =>
            address != null && assets.TryGetValue(address, out var asset) ? asset as T : null;

        // Loaded assets under a folder (recursive), ordered by address.
        public T[] GetAll<T>(string folder) where T : Object
        {
            string prefix = folder.EndsWith("/", StringComparison.Ordinal) ? folder : folder + "/";
            var found = new List<KeyValuePair<string, Object>>();
            foreach (var pair in assets)
                if (pair.Key.StartsWith(prefix, StringComparison.Ordinal) && pair.Value is T) found.Add(pair);
            found.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            var result = new T[found.Count];
            for (int i = 0; i < result.Length; i++) result[i] = (T)found[i].Value;
            return result;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var handle in handles)
            {
                if (!handle.IsValid()) continue;
                if (handle.IsDone) Addressables.Release(handle);
                else handle.Completed += Addressables.Release;
            }
            handles.Clear();
            assets.Clear();
        }

        static bool UseEditorLoader => GameAssets.EditorLoader != null && !Application.isPlaying;

        List<string> Unrequested(string[] keys)
        {
            var missing = new List<string>();
            foreach (var key in keys)
                if (!string.IsNullOrEmpty(key) && requested.Add(key)) missing.Add(key);
            return missing;
        }

        bool Pending(string[] keys)
        {
            foreach (var key in keys)
                if (key != null && loading.Contains(key)) return true;
            return false;
        }

        List<(string address, AsyncOperationHandle<Object> handle)> Begin(IList<IResourceLocation> locations)
        {
            var pending = new List<(string, AsyncOperationHandle<Object>)>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var location in locations)
            {
                var address = location.PrimaryKey;
                if (assets.ContainsKey(address) || !seen.Add(address)) continue;
                var handle = Addressables.LoadAssetAsync<Object>(location);
                handles.Add(handle);
                pending.Add((address, handle));
            }
            return pending;
        }

        void LoadFromEditor(List<string> keys)
        {
            foreach (var key in keys)
                foreach (var (address, asset) in GameAssets.EditorLoader(key))
                    if (asset) assets[address] = asset;
        }
    }
}
