using System;
using System.Collections.Generic;

namespace FactoryTycoon.Simulation
{
    [Serializable]
    public sealed class DailyHistorySample
    {
        public int DayNumber;
        public int Cash;
        public int CompanyValue;
        public int GoodUnitsProduced;
        public int DefectiveUnitsProduced;
        public int AverageQuality;
        public int StaffCount;
        public int Happiness;
        public int Prestige;
    }

    [Serializable]
    public sealed class PeriodHistorySample
    {
        public int Year;
        public int Period;
        public int Revenue;
        public int TotalExpenses;
        public int NetProfit;
        public int EndingCash;
        public int EndingCompanyValue;
        public int UnitsProduced;
    }

    /// <summary>
    /// Tracks rolling daily and 28-day period snapshots for Financial and Production history charts.
    /// Pure C# & JsonUtility-serializable so full analytics history survives Save/Load round-trips.
    /// </summary>
    public sealed class SimulationHistoryTracker
    {
        public const int MaxDailySamples = 56;   // 2 full periods (8 weeks)
        public const int MaxPeriodSamples = 13;  // 1 full game year

        private readonly List<DailyHistorySample> _daily = new List<DailyHistorySample>();
        private readonly List<PeriodHistorySample> _periods = new List<PeriodHistorySample>();

        public event Action OnHistoryChanged;

        public IReadOnlyList<DailyHistorySample> Daily => _daily;
        public IReadOnlyList<PeriodHistorySample> Periods => _periods;

        public void Reset(int startingCash, int startingCompanyValue, int staffCount, int happiness, int prestige)
        {
            _daily.Clear();
            _periods.Clear();
            _daily.Add(new DailyHistorySample
            {
                DayNumber = 1,
                Cash = startingCash,
                CompanyValue = startingCompanyValue,
                GoodUnitsProduced = 0,
                DefectiveUnitsProduced = 0,
                AverageQuality = 0,
                StaffCount = Math.Max(0, staffCount),
                Happiness = Math.Clamp(happiness, 0, 100),
                Prestige = Math.Clamp(prestige, 0, 100)
            });
            OnHistoryChanged?.Invoke();
        }

        public void RecordDaily(DailyHistorySample sample)
        {
            if (sample == null) return;

            if (_daily.Count > 0 && _daily[_daily.Count - 1].DayNumber == sample.DayNumber)
            {
                _daily[_daily.Count - 1] = sample;
            }
            else
            {
                _daily.Add(sample);
                while (_daily.Count > MaxDailySamples)
                {
                    _daily.RemoveAt(0);
                }
            }

            OnHistoryChanged?.Invoke();
        }

        public void RecordPeriod(PeriodHistorySample sample)
        {
            if (sample == null) return;

            _periods.Add(sample);
            while (_periods.Count > MaxPeriodSamples)
            {
                _periods.RemoveAt(0);
            }

            OnHistoryChanged?.Invoke();
        }

        public List<DailyHistorySample> ExportDailySnapshot()
        {
            var copy = new List<DailyHistorySample>(_daily.Count);
            for (int i = 0; i < _daily.Count; i++)
            {
                var d = _daily[i];
                copy.Add(new DailyHistorySample
                {
                    DayNumber = d.DayNumber,
                    Cash = d.Cash,
                    CompanyValue = d.CompanyValue,
                    GoodUnitsProduced = d.GoodUnitsProduced,
                    DefectiveUnitsProduced = d.DefectiveUnitsProduced,
                    AverageQuality = d.AverageQuality,
                    StaffCount = d.StaffCount,
                    Happiness = d.Happiness,
                    Prestige = d.Prestige
                });
            }
            return copy;
        }

        public List<PeriodHistorySample> ExportPeriodSnapshot()
        {
            var copy = new List<PeriodHistorySample>(_periods.Count);
            for (int i = 0; i < _periods.Count; i++)
            {
                var p = _periods[i];
                copy.Add(new PeriodHistorySample
                {
                    Year = p.Year,
                    Period = p.Period,
                    Revenue = p.Revenue,
                    TotalExpenses = p.TotalExpenses,
                    NetProfit = p.NetProfit,
                    EndingCash = p.EndingCash,
                    EndingCompanyValue = p.EndingCompanyValue,
                    UnitsProduced = p.UnitsProduced
                });
            }
            return copy;
        }

        public void Restore(List<DailyHistorySample> daily, List<PeriodHistorySample> periods, int fallbackCash, int fallbackCompanyValue, int fallbackStaff, int fallbackHappiness, int fallbackPrestige)
        {
            _daily.Clear();
            _periods.Clear();

            if (daily != null && daily.Count > 0)
            {
                int start = Math.Max(0, daily.Count - MaxDailySamples);
                for (int i = start; i < daily.Count; i++)
                {
                    if (daily[i] != null) _daily.Add(daily[i]);
                }
            }

            if (_daily.Count == 0)
            {
                _daily.Add(new DailyHistorySample
                {
                    DayNumber = 1,
                    Cash = fallbackCash,
                    CompanyValue = fallbackCompanyValue,
                    StaffCount = Math.Max(0, fallbackStaff),
                    Happiness = Math.Clamp(fallbackHappiness, 0, 100),
                    Prestige = Math.Clamp(fallbackPrestige, 0, 100)
                });
            }

            if (periods != null && periods.Count > 0)
            {
                int start = Math.Max(0, periods.Count - MaxPeriodSamples);
                for (int i = start; i < periods.Count; i++)
                {
                    if (periods[i] != null) _periods.Add(periods[i]);
                }
            }

            OnHistoryChanged?.Invoke();
        }
    }
}
