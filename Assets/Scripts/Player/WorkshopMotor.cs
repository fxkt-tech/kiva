using UnityEngine;
using UnityEngine.Rendering.Universal;
using Kiva.Core;
using Kiva.Portals;
using Kiva.Workshop;

namespace Kiva.Player
{
    public sealed class WorkshopMotor : MonoBehaviour
    {
        public const float BirdScale = .68f, HalfHeight = .60f * BirdScale;
        public const float WalkSpeed = 2.1f, GroundSpeed = 4.8f, JumpHeight = .9f, GroundAcceleration = 27f;
        const float EyeOffset = .90f * BirdScale - HalfHeight;
        public Camera Eyes { get; private set; }
        public Rigidbody Body { get; private set; }
        public bool Grounded { get; private set; }
        public bool JetpackPowered => jetpack.Powered;
        public bool JetpackHighThrust => jetpack.HighThrust;
        public float Yaw { get; private set; }
        public Vector3 ToolOrigin => ViewCenter(Time.inFixedTimeStep) + Vector3.up * EyeOffset;
        float pitch, roll;
        float footRadius;
        bool jump, steerJump;
        Vector2 movement;
        Vector3 exitStart;
        public bool CrossedThisStep { get; private set; }
        public Vector3 EntryCenter { get; private set; }
        public Vector3 ExitCenter { get; private set; }
        double exitTick = double.NegativeInfinity;
        [SerializeField] VermilionBird bird;
        [SerializeField] RocketPack jetpack;
        [SerializeField] GameObject gun;
        WorkshopPortals portals;
        PlayerAudio movementAudio;
        FlightView flightView;
        WorkshopCamera followCamera;
        Transform listenerAnchor;
        Vector3 previousVelocity;
        RaycastHit groundSound;
        bool wasBoosting;
        float nextImpact, nextScrape;

        public void Bind(WorkshopPortals pair)
        {
            portals = pair;
            movementAudio = GetComponent<PlayerAudio>();
            Body = GetComponent<Rigidbody>();
            footRadius = GetComponent<CapsuleCollider>().radius;
            Eyes = GetComponentInChildren<Camera>(true);
            if (!Eyes.TryGetComponent(out flightView))
                flightView = Eyes.gameObject.AddComponent<FlightView>();
            followCamera = new WorkshopCamera(Eyes, Body, portals);
            if (!listenerAnchor)
            {
                listenerAnchor = new GameObject("角色听音点").transform;
                listenerAnchor.SetParent(transform, false);
            }
            AudioManager.Instance.FollowView(listenerAnchor);
            Eyes.GetUniversalAdditionalCameraData().requiresColorTexture = true;
        }

        public void Equip(WorkshopGear inventory)
        {
            jetpack.gameObject.SetActive((inventory & WorkshopGear.Jetpack) != 0);
            gun.SetActive((inventory & WorkshopGear.Gun) != 0);
        }

        public void Spawn(Vector3 feet, float heading, float tilt)
        {
            Body.position = feet + Vector3.up * (HalfHeight + .035f);
            transform.position = Body.position;
            Body.linearVelocity = Body.angularVelocity = Vector3.zero;
            Yaw = heading;
            pitch = tilt;
            roll = 0;
            exitTick = double.NegativeInfinity;
            Grounded = steerJump = false;
            groundSound = default;
            flightView.Clear();
            followCamera.Reset();
            previousVelocity = Vector3.zero;
            wasBoosting = false;
            nextImpact = nextScrape = Time.time + .08f;
            movementAudio.ResetMovement();
            jetpack.ShutDown();
            StopInput();
            bird.ResetMotion();
            bird.Face(Yaw);
            Look();
        }

        public void StopInput()
        {
            movement = Vector2.zero;
            jump = false;
            jetpack.ClearControls();
        }

        public void InputFrame(WorkshopInput input)
        {
            Yaw += input.turn.x;
            pitch = Mathf.Clamp(pitch + input.turn.y, -89, 89);
            roll = Mathf.MoveTowards(roll, 0, 240 * Time.deltaTime);
            movement = input.movement;
            if (jetpack.isActiveAndEnabled)
                jetpack.InputFrame(input, Quaternion.Euler(pitch, Yaw, roll));
            if (input.spacePressed && Grounded && !jetpack.Powered)
                jump = true;
            Look(Time.inFixedTimeStep);
        }

        public void Step()
        {
            var velocity = Body.linearVelocity;
            previousVelocity = velocity;
            const float groundMargin = .085f, minGroundNormalY = .62f;
            float reach = HalfHeight + groundMargin + footRadius * (1f / minGroundNormalY - 1f);
            Grounded = Physics.Raycast(Body.position, Vector3.down, out var ground, reach, ~0, QueryTriggerInteraction.Ignore)
                && ground.normal.y >= minGroundNormalY && Vector3.Dot(velocity, ground.normal) <= .15f
                && ground.distance <= HalfHeight + groundMargin + footRadius * (1f / ground.normal.y - 1f);
            groundSound = Grounded ? ground : default;
            var walk = Quaternion.Euler(0, Yaw, 0) * new Vector3(movement.x, 0, movement.y);
            if (jetpack.Powered)
            {
                steerJump = false;
                movementAudio.ResetStride();
                var look = Quaternion.Euler(pitch, Yaw, roll);
                var before = velocity;
                velocity = jetpack.Fly(velocity, look, movement, walk, out var kick);
                if (kick != Vector3.zero)
                    flightView.Launch(kick, look);
                else if (wasBoosting && !jetpack.Boosting)
                    flightView.Brake(before - velocity, before.magnitude);
                Body.AddForce(-Physics.gravity, ForceMode.Acceleration);
            }
            else
            {
                movementAudio.Sample(Body.position, ground, Grounded,
                    !bird.HasAuthoredGait && movement.sqrMagnitude > .001f, Grounded && jump);
                velocity = WalkOrJump(velocity, walk, ground.normal);
            }
            wasBoosting = jetpack.Boosting;
            jump = false;
            Body.linearVelocity = velocity;
            CrossPortal(velocity);
        }

        Vector3 WalkOrJump(Vector3 velocity, Vector3 walk, Vector3 normal)
        {
            if (Grounded)
            {
                steerJump = false;
                // A capsule rides higher above a slope. Drive along its support plane
                // so climbing a ramp does not count as launching into the air.
                var along = Vector3.ProjectOnPlane(velocity, normal);
                var target = Vector3.ProjectOnPlane(walk, normal).normalized * (walk.magnitude * GroundSpeed);
                velocity += Vector3.MoveTowards(along, target, GroundAcceleration * Time.fixedDeltaTime) - along;
                if (jump)
                {
                    bird.BeginJump(along.magnitude);
                    velocity.y = Mathf.Sqrt(2 * JumpHeight * Mathf.Abs(Physics.gravity.y));
                    steerJump = true;
                }
            }
            else if (steerJump && movement.sqrMagnitude > .01f)
            {
                var horizontal = new Vector3(velocity.x, 0, velocity.z);
                velocity += Vector3.MoveTowards(horizontal, walk * GroundSpeed, 12 * Time.fixedDeltaTime) - horizontal;
            }
            return velocity;
        }

        void CrossPortal(Vector3 velocity)
        {
            CrossedThisStep = portals.Crossing(Body.position + Vector3.up * EyeOffset, velocity, out var point, out var turn, out var after, out float overshoot, true);
            if (!CrossedThisStep)
                return;
            movementAudio.ResetStride();
            EntryCenter = Body.position - velocity * overshoot;
            exitStart = point - Vector3.up * EyeOffset;
            ExitCenter = exitStart - after * overshoot;
            exitTick = Time.fixedTimeAsDouble;
            flightView.CrossPortal(turn);
            previousVelocity = after + turn * (previousVelocity - velocity);
            Body.position = exitStart;
            Body.linearVelocity = after;
            steerJump = false;
            var rotated = turn * Quaternion.Euler(pitch, Yaw, roll);
            var f = rotated * Vector3.forward;
            pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.y, -1, 1)) * Mathf.Rad2Deg, -89, 89);
            var flat = Vector3.ProjectOnPlane(f, Vector3.up);
            if (flat.sqrMagnitude < .000001f)
                flat = Vector3.Cross(rotated * Vector3.right, Vector3.up);
            Yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            roll = Vector3.SignedAngle(Quaternion.Euler(pitch, Yaw, 0) * Vector3.up, rotated * Vector3.up, f);
            followCamera.Reset();
            Look(physics: true);
            bird.Face(Yaw);
        }

        Vector3 ViewCenter(bool physics)
        {
            var center = physics ? Body.position : transform.position;
            if (!physics && exitTick == Time.fixedTimeAsDouble)
                center = Vector3.Lerp(exitStart, Body.position, (float)((Time.timeAsDouble - exitTick) / Time.fixedDeltaTime));
            return center;
        }

        void Look(bool physics = false, float dt = 0)
        {
            var center = ViewCenter(physics);
            var look = Quaternion.Euler(pitch, Yaw, roll + flightView.Bank * .45f);
            flightView.ProjectTrail(look);
            Eyes.fieldOfView = GameSettings.Current.fieldOfView + flightView.Fov;
            followCamera.Place(center, bird.CameraFocusHeight, look, flightView.Offset, physics, dt);
            listenerAnchor.SetPositionAndRotation(center + Vector3.up * EyeOffset, look);
        }

#if UNITY_EDITOR
        // The level generator needs to line up an immediate click with the camera pose
        // that the requested turn will produce.
        public Vector2 AimTurn(Vector3 point)
        {
            bool physics = Time.inFixedTimeStep;
            var focus = followCamera.Focus(ViewCenter(physics), bird.CameraFocusHeight, physics);
            float yaw = Yaw, tilt = pitch;
            for (int i = 0; i < 24; i++)
            {
                var look = Quaternion.Euler(tilt, yaw, roll + flightView.Bank * .45f);
                var direction = point - followCamera.PredictPosition(focus, look, flightView.Offset, physics);
                float nextYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                float nextTilt = Mathf.Clamp(-Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg, -89, 89);
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, nextYaw)) < .02f && Mathf.Abs(tilt - nextTilt) < .02f)
                    break;
                yaw = nextYaw;
                tilt = nextTilt;
            }
            return new Vector2(Mathf.DeltaAngle(Yaw, yaw), tilt - pitch);
        }
#endif

        public void Pose()
        {
            float dt = Time.timeScale == 0 ? 0 : Time.deltaTime;
            var velocity = Body.linearVelocity;
            float speed = velocity.magnitude;
            movementAudio.Air(Grounded ? 0 : speed, dt);
            float interpolation = (float)((Time.timeAsDouble - Time.fixedTimeAsDouble) / Time.fixedDeltaTime);
            flightView.Advance(previousVelocity, velocity, interpolation, dt);
            Look(dt: dt);
            bird.Pose(velocity, Yaw, Grounded && !steerJump, dt, jetpack.Powered);
            if (!CrossedThisStep && groundSound.collider && bird.StepSound != Footfall.None)
                movementAudio.StepSound(groundSound, bird.StepSound);
            jetpack.Pose(dt);
        }

        void OnCollisionEnter(Collision collision) => Contact(collision);
        void OnCollisionStay(Collision collision) => Contact(collision);

        void Contact(Collision collision)
        {
            if (!Eyes || CrossedThisStep || collision.contactCount == 0)
                return;
            float now = Time.fixedTime;
            if (now < nextImpact && now < nextScrape)
                return;
            var relative = collision.relativeVelocity;
            if (relative.sqrMagnitude < 1.4f * 1.4f)
                return;

            // A glancing hit can be very fast along the wall and gentle into it.
            float hardest = 0, slide = 0;
            ContactPoint hit = default, brush = default;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                // On this receiver relativeVelocity is the other body relative to the player.
                float into = Vector3.Dot(relative, contact.normal);
                if (into > hardest)
                {
                    hardest = into;
                    hit = contact;
                }
                if (Mathf.Abs(contact.normal.y) > .55f)
                    continue;
                float along = Vector3.ProjectOnPlane(relative, contact.normal).magnitude;
                if (along > slide)
                {
                    slide = along;
                    brush = contact;
                }
            }
            bool floor = hit.normal.y >= .62f;
            if (now >= nextImpact && hardest >= (floor ? 1.4f : 3.5f))
            {
                float strength = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2, 13, hardest));
                float side = Vector3.Dot(hit.normal, Eyes.transform.right);
                movementAudio.Impact(hit, floor, hardest);
                flightView.Impact(hit.normal, side, strength);
                nextImpact = now + .16f;
                nextScrape = Mathf.Max(nextScrape, now + .14f);
            }
            else if (now >= nextScrape && slide >= 6)
            {
                float side = -Vector3.Dot(brush.normal, Eyes.transform.right);
                movementAudio.Scrape(slide, side);
                flightView.Scrape(brush.normal, side);
                nextScrape = now + .70f;
            }
        }
    }
}
