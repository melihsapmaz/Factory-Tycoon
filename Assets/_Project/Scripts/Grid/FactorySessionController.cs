using System;
using System.Collections.Generic;
using FactoryTycoon.Core;
using FactoryTycoon.Simulation;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Coordinates the live Phase 2 & Phase 3 gameplay loop in Gameplay.unity:
    /// Loads data-driven SimulationCatalogAsset, EconomyBalanceProfile & HrAndResearchBalanceProfile,
    /// drives ProductionEngine, HrSystem, ResearchSystem, ContractManager & PeriodFinanceLedger
    /// deterministically on SimulationClock events, and exposes clean actions for the UI layer.
    /// </summary>
    public sealed class FactorySessionController : MonoBehaviour
    {
        private static readonly string[] AppliancesRndQueue = { "prod_oven", "prod_microwave", "prod_fridge", "prod_dishwasher", "prod_washer", "prod_ac" };
        private static readonly string[] FurnitureRndQueue = { "prod_wardrobe", "prod_bed", "prod_sofa", "prod_bookshelf" };

        [Header("Data Assets (Read-Only)")]
        [SerializeField] private SimulationCatalogAsset _catalogAsset;
        [SerializeField] private HrAndResearchBalanceProfile _hrBalanceProfile;

        [Header("Scene References")]
        [SerializeField] private TimeController _timeController;
        [SerializeField] private GridSystemView _gridSystemView;

        public event Action OnSessionStateChanged;
        public event Action<string> OnNotification;
        public event Action<PeriodSettlementResult> OnPeriodSettled;

        public SimulationCatalog Catalog { get; private set; }
        public EconomyBalanceConfig Balance { get; private set; }
        public HrAndResearchBalanceConfig HrBalance { get; private set; }
        public CompanyFinances Finances { get; private set; }
        public WarehouseInventory RawWarehouse { get; private set; }
        public WarehouseInventory ShippingWarehouse { get; private set; }
        public ProductionEngine Production { get; private set; }
        public ContractManager Contracts { get; private set; }
        public PeriodFinanceLedger Ledger { get; private set; }
        public HrSystem Hr { get; private set; }
        public ResearchSystem Research { get; private set; }

        public string CompanyName { get; private set; } = "Karo Sanayi A.Ş.";
        public SectorType ActiveSector { get; private set; } = SectorType.HomeAppliances;
        public bool IsSessionStarted { get; private set; }

        public int Prestige { get; private set; }
        public int Happiness => Hr != null ? Hr.GetAverageHappiness() : 80;
        public int TotalStaffCount => Hr != null ? Hr.Employees.Count : 1;
        public int OperatorStaffCount => Hr != null ? Hr.CountByRole(StaffRole.ProductionOperator) : 0;
        public int EstimatedPeriodPayroll => Hr != null ? Hr.GetTotalPeriodPayroll() : 1_800;
        public int EstimatedPeriodServicesCost => Hr != null ? Hr.CalculatePeriodServicesCost() : 0;
        public PeriodSettlementResult? LastPeriodResult { get; private set; }
        public bool HasExpandedParcel { get; private set; }

        public ContractInquiry CurrentInquiry { get; private set; }
        public StaffRole SelectedScoutRole { get; private set; } = StaffRole.ProductionOperator;

        private readonly Dictionary<string, string> _contractToOrderId = new Dictionary<string, string>();
        private readonly Dictionary<string, double> _workedHoursThisPeriod = new Dictionary<string, double>();
        private int _nextMachineNumber = 1;
        private int _nextOrderNumber = 1;
        private int _nextInquiryNumber = 1;
        private int _parcelExpansionIndex;
        private bool _starterInquirySpawned;

        public string ActiveStarterProductId =>
            ActiveSector == SectorType.Furniture ? SimulationCatalog.ProductTable : SimulationCatalog.ProductKettle;

        public int MachineSlotCapacity => CountCompleted("production") * 2;
        public int ActiveRndLabCount => CountCompleted("rnd_lab");
        public int ActiveProductLabCount => CountCompleted("product_lab");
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
            HrBalance = _hrBalanceProfile != null ? _hrBalanceProfile.ToConfig() : HrAndResearchBalanceConfig.CreateDefault();

            Finances = new CompanyFinances(Balance.StartingCash);
            RawWarehouse = new WarehouseInventory(Balance.RawWarehouseBaseCapacity);
            ShippingWarehouse = new WarehouseInventory(Balance.ShippingWarehouseBaseCapacity);
            Production = new ProductionEngine(Catalog, RawWarehouse, ShippingWarehouse, randomSeed: 2026, useDeterministicExpectedDefects: false, balance: Balance);
            Contracts = new ContractManager(Catalog, Balance);
            Ledger = new PeriodFinanceLedger(Balance);
            Hr = new HrSystem(HrBalance, randomSeed: 2026);
            Research = new ResearchSystem(HrBalance);

            // Start with 1 HR staff per GDD v0.4
            Hr.CreateAndHireStarterHr();
            Hr.RefreshCandidatePool(SelectedScoutRole, GetEffectiveHrScoutingSkill(), count: 3);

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
                clock.OnDayPassed += HandleDayPassed;
                clock.OnPeriodPassed += HandlePeriodPassed;
                clock.OnYearPassed += HandleYearPassed;
            }

            if (_gridSystemView != null)
            {
                _gridSystemView.Construction.OnCompleted += HandleBuildingCompleted;
            }

            RawWarehouse.OnInventoryChanged += NotifyChanged;
            ShippingWarehouse.OnInventoryChanged += NotifyChanged;
            Finances.OnCashChanged += HandleCashChanged;
            Production.OnUnitProduced += HandleUnitProduced;
            Production.OnOrderCompleted += HandleOrderCompleted;

            Hr.OnEmployeeHired += _ => { SyncHrEffectsToSystems(); NotifyChanged(); };
            Hr.OnEmployeeDeparted += HandleEmployeeDeparted;
            Hr.OnRetirementAlert += HandleRetirementAlert;
            Hr.OnEmergencyHrCandidateReady += _ => OnNotification?.Invoke("İK ayrıldı! Ücretsiz acil İK adayı hazır.");
            Hr.OnAnnualInflationApplied += HandleAnnualInflation;

            Research.OnProductUnlocked += HandleProductUnlocked;
            Research.OnProductLevelUpgraded += HandleProductUpgraded;
        }

        private void OnDisable()
        {
            if (_timeController != null)
            {
                var clock = _timeController.Clock;
                clock.OnSimulationTick -= HandleSimulationTick;
                clock.OnWorkHourPassed -= HandleWorkHourPassed;
                clock.OnDayPassed -= HandleDayPassed;
                clock.OnPeriodPassed -= HandlePeriodPassed;
                clock.OnYearPassed -= HandleYearPassed;
            }

            if (_gridSystemView != null)
            {
                _gridSystemView.Construction.OnCompleted -= HandleBuildingCompleted;
            }

            RawWarehouse.OnInventoryChanged -= NotifyChanged;
            ShippingWarehouse.OnInventoryChanged -= NotifyChanged;
            Finances.OnCashChanged -= HandleCashChanged;
            Production.OnUnitProduced -= HandleUnitProduced;
            Production.OnOrderCompleted -= HandleOrderCompleted;

            Hr.OnEmployeeDeparted -= HandleEmployeeDeparted;
            Hr.OnRetirementAlert -= HandleRetirementAlert;
            Hr.OnAnnualInflationApplied -= HandleAnnualInflation;
            Research.OnProductUnlocked -= HandleProductUnlocked;
            Research.OnProductLevelUpgraded -= HandleProductUpgraded;
        }

        public void StartNewSession(string companyName, SectorType sector)
        {
            CompanyName = string.IsNullOrWhiteSpace(companyName) ? "Karo Sanayi A.Ş." : companyName.Trim();
            ActiveSector = sector;
            IsSessionStarted = true;
            NotifyChanged();
            OnNotification?.Invoke($"{CompanyName} kuruldu! İlk olarak 4 zorunlu binayı 4×4 arsaya yerleştir.");
        }

        // ==================== HR ACTIONS ====================

        public bool TryHireStarterCrew()
        {
            if (!HasAdminOfficeReady)
            {
                OnNotification?.Invoke("Ekip işe almak için önce İdari Ofis inşaatı tamamlanmalı.");
                return false;
            }

            if (Hr.Employees.Count >= 8)
            {
                OnNotification?.Invoke("8 kişilik başlangıç kadrosu zaten kurulu.");
                return false;
            }

            var starterRoles = new (StaffRole role, string name, int age, int salary)[]
            {
                (StaffRole.Accounting, "Murat Yılmaz", 34, 1_600),
                (StaffRole.Purchasing, "Burak Demir", 31, 1_500),
                (StaffRole.SalesMarketing, "Zeynep Kaya", 29, 1_700),
                (StaffRole.RawWarehouse, "Ahmet Çelik", 27, 1_100),
                (StaffRole.ShippingWarehouse, "Mehmet Koç", 28, 1_100),
                (StaffRole.ProductionOperator, "Emre Arslan", 25, 1_200),
                (StaffRole.ProductionOperator, "Can Öztürk", 26, 1_200)
            };

            for (int i = 0; i < starterRoles.Length; i++)
            {
                var r = starterRoles[i];
                var stats = new EmployeeRadarStats(72, 76, 74, 72, 70, 70);
                Hr.HireEmployee(new Employee($"emp_starter_{i + 2}", r.name, r.role, r.age, r.salary, stats));
            }

            SyncHrEffectsToSystems();
            NotifyChanged();
            OnNotification?.Invoke($"8 kişilik başlangıç kadrosu kuruldu ({Hr.GetTotalPeriodPayroll():N0} $/dönem).");
            return true;
        }

        public bool TryHireOperator()
        {
            if (!HasAdminOfficeReady)
            {
                OnNotification?.Invoke("Operatör işe almak için önce İdari Ofis tamamlanmalı.");
                return false;
            }

            ScoutCandidates(StaffRole.ProductionOperator);
            if (Hr.CandidatePool.Count > 0)
            {
                return TryHireCandidate(0);
            }
            return false;
        }

        public void ScoutCandidates(StaffRole role)
        {
            SelectedScoutRole = role;
            Hr.RefreshCandidatePool(role, GetEffectiveHrScoutingSkill(), count: 3);
            NotifyChanged();
        }

        public bool TryHireCandidate(int index)
        {
            if (!HasAdminOfficeReady && !Hr.IsEmergencyHrOfferActive)
            {
                OnNotification?.Invoke("Yeni personel işe almak için önce İdari Ofis tamamlanmalı.");
                return false;
            }

            if (index < 0 || index >= Hr.CandidatePool.Count) return false;
            var cand = Hr.CandidatePool[index];
            Hr.HireEmployee(cand);
            SyncHrEffectsToSystems();
            NotifyChanged();
            OnNotification?.Invoke($"{cand.FullName} işe alındı ({cand.PeriodSalary:N0} $/dönem).");
            return true;
        }

        public void ToggleService(BusinessServiceType service)
        {
            bool next = !Hr.IsServiceActive(service);
            Hr.SetServiceActive(service, next);
            NotifyChanged();
            OnNotification?.Invoke($"{GetServiceDisplayNameTr(service)} {(next ? "açıldı" : "kapatıldı")}.");
        }

        public int ApplyAnnualRaiseToAll(double raisePercent)
        {
            int year = _timeController != null ? _timeController.Clock.CurrentDate.Year : 1;
            int updated = 0;
            for (int i = 0; i < Hr.Employees.Count; i++)
            {
                if (Hr.TryGiveAnnualRaise(Hr.Employees[i].Id, year, raisePercent))
                {
                    updated++;
                }
            }

            NotifyChanged();
            if (updated > 0)
            {
                double capped = Math.Min(raisePercent, HrBalance.MaxAnnualRaisePercent);
                OnNotification?.Invoke($"Yıl {year} için {updated} çalışana %{capped:0.#} yıllık zam uygulandı.");
            }
            else
            {
                OnNotification?.Invoke($"Yıl {year} zamları zaten uygulanmış (yılda 1 kez, maks. %{HrBalance.MaxAnnualRaisePercent:0.#}).");
            }
            return updated;
        }

        public bool TryFireEmployee(string employeeId)
        {
            if (string.IsNullOrEmpty(employeeId)) return false;
            Employee target = null;
            for (int i = 0; i < Hr.Employees.Count; i++)
            {
                if (Hr.Employees[i].Id == employeeId)
                {
                    target = Hr.Employees[i];
                    break;
                }
            }
            if (target == null) return false;

            string name = target.FullName;
            if (!Hr.TryFireEmployee(employeeId, Finances, out int severancePaid))
            {
                return false;
            }

            SyncHrEffectsToSystems();
            NotifyChanged();
            string sevText = severancePaid > 0 ? $" (Kıdem tazminatı: -{severancePaid:N0} $)" : " (Kıdem tazminatı yok)";
            OnNotification?.Invoke($"{name} işten çıkarıldı.{sevText}");
            return true;
        }

        // ==================== PARCEL EXPANSION & RESEARCH ACTIONS ====================

        public bool TryBuyAdjacent2x4Parcel()
        {
            const int parcelPrice = 24_000;
            if (!Finances.TrySpend(parcelPrice, "BuyParcel:2x4"))
            {
                OnNotification?.Invoke($"Ek parsel için yetersiz nakit ({parcelPrice:N0} $ gerekli).");
                return false;
            }

            int startX = 4 + (_parcelExpansionIndex * 2);
            if (_gridSystemView != null && _gridSystemView.TryUnlockAdjacentParcel(new GridCoord(startX, 0), 2, 4))
            {
                _parcelExpansionIndex++;
                HasExpandedParcel = true;
                NotifyChanged();
                OnNotification?.Invoke($"Bitişik 2×4 ek parsel satın alındı (-{parcelPrice:N0} $)! Artık AR-GE/ÜR-GE binası kurabilirsin.");
                return true;
            }

            Finances.Credit(parcelPrice, "RefundParcel");
            return false;
        }

        public string GetNextAvailableRndProductId()
        {
            var queue = ActiveSector == SectorType.Furniture ? FurnitureRndQueue : AppliancesRndQueue;
            for (int i = 0; i < queue.Length; i++)
            {
                if (!Research.IsProductUnlocked(queue[i]) && !Research.IsProductBeingResearched(queue[i], ResearchKind.RndNewProduct))
                {
                    return queue[i];
                }
            }
            return null;
        }

        public bool TryStartNextRndProject()
        {
            if (ActiveRndLabCount <= 0)
            {
                OnNotification?.Invoke("AR-GE başlatmak için önce bir AR-GE Binası (2×2) kurmalısın.");
                return false;
            }

            string nextId = GetNextAvailableRndProductId();
            if (string.IsNullOrEmpty(nextId))
            {
                OnNotification?.Invoke("Bu sektördeki tüm AR-GE ürünleri keşfedildi veya araştırılıyor.");
                return false;
            }

            if (Research.TryStartRndProject(nextId, Finances, ActiveRndLabCount, out var proj))
            {
                NotifyChanged();
                OnNotification?.Invoke($"AR-GE başladı: {GetProductDisplayNameTr(nextId)} ({HrBalance.DefaultRndDurationDays} gün, -{HrBalance.DefaultRndProjectCost:N0} $).");
                return true;
            }

            OnNotification?.Invoke("AR-GE başlatılamadı (yetersiz nakit veya laboratuvar dolu).");
            return false;
        }

        public bool TryStartStarterProductUpgrade()
        {
            if (ActiveProductLabCount <= 0)
            {
                OnNotification?.Invoke("ÜR-GE başlatmak için önce bir ÜR-GE Binası (2×2) kurmalısın.");
                return false;
            }

            string prodId = ActiveStarterProductId;
            int curLvl = Research.GetProductLevel(prodId);
            if (curLvl >= HrBalance.MaxProductLevel)
            {
                OnNotification?.Invoke($"{GetProductDisplayNameTr(prodId)} zaten maksimum seviyede (Seviye {curLvl}).");
                return false;
            }

            if (Research.TryStartProductUpgrade(prodId, Finances, ActiveProductLabCount, out _))
            {
                NotifyChanged();
                OnNotification?.Invoke($"ÜR-GE başladı: {GetProductDisplayNameTr(prodId)} Seviye {curLvl + 1} ({HrBalance.DefaultProductUpgradeDurationDays} gün).");
                return true;
            }

            OnNotification?.Invoke("ÜR-GE başlatılamadı (yetersiz nakit veya laboratuvar dolu).");
            return false;
        }

        // ==================== PRODUCTION, SUPPLY & CONTRACT ACTIONS ====================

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
            if (!Catalog.Machines.TryGetValue(specId, out var spec)) return false;

            if (!Finances.TrySpend(spec.PurchaseCost, $"BuyMachine:{spec.Id}"))
            {
                OnNotification?.Invoke($"Yetersiz nakit ({spec.PurchaseCost:N0} $ gerekli).");
                return false;
            }

            Production.AddMachine($"m_{_nextMachineNumber++:D3}", spec.Id);
            SyncHrEffectsToSystems();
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

            if (unitCount <= 0 || !Catalog.Products.TryGetValue(ActiveStarterProductId, out var product)) return false;

            int totalVolume = 0;
            int totalCost = 0;
            for (int i = 0; i < product.Ingredients.Count; i++)
            {
                var ing = product.Ingredients[i];
                var part = Catalog.Parts[ing.PartId];
                totalVolume += ing.Quantity * unitCount * part.VolumePerUnit;
                totalCost += (int)Math.Round(ing.Quantity * unitCount * part.BaseUnitCost * Hr.AnnualPriceIndex);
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
                RawWarehouse.TryAdd(part.Id, ing.Quantity * unitCount, part.VolumePerUnit, part.DefaultQuality, part.BaseUnitCost * Hr.AnnualPriceIndex);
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
            int prodLevel = Math.Max(1, Research.GetProductLevel(ActiveStarterProductId));
            Production.EnqueueStockOrder(orderId, ActiveStarterProductId, quantity, prodLevel);
            NotifyChanged();

            int fixedWarning = EstimatedPeriodPayroll + Balance.BaseOtherFixedExpenses + EstimatedPeriodServicesCost;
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
            int prodLevel = Math.Max(1, Research.GetProductLevel(product.Id));
            // Each ÜR-GE level adds +12% reference value; annual inflation index also scales market prices
            int maxPrice = (int)Math.Round(product.ReferenceSellPrice * (1.0 + (prodLevel - 1) * 0.12) * Hr.AnnualPriceIndex);

            CurrentInquiry = new ContractInquiry(
                $"inq_{_nextInquiryNumber++:D4}",
                isFurniture ? "Ege Konsept Mobilya" : "Bosphorus Ev Teknolojileri",
                product.Id,
                qty,
                minQuality: 65,
                deadlineDays: deadline,
                maxAcceptableUnitPrice: maxPrice,
                patience: 3,
                productLevel: prodLevel);

            NotifyChanged();
            OnNotification?.Invoke($"Yeni müşteri talebi: {CurrentInquiry.CustomerName} ({qty} adet, Sv.{prodLevel}).");
            return CurrentInquiry;
        }

        public NegotiationOutcome TrySubmitInquiryOffer(int marginPercent)
        {
            if (CurrentInquiry == null || CurrentInquiry.IsClosed) return NegotiationOutcome.CustomerWalkedAway;

            int unitCost = EstimateFullUnitCost(CurrentInquiry.ProductId);
            int proposedPrice = (int)Math.Round(unitCost * (1.0 + marginPercent / 100.0));
            int currentDay = _timeController != null ? _timeController.Clock.CurrentDate.TotalDaysElapsed : 0;
            int salesSkill = GetEffectiveSalesNegotiationSkill();

            var outcome = Contracts.NegotiateOffer(CurrentInquiry, proposedPrice, salesSkill, currentDay, out var signed);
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
                if (Contracts.ActiveContracts[i].ContractId == contractId) { target = Contracts.ActiveContracts[i]; break; }
            }

            if (target == null || target.IsDelivered || !_contractToOrderId.TryGetValue(contractId, out string orderId)) return false;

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
                if (Production.Orders[i].OrderId == orderId) { order = Production.Orders[i]; return true; }
            }
            return false;
        }

        public int EstimateFullUnitCost(string productId)
        {
            if (!Catalog.Products.TryGetValue(productId, out var product)) return 50;
            int parts = (int)Math.Round(product.CalculateBasePartsCost(Catalog.Parts) * Hr.AnnualPriceIndex);
            int shipping = (int)Math.Round(product.ShippingCostPerUnit * Hr.AnnualPriceIndex);
            int estOverhead = product.VolumePerUnit * 22;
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

        // ==================== HR -> SYSTEMS SYNCHRONIZATION ====================

        private void SyncHrEffectsToSystems()
        {
            // 1. Operators -> Machines (real quality + morale efficiency)
            var operators = new List<Employee>();
            int rawSpaceBonus = 0;
            int shipSpaceBonus = 0;

            for (int i = 0; i < Hr.Employees.Count; i++)
            {
                var emp = Hr.Employees[i];
                if (emp.Role == StaffRole.ProductionOperator) operators.Add(emp);
                else if (emp.Role == StaffRole.RawWarehouse) rawSpaceBonus += emp.Stats.PrimarySkill;
                else if (emp.Role == StaffRole.ShippingWarehouse) shipSpaceBonus += emp.Stats.PrimarySkill / 2;
            }

            RawWarehouse.SetBonusCapacity(rawSpaceBonus);
            ShippingWarehouse.SetBonusCapacity(shipSpaceBonus);

            int opIdx = 0;
            for (int i = 0; i < Production.Machines.Count; i++)
            {
                var m = Production.Machines[i];
                int assign = Math.Min(operators.Count - opIdx, m.Spec.RequiredOperators);
                if (assign <= 0)
                {
                    m.SetStaffing(0, 50, 1.0);
                    continue;
                }

                int qSum = 0;
                double effSum = 0.0;
                for (int k = 0; k < assign; k++)
                {
                    var op = operators[opIdx++];
                    qSum += op.Stats.PrimarySkill;
                    effSum += op.EfficiencyMultiplier;
                }

                m.SetStaffing(assign, qSum / assign, effSum / assign);
            }
        }

        private int GetEffectiveHrScoutingSkill()
        {
            int best = 50;
            for (int i = 0; i < Hr.Employees.Count; i++)
            {
                if (Hr.Employees[i].Role == StaffRole.Hr)
                {
                    best = Math.Max(best, Hr.Employees[i].Stats.PrimarySkill + Hr.GetTeamworkBonus(Hr.Employees[i]));
                }
            }
            return Math.Clamp(best, 1, 100);
        }

        private int GetEffectiveSalesNegotiationSkill()
        {
            int best = 50;
            for (int i = 0; i < Hr.Employees.Count; i++)
            {
                if (Hr.Employees[i].Role == StaffRole.SalesMarketing)
                {
                    best = Math.Max(best, Hr.Employees[i].Stats.PrimarySkill + Hr.GetTeamworkBonus(Hr.Employees[i]));
                }
            }
            return Math.Clamp(best, 1, 100);
        }

        private bool HasCompleted(string defId) => _gridSystemView != null && _gridSystemView.HasCompletedBuilding(defId);
        private int CountCompleted(string defId) => _gridSystemView != null ? _gridSystemView.CountCompletedBuildings(defId) : 0;

        private void HandleSimulationTick(CalendarDate date, bool isWorkTick)
        {
            Production.AdvanceTick(isWorkTick);
            Research.AdvanceTick();
        }

        private void HandleWorkHourPassed(CalendarDate date)
        {
            int elec = Production.SettleWorkHourElectricity(Finances);
            if (elec > 0) Ledger.RecordElectricity(elec);

            // Track active worked hours for all working staff
            bool anyMachineRunning = false;
            for (int i = 0; i < Production.Machines.Count; i++)
            {
                if (Production.Machines[i].IsRunningLastTick) { anyMachineRunning = true; break; }
            }

            for (int i = 0; i < Hr.Employees.Count; i++)
            {
                var emp = Hr.Employees[i];
                if (emp.Role == StaffRole.ProductionOperator && !anyMachineRunning) continue;
                _workedHoursThisPeriod[emp.Id] = _workedHoursThisPeriod.TryGetValue(emp.Id, out double cur) ? cur + 1.0 : 1.0;
            }

            NotifyChanged();
        }

        private void HandleDayPassed(CalendarDate date)
        {
            bool isWeeklyCheck = date.TotalDaysElapsed > 0 && date.TotalDaysElapsed % SimulationClock.DaysPerWeek == 0;
            Hr.AdvanceCalendarDay(Finances, isWeeklyCheck);
            SyncHrEffectsToSystems();
            NotifyChanged();
        }

        private void HandlePeriodPassed(CalendarDate date)
        {
            Hr.ProcessPeriodGrowthAndMorale(_workedHoursThisPeriod);
            _workedHoursThisPeriod.Clear();
            SyncHrEffectsToSystems();

            int payroll = Hr.GetTotalPeriodPayroll();
            int otherFixed = Balance.BaseOtherFixedExpenses + Hr.CalculatePeriodServicesCost();
            double taxDiscount = Hr.GetAccountingTaxIncentiveDiscount(Balance.MaxTaxIncentiveDiscount);

            var result = Ledger.SettlePeriodEnd(Finances, payroll, otherFixed, taxDiscount);
            LastPeriodResult = result;
            OnPeriodSettled?.Invoke(result);
            OnNotification?.Invoke($"Dönem kapandı! Net Kâr: {result.NetProfit:N0} $ (Vergi: {result.TaxPaid:N0} $, Teşvik: -%{taxDiscount * 100:0})");

            if (Finances.IsNegative && _timeController != null)
            {
                _timeController.Clock.RequestCriticalPause("cash_negative");
                OnNotification?.Invoke("KRİTİK: Nakit eksiye düştü! Oyun duraklatıldı.");
            }

            NotifyChanged();
        }

        private void HandleYearPassed(CalendarDate date)
        {
            double rate = Hr.RollAnnualMarketInflation();
            OnNotification?.Invoke($"Yıl {date.Year} başladı! Piyasa artışı +%{rate * 100:0} (Fiyat Endeksi: {Hr.AnnualPriceIndex:0.00}x). İK'dan yıllık zam verebilirsin.");
            NotifyChanged();
        }

        private void HandleEmployeeDeparted(Employee emp, string reason)
        {
            SyncHrEffectsToSystems();
            string trReason = reason == "Retired" ? "emekli oldu" : reason == "Resigned" ? "istifa etti" : "işten çıkarıldı";
            OnNotification?.Invoke($"{emp.FullName} {trReason}.");
            NotifyChanged();
        }

        private void HandleRetirementAlert(Employee emp, int age)
        {
            OnNotification?.Invoke($"{emp.FullName} {age} yaşına girdi (Emeklilik uyarısı).");
        }

        private void HandleAnnualInflation(double rate, double index) => NotifyChanged();

        private void HandleProductUnlocked(string productId)
        {
            OnNotification?.Invoke($"AR-GE tamamlandı! Yeni ürün açıldı: {GetProductDisplayNameTr(productId)}");
            NotifyChanged();
        }

        private void HandleProductUpgraded(string productId, int level)
        {
            OnNotification?.Invoke($"ÜR-GE tamamlandı! {GetProductDisplayNameTr(productId)} artık Seviye {level}!");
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

        public static string GetStaffRoleDisplayNameTr(StaffRole role)
        {
            return role switch
            {
                StaffRole.Hr => "İK Uzmanı",
                StaffRole.Accounting => "Muhasebe",
                StaffRole.Purchasing => "Satın Alma",
                StaffRole.SalesMarketing => "Satış & Pazarlama",
                StaffRole.ProductionOperator => "Üretim Operatörü",
                StaffRole.RawWarehouse => "Parça Depo",
                StaffRole.ShippingWarehouse => "Sevkiyat Depo",
                StaffRole.Driver => "Şoför",
                StaffRole.RndEngineer => "AR-GE Mühendisi",
                StaffRole.ProductEngineer => "ÜR-GE Mühendisi",
                StaffRole.Security => "Güvenlik",
                StaffRole.RetailSales => "Mağaza Satış",
                _ => role.ToString()
            };
        }

        public static string GetServiceDisplayNameTr(BusinessServiceType service)
        {
            return service switch
            {
                BusinessServiceType.Cafeteria => "Yemekhane",
                BusinessServiceType.Cleaning => "Temizlik",
                BusinessServiceType.Osha => "İSG",
                BusinessServiceType.StaffTraining => "Eğitim",
                BusinessServiceType.DisasterInsurance => "Afet Sigortası",
                _ => service.ToString()
            };
        }

        public static string GetProductDisplayNameTr(string productId)
        {
            return productId switch
            {
                SimulationCatalog.ProductKettle => "Su Isıtıcısı",
                SimulationCatalog.ProductTable => "Masa",
                "prod_iron" => "Ütü",
                "prod_chair" => "Sandalye",
                "prod_oven" => "Fırın",
                "prod_microwave" => "Mikrodalga Fırın",
                "prod_fridge" => "Buzdolabı",
                "prod_dishwasher" => "Bulaşık Makinesi",
                "prod_washer" => "Çamaşır Makinesi",
                "prod_ac" => "Klima",
                "prod_wardrobe" => "Dolap",
                "prod_bed" => "Yatak",
                "prod_sofa" => "Koltuk",
                "prod_bookshelf" => "Kitaplık",
                _ => productId
            };
        }
    }
}
