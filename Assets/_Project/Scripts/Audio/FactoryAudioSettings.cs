using System;
using UnityEngine;

namespace FactoryTycoon.Audio
{
    public enum SoundEffectId
    {
        UiClick = 0,
        BuildPlace = 1,
        BuildComplete = 2,
        CashRegister = 3,
        ContractSigned = 4,
        ResearchComplete = 5,
        MilestoneFanfare = 6,
        WarningAlert = 7,
        StrikeAlarm = 8,
        ErrorBuzz = 9
    }

    /// <summary>
    /// Runtime audio mixer preferences persisted automatically to PlayerPrefs.
    /// </summary>
    [Serializable]
    public sealed class FactoryAudioSettings
    {
        private const string KeyMaster = "FT_Audio_Master";
        private const string KeyMusic = "FT_Audio_Music";
        private const string KeySfx = "FT_Audio_Sfx";
        private const string KeyAmbient = "FT_Audio_Ambient";
        private const string KeyMuted = "FT_Audio_Muted";

        public float MasterVolume { get; private set; } = 0.85f;
        public float MusicVolume { get; private set; } = 0.35f;
        public float SfxVolume { get; private set; } = 0.75f;
        public float AmbientVolume { get; private set; } = 0.45f;
        public bool IsMuted { get; private set; }

        public float EffectiveMusicVolume => IsMuted ? 0f : MasterVolume * MusicVolume;
        public float EffectiveSfxVolume => IsMuted ? 0f : MasterVolume * SfxVolume;
        public float EffectiveAmbientVolume => IsMuted ? 0f : MasterVolume * AmbientVolume;

        public void SetMaster(float value, bool save = true)
        {
            MasterVolume = Mathf.Clamp01(value);
            if (save) SaveToPlayerPrefs();
        }

        public void SetMusic(float value, bool save = true)
        {
            MusicVolume = Mathf.Clamp01(value);
            if (save) SaveToPlayerPrefs();
        }

        public void SetSfx(float value, bool save = true)
        {
            SfxVolume = Mathf.Clamp01(value);
            if (save) SaveToPlayerPrefs();
        }

        public void SetAmbient(float value, bool save = true)
        {
            AmbientVolume = Mathf.Clamp01(value);
            if (save) SaveToPlayerPrefs();
        }

        public void SetMuted(bool muted, bool save = true)
        {
            IsMuted = muted;
            if (save) SaveToPlayerPrefs();
        }

        public void LoadFromPlayerPrefs()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMaster, 0.85f));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusic, 0.35f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfx, 0.75f));
            AmbientVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyAmbient, 0.45f));
            IsMuted = PlayerPrefs.GetInt(KeyMuted, 0) != 0;
        }

        public void SaveToPlayerPrefs()
        {
            PlayerPrefs.SetFloat(KeyMaster, MasterVolume);
            PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
            PlayerPrefs.SetFloat(KeySfx, SfxVolume);
            PlayerPrefs.SetFloat(KeyAmbient, AmbientVolume);
            PlayerPrefs.SetInt(KeyMuted, IsMuted ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
