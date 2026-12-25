using System;
using FactoryTycoon.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FactoryTycoon.Grid
{
    public enum AtmosphereLightingMode
    {
        AutoSlowCycle = 0,
        FixedDay = 1,
        FixedSunset = 2,
        FixedNight = 3
    }

    /// <summary>
    /// Drives a decoupled, relaxed real-time Day/Night cycle (independent of 1x-8x economic speed so shadows
    /// never flicker or whip around), plus Fixed Day / Sunset / Night modes persisted in PlayerPrefs,
    /// warm dusk/night streetlamps & glowing factory windows, atmospheric fog, and URP post-processing.
    /// </summary>
    public sealed class IndustrialAtmosphereController : MonoBehaviour
    {
        private const string PrefKeyLightingMode = "FT_Gfx_LightingMode";

        public static event Action<AtmosphereLightingMode> OnLightingModeChanged;

        [Header("Scene References (Auto-Resolved if Empty)")]
        [SerializeField] private TimeController _timeController;
        [SerializeField] private Light _sunLight;
        [SerializeField] private Volume _globalVolume;
        [SerializeField] private IndustrialEnvironmentBuilder _environmentBuilder;
        [SerializeField] private GridSystemView _gridSystemView;

        [Header("Scenic Real-Time Cycle (Decoupled from 1x-8x Economy Speed)")]
        [SerializeField, Min(60f)] private float _fullVisualCycleRealSeconds = 360f; // 6 real minutes = 1 full scenic day
        [SerializeField, Range(0f, 24f)] private float _startingVisualHour = 9.5f;

        [Header("Lighting Tuning")]
        [SerializeField] private float _daySunIntensity = 1.38f;
        [SerializeField] private float _sunsetSunIntensity = 1.05f;
        [SerializeField] private float _nightMoonIntensity = 0.44f;
        [SerializeField] private float _streetLampMaxIntensity = 11.0f;

        private float _scenicHour = 9.5f;
        private float _displayedHour = 9.5f;
        private float? _previewHourOverride;
        private VolumeProfile _runtimeProfile;
        private ColorAdjustments _colorAdjustments;
        private Bloom _bloom;

        public static AtmosphereLightingMode LightingMode
        {
            get => (AtmosphereLightingMode)Mathf.Clamp(PlayerPrefs.GetInt(PrefKeyLightingMode, (int)AtmosphereLightingMode.AutoSlowCycle), 0, 3);
        }

        public static void SetLightingMode(AtmosphereLightingMode mode)
        {
            PlayerPrefs.SetInt(PrefKeyLightingMode, (int)mode);
            PlayerPrefs.Save();
            OnLightingModeChanged?.Invoke(mode);
        }

        public float CurrentVisualHour => _displayedHour;
        public float NightFactor { get; private set; }

        public void SetPreviewHourOverride(float? hour0To24)
        {
            _previewHourOverride = hour0To24;
            if (hour0To24.HasValue)
            {
                _displayedHour = Mathf.Repeat(hour0To24.Value, 24f);
                ApplyAtmosphere(_displayedHour);
            }
        }

        private void Awake()
        {
            if (!_timeController) _timeController = FindAnyObjectByType<TimeController>();
            if (!_environmentBuilder) _environmentBuilder = FindAnyObjectByType<IndustrialEnvironmentBuilder>();
            if (!_gridSystemView) _gridSystemView = FindAnyObjectByType<GridSystemView>();
            if (!_globalVolume) _globalVolume = GetComponent<Volume>() ?? FindAnyObjectByType<Volume>();

            if (!_sunLight)
            {
                var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional)
                    {
                        _sunLight = lights[i];
                        break;
                    }
                }
            }

            ConfigureCameraPostProcessing();
            ConfigureGlobalPostProcessingVolume();
        }

        private void Start()
        {
            _scenicHour = Mathf.Repeat(_startingVisualHour, 24f);
            _displayedHour = ResolveTargetHour();
            ApplyAtmosphere(_displayedHour);
        }

        private void Update()
        {
            if (!_previewHourOverride.HasValue && LightingMode == AtmosphereLightingMode.AutoSlowCycle)
            {
                bool isSimRunning = _timeController != null && !_timeController.Clock.IsPaused;
                if (isSimRunning)
                {
                    // Gentle, fixed real-time progression: 6 real minutes per full 24h cycle (completely immune to 1x-8x speed!)
                    float hoursPerRealSecond = 24f / Mathf.Max(60f, _fullVisualCycleRealSeconds);
                    _scenicHour = Mathf.Repeat(_scenicHour + Time.unscaledDeltaTime * hoursPerRealSecond, 24f);
                }
            }

            float targetHour = ResolveTargetHour();
            float diff = Mathf.DeltaAngle(_displayedHour * 15f, targetHour * 15f) / 15f;
            float maxStep = Time.unscaledDeltaTime * 6f;
            if (Mathf.Abs(diff) <= 0.0005f)
            {
                _displayedHour = targetHour;
            }
            else
            {
                _displayedHour = Mathf.Repeat(_displayedHour + Mathf.Clamp(diff, -maxStep, maxStep), 24f);
            }

            ApplyAtmosphere(_displayedHour);
        }

        private float ResolveTargetHour()
        {
            if (_previewHourOverride.HasValue) return Mathf.Repeat(_previewHourOverride.Value, 24f);

            return LightingMode switch
            {
                AtmosphereLightingMode.FixedDay => 10.5f,
                AtmosphereLightingMode.FixedSunset => 17.55f,
                AtmosphereLightingMode.FixedNight => 21.5f,
                _ => _scenicHour
            };
        }

        private void ConfigureCameraPostProcessing()
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;

            var urpCam = cam.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam != null)
            {
                urpCam.renderPostProcessing = true;
                urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }
        }

        private void ConfigureGlobalPostProcessingVolume()
        {
            if (_globalVolume == null) return;

            _runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _runtimeProfile.name = "RuntimeIndustrialAtmosphereProfile";

            var tonemap = _runtimeProfile.Add<Tonemapping>(overrides: true);
            tonemap.mode.value = TonemappingMode.ACES;

            _bloom = _runtimeProfile.Add<Bloom>(overrides: true);
            _bloom.threshold.value = 0.98f;
            _bloom.intensity.value = 0.28f;
            _bloom.scatter.value = 0.62f;

            _colorAdjustments = _runtimeProfile.Add<ColorAdjustments>(overrides: true);
            _colorAdjustments.postExposure.value = 0.06f;
            _colorAdjustments.contrast.value = 9f;
            _colorAdjustments.saturation.value = 11f;

            var vignette = _runtimeProfile.Add<Vignette>(overrides: true);
            vignette.intensity.value = 0.13f;
            vignette.smoothness.value = 0.45f;

            _globalVolume.isGlobal = true;
            _globalVolume.priority = 10f;
            _globalVolume.profile = _runtimeProfile;
        }

        private void ApplyAtmosphere(float hour)
        {
            // Compute daylight (0 = night, 1 = full day) and golden-hour sunset/sunrise factor (0..1)
            float dayFactor;
            if (hour >= 6f && hour < 8.5f) dayFactor = Mathf.SmoothStep(0f, 1f, (hour - 6f) / 2.5f);
            else if (hour >= 8.5f && hour <= 16.5f) dayFactor = 1f;
            else if (hour > 16.5f && hour <= 19.5f) dayFactor = 1f - Mathf.SmoothStep(0f, 1f, (hour - 16.5f) / 3.0f);
            else dayFactor = 0f;

            float sunriseFactor = Mathf.Exp(-Mathf.Pow((hour - 7.1f) / 1.15f, 2f));
            float sunsetFactor = Mathf.Exp(-Mathf.Pow((hour - 17.6f) / 1.25f, 2f));
            float goldenFactor = Mathf.Clamp01(Mathf.Max(sunriseFactor * 0.85f, sunsetFactor));
            NightFactor = 1f - dayFactor;

            // 1. Directional Sun / Moon rotation & color
            if (_sunLight != null)
            {
                float sunYaw;
                float sunPitch;
                if (dayFactor > 0.05f)
                {
                    float dayT = Mathf.InverseLerp(6f, 19.5f, hour);
                    // Calm isometric sun arc: subtle azimuth drift so shadows stay grounded and soothing
                    sunYaw = Mathf.Lerp(-38f, 48f, dayT);
                    sunPitch = Mathf.Sin(dayT * Mathf.PI) * 28f + 26f; // 26° at dawn/dusk, 54° at midday
                }
                else
                {
                    // Gentle isometric moonlight angle
                    sunYaw = 45f;
                    sunPitch = 44f;
                }

                _sunLight.transform.rotation = Quaternion.Euler(sunPitch, sunYaw, 0f);
                _sunLight.shadows = LightShadows.Soft;
                _sunLight.shadowStrength = Mathf.Lerp(0.45f, 0.78f, dayFactor);

                Color daySunColor = new Color(1.00f, 0.96f, 0.90f);
                Color goldenSunColor = new Color(1.00f, 0.64f, 0.34f);
                Color moonColor = new Color(0.45f, 0.60f, 0.88f);

                Color c = Color.Lerp(moonColor, daySunColor, dayFactor);
                c = Color.Lerp(c, goldenSunColor, goldenFactor * 0.82f);
                _sunLight.color = c;

                float targetInt = Mathf.Lerp(_nightMoonIntensity, _daySunIntensity, dayFactor);
                targetInt = Mathf.Lerp(targetInt, _sunsetSunIntensity, goldenFactor * 0.45f);
                _sunLight.intensity = targetInt;
            }

            // 2. Trilight Ambient & Atmospheric Fog & Camera Sky
            RenderSettings.ambientMode = AmbientMode.Trilight;
            Color skyDay = new Color(0.58f, 0.74f, 0.88f);
            Color skyGolden = new Color(0.86f, 0.58f, 0.44f);
            Color skyNight = new Color(0.11f, 0.16f, 0.27f);
            Color sky = Color.Lerp(Color.Lerp(skyNight, skyDay, dayFactor), skyGolden, goldenFactor * 0.65f);

            Color eqDay = new Color(0.47f, 0.53f, 0.58f);
            Color eqGolden = new Color(0.64f, 0.44f, 0.34f);
            Color eqNight = new Color(0.09f, 0.12f, 0.20f);
            Color eq = Color.Lerp(Color.Lerp(eqNight, eqDay, dayFactor), eqGolden, goldenFactor * 0.55f);

            Color gndDay = new Color(0.28f, 0.29f, 0.30f);
            Color gndNight = new Color(0.06f, 0.08f, 0.12f);
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = eq;
            RenderSettings.ambientGroundColor = Color.Lerp(gndNight, gndDay, dayFactor);

            // Subtle atmospheric horizon fog tuned for 5x metropolis & far aerial zoom-out (175m)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 280f;
            RenderSettings.fogEndDistance = 680f;
            Color fogDay = new Color(0.75f, 0.84f, 0.90f);
            Color fogGolden = new Color(0.84f, 0.62f, 0.48f);
            Color fogNight = new Color(0.08f, 0.11f, 0.18f);
            Color fogCol = Color.Lerp(Color.Lerp(fogNight, fogDay, dayFactor), fogGolden, goldenFactor * 0.6f);
            RenderSettings.fogColor = fogCol;

            var cam = UnityEngine.Camera.main;
            if (cam != null)
            {
                cam.backgroundColor = fogCol;
            }

            // 3. Streetlamps & Glowing Windows (turn on smoothly at dusk!)
            float lampGlow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.72f, NightFactor + goldenFactor * 0.35f));

            if (_environmentBuilder != null)
            {
                var lights = _environmentBuilder.StreetLampLights;
                for (int i = 0; i < lights.Count; i++)
                {
                    var pt = lights[i];
                    if (pt == null) continue;
                    bool on = lampGlow > 0.02f;
                    pt.enabled = on;
                    pt.intensity = lampGlow * _streetLampMaxIntensity;
                }

                IndustrialTextureFactory.SetEmission(
                    _environmentBuilder.StreetLampEmissiveMaterial,
                    new Color(1.0f, 0.76f, 0.32f) * (lampGlow * 3.0f));

                IndustrialTextureFactory.SetEmission(
                    _environmentBuilder.RuntimeWindowMaterial,
                    new Color(1.0f, 0.78f, 0.44f) * (lampGlow * 0.90f));
            }

            if (_gridSystemView != null)
            {
                _gridSystemView.SetWindowNightGlow(lampGlow);
            }

            if (_bloom != null)
            {
                _bloom.intensity.value = Mathf.Lerp(0.20f, 0.34f, lampGlow);
            }
        }

        private void OnDestroy()
        {
            if (_runtimeProfile != null)
            {
                Destroy(_runtimeProfile);
            }
        }
    }
}
