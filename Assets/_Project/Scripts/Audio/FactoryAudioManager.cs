using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryTycoon.Audio
{
    /// <summary>
    /// Central audio playback controller for Factory Tycoon:
    /// - Polyphonic SFX pool with per-effect cooldown throttling (safe at 8x simulation speed)
    /// - Seamless ambient background music loop
    /// - Dynamic industrial machinery hum that smoothly fades in while machines actively produce
    /// - Live Master/Music/SFX/Ambient volume controls persisted to PlayerPrefs
    /// </summary>
    public sealed class FactoryAudioManager : MonoBehaviour
    {
        [Header("Optional Designer Audio Library (Falls back to procedural PCM)")]
        [SerializeField] private FactoryAudioLibrary _library;
        [SerializeField, Range(2, 8)] private int _sfxChannelCount = 5;
        [SerializeField] private bool _playMusicOnStart = true;

        public event Action OnAudioSettingsChanged;

        public FactoryAudioSettings Settings { get; } = new FactoryAudioSettings();

        private readonly Dictionary<SoundEffectId, AudioClip> _sfxClips = new Dictionary<SoundEffectId, AudioClip>();
        private readonly Dictionary<SoundEffectId, float> _lastPlayedUnscaledTime = new Dictionary<SoundEffectId, float>();
        private AudioSource[] _sfxSources;
        private AudioSource _musicSource;
        private AudioSource _ambientHumSource;
        private int _nextSfxChannel;
        private bool _machineryHumActive;
        private float _currentHumBlend;

        private void Awake()
        {
            Settings.LoadFromPlayerPrefs();
            InitializeAudioSources();
            BuildOrLoadClips();
            ApplyVolumesImmediate();
        }

        private void Start()
        {
            if (_playMusicOnStart && _musicSource != null && _musicSource.clip != null)
            {
                _musicSource.Play();
            }

            if (_ambientHumSource != null && _ambientHumSource.clip != null)
            {
                _ambientHumSource.volume = 0f;
                _ambientHumSource.Play();
            }
        }

        private void Update()
        {
            float targetBlend = _machineryHumActive ? 1f : 0f;
            _currentHumBlend = Mathf.MoveTowards(_currentHumBlend, targetBlend, Time.unscaledDeltaTime * 1.8f);
            if (_ambientHumSource != null)
            {
                _ambientHumSource.volume = Settings.EffectiveAmbientVolume * _currentHumBlend;
            }
        }

        public void SetLibrary(FactoryAudioLibrary library)
        {
            _library = library;
            if (_sfxSources != null)
            {
                BuildOrLoadClips();
            }
        }

        public void PlaySfx(SoundEffectId id, float volumeScale = 1f, float pitchJitter = 0.04f)
        {
            if (Settings.IsMuted || Settings.EffectiveSfxVolume <= 0.001f) return;
            if (_sfxSources == null || _sfxSources.Length == 0) return;
            if (!_sfxClips.TryGetValue(id, out var clip) || clip == null) return;

            float minCooldown = id == SoundEffectId.UiClick ? 0.04f : 0.18f;
            float now = Time.unscaledTime;
            if (_lastPlayedUnscaledTime.TryGetValue(id, out float last) && (now - last) < minCooldown)
            {
                return;
            }
            _lastPlayedUnscaledTime[id] = now;

            var src = _sfxSources[_nextSfxChannel];
            _nextSfxChannel = (_nextSfxChannel + 1) % _sfxSources.Length;

            src.pitch = pitchJitter > 0f ? 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter) : 1f;
            src.volume = Mathf.Clamp01(Settings.EffectiveSfxVolume * volumeScale);
            src.PlayOneShot(clip);
        }

        public void SetFactoryMachineryActive(bool active)
        {
            _machineryHumActive = active;
        }

        public void SetMasterVolume(float v)
        {
            Settings.SetMaster(v);
            ApplyVolumesImmediate();
            OnAudioSettingsChanged?.Invoke();
        }

        public void SetMusicVolume(float v)
        {
            Settings.SetMusic(v);
            ApplyVolumesImmediate();
            OnAudioSettingsChanged?.Invoke();
        }

        public void SetSfxVolume(float v)
        {
            Settings.SetSfx(v);
            ApplyVolumesImmediate();
            OnAudioSettingsChanged?.Invoke();
        }

        public void SetAmbientVolume(float v)
        {
            Settings.SetAmbient(v);
            ApplyVolumesImmediate();
            OnAudioSettingsChanged?.Invoke();
        }

        public void ToggleMute()
        {
            Settings.SetMuted(!Settings.IsMuted);
            ApplyVolumesImmediate();
            OnAudioSettingsChanged?.Invoke();
        }

        public void ApplyVolumesImmediate()
        {
            if (_musicSource != null)
            {
                _musicSource.volume = Settings.EffectiveMusicVolume;
            }
            if (_ambientHumSource != null)
            {
                _ambientHumSource.volume = Settings.EffectiveAmbientVolume * _currentHumBlend;
            }
        }

        private void InitializeAudioSources()
        {
            _musicSource = CreateChildSource("MusicSource", loop: true);
            _ambientHumSource = CreateChildSource("FactoryHumSource", loop: true);

            _sfxSources = new AudioSource[Mathf.Max(2, _sfxChannelCount)];
            for (int i = 0; i < _sfxSources.Length; i++)
            {
                _sfxSources[i] = CreateChildSource($"SfxChannel_{i}", loop: false);
            }
        }

        private AudioSource CreateChildSource(string childName, bool loop)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f; // Clean 2D studio mix for RTS/Tycoon camera
            return src;
        }

        private void BuildOrLoadClips()
        {
            _sfxClips.Clear();
            foreach (SoundEffectId id in Enum.GetValues(typeof(SoundEffectId)))
            {
                AudioClip custom = _library != null ? _library.GetSfxOverride(id) : null;
                _sfxClips[id] = custom != null ? custom : ProceduralAudioBank.CreateSfxClip(id);
            }

            if (_musicSource != null)
            {
                AudioClip customMusic = _library != null ? _library.AmbientMusicLoop : null;
                _musicSource.clip = customMusic != null ? customMusic : ProceduralAudioBank.CreateAmbientMusicLoop();
            }

            if (_ambientHumSource != null)
            {
                AudioClip customHum = _library != null ? _library.FactoryHumLoop : null;
                _ambientHumSource.clip = customHum != null ? customHum : ProceduralAudioBank.CreateFactoryHumLoop();
            }
        }
    }
}
