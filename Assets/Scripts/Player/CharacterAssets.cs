using System;
using System.Collections.Generic;
using UnityEngine;
using Kiva.Core;
using Kiva.Lobby;

namespace Kiva.Player
{
    // The playable character's content for one level: which mech plays (null: the default
    // character) and everything its model, motion, sword and audio read. Whoever builds the
    // level owns it and disposes it when the level goes away.
    public sealed class CharacterAssets : IDisposable
    {
        CharacterAssets(MechDefinition profile) => Profile = profile;

        public MechDefinition Profile { get; }
        public AssetScope Assets { get; } = new AssetScope();

        // Progress, when given, hears 0..1 as the character's content arrives.
        public static async Awaitable<CharacterAssets> LoadAsync(Action<float> progress = null)
        {
            var character = new CharacterAssets(MechDefinition.Playable);
            await character.Assets.LoadAsync(progress, Keys(character.Profile));
            return character;
        }

        // For editor tools and tests that build a level without waiting.
        public static CharacterAssets LoadNow()
        {
            var character = new CharacterAssets(MechDefinition.Playable);
            character.Assets.LoadNow(Keys(character.Profile));
            return character;
        }

        public void Dispose() => Assets.Dispose();

        static string[] Keys(MechDefinition mech)
        {
            string folder = mech ? mech.AssetFolder : MechDefinition.DefaultFolder;
            var keys = new List<string>
            {
                folder, folder + "/Locomotion", folder + "/Actions", folder + "/GroundMotion",
                folder + "/AttackAudio", folder + "/AttackVisuals", folder + "/MovementVoice",
                PlayerAudio.MovementAudio, VermilionGroundAnimation.SharedAudio
            };
            if (!mech)
            {
                keys.Add(folder + "/SwordMotion");
                keys.AddRange(VermilionSword.DefaultVoices);
            }
            return keys.ToArray();
        }
    }
}
