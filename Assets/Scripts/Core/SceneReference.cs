using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kiva.Core
{
    // A scene picked in the inspector. The GUID survives renames and moves; the path is what
    // the player loads. SceneReferenceDrawer and the build check keep the two in step.
    [Serializable]
    public sealed class SceneReference
    {
        [SerializeField] string guid;
        [SerializeField] string path;

        public SceneReference() { }

        public SceneReference(string guid, string path)
        {
            this.guid = guid;
            this.path = path;
        }

        public string Guid => guid;
        public string Path => path;
        public bool IsEmpty => string.IsNullOrEmpty(path);

        // -1 when the scene is missing from the build list or disabled there.
        public int BuildIndex => IsEmpty ? -1 : SceneUtility.GetBuildIndexByScenePath(path);

        public override string ToString() => IsEmpty ? "(none)" : path;
    }
}
