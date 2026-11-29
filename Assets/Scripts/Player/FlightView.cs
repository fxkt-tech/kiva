using UnityEngine;
using Kiva.Core;

namespace Kiva.Player
{
    [DisallowMultipleComponent]
    public sealed class FlightView : MonoBehaviour
    {
        // One short rebound. The exact damped oscillator has the same response at any render rate.
        struct Spring
        {
            public Vector3 displacement, velocity;

            public void Kick(Vector3 peak) => velocity += 55f * peak;

            public void Advance(float dt)
            {
                const float drag = 17f, frequency = 22f;
                float decay = Mathf.Exp(-drag * dt);
                float c = decay * Mathf.Cos(frequency * dt);
                float s = decay * Mathf.Sin(frequency * dt) / frequency;
                var start = displacement;
                displacement = (c + drag * s) * start + s * velocity;
                velocity = (c - drag * s) * velocity - (frequency * frequency + drag * drag) * s * start;
            }
        }

        Spring travel, lensAndBank;
        Vector3 worldTrail;
        const float OnsetSpeed = 6f, FullSpeed = 15f;
        float intensity;
        public float Fov => 5f * intensity + Mathf.Clamp(lensAndBank.displacement.x, -4, 6);
        public float Bank => Mathf.Clamp(lensAndBank.displacement.y, -2.5f, 2.5f);
        public Vector3 Offset => Vector3.ClampMagnitude(travel.displacement, .12f);
        internal Vector3 ScreenTrail { get; private set; }
        internal float LinePhase { get; private set; }

        public void Clear()
        {
            travel = lensAndBank = default;
            ScreenTrail = worldTrail = Vector3.zero;
            LinePhase = intensity = 0;
        }

        public void Launch(Vector3 direction, Quaternion look)
        {
            var local = Quaternion.Inverse(look) * direction;
            // Keep a short inertial kick while the lens follows the actual acceleration.
            float recoil = Mathf.Lerp(.112f, .055f, Mathf.Abs(local.z));
            travel.Kick(-recoil * direction);
            lensAndBank.Kick(Vector2.up * (-1.8f * local.x));
        }

        public void Brake(Vector3 lostVelocity, float speed)
        {
            float strength = Mathf.InverseLerp(5, 15, speed);
            travel.Kick(.055f * strength * lostVelocity.normalized);
        }

        public void Impact(Vector3 normal, float side, float strength)
        {
            travel.Kick(-normal * (.105f * strength));
            lensAndBank.Kick(new Vector2(-3.6f, 1.9f * side) * strength);
        }

        public void Scrape(Vector3 normal, float side)
        {
            travel.Kick(normal * .031f);
            lensAndBank.Kick(Vector2.up * (-.9f * side));
        }

        public void CrossPortal(Quaternion turn)
        {
            travel.displacement = turn * travel.displacement;
            travel.velocity = turn * travel.velocity;
            worldTrail = turn * worldTrail;
        }

        public void Advance(Vector3 previousVelocity, Vector3 velocity, float interpolation, float dt)
        {
            if (!GameSettings.Current.flightCamera) { Clear(); return; }
            // Sample the same interval as the interpolated rigidbody. The current
            // physics sample closes the gate exactly when braking reaches the threshold.
            var motion = Vector3.Lerp(previousVelocity, velocity, interpolation);
            float fraction = velocity.sqrMagnitude <= OnsetSpeed * OnsetSpeed ? 0 :
                Mathf.InverseLerp(OnsetSpeed, FullSpeed, motion.magnitude);
            intensity = Mathf.SmoothStep(0, 1, fraction);
            worldTrail = motion.normalized * intensity;
            if (intensity > 0)
                LinePhase = Mathf.Repeat(LinePhase + dt * Mathf.Lerp(.8f, 2.4f, intensity), 256f);
            travel.Advance(dt);
            lensAndBank.Advance(dt);
        }

        public void ProjectTrail(Quaternion look)
        {
            ScreenTrail = Quaternion.Inverse(look) * worldTrail;
        }
    }
}
