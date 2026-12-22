using System;
using System.Collections.Generic;
using FactoryTycoon.Core;
using FactoryTycoon.Simulation;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Coordinates the live Phase 2 gameplay loop in Gameplay.unity:
    /// Loads data-driven SimulationCatalogAsset & EconomyBalanceProfile, shares CompanyFinances with GridSystemView,
    /// drives ProductionEngine & PeriodFinanceLedger on SimulationClock ticks, and exposes clean actions for UI.
    /// </summary>
    public sealed class FactorySessionController : MonoBehaviour
    {
        [Header("Data Assets (Read-Only)")]
        [SerializeField] private SimulationCatalogAsset _catalogAsset;

        [Header("Scene References")]
        [SerializeField] private TimeController _timeController;
        [SerializeField] private GridSystemView _gridSystemView;

        public event Action OnSessionStateChanged;
        public event Action<string> OnNotification;
        public event Action<PeriodSettlementResult> OnPeriodSettled;

        public SimulationCatalog Catalog { get; private set; }
        public EconomyBalanceConfig Balance { get; private set; }
        public CompanyFinances Finances { get; private set; }
        public WarehouseInventory RawWarehouse { get; private set; }
        public WarehouseInventory ShippingWarehouse { get; private set; }
        public ProductionEngine Production { get; private set; }
        public ContractManager Contracts { get; private set; }
        public PeriodFinanceLedger Ledger { get; private set; }

        public string CompanyName { get; private set; } = "Karo Sanayi A.Ş.";
        public SectorType ActiveSector { get; private set; } = SectorType.HomeAppliances;
        public bool IsSessionStarted { get; private set; }

        public int Prestige { get; private set; }
        public int Happiness { get; private set; } = 80;
        public int TotalStaffCount { get; private set; } = 1; // Starts with 1 HR
        public int OperatorStaffCount { get; private set; }
        public int EstimatedPeriodPayroll { get; private set; } = 1_800; // 1 HR = $1,800
        public PeriodSettlementResult? LastPeriodResult { get; private set; }

        public ContractInquiry CurrentInquiry { get; private set; }
        private readonly Dictionary<string, string> _contractToOrderId = new Dictionary<string, string>();
        private int _nextMachineNumber = 1;
        private int _nextOrderNumber = 1;
        private int _nextInquiryNumber = 1;
        private bool _starterInquirySpawned;

        public string ActiveStarterProductId =>
            ActiveSector == SectorType.Furniture ? SimulationCatalog.ProductTable : SimulationCatalog.ProductKettle;

        public int MachineSlotCapacity => CountCompleted("production") * 2;
        public bool HasProductionReady => HasCompleted("production");
        public bool HasRawWarehouseReady => HasCompleted("raw_warehouse");
        public bool HasShippingWarehouseReady => HasCompleted("shipping_warehouse");
        public bool HasAdminOfficeReady => HasCompleted("admin_office");
        public bool AllFourStartersReady => HasProductionReady && HasRawWarehouseReady && HasShippingWarehouseReady && HasAdminOfficeReady;

        private void Awake()
        {
            if (!_timeController) _timeController = FindAnyObjectByType<TimeController>();
            if (!_gridSystemView) _gridSystemView = FindAnyObjectByType<GridSystemView>();

            Balance = _catalogAsset != null ? _catalogAsset.BuildBalanceConfig() : EconomyBalanceConfig.CreateDefault();
            Catalog = _catalogAsset != null ? _catalogAsset.BuildRuntimeCatalog() : SimulationCatalog.CreateDefaultStarterCatalog();

            Finances = new CompanyFinances(Balance.StartingCash);
            RawWarehouse = new WarehouseInventory(Balance.RawWarehouseBaseCapacity);
            ShippingWarehouse = new WarehouseInventory(Balance.ShippingWarehouseBaseCapacity);
            Production = new ProductionEngine(Catalog, RawWarehouse, ShippingWarehouse, randomSeed: 2026, useDeterministicExpectedDefects: false, balance: Balance);
            Contracts = new ContractManager(Catalog, Balance);
            Ledger = new PeriodFinanceLedger(Balance);

            if (_gridSystemView != null)
            {
                _gridSystemView.BindExternalFinances(Finances);
            }
        }

        private void OnEnable()
        {
            if (_timeController != null)
            {
                var clock = _timeController.Clock;
                clock.OnSimulationTick += HandleSimulationTick;
                clock.OnWorkHourPassed += HandleWorkHourPassed;
                clock.OnPeriodPassed += HandlePeriodPassed;
            }

            if (_gridSystemView != null && _gridSystemView.Construction != null)
            {
                _gridSystemView.Construction.OnCompleted += HandleBuildingCompleted;
            }

            RawWarehouse.OnInventoryChanged += NotifyChanged;
            ShippingWarehouse.OnInventoryChanged += NotifyChanged;
            Finances.OnCashChanged += HandleCashChanged;
            Production.OnUnitProduced += HandleUnitProduced;
            Production.OnOrderCompleted += HandleOrderCompleted;
        }

        private void OnDisable()
        {
            if (_timeController != null)
            {
                var clock = _timeController.Clock;
                clock.OnSimulationTick -= HandleSimulationTick;
                clock.OnWorkHourPassed -= HandleWorkHourPassed;
                clock.OnPeriodPassed -= HandlePeriodPassed;
            }

            if (_gridSystemView != null && _gridSystemView.Construction != null)
            {
                _gridSystemView.Construction.OnCompleted -= HandleBuildingCompleted;
            }

            RawWarehouse.OnInventoryChanged -= NotifyChanged;
            ShippingWarehouse.OnInventoryChanged -= NotifyChanged;
            Finances.OnCashChanged -= HandleCashChanged;
            Production.OnUnitProduced -= HandleUnitProduced;
            Production.OnOrderCompleted -= HandleOrderCompleted;
        }

        public void StartNewSession(string companyName, SectorType sector)
        {
            CompanyName = string.IsNullOrWhiteSpace(companyName) ? "Karo Sanayi A.Ş." : companyName.Trim();
            ActiveSector = sector;
            IsSessionStarted = true;
            NotifyChanged();
            OnNotification?.Invoke($"{CompanyName} kuruldu! İlk olarak 4 zorunlu binayı 4×4 arsaya yerleştir.");
        }

        public bool TryHireStarterCrew()
        {
            if (!HasAdminOfficeReady)
            {
                OnNotification?.Invoke("Ekip işe almak için önce İdari Ofis inşaatı tamamlanmalı.");
                return false;
            }

            if (TotalStaffCount >= 8)
            {
                OnNotification?.Invoke("8 kişilik başlangıç kadrosu zaten kurulu.");
                return false;
            }

            TotalStaffCount = 8;
            OperatorStaffCount = 2;
            EstimatedPeriodPayroll = Balance.DefaultStarterPayroll;
            DistributeOperatorsAcrossMachines();
            NotifyChanged();
            OnNotification?.Invoke($"8 kişilik başlangıç kadrosu işe alındı ({Balance.DefaultStarterPayroll:N0} $/dönem).");
            return true;
        }

        public bool TryHireOperator()
        {
            if (!HasAdminOfficeReady)
            {
                OnNotification?.Invoke("Operatör işe almak için önce İdari Ofis tamamlanmalı.");
                return false;
            }

            TotalStaffCount++;
            OperatorStaffCount++;
            EstimatedPeriodPayroll += 1_200;
            DistributeOperatorsAcrossMachines();
            NotifyChanged();
            OnNotification?.Invoke($"Yeni üretim operatörü işe alındı (Toplam operatör: {OperatorStaffCount}).");
            return true;
        }

        public bool TryBuyMachine(MachineTier tier)
        {
            if (!HasProductionReady)
            {
                OnNotification?.Invoke("Makine almak için önce Üretim Binası tamamlanmalı.");
                return false;
            }

            if (Production.Machines.Count >= MachineSlotCapacity)
            {
                OnNotification?.Invoke($"Makine kapasitesi dolu ({Production.Machines.Count}/{MachineSlotCapacity}).");
                return false;
            }

            string specId = GetStarterMachineSpecId(tier);
            if (!Catalog.Machines.TryGetValue(specId, out var spec))
            {
                return false;
            }

            if (!Finances.TrySpend(spec.PurchaseCost, $"BuyMachine:{spec.Id}"))
            {
                OnNotification?.Invoke($"Yetersiz nakit ({spec.PurchaseCost:N0} $ gerekli).");
                return false;
            }

            Production.AddMachine($"m_{_nextMachineNumber++:D3}", spec.Id);
            DistributeOperatorsAcrossMachines();
            NotifyChanged();

            if (Finances.Cash < Balance.RecommendedMachineReserve)
            {
                OnNotification?.Invoke($"{spec.DisplayName} alındı! Uyarı: Nakit önerilen {Balance.RecommendedMachineReserve:N0} $ rezervin altında.");
            }
            else
            {
                OnNotification?.Invoke($"{spec.DisplayName} kuruldu ({spec.DailyOutputAtFullStaff} adet/gün).");
            }
            return true;
        }

        public bool TryBuyPartsForUnits(int unitCount)
        {
            if (!HasRawWarehouseReady)
            {
                OnNotification?.Invoke("Parça almak için önce Parça Deposu tamamlanmalı.");
                return false;
            }

            if (unitCount <= 0 || !Catalog.Products.TryGetValue(ActiveStarterProductId, out var product))
            {
                return false;
            }

            int totalVolume = 0;
            int totalCost = 0;
            for (int i = 0; i < product.Ingredients.Count; i++)
            {
                var ing = product.Ingredients[i];
                var part = Catalog.Parts[ing.PartId];
                totalVolume += ing.Quantity * unitCount * part.VolumePerUnit;
                totalCost += ing.Quantity * unitCount * part.BaseUnitCost;
            }

            if (!RawWarehouse.CanAdd(totalVolume, 1))
            {
                OnNotification?.Invoke($"Parça deposunda yeterli alan yok ({totalVolume} birim gerekli, boş: {RawWarehouse.FreeVolume}).");
                return false;
            }

            if (!Finances.TrySpend(totalCost, $"BuyParts:{unitCount}x{product.Id}"))
            {
                OnNotification?.Invoke($"Yetersiz nakit ({totalCost:N0} $ gerekli).");
                return false;
            }

            for (int i = 0; i < product.Ingredients.Count; i++)
            {
                var ing = product.Ingredients[i];
                var part = Catalog.Parts[ing.PartId];
                RawWarehouse.TryAdd(part.Id, ing.Quantity * unitCount, part.VolumePerUnit, part.DefaultQuality, part.BaseUnitCost);
            }

            Ledger.RecordPartsPurchase(totalCost);
            NotifyChanged();
            OnNotification?.Invoke($"{unitCount} adet {product.DisplayName} için parça alındı (-{totalCost:N0} $).");
            return true;
        }

        public bool TryCreateStockOrder(int quantity)
        {
            if (Production.Machines.Count == 0)
            {
                OnNotification?.Invoke("Stoğa üretim için önce bir makine satın alınmalı.");
                return false;
            }

            string orderId = $"stk_{_nextOrderNumber++:D4}";
            Production.EnqueueStockOrder(orderId, ActiveStarterProductId, quantity);
            NotifyChanged();

            int fixedWarning = EstimatedPeriodPayroll + Balance.BaseOtherFixedExpenses;
            if (Finances.Cash < fixedWarning)
            {
                OnNotification?.Invoke($"Stok emri eklendi ({quantity} adet). Uyarı: Nakit 1 dönemlik sabit giderin ({fixedWarning:N0} $) altında!");
            }
            else
            {
                OnNotification?.Invoke($"{quantity} adet stok üretim emri kuyruğa eklendi.");
            }
            return true;
        }

        public ContractInquiry RequestNewCustomerInquiry()
        {
            if (!HasAdminOfficeReady)
            {
                OnNotification?.Invoke("Müşteri bulmak için önce İdari Ofis tamamlanmalı.");
                return null;
            }

            if (!_starterInquirySpawned)
            {
                _starterInquirySpawned = true;
                CurrentInquiry = Contracts.CreateStarterOnboardingInquiry(ActiveSector);
                NotifyChanged();
                OnNotification?.Invoke($"İlk müşteri talebi geldi: {CurrentInquiry.Quantity} adet {Catalog.Products[CurrentInquiry.ProductId].DisplayName}!");
                return CurrentInquiry;
            }

            var product = Catalog.Products[ActiveStarterProductId];
            bool isFurniture = ActiveSector == SectorType.Furniture;
            int qty = isFurniture ? 60 + (_nextInquiryNumber % 3) * 20 : 120 + (_nextInquiryNumber % 3) * 40;
            int deadline = 7 + (_nextInquiryNumber % 2) * 3;
            int maxPrice = product.ReferenceSellPrice;

            CurrentInquiry = new ContractInquiry(
                $"inq_{_nextInquiryNumber++:D4}",
                isFurniture ? "Ege Konsept Mobilya" : "Bosphorus Ev Teknolojileri",
                product.Id,
                qty,
                minQuality: 65,
                deadlineDays: deadline,
                maxAcceptableUnitPrice: maxPrice,
                patience: 3);

            NotifyChanged();
            OnNotification?.Invoke($"Yeni müşteri talebi: {CurrentInquiry.CustomerName} ({qty} adet).");
            return CurrentInquiry;
        }

        public NegotiationOutcome TrySubmitInquiryOffer(int marginPercent)
        {
            if (CurrentInquiry == null || CurrentInquiry.IsClosed)
            {
                return NegotiationOutcome.CustomerWalkedAway;
            }

            int unitCost = EstimateFullUnitCost(CurrentInquiry.ProductId);
            int proposedPrice = (int)Math.Round(unitCost * (1.0 + marginPercent / 100.0));
            int currentDay = _timeController != null ? _timeController.Clock.CurrentDate.TotalDaysElapsed : 0;

            var outcome = Contracts.NegotiateOffer(CurrentInquiry, proposedPrice, salesNegotiationSkill: 65, currentDay, out var signed);
            if (outcome == NegotiationOutcome.Accepted && signed != null)
            {
                string orderId = $"ord_{_nextOrderNumber++:D4}";
                Production.EnqueueContractOrder(orderId, signed.ContractId, signed.ProductId, signed.Quantity, signed.ProductLevel, signed.MinQuality);
                _contractToOrderId[signed.ContractId] = orderId;
                CurrentInquiry = null;
                OnNotification?.Invoke($"Sözleşme imzalandı! {signed.Quantity} adet × {signed.UnitSellPrice} $ = {signed.TotalRevenue:N0} $");
            }
            else if (outcome == NegotiationOutcome.RejectedRetry)
            {
                OnNotification?.Invoke($"Teklif ({proposedPrice} $) yüksek bulundu! Kalan sabır: {CurrentInquiry.RemainingPatience}");
            }
            else
            {
                OnNotification?.Invoke("Müşteri pazarlıktan çekildi. Yeni müşteri arayabilirsin.");
                CurrentInquiry = null;
            }

            NotifyChanged();
            return outcome;
        }

        public bool TryDeliverContract(string contractId)
        {
            ActiveContract target = null;
            for (int i = 0; i < Contracts.ActiveContracts.Count; i++)
            {
                if (Contracts.ActiveContracts[i].ContractId == contractId)
                {
                    target = Contracts.ActiveContracts[i];
                    break;
                }
            }

            if (target == null || target.IsDelivered || !_contractToOrderId.TryGetValue(contractId, out string orderId))
            {
                return false;
            }

            int currentDay = _timeController != null ? _timeController.Clock.CurrentDate.TotalDaysElapsed : 0;
            bool delivered = Contracts.TryDeliverContract(target, orderId, ShippingWarehouse, Finances, Ledger, currentDay, out int net);
            if (delivered)
            {
                Prestige = Mathf.Clamp(Prestige + 5, 0, 100);
                NotifyChanged();
                OnNotification?.Invoke($"Teslimat tamamlandı! Net tahsilat: +{net:N0} $ · Prestij +5");
            }
            else
            {
                OnNotification?.Invoke("Teslimat için üretim henüz tamamlanmadı.");
            }
            return delivered;
        }

        public bool TryGetOrderForContract(string contractId, out ProductionOrder order)
        {
            order = null;
            if (!_contractToOrderId.TryGetValue(contractId, out string orderId)) return false;
            for (int i = 0; i < Production.Orders.Count; i++)
            {
                if (Production.Orders[i].OrderId == orderId)
                {
                    order = Production.Orders[i];
                    return true;
                }
            }
            return false;
        }

        public int EstimateFullUnitCost(string productId)
        {
            if (!Catalog.Products.TryGetValue(productId, out var product)) return 50;
            int parts = product.CalculateBasePartsCost(Catalog.Parts);
            int shipping = product.ShippingCostPerUnit;
            int estOverhead = product.VolumePerUnit * 22; // Approx electricity + fixed overhead share
            return parts + shipping + estOverhead;
        }

        public string GetStarterMachineSpecId(MachineTier tier)
        {
            string prefix = ActiveSector == SectorType.Furniture ? "mach_table" : "mach_kettle";
            return tier switch
            {
                MachineTier.Economic => $"{prefix}_eco",
                MachineTier.Advanced => $"{prefix}_adv",
                _ => $"{prefix}_std"
            };
        }

        private void DistributeOperatorsAcrossMachines()
        {
            int remaining = OperatorStaffCount;
            double moraleMult = Happiness >= 90 ? 1.10 : Happiness >= 75 ? 1.05 : Happiness >= 60 ? 1.0 : 0.95;
            for (int i = 0; i < Production.Machines.Count; i++)
            {
                var m = Production.Machines[i];
                int assign = Math.Min(remaining, m.Spec.RequiredOperators);
                m.SetStaffing(assign, averageOperatorQuality: 75, efficiencyMultiplier: moraleMult);
                remaining -= assign;
            }
        }

        private bool HasCompleted(string defId) => _gridSystemView != null && _gridSystemView.HasCompletedBuilding(defId);
        private int CountCompleted(string defId) => _gridSystemView != null ? _gridSystemView.CountCompletedBuildings(defId) : 0;

        private void HandleSimulationTick(CalendarDate date, bool isWorkTick)
        {
            Production.AdvanceTick(isWorkTick);
        }

        private void HandleWorkHourPassed(CalendarDate date)
        {
            int elec = Production.SettleWorkHourElectricity(Finances);
            if (elec > 0)
            {
                Ledger.RecordElectricity(elec);
            }
            NotifyChanged();
        }

        private void HandlePeriodPassed(CalendarDate date)
        {
            var result = Ledger.SettlePeriodEnd(Finances, EstimatedPeriodPayroll, Balance.BaseOtherFixedExpenses);
            LastPeriodResult = result;
            OnPeriodSettled?.Invoke(result);
            OnNotification?.Invoke($"Dönem kapandı! Net Kâr: {result.NetProfit:N0} $ (Vergi: {result.TaxPaid:N0} $)");

            if (Finances.IsNegative && _timeController != null)
            {
                _timeController.Clock.RequestCriticalPause("cash_negative");
                OnNotification?.Invoke("KRİTİK: Nakit eksiye düştü! Oyun duraklatıldı.");
            }

            NotifyChanged();
        }

        private void HandleBuildingCompleted(ConstructionRecord record)
        {
            if (AllFourStartersReady && !_starterInquirySpawned)
            {
                RequestNewCustomerInquiry();
            }
            else
            {
                NotifyChanged();
            }
        }

        private void HandleCashChanged(int newBalance, int delta, string reason)
        {
            if (newBalance >= 0 && _timeController != null)
            {
                _timeController.Clock.ClearCriticalAlert("cash_negative");
            }
            NotifyChanged();
        }

        private void HandleUnitProduced(ProductionOrder order, int quality, bool isDefective) => NotifyChanged();

        private void HandleOrderCompleted(ProductionOrder order)
        {
            var prod = Catalog.Products[order.ProductId];
            OnNotification?.Invoke($"{order.TargetGoodQuantity} adet {prod.DisplayName} üretimi tamamlandı! Teslim edebilirsin.");
            NotifyChanged();
        }

        private void NotifyChanged() => OnSessionStateChanged?.Invoke();
    }
}
