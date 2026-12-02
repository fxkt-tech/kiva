using System;
using System.Collections.Generic;
using UnityEngine;
using Kiva.Core;

namespace Kiva.Lobby
{
    [CreateAssetMenu(menuName = "Kiva/机型", fileName = "Mech")]
    public sealed class MechDefinition : ScriptableObject
    {
        // Character content without a mech profile.
        internal const string DefaultFolder = "Vermilion";

        [Serializable]
        public struct Mount
        {
            [SerializeField] ModuleDefinition module;
            [SerializeField] Transform visual;
            public ModuleDefinition Module => module;
            public Transform Visual => visual;
        }

        [Serializable]
        internal struct GaitSpeeds
        {
            // Ground speed in metres per second at each loop's original playback rate.
            public float walk, armedWalk, run, sprint;
        }

        [Serializable]
        internal struct StopTravel
        {
            public AnimationClip clip;
            // Cumulative forward distance in metres, sampled at the clip's frame rate.
            public float[] distance;
        }

        [SerializeField] string title, role;
        [SerializeField] Transform[] hull = Array.Empty<Transform>();
        [SerializeField] Mount[] mounts = Array.Empty<Mount>();
        [SerializeField] Vector2 viewAngles;
        [SerializeField] Texture2D profileMarks;
        [SerializeField] string designation;
        [SerializeField] string overviewEntrance, overviewIdle, voiceFolder, introductionVoice;
        [SerializeField] string assetFolder = "Vermilion", actionPrefix = "a_actor_azrila_", swordPath = "Modules/SunderedPrince";
        [SerializeField] Vector4[] swordStrikeTimings = Array.Empty<Vector4>();
        [SerializeField] Vector4 swordDashTiming, swordAirTiming;
        [SerializeField] Vector2[] forwardDodgeTravel = Array.Empty<Vector2>(), backDodgeTravel = Array.Empty<Vector2>();
        [SerializeField] GaitSpeeds gaitSpeeds;
        [SerializeField] StopTravel[] groundStops = Array.Empty<StopTravel>();
        [Header("总览展示数据")]
        [SerializeField, Range(1, 6)] int rarity = 6;
        [SerializeField, Min(1)] int level = 1;
        [SerializeField, Range(0, 4)] int promotion;
        [SerializeField, Range(0, 5)] int potential;
        [SerializeField] string[] traits = Array.Empty<string>(), talents = Array.Empty<string>();
        [SerializeField] int strength, agility, intellect, will, health, attack, defense;
        [SerializeField] int[] skillRanks = Array.Empty<int>();

        public string Title => title;
        internal Texture2D Portrait => GameAssets.Get<Texture2D>("UI/MechPortraits/" + name);
        public string Role => role;
        public Mount[] Mounts => mounts;
        public Vector2 ViewAngles => viewAngles;
        public Texture2D ProfileMarks => profileMarks;
        public string Designation => designation;
        public string OverviewEntrance => overviewEntrance;
        public string OverviewIdle => overviewIdle;
        public string VoiceFolder => voiceFolder;
        public string IntroductionVoice => introductionVoice;
        internal string AssetFolder => assetFolder;
        internal string ActionPrefix => actionPrefix;
        internal Vector4[] SwordStrikeTimings => swordStrikeTimings;
        internal Vector4 SwordDashTiming => swordDashTiming;
        internal Vector4 SwordAirTiming => swordAirTiming;
        internal Vector2[] ForwardDodgeTravel => forwardDodgeTravel;
        internal Vector2[] BackDodgeTravel => backDodgeTravel;
        internal GaitSpeeds StrideSpeeds => gaitSpeeds;
        internal StopTravel[] GroundStops => groundStops;
        internal ModuleDefinition Sword => GameAssets.Get<ModuleDefinition>(swordPath);
        internal string ModelAddress => assetFolder + "/Model";
        // The character model is local content and may be absent from this checkout.
        internal bool HasCharacterModel => GameAssets.Has(ModelAddress);
        internal static MechDefinition Selected => string.IsNullOrEmpty(GameSettings.Current.activeMech)
            ? null : GameAssets.Get<MechDefinition>("Mechs/" + GameSettings.Current.activeMech);
        // The selected mech if its model is present; null plays the default character.
        internal static MechDefinition Playable
        {
            get
            {
                var mech = Selected;
                return mech && mech.HasCharacterModel ? mech : null;
            }
        }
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
