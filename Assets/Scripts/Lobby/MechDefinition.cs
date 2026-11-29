using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kiva.Lobby
{
    [CreateAssetMenu(menuName = "Kiva/机型", fileName = "Mech")]
    public sealed class MechDefinition : ScriptableObject
    {
        [Serializable]
        public struct Mount
        {
            [SerializeField] ModuleDefinition module;
            [SerializeField] Transform visual;
            public ModuleDefinition Module => module;
            public Transform Visual => visual;
        }

        [SerializeField] string title, role;
        [SerializeField] Transform[] hull;
        [SerializeField] Mount[] mounts;
        [SerializeField] Vector2 viewAngles;
        [SerializeField] Texture2D profileMarks;
        [SerializeField] string designation;
        [SerializeField] string overviewEntrance, overviewIdle, voiceFolder, introductionVoice;
        [Header("总览展示数据")]
        [SerializeField, Range(1, 6)] int rarity = 6;
        [SerializeField, Min(1)] int level = 1;
        [SerializeField, Range(0, 4)] int promotion;
        [SerializeField, Range(0, 5)] int potential;
        [SerializeField] string[] traits = Array.Empty<string>(), talents = Array.Empty<string>();
        [SerializeField] int strength, agility, intellect, will, health, attack, defense;
        [SerializeField] int[] skillRanks = Array.Empty<int>();

        public string Title => title;
        public string Role => role;
        public Mount[] Mounts => mounts;
        public Vector2 ViewAngles => viewAngles;
        public Texture2D ProfileMarks => profileMarks;
        public string Designation => designation;
        public string OverviewEntrance => overviewEntrance;
        public string OverviewIdle => overviewIdle;
        public string VoiceFolder => voiceFolder;
        public string IntroductionVoice => introductionVoice;
        public int Rarity => rarity;
        public int Level => level;
        public int Promotion => promotion;
        public int Potential => potential;
        public IReadOnlyList<string> Traits => traits;
        public IReadOnlyList<string> Talents => talents;
        public int Strength => strength;
        public int Agility => agility;
        public int Intellect => intellect;
        public int Will => will;
        public int Health => health;
        public int Attack => attack;
        public int Defense => defense;
        public IReadOnlyList<int> SkillRanks => skillRanks;

        public IEnumerable<MeshRenderer> HullMeshes()
        {
            foreach (var root in hull)
                foreach (var mesh in VisibleParts(root)) yield return mesh;
        }

        static IEnumerable<MeshRenderer> VisibleParts(Transform root)
        {
            if (!root) yield break;
            if (root.TryGetComponent<MeshRenderer>(out var renderer) && renderer.enabled) yield return renderer;
            foreach (Transform child in root)
                if (child.gameObject.activeSelf)
                    foreach (var part in VisibleParts(child)) yield return part;
        }
    }
}
