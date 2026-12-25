using System;
using System.Collections.Generic;
using FactoryTycoon.Core;

namespace FactoryTycoon.Simulation
{
    public sealed class OsbPlotSpec
    {
        public const int MinSide = 3;
        public const int MaxSide = 7;
        public const int MinArea = 12;

        public string SlotId { get; }
        private readonly string _titleTr;
        private readonly string _titleEn;
        public int OriginX { get; }
        public int OriginZ { get; }
        public int Width { get; }
        public int Depth { get; }
        public int DistanceFromCenterKm { get; }

        public int AreaCells => Width * Depth;
        public string Title => Loc.Bi(_titleTr, _titleEn);

        public OsbPlotSpec(string slotId, string titleTr, string titleEn, int originX, int originZ, int width, int depth, int distanceKm)
        {
            SlotId = slotId;
            _titleTr = titleTr;
            _titleEn = titleEn;
            OriginX = originX;
            OriginZ = originZ;
            Width = Math.Clamp(width, MinSide, MaxSide);
            Depth = Math.Clamp(depth, MinSide, MaxSide);
            if (Width * Depth < MinArea)
            {
                if (Width <= Depth) Width = 4;
                else Depth = 4;
            }
            DistanceFromCenterKm = Math.Max(0, distanceKm);
        }
    }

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
        public int PlotWidth { get; }
        public int PlotDepth { get; }
        public string PlotSlotId { get; }

        public int PlotAreaCells => PlotWidth * PlotDepth;

        public FactorySiteRecord(
            string factoryId,
            string name,
            int distanceFromCenterKm,
            int landPurchasePrice,
            int automationSpendCap,
            bool isAutomated = false,
            int plotOriginX = 0,
            int plotOriginZ = 0,
            int plotWidth = 7,
            int plotDepth = 7,
            string plotSlotId = "P1")
        {
            FactoryId = factoryId;
            Name = name;
            DistanceFromCenterKm = Math.Max(0, distanceFromCenterKm);
            LandPurchasePrice = Math.Max(0, landPurchasePrice);
            AutomationSpendCap = Math.Max(0, automationSpendCap);
            IsAutomated = isAutomated;
            PlotOriginX = plotOriginX;
            PlotOriginZ = plotOriginZ;
            PlotWidth = Math.Clamp(plotWidth <= 0 ? 7 : plotWidth, OsbPlotSpec.MinSide, OsbPlotSpec.MaxSide);
            PlotDepth = Math.Clamp(plotDepth <= 0 ? 7 : plotDepth, OsbPlotSpec.MinSide, OsbPlotSpec.MaxSide);
            PlotSlotId = string.IsNullOrEmpty(plotSlotId) ? factoryId : plotSlotId;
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

    public struct AutomatedSiteCycleResult
    {
        public int PartsRestockedUnits;
        public int PartsCostSpent;
        public bool StockOrderQueued;
        public int ContractsDelivered;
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

        /// <summary>
        /// Exact 4m-grid-aligned fixed-size purchasable plots on the v6 Organik OSB map.
        /// Every plot strictly satisfies: 3 <= Width,Depth <= 7 and Area >= 12 cells (zero land expansion!).
        /// Starter P1 is fixed 7x7 (49 cells) at Grid (0,0).
        /// </summary>
        public static readonly OsbPlotSpec[] DefaultPurchasablePlots =
        {
            new OsbPlotSpec("S2",  "Kompakt Atölye (Merkez)",    "Compact Workshop (Center)",     15,   0, 4, 3, 15), // 12 birim (MIN)
            new OsbPlotSpec("S3",  "Küçük Üretim (Kuzey Yay)",   "Small Production (North Arc)",  15,   4, 5, 3, 15), // 15 birim
            new OsbPlotSpec("S7",  "Kuzeydoğu Orta Arsa",        "NE Medium Plot",                13,  10, 5, 4, 20), // 20 birim
            new OsbPlotSpec("S11", "Doğu Rıhtım Arsası",         "East Bank Plot",                53, -14, 4, 5, 55), // 20 birim (far/cheap)
            new OsbPlotSpec("S6",  "Kuzey Merkez Orta Arsa",     "North Center Medium",            7,  10, 5, 5, 15), // 25 birim
            new OsbPlotSpec("S4",  "Kanal Kıyısı Orta Arsa",     "Canal Bend Medium",             21,   2, 5, 5, 25), // 25 birim
            new OsbPlotSpec("S9",  "Doğu Liman Arsası",          "East Port Plot",                38,  10, 4, 7, 40), // 28 birim
            new OsbPlotSpec("S5",  "Kuzey Bulvar Büyük Arsa",    "North Blvd Large",               0,  10, 6, 6, 15), // 36 birim
            new OsbPlotSpec("S0",  "Batı Merkez Büyük Arsa",     "West Center Large",             -8,   0, 7, 6, 10), // 42 birim
            new OsbPlotSpec("S1",  "Doğu Merkez Büyük Arsa",     "East Center Large",              8,   0, 6, 7, 10), // 42 birim
            new OsbPlotSpec("S10", "Güney Lojistik Büyük Arsa",  "South Logistics Large",          4, -31, 7, 6, 50), // 42 birim (far/cheap)
            new OsbPlotSpec("S8",  "Güney Mega Sanayi Arsası",   "South Mega Campus",              1, -11, 7, 7, 25), // 49 birim (full campus)
        };

        public event Action<FactorySiteRecord> OnFactorySiteAdded;
        public event Action OnPermanentAutomationUnlocked;
        public event Action<RetailSaleResult> OnRetailDailySale;

        public IReadOnlyList<FactorySiteRecord> Factories => _factories;
        public IReadOnlyList<OsbPlotSpec> PurchasablePlots => DefaultPurchasablePlots;
        public bool IsAutomationPermanentlyUnlocked { get; private set; }
        public int TotalRetailUnitsSold { get; private set; }
        public int TotalRetailRevenue { get; private set; }

        public MultiFactoryAndRetailSystem(ScalingAndLifecycleBalanceConfig balance = null)
        {
            _balance = balance ?? ScalingAndLifecycleBalanceConfig.CreateDefault();
            _factories.Add(new FactorySiteRecord("factory_1", "Ana Fabrika (Merkez)", distanceFromCenterKm: 10, landPurchasePrice: 0, automationSpendCap: _balance.DefaultFactoryAutomationSpendCap, isAutomated: false, plotOriginX: 0, plotOriginZ: 0, plotWidth: 7, plotDepth: 7, plotSlotId: "P1"));
        }

        public bool IsPlotPurchased(string slotId)
        {
            if (string.IsNullOrEmpty(slotId)) return false;
            for (int i = 0; i < _factories.Count; i++)
            {
                if (_factories[i].PlotSlotId == slotId) return true;
            }
            return false;
        }

        public List<OsbPlotSpec> GetAvailablePlots()
        {
            var list = new List<OsbPlotSpec>();
            for (int i = 0; i < DefaultPurchasablePlots.Length; i++)
            {
                if (!IsPlotPurchased(DefaultPurchasablePlots[i].SlotId))
                {
                    list.Add(DefaultPurchasablePlots[i]);
                }
            }
            return list;
        }

        public OsbPlotSpec FindPlotSpec(string slotId)
        {
            for (int i = 0; i < DefaultPurchasablePlots.Length; i++)
            {
                if (DefaultPurchasablePlots[i].SlotId == slotId) return DefaultPurchasablePlots[i];
            }
            return null;
        }

        /// <summary>
        /// Further from city center -> cheaper per-cell land (up to MaxDistanceLandDiscount),
        /// larger area -> proportionally higher land cost. Reference size = 25 cells (5x5).
        /// </summary>
        public int CalculatePlotLandCost(int width, int depth, int distanceFromCenterKm, double priceIndex = 1.0)
        {
            double areaFactor = Math.Max(12, width * depth) / 25.0;
            double discount = Math.Min(_balance.MaxDistanceLandDiscount, (Math.Max(0, distanceFromCenterKm) / 10.0) * _balance.DistanceLandDiscountPer10Km);
            double discounted = _balance.SecondFactoryBaseLandCost * areaFactor * (1.0 - discount) * Math.Max(0.5, priceIndex);
            return Math.Max(5_000, (int)Math.Round(discounted / 500.0) * 500);
        }

        public int CalculatePlotLandCost(OsbPlotSpec plot, double priceIndex = 1.0)
        {
            if (plot == null) return CalculateIndependentFactoryLandCost(20, priceIndex);
            return CalculatePlotLandCost(plot.Width, plot.Depth, plot.DistanceFromCenterKm, priceIndex);
        }

        /// <summary>
        /// Reference land cost calculation for a standard 5x5 (25-unit) plot at a given distance.
        /// </summary>
        public int CalculateIndependentFactoryLandCost(int distanceFromCenterKm, double priceIndex = 1.0)
        {
            return CalculatePlotLandCost(5, 5, distanceFromCenterKm, priceIndex);
        }

        public double GetShippingCostMultiplier(string factoryId)
        {
            var site = FindFactory(factoryId);
            int km = site != null ? site.DistanceFromCenterKm : 10;
            return 1.0 + (km / 10.0) * _balance.DistanceShippingCostFactorPer10Km;
        }

        public bool TryBuyPlot(
            string plotSlotId,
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
                    $"Yeni bağımsız tesis için Prestij {_balance.UnlockSecondFactoryMinPrestige}+ ve {_balance.UnlockSecondFactoryMinDeliveries}+ teslimat gerekir.",
                    $"New independent factory requires Prestige {_balance.UnlockSecondFactoryMinPrestige}+ and {_balance.UnlockSecondFactoryMinDeliveries}+ deliveries.");
                return false;
            }

            var plot = FindPlotSpec(plotSlotId);
            if (plot == null)
            {
                reason = Loc.Bi("Seçili OSB arsası bulunamadı.", "Selected OSB plot was not found.");
                return false;
            }

            if (IsPlotPurchased(plot.SlotId))
            {
                reason = Loc.Bi("Bu arsa zaten satın alındı.", "This plot is already owned.");
                return false;
            }

            int cost = CalculatePlotLandCost(plot, priceIndex);
            if (finances != null && !finances.TrySpend(cost, $"BuyFactoryPlot:{plot.SlotId}:{plot.Width}x{plot.Depth}"))
            {
                reason = Loc.Bi(
                    $"Arsa için yetersiz nakit ({Loc.FormatCash(cost)} gerekli).",
                    $"Insufficient funds for plot ({Loc.FormatCash(cost)} required).");
                return false;
            }

            string id = $"factory_{_factories.Count + 1}";
            string label = $"{plot.Title} ({plot.Width}×{plot.Depth})";
            createdSite = new FactorySiteRecord(
                id,
                label,
                plot.DistanceFromCenterKm,
                cost,
                _balance.DefaultFactoryAutomationSpendCap,
                isAutomated: false,
                plotOriginX: plot.OriginX,
                plotOriginZ: plot.OriginZ,
                plotWidth: plot.Width,
                plotDepth: plot.Depth,
                plotSlotId: plot.SlotId);

            _factories.Add(createdSite);
            OnFactorySiteAdded?.Invoke(createdSite);
            return true;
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

            // Pick closest available fixed-size OSB plot matching requested distance
            var available = GetAvailablePlots();
            if (available.Count == 0)
            {
                reason = Loc.Bi("OSB’de satın alınabilecek boş arsa kalmadı.", "No available plots left in the industrial zone.");
                return false;
            }

            OsbPlotSpec chosen = available[0];
            int bestDiff = Math.Abs(chosen.DistanceFromCenterKm - distanceFromCenterKm);
            for (int i = 1; i < available.Count; i++)
            {
                int diff = Math.Abs(available[i].DistanceFromCenterKm - distanceFromCenterKm);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    chosen = available[i];
                }
            }

            int cost = CalculatePlotLandCost(chosen.Width, chosen.Depth, distanceFromCenterKm, priceIndex);
            if (finances != null && !finances.TrySpend(cost, $"BuyFactorySite:{chosen.SlotId}:{distanceFromCenterKm}km"))
            {
                reason = Loc.Bi(
                    $"Yeni tesis arsası için yetersiz nakit ({Loc.FormatCash(cost)} gerekli).",
                    $"Insufficient funds for new factory plot ({Loc.FormatCash(cost)} required).");
                return false;
            }

            string id = $"factory_{_factories.Count + 1}";
            string label = string.IsNullOrWhiteSpace(name)
                ? $"{chosen.Title} ({chosen.Width}×{chosen.Depth})"
                : name.Trim();

            createdSite = new FactorySiteRecord(
                id,
                label,
                distanceFromCenterKm,
                cost,
                _balance.DefaultFactoryAutomationSpendCap,
                isAutomated: false,
                plotOriginX: chosen.OriginX,
                plotOriginZ: chosen.OriginZ,
                plotWidth: chosen.Width,
                plotDepth: chosen.Depth,
                plotSlotId: chosen.SlotId);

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

        public string ResolveOwningFactoryId(int gridX, int gridZ)
        {
            string bestId = _factories.Count > 0 ? _factories[0].FactoryId : "factory_1";
            int bestDistSq = int.MaxValue;
            for (int i = 0; i < _factories.Count; i++)
            {
                var f = _factories[i];
                if (gridX >= f.PlotOriginX && gridX < f.PlotOriginX + f.PlotWidth &&
                    gridZ >= f.PlotOriginZ && gridZ < f.PlotOriginZ + f.PlotDepth)
                {
                    return f.FactoryId;
                }

                int dx = gridX - (f.PlotOriginX + f.PlotWidth / 2);
                int dz = gridZ - (f.PlotOriginZ + f.PlotDepth / 2);
                int d2 = dx * dx + dz * dz;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    bestId = f.FactoryId;
                }
            }
            return bestId;
        }

        public int CycleAutomationSpendCap(string factoryId)
        {
            var site = FindFactory(factoryId);
            if (site == null) return 0;

            int[] tiers = { 15_000, 25_000, 40_000, 60_000 };
            int nextCap = tiers[0];
            for (int i = 0; i < tiers.Length; i++)
            {
                if (site.AutomationSpendCap < tiers[i])
                {
                    nextCap = tiers[i];
                    break;
                }
            }
            site.SetAutomation(site.IsAutomated, nextCap);
            return nextCap;
        }

        /// <summary>
        /// Pure-C# daily site automation runner for any automated factory site:
        /// 1. Auto-restocks raw parts when RawWarehouse falls below 35% (strictly capped by site.AutomationSpendCap).
        /// 2. Auto-queues a 50-unit stock order when staffed machines are idle and parts are available.
        /// </summary>
        public AutomatedSiteCycleResult ExecuteDailyAutomation(
            FactorySiteRecord site,
            SimulationCatalog catalog,
            string productId,
            int productLevel,
            WarehouseInventory rawWarehouse,
            ProductionEngine production,
            CompanyFinances finances,
            PeriodFinanceLedger ledger,
            double priceIndex,
            int restockUnits = 100)
        {
            var res = new AutomatedSiteCycleResult();
            if (site == null || !site.IsAutomated || catalog == null || rawWarehouse == null || production == null)
            {
                return res;
            }

            if (string.IsNullOrEmpty(productId) || !catalog.Products.TryGetValue(productId, out var product))
            {
                return res;
            }

            // 1. Auto-restock raw parts when warehouse fill < 35% and site spend cap permits
            if (rawWarehouse.FillPercent < 35 && restockUnits > 0)
            {
                int totalVol = 0;
                int totalCost = 0;
                for (int i = 0; i < product.Ingredients.Count; i++)
                {
                    var ing = product.Ingredients[i];
                    var part = catalog.Parts[ing.PartId];
                    totalVol += ing.Quantity * restockUnits * part.VolumePerUnit;
                    totalCost += (int)Math.Round(ing.Quantity * restockUnits * part.BaseUnitCost * Math.Max(0.5, priceIndex));
                }

                if (totalCost > 0 && rawWarehouse.CanAdd(totalVol, 1) && finances != null && finances.CanAfford(totalCost) && site.TryAuthorizeAutomatedSpend(totalCost))
                {
                    if (finances.TrySpend(totalCost, $"AutoBuyParts:{site.FactoryId}:{restockUnits}x{product.Id}"))
                    {
                        for (int i = 0; i < product.Ingredients.Count; i++)
                        {
                            var ing = product.Ingredients[i];
                            var part = catalog.Parts[ing.PartId];
                            rawWarehouse.TryAdd(part.Id, ing.Quantity * restockUnits, part.VolumePerUnit, part.DefaultQuality, part.BaseUnitCost * Math.Max(0.5, priceIndex));
                        }
                        ledger?.RecordPartsPurchase(totalCost);
                        res.PartsRestockedUnits = restockUnits;
                        res.PartsCostSpent = totalCost;
                    }
                }
            }

            // 2. Auto-queue stock production if staffed machines for this product are idle with zero pending orders
            bool hasStaffedMachine = false;
            for (int i = 0; i < production.Machines.Count; i++)
            {
                var m = production.Machines[i];
                if (!m.IsPausedByPlayer && m.AssignedOperators > 0 && m.Spec.ProductId == product.Id)
                {
                    hasStaffedMachine = true;
                    break;
                }
            }

            bool hasPendingOrder = false;
            for (int i = 0; i < production.Orders.Count; i++)
            {
                if (!production.Orders[i].IsCompleted) { hasPendingOrder = true; break; }
            }

            if (hasStaffedMachine && !hasPendingOrder && rawWarehouse.UsedVolume > 0)
            {
                production.EnqueueStockOrder($"auto_{site.FactoryId}_{production.Orders.Count + 1:D4}", product.Id, 50, Math.Max(1, productLevel));
                res.StockOrderQueued = true;
            }

            return res;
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
                _factories.Add(new FactorySiteRecord("factory_1", "Ana Fabrika (Merkez)", 10, 0, _balance.DefaultFactoryAutomationSpendCap, isAutomated: false, plotOriginX: 0, plotOriginZ: 0, plotWidth: 7, plotDepth: 7, plotSlotId: "P1"));
            }

            IsAutomationPermanentlyUnlocked = automationUnlocked;
            TotalRetailUnitsSold = Math.Max(0, retailUnits);
            TotalRetailRevenue = Math.Max(0, retailRevenue);
        }
    }
}
