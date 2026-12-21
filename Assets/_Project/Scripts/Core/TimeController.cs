using UnityEngine;

namespace FactoryTycoon.Core
{
    /// <summary>
    /// Unity MonoBehaviour host for the pure-C# SimulationClock.
    /// Clamps frame spikes so alt-tabbing never corrupts simulation pacing.
    /// </summary>
    public sealed class TimeController : MonoBehaviour
    {
        [SerializeField] private GameSpeed _initialSpeed = GameSpeed.Paused;
        [SerializeField, Range(0.05f, 1f)] private float _maxDeltaTimeClamp = 0.25f;

        private SimulationClock _clock;

        public SimulationClock Clock => _clock ??= new SimulationClock(_initialSpeed);

        private void Awake()
        {
            _clock ??= new SimulationClock(_initialSpeed);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, _maxDeltaTimeClamp);
            Clock.AdvanceRealSeconds(dt);
        }

        public void SetSpeed(GameSpeed speed) => Clock.SetSpeed(speed);
        public void TogglePause() => Clock.TogglePause();
        public void StepSpeedUp() => Clock.StepSpeedUp();
        public void StepSpeedDown() => Clock.StepSpeedDown();
    }
}
