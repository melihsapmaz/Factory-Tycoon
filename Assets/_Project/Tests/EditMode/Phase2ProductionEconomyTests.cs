using FactoryTycoon.Core;
using FactoryTycoon.Simulation;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public sealed class Phase2ProductionEconomyTests
    {
        [Test]
        public void FourWeek75PercentSimulation_MatchesBalanceMdExactly_ForBothStarterSectors()
        {
            var kettleResult = RunBalanceMd75PercentPeriod(SectorType.HomeAppliances);
            var tableResult = RunBalanceMd75PercentPeriod(SectorType.Furniture);

            // Balance.md Section 5.3:
            // Revenue = $58,800 | Parts = $28,800 | Elec = $300 | Ship = $3,528 | Fixed = $13,000
            // Operating Profit = $13,172 | Tax (10%) = $1,317 | Net Profit = $11,855
            Assert.That(kettleResult.Revenue, Is.EqualTo(58_800));
            Assert.That(kettleResult.PartsCost, Is.EqualTo(28_800));
            Assert.That(kettleResult.ElectricityCost, Is.EqualTo(300));
            Assert.That(kettleResult.ShippingCost, Is.EqualTo(3_528));
            Assert.That(kettleResult.OperatingProfit, Is.EqualTo(13_172));
            Assert.That(kettleResult.TaxPaid, Is.EqualTo(1_317));
            Assert.That(kettleResult.NetProfit, Is.EqualTo(11_855));

            // Both starter sectors MUST earn identically at equal utilization
            Assert.That(tableResult.Revenue, Is.EqualTo(kettleResult.Revenue));
            Assert.That(tableResult.PartsCost, Is.EqualTo(kettleResult.PartsCost));
            Assert.That(tableResult.ElectricityCost, Is.EqualTo(kettleResult.ElectricityCost));
            Assert.That(tableResult.ShippingCost, Is.EqualTo(kettleResult.ShippingCost));
            Assert.That(tableResult.NetProfit, Is.EqualTo(kettleResult.NetProfit));
        }

        [Test]
        public void QualityAndElectricityFormulas_MatchBalanceMdSpec()
        {
            // Quality = 40% parts (80) + 30% operator (70) + 30% machine (90) = 32 + 21 + 27 = 80
            Assert.That(ProductionEngine.CalculateProductQuality(80, 70, 90), Is.EqualTo(80));

            var catalog = SimulationCatalog.CreateDefaultStarterCatalog();
            var raw = new WarehouseInventory(1200);
            var ship = new WarehouseInventory(600);
            var engine = new ProductionEngine(catalog, raw, ship);

            var stdMachine = engine.AddMachine("m_1", "mach_kettle_std"); // 2 operators -> $2/hr, $20/day
            Assert.That(stdMachine.Spec.HourlyElectricityCost, Is.EqualTo(2));
            Assert.That(stdMachine.Spec.DailyElectricityCost, Is.EqualTo(20));

            // 0 operators -> machine does not run, $0 electricity
            stdMachine.SetStaffing(0, 75);
            raw.TryAdd(SimulationCatalog.PartElectronic, 10, 1, 75, 24);
            raw.TryAdd(SimulationCatalog.PartMechanical, 20, 1, 75, 12);
            engine.EnqueueStockOrder("stk_1", SimulationCatalog.ProductKettle, 10);

            for (int t = 0; t < SimulationClock.TicksPerHour; t++) engine.AdvanceTick(isWorkTick: true);
            Assert.That(engine.SettleWorkHourElectricity(), Is.EqualTo(0));
            Assert.That(ship.GetTotalQuantity(SimulationCatalog.ProductKettle), Is.EqualTo(0));
        }

        [Test]
        public void FifoPartPriorityAndReservation_RespectsContractsBeforeStock()
        {
            var catalog = SimulationCatalog.CreateDefaultStarterCatalog();
            var raw = new WarehouseInventory(1200);
            var ship = new WarehouseInventory(600);
            var engine = new ProductionEngine(catalog, raw, ship, useDeterministicExpectedDefects: true);
            var m = engine.AddMachine("m_1", "mach_kettle_std");
            m.SetStaffing(2, 75);

            // Add parts for 10 kettles, reserve ALL of them for Order 2 (later contract)
            raw.TryAdd(SimulationCatalog.PartElectronic, 10, 1, 75, 24);
            raw.TryAdd(SimulationCatalog.PartMechanical, 20, 1, 75, 12);

            var order1 = engine.EnqueueContractOrder("ord_1", "ctr_1", SimulationCatalog.ProductKettle, 10);
            var order2 = engine.EnqueueContractOrder("ord_2", "ctr_2", SimulationCatalog.ProductKettle, 10);
            var stockOrder = engine.EnqueueStockOrder("stk_1", SimulationCatalog.ProductKettle, 10);

            Assert.That(raw.TryReserve("ord_2", SimulationCatalog.PartElectronic, 10), Is.True);
            Assert.That(raw.TryReserve("ord_2", SimulationCatalog.PartMechanical, 20), Is.True);

            // Order 1 has no unreserved parts -> engine skips to Order 2 which has reserved parts!
            for (int t = 0; t < 15; t++) engine.AdvanceTick(isWorkTick: true); // 10 kettles at 40/60 = 0.666/tick

            Assert.That(order2.ProducedGoodCount, Is.EqualTo(10));
            Assert.That(order1.ProducedGoodCount, Is.EqualTo(0));
            Assert.That(stockOrder.ProducedGoodCount, Is.EqualTo(0));

            // Now supply unreserved parts for 10 more kettles -> Contract Order 1 MUST run before Stock Order!
            raw.TryAdd(SimulationCatalog.PartElectronic, 10, 1, 75, 24);
            raw.TryAdd(SimulationCatalog.PartMechanical, 20, 1, 75, 12);
            for (int t = 0; t < 16; t++) engine.AdvanceTick(isWorkTick: true);

            Assert.That(order1.ProducedGoodCount, Is.EqualTo(10));
            Assert.That(stockOrder.ProducedGoodCount, Is.EqualTo(0));
        }

        [Test]
        public void WarehouseCapacityShrink_PreservesExistingStock_AndBlocksNewIntake()
        {
            var ship = new WarehouseInventory(baseCapacity: 100);
            ship.SetBonusCapacity(20); // Total 120
            Assert.That(ship.TryAdd(SimulationCatalog.ProductKettle, 110, 1, 80, 48), Is.True);

            // Staff leaves -> bonus drops to 0, capacity becomes 100 while 110 units are stored
            ship.SetBonusCapacity(0);

            Assert.That(ship.IsOverCapacity, Is.True);
            Assert.That(ship.GetTotalQuantity(SimulationCatalog.ProductKettle), Is.EqualTo(110)); // Preserved!
            Assert.That(ship.TryAdd(SimulationCatalog.ProductKettle, 1, 1, 80, 48), Is.False); // Blocked!
        }

        [Test]
        public void NegotiationStarterOnboarding_And1xVs8xProductionDeterminism()
        {
            var catalog = SimulationCatalog.CreateDefaultStarterCatalog();
            var cm = new ContractManager(catalog);
            var starter = cm.CreateStarterOnboardingInquiry(SectorType.HomeAppliances);

            Assert.That(starter.Quantity, Is.EqualTo(140));
            Assert.That(ContractManager.CalculateTripsRequired(140, 1), Is.EqualTo(1));
            Assert.That(ContractManager.CalculateTripsRequired(250, 1), Is.EqualTo(2));

            // Absurd offer rejected, fair offer accepted
            Assert.That(cm.NegotiateOffer(starter, 180, 50, 0, out _), Is.EqualTo(NegotiationOutcome.RejectedRetry));
            Assert.That(cm.NegotiateOffer(starter, 100, 50, 0, out var signed), Is.EqualTo(NegotiationOutcome.Accepted));
            Assert.That(signed.TotalRevenue, Is.EqualTo(14_000));

            // 1x vs 8x determinism on full ProductionEngine
            (int good, int defect, int elec) RunProd(GameSpeed speed)
            {
                var clock = new SimulationClock(speed, startHour: 0);
                var raw = new WarehouseInventory(1200);
                var ship = new WarehouseInventory(600);
                raw.TryAdd(SimulationCatalog.PartElectronic, 200, 1, 75, 24);
                raw.TryAdd(SimulationCatalog.PartMechanical, 400, 1, 75, 12);

                var eng = new ProductionEngine(catalog, raw, ship, randomSeed: 12345);
                var mach = eng.AddMachine("m1", "mach_kettle_std");
                mach.SetStaffing(2, 75);
                var ord = eng.EnqueueStockOrder("s1", SimulationCatalog.ProductKettle, 150);

                clock.OnSimulationTick += (_, isWork) => eng.AdvanceTick(isWork);
                clock.OnWorkHourPassed += _ => eng.SettleWorkHourElectricity();

                double realSec = (5.0 * SimulationClock.RealSecondsPerDayAt1x) / speed.ToMultiplier();
                int frames = (int)(realSec * 60);
                double dt = realSec / frames;
                for (int i = 0; i < frames; i++) clock.AdvanceRealSeconds(dt);

                return (ord.ProducedGoodCount, ord.DefectiveCount, eng.TotalElectricityCharged);
            }

            var r1x = RunProd(GameSpeed.Normal1x);
            var r8x = RunProd(GameSpeed.Fast8x);
            Assert.That(r8x, Is.EqualTo(r1x));
        }

        [Test]
        public void CustomBalanceConfig_DrivesDifficultyTaxQualityAndOnboarding_WithoutCodeChanges()
        {
            var hardBalance = new EconomyBalanceConfig
            {
                StartingCash = 100_000,
                StarterKettleInquiryQty = 100,
                BaseGameTaxRate = 0.20,
                PartQualityWeight = 0.50,
                OperatorQualityWeight = 0.25,
                MachineQualityWeight = 0.25,
                DeliveryVehicleCapacity = 100
            };

            var catalog = SimulationCatalog.CreateDefaultStarterCatalog();
            var finances = new CompanyFinances(hardBalance.StartingCash);
            var contracts = new ContractManager(catalog, hardBalance);
            var ledger = new PeriodFinanceLedger(hardBalance);

            Assert.That(finances.Cash, Is.EqualTo(100_000));
            Assert.That(contracts.CreateStarterOnboardingInquiry(SectorType.HomeAppliances).Quantity, Is.EqualTo(100));
            Assert.That(contracts.CalculateTripsRequired(150, 1), Is.EqualTo(2)); // 100 vol/trip
            Assert.That(ProductionEngine.CalculateProductQuality(100, 60, 60, hardBalance), Is.EqualTo(80));

            ledger.RecordSale(20_000, 0);
            var settlement = ledger.SettlePeriodEnd(finances, payrollAmount: 10_000, otherFixedAmount: 0);
            Assert.That(settlement.OperatingProfit, Is.EqualTo(10_000));
            Assert.That(settlement.TaxPaid, Is.EqualTo(2_000)); // 20% custom tax rate
            Assert.That(settlement.NetProfit, Is.EqualTo(8_000));
        }

        private static PeriodSettlementResult RunBalanceMd75PercentPeriod(SectorType sector)
        {
            bool isFurniture = sector == SectorType.Furniture;
            var catalog = SimulationCatalog.CreateDefaultStarterCatalog();
            var finances = new CompanyFinances(150_000);
            var ledger = new PeriodFinanceLedger();
            var raw = new WarehouseInventory(1200);
            var ship = new WarehouseInventory(600);
            var clock = new SimulationClock(GameSpeed.Fast8x, startHour: 0);
            var engine = new ProductionEngine(catalog, raw, ship, useDeterministicExpectedDefects: true);
            var contracts = new ContractManager(catalog);

            string productId = isFurniture ? SimulationCatalog.ProductTable : SimulationCatalog.ProductKettle;
            string machineId = isFurniture ? "mach_table_std" : "mach_kettle_std";
            var product = catalog.Products[productId];

            var mach = engine.AddMachine("m_std", machineId);
            mach.SetStaffing(2, 75);

            // 75% of 20 workdays = 15 workdays -> 600 kettles (588 good) or 300 tables (294 good)
            int totalProducedTarget = isFurniture ? 300 : 600;
            int goodTarget = isFurniture ? 294 : 588;

            // Purchase parts for exact 600 kettles / 300 tables ($28,800) in batches to fit warehouse
            int partsCostPerUnit = product.CalculateBasePartsCost(catalog.Parts);
            int totalPartsCost = partsCostPerUnit * totalProducedTarget;
            finances.TrySpend(totalPartsCost, "Parts");
            ledger.RecordPartsPurchase(totalPartsCost);

            // Sign contract for 588 kettles / 294 tables at reference price ($100 / $200)
            var inq = new ContractInquiry("i1", "Test", productId, goodTarget, 60, 28, product.ReferenceSellPrice);
            contracts.NegotiateOffer(inq, product.ReferenceSellPrice, 50, 0, out var ctr);
            var order = engine.EnqueueContractOrder("ord_1", ctr.ContractId, productId, goodTarget);

            int remainingPartsBatches = totalProducedTarget;
            int partsVolPerUnit = 0;
            foreach (var ing in product.Ingredients) partsVolPerUnit += ing.Quantity;

            void TopUpParts()
            {
                while (remainingPartsBatches > 0 && raw.FreeVolume >= partsVolPerUnit)
                {
                    int maxBySpace = raw.FreeVolume / partsVolPerUnit;
                    int batch = System.Math.Min(remainingPartsBatches, System.Math.Min(20, maxBySpace));
                    if (batch <= 0) break;
                    foreach (var ing in product.Ingredients)
                    {
                        var spec = catalog.Parts[ing.PartId];
                        raw.TryAdd(ing.PartId, ing.Quantity * batch, 1, 75, spec.BaseUnitCost);
                    }
                    remainingPartsBatches -= batch;
                }
            }

            TopUpParts();

            clock.OnSimulationTick += (_, isWork) =>
            {
                TopUpParts();
                engine.AdvanceTick(isWork);
            };
            clock.OnWorkHourPassed += _ =>
            {
                int elec = engine.SettleWorkHourElectricity(finances);
                ledger.RecordElectricity(elec);
            };

            // Advance 28 calendar days (20 workdays; machine finishes 600/300 units in 15 workdays and stops -> $300 electricity!)
            double realSec = (28.0 * SimulationClock.RealSecondsPerDayAt1x) / 8.0;
            clock.AdvanceRealSeconds(realSec);

            Assert.That(order.IsCompleted, Is.True);
            Assert.That(order.ProducedGoodCount, Is.EqualTo(goodTarget));
            Assert.That(contracts.TryDeliverContract(ctr, order.OrderId, ship, finances, ledger, 28, out _), Is.True);

            return ledger.SettlePeriodEnd(finances, payrollAmount: 11_200, otherFixedAmount: 1_800);
        }
    }
}
