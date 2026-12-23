using System.Collections.Generic;
using FactoryTycoon.Simulation;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public sealed class CatalogAndOptionalBuildingsTests
    {
        [Test]
        public void DefaultCatalog_ContainsAll20GddProducts_And60ThreeTierMachines()
        {
            var cat = SimulationCatalog.CreateDefaultStarterCatalog();

            Assert.AreEqual(4, cat.Parts.Count);
            Assert.AreEqual(20, cat.Products.Count);
            Assert.AreEqual(60, cat.Machines.Count);

            var appliances = cat.GetProductsBySector(SectorType.HomeAppliances);
            var furniture = cat.GetProductsBySector(SectorType.Furniture);
            Assert.AreEqual(14, appliances.Count);
            Assert.AreEqual(6, furniture.Count);

            // Every product must have Economic, Standard & Advanced machine specs + valid recipe ingredients
            foreach (var prod in cat.Products.Values)
            {
                Assert.IsNotNull(cat.FindMachineSpec(prod.Id, MachineTier.Economic), $"Missing Eco machine for {prod.Id}");
                Assert.IsNotNull(cat.FindMachineSpec(prod.Id, MachineTier.Standard), $"Missing Std machine for {prod.Id}");
                Assert.IsNotNull(cat.FindMachineSpec(prod.Id, MachineTier.Advanced), $"Missing Adv machine for {prod.Id}");
                Assert.Greater(prod.CalculateBasePartsCost(cat.Parts), 0, $"Invalid recipe for {prod.Id}");
            }

            // Starter Balance.md integrity check
            Assert.AreEqual(100, cat.Products[SimulationCatalog.ProductKettle].ReferenceSellPrice);
            Assert.AreEqual(200, cat.Products[SimulationCatalog.ProductTable].ReferenceSellPrice);
        }

        [Test]
        public void UnlockedRndProduct_CanBeProducedAndDelivered_WithVehicleGarageFleetDiscount()
        {
            var cat = SimulationCatalog.CreateDefaultStarterCatalog();
            var scaling = ScalingAndLifecycleBalanceConfig.CreateDefault();
            var research = new ResearchSystem();
            var finances = new CompanyFinances(200_000);
            var raw = new WarehouseInventory(2_000);
            var ship = new WarehouseInventory(1_000);
            var prod = new ProductionEngine(cat, raw, ship, randomSeed: 7, useDeterministicExpectedDefects: true);
            var contracts = new ContractManager(cat);
            var ledger = new PeriodFinanceLedger();

            // Unlock Klima (prod_ac) via AR-GE
            Assert.IsTrue(research.TryStartRndProject(SimulationCatalog.ProductAc, finances, activeRndLabCount: 1, out var proj, customDurationDays: 1));
            for (int t = 0; t < proj.TotalTicksRequired + 2; t++) research.AdvanceTick();
            Assert.IsTrue(research.IsProductUnlocked(SimulationCatalog.ProductAc));

            // Buy Standard AC Machine and stock parts
            var acMach = cat.FindMachineSpec(SimulationCatalog.ProductAc, MachineTier.Standard);
            Assert.IsNotNull(acMach);
            var inst = prod.AddMachine("m_ac_1", acMach.Id);
            inst.SetStaffing(2, 85, 1.0);

            var acSpec = cat.Products[SimulationCatalog.ProductAc];
            foreach (var ing in acSpec.Ingredients)
            {
                var part = cat.Parts[ing.PartId];
                Assert.IsTrue(raw.TryAdd(part.Id, ing.Quantity * 25, part.VolumePerUnit, 80, part.BaseUnitCost));
            }

            // Sign and produce 10 AC units
            var inq = new ContractInquiry("inq_ac", "Ege İklimlendirme", SimulationCatalog.ProductAc, 10, 65, 10, 520, 2, 1);
            Assert.AreEqual(NegotiationOutcome.Accepted, contracts.NegotiateOffer(inq, 500, 80, 1, out var signed));
            var order = prod.EnqueueContractOrder("ord_ac", signed.ContractId, signed.ProductId, signed.Quantity, 1, 65);

            for (int t = 0; t < 300 && !order.IsCompleted; t++) prod.AdvanceTick(isWorkTick: true);
            Assert.IsTrue(order.IsCompleted);

            // Deliver with Vehicle Garage 35% shipping discount
            int fullShipCost = 10 * acSpec.ShippingCostPerUnit;
            int expectedDiscountedShip = (int)System.Math.Round(fullShipCost * (1.0 - scaling.VehicleGarageShippingDiscount));

            Assert.IsTrue(contracts.TryDeliverContract(signed, order.OrderId, ship, finances, ledger, 5, out int netRev, scaling.VehicleGarageShippingDiscount));
            Assert.AreEqual(signed.TotalRevenue - expectedDiscountedShip, netRev);
        }

        [Test]
        public void OptionalBuildings_CafeteriaHousingMorale_AndSecurityPostTheftMitigation_Work()
        {
            var scaling = ScalingAndLifecycleBalanceConfig.CreateDefault();
            var hr = new HrSystem(randomSeed: 12);
            var emp = hr.CreateAndHireStarterHr();
            emp.SetHappiness(60);

            // Baseline services off: -1 (no cafeteria service) -2 (no cleaning) = -3, PLUS Cafeteria(+4) + Housing(+6) = +7 net!
            int facilityBonus = scaling.CafeteriaBuildingMoraleBonus + scaling.HousingBuildingMoraleBonus;
            hr.ProcessPeriodGrowthAndMorale(new Dictionary<string, double>(), facilityMoraleBonus: facilityBonus);
            Assert.AreEqual(67, emp.Happiness);

            // Security Post building reduces theft loss by 65% even without a security guard hired
            var eventsBalance = EventsAndStrikeBalanceConfig.CreateDefault();
            var events = new UnusualEventSystem(eventsBalance, randomSeed: 99);
            var financesNoSec = new CompanyFinances(100_000);
            var financesWithSec = new CompanyFinances(100_000);

            var recNoSec = events.TriggerSpecificEvent(40, UnusualEventType.TheftAttempt, hr, financesNoSec, 1.0, hasSecurityPostBuilding: false);
            var recWithSec = events.TriggerSpecificEvent(60, UnusualEventType.TheftAttempt, hr, financesWithSec, 1.0, hasSecurityPostBuilding: true, securityPostMitigation: scaling.SecurityPostTheftMitigation);

            Assert.IsFalse(recNoSec.WasMitigated);
            Assert.IsTrue(recWithSec.WasMitigated);
            Assert.Less(recWithSec.NetFinancialLoss, recNoSec.NetFinancialLoss);
            Assert.AreEqual((int)System.Math.Round(eventsBalance.TheftBaseLoss * (1.0 - scaling.SecurityPostTheftMitigation)), recWithSec.NetFinancialLoss);
        }
    }
}
