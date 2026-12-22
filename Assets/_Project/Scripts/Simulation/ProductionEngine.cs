using System;
using System.Collections.Generic;
using FactoryTycoon.Core;

namespace FactoryTycoon.Simulation
{
    public sealed class ProductionOrder
    {
        public string OrderId { get; }
        public string ProductId { get; }
        public int ProductLevel { get; }
        public int TargetGoodQuantity { get; }
        public bool IsStockOrder { get; }
        public string ContractId { get; }
        public int MinQuality { get; }
        public long SequenceNumber { get; }

        public int ProducedGoodCount { get; private set; }
        public int DefectiveCount { get; private set; }
        public int QualitySumForGoodUnits { get; private set; }

        public int RemainingGoodQuantity => Math.Max(0, TargetGoodQuantity - ProducedGoodCount);
        public bool IsCompleted => ProducedGoodCount >= TargetGoodQuantity;
        public int AverageProducedQuality => ProducedGoodCount <= 0 ? 0 : (int)Math.Round((double)QualitySumForGoodUnits / ProducedGoodCount);

        public ProductionOrder(
            string orderId,
            string productId,
            int targetGoodQuantity,
            long sequenceNumber,
            bool isStockOrder,
            string contractId = null,
            int productLevel = 1,
            int minQuality = 1)
        {
            OrderId = orderId;
            ProductId = productId;
            TargetGoodQuantity = Math.Max(1, targetGoodQuantity);
            SequenceNumber = sequenceNumber;
            IsStockOrder = isStockOrder;
            ContractId = contractId;
            ProductLevel = Math.Clamp(productLevel, 1, 5);
            MinQuality = Math.Clamp(minQuality, 1, 100);
        }

        public void RecordUnit(bool isDefective, int quality)
        {
            if (isDefective)
            {
                DefectiveCount++;
            }
            else
            {
                ProducedGoodCount++;
                QualitySumForGoodUnits += quality;
            }
        }

        public void RestoreProgress(int producedGood, int defective, int qualitySum)
        {
            ProducedGoodCount = Math.Clamp(producedGood, 0, TargetGoodQuantity);
            DefectiveCount = Math.Max(0, defective);
            QualitySumForGoodUnits = Math.Max(0, qualitySum);
        }
    }

    public sealed class MachineInstance
    {
        public string InstanceId { get; }
        public MachineSpec Spec { get; }
        public int AssignedOperators { get; private set; }
        public int AverageOperatorQuality { get; private set; }
        public double OperatorEfficiencyMultiplier { get; private set; } = 1.0;
        public bool IsPausedByPlayer { get; set; }

        public string ActiveOrderId { get; internal set; }
        public double UnitProgress { get; internal set; }
        public int ActiveWorkTicksThisHour { get; internal set; }
        public bool IsRunningLastTick { get; internal set; }

        public MachineInstance(string instanceId, MachineSpec spec)
        {
            InstanceId = instanceId;
            Spec = spec;
        }

        public void SetStaffing(int assignedOperators, int averageOperatorQuality, double efficiencyMultiplier = 1.0)
        {
            AssignedOperators = Math.Clamp(assignedOperators, 0, Spec.RequiredOperators);
            AverageOperatorQuality = Math.Clamp(averageOperatorQuality, 1, 100);
            OperatorEfficiencyMultiplier = Math.Clamp(efficiencyMultiplier, 0.5, 1.5);
        }

        /// <summary>
        /// Units produced per 10-minute work tick at current staffing & morale efficiency.
        /// </summary>
        public double GetUnitsPerWorkTick(int shiftHoursPerDay = 10)
        {
            if (IsPausedByPlayer || AssignedOperators <= 0)
            {
                return 0.0;
            }

            double staffRatio = (double)AssignedOperators / Spec.RequiredOperators;
            double dailyRate = Spec.DailyOutputAtFullStaff * staffRatio * OperatorEfficiencyMultiplier;
            return dailyRate / (Math.Max(1, shiftHoursPerDay) * SimulationClock.TicksPerHour);
        }
    }

    /// <summary>
    /// Deterministic FIFO + part-priority production engine matching GDD v0.4 & Balance.md:
    /// - Contracts always precede stock orders; oldest ready order wins (FIFO).
    /// - Missing parts skip to next ready order; once parts arrive, current unit completes and priority returns to oldest order.
    /// - Quality = 40% parts + 30% operator + 30% machine.
    /// - Defective units are scrapped automatically (parts & electricity not refunded).
    /// - Electricity = RequiredOperators * active work hours * $1 (zero when 0 operators or paused/blocked).
    /// </summary>
    public sealed class ProductionEngine
    {
        private readonly SimulationCatalog _catalog;
        private readonly EconomyBalanceConfig _balance;
        private readonly WarehouseInventory _rawWarehouse;
        private readonly WarehouseInventory _shippingWarehouse;
        private readonly List<MachineInstance> _machines = new List<MachineInstance>();
        private readonly List<ProductionOrder> _orders = new List<ProductionOrder>();
        private readonly Random _rng;
        private readonly bool _useDeterministicExpectedDefects;

        private long _nextSequence = 1;
        private double _expectedDefectAccumulator = 0.5;

        public event Action<ProductionOrder, int, bool> OnUnitProduced; // (order, quality, isDefective)
        public event Action<ProductionOrder> OnOrderCompleted;
        public event Action<int> OnElectricityCharged; // integer dollar amount

        public IReadOnlyList<MachineInstance> Machines => _machines;
        public IReadOnlyList<ProductionOrder> Orders => _orders;
        public int TotalElectricityCharged { get; private set; }

        public ProductionEngine(
            SimulationCatalog catalog,
            WarehouseInventory rawWarehouse,
            WarehouseInventory shippingWarehouse,
            int randomSeed = 42,
            bool useDeterministicExpectedDefects = false,
            EconomyBalanceConfig balance = null)
        {
            _catalog = catalog;
            _balance = balance ?? EconomyBalanceConfig.CreateDefault();
            _rawWarehouse = rawWarehouse;
            _shippingWarehouse = shippingWarehouse;
            _rng = new Random(randomSeed);
            _useDeterministicExpectedDefects = useDeterministicExpectedDefects;
        }

        public MachineInstance AddMachine(string instanceId, string machineSpecId)
        {
            if (!_catalog.Machines.TryGetValue(machineSpecId, out var spec))
            {
                throw new ArgumentException($"Unknown machine spec: {machineSpecId}");
            }

            var machine = new MachineInstance(instanceId, spec);
            _machines.Add(machine);
            return machine;
        }

        public void ClearMachinesAndOrders()
        {
            _machines.Clear();
            _orders.Clear();
        }

        public ProductionOrder EnqueueContractOrder(string orderId, string contractId, string productId, int quantity, int productLevel = 1, int minQuality = 1)
        {
            var order = new ProductionOrder(orderId, productId, quantity, _nextSequence++, isStockOrder: false, contractId, productLevel, minQuality);
            _orders.Add(order);
            return order;
        }

        public ProductionOrder EnqueueStockOrder(string orderId, string productId, int quantity, int productLevel = 1)
        {
            var order = new ProductionOrder(orderId, productId, quantity, _nextSequence++, isStockOrder: true, null, productLevel, 1);
            _orders.Add(order);
            return order;
        }

        public static int CalculateProductQuality(
            int partQuality,
            int operatorQuality,
            int machineQuality,
            EconomyBalanceConfig balance = null)
        {
            var b = balance ?? EconomyBalanceConfig.CreateDefault();
            double score = (partQuality * b.PartQualityWeight)
                         + (operatorQuality * b.OperatorQualityWeight)
                         + (machineQuality * b.MachineQualityWeight);
            return Math.Clamp((int)Math.Round(score), 1, 100);
        }

        /// <summary>
        /// Advances all machines by one deterministic 10-minute simulation tick.
        /// Production only occurs during active shift ticks (Mon-Fri 07:00-17:00).
        /// </summary>
        public void AdvanceTick(bool isWorkTick)
        {
            if (!isWorkTick)
            {
                for (int i = 0; i < _machines.Count; i++)
                {
                    _machines[i].IsRunningLastTick = false;
                }
                return;
            }

            for (int i = 0; i < _machines.Count; i++)
            {
                TickMachine(_machines[i]);
            }
        }

        /// <summary>
        /// Charges hourly electricity for machines that ran during the finished work hour.
        /// Balance.md: RequiredOperators * worked hours * $1.
        /// </summary>
        public int SettleWorkHourElectricity(CompanyFinances finances = null)
        {
            int totalHourlyCharge = 0;
            for (int i = 0; i < _machines.Count; i++)
            {
                var m = _machines[i];
                if (m.ActiveWorkTicksThisHour > 0)
                {
                    // Proportional if machine ran part of the hour; exact full hourly rate for full 6 ticks
                    double hourFraction = (double)m.ActiveWorkTicksThisHour / SimulationClock.TicksPerHour;
                    int charge = (int)Math.Round(m.Spec.HourlyElectricityCost * hourFraction);
                    totalHourlyCharge += charge;
                    m.ActiveWorkTicksThisHour = 0;
                }
            }

            if (totalHourlyCharge > 0)
            {
                TotalElectricityCharged += totalHourlyCharge;
                finances?.DeductMandatory(totalHourlyCharge, "Electricity");
                OnElectricityCharged?.Invoke(totalHourlyCharge);
            }

            return totalHourlyCharge;
        }

        private void TickMachine(MachineInstance machine)
        {
            machine.IsRunningLastTick = false;
            double ratePerTick = machine.GetUnitsPerWorkTick(_balance.ShiftHoursPerDay);
            if (ratePerTick <= 0.0)
            {
                return;
            }

            if (!_catalog.Products.TryGetValue(machine.Spec.ProductId, out var product))
            {
                return;
            }

            // Output warehouse full -> machine waits without burning electricity
            if (!_shippingWarehouse.CanAdd(1, product.VolumePerUnit))
            {
                return;
            }

            // If a unit is already in progress on ActiveOrderId, finish that unit before switching priority
            ProductionOrder targetOrder = null;
            if (!string.IsNullOrEmpty(machine.ActiveOrderId) && machine.UnitProgress > 0.0)
            {
                targetOrder = FindOrderById(machine.ActiveOrderId);
                if (targetOrder != null && (targetOrder.IsCompleted || !HasIngredientsForOrder(targetOrder, product)))
                {
                    targetOrder = null;
                    machine.ActiveOrderId = null;
                    machine.UnitProgress = 0.0;
                }
            }

            if (targetOrder == null)
            {
                targetOrder = SelectHighestPriorityReadyOrder(product);
                if (targetOrder == null)
                {
                    machine.ActiveOrderId = null;
                    return;
                }
                machine.ActiveOrderId = targetOrder.OrderId;
            }

            machine.IsRunningLastTick = true;
            machine.ActiveWorkTicksThisHour++;
            machine.UnitProgress += ratePerTick;

            while (machine.UnitProgress + 1e-9 >= 1.0)
            {
                if (!_shippingWarehouse.CanAdd(1, product.VolumePerUnit))
                {
                    machine.UnitProgress = 1.0;
                    break;
                }

                if (!HasIngredientsForOrder(targetOrder, product))
                {
                    machine.UnitProgress = 0.0;
                    machine.ActiveOrderId = null;
                    break;
                }

                machine.UnitProgress = Math.Max(0.0, machine.UnitProgress - 1.0);
                ProduceSingleUnit(machine, targetOrder, product);

                if (targetOrder.IsCompleted)
                {
                    OnOrderCompleted?.Invoke(targetOrder);
                    machine.ActiveOrderId = null;
                }

                // After finishing a unit, always re-evaluate FIFO priority so newly-supplied older orders reclaim front
                targetOrder = SelectHighestPriorityReadyOrder(product);
                if (targetOrder == null)
                {
                    machine.ActiveOrderId = null;
                    machine.UnitProgress = 0.0;
                    break;
                }

                machine.ActiveOrderId = targetOrder.OrderId;
            }
        }

        private void ProduceSingleUnit(MachineInstance machine, ProductionOrder order, ProductSpec product)
        {
            int totalPartQty = 0;
            double weightedPartQuality = 0.0;
            double totalUnitPartCost = 0.0;

            for (int i = 0; i < product.Ingredients.Count; i++)
            {
                var ing = product.Ingredients[i];
                _rawWarehouse.TryConsumeForOrder(order.OrderId, ing.PartId, ing.Quantity, out int avgQ, out double avgCost);
                totalPartQty += ing.Quantity;
                weightedPartQuality += avgQ * ing.Quantity;
                totalUnitPartCost += avgCost * ing.Quantity;
            }

            int partQuality = totalPartQty > 0 ? (int)Math.Round(weightedPartQuality / totalPartQty) : 75;
            int finalQuality = CalculateProductQuality(partQuality, machine.AverageOperatorQuality, machine.Spec.QualityScore, _balance);

            bool isDefective = RollDefect(machine.Spec.DefectRate);
            order.RecordUnit(isDefective, finalQuality);

            if (!isDefective)
            {
                _shippingWarehouse.TryAdd(product.Id, 1, product.VolumePerUnit, finalQuality, totalUnitPartCost);
                if (!order.IsStockOrder)
                {
                    _shippingWarehouse.TryReserve(order.OrderId, product.Id, 1);
                }
            }

            OnUnitProduced?.Invoke(order, finalQuality, isDefective);
        }

        private bool RollDefect(float defectRate)
        {
            if (defectRate <= 0f) return false;
            if (_useDeterministicExpectedDefects)
            {
                _expectedDefectAccumulator += Math.Round((double)defectRate, 6);
                if (_expectedDefectAccumulator + 1e-9 >= 1.0)
                {
                    _expectedDefectAccumulator -= 1.0;
                    return true;
                }
                return false;
            }

            return _rng.NextDouble() < defectRate;
        }

        private ProductionOrder SelectHighestPriorityReadyOrder(ProductSpec product)
        {
            ProductionOrder bestContract = null;
            ProductionOrder bestStock = null;

            for (int i = 0; i < _orders.Count; i++)
            {
                var o = _orders[i];
                if (o.IsCompleted || o.ProductId != product.Id)
                {
                    continue;
                }

                if (!HasIngredientsForOrder(o, product))
                {
                    continue;
                }

                if (!o.IsStockOrder)
                {
                    if (bestContract == null || o.SequenceNumber < bestContract.SequenceNumber)
                    {
                        bestContract = o;
                    }
                }
                else
                {
                    if (bestStock == null || o.SequenceNumber < bestStock.SequenceNumber)
                    {
                        bestStock = o;
                    }
                }
            }

            return bestContract ?? bestStock;
        }

        private bool HasIngredientsForOrder(ProductionOrder order, ProductSpec product)
        {
            for (int i = 0; i < product.Ingredients.Count; i++)
            {
                var ing = product.Ingredients[i];
                int available = _rawWarehouse.GetReservedForOrder(order.OrderId, ing.PartId)
                                + _rawWarehouse.GetUnreservedQuantity(ing.PartId);
                if (available < ing.Quantity)
                {
                    return false;
                }
            }
            return true;
        }

        private ProductionOrder FindOrderById(string orderId)
        {
            for (int i = 0; i < _orders.Count; i++)
            {
                if (_orders[i].OrderId == orderId)
                {
                    return _orders[i];
                }
            }
            return null;
        }
    }
}
