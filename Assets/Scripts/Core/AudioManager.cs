using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Kiva.Core
{
    [RequireComponent(typeof(AudioListener))]
    public sealed class AudioManager : MonoBehaviour
    {
        [Serializable]
        public sealed class Track
        {
            public string title;
            public AudioClip clip;
        }

        [Header("曲目")]
        [Tooltip("大厅歌单，顺序就是下拉列表的顺序。")]
        [SerializeField] Track[] lobbyTracks;
        [Tooltip("关卡循环曲。")]
        [SerializeField] AudioClip gameplayMusic;
        [Tooltip("按钮点击音效。")]
        [SerializeField] AudioClip buttonClick;
        [Header("混音")]
        [Tooltip("音乐、界面音效和角色语音分别送到哪个混音器分组；音量由设置页调节。")]
        [SerializeField] AudioMixerGroup musicGroup, uiGroup, voiceGroup;
        AudioSource current, outgoing, ui;
        Transform listenerView;
        const float FadeSeconds = .45f;

        public static AudioManager Instance { get; private set; }
        public int TrackCount => lobbyTracks.Length;
        public int SelectedTrack { get; private set; }
        public string Title(int index) => lobbyTracks[index].title;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInstance() => Instance = null;

        // Called by GameAssets once the startup content is loaded.
        internal static void Spawn()
        {
            if (!Instance) Instantiate(GameAssets.Get<GameObject>("Audio/AudioManager"));
        }

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            lobbyTracks = Array.FindAll(lobbyTracks, track => track != null && track.clip);
            SelectedTrack = Mathf.Max(0, Array.FindIndex(lobbyTracks, track => track.clip.name == GameSettings.Current.lobbyTrack));
            current = CreateSource(musicGroup, true);
            outgoing = CreateSource(musicGroup, true);
            ui = CreateSource(uiGroup, false);
            ui.ignoreListenerPause = true;
            GameSettings.Applied += ApplyVolumes;
            UiFeedback.Clicked += Click;
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            GameSettings.Applied -= ApplyVolumes;
            UiFeedback.Clicked -= Click;
            Instance = null;
        }

        AudioSource CreateSource(AudioMixerGroup group, bool loop) => CreateSource(gameObject, group, loop);

        internal AudioSource CreateCharacterVoice(GameObject owner) => CreateSource(owner, voiceGroup, false);

        static AudioSource CreateSource(GameObject owner, AudioMixerGroup group, bool loop)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.outputAudioMixerGroup = group;
            return source;
        }

        public void PlayLobby()
        {
            listenerView = null;
            SwitchMusic(TrackCount > 0 ? lobbyTracks[SelectedTrack].clip : null);
        }

        public void FollowView(Transform view) => listenerView = view;

        void LateUpdate()
        {
            if (listenerView) transform.SetPositionAndRotation(listenerView.position, listenerView.rotation);
        }

        public void PlayGameplay() => SwitchMusic(gameplayMusic);

        public void SelectLobbyTrack(int index)
        {
            if (index < 0 || index >= TrackCount || index == SelectedTrack) return;
            SelectedTrack = index;
            GameSettings.Current.lobbyTrack = lobbyTracks[index].clip.name;
            GameSettings.Current.Save();
            PlayLobby();
        }

        void SwitchMusic(AudioClip clip)
        {
            if (current.clip == clip) return;
            (outgoing, current) = (current, outgoing);
            // Reversing an unfinished fade can reuse the still-playing track.
            if (current.clip == clip) return;
            current.Stop();
            current.volume = 0;
            current.clip = clip;
            if (clip) current.Play();
        }

        void Update()
        {
            float step = Time.unscaledDeltaTime / FadeSeconds;
            if (current.clip && current.volume < 1) current.volume = Mathf.MoveTowards(current.volume, 1, step);
            if (!outgoing.clip) return;
            outgoing.volume = Mathf.MoveTowards(outgoing.volume, 0, step);
            if (outgoing.volume > 0) return;
            outgoing.Stop();
            outgoing.clip = null;
        }

        public void Click() => ui.PlayOneShot(buttonClick);

        public void ApplyVolumes(GameSettings settings)
        {
            var mixer = musicGroup.audioMixer;
            mixer.SetFloat("MasterVolume", Decibels(settings.masterVolume));
            mixer.SetFloat("MusicVolume", Decibels(settings.musicVolume));
            mixer.SetFloat("UIVolume", Decibels(settings.uiVolume));
            mixer.SetFloat("SFXVolume", Decibels(settings.sfxVolume));
            mixer.SetFloat("VoiceVolume", Decibels(settings.voiceVolume));
        }

        static float Decibels(float percent) => percent <= 0 ? -80 : 20 * Mathf.Log10(Mathf.Clamp(percent, .01f, 100f) / 100f);
    }
}
