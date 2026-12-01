using System.Collections;
using System.Linq;
using Kiva.Core;
using Kiva.Player;
using Kiva.Workshop;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kiva.Tests
{
    public sealed class CharacterFieldLightingTests
    {
        [UnityTest]
        public IEnumerator ArenaSkylightAndPointLightsReachLaevatsFace()
        {
            while (!GameAssets.Ready) yield return null;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !GameAssets.Has("Laevat/OverviewStudio"))
                Assert.Ignore("Requires graphics and the local Laevat materials.");

            var previousMech = GameSettings.Current.activeMech;
            Camera camera = null;
            Light lamp = null;
            var target = new RenderTexture(800, 840, 24);
            var sample = new Texture2D(3, 3, TextureFormat.RGB24, false);
            try
            {
                GameSettings.Current.activeMech = "Laevatain";
                yield return SceneManager.LoadSceneAsync("Gameplay_02_DomedArena");
                WorkshopMotor motor;
                var timeout = Time.realtimeSinceStartup + 15;
                do
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(timeout));
                    yield return null;
                    motor = Object.FindAnyObjectByType<WorkshopMotor>();
                }
                while (!motor || !motor.Eyes || !motor.Grounded);
                Object.FindAnyObjectByType<FerryPuzzle>().CollectInput = _ => {};
                camera = motor.Eyes;
                camera.targetTexture = target;
                motor.InputFrame(new WorkshopInput { turn = new Vector2(180, 0) });
                var skin = motor.GetComponentInChildren<VermilionBird>().GetComponentInChildren<SkinnedMeshRenderer>();
                Assert.That(skin.sharedMaterials.Any(m => m.name == "Laevat_00"));
                var left = skin.bones.Single(t => t && t.name == "目.L");
                var right = skin.bones.Single(t => t && t.name == "目.R");

                Color Cheek()
                {
                    Vector2 a = camera.WorldToScreenPoint(left.position), b = camera.WorldToScreenPoint(right.position);
                    var center = (a + b) * .5f + Vector2.down * (Vector2.Distance(a, b) * .5f);
                    var previous = RenderTexture.active;
                    try
                    {
                        RenderTexture.active = target;
                        sample.ReadPixels(new Rect(Mathf.RoundToInt(center.x) - 1, Mathf.RoundToInt(center.y) - 1, 3, 3), 0, 0);
                        return sample.GetPixels().Aggregate(Color.clear, (sum, p) => sum + p) / 9;
                    }
                    finally { RenderTexture.active = previous; }
                }

                yield return null;
                yield return null;
                Assert.That(Cheek().grayscale, Is.GreaterThan(.48f), "Face in the arena's ambient light");

                lamp = new GameObject("Character lighting test").AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.range = 4;
                lamp.intensity = 2;
                lamp.transform.position = (left.position + right.position) * .5f - camera.transform.forward * .9f;
                lamp.color = Color.red;
                yield return null;
                yield return null;
                var warm = Cheek();
                lamp.color = Color.blue;
                yield return null;
                yield return null;
                var cool = Cheek();
                Assert.That(warm.r - cool.r, Is.GreaterThan(.15f));
                Assert.That(cool.b - warm.b, Is.GreaterThan(.15f));
            }
            finally
            {
                GameSettings.Current.activeMech = previousMech;
                if (camera) camera.targetTexture = null;
                if (lamp) Object.Destroy(lamp.gameObject);
                Object.Destroy(sample);
                Object.Destroy(target);
            }
        }
    }
}
