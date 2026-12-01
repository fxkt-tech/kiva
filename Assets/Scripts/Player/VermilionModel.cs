using UnityEngine;
using Kiva.Lobby;

namespace Kiva.Player
{
    internal sealed class VermilionModel
    {
        public Transform Root { get; }
        readonly Bone leftArm, rightArm, leftElbow, rightElbow;
        LegJoint leftLeg, rightLeg, leftKnee, rightKnee;
        static readonly int HeadForward = Shader.PropertyToID("_EmberHeadForward");
        static readonly int HeadRight = Shader.PropertyToID("_EmberHeadRight");
        readonly SkinnedMeshRenderer[] skins;
        readonly Transform head;
        readonly Vector3 headForward, headRight;
        readonly MaterialPropertyBlock faceLighting = new MaterialPropertyBlock();

        public const string Address = MechDefinition.DefaultFolder + "/Model";

        public VermilionModel(GameObject instance, int layer)
        {
            Root = instance.transform;
            skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var renderer in skins)
            {
                renderer.gameObject.layer = layer;
                renderer.updateWhenOffscreen = true;
            }
            foreach (var bone in instance.GetComponentsInChildren<Transform>())
            {
                switch (bone.name)
                {
                    case "頭": head = bone; break;
                    case "腕.L": leftArm = new Bone(bone); break;
                    case "腕.R": rightArm = new Bone(bone); break;
                    case "ひじ.L": leftElbow = new Bone(bone); break;
                    case "ひじ.R": rightElbow = new Bone(bone); break;
                    case "足.L": leftLeg.driver = new Bone(bone); break;
                    case "足.R": rightLeg.driver = new Bone(bone); break;
                    case "ひざ.L": leftKnee.driver = new Bone(bone); break;
                    case "ひざ.R": rightKnee.driver = new Bone(bone); break;
                    case "足D.L": leftLeg.deform = new Bone(bone); break;
                    case "足D.R": rightLeg.deform = new Bone(bone); break;
                    case "ひざD.L": leftKnee.deform = new Bone(bone); break;
                    case "ひざD.R": rightKnee.deform = new Bone(bone); break;
                }
            }
            if (head)
            {
                headForward = head.InverseTransformDirection(Root.forward);
                headRight = head.InverseTransformDirection(Root.right);
            }
            Pose(0, true);
            UpdateFaceLighting();
        }

        public void UpdateFaceLighting()
        {
            if (!head) return;
            var forward = head.TransformDirection(headForward);
            var right = head.TransformDirection(headRight);
            foreach (var skin in skins)
            {
                skin.GetPropertyBlock(faceLighting);
                faceLighting.SetVector(HeadForward, forward);
                faceLighting.SetVector(HeadRight, right);
                skin.SetPropertyBlock(faceLighting);
            }
        }

        public void Pose(float stride, bool grounded)
        {
            float armSwing = grounded ? stride * 14 : -10;
            float legSwing = grounded ? stride * 22 : 8;
            leftArm.Rotate(Root, armSwing, true);
            rightArm.Rotate(Root, grounded ? -armSwing : armSwing, true);
            leftLeg.Rotate(Root, legSwing);
            rightLeg.Rotate(Root, -legSwing);
        }

        public void PoseMovement(float phase, float weight, float running, Vector3 velocity, bool grounded, bool flying, float landing)
        {
            float step = Mathf.Sin(phase) * weight;
            bool movingBackward = velocity.z < -.1f;
            float gait = movingBackward ? -step : step;
            float rise = Mathf.Clamp(velocity.y / 6f, -1, 1);
            float lean = Mathf.Clamp(velocity.z * (flying ? 1.9f : Mathf.Lerp(.65f, 2.25f, running)), -16, 16);
            float bank = Mathf.Clamp(-velocity.x * (flying ? 1.5f : 1f), -14, 14);
            float bob = .008f * Mathf.Sin(Time.time * 2.4f) * (1 - weight) + Mathf.Lerp(.019f, .045f, running) * Mathf.Abs(step);
            Root.localPosition = Vector3.up * (.002f + ((grounded ? bob : 0) - landing) / WorkshopMotor.BirdScale);
            Root.localRotation = Quaternion.Euler(lean + (grounded || flying ? 0 : rise * -5) + landing * 85, 0, bank);
            if (grounded && !flying)
            {
                float arm = gait * Mathf.Lerp(15, 28, running);
                float leg = gait * Mathf.Lerp(22, 38, running);
                float bend = Mathf.Lerp(27, 57, running);
                leftArm.Rotate(Root, arm, true);
                rightArm.Rotate(Root, -arm, true);
                leftLeg.Rotate(Root, leg);
                rightLeg.Rotate(Root, -leg);
                leftKnee.Rotate(Root, Mathf.Max(0, -step) * bend + landing * 260);
                rightKnee.Rotate(Root, Mathf.Max(0, step) * bend + landing * 260);
                float elbow = Mathf.Lerp(10, 53, running) * weight;
                leftElbow.Rotate(Root, -elbow - Mathf.Max(0, gait) * 12);
                rightElbow.Rotate(Root, -elbow - Mathf.Max(0, -gait) * 12);
                return;
            }
            leftElbow.Rotate(Root, flying ? -22 : -25);
            rightElbow.Rotate(Root, flying ? -22 : -25);
            leftArm.Rotate(Root, flying ? 13 : -11 - rise * 11, true);
            rightArm.Rotate(Root, flying ? 7 : -6 - rise * 9, true);
            leftLeg.Rotate(Root, flying ? 18 : -18 - rise * 13);
            rightLeg.Rotate(Root, flying ? 23 : 3 - rise * 14);
            leftKnee.Rotate(Root, flying ? 19 : 18 + Mathf.Max(0, rise) * 20);
            rightKnee.Rotate(Root, flying ? 25 : 21 + Mathf.Max(0, rise) * 24);
        }

        // The boot and articulated toe use parallel leg chains on the MMD rig.
        struct LegJoint
        {
            public Bone driver, deform;

            public readonly void Rotate(Transform root, float pitch)
            {
                driver.Rotate(root, pitch);
                deform.Rotate(root, pitch);
            }
        }

        readonly struct Bone
        {
            readonly Transform transform;
            readonly Quaternion rest;

            public Bone(Transform transform)
            {
                this.transform = transform;
                rest = transform.localRotation;
            }

            public void Rotate(Transform root, float pitch, bool lowerArm = false)
            {
                if (!transform) return;
                var parent = transform.parent;
                var pitchAxis = parent.InverseTransformDirection(root.right);
                var pose = rest;
                if (lowerArm)
                {
                    float side = Mathf.Sign(Vector3.Dot(transform.position - root.position, root.right));
                    var rollAxis = parent.InverseTransformDirection(root.forward);
                    pose = Quaternion.AngleAxis(-side * 43, rollAxis) * pose;
                }
                transform.localRotation = Quaternion.AngleAxis(pitch, pitchAxis) * pose;
            }
        }
    }
}
