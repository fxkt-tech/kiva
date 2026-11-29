using System;
using UnityEngine;

namespace Kiva.Lobby
{
    [CreateAssetMenu(menuName = "Kiva/模块", fileName = "Module")]
    public sealed class ModuleDefinition : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            [SerializeField] string label, value;
            public string Label => label;
            public string Value => value;
        }

        [SerializeField] string title, category;
        [SerializeField, TextArea] string description;
        [SerializeField] Texture2D cover;
        [Tooltip("从模型预制体选择用于展示的静态网格，排除尾焰等运行时特效。")]
        [SerializeField] MeshRenderer[] modelParts;
        [SerializeField] Vector2 viewAngles = new Vector2(28, -12);
        [SerializeField] Entry[] controls = Array.Empty<Entry>(), specifications = Array.Empty<Entry>();

        public string Title => title;
        public string Category => category;
        public string Description => description;
        public Texture2D Cover => cover;
        public MeshRenderer[] ModelParts => modelParts;
        public Vector2 ViewAngles => viewAngles;
        public Entry[] Controls => controls;
        public Entry[] Specifications => specifications;
    }
}
