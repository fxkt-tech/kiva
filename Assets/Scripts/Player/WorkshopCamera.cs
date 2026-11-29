using Kiva.Portals;
using UnityEngine;

namespace Kiva.Player
{
    internal sealed class WorkshopCamera
    {
        const float ProbeRadius = .18f, Clearance = .025f, ReturnSpeed = 9f;
        static readonly Vector3 Shoulder = new Vector3(.72f, .25f, -3.2f);
        readonly Camera camera;
        readonly Rigidbody player;
        readonly WorkshopPortals portals;
        readonly RaycastHit[] hits = new RaycastHit[12];
        readonly int cullingMask;
        float armFraction = 1;

        public WorkshopCamera(Camera camera, Rigidbody player, WorkshopPortals portals)
        {
            this.camera = camera;
            this.player = player;
            this.portals = portals;
            cullingMask = camera.cullingMask | (1 << VermilionBird.ModelLayer);
        }

        public void Reset() => armFraction = 1;

        public void Place(Vector3 center, float focusHeight, Quaternion look, Vector3 recoil, bool physics, float dt)
        {
            var focus = Focus(center, focusHeight, physics);
            var offset = Offset(look, recoil);
            float clear = Limit(focus, offset, physics);
            // Retract immediately on contact and ease out only as space becomes available.
            armFraction = Mathf.Min(clear, Mathf.MoveTowards(armFraction, 1, dt * ReturnSpeed / offset.magnitude));
            var displacement = offset * armFraction;
            camera.transform.SetPositionAndRotation(focus + displacement, look);
            camera.cullingMask = displacement.sqrMagnitude < .8f * .8f
                ? cullingMask & ~(1 << VermilionBird.ModelLayer) : cullingMask;
        }

        public Vector3 Focus(Vector3 center, float height, bool physics)
        {
            var rise = Vector3.up * height;
            return center + rise * Limit(center, rise, physics);
        }

        static Vector3 Offset(Quaternion look, Vector3 recoil) => look * Shoulder + recoil * .45f;

#if UNITY_EDITOR
        public Vector3 PredictPosition(Vector3 focus, Quaternion look, Vector3 recoil, bool physics)
        {
            var offset = Offset(look, recoil);
            return focus + offset * Mathf.Min(armFraction, Limit(focus, offset, physics));
        }
#endif

        float Limit(Vector3 start, Vector3 offset, bool physics)
        {
            float length = offset.magnitude;
            if (length < .001f) return 1;
            float limit = portals.LimitCameraArm(start, offset, ProbeRadius, physics);
            var direction = offset / length;
            const int mask = Physics.DefaultRaycastLayers;
            const QueryTriggerInteraction triggers = QueryTriggerInteraction.Ignore;
            int count = Physics.SphereCastNonAlloc(start, ProbeRadius, direction, hits, length, mask, triggers);
            var found = count == hits.Length ? Physics.SphereCastAll(start, ProbeRadius, direction, length, mask, triggers) : hits;
            if (found != hits) count = found.Length;
            for (int i = 0; i < count; i++)
                if (found[i].rigidbody != player)
                    limit = Mathf.Min(limit, Mathf.Clamp01((found[i].distance - Clearance) / length));
            return limit;
        }
    }
}
