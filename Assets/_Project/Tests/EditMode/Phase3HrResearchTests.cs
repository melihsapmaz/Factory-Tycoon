using System.Collections.Generic;
using FactoryTycoon.Core;
using FactoryTycoon.Simulation;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public sealed class Phase3HrResearchTests
    {
        [Test]
        public void MoraleMultiplier_OperatorTitles_AndActiveHoursOnlyGrowth()
        {
            Assert.That(HrAndResearchBalanceConfig.GetEfficiencyMultiplierForHappiness(95), Is.EqualTo(1.10));
            Assert.That(HrAndResearchBalanceConfig.GetEfficiencyMultiplierForHappiness(80), Is.EqualTo(1.05));
            Assert.That(HrAndResearchBalanceConfig.GetEfficiencyMultiplierForHappiness(65), Is.EqualTo(1.00));
            Assert.That(HrAndResearchBalanceConfig.GetEfficiencyMultiplierForHappiness(45), Is.EqualTo(0.95));
            Assert.That(HrAndResearchBalanceConfig.GetEfficiencyMultiplierForHappiness(25), Is.EqualTo(0.90));
            Assert.That(HrAndResearchBalanceConfig.GetEfficiencyMultiplierForHappiness(10), Is.EqualTo(0.85));

            var hr = new HrSystem();
            var stats = new EmployeeRadarStats(70, 75, 80, 60, 60, 60);
            var op = new Employee("op_1", "Ahmet Kaya", StaffRole.ProductionOperator, 24, 1_200, stats);
            hr.HireEmployee(op);

            Assert.That(op.GetOperatorTitle(hr.Balance), Is.EqualTo(OperatorTitle.Apprentice));

            // Idle period -> 0 hours -> ZERO skill growth!
            hr.ProcessPeriodGrowthAndMorale(new Dictionary<string, double> { { op.Id, 0.0 } });
            Assert.That(op.Stats.PrimarySkill, Is.EqualTo(60));

            // Active hours -> grows skills & promotes title
            hr.ProcessPeriodGrowthAndMorale(new Dictionary<string, double> { { op.Id, 200.0 } });
            Assert.That(op.Stats.PrimarySkill, Is.GreaterThan(60));
            Assert.That(op.GetOperatorTitle(hr.Balance), Is.EqualTo(OperatorTitle.Operator));

            op.RecordActiveWorkHours(4800.0);
            Assert.That(op.GetOperatorTitle(hr.Balance), Is.EqualTo(OperatorTitle.ProductionChief));
        }

        [Test]
        public void ResignationGuard_ExactFiveYearProtection_AndSeveranceFormula()
        {
            var hr = new HrSystem();
            var finances = new CompanyFinances(100_000);

            // Employee with 5.5 years service (2002 days) and $1,500 salary -> Balance.md example: $8,250 severance!
            var seniorStats = new EmployeeRadarStats(10, 70, 70, 70, 70, 70);
            var senior = new Employee("emp_sen", "Mehmet Demir", StaffRole.ProductionOperator, 38, 1_500, seniorStats, initialHappiness: 5, initialServiceDays: 2002);
            hr.HireEmployee(senior);

            Assert.That(senior.CalculateSeverancePay(isVoluntaryResignation: false), Is.EqualTo(8_250));
            Assert.That(senior.CalculateSeverancePay(isVoluntaryResignation: true), Is.EqualTo(0));

            // Even with 14+ days of Happiness=5 & Loyalty=10 and deterministic roll=0.0, 5+ year employee NEVER resigns!
            for (int d = 0; d < 21; d++)
            {
                hr.AdvanceCalendarDay(finances, isWeeklyCheckDay: (d % 7 == 6), deterministicRollOverride: 0.0);
            }
            Assert.That(hr.Employees.Count, Is.EqualTo(1));

            // Junior (<5y) with 14 days of Happiness<20 & Loyalty<30 DOES resign on weekly roll < 0.10
            var juniorStats = new EmployeeRadarStats(15, 70, 70, 60, 60, 60);
            var junior = new Employee("emp_jun", "Can Koç", StaffRole.ProductionOperator, 22, 1_200, juniorStats, initialHappiness: 10, initialServiceDays: 200);
            hr.HireEmployee(junior);
            Assert.That(junior.CalculateSeverancePay(false), Is.EqualTo(0)); // < 364 days -> $0 severance

            for (int d = 0; d < 14; d++)
            {
                hr.AdvanceCalendarDay(finances, isWeeklyCheckDay: (d == 13), deterministicRollOverride: 0.05);
            }
            Assert.That(hr.Employees.Count, Is.EqualTo(1)); // Junior resigned, Senior stayed!
        }

        [Test]
        public void RetirementTimeline60_64_65_AndSeveranceForecast_AndHrSafetyNet()
        {
            var hr = new HrSystem();
            var finances = new CompanyFinances(100_000);
            var alerts = new List<int>();
            hr.OnRetirementAlert += (_, age) => alerts.Add(age);

            // Only HR in company, aged 64 with 10 years tenure (protected from resignation, NOT from retirement!)
            var oldHr = new Employee("emp_old_hr", "Fatma Şahin", StaffRole.Hr, ageYears: 64, periodSalary: 2_000,
                new EmployeeRadarStats(80, 70, 80, 80, 80, 80), initialServiceDays: 10 * SimulationClock.DaysPerYear);
            hr.HireEmployee(oldHr);

            var forecast = hr.GetSeveranceAndRetirementForecast();
            Assert.That(forecast.TotalPotentialSeverance, Is.EqualTo(20_000));
            Assert.That(forecast.RetiringWithinNextYearCount, Is.EqualTo(1));

            // Advance 1 full year (364 days) -> hits age 64 warning, then at 65 mandatory retires with 11y severance ($22,000) & triggers Emergency HR Safety Net!
            for (int d = 0; d < SimulationClock.DaysPerYear; d++)
            {
                hr.AdvanceCalendarDay(finances, isWeeklyCheckDay: false);
            }

            Assert.That(alerts, Contains.Item(64));
            Assert.That(hr.Employees.Count, Is.EqualTo(0));
            Assert.That(finances.Cash, Is.EqualTo(78_000)); // Paid 11y * $2,000 = $22,000 severance
            Assert.That(hr.IsEmergencyHrOfferActive, Is.True);
            Assert.That(hr.CandidatePool.Count, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void AnnualInflationAndRaiseCap_EnforcesMax5PercentOncePerYear()
        {
            var hr = new HrSystem();
            var emp = hr.CreateAndHireStarterHr(); // $1,800

            double rate = hr.RollAnnualMarketInflation(forcedRatePercent: 3);
            Assert.That(rate, Is.EqualTo(0.03).Within(1e-6));
            Assert.That(hr.AnnualPriceIndex, Is.EqualTo(1.03).Within(1e-6));

            // Asking to give 10% raise is strictly capped at 5% ($1,800 * 1.05 = $1,890)
            Assert.That(hr.TryGiveAnnualRaise(emp.Id, currentGameYear: 2, raisePercent: 10.0), Is.True);
            Assert.That(emp.PeriodSalary, Is.EqualTo(1_890));

            // Second raise attempt in the same year MUST fail (cannot bypass cap via split raises)
            Assert.That(hr.TryGiveAnnualRaise(emp.Id, currentGameYear: 2, raisePercent: 2.0), Is.False);
            Assert.That(emp.PeriodSalary, Is.EqualTo(1_890));
        }

        [Test]
        public void SharedCompanyResearch_UnlocksProductsUpgradesToLv5_AndPreventsDuplicates()
        {
            var research = new ResearchSystem();
            var finances = new CompanyFinances(50_000);

            // Cannot research starter product again
            Assert.That(research.TryStartRndProject(SimulationCatalog.ProductKettle, finances, activeRndLabCount: 1, out _), Is.False);

            // Start 2 parallel R&D projects with 2 labs (Oven & Fridge)
            Assert.That(research.TryStartRndProject("prod_oven", finances, activeRndLabCount: 2, out var ovenProj, customDurationDays: 2), Is.True);
            Assert.That(research.TryStartRndProject("prod_fridge", finances, activeRndLabCount: 2, out var fridgeProj, customDurationDays: 3), Is.True);
            // 3rd project rejected because only 2 labs exist
            Assert.That(research.TryStartRndProject("prod_dishwasher", finances, activeRndLabCount: 2, out _), Is.False);

            // Advance 2 full days (288 ticks) -> Oven unlocked, Fridge still running
            for (int t = 0; t < 2 * SimulationClock.TicksPerDay; t++) research.AdvanceTick();
            Assert.That(research.IsProductUnlocked("prod_oven"), Is.True);
            Assert.That(research.GetProductLevel("prod_oven"), Is.EqualTo(1));
            Assert.That(research.IsProductUnlocked("prod_fridge"), Is.False);

            // Start ÜR-GE upgrade on Kettle (Lv1 -> Lv2)
            Assert.That(research.TryStartProductUpgrade(SimulationCatalog.ProductKettle, finances, activeProductLabCount: 1, out _, customDurationDays: 1), Is.True);
            for (int t = 0; t < SimulationClock.TicksPerDay; t++) research.AdvanceTick();

            Assert.That(research.GetProductLevel(SimulationCatalog.ProductKettle), Is.EqualTo(2));
            Assert.That(research.IsProductUnlocked("prod_fridge"), Is.True);
        }
    }
}
