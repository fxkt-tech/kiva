using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Kiva.EditorTools;
using Kiva.Lobby;
using Kiva.Workshop;

namespace Kiva.Tests
{
    // Catches content mistakes that otherwise show up only as a dead button or a failed load.
    public sealed class LevelSetupTests
    {
        [Test]
        public void EveryLevelEntryPointsAtABuildScene()
        {
            var problems = SceneReferenceAudit.LevelProblems();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void EveryLobbyCardHasALevel()
        {
            var selection = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/LobbyLevelSelection.prefab");
            var cards = selection.GetComponentsInChildren<LobbyLevelCard>(true);
            Assert.That(cards, Is.Not.Empty);
            foreach (var card in cards)
            {
                Assert.That(card.Level, Is.Not.Null, card.name + " 没有关卡入口");
                Assert.That(card.Level.Scene.BuildIndex, Is.GreaterThanOrEqualTo(0), card.name);
            }
        }

        [Test]
        public void EveryGameplaySceneCanReturnToTheLobby()
        {
            foreach (var build in EditorBuildSettings.scenes)
            {
                if (!build.enabled || !build.path.Contains("/Gameplay_")) continue;
                var scene = EditorSceneManager.OpenScene(build.path, OpenSceneMode.Additive);
                try
                {
                    int found = 0;
                    foreach (var root in scene.GetRootGameObjects())
                        foreach (var gameplay in root.GetComponentsInChildren<GameplayScene>(true))
                        {
                            found++;
                            Assert.That(SceneReferenceAudit.Check(gameplay.Lobby, true), Is.Null, build.path);
                        }
                    Assert.That(found, Is.EqualTo(1), build.path + " 应当只有一个 GameplayScene");
                }
                finally { EditorSceneManager.CloseScene(scene, true); }
            }
        }
    }
}
