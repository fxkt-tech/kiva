using UnityEngine;

namespace Kiva.Workshop
{
    public struct SurfaceMount
    {
        public WorkshopFace face;
        public Vector2 local;
        public float radius;
        public Vector3 Position => face.transform.TransformPoint(local);

        public Pose Pose(bool physics)
        {
            var tile = face.transform;
            var body = face.Host;
            if (!physics || !body) return new Pose(Position, tile.rotation);
            // FixedUpdate uses the current rigidbody pose. The render view uses its interpolated pose.
            var localPoint = tile.localPosition + tile.localRotation * (Vector3)local;
            return new Pose(body.position + body.rotation * localPoint, body.rotation * tile.localRotation);
        }
    }
}
