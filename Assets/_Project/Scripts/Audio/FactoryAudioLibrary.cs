using UnityEngine;

namespace FactoryTycoon.Audio
{
    /// <summary>
    /// Optional designer-assignable AudioClip overrides.
    /// Any null slot automatically falls back to ProceduralAudioBank's crisp synthesized clip,
    /// so the game has full audio immediately while remaining 100% swappable with custom .wav/.ogg assets.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioLibrary_Default", menuName = "Factory Tycoon/Data/Audio Library")]
    public sealed class FactoryAudioLibrary : ScriptableObject
    {
        [Header("UI & Feedback SFX (Optional Overrides)")]
        [SerializeField] private AudioClip _uiClick;
        [SerializeField] private AudioClip _buildPlace;
        [SerializeField] private AudioClip _buildComplete;
        [SerializeField] private AudioClip _cashRegister;
        [SerializeField] private AudioClip _contractSigned;
        [SerializeField] private AudioClip _researchComplete;
        [SerializeField] private AudioClip _milestoneFanfare;
        [SerializeField] private AudioClip _warningAlert;
        [SerializeField] private AudioClip _strikeAlarm;
        [SerializeField] private AudioClip _errorBuzz;

        [Header("Ambient & Music Loops (Optional Overrides)")]
        [SerializeField] private AudioClip _ambientMusicLoop;
        [SerializeField] private AudioClip _factoryHumLoop;

        public AudioClip AmbientMusicLoop => _ambientMusicLoop;
        public AudioClip FactoryHumLoop => _factoryHumLoop;

        public AudioClip GetSfxOverride(SoundEffectId id)
        {
            return id switch
            {
                SoundEffectId.UiClick => _uiClick,
                SoundEffectId.BuildPlace => _buildPlace,
                SoundEffectId.BuildComplete => _buildComplete,
                SoundEffectId.CashRegister => _cashRegister,
                SoundEffectId.ContractSigned => _contractSigned,
                SoundEffectId.ResearchComplete => _researchComplete,
                SoundEffectId.MilestoneFanfare => _milestoneFanfare,
                SoundEffectId.WarningAlert => _warningAlert,
                SoundEffectId.StrikeAlarm => _strikeAlarm,
                SoundEffectId.ErrorBuzz => _errorBuzz,
                _ => null
            };
        }
    }
}
