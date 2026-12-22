using FactoryTycoon.Simulation;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public class Phase5EventsAndStrikeTests
    {
        [Test]
        public void UnusualEvents_Respect28DayGracePeriod_AndMinimum14DayCooldown()
        {
            var cfg = EventsAndStrikeBalanceConfig.CreateDefault();
            cfg.DailyRandomEventBaseChance = 1.0; // Force attempt every eligible day
            var events = new UnusualEventSystem(cfg, randomSeed: 42);
            var hr = new HrSystem();
            hr.CreateAndHireStarterHr();
            var finances = new CompanyFinances(100_000);

            // Days 0..27 (first 4 weeks / Period 1): ZERO random events allowed
            for (int day = 0; day < 28; day++)
            {
                Assert.IsFalse(events.CanTriggerRandomEvent(day));
                Assert.IsNull(events.EvaluateDaily(day, hr, finances, hasRunningMachines: true));
            }
            Assert.AreEqual(0, events.History.Count);

            // Day 28: first random event triggers
            var first = events.EvaluateDaily(28, hr, finances, hasRunningMachines: true);
            Assert.IsNotNull(first);
            Assert.AreEqual(28, events.LastEventDay);

            // Days 29..41 (13 days after day 28): strictly blocked by 14-day cooldown
            for (int day = 29; day < 42; day++)
            {
                Assert.IsFalse(events.CanTriggerRandomEvent(day));
                Assert.IsNull(events.EvaluateDaily(day, hr, finances, hasRunningMachines: true));
            }
            Assert.AreEqual(1, events.History.Count);

            // Day 42 (28 + 14): second event can trigger
            Assert.IsTrue(events.CanTriggerRandomEvent(42));
            var second = events.EvaluateDaily(42, hr, finances, hasRunningMachines: true);
            Assert.IsNotNull(second);
            Assert.AreEqual(2, events.History.Count);
        }

        [Test]
        public void UnusualEvents_Mitigations_OshaSecurityAndInsurance_WorkAccurately()
        {
            var cfg = EventsAndStrikeBalanceConfig.CreateDefault();
            var events = new UnusualEventSystem(cfg, randomSeed: 7);
            var hr = new HrSystem();
            hr.CreateAndHireStarterHr();
            var finances = new CompanyFinances(100_000);

            // 1. Theft without security -> loses 3,000
            var theftUnprotected = events.TriggerSpecificEvent(30, UnusualEventType.TheftAttempt, hr, finances);
            Assert.IsFalse(theftUnprotected.WasMitigated);
            Assert.AreEqual(3_000, theftUnprotected.NetFinancialLoss);

            // Hire security with Instinct 75 -> blocks theft completely (0 loss)
            hr.HireEmployee(new Employee("sec_1", "Kaya Güven", StaffRole.Security, 33, 1_150, new EmployeeRadarStats(80, 80, 70, 75, 70, 70)));
            var theftBlocked = events.TriggerSpecificEvent(50, UnusualEventType.TheftAttempt, hr, finances);
            Assert.IsTrue(theftBlocked.WasMitigated);
            Assert.AreEqual(0, theftBlocked.NetFinancialLoss);

            // 2. Natural disaster with Insurance -> covers 80% of 9,000 -> net 1,800
            hr.SetServiceActive(BusinessServiceType.DisasterInsurance, true);
            var insuredDisaster = events.TriggerSpecificEvent(70, UnusualEventType.NaturalDisaster, hr, finances);
            Assert.IsTrue(insuredDisaster.WasMitigated);
            Assert.AreEqual(1_800, insuredDisaster.NetFinancialLoss);

            // 3. Workplace accident with OSHA -> reduces cost by 65% (3,500 * 0.35 = 1,225)
            hr.SetServiceActive(BusinessServiceType.Osha, true);
            var oshaAccident = events.TriggerSpecificEvent(90, UnusualEventType.WorkplaceAccident, hr, finances);
            Assert.IsTrue(oshaAccident.WasMitigated);
            Assert.AreEqual(1_225, oshaAccident.NetFinancialLoss);
        }

        [Test]
        public void StrikeSystem_TriggersAfterGracePeriod_HaltsProduction_AndEnforcesAcceptFulfillCycle()
        {
            var cfg = EventsAndStrikeBalanceConfig.CreateDefault();
            var strike = new StrikeSystem(cfg);
            var hr = new HrSystem();
            var emp = hr.CreateAndHireStarterHr();
            emp.SetHappiness(18); // Below critical 25 threshold

            // Inside 28-day grace period -> NO strike even at 18 happiness
            for (int d = 1; d <= 27; d++)
            {
                strike.EvaluateDaily(d, hr, isCashNegative: false, currentYear: 1);
            }
            Assert.AreEqual(StrikeState.None, strike.State);
            Assert.IsFalse(strike.IsProductionHalted);

            // Days 28, 29, 30 -> 3 consecutive days triggers factory-wide strike
            strike.EvaluateDaily(28, hr, false, 1);
            strike.EvaluateDaily(29, hr, false, 1);
            Assert.AreEqual(StrikeState.None, strike.State);
            strike.EvaluateDaily(30, hr, false, 1);
            Assert.AreEqual(StrikeState.ActiveStrike, strike.State);
            Assert.IsTrue(strike.IsProductionHalted);
            Assert.IsNotNull(strike.CurrentDemand);

            // Rejecting lowers happiness and keeps strike halting production
            int moodBeforeReject = emp.Happiness;
            Assert.IsTrue(strike.RejectDemands(hr));
            Assert.Less(emp.Happiness, moodBeforeReject);
            Assert.IsTrue(strike.IsProductionHalted);

            // Accepting immediately resumes production and starts 14-day binding deadline
            Assert.IsTrue(strike.AcceptDemands(31, hr));
            Assert.AreEqual(StrikeState.PromiseDeadlineActive, strike.State);
            Assert.IsFalse(strike.IsProductionHalted);
            Assert.AreEqual(45, strike.CurrentDemand.DeadlineDay);

            // Fulfill all demanded items before deadline (raise >= 4% + cleaning + OSHA)
            hr.TryGiveAnnualRaise(emp.Id, 1, 4.0);
            hr.SetServiceActive(BusinessServiceType.Cleaning, true);
            hr.SetServiceActive(BusinessServiceType.Osha, true);
            strike.EvaluateDaily(35, hr, false, 1);

            Assert.AreEqual(StrikeState.None, strike.State);
            Assert.AreEqual(1, strike.TotalStrikesResolved);
        }

        [Test]
        public void StrikeSystem_BreachingAcceptedDeadline_ImmediatelyReTriggersStrike()
        {
            var cfg = EventsAndStrikeBalanceConfig.CreateDefault();
            var strike = new StrikeSystem(cfg);
            var hr = new HrSystem();
            var emp = hr.CreateAndHireStarterHr();
            emp.SetHappiness(15);

            strike.TriggerStrikeNow(40, hr, "Test grev");
            Assert.IsTrue(strike.AcceptDemands(40, hr));
            Assert.AreEqual(StrikeState.PromiseDeadlineActive, strike.State);

            bool breachedEventFired = false;
            strike.OnStrikePromiseBreached += _ => breachedEventFired = true;

            // Player ignores demands until deadline day 54 -> strike immediately re-triggers
            strike.EvaluateDaily(54, hr, false, 1);
            Assert.IsTrue(breachedEventFired);
            Assert.AreEqual(StrikeState.ActiveStrike, strike.State);
            Assert.IsTrue(strike.IsProductionHalted);
            Assert.AreEqual(2, strike.TotalStrikesTriggered);
        }

        [Test]
        public void CustomEventsConfig_DrivesGraceCooldownAndStrikeThreshold_WithoutCodeChanges()
        {
            var hardCfg = new EventsAndStrikeBalanceConfig
            {
                InitialGracePeriodDays = 10,
                MinDaysBetweenRandomEvents = 7,
                StrikeTriggerHappinessThreshold = 35,
                StrikeTriggerConsecutiveLowDays = 2
            };

            var events = new UnusualEventSystem(hardCfg, randomSeed: 1);
            Assert.IsFalse(events.CanTriggerRandomEvent(9));
            Assert.IsTrue(events.CanTriggerRandomEvent(10));

            var strike = new StrikeSystem(hardCfg);
            var hr = new HrSystem();
            var emp = hr.CreateAndHireStarterHr();
            emp.SetHappiness(32); // Triggers on hard config (< 35) after 2 days

            strike.EvaluateDaily(10, hr, false, 1);
            strike.EvaluateDaily(11, hr, false, 1);
            Assert.AreEqual(StrikeState.ActiveStrike, strike.State);
        }
    }
}
