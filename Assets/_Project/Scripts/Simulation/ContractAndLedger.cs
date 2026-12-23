using System;
using System.Collections.Generic;

namespace FactoryTycoon.Simulation
{
    public enum NegotiationOutcome
    {
        Accepted = 0,
        RejectedRetry = 1,
        CustomerWalkedAway = 2
    }

    public sealed class ContractInquiry
    {
        public string InquiryId { get; }
        public string CustomerName { get; }
        public string ProductId { get; }
        public int ProductLevel { get; }
        public int Quantity { get; }
        public int MinQuality { get; }
        public int DeadlineDays { get; }
        public int MaxAcceptableUnitPrice { get; }
        public int RemainingPatience { get; private set; }
        public bool IsStarterOnboarding { get; }
        public bool IsClosed { get; private set; }

        public ContractInquiry(
            string inquiryId,
            string customerName,
            string productId,
            int quantity,
            int minQuality,
            int deadlineDays,
            int maxAcceptableUnitPrice,
            int patience = 3,
            int productLevel = 1,
            bool isStarterOnboarding = false)
        {
            InquiryId = inquiryId;
            CustomerName = customerName;
            ProductId = productId;
            Quantity = Math.Max(1, quantity);
            MinQuality = Math.Clamp(minQuality, 1, 100);
            DeadlineDays = Math.Max(1, deadlineDays);
            MaxAcceptableUnitPrice = Math.Max(1, maxAcceptableUnitPrice);
            RemainingPatience = Math.Max(1, patience);
            ProductLevel = Math.Clamp(productLevel, 1, 5);
            IsStarterOnboarding = isStarterOnboarding;
        }

        public NegotiationOutcome EvaluateOffer(
            int proposedUnitPrice,
            int salesNegotiationSkill,
            EconomyBalanceConfig balance = null)
        {
            if (IsClosed)
            {
                return NegotiationOutcome.CustomerWalkedAway;
            }

            var b = balance ?? EconomyBalanceConfig.CreateDefault();
            double skillBonus = 1.0 + (Math.Clamp(salesNegotiationSkill, 1, 100) / 100.0) * b.MaxSalesSkillPriceStretch;
            int effectiveMax = (int)Math.Round(MaxAcceptableUnitPrice * skillBonus);

            if (proposedUnitPrice <= effectiveMax)
            {
                IsClosed = true;
                return NegotiationOutcome.Accepted;
            }

            int penalty = proposedUnitPrice > effectiveMax * b.ExcessiveOfferRatio ? 2 : 1;
            RemainingPatience = Math.Max(0, RemainingPatience - penalty);
            if (RemainingPatience <= 0)
            {
                IsClosed = true;
                return NegotiationOutcome.CustomerWalkedAway;
            }

            return NegotiationOutcome.RejectedRetry;
        }
    }

    public sealed class ActiveContract
    {
        public string ContractId { get; }
        public string CustomerName { get; }
        public string ProductId { get; }
        public int ProductLevel { get; }
        public int Quantity { get; }
        public int MinQuality { get; }
        public int UnitSellPrice { get; }
        public int DeadlineDay { get; }
        public bool IsDelivered { get; private set; }

        public int TotalRevenue => Quantity * UnitSellPrice;

        public ActiveContract(
            string contractId,
            string customerName,
            string productId,
            int productLevel,
            int quantity,
            int minQuality,
            int unitSellPrice,
            int deadlineDay)
        {
            ContractId = contractId;
            CustomerName = customerName;
            ProductId = productId;
            ProductLevel = productLevel;
            Quantity = quantity;
            MinQuality = minQuality;
            UnitSellPrice = unitSellPrice;
            DeadlineDay = deadlineDay;
        }

        public void MarkDelivered() => IsDelivered = true;
    }

    /// <summary>
    /// Handles customer inquiries, margin-based negotiation, onboarding starter customer,
    /// and delivery settlement (200-volume vehicle trip calculation).
    /// </summary>
    public sealed class ContractManager
    {
        public const int DefaultVehicleVolumeCapacity = 200;

        private readonly SimulationCatalog _catalog;
        private readonly EconomyBalanceConfig _balance;
        private readonly List<ContractInquiry> _inquiries = new List<ContractInquiry>();
        private readonly List<ActiveContract> _activeContracts = new List<ActiveContract>();
        private int _nextContractNumber = 1;

        public IReadOnlyList<ContractInquiry> Inquiries => _inquiries;
        public IReadOnlyList<ActiveContract> ActiveContracts => _activeContracts;
        public int CompletedDeliveriesCount { get; private set; }
        public int OnTimeDeliveriesCount { get; private set; }

        public ContractManager(SimulationCatalog catalog, EconomyBalanceConfig balance = null)
        {
            _catalog = catalog;
            _balance = balance ?? EconomyBalanceConfig.CreateDefault();
        }

        /// <summary>
        /// Creates the low-risk Week-1 starter inquiry using active EconomyBalanceConfig values.
        /// </summary>
        public ContractInquiry CreateStarterOnboardingInquiry(SectorType starterSector)
        {
            bool isFurniture = starterSector == SectorType.Furniture;
            string productId = isFurniture ? SimulationCatalog.ProductTable : SimulationCatalog.ProductKettle;
            int qty = isFurniture ? _balance.StarterTableInquiryQty : _balance.StarterKettleInquiryQty;
            int refPrice = _catalog.Products[productId].ReferenceSellPrice;

            var inquiry = new ContractInquiry(
                inquiryId: $"inq_starter_{_nextContractNumber}",
                customerName: isFurniture ? "Anadolu Mobilya Tic." : "Marmara Ev Aletleri A.Ş.",
                productId: productId,
                quantity: qty,
                minQuality: _balance.StarterInquiryMinQuality,
                deadlineDays: _balance.StarterInquiryDeadlineDays,
                maxAcceptableUnitPrice: refPrice,
                patience: _balance.StarterInquiryPatience,
                productLevel: 1,
                isStarterOnboarding: true);

            _inquiries.Add(inquiry);
            return inquiry;
        }

        public static int CalculateTripsRequired(int quantity, int volumePerUnit, int vehicleCapacity = DefaultVehicleVolumeCapacity)
        {
            int totalVolume = Math.Max(0, quantity) * Math.Max(1, volumePerUnit);
            int cap = Math.Max(1, vehicleCapacity);
            return totalVolume == 0 ? 0 : (int)Math.Ceiling((double)totalVolume / cap);
        }

        public int CalculateTripsRequired(int quantity, int volumePerUnit)
        {
            return CalculateTripsRequired(quantity, volumePerUnit, _balance.DeliveryVehicleCapacity);
        }

        public NegotiationOutcome NegotiateOffer(
            ContractInquiry inquiry,
            int proposedUnitPrice,
            int salesNegotiationSkill,
            int currentGameDay,
            out ActiveContract signedContract)
        {
            signedContract = null;
            var outcome = inquiry.EvaluateOffer(proposedUnitPrice, salesNegotiationSkill, _balance);
            if (outcome == NegotiationOutcome.Accepted)
            {
                string contractId = $"ctr_{_nextContractNumber++:D4}";
                signedContract = new ActiveContract(
                    contractId,
                    inquiry.CustomerName,
                    inquiry.ProductId,
                    inquiry.ProductLevel,
                    inquiry.Quantity,
                    inquiry.MinQuality,
                    proposedUnitPrice,
                    currentGameDay + inquiry.DeadlineDays);

                _activeContracts.Add(signedContract);
            }
            return outcome;
        }

        public bool TryDeliverContract(
            ActiveContract contract,
            string productionOrderId,
            WarehouseInventory shippingWarehouse,
            CompanyFinances finances,
            PeriodFinanceLedger ledger,
            int currentGameDay,
            out int netRevenueAfterShipping,
            double shippingDiscountRatio = 0.0)
        {
            netRevenueAfterShipping = 0;
            if (contract == null || contract.IsDelivered || !_catalog.Products.TryGetValue(contract.ProductId, out var product))
            {
                return false;
            }

            if (!shippingWarehouse.TryConsumeForOrder(productionOrderId, contract.ProductId, contract.Quantity, out _, out _))
            {
                return false;
            }

            int revenue = contract.TotalRevenue;
            double discount = Math.Clamp(shippingDiscountRatio, 0.0, 0.85);
            int shippingCost = (int)Math.Round(contract.Quantity * product.ShippingCostPerUnit * (1.0 - discount));

            finances.Credit(revenue, $"Contract:{contract.ContractId}");
            finances.DeductMandatory(shippingCost, $"Shipping:{contract.ContractId}");
            ledger?.RecordSale(revenue, shippingCost);

            contract.MarkDelivered();
            CompletedDeliveriesCount++;
            if (currentGameDay <= contract.DeadlineDay)
            {
                OnTimeDeliveriesCount++;
            }

            netRevenueAfterShipping = revenue - shippingCost;
            return true;
        }

        public void ClearAndRestoreContracts(List<ActiveContract> contracts, int completedCount, int onTimeCount)
        {
            _inquiries.Clear();
            _activeContracts.Clear();
            int maxIdNum = 0;
            if (contracts != null)
            {
                _activeContracts.AddRange(contracts);
                for (int i = 0; i < contracts.Count; i++)
                {
                    var id = contracts[i]?.ContractId;
                    if (!string.IsNullOrEmpty(id))
                    {
                        int underscore = id.LastIndexOf('_');
                        if (underscore >= 0 && int.TryParse(id.Substring(underscore + 1), out int parsed))
                        {
                            if (parsed > maxIdNum) maxIdNum = parsed;
                        }
                    }
                }
            }
            CompletedDeliveriesCount = Math.Max(0, completedCount);
            OnTimeDeliveriesCount = Math.Clamp(onTimeCount, 0, CompletedDeliveriesCount);
            _nextContractNumber = Math.Max(1, Math.Max(maxIdNum, Math.Max(_activeContracts.Count, CompletedDeliveriesCount)) + 1);
        }
    }

    /// <summary>
    /// Tracks 28-day period P&L and settles 10% game tax exclusively on positive operating profit.
    /// Matches Balance.md Section 5.3 ($13,000 fixed, 10% tax on positive operating profit).
    /// </summary>
    public sealed class PeriodFinanceLedger
    {
        public const double BaseGameTaxRate = 0.10;

        private readonly EconomyBalanceConfig _balance;

        public PeriodFinanceLedger(EconomyBalanceConfig balance = null)
        {
            _balance = balance ?? EconomyBalanceConfig.CreateDefault();
        }

        public int PeriodRevenue { get; private set; }
        public int PeriodPartsCost { get; private set; }
        public int PeriodElectricityCost { get; private set; }
        public int PeriodShippingCost { get; private set; }
        public int PeriodPayrollCost { get; private set; }
        public int PeriodOtherFixedCost { get; private set; }

        public int OperatingProfit =>
            PeriodRevenue
            - PeriodPartsCost
            - PeriodElectricityCost
            - PeriodShippingCost
            - PeriodPayrollCost
            - PeriodOtherFixedCost;

        public void RecordSale(int revenue, int shippingCost)
        {
            PeriodRevenue += Math.Max(0, revenue);
            PeriodShippingCost += Math.Max(0, shippingCost);
        }

        public void RecordPartsPurchase(int amount) => PeriodPartsCost += Math.Max(0, amount);
        public void RecordElectricity(int amount) => PeriodElectricityCost += Math.Max(0, amount);

        public PeriodSettlementResult SettlePeriodEnd(
            CompanyFinances finances,
            int payrollAmount,
            int otherFixedAmount,
            double taxIncentiveDiscountRate = 0.0)
        {
            PeriodPayrollCost += Math.Max(0, payrollAmount);
            PeriodOtherFixedCost += Math.Max(0, otherFixedAmount);

            int fixedTotal = Math.Max(0, payrollAmount) + Math.Max(0, otherFixedAmount);
            if (fixedTotal > 0)
            {
                finances.DeductMandatory(fixedTotal, "PeriodFixedExpenses");
            }

            int opProfit = OperatingProfit;
            double effectiveTaxRate = Math.Max(0.0, _balance.BaseGameTaxRate * (1.0 - Math.Clamp(taxIncentiveDiscountRate, 0.0, _balance.MaxTaxIncentiveDiscount)));
            int tax = opProfit > 0 ? (int)Math.Round(opProfit * effectiveTaxRate, MidpointRounding.AwayFromZero) : 0;

            if (tax > 0)
            {
                finances.DeductMandatory(tax, "GameTax");
            }

            var result = new PeriodSettlementResult(
                PeriodRevenue,
                PeriodPartsCost,
                PeriodElectricityCost,
                PeriodShippingCost,
                PeriodPayrollCost,
                PeriodOtherFixedCost,
                opProfit,
                tax,
                opProfit - tax);

            ResetPeriod();
            return result;
        }

        private void ResetPeriod()
        {
            PeriodRevenue = 0;
            PeriodPartsCost = 0;
            PeriodElectricityCost = 0;
            PeriodShippingCost = 0;
            PeriodPayrollCost = 0;
            PeriodOtherFixedCost = 0;
        }
    }

    public readonly struct PeriodSettlementResult
    {
        public int Revenue { get; }
        public int PartsCost { get; }
        public int ElectricityCost { get; }
        public int ShippingCost { get; }
        public int PayrollCost { get; }
        public int OtherFixedCost { get; }
        public int OperatingProfit { get; }
        public int TaxPaid { get; }
        public int NetProfit { get; }

        public PeriodSettlementResult(
            int revenue,
            int partsCost,
            int electricityCost,
            int shippingCost,
            int payrollCost,
            int otherFixedCost,
            int operatingProfit,
            int taxPaid,
            int netProfit)
        {
            Revenue = revenue;
            PartsCost = partsCost;
            ElectricityCost = electricityCost;
            ShippingCost = shippingCost;
            PayrollCost = payrollCost;
            OtherFixedCost = otherFixedCost;
            OperatingProfit = operatingProfit;
            TaxPaid = taxPaid;
            NetProfit = netProfit;
        }
    }
}
