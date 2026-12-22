using System;
using System.Collections.Generic;

namespace FactoryTycoon.Core
{
    /// <summary>
    /// Deterministic fixed-tick simulation clock matching Factory Tycoon GDD v0.4:
    /// - 1 game day = 20 real seconds at 1x speed
    /// - Single shift: Monday-Friday 07:00-17:00 (10 hours/day, weekends off)
    /// - 28 days (4 weeks) = 1 financial period; 13 periods (364 days) = 1 game year
    /// - Fixed 10-game-minute ticks guarantee identical outcomes across 1x..8x speeds.
    /// </summary>
    public sealed class SimulationClock
    {
        public const double RealSecondsPerDayAt1x = 20.0;
        public const int MinutesPerTick = 10;
        public const int TicksPerHour = 60 / MinutesPerTick;      // 6
        public const int HoursPerDay = 24;
        public const int TicksPerDay = HoursPerDay * TicksPerHour; // 144
        public const int DaysPerWeek = 7;
        public const int DaysPerPeriod = 28;
        public const int PeriodsPerYear = 13;
        public const int DaysPerYear = DaysPerPeriod * PeriodsPerYear; // 364
        public const int ShiftStartHour = 7;
        public const int ShiftEndHour = 17;

        private const double TickRealSecondsAt1x = RealSecondsPerDayAt1x / TicksPerDay;
        private const double PrecisionEpsilon = 1e-9;

        private readonly HashSet<string> _activeCriticalAlerts = new HashSet<string>();

        private double _accumulator;
        private long _totalTicks;
        private int _totalDaysElapsed;
        private int _hour;
        private int _minute;
        private GameSpeed _speed;
        private GameSpeed _lastNonPausedSpeed = GameSpeed.Normal1x;

        public event Action<GameSpeed> OnSpeedChanged;
        public event Action<CalendarDate, bool> OnSimulationTick; // (date, isWorkTick)
        public event Action<CalendarDate> OnHourPassed;
        public event Action<CalendarDate> OnWorkHourPassed;
        public event Action<CalendarDate> OnShiftStarted;
        public event Action<CalendarDate> OnShiftEnded;
        public event Action<CalendarDate> OnDayPassed;
        public event Action<CalendarDate> OnWeekPassed;
        public event Action<CalendarDate> OnPeriodPassed;
        public event Action<CalendarDate> OnYearPassed;
        public event Action<string> OnCriticalPauseRequested;

        public GameSpeed Speed => _speed;
        public bool IsPaused => _speed == GameSpeed.Paused;
        public long TotalTicks => _totalTicks;
        public CalendarDate CurrentDate => new CalendarDate(_totalDaysElapsed, _hour, _minute);

        public SimulationClock(GameSpeed initialSpeed = GameSpeed.Paused, int startHour = ShiftStartHour)
        {
            _speed = initialSpeed;
            if (initialSpeed != GameSpeed.Paused)
            {
                _lastNonPausedSpeed = initialSpeed;
            }
            _hour = Math.Clamp(startHour, 0, HoursPerDay - 1);
            _minute = 0;
        }

        public void SetSpeed(GameSpeed newSpeed)
        {
            if (_speed == newSpeed)
            {
                return;
            }

            _speed = newSpeed;
            if (newSpeed != GameSpeed.Paused)
            {
                _lastNonPausedSpeed = newSpeed;
            }

            OnSpeedChanged?.Invoke(_speed);
        }

        public void TogglePause()
        {
            SetSpeed(IsPaused ? _lastNonPausedSpeed : GameSpeed.Paused);
        }

        public void StepSpeedUp() => SetSpeed(_speed.StepUp());
        public void StepSpeedDown() => SetSpeed(_speed.StepDown());

        /// <summary>
        /// Requests an automatic pause for a critical event.
        /// Duplicate alert keys will not repeatedly pause the game until cleared.
        /// </summary>
        public bool RequestCriticalPause(string alertKey)
        {
            if (string.IsNullOrEmpty(alertKey) || !_activeCriticalAlerts.Add(alertKey))
            {
                return false;
            }

            SetSpeed(GameSpeed.Paused);
            OnCriticalPauseRequested?.Invoke(alertKey);
            return true;
        }

        public void ClearCriticalAlert(string alertKey)
        {
            if (!string.IsNullOrEmpty(alertKey))
            {
                _activeCriticalAlerts.Remove(alertKey);
            }
        }

        /// <summary>
        /// Advances the clock by real-world seconds, executing deterministic fixed ticks.
        /// Returns the number of simulation ticks executed.
        /// </summary>
        public int AdvanceRealSeconds(double realDeltaSeconds)
        {
            if (IsPaused || realDeltaSeconds <= 0.0)
            {
                return 0;
            }

            _accumulator += realDeltaSeconds * _speed.ToMultiplier();
            int executedTicks = 0;

            while (_accumulator + PrecisionEpsilon >= TickRealSecondsAt1x)
            {
                _accumulator -= TickRealSecondsAt1x;
                if (_accumulator < 0.0)
                {
                    _accumulator = 0.0;
                }

                ExecuteSingleTick();
                executedTicks++;

                // Stop immediately if a listener triggered a critical pause mid-frame
                if (IsPaused)
                {
                    _accumulator = 0.0;
                    break;
                }
            }

            return executedTicks;
        }

        private void ExecuteSingleTick()
        {
            CalendarDate tickStartDate = CurrentDate;
            bool wasWorkTick = tickStartDate.IsShiftActive;

            _totalTicks++;
            _minute += MinutesPerTick;

            bool hourChanged = false;
            bool dayChanged = false;

            if (_minute >= 60)
            {
                _minute = 0;
                _hour++;
                hourChanged = true;

                if (_hour >= HoursPerDay)
                {
                    _hour = 0;
                    _totalDaysElapsed++;
                    dayChanged = true;
                }
            }

            CalendarDate now = CurrentDate;
            OnSimulationTick?.Invoke(now, wasWorkTick);

            if (!hourChanged)
            {
                return;
            }

            OnHourPassed?.Invoke(now);

            if (wasWorkTick)
            {
                OnWorkHourPassed?.Invoke(now);
            }

            if (now.IsWorkday && now.Hour == ShiftStartHour)
            {
                OnShiftStarted?.Invoke(now);
            }
            else if (tickStartDate.IsWorkday && now.Hour == ShiftEndHour)
            {
                OnShiftEnded?.Invoke(now);
            }

            if (!dayChanged)
            {
                return;
            }

            OnDayPassed?.Invoke(now);

            if (_totalDaysElapsed % DaysPerWeek == 0)
            {
                OnWeekPassed?.Invoke(now);
            }

            if (_totalDaysElapsed % DaysPerPeriod == 0)
            {
                OnPeriodPassed?.Invoke(now);
            }

            if (_totalDaysElapsed % DaysPerYear == 0)
            {
                OnYearPassed?.Invoke(now);
            }
        }

        public void RestoreCalendarState(int totalDaysElapsed, int hour, int minute)
        {
            _totalDaysElapsed = Math.Max(0, totalDaysElapsed);
            _hour = Math.Clamp(hour, 0, HoursPerDay - 1);
            _minute = Math.Clamp((minute / MinutesPerTick) * MinutesPerTick, 0, 50);
            _accumulator = 0.0;
            SetSpeed(GameSpeed.Paused);
            OnSimulationTick?.Invoke(CurrentDate, CurrentDate.IsShiftActive);
        }
    }
}
