using System;
using System.Collections.Generic;
using FactoryTycoon.Core;

namespace FactoryTycoon.Simulation
{
    public sealed class FactorySiteRecord
    {
        public string FactoryId { get; }
        public string Name { get; }
        public int DistanceFromCenterKm { get; }
        public int LandPurchasePrice { get; }
        public bool IsAutomated { get; private set; }
        public int AutomationSpendCap { get; private set; }
        public int AutomationSpentThisPeriod { get; private set; }
        public int PlotOriginX { get; }
        public int PlotOriginZ { get; }

        public FactorySiteRecord(
            string factoryId,
            string name,
            int distanceFromCenterKm,
            int landPurchasePrice,
            int automationSpendCap,
            bool isAutomated = false,
            int plotOriginX = 0,
            int plotOriginZ = 0)
        {
            FactoryId = factoryId;
            Name = name;
            DistanceFromCenterKm = Math.Max(0, distanceFromCenterKm);
            LandPurchasePrice = Math.Max(0, landPurchasePrice);
            AutomationSpendCap = Math.Max(0, automationSpendCap);
            IsAutomated = isAutomated;
            PlotOriginX = plotOriginX;
            PlotOriginZ = plotOriginZ;
        }

        public void SetAutomation(bool enabled, int? spendCap = null)
        {
            IsAutomated = enabled;
            if (spendCap.HasValue)
            {
                AutomationSpendCap = Math.Max(0, spendCap.Value);
            }
        }

        public bool TryAuthorizeAutomatedSpend(int amount)
        {
            if (!IsAutomated || amount <= 0) return false;
            if (AutomationSpentThisPeriod + amount > AutomationSpendCap) return false;
            AutomationSpentThisPeriod += amount;
            return true;
        }

        public void ResetPeriodAutomationSpend() => AutomationSpentThisPeriod = 0;
    }

    public struct RetailSaleResult
    {
        public int UnitsSold;
        public int RevenueEarned;
        public string ProductId;
    }

    /// <summary>
    /// Manages multi-factory expansion (with distance-from-center land discount vs shipping multiplier),
    /// permanent 201+ staff factory automation unlock with per-factory spend caps,
    /// and Factory Retail Store daily direct sales from shipping warehouse stock.
    /// </summary>
    public sealed class MultiFactoryAndRetailSystem
    {
        private readonly ScalingAndLifecycleBalanceConfig _balance;
        private readonly List<FactorySiteRecord> _factories = new List<FactorySiteRecord>();

        public event Action<FactorySiteRecord> OnFactorySiteAdded;
        public event Action OnPermanentAutomationUnlocked;
        public event Action<RetailSaleResult> OnRetailDailySale;

        public IReadOnlyList<FactorySiteRecord> Factories => _factories;
        public bool IsAutomationPermanentlyUnlocked { get; private set; }
        public int TotalRetailUnitsSold { get; private set; }
        public int TotalRetailRevenue { get; private set; }

        public MultiFactoryAndRetailSystem(ScalingAndLifecycleBalanceConfig balance = null)
        {
            _balance = balance ?? ScalingAndLifecycleBalanceConfig.CreateDefault();
            _factories.Add(new FactorySiteRecord("factory_1", "Ana Fabrika (Merkez)", distanceFromCenterKm: 10, landPurchasePrice: 0, automationSpendCap: _balance.DefaultFactoryAutomationSpendCap));
        }

        /// <summary>
        /// Further from city center -> cheaper land (up to MaxDistanceLandDiscount), but higher shipping cost multiplier.
        /// </summary>
        public int CalculateIndependentFactoryLandCost(int distanceFromCenterKm, double priceIndex = 1.0)
        {
            double discount = Math.Min(_balance.MaxDistanceLandDiscount, (Math.Max(0, distanceFromCenterKm) / 10.0) * _balance.DistanceLandDiscountPer10Km);
            double discounted = _balance.SecondFactoryBaseLandCost * (1.0 - discount) * Math.Max(0.5, priceIndex);
            return Math.Max(5_000, (int)Math.Round(discounted / 500.0) * 500);
        }

        public double GetShippingCostMultiplier(string factoryId)
        {
            var site = FindFactory(factoryId);
            int km = site != null ? site.DistanceFromCenterKm : 10;
            return 1.0 + (km / 10.0) * _balance.DistanceShippingCostFactorPer10Km;
        }

        public bool TryBuyIndependentFactory(
            string name,
            int distanceFromCenterKm,
            bool isUnlockedByProgression,
            CompanyFinances finances,
            double priceIndex,
            out FactorySiteRecord createdSite,
            out string reason)
        {
            createdSite = null;
            reason = null;

            if (!isUnlockedByProgression)
            {
                reason = Loc.Bi(
                    $"İkinci bağımsız tesis için Prestij {_balance.UnlockSecondFactoryMinPrestige}+ ve {_balance.UnlockSecondFactoryMinDeliveries}+ teslimat gerekir.",
                    $"2nd independent factory requires Prestige {_balance.UnlockSecondFactoryMinPrestige}+ and {_balance.UnlockSecondFactoryMinDeliveries}+ deliveries.");
                return false;
            }

            int cost = CalculateIndependentFactoryLandCost(distanceFromCenterKm, priceIndex);
            if (finances != null && !finances.TrySpend(cost, $"BuyFactorySite:{distanceFromCenterKm}km"))
            {
                reason = Loc.Bi(
                    $"Yeni tesis arsası için yetersiz nakit ({Loc.FormatCash(cost)} gerekli).",
                    $"Insufficient funds for new factory plot ({Loc.FormatCash(cost)} required).");
                return false;
            }

            string id = $"factory_{_factories.Count + 1}";
            string label = string.IsNullOrWhiteSpace(name)
                ? Loc.Bi($"Fabrika #{_factories.Count + 1} ({distanceFromCenterKm} km)", $"Factory #{_factories.Count + 1} ({distanceFromCenterKm} km)")
                : name.Trim();
            int siteIndex = _factories.Count; // 1 = 2nd factory, 2 = 3rd factory...
            int originX = siteIndex % 2 == 1 ? 10 : 0;
            int originZ = (siteIndex / 2) * 8;
            if (siteIndex == 2) { originX = 0; originZ = 8; }
            else if (siteIndex >= 3) { originX = 10; originZ = ((siteIndex - 1) / 2) * 8; }

            createdSite = new FactorySiteRecord(id, label, distanceFromCenterKm, cost, _balance.DefaultFactoryAutomationSpendCap, isAutomated: false, plotOriginX: originX, plotOriginZ: originZ);
            _factories.Add(createdSite);
            OnFactorySiteAdded?.Invoke(createdSite);
            return true;
        }

        /// <summary>
        /// Per Docs/GDD.md Section 9.6: Once total company staff reaches 201 for the first time,
        /// factory-level automation unlocks permanently (even if staff count later drops below 201).
        /// </summary>
        public bool CheckAndLatchPermanentAutomation(int totalCompanyStaff)
        {
            if (IsAutomationPermanentlyUnlocked) return true;
            if (totalCompanyStaff >= _balance.AutomationPermanentStaffThreshold)
            {
                IsAutomationPermanentlyUnlocked = true;
                OnPermanentAutomationUnlocked?.Invoke();
                return true;
            }
            return false;
        }

        public bool TrySetFactoryAutomation(string factoryId, bool enabled, int? spendCap, out string reason)
        {
            reason = null;
            if (!IsAutomationPermanentlyUnlocked && enabled)
            {
                reason = Loc.Bi(
                    $"Tesis otomasyonu toplam {_balance.AutomationPermanentStaffThreshold} personele ulaşınca kalıcı açılır.",
                    $"Site automation permanently unlocks at {_balance.AutomationPermanentStaffThreshold} total staff.");
                return false;
            }

            var site = FindFactory(factoryId);
            if (site == null)
            {
                reason = Loc.Bi("Fabrika bulunamadı.", "Factory site not found.");
                return false;
            }

            site.SetAutomation(enabled, spendCap);
            return true;
        }

        public void ResetPeriodAutomationCaps()
        {
            for (int i = 0; i < _factories.Count; i++)
            {
                _factories[i].ResetPeriodAutomationSpend();
            }
        }

        /// <summary>
        /// Processes direct daily sales at the Factory Retail Store from unreserved finished stock in ShippingWarehouse.
        /// </summary>
        public RetailSaleResult ProcessDailyRetailSales(
            bool hasCompletedRetailStore,
            string productId,
            int productReferencePrice,
            WarehouseInventory shippingWarehouse,
            CompanyFinances finances,
            int retailStaffCount = 0,
            double priceIndex = 1.0)
        {
            var result = new RetailSaleResult { ProductId = productId };
            if (!hasCompletedRetailStore || shippingWarehouse == null || string.IsNullOrEmpty(productId))
            {
                return result;
            }

            int available = shippingWarehouse.GetUnreservedQuantity(productId);
            if (available <= 0) return result;

            int demand = _balance.RetailStoreDailyBaseDemandUnits + (retailStaffCount * 4);
            int toSell = Math.Min(available, demand);
            if (toSell <= 0) return result;

            if (!shippingWarehouse.TryConsumeForOrder(null, productId, toSell, out _, out _))
            {
                return result;
            }

            int unitPrice = (int)Math.Round(productReferencePrice * _balance.RetailStorePriceMarkup * Math.Max(0.5, priceIndex));
            int revenue = toSell * unitPrice;

            finances?.Credit(revenue, $"RetailStoreSale:{productId}x{toSell}");
            TotalRetailUnitsSold += toSell;
            TotalRetailRevenue += revenue;

            result.UnitsSold = toSell;
            result.RevenueEarned = revenue;
            OnRetailDailySale?.Invoke(result);
            return result;
        }

        public FactorySiteRecord FindFactory(string factoryId)
        {
            for (int i = 0; i < _factories.Count; i++)
            {
                if (_factories[i].FactoryId == factoryId) return _factories[i];
            }
            return null;
        }

        public void RestoreState(List<FactorySiteRecord> sites, bool automationUnlocked, int retailUnits, int retailRevenue)
        {
            _factories.Clear();
            if (sites != null && sites.Count > 0)
            {
                _factories.AddRange(sites);
            }
            else
            {
                _factories.Add(new FactorySiteRecord("factory_1", "Ana Fabrika (Merkez)", 10, 0, _balance.DefaultFactoryAutomationSpendCap));
            }

            IsAutomationPermanentlyUnlocked = automationUnlocked;
            TotalRetailUnitsSold = Math.Max(0, retailUnits);
            TotalRetailRevenue = Math.Max(0, retailRevenue);
        }
    }
}
