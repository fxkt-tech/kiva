using UnityEngine;

namespace Kiva.Player
{
    internal enum GroundMove { None, DodgeForward, DodgeBack, SprintStart, SprintStop, SprintToRun }

    internal sealed class GroundMobility
    {
        const double HoldSeconds = .22, DodgeCooldown = .42;
        internal const float DodgeDuration = .29f, SprintSpeed = 6.6f;
        const float DodgeSpeed = 8.7f;
        float dodgeRemaining;
        float dodgeElapsed;
        Vector2[] forwardTravel, backTravel, dodgeTravel;
        double pressedAt, nextDodge;
        bool pending;

        public bool Sprinting { get; private set; }
        public bool Dodging => dodgeRemaining > 0;
        public Vector3 DodgeDirection { get; private set; }
        public float DodgeYaw { get; private set; }

        internal static bool HasMoveInput(Vector2 input) => input.sqrMagnitude > .025f;

        internal void BindDodgeTravel(Vector2[] forward, Vector2[] back)
        {
            forwardTravel = forward;
            backTravel = back;
        }

        public GroundMove Input(WorkshopInput input, bool eligible, bool attacking, Vector3 direction, float facing, double now)
        {
            bool moving = HasMoveInput(input.movement);
            if (!eligible)
            {
                pending = false;
                StopDodge();
                if (!moving || input.walkHeld || attacking) Sprinting = false;
                return GroundMove.None;
            }

            var cue = GroundMove.None;
            if (Sprinting && (!moving || input.walkHeld || attacking))
            {
                Sprinting = false;
                if (!attacking) cue = moving ? GroundMove.SprintToRun : GroundMove.SprintStop;
            }

            if (input.boostPressed)
            {
                pressedAt = now;
                pending = true;
            }

            if (!pending) return cue;
            double duration = now - pressedAt;
            if (duration >= HoldSeconds && moving && !input.walkHeld && !Dodging && !attacking &&
                (input.boostHeld || input.boostReleased))
            {
                pending = false;
                if (Sprinting) return cue;
                Sprinting = true;
                return GroundMove.SprintStart;
            }
            if (input.boostReleased || !input.boostHeld)
            {
                pending = false;
                if (duration >= HoldSeconds || !input.boostReleased || Dodging ||
                    (attacking && forwardTravel is { Length: > 1 }) || now < nextDodge) return cue;
                return Dodge(moving ? direction.normalized : Vector3.zero, facing, now);
            }
            return cue;
        }

        GroundMove Dodge(Vector3 direction, float facing, double now)
        {
            Sprinting = false;
            var forward = Quaternion.Euler(0, facing, 0) * Vector3.forward;
            DodgeDirection = direction.sqrMagnitude > 0 ? direction : -forward;
            bool backwards = Vector3.Dot(DodgeDirection, forward) < -.45f;
            DodgeYaw = backwards ? facing : Mathf.Atan2(DodgeDirection.x, DodgeDirection.z) * Mathf.Rad2Deg;
            dodgeTravel = backwards ? backTravel : forwardTravel;
            dodgeElapsed = 0;
            dodgeRemaining = dodgeTravel is { Length: > 1 } ? dodgeTravel[^1].x : DodgeDuration;
            nextDodge = now + DodgeCooldown;
            return backwards ? GroundMove.DodgeBack : GroundMove.DodgeForward;
        }

        public Vector3 DriveDodge(Vector3 velocity, Vector3 normal, float step)
        {
            float speed;
            if (dodgeTravel is { Length: > 1 })
            {
                float end = Mathf.Min(dodgeTravel[^1].x, dodgeElapsed + step);
                speed = (DodgeDistance(end) - DodgeDistance(dodgeElapsed)) / step;
                dodgeElapsed = end;
            }
            else speed = DodgeSpeed * Mathf.Lerp(.32f, 1, dodgeRemaining / DodgeDuration);
            dodgeRemaining = Mathf.Max(0, dodgeRemaining - step);
            return Vector3.ProjectOnPlane(DodgeDirection, normal).normalized * speed +
                Vector3.Project(velocity, normal);
        }

        float DodgeDistance(float time)
        {
            for (int i = 1; i < dodgeTravel.Length; i++)
            {
                var end = dodgeTravel[i];
                if (time > end.x) continue;
                var start = dodgeTravel[i - 1];
                return Mathf.Lerp(start.y, end.y, Mathf.InverseLerp(start.x, end.x, time));
            }
            return dodgeTravel[^1].y;
        }

        public void StopDodge() => dodgeRemaining = 0;

        public void ClearPending() => pending = false;

        public void Cancel()
        {
            pending = Sprinting = false;
            StopDodge();
        }

        public void Reset()
        {
            Cancel();
            nextDodge = 0;
        }
    }
}
