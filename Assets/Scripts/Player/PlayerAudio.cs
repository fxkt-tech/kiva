using System;
using UnityEngine;
using UnityEngine.Audio;
using Kiva.Workshop;

namespace Kiva.Player
{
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
        [SerializeField] AudioClip wind, scrape, metalLanding;
        [SerializeField] Footsteps[] footsteps;
        [SerializeField, Min(.1f)] float stride = .95f;
        AudioSource source, airflow, rubbing;
        Vector3 previousPosition;
        float distance;
        bool wasGrounded;
        int step;

        void Awake()
        {
            source = CreateVoice(gameObject, sfxGroup);
            rubbing = CreateVoice(gameObject, sfxGroup);
            airflow = CreateVoice(gameObject, sfxGroup, wind);
        }

        internal static AudioSource CreateVoice(GameObject owner, AudioMixerGroup group, AudioClip loop = null)
        {
            var voice = owner.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.outputAudioMixerGroup = group;
            if (loop)
            {
                voice.clip = loop;
                voice.loop = true;
                voice.volume = 0;
            }
            return voice;
        }

        public void ResetStride()
        {
            wasGrounded = false;
            distance = 0;
        }

        public void ResetMovement()
        {
            ResetStride();
            source.Stop();
            rubbing.Stop();
            airflow.Stop();
            airflow.volume = 0;
        }

        public void Air(float speed, float dt)
        {
            if (dt <= 0) return;
            float amount = Mathf.InverseLerp(3.5f, 17f, speed);
            float target = .95f * amount * Mathf.Sqrt(amount);
            airflow.volume = Mathf.MoveTowards(airflow.volume, target, dt * (target > airflow.volume ? 3 : 2));
            airflow.pitch = .84f + .25f * amount;
            if (airflow.volume > 0 && !airflow.isPlaying) airflow.Play();
            else if (airflow.volume == 0 && airflow.isPlaying) airflow.Stop();
        }

        public void Sample(Vector3 position, RaycastHit ground, bool grounded, bool moving, bool jumped)
        {
            if (jumped)
            {
                source.PlayOneShot(jump);
                distance = 0;
            }
            else if (!grounded) distance = 0;
            else if (wasGrounded && moving)
            {
                distance += Vector3.ProjectOnPlane(position - previousPosition, ground.normal).magnitude;
                if (distance >= stride)
                {
                    distance %= stride;
                    PlayFootstep(Surface(ground.collider, ground.normal), 1f);
                }
            }
            previousPosition = position;
            wasGrounded = grounded && !jumped;
        }

        public void Impact(ContactPoint contact, bool floor, float speed)
        {
            var surface = Surface(contact.otherCollider, contact.normal);
            float level = Mathf.Lerp(.26f, 1f, Mathf.InverseLerp(1.4f, 12, speed));
            if (floor && surface == SurfaceKind.Metal && speed >= 4)
                source.PlayOneShot(metalLanding, level);
            else
            {
                source.PlayOneShot(land, level);
                PlayFootstep(surface, level * .65f);
            }
        }

        public void Scrape(float speed, float side)
        {
            rubbing.panStereo = .72f * side;
            rubbing.PlayOneShot(scrape, Mathf.Lerp(.45f, 1, Mathf.InverseLerp(6, 15, speed)));
        }

        static SurfaceKind Surface(Collider collider, Vector3 normal)
        {
            var face = collider.GetComponentInParent<WorkshopFace>();
            if (face) return face.Kind;
            // A closed movable brick has one box collider for its six painted faces.
            var block = collider.GetComponentInParent<WorkshopBlock>();
            if (!block) return SurfaceKind.Rock;
            var local = block.transform.InverseTransformDirection(normal);
            int side = 0;
            for (int i = 1; i < 6; i++)
                if (Vector3.Dot(local, PaperTerrain.Neighbour(i)) > Vector3.Dot(local, PaperTerrain.Neighbour(side))) side = i;
            return block.Faces.At(side);
        }

        void PlayFootstep(SurfaceKind surface, float volume)
        {
            foreach (var bank in footsteps)
            {
                if (bank.surface != surface || bank.clips.Length == 0) continue;
                source.PlayOneShot(bank.clips[step % bank.clips.Length], volume);
                step = (step + 1) % bank.clips.Length;
                return;
            }
        }
    }
}
