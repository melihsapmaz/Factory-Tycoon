using System.Collections.Generic;
using FactoryTycoon.Core;
using FactoryTycoon.Grid;
using FactoryTycoon.Simulation;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public sealed class ConstructionAndFinanceTests
    {
        [Test]
        public void Construction_ProgressesThroughAll7Stages_AndCompletesInParallelAcrossWeekends()
        {
            var clock = new SimulationClock(GameSpeed.Normal1x, startHour: 0);
            var tracker = new BuildingConstructionTracker();
            clock.OnSimulationTick += (_, _) => tracker.AdvanceTick();

            var office = tracker.Register("b_1", "admin_office", buildDurationDays: 2);
            var prod = tracker.Register("b_2", "production", buildDurationDays: 3);

            var prodStages = new List<ConstructionStage> { prod.Stage };
            tracker.OnStageChanged += rec =>
            {
                if (rec.InstanceId == "b_2") prodStages.Add(rec.Stage);
            };

            // Advance 2 full calendar days (40s at 1x) -> 2-day office completes, 3-day production at ~66% (Walls)
            clock.AdvanceRealSeconds(2 * SimulationClock.RealSecondsPerDayAt1x);

            Assert.That(office.IsCompleted, Is.True);
            Assert.That(prod.IsCompleted, Is.False);
            Assert.That(prod.Stage, Is.EqualTo(ConstructionStage.Walls));
            Assert.That(tracker.ActiveCount, Is.EqualTo(1));

            // Advance 1 more day -> production completes and hit every stage in order
            clock.AdvanceRealSeconds(1 * SimulationClock.RealSecondsPerDayAt1x);

            Assert.That(prod.IsCompleted, Is.True);
            Assert.That(tracker.ActiveCount, Is.EqualTo(0));
            Assert.That(prodStages, Is.EqualTo(new[]
            {
                ConstructionStage.Barriers,
                ConstructionStage.Foundation,
                ConstructionStage.SteelColumns,
                ConstructionStage.Walls,
                ConstructionStage.RoofAndWindows,
                ConstructionStage.IndustrialDetails,
                ConstructionStage.ScaffoldingRemoval,
                ConstructionStage.Completed
            }));
        }

        [Test]
        public void Construction_IsDeterministicBetween1xAnd8x()
        {
            (ConstructionStage Stage, int Ticks, bool Done) Run(GameSpeed speed)
            {
                var clock = new SimulationClock(speed, startHour: 0);
                var tracker = new BuildingConstructionTracker();
                clock.OnSimulationTick += (_, _) => tracker.AdvanceTick();
                var rec = tracker.Register("b_1", "production", buildDurationDays: 3);

                // Advance exactly 2.25 game days
                double realSeconds = (2.25 * SimulationClock.RealSecondsPerDayAt1x) / speed.ToMultiplier();
                int frames = (int)(realSeconds * 60);
                double dt = realSeconds / frames;
                for (int i = 0; i < frames; i++)
                {
                    clock.AdvanceRealSeconds(dt);
                }

                return (rec.Stage, rec.ElapsedTicks, rec.IsCompleted);
            }

            var at1x = Run(GameSpeed.Normal1x);
            var at8x = Run(GameSpeed.Fast8x);

            Assert.That(at8x.Ticks, Is.EqualTo(at1x.Ticks));
            Assert.That(at8x.Stage, Is.EqualTo(at1x.Stage));
            Assert.That(at8x.Done, Is.EqualTo(at1x.Done));
            Assert.That(at1x.Stage, Is.EqualTo(ConstructionStage.RoofAndWindows)); // 75%
        }

        [Test]
        public void CompanyFinances_DeductsFourStarterBuildings_ToExact66000_AndRefundsOnCancel()
        {
            var finances = new CompanyFinances(); // $150,000
            Assert.That(finances.Cash, Is.EqualTo(150_000));

            Assert.That(finances.TrySpend(18_000, "AdminOffice"), Is.True);
            Assert.That(finances.TrySpend(38_000, "Production"), Is.True);
            Assert.That(finances.TrySpend(12_000, "RawWarehouse"), Is.True);
            Assert.That(finances.TrySpend(16_000, "ShippingWarehouse"), Is.True);

            Assert.That(finances.Cash, Is.EqualTo(66_000));
            Assert.That(finances.TrySpend(70_000, "TooExpensive"), Is.False);
            Assert.That(finances.Cash, Is.EqualTo(66_000));

            finances.Credit(16_000, "RefundShipping");
            Assert.That(finances.Cash, Is.EqualTo(82_000));
        }
    }
}
