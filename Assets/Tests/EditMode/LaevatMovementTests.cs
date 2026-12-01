using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Kiva.Tests
{
    public sealed class LaevatMovementTests
    {
        // Shoulder-to-elbow and shoulder-to-wrist directions from the 60 Hz source skeleton, in model space.
        static IEnumerable SourcePoses()
        {
            yield return new TestCaseData("idle_loop", 60,
                new Vector3(-0.4476f, -0.8931f, -0.0456f), new Vector3(-0.4429f, -0.8934f, 0.0750f),
                new Vector3(0.4152f, -0.8883f, -0.1964f), new Vector3(0.4662f, -0.8834f, -0.0483f));
            yield return new TestCaseData("a_actor_laevat_idle_to_relax", 75,
                new Vector3(-0.2875f, -0.8714f, 0.3975f), new Vector3(0.0628f, -0.7235f, 0.6875f),
                new Vector3(0.2619f, -0.8844f, -0.3862f), new Vector3(0.3781f, -0.8909f, -0.2517f));
            yield return new TestCaseData("a_actor_laevat_relax_loop", 55,
                new Vector3(-0.5011f, -0.8636f, -0.0551f), new Vector3(0.3627f, -0.7984f, 0.4806f),
                new Vector3(0.3325f, -0.8530f, -0.4022f), new Vector3(0.4937f, -0.8488f, -0.1892f));
            yield return new TestCaseData("walk_start", 14,
                new Vector3(-0.2870f, -0.9282f, -0.2369f), new Vector3(-0.2830f, -0.9467f, -0.1537f),
                new Vector3(0.3367f, -0.9410f, -0.0340f), new Vector3(0.3237f, -0.9340f, 0.1509f));
            yield return new TestCaseData("walk_start", 71,
                new Vector3(-0.2790f, -0.9550f, -0.1011f), new Vector3(-0.2568f, -0.9643f, 0.0652f),
                new Vector3(0.3309f, -0.9398f, -0.0858f), new Vector3(0.3258f, -0.9449f, 0.0323f));
            yield return new TestCaseData("walk_stop", 17,
                new Vector3(-0.3440f, -0.9160f, 0.2062f), new Vector3(-0.2498f, -0.8727f, 0.4195f),
                new Vector3(0.2261f, -0.9239f, -0.3087f), new Vector3(0.2594f, -0.9436f, -0.2058f));
            yield return new TestCaseData("walk_stop", 112,
                new Vector3(-0.3000f, -0.9516f, -0.0667f), new Vector3(-0.2888f, -0.9556f, 0.0583f),
                new Vector3(0.3046f, -0.9392f, -0.1586f), new Vector3(0.3501f, -0.9367f, 0.0081f));
            yield return new TestCaseData("run_start", 15,
                new Vector3(-0.3753f, -0.9014f, -0.2158f), new Vector3(-0.0397f, -0.9653f, 0.2583f),
                new Vector3(0.0570f, -0.3782f, -0.9240f), new Vector3(0.3236f, -0.7270f, -0.6056f));
            yield return new TestCaseData("run_start", 46,
                new Vector3(-0.3993f, -0.9080f, -0.1267f), new Vector3(-0.0127f, -0.5904f, 0.8070f),
                new Vector3(0.1845f, -0.3981f, -0.8986f), new Vector3(0.4039f, -0.7117f, -0.5747f));
            yield return new TestCaseData("run_stop", 14,
                new Vector3(-0.1746f, -0.4068f, -0.8967f), new Vector3(-0.6068f, -0.7547f, -0.2496f),
                new Vector3(0.4464f, -0.8798f, 0.1637f), new Vector3(-0.1706f, -0.4478f, 0.8777f));
            yield return new TestCaseData("run_stop", 65,
                new Vector3(-0.3200f, -0.9193f, -0.2290f), new Vector3(-0.3401f, -0.9403f, 0.0078f),
                new Vector3(0.2566f, -0.9535f, -0.1578f), new Vector3(0.2864f, -0.9578f, 0.0221f));
        }

        [TestCaseSource(nameof(SourcePoses))]
        public void MovementFollowsBothSourceArms(string clipName, int frame,
            Vector3 leftElbow, Vector3 leftWrist, Vector3 rightElbow, Vector3 rightWrist)
        {
            var prefab = TestContent.Load<GameObject>("Laevat/Model");
            if (!prefab) Assert.Ignore("The local character pack is not installed.");
            var clip = TestContent.Load<AnimationClip>("Laevat/Locomotion/" + clipName);
            Assert.That(clip, Is.Not.Null);
            var model = Object.Instantiate(prefab);
            try
            {
                clip.SampleAnimation(model, frame / 60f);
                var bones = model.GetComponentsInChildren<Transform>(true);
                void CheckArm(string side, Vector3 elbow, Vector3 wrist)
                {
                    Vector3 Joint(string name) =>
                        model.transform.InverseTransformPoint(bones.Single(b => b.name == name + "." + side).position);
                    var shoulder = Joint("腕");
                    Assert.That(Vector3.Angle(Joint("ひじ") - shoulder, elbow), Is.LessThan(1f), side + " elbow");
                    Assert.That(Vector3.Angle(Joint("手首") - shoulder, wrist), Is.LessThan(1f), side + " wrist");
                }
                CheckArm("L", leftElbow, leftWrist);
                CheckArm("R", rightElbow, rightWrist);
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }

        [TestCase("walk_stop",   -.01808f, -.0200f, -.01807f)]
        [TestCase("walk_stop_r", -.01807f, -.0224f, -.01810f)]
        [TestCase("run_stop",    -.05656f,  .0376f, -.01426f)]
        [TestCase("run_stop_r",  -.03346f,  .0594f, -.01653f)]
        public void StopPoseKeepsOnlyRootRelativePelvisTravel(string name, float entry, float braking, float settled)
        {
            var prefab = TestContent.Load<GameObject>("Laevat/Model");
            if (!prefab) Assert.Ignore("The local character pack is not installed.");
            var clip = TestContent.Load<AnimationClip>("Laevat/Locomotion/" + name);
            Assert.That(clip, Is.Not.Null);
            var model = Object.Instantiate(prefab);
            try
            {
                var pelvis = model.GetComponentsInChildren<Transform>(true).Single(bone => bone.name == "腰");
                float SampleZ(float time)
                {
                    clip.SampleAnimation(model, time);
                    return pelvis.localPosition.z;
                }
                // Source pelvis minus humanoid root translation, converted to this rig's metres.
                Assert.That(SampleZ(0), Is.EqualTo(entry).Within(.001f));
                Assert.That(SampleZ(.2f), Is.EqualTo(braking).Within(.001f));
                Assert.That(SampleZ(clip.length), Is.EqualTo(settled).Within(.001f));
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }

        [TestCase("L")]
        [TestCase("R")]
        public void BootHeelAndForefootMeetTheSourceGroundPlane(string side)
        {
            var prefab = TestContent.Load<GameObject>("Laevat/Model");
            if (!prefab) Assert.Ignore("The local character pack is not installed.");
            var model = Object.Instantiate(prefab);
            var baked = new Mesh();
            try
            {
                var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
                var bones = skin.bones;
                int ankle = System.Array.FindIndex(bones, b => b && b.name == "足首D." + side);
                int toe = System.Array.FindIndex(bones, b => b && b.name == "つま先." + side);
                Assert.That(ankle, Is.GreaterThanOrEqualTo(0));
                Assert.That(toe, Is.GreaterThanOrEqualTo(0), "The authored toe track must deform the boot.");
                var weights = skin.sharedMesh.boneWeights;
                Assert.That(weights.Any(w => w.boneIndex0 == toe && w.weight0 > .5f), Is.True);
                skin.BakeMesh(baked);
                var toModel = model.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                var boot = baked.vertices.Where((v, i) => weights[i].boneIndex0 == ankle || weights[i].boneIndex0 == toe)
                    .Select(v => toModel.MultiplyPoint3x4(v)).ToArray();
                // Heel and ball of the foot on the source mesh, measured in model-space metres.
                foreach (var z in new[] { -.06f, .035f })
                {
                    var contact = boot.Where(v => Mathf.Abs(v.z - z) < .015f).ToArray();
                    Assert.That(contact, Is.Not.Empty);
                    Assert.That(contact.Min(v => v.y), Is.EqualTo(0).Within(.003f));
                }
            }
            finally
            {
                Object.DestroyImmediate(baked);
                Object.DestroyImmediate(model);
            }
        }
    }
}
