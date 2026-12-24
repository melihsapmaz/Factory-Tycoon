using System.Collections.Generic;
using FactoryTycoon.Simulation;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public sealed class HistoryAndAnalyticsTests
    {
        [Test]
        public void SimulationHistoryTracker_UpsertsSameDay_AndEnforcesRollingWindowCaps()
        {
            var tracker = new SimulationHistoryTracker();
            tracker.Reset(150_000, 150_000, staffCount: 1, happiness: 80, prestige: 50);

            Assert.AreEqual(1, tracker.Daily.Count);
            Assert.AreEqual(150_000, tracker.Daily[0].Cash);

            // Same day upsert replaces Day 1 instead of duplicating
            tracker.RecordDaily(new DailyHistorySample { DayNumber = 1, Cash = 142_000, CompanyValue = 152_000, GoodUnitsProduced = 35, DefectiveUnitsProduced = 1, AverageQuality = 78 });
            Assert.AreEqual(1, tracker.Daily.Count);
            Assert.AreEqual(142_000, tracker.Daily[0].Cash);
            Assert.AreEqual(35, tracker.Daily[0].GoodUnitsProduced);

            // Exceeding 56 daily samples keeps only the latest 56
            for (int day = 2; day <= 70; day++)
            {
                tracker.RecordDaily(new DailyHistorySample { DayNumber = day, Cash = 100_000 + day * 1000, CompanyValue = 150_000 + day * 1200, GoodUnitsProduced = 40 });
            }
            Assert.AreEqual(SimulationHistoryTracker.MaxDailySamples, tracker.Daily.Count);
            Assert.AreEqual(15, tracker.Daily[0].DayNumber);
            Assert.AreEqual(70, tracker.Daily[tracker.Daily.Count - 1].DayNumber);

            // Exceeding 13 period samples keeps only the latest 13
            for (int p = 1; p <= 16; p++)
            {
                tracker.RecordPeriod(new PeriodHistorySample { Year = 1, Period = p, Revenue = 80_000 + p * 1000, TotalExpenses = 60_000, NetProfit = 20_000 + p * 1000, UnitsProduced = 800 });
            }
            Assert.AreEqual(SimulationHistoryTracker.MaxPeriodSamples, tracker.Periods.Count);
            Assert.AreEqual(4, tracker.Periods[0].Period);
            Assert.AreEqual(16, tracker.Periods[tracker.Periods.Count - 1].Period);
        }

        [Test]
        public void SaveGameSerializer_RoundTripsDailyAndPeriodHistory_Accurately()
        {
            var tracker = new SimulationHistoryTracker();
            tracker.Reset(150_000, 150_000, 1, 80, 50);
            tracker.RecordDaily(new DailyHistorySample { DayNumber = 2, Cash = 128_500, CompanyValue = 164_000, GoodUnitsProduced = 42, DefectiveUnitsProduced = 2, AverageQuality = 81, StaffCount = 8, Happiness = 84, Prestige = 61 });
            tracker.RecordPeriod(new PeriodHistorySample { Year = 1, Period = 1, Revenue = 112_000, TotalExpenses = 84_500, NetProfit = 27_500, EndingCash = 177_500, EndingCompanyValue = 215_000, UnitsProduced = 860 });

            var snap = new SaveGameSnapshot
            {
                CompanyName = "Analytics Test Co.",
                Cash = 177_500,
                DailyHistory = tracker.ExportDailySnapshot(),
                PeriodHistory = tracker.ExportPeriodSnapshot()
            };

            string json = SaveGameSerializer.ToJson(snap);
            var loaded = SaveGameSerializer.FromJson(json);

            Assert.NotNull(loaded);
            Assert.AreEqual(2, loaded.DailyHistory.Count);
            Assert.AreEqual(42, loaded.DailyHistory[1].GoodUnitsProduced);
            Assert.AreEqual(81, loaded.DailyHistory[1].AverageQuality);
            Assert.AreEqual(1, loaded.PeriodHistory.Count);
            Assert.AreEqual(112_000, loaded.PeriodHistory[0].Revenue);
            Assert.AreEqual(27_500, loaded.PeriodHistory[0].NetProfit);

            var restored = new SimulationHistoryTracker();
            restored.Restore(loaded.DailyHistory, loaded.PeriodHistory, 150_000, 150_000, 1, 80, 50);
            Assert.AreEqual(2, restored.Daily.Count);
            Assert.AreEqual(1, restored.Periods.Count);
            Assert.AreEqual(860, restored.Periods[0].UnitsProduced);
        }

        [Test]
        public void SaveGameSerializer_MultiSlotListAndDelete_WorksSafely()
        {
            Assert.AreEqual(5, SaveGameSerializer.AllSaveSlots.Length);
            string tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"ft_slot_test_{System.Guid.NewGuid():N}.json");
            try
            {
                var snap = new SaveGameSnapshot { CompanyName = "Slot Test Co.", Cash = 188_000, TotalDaysElapsed = 12 };
                Assert.IsTrue(SaveGameSerializer.SaveToFile(snap, tempPath));
                Assert.IsTrue(SaveGameSerializer.TryLoadFromFile(tempPath, out var loaded));
                Assert.AreEqual("Slot Test Co.", loaded.CompanyName);
                Assert.AreEqual(188_000, loaded.Cash);

                Assert.IsTrue(SaveGameSerializer.DeleteSaveFile(tempPath));
                Assert.IsFalse(SaveGameSerializer.TryLoadFromFile(tempPath, out _));
                Assert.IsFalse(SaveGameSerializer.DeleteSaveFile(tempPath));
            }
            finally
            {
                SaveGameSerializer.DeleteSaveFile(tempPath);
            }
        }
    }
}
