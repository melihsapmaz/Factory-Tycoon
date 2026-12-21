using FactoryTycoon.Core;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public sealed class SimulationClockTests
    {
        [Test]
        public void Clock_StartsPaused_OnYear1Period1Day1Monday0700()
        {
            var clock = new SimulationClock();
            CalendarDate date = clock.CurrentDate;

            Assert.That(clock.IsPaused, Is.True);
            Assert.That(date.Year, Is.EqualTo(1));
            Assert.That(date.Period, Is.EqualTo(1));
            Assert.That(date.DayOfPeriod, Is.EqualTo(1));
            Assert.That(date.DayOfWeek, Is.EqualTo(GameDayOfWeek.Monday));
            Assert.That(date.Hour, Is.EqualTo(7));
            Assert.That(date.Minute, Is.EqualTo(0));
            Assert.That(date.IsShiftActive, Is.True);

            int ticks = clock.AdvanceRealSeconds(100.0);
            Assert.That(ticks, Is.EqualTo(0));
            Assert.That(clock.TotalTicks, Is.EqualTo(0));
        }

        [Test]
        public void SingleShift_Produces10WorkHoursPerWeekday_ZeroOnWeekends()
        {
            var clock = new SimulationClock(GameSpeed.Normal1x, startHour: 0);
            int workHours = 0;
            int shiftStarts = 0;
            int shiftEnds = 0;

            clock.OnWorkHourPassed += _ => workHours++;
            clock.OnShiftStarted += _ => shiftStarts++;
            clock.OnShiftEnded += _ => shiftEnds++;

            // Advance 1 full week (7 days * 20s = 140s at 1x)
            clock.AdvanceRealSeconds(7 * SimulationClock.RealSecondsPerDayAt1x);

            Assert.That(workHours, Is.EqualTo(50));   // 5 workdays * 10h
            Assert.That(shiftStarts, Is.EqualTo(5));  // Mon..Fri
            Assert.That(shiftEnds, Is.EqualTo(5));    // Mon..Fri
            Assert.That(clock.CurrentDate.TotalDaysElapsed, Is.EqualTo(7));
            Assert.That(clock.CurrentDate.DayOfWeek, Is.EqualTo(GameDayOfWeek.Monday));
        }

        [Test]
        public void FullGameYear_FiresExact364Days52Weeks13Periods1Year()
        {
            var clock = new SimulationClock(GameSpeed.Fast8x, startHour: 0);
            int days = 0, weeks = 0, periods = 0, years = 0, workHours = 0;

            clock.OnDayPassed += _ => days++;
            clock.OnWeekPassed += _ => weeks++;
            clock.OnPeriodPassed += _ => periods++;
            clock.OnYearPassed += _ => years++;
            clock.OnWorkHourPassed += _ => workHours++;

            // 1 year = 364 days -> at 8x: 364 * 2.5s = 910 real seconds
            double totalRealSeconds = (364 * SimulationClock.RealSecondsPerDayAt1x) / 8.0;
            clock.AdvanceRealSeconds(totalRealSeconds);

            Assert.That(days, Is.EqualTo(364));
            Assert.That(weeks, Is.EqualTo(52));
            Assert.That(periods, Is.EqualTo(13));
            Assert.That(years, Is.EqualTo(1));
            Assert.That(workHours, Is.EqualTo(2600)); // 260 workdays * 10h
            Assert.That(clock.CurrentDate.Year, Is.EqualTo(2));
            Assert.That(clock.CurrentDate.Period, Is.EqualTo(1));
            Assert.That(clock.CurrentDate.DayOfPeriod, Is.EqualTo(1));
        }

        [Test]
        public void SpeedDeterminism_1xAnd8x_ProduceIdenticalCashStockAndQueueOverOnePeriod()
        {
            // Verify Architecture.md determinism rule:
            // Running 1 full 28-day period at 1x (560s @ 60 FPS) vs 8x (70s @ 60 FPS)
            // must produce bit-for-bit identical ticks, date, cash, stock, and remaining queue.
            var state1x = RunMiniProductionSim(GameSpeed.Normal1x, periodRealSeconds: 560.0, fps: 60);
            var state8x = RunMiniProductionSim(GameSpeed.Fast8x, periodRealSeconds: 70.0, fps: 60);

            Assert.That(state8x.TotalTicks, Is.EqualTo(state1x.TotalTicks));
            Assert.That(state8x.EndDate, Is.EqualTo(state1x.EndDate));
            Assert.That(state8x.ProducedUnits, Is.EqualTo(state1x.ProducedUnits));
            Assert.That(state8x.RemainingQueue, Is.EqualTo(state1x.RemainingQueue));
            Assert.That(state8x.Stock, Is.EqualTo(state1x.Stock));
            Assert.That(state8x.CashCents, Is.EqualTo(state1x.CashCents));
            Assert.That(state1x.ProducedUnits, Is.EqualTo(800)); // 20 workdays * 40 units/day
        }

        [Test]
        public void CriticalPause_DoesNotRepeatForSameUnresolvedAlert_UntilCleared()
        {
            var clock = new SimulationClock(GameSpeed.Fast4x);
            int pauseEvents = 0;
            clock.OnCriticalPauseRequested += _ => pauseEvents++;

            Assert.That(clock.RequestCriticalPause("cash_negative"), Is.True);
            Assert.That(clock.IsPaused, Is.True);
            Assert.That(pauseEvents, Is.EqualTo(1));

            // Player resumes without fixing the issue -> duplicate alert must NOT pause again
            clock.SetSpeed(GameSpeed.Normal1x);
            Assert.That(clock.RequestCriticalPause("cash_negative"), Is.False);
            Assert.That(clock.IsPaused, Is.False);
            Assert.That(pauseEvents, Is.EqualTo(1));

            // Once resolved and cleared, a future occurrence pauses again
            clock.ClearCriticalAlert("cash_negative");
            Assert.That(clock.RequestCriticalPause("cash_negative"), Is.True);
            Assert.That(clock.IsPaused, Is.True);
            Assert.That(pauseEvents, Is.EqualTo(2));
        }

        private static (long TotalTicks, CalendarDate EndDate, int ProducedUnits, int RemainingQueue, int Stock, long CashCents)
            RunMiniProductionSim(GameSpeed speed, double periodRealSeconds, int fps)
        {
            var clock = new SimulationClock(speed, startHour: 0);
            int queue = 900;
            int produced = 0;
            int stock = 0;
            long cashCents = 15_000_000; // $150,000.00 in integer cents

            // Standard kettle machine: 40 units / 10h = 4 units per work hour, $2/hour electricity
            clock.OnWorkHourPassed += _ =>
            {
                if (queue <= 0) return;
                int batch = queue >= 4 ? 4 : queue;
                queue -= batch;
                produced += batch;
                stock += batch;
                cashCents -= 200; // $2.00 electricity
            };

            // Period end fixed expenses ($13,000)
            clock.OnPeriodPassed += _ => cashCents -= 1_300_000;

            int totalFrames = (int)(periodRealSeconds * fps);
            double frameDt = 1.0 / fps;
            for (int i = 0; i < totalFrames; i++)
            {
                clock.AdvanceRealSeconds(frameDt);
            }

            return (clock.TotalTicks, clock.CurrentDate, produced, queue, stock, cashCents);
        }
    }
}
