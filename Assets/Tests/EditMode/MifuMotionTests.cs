using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Kiva.Tests
{
    public sealed class MifuMotionTests
    {
        GameObject model;

        [SetUp]
        public void SetUp()
        {
            var prefab = TestContent.Load<GameObject>("Mifu/Model");
            if (!prefab) Assert.Ignore("需要本地弭弗资源包");
            model = Object.Instantiate(prefab);
        }

        [TearDown]
        public void TearDown()
        {
            if (model) Object.DestroyImmediate(model);
        }

        Transform Joint(string name) =>
            model.GetComponentsInChildren<Transform>(true).Single(joint => joint.name == name);

        [TestCase("Locomotion/walk_loop")]
        [TestCase("Locomotion/run_loop")]
        [TestCase("GroundMotion/a_actor_lady_sprint_loop")]
        public void GaitAnimatesMifusHairAndSleeve(string path)
        {
            var clip = TestContent.Load<AnimationClip>("Mifu/" + path);
            Assert.That(clip, Is.Not.Null);
            var hair = Joint("hairD_02_jnt");
            var sleeve = Joint("L_sleeveC_02_jnt");
            clip.SampleAnimation(model, 0);
            var startHair = hair.localRotation;
            var startSleeve = sleeve.localRotation;
            float hairAngle = 0, sleeveAngle = 0;
            for (int i = 1; i < 16; i++)
            {
                clip.SampleAnimation(model, clip.length * i / 16);
                hairAngle = Mathf.Max(hairAngle, Quaternion.Angle(startHair, hair.localRotation));
                sleeveAngle = Mathf.Max(sleeveAngle, Quaternion.Angle(startSleeve, sleeve.localRotation));
            }
            Assert.That(hairAngle, Is.GreaterThan(5f));
            Assert.That(sleeveAngle, Is.GreaterThan(10f));
        }

        [Test]
        public void WeaponShowcaseUsesOriginalGripOffset()
        {
            var clip = TestContent.Load<AnimationClip>("Mifu/Actions/a_actor_mifu_ui_overview_weapon_loop_01");
            Assert.That(clip, Is.Not.Null);
            var wrist = Joint("手首.R");
            var sword = new GameObject("赤缨").transform;
            sword.SetParent(wrist, false);
            clip.SampleAnimation(model, clip.length * .5f);
            Assert.That(Vector3.Distance(wrist.position, sword.position), Is.EqualTo(.221f).Within(.002f));
        }

        [Test]
        public void ArchiveReactionMovesEyelidsAndScalesPupils()
        {
            var clip = TestContent.Load<AnimationClip>("Mifu/Actions/a_actor_mifu_ui_relax_react");
            Assert.That(clip, Is.Not.Null);
            var lid = Joint("眼4.L");
            var pupil = Joint("瞳.L");
            clip.SampleAnimation(model, 0);
            var startLid = lid.localPosition;
            float travel = 0, minScale = pupil.localScale.x;
            for (int i = 1; i < 80; i++)
            {
                clip.SampleAnimation(model, clip.length * i / 80);
                travel = Mathf.Max(travel, Vector3.Distance(startLid, lid.localPosition));
                minScale = Mathf.Min(minScale, pupil.localScale.x);
            }
            Assert.That(travel, Is.GreaterThan(.005f));
            Assert.That(minScale, Is.LessThan(.85f));
        }
    }
}
