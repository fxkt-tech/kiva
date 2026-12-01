using UnityEngine;
using Kiva.Core;
using Kiva.Workshop;
using Kiva.Lobby;

namespace Kiva.Player
{
    // A hollow-looking painted body with independent, two-sided cut-paper wings, crest and tail.
    public sealed class VermilionBird : MonoBehaviour
    {
        public const int ModelLayer = 8; // VermilionBird in TagManager.
        [SerializeField] Transform plumage, tail;
        [SerializeField] Transform[] wings, feet, eyes;
        float stride, strideWeight, runWeight, airborneTime, landing;
        VermilionModel model;
        VermilionMotion motion;
        VermilionSword sword;
        VermilionGroundAnimation groundMotion;
        MechDefinition profile;
        AssetScope assets;

        internal MechDefinition Profile => profile;
        public float CameraFocusHeight => model != null ? .88f : .25f;
        internal bool HasAuthoredGait => motion?.HasGaits == true;
        internal Footfall StepSound => motion?.Step ?? Footfall.None;
        internal bool Attacking => sword?.Attacking == true;
        internal bool AttackLocksMovement => sword?.LocksMovement == true;
        internal bool AirAttacking => sword?.AirAttacking == true;
        internal bool AirWindingUp => sword?.AirWindingUp == true;
        internal bool SuspendsAirWindup => sword?.SuspendsAirWindup == true;
        internal bool Diving => sword?.Diving == true;
        internal bool HasWeapon => sword != null;
        internal ModuleDefinition Weapon => model == null ? null : profile ? profile.Sword :
            GameAssets.Get<ModuleDefinition>(ModuleDefinition.SunderedPrincePath);

        // Replace the paper body with the character model. Without local character content
        // the paper bird stays.
        internal void Bind(CharacterAssets character)
        {
            assets = character.Assets;
            profile = character.Profile;
            var asset = assets.Get<GameObject>(profile ? profile.ModelAddress : VermilionModel.Address);
            if (!asset) return;
            model = new VermilionModel(Instantiate(asset, transform), ModelLayer);
            model.Root.localScale /= WorkshopMotor.BirdScale;
            model.Root.localPosition = Vector3.up * .002f;
            motion = new VermilionMotion(model.Root, profile, assets);
            plumage.gameObject.SetActive(false);
            foreach (var foot in feet) foot.gameObject.SetActive(false);
        }

        public void ResetMotion()
        {
            stride = strideWeight = runWeight = airborneTime = landing = 0;
            CancelAttack();
            groundMotion?.Reset();
            motion?.Reset();
            if (model == null) return;
            model.PoseMovement(0, 0, 0, Vector3.zero, true, false, 0);
            model.UpdateFaceLighting();
        }

        public void BeginJump(float speed, bool sprinting = false)
        {
            sword?.CancelPose();
            CancelGroundMove();
            motion?.BeginJump(speed > WorkshopMotor.WalkSpeed + .5f, sprinting);
        }

        internal void BindWeapon(ModuleDefinition weapon, PlayerAudio audio, SwordPracticeTarget target)
        {
            sword = VermilionSword.Load(model.Root, motion, audio, profile, weapon, target, assets);
        }

        internal void BindGroundMotion(PlayerAudio audio)
        {
            if (motion == null) return;
            if (profile) audio.BindMovementVoice(profile.AssetFolder + "/MovementVoice/");
            groundMotion ??= new VermilionGroundAnimation(motion, audio, profile, assets);
        }

        internal void BeginGroundMove(GroundMove cue)
        {
            if (cue is GroundMove.DodgeForward or GroundMove.DodgeBack or GroundMove.SprintStart) sword?.CancelPose();
            groundMotion?.Begin(cue);
        }

        internal void CancelGroundMove() => groundMotion?.Cancel();

        internal float? StepGroundStop(bool eligible, bool released, float entrySpeed, float dt) =>
            motion?.StepGroundStop(eligible, released, entrySpeed, dt);

        internal void ResumeGroundMovement(bool dodging) => groundMotion?.ResumeMovement(dodging);

        internal void Attack(bool rush)
        {
            CancelGroundMove();
            sword?.Press(rush);
        }

        internal bool BeginAirAttack()
        {
            if (sword?.PressAir() != true) return false;
            CancelGroundMove();
            return true;
        }
        internal void CancelAttack() => sword?.Cancel();

        public void Pose(Vector3 velocity, float yaw, bool grounded, float dt, bool flying = false,
            bool sprinting = false, RaycastHit ground = default, bool walking = false, bool moveRequested = false)
        {
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            float step = grounded ? Mathf.Clamp01(speed / WorkshopMotor.GroundSpeed) : 0;
            Face(yaw);
            if (model != null)
            {
                if (!Attacking && groundMotion != null &&
                    (!motion.NeedsLanding || groundMotion.OverridesLanding) &&
                    groundMotion.Pose(grounded && !flying, sprinting, dt))
                {
                    model.UpdateFaceLighting();
                    return;
                }
                if (sword != null && sword.Pose(grounded && !flying, transform.InverseTransformDirection(velocity),
                    dt, ground, walking, moveRequested))
                {
                    model.UpdateFaceLighting();
                    return;
                }
                motion.Advance(grounded, flying, speed, dt, walking, moveRequested);
                if (grounded && airborneTime > .09f && !motion.Playing) landing = .065f;
                airborneTime = grounded ? 0 : airborneTime + dt;
                landing = Mathf.MoveTowards(landing, 0, .36f * dt);
                float gaitWeight = grounded && !flying ? Mathf.InverseLerp(.12f, 1.3f, speed) : 0;
                strideWeight = Mathf.MoveTowards(strideWeight, gaitWeight, dt * 8);
                if (grounded && !flying)
                    runWeight = Mathf.MoveTowards(runWeight, Mathf.InverseLerp(2.3f, 3.7f, speed), dt * 8);
                float gaitSpeed = Mathf.Lerp(6.5f, 10.5f, runWeight) * Mathf.Clamp(speed / WorkshopMotor.WalkSpeed, 0, 1);
                if (grounded && !flying) stride = Mathf.Repeat(stride + dt * gaitSpeed, 2 * Mathf.PI);
                if (!motion.Sample())
                    model.PoseMovement(stride, strideWeight, runWeight, transform.InverseTransformDirection(velocity), grounded, flying, landing);
                motion.Blend();
                model.UpdateFaceLighting();
                return;
            }
            stride += dt * step * 14;
            float gait = Mathf.Sin(stride) * step;
            float breath = grounded ? (1 - step) * Mathf.Sin(Time.time * 2.4f) : 0;
            plumage.localPosition = Vector3.up * (Mathf.Abs(gait) * .052f + breath * .011f);
            plumage.localRotation = Quaternion.Euler(grounded ? breath * .8f : Mathf.Clamp(-velocity.y, -12, 16), 0, gait * 4);
            float blink = Mathf.Clamp01(Mathf.Abs(Mathf.Repeat(Time.time + .8f, 4.1f) - .08f) / .08f);
            for (int i = 0; i < 2; i++)
            {
                float sign = i == 0 ? -1 : 1;
                eyes[i].localScale = new Vector3(1f, Mathf.Lerp(.07f, 1f, blink), 1f);
                feet[i].localRotation = Quaternion.Euler(gait * sign * 23, 0, 0);
                wings[i].localRotation = Quaternion.Euler(0, 0, sign * (grounded ? gait * 4 : 16 + Mathf.Min(14, Mathf.Abs(velocity.y))));
            }
            tail.localRotation = Quaternion.Euler(grounded ? gait * 5 : Mathf.Clamp(-velocity.y * 2, -16, 22), 0, 0);
        }

        public void Face(float degrees) { transform.localRotation = Quaternion.Euler(0, degrees, 0); }
    }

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
