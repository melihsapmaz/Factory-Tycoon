using FactoryTycoon.Core;
using UnityEngine;

namespace FactoryTycoon.UI
{
    /// <summary>
    /// Persisted Display &amp; Graphics Settings manager for Windows PC standalone builds.
    /// Applies Quality level, VSync, FPS cap, FullScreen/Windowed mode and Resolution cleanly via PlayerPrefs.
    /// </summary>
    public sealed class DisplaySettingsManager
    {
        private const string KeyFullScreen = "FT_Gfx_FullScreen";
        private const string KeyResIndex = "FT_Gfx_ResIndex";
        private const string KeyQuality = "FT_Gfx_Quality";
        private const string KeyVSync = "FT_Gfx_VSync";
        private const string KeyFpsCap = "FT_Gfx_FpsCap";

        public static readonly (int Width, int Height, string Label)[] ResolutionPresets =
        {
            (1280, 720, "1280×720"),
            (1600, 900, "1600×900"),
            (1920, 1080, "1920×1080")
        };

        public static readonly int[] FpsPresets = { 60, 120, -1 };

        public bool IsFullScreen { get; private set; } = true;
        public int ResolutionIndex { get; private set; } = 2; // 1920x1080 default
        public int QualityTier { get; private set; } = 2;     // 0=Low, 1=Medium, 2=High
        public bool VSyncEnabled { get; private set; } = true;
        public int FpsCapIndex { get; private set; } = 0;     // 0=60, 1=120, 2=Unlimited

        public string CurrentResolutionLabel => ResolutionPresets[Mathf.Clamp(ResolutionIndex, 0, ResolutionPresets.Length - 1)].Label;
        public string CurrentFpsLabel => FpsPresets[Mathf.Clamp(FpsCapIndex, 0, FpsPresets.Length - 1)] < 0
            ? Loc.Get("settings.fps_unlimited")
            : FpsPresets[Mathf.Clamp(FpsCapIndex, 0, FpsPresets.Length - 1)].ToString();

        public void LoadAndApply()
        {
            IsFullScreen = PlayerPrefs.GetInt(KeyFullScreen, 1) != 0;
            ResolutionIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyResIndex, 2), 0, ResolutionPresets.Length - 1);
            QualityTier = Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, 2), 0, 2);
            VSyncEnabled = PlayerPrefs.GetInt(KeyVSync, 1) != 0;
            FpsCapIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyFpsCap, 0), 0, FpsPresets.Length - 1);
            ApplyToUnity();
        }

        public void ToggleFullScreen()
        {
            IsFullScreen = !IsFullScreen;
            SaveAndApply();
        }

        public void SetResolutionIndex(int index)
        {
            ResolutionIndex = Mathf.Clamp(index, 0, ResolutionPresets.Length - 1);
            SaveAndApply();
        }

        public void SetQualityTier(int tier)
        {
            QualityTier = Mathf.Clamp(tier, 0, 2);
            SaveAndApply();
        }

        public void ToggleVSync()
        {
            VSyncEnabled = !VSyncEnabled;
            SaveAndApply();
        }

        public void CycleFpsCap()
        {
            FpsCapIndex = (FpsCapIndex + 1) % FpsPresets.Length;
            SaveAndApply();
        }

        private void SaveAndApply()
        {
            PlayerPrefs.SetInt(KeyFullScreen, IsFullScreen ? 1 : 0);
            PlayerPrefs.SetInt(KeyResIndex, ResolutionIndex);
            PlayerPrefs.SetInt(KeyQuality, QualityTier);
            PlayerPrefs.SetInt(KeyVSync, VSyncEnabled ? 1 : 0);
            PlayerPrefs.SetInt(KeyFpsCap, FpsCapIndex);
            PlayerPrefs.Save();
            ApplyToUnity();
        }

        private void ApplyToUnity()
        {
            int maxQ = Mathf.Max(0, QualitySettings.names.Length - 1);
            int targetQ = QualityTier switch
            {
                0 => 0,
                1 => Mathf.Min(1, maxQ),
                _ => maxQ
            };
            QualitySettings.SetQualityLevel(targetQ, applyExpensiveChanges: true);
            QualitySettings.vSyncCount = VSyncEnabled ? 1 : 0;
            Application.targetFrameRate = VSyncEnabled ? -1 : FpsPresets[FpsCapIndex];

#if !UNITY_EDITOR
            var res = ResolutionPresets[ResolutionIndex];
            Screen.SetResolution(res.Width, res.Height, IsFullScreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
#endif
        }
    }
}
