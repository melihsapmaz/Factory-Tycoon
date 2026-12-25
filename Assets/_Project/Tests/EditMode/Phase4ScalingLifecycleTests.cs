using System.Collections.Generic;
using FactoryTycoon.Core;
using FactoryTycoon.Simulation;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public class Phase4ScalingLifecycleTests
    {
        [Test]
        public void BankLoans_EnforceUnlockGates_SingleActive_ExactRepayment_AndValuationInvariance()
        {
            var cfg = ScalingAndLifecycleBalanceConfig.CreateDefault();
            var loans = new BankLoanSystem(cfg);
            var finances = new CompanyFinances(50_000);

            // Medium requires 75k value, Large requires 250k + 1 closed loan
            Assert.IsFalse(loans.CanTakeLoan(LoanPackageTier.Medium, currentCompanyValue: 60_000, out _));
            Assert.IsFalse(loans.CanTakeLoan(LoanPackageTier.Large, currentCompanyValue: 300_000, out _));

            // Valuation before Small Loan: Cash 50k + Assets 40k = 90k
            int valBefore = loans.CalculateCompanyValue(finances.Cash, 40_000, 0, 0);
            Assert.AreEqual(90_000, valBefore);

            // Small loan always open (rescue loan)
            Assert.IsTrue(loans.TryTakeLoan(LoanPackageTier.Small, valBefore, finances, out _));
            Assert.AreEqual(60_000, finances.Cash);
            Assert.IsTrue(loans.HasActiveLoan);

            // Taking a loan must NOT inflate company valuation (+10k cash, -10k principal = 0)
            int valRightAfter = loans.CalculateCompanyValue(finances.Cash, 40_000, 0, 0);
            Assert.AreEqual(valBefore, valRightAfter);

            // Single active loan rule
            Assert.IsFalse(loans.TryTakeLoan(LoanPackageTier.Medium, 120_000, finances, out _));

            // Pay all 6 periods -> exact 11,000 total repayment
            int totalPaid = 0;
            for (int p = 0; p < 6; p++)
            {
                totalPaid += loans.ProcessPeriodInstallment(finances);
            }
            Assert.AreEqual(11_000, totalPaid);
            Assert.IsFalse(loans.HasActiveLoan);
            Assert.AreEqual(1, loans.ClosedLoanCount);

            // Now Large loan unlocks when valuation >= 250k
            Assert.IsTrue(loans.CanTakeLoan(LoanPackageTier.Large, currentCompanyValue: 260_000, out _));

            // Negative cash must NOT be double-deducted
            int negativeCashVal = loans.CalculateCompanyValue(cash: -10_000, buildingResaleValue: 50_000, machineResaleValue: 0, inventoryCostValue: 0);
            Assert.AreEqual(40_000, negativeCashVal);
        }

        [Test]
        public void ProductionBuildingUpgrade_Takes3CalendarDays_ScalesSlotsTo10_WithoutStoppingMachines()
        {
            var cfg = ScalingAndLifecycleBalanceConfig.CreateDefault();
            var upgrades = new ProductionBuildingUpgradeSystem(cfg);
            var finances = new CompanyFinances(300_000);
            var clock = new SimulationClock(GameSpeed.Normal1x);
            clock.OnSimulationTick += (_, __) => upgrades.AdvanceTick();

            Assert.AreEqual(1, upgrades.GetLevel("prod_1"));
            Assert.AreEqual(2, upgrades.GetMachineSlotCapacity("prod_1"));

            int[] expectedSlots = { 2, 4, 6, 8, 10 };
            for (int target = 2; target <= 5; target++)
            {
                Assert.IsTrue(upgrades.TryStartUpgrade("prod_1", finances, 1.0, out _));
                Assert.IsTrue(upgrades.IsUpgrading("prod_1"));

                // Advance 2.5 days (50 real seconds at 1x) -> not yet complete
                clock.AdvanceRealSeconds(50.0);
                Assert.AreEqual(target - 1, upgrades.GetLevel("prod_1"));

                // Advance remaining 0.5 day (10 real seconds) -> completes at exact 3 calendar days
                clock.AdvanceRealSeconds(10.0);
                Assert.IsFalse(upgrades.IsUpgrading("prod_1"));
                Assert.AreEqual(target, upgrades.GetLevel("prod_1"));
                Assert.AreEqual(expectedSlots[target - 1], upgrades.GetMachineSlotCapacity("prod_1"));
            }

            // Cannot upgrade past Lv 5
            Assert.IsFalse(upgrades.TryStartUpgrade("prod_1", finances, 1.0, out _));
        }

        [Test]
        public void PrestigeWeights_InvestmentUnlockRoadmap_AndCompetitorLeaderboard_MatchSpec()
        {
            var cfg = ScalingAndLifecycleBalanceConfig.CreateDefault();
            var prog = new ProgressionAndPrestigeSystem(cfg);
            var finances = new CompanyFinances(100_000);

            Assert.IsFalse(prog.IsFastStockSaleUnlocked);
            Assert.IsFalse(prog.IsRndBuildingUnlocked);
            Assert.IsFalse(prog.IsProductLabUnlocked);
            Assert.IsFalse(prog.IsSecondFactoryUnlocked);

            // Simulate 10 high-quality on-time deliveries + 500 units
            for (int u = 0; u < 500; u++) prog.RecordUnitProduced(88);
            for (int d = 0; d < 10; d++) prog.RecordDelivery(onTime: true, revenueEarned: 15_000, deliveredQuality: 88);

            Assert.IsTrue(prog.IsFastStockSaleUnlocked);

            // Exact weighted prestige: OnTime=100 (30%), Quality=88 (25%), Customer=100 (20%), Finance=95 (10%), Emp=85 (10%), Infra=100 (5%)
            // 30 + 22 + 20 + 9.5 + 8.5 + 5 = 95 -> High Prestige, but cash $120,000 < $200,000 so R&D stays locked!
            var breakdown = prog.RecalculatePrestige(
                cash: 120_000,
                remainingDebt: 0,
                averageEmployeeHappiness: 85,
                hasSecurity: true,
                hasRetailStore: true,
                completedLabCount: 2);

            Assert.AreEqual(95, breakdown.TotalPrestige);
            Assert.IsTrue(prog.IsSecondFactoryUnlocked);
            Assert.IsFalse(prog.IsRndBuildingUnlocked);
            Assert.IsFalse(prog.IsProductLabUnlocked);

            // Reaching Cash >= $200,000 while Prestige >= 70 permanently unlocks BOTH R&D and Product Labs!
            Assert.IsTrue(prog.CheckAndLatchRndUnlock(200_000));
            Assert.IsTrue(prog.IsRndBuildingUnlocked);
            Assert.IsTrue(prog.IsProductLabUnlocked);
            // Spending cash afterwards must NOT re-lock R&D/Product Labs
            Assert.IsTrue(prog.CheckAndLatchRndUnlock(40_000));
            Assert.IsTrue(prog.IsRndBuildingUnlocked);

            var awarded = prog.EvaluateMilestones(currentStaffCount: 16, finances);
            Assert.GreaterOrEqual(awarded.Count, 5);
            Assert.IsTrue(prog.IsStaffTrainingUnlocked);
            Assert.Greater(finances.Cash, 100_000);

            // Player with 1,000,000 company value ranks #1 on competitor leaderboard
            Assert.AreEqual(1, prog.GetPlayerRank("Karo Sanayi", 1_000_000));
            Assert.AreEqual(5, prog.GetPlayerRank("Karo Sanayi", 100_000));
        }

        [Test]
        public void OsbPlotCatalog_EnforcesSide3To7_MinArea12_AndVariableFixedSizePurchase()
        {
            var cfg = ScalingAndLifecycleBalanceConfig.CreateDefault();
            var mf = new MultiFactoryAndRetailSystem(cfg);
            var finances = new CompanyFinances(400_000);

            // Starter factory_1 is fixed 7x7 (49 cells)
            Assert.AreEqual(7, mf.Factories[0].PlotWidth);
            Assert.AreEqual(7, mf.Factories[0].PlotDepth);
            Assert.AreEqual(49, mf.Factories[0].PlotAreaCells);

            // Every purchasable OSB plot strictly satisfies 3 <= side <= 7 and area >= 12
            Assert.GreaterOrEqual(mf.PurchasablePlots.Count, 8);
            bool sawMin12 = false;
            bool sawMega49 = false;
            for (int i = 0; i < mf.PurchasablePlots.Count; i++)
            {
                var p = mf.PurchasablePlots[i];
                Assert.That(p.Width, Is.InRange(3, 7));
                Assert.That(p.Depth, Is.InRange(3, 7));
                Assert.GreaterOrEqual(p.AreaCells, 12);
                if (p.AreaCells == 12) sawMin12 = true;
                if (p.AreaCells == 49) sawMega49 = true;
            }
            Assert.IsTrue(sawMin12, "Catalog should include a minimum 12-cell plot (4x3)");
            Assert.IsTrue(sawMega49, "Catalog should include a full 7x7 (49-cell) plot");

            // Buy smallest 4x3 (12 cells) plot S2 and verify fixed size & cost < larger plot S8 (7x7)
            int smallCost = mf.CalculatePlotLandCost(mf.FindPlotSpec("S2"));
            int largeCost = mf.CalculatePlotLandCost(mf.FindPlotSpec("S8"));
            Assert.Less(smallCost, largeCost);

            Assert.IsTrue(mf.TryBuyPlot("S2", isUnlockedByProgression: true, finances, 1.0, out var s2, out _));
            Assert.AreEqual(4, s2.PlotWidth);
            Assert.AreEqual(3, s2.PlotDepth);
            Assert.AreEqual(12, s2.PlotAreaCells);
            Assert.IsTrue(mf.IsPlotPurchased("S2"));
            Assert.AreEqual(s2.FactoryId, mf.ResolveOwningFactoryId(s2.PlotOriginX, s2.PlotOriginZ));
            // Cannot buy the same fixed plot twice
            Assert.IsFalse(mf.TryBuyPlot("S2", isUnlockedByProgression: true, finances, 1.0, out _, out _));
        }

        [Test]
        public void MultiFactoryDistance_201StaffPermanentAutomation_SpendCap_AndRetailStore()
        {
            var cfg = ScalingAndLifecycleBalanceConfig.CreateDefault();
            var mf = new MultiFactoryAndRetailSystem(cfg);
            var finances = new CompanyFinances(200_000);

            // Farther factory has cheaper land but higher shipping multiplier
            int nearLand = mf.CalculateIndependentFactoryLandCost(10);
            int farLand = mf.CalculateIndependentFactoryLandCost(50);
            Assert.Less(farLand, nearLand);

            Assert.IsTrue(mf.TryBuyIndependentFactory("Kocaeli Tesis", 40, isUnlockedByProgression: true, finances, 1.0, out var site2, out _));
            Assert.Greater(mf.GetShippingCostMultiplier(site2.FactoryId), mf.GetShippingCostMultiplier("factory_1"));

            // Automation locked below 201 staff
            Assert.IsFalse(mf.CheckAndLatchPermanentAutomation(200));
            Assert.IsFalse(mf.TrySetFactoryAutomation(site2.FactoryId, true, 20_000, out _));

            // Reaching 201 latches permanently even if staff later drops
            Assert.IsTrue(mf.CheckAndLatchPermanentAutomation(201));
            Assert.IsTrue(mf.IsAutomationPermanentlyUnlocked);
            Assert.IsTrue(mf.TrySetFactoryAutomation(site2.FactoryId, true, 15_000, out _));

            // Spend cap protects company treasury
            Assert.IsTrue(site2.TryAuthorizeAutomatedSpend(10_000));
            Assert.IsFalse(site2.TryAuthorizeAutomatedSpend(6_000)); // exceeds 15k cap
            mf.ResetPeriodAutomationCaps();
            Assert.IsTrue(site2.TryAuthorizeAutomatedSpend(6_000));

            // Retail Store sells unreserved shipping stock directly with markup
            var shipping = new WarehouseInventory(600);
            shipping.TryAdd(SimulationCatalog.ProductKettle, 20, 1, 82, 48.0);
            int cashBefore = finances.Cash;
            var sale = mf.ProcessDailyRetailSales(true, SimulationCatalog.ProductKettle, 100, shipping, finances, retailStaffCount: 1);
            Assert.AreEqual(16, sale.UnitsSold); // 12 base + 1*4 staff
            Assert.AreEqual(16 * 112, sale.RevenueEarned);
            Assert.AreEqual(cashBefore + sale.RevenueEarned, finances.Cash);
            Assert.AreEqual(4, shipping.GetUnreservedQuantity(SimulationCatalog.ProductKettle));
        }

        [Test]
        public void SaveGameSerializer_RoundTripsVersionedSnapshotAccurately()
        {
            var snap = new SaveGameSnapshot
            {
                CompanyName = "Karo Sanayi A.Ş.",
                ActiveSector = (int)SectorType.HomeAppliances,
                IsSessionStarted = true,
                TotalDaysElapsed = 84,
                CurrentHour = 14,
                CurrentMinute = 30,
                Cash = 92_450,
                HasActiveLoan = true,
                ActiveLoanTier = (int)LoanPackageTier.Medium,
                ActiveLoanPeriodsPaid = 3,
                ActiveLoanTotalPaid = 8_625,
                ActiveLoanRemainingPrincipal = 22_500,
                ClosedLoanCount = 1,
                TotalDeliveries = 6,
                OnTimeDeliveries = 5,
                IsAutomationPermanentlyUnlocked = true,
                CompletedMilestones = new List<string> { "ms_first_ship", "ms_prod_500" },
                Buildings = new List<SavedBuildingRecord>
                {
                    new SavedBuildingRecord { InstanceId = "b_1", DefinitionId = "production", OriginX = 0, OriginZ = 0, RotationDeg = 0, IsCompleted = true, Level = 3 }
                },
                Employees = new List<SavedEmployeeRecord>
                {
                    new SavedEmployeeRecord { Id = "emp_1", FullName = "Selin Aydın", Role = (int)StaffRole.Hr, AgeYears = 31, ServiceDays = 400, PeriodSalary = 1_900, Happiness = 86, Loyalty = 75, Resilience = 78, Intelligence = 74, PrimarySkill = 70, SecondarySkill = 66, TertiarySkill = 72 }
                },
                Machines = new List<SavedMachineRecord>
                {
                    new SavedMachineRecord { InstanceId = "mach_1", SpecId = "mach_kettle_std", IsPausedByPlayer = false }
                },
                Contracts = new List<SavedContractRecord>
                {
                    new SavedContractRecord { ContractId = "ctr_1", CustomerName = "Anadolu Ticaret", ProductId = SimulationCatalog.ProductKettle, ProductLevel = 1, Quantity = 140, MinQuality = 60, UnitSellPrice = 98, DeadlineDay = 14, IsDelivered = false, OrderId = "ord_1", ProducedGoodCount = 55 }
                },
                Factories = new List<SavedFactorySite>
                {
                    new SavedFactorySite { FactoryId = "factory_1", Name = "Ana Fabrika", DistanceFromCenterKm = 10, PlotOriginX = 0, PlotOriginZ = 0 },
                    new SavedFactorySite { FactoryId = "factory_2", Name = "Fabrika #2 (40 km)", DistanceFromCenterKm = 40, PlotOriginX = 10, PlotOriginZ = 0 }
                }
            };

            string json = SaveGameSerializer.ToJson(snap, prettyPrint: false);
            var restored = SaveGameSerializer.FromJson(json);

            Assert.IsNotNull(restored);
            Assert.AreEqual(SaveGameSerializer.CurrentSchemaVersion, restored.SchemaVersion);
            Assert.AreEqual("Karo Sanayi A.Ş.", restored.CompanyName);
            Assert.AreEqual(84, restored.TotalDaysElapsed);
            Assert.AreEqual(92_450, restored.Cash);
            Assert.IsTrue(restored.HasActiveLoan);
            Assert.AreEqual(22_500, restored.ActiveLoanRemainingPrincipal);
            Assert.AreEqual(1, restored.Buildings.Count);
            Assert.AreEqual(3, restored.Buildings[0].Level);
            Assert.AreEqual(1, restored.Employees.Count);
            Assert.AreEqual("Selin Aydın", restored.Employees[0].FullName);
            Assert.AreEqual(1, restored.Machines.Count);
            Assert.AreEqual("mach_kettle_std", restored.Machines[0].SpecId);
            Assert.AreEqual(1, restored.Contracts.Count);
            Assert.AreEqual(55, restored.Contracts[0].ProducedGoodCount);
            Assert.AreEqual(2, restored.Factories.Count);
            Assert.AreEqual(10, restored.Factories[1].PlotOriginX);
            Assert.IsTrue(restored.IsAutomationPermanentlyUnlocked);
        }

        [Test]
        public void ContractManager_AfterRestore_GeneratesUniqueContractId_AndDeliversCleanly()
        {
            var catalog = SimulationCatalog.CreateDefaultStarterCatalog();
            var cm = new ContractManager(catalog);
            var deliveredOld = new ActiveContract("ctr_0001", "Eski Müşteri", SimulationCatalog.ProductKettle, 1, 100, 60, 100, 10);
            deliveredOld.MarkDelivered();

            cm.ClearAndRestoreContracts(new List<ActiveContract> { deliveredOld }, completedCount: 1, onTimeCount: 1);

            var inq = cm.CreateStarterOnboardingInquiry(SectorType.HomeAppliances);
            var outcome = cm.NegotiateOffer(inq, 95, 70, currentGameDay: 15, out var signed);
            Assert.AreEqual(NegotiationOutcome.Accepted, outcome);
            Assert.IsNotNull(signed);
            Assert.AreNotEqual("ctr_0001", signed.ContractId);

            // Verify reserved shipping stock exports via ExportTotalSnapshot and delivers cleanly
            var ship = new WarehouseInventory(600);
            ship.TryAdd(SimulationCatalog.ProductKettle, signed.Quantity, 1, 80, 48);
            ship.TryReserve("ord_2", SimulationCatalog.ProductKettle, signed.Quantity);
            var exported = ship.ExportTotalSnapshot();
            Assert.AreEqual(1, exported.Count);
            Assert.AreEqual(signed.Quantity, exported[0].Quantity);

            var finances = new CompanyFinances(50_000);
            var ledger = new PeriodFinanceLedger();
            Assert.IsTrue(cm.TryDeliverContract(signed, "ord_2", ship, finances, ledger, 20, out int net));
            Assert.Greater(net, 0);
            Assert.IsTrue(signed.IsDelivered);
        }

        [Test]
        public void ExecuteDailyAutomation_RestocksUnderCap_AndAutoQueuesIdleMachines()
        {
            var catalog = SimulationCatalog.CreateDefaultStarterCatalog();
            var mf = new MultiFactoryAndRetailSystem();
            var raw = new WarehouseInventory(1200);
            var ship = new WarehouseInventory(600);
            var prod = new ProductionEngine(catalog, raw, ship, randomSeed: 7);
            var finances = new CompanyFinances(80_000);
            var ledger = new PeriodFinanceLedger();

            var m = prod.AddMachine("m_auto_1", "mach_kettle_std");
            m.SetStaffing(2, 75, 1.0);

            mf.CheckAndLatchPermanentAutomation(201);
            Assert.IsTrue(mf.TrySetFactoryAutomation("factory_1", true, 15_000, out _));
            var site = mf.FindFactory("factory_1");

            // First automated daily run restocks 100 kettle parts ($4,800) AND enqueues a 50-unit stock order
            var r1 = mf.ExecuteDailyAutomation(site, catalog, SimulationCatalog.ProductKettle, 1, raw, prod, finances, ledger, 1.0, restockUnits: 100);
            Assert.AreEqual(100, r1.PartsRestockedUnits);
            Assert.AreEqual(4_800, r1.PartsCostSpent);
            Assert.IsTrue(r1.StockOrderQueued);
            Assert.AreEqual(4_800, site.AutomationSpentThisPeriod);
            Assert.AreEqual(1, prod.Orders.Count);

            // Cycle spend cap steps cleanly: 15k -> 25k -> 40k -> 60k -> 15k
            Assert.AreEqual(25_000, mf.CycleAutomationSpendCap("factory_1"));
            Assert.AreEqual(40_000, mf.CycleAutomationSpendCap("factory_1"));
            Assert.AreEqual(60_000, mf.CycleAutomationSpendCap("factory_1"));
            Assert.AreEqual(15_000, mf.CycleAutomationSpendCap("factory_1"));
        }

        [Test]
        public void ResolveOwningFactoryId_MapsPlotsAccurately_AcrossMultiFactoryGrid()
        {
            var mf = new MultiFactoryAndRetailSystem();
            var finances = new CompanyFinances(200_000);
            Assert.IsTrue(mf.TryBuyIndependentFactory("Fabrika #2", 40, isUnlockedByProgression: true, finances, 1.0, out var f2, out _));

            Assert.AreEqual("factory_1", mf.ResolveOwningFactoryId(2, 2));
            Assert.AreEqual(f2.FactoryId, mf.ResolveOwningFactoryId(f2.PlotOriginX + 1, f2.PlotOriginZ + 1));
        }
    }
}
