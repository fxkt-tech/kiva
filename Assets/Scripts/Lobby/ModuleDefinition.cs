using System;
using UnityEngine;
using Kiva.Core;

namespace Kiva.Lobby
{
    [CreateAssetMenu(menuName = "Kiva/模块", fileName = "Module")]
    public sealed class ModuleDefinition : ScriptableObject
    {
        internal const string SunderedPrincePath = "Modules/SunderedPrince";
        internal bool IsWeapon => sword;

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
        [Tooltip("角色专属武器：不在道具列表里单独列出，卡片使用 UI/WeaponArt 下的同名图。")]
        [SerializeField] bool sword;
        [SerializeField] Vector3 gripPosition = new Vector3(-.008f, .049f, .031f);
        [SerializeField] Quaternion gripRotation = new Quaternion(-.474f, .877f, .068f, .046f).normalized;
        [SerializeField] Vector2 bladeReach = new Vector2(.22f, 1.49f);
        [SerializeField] bool twoHanded = true;
        [SerializeField, Min(.1f)] float practiceDistance = 1.9f;
        [SerializeField] Entry[] controls = Array.Empty<Entry>(), specifications = Array.Empty<Entry>();

        public string Title => title;
        public string Category => category;
        public string Description => description;
        public Texture2D Cover
        {
            get
            {
                var art = IsWeapon ? GameAssets.Get<Texture2D>("UI/WeaponArt/" + name) : null;
                return art ? art : cover;
            }
        }
        public MeshRenderer[] ModelParts => modelParts;
        public Vector2 ViewAngles => viewAngles;
        internal Vector3 GripPosition => gripPosition;
        internal Quaternion GripRotation => gripRotation;
        internal Vector2 BladeReach => bladeReach;
        internal bool TwoHanded => twoHanded;
        internal float PracticeDistance => practiceDistance;
        internal Transform AttachSword(Transform wrist, int layer)
        {
            var part = modelParts[0].transform;
            var swordModel = Instantiate(part.gameObject, wrist).transform;
            swordModel.name = title;
            foreach (var child in swordModel.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = layer;
            swordModel.SetLocalPositionAndRotation(gripPosition, gripRotation * part.localRotation);
            return swordModel;
        }

        public Entry[] Controls => controls;
        public Entry[] Specifications => specifications;
    }
}
