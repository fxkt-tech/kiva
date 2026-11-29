using UnityEngine;

namespace Kiva.Player
{
    public sealed class RocketPack : MonoBehaviour
    {
        enum Thrust { Hover, Directional, Up }

        [Header("Flight (metres and seconds)")]
        [SerializeField, Min(0)] float ignitionSpeed = 7.2f;
        [SerializeField, Min(.1f)] float hoverBrake = 13f;
        [SerializeField, Min(0)] float cruiseSpeed = 5.4f;
        [SerializeField, Min(0)] float burstSpeed = 5f;
        [SerializeField, Min(0)] float boostAcceleration = 17f;
        [SerializeField, Min(.1f)] float boostSpeed = 15f;
        [Header("Exhaust")]
        [SerializeField] Transform plumes;
        [SerializeField] Mesh washQuad;
        [SerializeField] Material washMaterial;
        [SerializeField] AudioSource engine;
        [SerializeField] AudioClip burst;
        [SerializeField] AudioClip ignition, lift, cutoff, afterburn;

        public bool Powered { get; private set; }
        public bool Boosting => Powered && heldThrust != Thrust.Hover;
        public bool HighThrust => Powered && (igniting || heldThrust != Thrust.Hover || Time.time < flareUntil);

        bool igniting;
        Thrust heldThrust, queuedSound;
        Vector3 queuedImpulse;
        AudioSource valve, burner;
        float flareUntil, throttle, idleVolume;
        Transform washSurface;
        Vector3 washPoint, washNormal;
        float washStart, washStrength;
        MaterialPropertyBlock washProperties;
        static readonly int WashOpacity = Shader.PropertyToID("_Opacity");

        void Awake()
        {
            idleVolume = engine.volume;
            valve = PlayerAudio.CreateVoice(gameObject, engine.outputAudioMixerGroup);
            burner = PlayerAudio.CreateVoice(gameObject, engine.outputAudioMixerGroup, afterburn);
            washProperties = new MaterialPropertyBlock();
        }

        public void InputFrame(WorkshopInput input, Quaternion view)
        {
            if (input.jetpackPressed)
            {
                if (Powered)
                {
                    ShutDown();
                    valve.PlayOneShot(cutoff, .96f);
                }
                else Powered = igniting = true;
            }
            if (!Powered) return;
            heldThrust = input.ascendHeld ? Thrust.Up : input.boostHeld ? Thrust.Directional : Thrust.Hover;
            if (input.spacePressed)
            {
                queuedImpulse += Vector3.up * burstSpeed;
                queuedSound = Thrust.Up;
            }
            else if (input.boostPressed && !input.ascendHeld)
            {
                queuedImpulse += BoostDirection(view, input.movement) * burstSpeed;
                queuedSound = Thrust.Directional;
            }
        }

        static Vector3 BoostDirection(Quaternion view, Vector2 axes)
        {
            return view * (axes == Vector2.zero ? Vector3.forward : new Vector3(axes.x, 0, axes.y).normalized);
        }

        public void ClearControls()
        {
            heldThrust = queuedSound = Thrust.Hover;
            queuedImpulse = Vector3.zero;
        }

        public void ShutDown()
        {
            Powered = igniting = false;
            ClearControls();
            flareUntil = throttle = 0;
            washSurface = null;
            engine.Stop();
            if (burner) burner.Stop();
            if (valve) valve.Stop();
            plumes.gameObject.SetActive(false);
        }

        void OnDisable() => ShutDown();

        public Vector3 Fly(Vector3 velocity, Quaternion view, Vector2 axes, Vector3 walk, out Vector3 viewKick)
        {
            float dt = Time.fixedDeltaTime;
            viewKick = Vector3.zero;
            if (igniting || queuedSound == Thrust.Up) StartDownwash();
            if (igniting)
            {
                velocity.y = Mathf.Max(velocity.y, ignitionSpeed);
                engine.volume = idleVolume;
                engine.pitch = 1;
                engine.Play();
                burner.volume = 0;
                burner.Play();
                valve.Stop();
                valve.PlayOneShot(ignition);
                viewKick = Vector3.up;
            }
            if (queuedSound != Thrust.Hover)
            {
                bool up = queuedSound == Thrust.Up;
                valve.PlayOneShot(up ? lift : burst, igniting ? .65f : 1f);
                viewKick = queuedImpulse.normalized;
            }
            if (igniting || queuedImpulse != Vector3.zero)
            {
                flareUntil = Time.time + .19f;
            }

            velocity += queuedImpulse;
            if (heldThrust != Thrust.Hover)
            {
                var direction = heldThrust == Thrust.Up ? Vector3.up : BoostDirection(view, axes);
                velocity = Vector3.MoveTowards(velocity, direction * boostSpeed, boostAcceleration * dt);
            }
            else
            {
                var horizontal = new Vector3(velocity.x, 0, velocity.z);
                velocity += Vector3.MoveTowards(horizontal, walk * cruiseSpeed, hoverBrake * dt) - horizontal;
                if (!igniting) velocity.y = Mathf.MoveTowards(velocity.y, 0, hoverBrake * dt);
            }
            igniting = false;
            queuedSound = Thrust.Hover;
            queuedImpulse = Vector3.zero;
            return velocity;
        }

        public void Pose(float dt)
        {
            DrawDownwash();
            if (!Powered) return;
            bool high = HighThrust;
            plumes.gameObject.SetActive(true);
            float length = (high ? 1f : .36f) * (1 + .045f * Mathf.Sin(Time.time * 51));
            plumes.localScale = new Vector3(1, length, 1);
            throttle = Mathf.MoveTowards(throttle, heldThrust != Thrust.Hover ? 1 : 0,
                (heldThrust != Thrust.Hover ? 2.6f : 4.8f) * dt);
            engine.volume = idleVolume * (1 - .66f * throttle);
            engine.pitch = 1 + .14f * throttle;
            burner.volume = .86f * throttle;
            burner.pitch = .85f + .19f * throttle;
        }

        void StartDownwash()
        {
            const float reach = 1.45f;
            if (!Physics.Raycast(plumes.position + Vector3.up * .1f, Vector3.down, out var hit,
                reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            washSurface = hit.collider.transform;
            washPoint = washSurface.InverseTransformPoint(hit.point + hit.normal * .018f);
            washNormal = washSurface.InverseTransformDirection(hit.normal);
            washStrength = 1 - Mathf.SmoothStep(0, 1, hit.distance / reach);
            washStart = Time.fixedTime;
        }

        void DrawDownwash()
        {
            if (!washSurface) return;
            float age = Mathf.Clamp01((Time.time - washStart) / .35f);
            if (age >= 1) { washSurface = null; return; }
            var point = washSurface.TransformPoint(washPoint);
            var rotation = Quaternion.FromToRotation(Vector3.forward, washSurface.TransformDirection(washNormal));
            float width = Mathf.Lerp(.32f, 2.1f, 1 - (1 - age) * (1 - age));
            washProperties.SetFloat(WashOpacity, washStrength * (1 - age) * Mathf.Clamp01(age * 11));
            var draw = new RenderParams(washMaterial)
            {
                matProps = washProperties,
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false
            };
            Graphics.RenderMesh(draw, washQuad, 0, Matrix4x4.TRS(point, rotation, Vector3.one * width));
        }
    }
}
