using UnityEngine;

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
    [SerializeField] AudioSource engine;
    [SerializeField] AudioClip burst;

    public bool Powered { get; private set; }
    public bool HighThrust => Powered && (igniting || heldThrust != Thrust.Hover || Time.time < flareUntil);

    bool igniting;
    Thrust heldThrust;
    Vector3 queuedImpulse;
    float flareUntil;

    public void InputFrame(WorkshopInput input, Quaternion view)
    {
        if (input.jetpackPressed)
        {
            if (Powered) ShutDown();
            else Powered = igniting = true;
        }
        if (!Powered) return;
        heldThrust = input.ascendHeld ? Thrust.Up : input.boostHeld ? Thrust.Directional : Thrust.Hover;
        if (input.spacePressed) queuedImpulse += Vector3.up * burstSpeed;
        else if (input.boostPressed && !input.ascendHeld) queuedImpulse += BoostDirection(view, input.movement) * burstSpeed;
    }

    static Vector3 BoostDirection(Quaternion view, Vector2 axes)
    {
        return view * (axes == Vector2.zero ? Vector3.forward : new Vector3(axes.x, 0, axes.y).normalized);
    }

    public void ClearControls()
    {
        heldThrust = Thrust.Hover;
        queuedImpulse = Vector3.zero;
    }

    public void ShutDown()
    {
        Powered = igniting = false;
        ClearControls();
        flareUntil = 0;
        engine.Stop();
        plumes.gameObject.SetActive(false);
    }

    void OnDisable() => ShutDown();

    public Vector3 Fly(Vector3 velocity, Quaternion view, Vector2 axes, Vector3 walk)
    {
        float dt = Time.fixedDeltaTime;
        if (igniting)
        {
            velocity.y = Mathf.Max(velocity.y, ignitionSpeed);
            engine.Play();
        }
        if (igniting || queuedImpulse != Vector3.zero)
        {
            engine.PlayOneShot(burst);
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
        queuedImpulse = Vector3.zero;
        return velocity;
    }

    public void Pose()
    {
        if (!Powered) return;
        bool high = HighThrust;
        plumes.gameObject.SetActive(true);
        float length = (high ? 1f : .36f) * (1 + .045f * Mathf.Sin(Time.time * 51));
        plumes.localScale = new Vector3(1, length, 1);
        engine.pitch = Mathf.MoveTowards(engine.pitch, high ? 1.19f : .87f, 3 * Time.deltaTime);
    }
}
