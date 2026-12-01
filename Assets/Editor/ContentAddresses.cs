using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kiva.Core;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kiva.EditorTools
{
    // Keeps Addressables entries in step with the two content folders, so adding a file there
    // is enough to make it loadable. Address = path under the folder without the extension.
    //
    // Assets/Content            → group Core, label "core" (loaded at startup).
    // Assets/LocalAssets/Content → group Characters, labelled by folder ("Laevat/Actions"),
    //                              except Mechs/ and Modules/, which are "core".
    //
    // LocalAssets is not in git, so the Characters group asset lives inside it as well.
    [InitializeOnLoad]
    public sealed class ContentAddresses : AssetPostprocessor
    {
        const string CoreRoot = "Assets/Content/";
        const string LocalRoot = "Assets/LocalAssets/Content/";
        const string CoreGroup = "Core";
        const string LocalGroup = "Characters";
        const string LocalGroupFolder = "Assets/LocalAssets/AddressableGroups";
        static readonly string[] CoreFolders = { "Mechs", "Modules" };
        const string SettingsPath = "Assets/AddressableAssetsData/AddressableAssetSettings.asset";
        static bool queued;

        static ContentAddresses() => GameAssets.EditorLoader = LoadInEditor;

        [MenuItem("Kiva/资源/同步 Addressables 地址")]
        static void SyncFromMenu() => Sync(true);

        // Batchmode entry: Unity -batchmode -executeMethod Kiva.EditorTools.ContentAddresses.SyncBatch
        public static void SyncBatch()
        {
            Sync(true);
            AssetDatabase.SaveAssets();
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (queued || !imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(InContent)) return;
            queued = true;
            EditorApplication.delayCall += () =>
            {
                queued = false;
                Sync(false);
            };
        }

        static bool InContent(string path) =>
            path.StartsWith(CoreRoot, StringComparison.Ordinal) || path.StartsWith(LocalRoot, StringComparison.Ordinal);

        public static void Sync(bool report)
        {
            // The settings are registered in ProjectSettings/EditorBuildSettings; if that entry is
            // lost, reattach the existing asset instead of creating a second set.
            if (!AddressableAssetSettingsDefaultObject.Settings &&
                AssetDatabase.LoadAssetAtPath<AddressableAssetSettings>(SettingsPath) is var existing && existing)
                AddressableAssetSettingsDefaultObject.Settings = existing;
            var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            var core = Group(settings, CoreGroup, BundledAssetGroupSchema.BundlePackingMode.PackTogether);
            settings.DefaultGroup = core;
            int changed = SyncRoot(settings, core, CoreRoot, _ => GameAssets.CoreLabel);
            if (AssetDatabase.IsValidFolder(LocalRoot.TrimEnd('/')))
            {
                var local = Group(settings, LocalGroup, BundledAssetGroupSchema.BundlePackingMode.PackTogetherByLabel);
                KeepGroupLocal(local);
                changed += SyncRoot(settings, local, LocalRoot, LocalLabel);
            }
            if (changed > 0)
                settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
            if (report || changed > 0) Debug.Log($"Addressables 地址已同步，变更 {changed} 项。");
        }

        // Characters/Laevat/Actions/x.anim → "Laevat/Actions"; Laevat/Model.fbx → "Laevat".
        static string LocalLabel(string relative)
        {
            var parts = relative.Split('/');
            if (CoreFolders.Contains(parts[0])) return GameAssets.CoreLabel;
            return parts.Length <= 2 ? parts[0] : parts[0] + "/" + parts[1];
        }

        static int SyncRoot(AddressableAssetSettings settings, AddressableAssetGroup group, string root,
            Func<string, string> label)
        {
            int changed = 0;
            var wanted = new HashSet<string>();
            var addresses = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var guid in AssetDatabase.FindAssets("", new[] { root.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(path) || !path.StartsWith(root, StringComparison.Ordinal)) continue;
                var relative = path.Substring(root.Length);
                var address = Path.ChangeExtension(relative, null);
                if (addresses.TryGetValue(address, out var other))
                {
                    Debug.LogWarning($"Addressables 地址 {address} 重复：{other} 与 {path}，后者未登记。");
                    continue;
                }
                addresses[address] = path;
                wanted.Add(guid);
                var entry = settings.FindAssetEntry(guid);
                if (entry == null || entry.parentGroup != group)
                {
                    entry = settings.CreateOrMoveEntry(guid, group, false, false);
                    changed++;
                }
                if (entry.address != address)
                {
                    entry.SetAddress(address, false);
                    changed++;
                }
                string tag = label(relative);
                if (entry.labels.Count != 1 || !entry.labels.Contains(tag))
                {
                    settings.AddLabel(tag, false);
                    foreach (var old in entry.labels.ToArray()) entry.SetLabel(old, false, false, false);
                    entry.SetLabel(tag, true, true, false);
                    changed++;
                }
            }
            foreach (var entry in group.entries.ToArray())
                if (!wanted.Contains(entry.guid))
                {
                    group.Settings.RemoveAssetEntry(entry.guid, false);
                    changed++;
                }
            return changed;
        }

        static AddressableAssetGroup Group(AddressableAssetSettings settings, string name,
            BundledAssetGroupSchema.BundlePackingMode packing)
        {
            var group = settings.FindGroup(name) ??
                settings.CreateGroup(name, false, false, false, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            var bundles = group.GetSchema<BundledAssetGroupSchema>() ?? group.AddSchema<BundledAssetGroupSchema>(false);
            if (bundles.BundleMode != packing)
            {
                bundles.BundleMode = packing;
                EditorUtility.SetDirty(bundles);
            }
            return group;
        }

        // Move the Characters group and its schemas next to the content they describe.
        static void KeepGroupLocal(AddressableAssetGroup group)
        {
            if (!AssetDatabase.IsValidFolder(LocalGroupFolder))
                AssetDatabase.CreateFolder("Assets/LocalAssets", Path.GetFileName(LocalGroupFolder));
            foreach (Object asset in group.Schemas.Cast<Object>().Prepend(group))
            {
                var path = AssetDatabase.GetAssetPath(asset);
                if (string.IsNullOrEmpty(path) || path.StartsWith(LocalGroupFolder + "/", StringComparison.Ordinal)) continue;
                var error = AssetDatabase.MoveAsset(path, LocalGroupFolder + "/" + Path.GetFileName(path));
                if (!string.IsNullOrEmpty(error)) Debug.LogWarning($"无法移动 {path}：{error}");
            }
        }

        // Edit-mode resolution for GameAssets and AssetScope: a key is a label or an address.
        static IEnumerable<(string address, Object asset)> LoadInEditor(string key)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (!settings) yield break;
            foreach (var group in settings.groups)
            {
                if (!group) continue;
                foreach (var entry in group.entries)
                    if (entry.address == key || entry.labels.Contains(key))
                    {
                        var asset = AssetDatabase.LoadMainAssetAtPath(entry.AssetPath);
                        if (asset) yield return (entry.address, asset);
                    }
            }
        }
    }
}
