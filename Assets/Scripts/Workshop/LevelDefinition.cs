using UnityEngine;
using Kiva.Core;

namespace Kiva.Workshop
{
    // What the lobby needs to offer a level: the scene to load, its stage and its cover art.
    [CreateAssetMenu(menuName = "纸坊/关卡入口")]
    public sealed class LevelDefinition : ScriptableObject
    {
        [SerializeField] SceneReference scene = new SceneReference();
        [SerializeField] WorkshopLevel stage;
        [SerializeField] Texture cover;

        public SceneReference Scene => scene;
        public WorkshopLevel Stage => stage;
        public Texture Cover => cover;
        public string Title => stage && !string.IsNullOrEmpty(stage.title) ? stage.title : name;
    }
}
