using System;

namespace FactoryTycoon.Core
{
    public enum GameDayOfWeek
    {
        Monday = 0,
        Tuesday = 1,
        Wednesday = 2,
        Thursday = 3,
        Friday = 4,
        Saturday = 5,
        Sunday = 6
    }

    [Serializable]
    public readonly struct CalendarDate : IEquatable<CalendarDate>
    {
        public int Year { get; }
        public int Period { get; }          // 1..13 (each period = 28 days)
        public int DayOfPeriod { get; }     // 1..28
        public int WeekOfPeriod { get; }    // 1..4
        public GameDayOfWeek DayOfWeek { get; }
        public int Hour { get; }            // 0..23
        public int Minute { get; }          // 0..59
        public int TotalDaysElapsed { get; }

        public bool IsWorkday => (int)DayOfWeek < 5;
        public bool IsShiftActive => IsWorkday && Hour >= SimulationClock.ShiftStartHour && Hour < SimulationClock.ShiftEndHour;

        public CalendarDate(int totalDaysElapsed, int hour, int minute)
        {
            TotalDaysElapsed = totalDaysElapsed < 0 ? 0 : totalDaysElapsed;
            Year = (TotalDaysElapsed / SimulationClock.DaysPerYear) + 1;
            int dayOfYear = TotalDaysElapsed % SimulationClock.DaysPerYear;
            Period = (dayOfYear / SimulationClock.DaysPerPeriod) + 1;
            DayOfPeriod = (dayOfYear % SimulationClock.DaysPerPeriod) + 1;
            WeekOfPeriod = ((DayOfPeriod - 1) / SimulationClock.DaysPerWeek) + 1;
            DayOfWeek = (GameDayOfWeek)(TotalDaysElapsed % SimulationClock.DaysPerWeek);
            Hour = hour;
            Minute = minute;
        }

        public bool Equals(CalendarDate other) =>
            TotalDaysElapsed == other.TotalDaysElapsed &&
            Hour == other.Hour &&
            Minute == other.Minute;

        public override bool Equals(object obj) => obj is CalendarDate other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(TotalDaysElapsed, Hour, Minute);

        public override string ToString() =>
            $"Y{Year} P{Period:D2} D{DayOfPeriod:D2} ({DayOfWeek}) {Hour:D2}:{Minute:D2}";
    }
}
