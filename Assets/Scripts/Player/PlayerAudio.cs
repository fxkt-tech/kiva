using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using Kiva.Core;
using Kiva.Lobby;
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

        struct MovementClips
        {
            public AudioClip[] walk, run, takeoff, landing;
        }

        // Footsteps and jump foley shared by every character.
        internal const string MovementAudio = MechDefinition.DefaultFolder + "/MovementAudio";
        const string OriginalMovement = MovementAudio + "/";
        [Header("音源")]
        [Tooltip("脚步和动作音效的混音分组。")]
        [SerializeField] AudioMixerGroup sfxGroup;
        [Tooltip("起跳和落地的后备音效：角色素材里没有对应地面的片段时播放。")]
        [SerializeField] AudioClip jump, land;
        [Tooltip("空中风声循环、贴墙摩擦声，以及高速落在金属面上的声音。")]
        [SerializeField] AudioClip wind, scrape, metalLanding;
        [Tooltip("按地面材质配置的脚步片段。")]
        [SerializeField] Footsteps[] footsteps;
        [Tooltip("每走过这段距离播放一次脚步声。")]
        [SerializeField, Min(.1f)] float stride = .95f;
        AudioSource source, airflow, rubbing;
        MovementClips[] original;
        AudioClip[] takeoffCloth, landingCloth;
        AudioClip[] takeoffVoice, landingVoice;
        AudioSource jumpVoice;
        string movementVoiceFolder;
        AssetScope assets;
        readonly Dictionary<string, AudioClip[]> movementVoices = new();
        Vector3 previousPosition;
        float distance;
        bool wasGrounded;
        int step;
        int voiceVariant;

        void Awake()
        {
            source = CreateVoice(gameObject, sfxGroup);
            rubbing = CreateVoice(gameObject, sfxGroup);
            airflow = CreateVoice(gameObject, sfxGroup, wind);
        }

        // The scope must already hold MovementAudio and the character's MovementVoice folder.
        internal void Bind(AssetScope scope)
        {
            assets = scope;
            var surfaces = (SurfaceKind[])Enum.GetValues(typeof(SurfaceKind));
            original = new MovementClips[surfaces.Length];
            foreach (var surface in surfaces)
            {
                string path = OriginalMovement + surface + "/";
                original[(int)surface] = new MovementClips
                {
                    walk = assets.GetAll<AudioClip>(path + "Walk"),
                    run = assets.GetAll<AudioClip>(path + "Run"),
                    takeoff = assets.GetAll<AudioClip>(path + "Takeoff"),
                    landing = assets.GetAll<AudioClip>(path + "Landing")
                };
            }
            takeoffCloth = assets.GetAll<AudioClip>(OriginalMovement + "Cloth/Takeoff");
            landingCloth = assets.GetAll<AudioClip>(OriginalMovement + "Cloth/Landing");
            takeoffVoice = assets.GetAll<AudioClip>(OriginalMovement + "Chinese/Jump");
            landingVoice = assets.GetAll<AudioClip>(OriginalMovement + "Chinese/Land");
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

        internal AudioSource CreateSfxSource(GameObject owner) => CreateVoice(owner, sfxGroup);

        public void ResetMovement()
        {
            ResetStride();
            source.Stop();
            rubbing.Stop();
            airflow.Stop();
            if (jumpVoice) jumpVoice.Stop();
            airflow.volume = 0;
        }

        internal void PlayJumpVoice(bool landed)
        {
            PlayMovementVoice(landed ? landingVoice : takeoffVoice);
        }

        internal void BindMovementVoice(string folder)
        {
            movementVoiceFolder = folder;
            movementVoices.Clear();
        }

        internal void PlayMovementVoice(string cue)
        {
            if (movementVoiceFolder == null || assets == null) return;
            if (!movementVoices.TryGetValue(cue, out var clips))
                movementVoices[cue] = clips = assets.GetAll<AudioClip>(movementVoiceFolder + cue);
            PlayMovementVoice(clips);
        }

        void PlayMovementVoice(AudioClip[] clips)
        {
            if (clips.Length == 0 || !AudioManager.Instance) return;
            if (!jumpVoice) jumpVoice = AudioManager.Instance.CreateCharacterVoice(gameObject);
            jumpVoice.PlayOneShot(clips[(voiceVariant++ & int.MaxValue) % clips.Length], .84f);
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
                var surface = Surface(ground.collider, ground.normal);
                if (!PlayVariant(OriginalClips(surface).takeoff, .9f))
                    source.PlayOneShot(jump);
                PlayVariant(takeoffCloth, .5f);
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

        internal void StepSound(RaycastHit ground, Footfall stepSound)
        {
            var surface = Surface(ground.collider, ground.normal);
            var clips = OriginalClips(surface);
            bool running = stepSound == Footfall.Run;
            float volume = running ? 1f : .8f;
            if (!PlayVariant(running ? clips.run : clips.walk, volume))
                PlayFootstep(surface, volume);
        }

        public void Impact(ContactPoint contact, bool floor, float speed)
        {
            var surface = Surface(contact.otherCollider, contact.normal);
            float level = Mathf.Lerp(.26f, 1f, Mathf.InverseLerp(1.4f, 12, speed));
            if (floor)
            {
                PlayVariant(landingCloth, level * .45f);
                if (PlayVariant(OriginalClips(surface).landing, level)) return;
            }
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

        MovementClips OriginalClips(SurfaceKind surface) =>
            (uint)surface < original.Length ? original[(int)surface] : default;

        void PlayFootstep(SurfaceKind surface, float volume)
        {
            foreach (var bank in footsteps)
                if (bank.surface == surface && PlayVariant(bank.clips, volume)) return;
        }

        bool PlayVariant(AudioClip[] clips, float volume)
        {
            if (clips == null || clips.Length == 0) return false;
            source.PlayOneShot(clips[step % clips.Length], volume);
            step = (step + 1) & int.MaxValue;
            return true;
        }
    }
}
