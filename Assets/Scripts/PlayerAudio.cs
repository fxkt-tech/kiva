using System;
using UnityEngine;
using UnityEngine.Audio;

public sealed class PlayerAudio : MonoBehaviour
{
    [Serializable]
    struct Footsteps
    {
        public SurfaceKind surface;
        public AudioClip[] clips;
    }

    [SerializeField] AudioMixerGroup sfxGroup;
    [SerializeField] AudioClip jump, land;
    [SerializeField] Footsteps[] footsteps;
    [SerializeField, Min(.1f)] float stride = .95f;
    AudioSource source;
    Vector3 previousPosition;
    float distance, fallSpeed;
    bool havePosition, wasGrounded;
    int step;

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = sfxGroup;
    }

    public void ResetMovement()
    {
        havePosition = false;
        wasGrounded = false;
        fallSpeed = distance = 0;
    }

    public void Sample(Vector3 position, float verticalSpeed, RaycastHit ground, bool grounded, bool moving, bool jumped)
    {
        if (jumped)
        {
            source.PlayOneShot(jump);
            distance = 0;
        }
        else if (!grounded)
        {
            fallSpeed = Mathf.Max(fallSpeed, -verticalSpeed);
            distance = 0;
        }
        else if (havePosition && !wasGrounded && fallSpeed > 1f)
        {
            source.PlayOneShot(land, Mathf.Lerp(.3f, 1f, fallSpeed / 8f));
            PlayFootstep(ground, .55f);
        }
        else if (havePosition && wasGrounded && moving)
        {
            distance += Vector3.ProjectOnPlane(position - previousPosition, ground.normal).magnitude;
            if (distance >= stride)
            {
                distance %= stride;
                PlayFootstep(ground, 1f);
            }
        }
        if (grounded) fallSpeed = 0;
        previousPosition = position;
        havePosition = true;
        wasGrounded = grounded && !jumped;
    }

    void PlayFootstep(RaycastHit ground, float volume)
    {
        var face = ground.collider.GetComponentInParent<WorkshopFace>();
        var surface = face ? face.Kind : SurfaceKind.Rock;
        foreach (var bank in footsteps)
        {
            if (bank.surface != surface || bank.clips.Length == 0) continue;
            source.PlayOneShot(bank.clips[step % bank.clips.Length], volume);
            step = (step + 1) % bank.clips.Length;
            return;
        }
    }
}
