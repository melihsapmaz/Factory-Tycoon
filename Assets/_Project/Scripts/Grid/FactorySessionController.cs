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
        private static readonly string[] AppliancesRndQueue =
        {
            SimulationCatalog.ProductFan,
            SimulationCatalog.ProductHairDryer,
            SimulationCatalog.ProductVacuum,
            SimulationCatalog.ProductMicrowave,
            SimulationCatalog.ProductCooktop,
            SimulationCatalog.ProductOven,
            SimulationCatalog.ProductDishwasher,
            SimulationCatalog.ProductWasher,
            SimulationCatalog.ProductDryer,
            SimulationCatalog.ProductFreezer,
            SimulationCatalog.ProductFridge,
            SimulationCatalog.ProductAc
        };

        private static readonly string[] FurnitureRndQueue =
        {
            SimulationCatalog.ProductBookshelf,
            SimulationCatalog.ProductWardrobe,
            SimulationCatalog.ProductBed,
            SimulationCatalog.ProductSofa
        };

        [Header("Data Assets (Read-Only)")]
        [SerializeField] private SimulationCatalogAsset _catalogAsset;
        [SerializeField] private HrAndResearchBalanceProfile _hrBalanceProfile;
        [SerializeField] private ScalingAndLifecycleBalanceProfile _scalingBalanceProfile;
        [SerializeField] private EventsAndStrikeBalanceProfile _eventsBalanceProfile;
        [SerializeField] private GameDifficultyPreset[] _difficultyPresets;

        [Header("Scene References")]
        [SerializeField] private TimeController _timeController;
        [SerializeField] private GridSystemView _gridSystemView;

        [Header("Debug / Telemetry")]
        [SerializeField] private bool _logEventsToConsole = true;

        public event Action OnSessionStateChanged;
        public event Action<string> OnNotification;
        public event Action<PeriodSettlementResult> OnPeriodSettled;
        public event Action<Vector3> OnCameraFocusRequested;
        public event Action OnRawMaterialsDepleted;
        public event Action<string> OnSupplyTruckDispatched;
        public event Action<string> OnShippingTruckDispatched;
        public event Action OnSubsystemsRebuilt;

        public SimulationCatalog Catalog { get; private set; }
        public EconomyBalanceConfig Balance { get; private set; }
        public HrAndResearchBalanceConfig HrBalance { get; private set; }
        public ScalingAndLifecycleBalanceConfig ScalingBalance { get; private set; }
        public EventsAndStrikeBalanceConfig EventsBalance { get; private set; }
        public CompanyFinances Finances { get; private set; }
        public WarehouseInventory RawWarehouse { get; private set; }
        public WarehouseInventory ShippingWarehouse { get; private set; }
        public ProductionEngine Production { get; private set; }
        public ContractManager Contracts { get; private set; }
        public PeriodFinanceLedger Ledger { get; private set; }
        public HrSystem Hr { get; private set; }
        public ResearchSystem Research { get; private set; }
        public BankLoanSystem Loans { get; private set; }
        public ProgressionAndPrestigeSystem Progression { get; private set; }
        public ProductionBuildingUpgradeSystem BuildingUpgrades { get; private set; }
        public MultiFactoryAndRetailSystem MultiFactory { get; private set; }
        public StrikeSystem Strike { get; private set; }
        public UnusualEventSystem UnusualEvents { get; private set; }
        public OnboardingTutorialTracker Tutorial { get; } = new OnboardingTutorialTracker();

        public string CompanyName { get; private set; } = "Karo Sanayi A.Ş.";
        public SectorType ActiveSector { get; private set; } = SectorType.HomeAppliances;
        public DifficultyTier ActiveDifficulty { get; private set; } = DifficultyTier.Normal;
        public bool IsSessionStarted { get; private set; }

        public GameDifficultyPreset GetDifficultyPreset(DifficultyTier tier)
        {
            if (_difficultyPresets != null)
            {
                for (int i = 0; i < _difficultyPresets.Length; i++)
                {
                    if (_difficultyPresets[i] != null && _difficultyPresets[i].Tier == tier)
                    {
                        return _difficultyPresets[i];
                    }
                }
            }
            return null;
        }

        public static string GetDifficultyDisplayNameTr(DifficultyTier tier)
        {
            return tier switch
            {
                DifficultyTier.Easy => Loc.Get("startup.diff_easy_title"),
                DifficultyTier.Hard => Loc.Get("startup.diff_hard_title"),
                _ => Loc.Get("startup.diff_norm_title")
            };
        }

        public static string GetBuildingDisplayName(string definitionId, string fallback = null)
        {
            if (string.IsNullOrEmpty(definitionId)) return fallback ?? string.Empty;
            string key = $"bld.{definitionId}";
            string loc = Loc.Get(key);
            return loc != key ? loc : (fallback ?? definitionId);
        }

        public int Prestige => Progression != null ? Progression.Prestige : 0;
        public int CompanyValue => CalculateCurrentCompanyValue();
        public int Happiness => Hr != null ? Hr.GetAverageHappiness() : 80;
        public int TotalStaffCount => Hr != null ? Hr.Employees.Count : 1;
        public int OperatorStaffCount => Hr != null ? Hr.CountByRole(StaffRole.ProductionOperator) : 0;
        public int EstimatedPeriodPayroll => Hr != null ? Hr.GetTotalPeriodPayroll() : 1_800;
        public int EstimatedPeriodServicesCost => Hr != null ? Hr.CalculatePeriodServicesCost() : 0;
        public PeriodSettlementResult? LastPeriodResult { get; private set; }
        public bool HasExpandedParcel { get; private set; }

        public ContractInquiry CurrentInquiry { get; private set; }
        public string LastNegotiationFeedback { get; private set; }
        public StaffRole SelectedScoutRole { get; private set; } = StaffRole.ProductionOperator;

        private static readonly string[] AppliancesCustomerNames =
        {
            "Bosphorus Ev Teknolojileri", "Marmara Perakende A.Ş.", "Anadolu Tedarik Ltd.",
            "Ege Beyaz Eşya Merkezi", "Trakya Yapı & Ev", "Karadeniz Ticaret"
        };

        private static readonly string[] FurnitureCustomerNames =
        {
            "Ege Konsept Mobilya", "Anadolu Dekorasyon A.Ş.", "Boğaziçi Yaşam Mağazaları",
            "İç Anadolu Mobilya Grup", "Akdeniz Ev & Ofis", "Kuzey Tasarım Ltd."
        };

        private readonly Dictionary<string, string> _contractToOrderId = new Dictionary<string, string>();
        private readonly Dictionary<string, double> _workedHoursThisPeriod = new Dictionary<string, double>();
        private readonly System.Random _sessionRng = new System.Random();
        private int _nextMachineNumber = 1;
        private int _nextOrderNumber = 1;
        private int _nextInquiryNumber = 1;
        private int _parcelExpansionIndex;
        private bool _starterInquirySpawned;
        private int _hourlyGoodProduced;
        private int _hourlyDefectProduced;
        private string _selectedProductId;

        public string ActiveStarterProductId =>
            ActiveSector == SectorType.Furniture ? SimulationCatalog.ProductTable : SimulationCatalog.ProductKettle;

        public string SelectedProductId
        {
            get
            {
                if (!string.IsNullOrEmpty(_selectedProductId) &&
                    Catalog != null &&
                    Catalog.Products.TryGetValue(_selectedProductId, out var prod) &&
                    prod.Sector == ActiveSector &&
                    (Research == null || Research.IsProductUnlocked(_selectedProductId)))
                {
                    return _selectedProductId;
                }
                return ActiveStarterProductId;
            }
        }

        public bool SetSelectedProduct(string productId)
        {
            if (string.IsNullOrEmpty(productId) || Catalog == null || !Catalog.Products.TryGetValue(productId, out var prod))
            {
                return false;
            }
            if (prod.Sector != ActiveSector || (Research != null && !Research.IsProductUnlocked(productId)))
            {
                return false;
            }

            _selectedProductId = productId;
            NotifyChanged();
            return true;
        }

        public List<ProductSpec> GetUnlockedSectorProducts()
        {
            var result = new List<ProductSpec>();
            if (Catalog == null) return result;
            var sectorProds = Catalog.GetProductsBySector(ActiveSector);
            for (int i = 0; i < sectorProds.Count; i++)
            {
                var p = sectorProds[i];
                if (!p.RequiresRnd || (Research != null && Research.IsProductUnlocked(p.Id)))
                {
                    result.Add(p);
                }
            }
            return result;
        }

        public int MachineSlotCapacity =>
            _gridSystemView != null && BuildingUpgrades != null
                ? BuildingUpgrades.GetTotalMachineSlotCapacity(_gridSystemView.GetCompletedBuildingInstanceIds("production"))
                : CountCompleted("production") * 2;
        public int ActiveRndLabCount => CountCompleted("rnd_lab");
        public int ActiveProductLabCount => CountCompleted("product_lab");
        public bool HasRetailStoreReady => HasCompleted("retail_store");
        public bool HasSecurityPostReady => HasCompleted("security_post");
        public bool HasCafeteriaBuildingReady => HasCompleted("cafeteria");
        public bool HasHousingBuildingReady => HasCompleted("housing");
        public bool HasVehicleGarageReady => HasCompleted("vehicle_garage");
        public bool HasProductionReady => HasCompleted("production");
        public bool HasRawWarehouseReady => HasCompleted("raw_warehouse");
        public bool HasShippingWarehouseReady => HasCompleted("shipping_warehouse");
        public bool HasAdminOfficeReady => HasCompleted("admin_office");
        public bool AllFourStartersReady => HasProductionReady && HasRawWarehouseReady && HasShippingWarehouseReady && HasAdminOfficeReady;
        public int ActiveFacilityMoraleBonus =>
            (HasCafeteriaBuildingReady ? ScalingBalance.CafeteriaBuildingMoraleBonus : 0) +
            (HasHousingBuildingReady ? ScalingBalance.HousingBuildingMoraleBonus : 0);
        public double ActiveShippingDiscountRatio => HasVehicleGarageReady ? ScalingBalance.VehicleGarageShippingDiscount : 0.0;
        public bool IsAnyMachineActivelyRunning
        {
            get
            {
                if (Production == null || (Strike != null && Strike.IsProductionHalted)) return false;
                for (int i = 0; i < Production.Machines.Count; i++)
                {
                    if (Production.Machines[i].IsRunningLastTick) return true;
                }
                return false;
            }
        }

        private void Awake()
        {
            if (!_timeController) _timeController = FindAnyObjectByType<TimeController>();
            if (!_gridSystemView) _gridSystemView = FindAnyObjectByType<GridSystemView>();

            Balance = _catalogAsset != null ? _catalogAsset.BuildBalanceConfig() : EconomyBalanceConfig.CreateDefault();
            Catalog = _catalogAsset != null ? _catalogAsset.BuildRuntimeCatalog() : SimulationCatalog.CreateDefaultStarterCatalog();
            HrBalance = _hrBalanceProfile != null ? _hrBalanceProfile.ToConfig() : HrAndResearchBalanceConfig.CreateDefault();
            ScalingBalance = _scalingBalanceProfile != null ? _scalingBalanceProfile.ToConfig() : ScalingAndLifecycleBalanceConfig.CreateDefault();
            EventsBalance = _eventsBalanceProfile != null ? _eventsBalanceProfile.ToConfig() : EventsAndStrikeBalanceConfig.CreateDefault();

            Finances = new CompanyFinances(Balance.StartingCash);
            RawWarehouse = new WarehouseInventory(Balance.RawWarehouseBaseCapacity);
            ShippingWarehouse = new WarehouseInventory(Balance.ShippingWarehouseBaseCapacity);
            Production = new ProductionEngine(Catalog, RawWarehouse, ShippingWarehouse, randomSeed: 2026, useDeterministicExpectedDefects: false, balance: Balance);
            Contracts = new ContractManager(Catalog, Balance);
            Ledger = new PeriodFinanceLedger(Balance);
            Hr = new HrSystem(HrBalance, randomSeed: 2026);
            Research = new ResearchSystem(HrBalance);
            Loans = new BankLoanSystem(ScalingBalance);
            Progression = new ProgressionAndPrestigeSystem(ScalingBalance);
            BuildingUpgrades = new ProductionBuildingUpgradeSystem(ScalingBalance);
            MultiFactory = new MultiFactoryAndRetailSystem(ScalingBalance);
            Strike = new StrikeSystem(EventsBalance);
            UnusualEvents = new UnusualEventSystem(EventsBalance, randomSeed: 2026);

            // Start with 1 HR staff per GDD v0.4
            Hr.CreateAndHireStarterHr();
            Hr.RefreshCandidatePool(SelectedScoutRole, GetEffectiveHrScoutingSkill(), count: 3);
            RecalculatePrestigeAndMilestones();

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
                clock.OnSpeedChanged += HandleSpeedChangedLog;
                clock.OnCriticalPauseRequested += HandleCriticalPauseLog;
                clock.OnWorkHourPassed += HandleWorkHourPassed;
                clock.OnDayPassed += HandleDayPassed;
                clock.OnPeriodPassed += HandlePeriodPassed;
                clock.OnYearPassed += HandleYearPassed;
            }

            if (_gridSystemView != null)
            {
                _gridSystemView.Grid.OnBuildingPlaced += HandleBuildingPlacedLog;
                _gridSystemView.Grid.OnBuildingRemoved += HandleBuildingRemovedLog;
                _gridSystemView.Construction.OnCompleted += HandleBuildingCompleted;
            }

            RawWarehouse.OnInventoryChanged += NotifyChanged;
            ShippingWarehouse.OnInventoryChanged += NotifyChanged;
            Finances.OnCashChanged += HandleCashChanged;
            Production.OnUnitProduced += HandleUnitProduced;
            Production.OnOrderCompleted += HandleOrderCompleted;

            Hr.OnEmployeeHired += HandleEmployeeHired;
            Hr.OnEmployeeDeparted += HandleEmployeeDeparted;
            Hr.OnRetirementAlert += HandleRetirementAlert;
            Hr.OnEmergencyHrCandidateReady += HandleEmergencyHrReady;
            Hr.OnAnnualInflationApplied += HandleAnnualInflation;

            Research.OnProjectStarted += HandleResearchStartedLog;
            Research.OnProductUnlocked += HandleProductUnlocked;
            Research.OnProductLevelUpgraded += HandleProductUpgraded;
            Loans.OnLoanTaken += HandleLoanTakenLog;
            Loans.OnInstallmentPaid += HandleLoanInstallmentLog;
            Loans.OnLoanClosed += HandleLoanClosedLog;
            BuildingUpgrades.OnUpgradeStarted += HandleBuildingUpgradeStartedLog;
            BuildingUpgrades.OnUpgradeCompleted += HandleBuildingUpgradeCompleted;
            Progression.OnMilestoneCompleted += HandleMilestoneCompleted;
            MultiFactory.OnFactorySiteAdded += HandleFactorySiteAddedLog;
            MultiFactory.OnRetailDailySale += HandleRetailSaleLog;
            MultiFactory.OnPermanentAutomationUnlocked += HandlePermanentAutomationUnlocked;
            Strike.OnStrikeStarted += HandleStrikeStarted;
            Strike.OnStrikeAccepted += HandleStrikeAcceptedLog;
            Strike.OnStrikeRejected += HandleStrikeRejectedLog;
            Strike.OnStrikeFulfilled += HandleStrikeFulfilled;
            Strike.OnStrikePromiseBreached += HandleStrikeBreached;
            Strike.OnStrikeEndedNaturally += HandleStrikeEndedNaturally;
            UnusualEvents.OnEventTriggered += HandleUnusualEventTriggered;
            Tutorial.OnTutorialCompleted += HandleTutorialCompleted;
            OnSubsystemsRebuilt?.Invoke();
        }

        private void OnDisable()
        {
            if (_timeController != null)
            {
                var clock = _timeController.Clock;
                clock.OnSimulationTick -= HandleSimulationTick;
                clock.OnSpeedChanged -= HandleSpeedChangedLog;
                clock.OnCriticalPauseRequested -= HandleCriticalPauseLog;
                clock.OnWorkHourPassed -= HandleWorkHourPassed;
                clock.OnDayPassed -= HandleDayPassed;
                clock.OnPeriodPassed -= HandlePeriodPassed;
                clock.OnYearPassed -= HandleYearPassed;
            }

            if (_gridSystemView != null)
            {
                _gridSystemView.Grid.OnBuildingPlaced -= HandleBuildingPlacedLog;
                _gridSystemView.Grid.OnBuildingRemoved -= HandleBuildingRemovedLog;
                _gridSystemView.Construction.OnCompleted -= HandleBuildingCompleted;
            }

            RawWarehouse.OnInventoryChanged -= NotifyChanged;
            ShippingWarehouse.OnInventoryChanged -= NotifyChanged;
            Finances.OnCashChanged -= HandleCashChanged;
            Production.OnUnitProduced -= HandleUnitProduced;
            Production.OnOrderCompleted -= HandleOrderCompleted;

            Hr.OnEmployeeHired -= HandleEmployeeHired;
            Hr.OnEmployeeDeparted -= HandleEmployeeDeparted;
            Hr.OnRetirementAlert -= HandleRetirementAlert;
            Hr.OnEmergencyHrCandidateReady -= HandleEmergencyHrReady;
            Hr.OnAnnualInflationApplied -= HandleAnnualInflation;
            Research.OnProjectStarted -= HandleResearchStartedLog;
            Research.OnProductUnlocked -= HandleProductUnlocked;
            Research.OnProductLevelUpgraded -= HandleProductUpgraded;
            Loans.OnLoanTaken -= HandleLoanTakenLog;
            Loans.OnInstallmentPaid -= HandleLoanInstallmentLog;
            Loans.OnLoanClosed -= HandleLoanClosedLog;
            BuildingUpgrades.OnUpgradeStarted -= HandleBuildingUpgradeStartedLog;
            BuildingUpgrades.OnUpgradeCompleted -= HandleBuildingUpgradeCompleted;
            Progression.OnMilestoneCompleted -= HandleMilestoneCompleted;
            MultiFactory.OnFactorySiteAdded -= HandleFactorySiteAddedLog;
            MultiFactory.OnRetailDailySale -= HandleRetailSaleLog;
            MultiFactory.OnPermanentAutomationUnlocked -= HandlePermanentAutomationUnlocked;
            Strike.OnStrikeStarted -= HandleStrikeStarted;
            Strike.OnStrikeAccepted -= HandleStrikeAcceptedLog;
            Strike.OnStrikeRejected -= HandleStrikeRejectedLog;
            Strike.OnStrikeFulfilled -= HandleStrikeFulfilled;
            Strike.OnStrikePromiseBreached -= HandleStrikeBreached;
            Strike.OnStrikeEndedNaturally -= HandleStrikeEndedNaturally;
            UnusualEvents.OnEventTriggered -= HandleUnusualEventTriggered;
            Tutorial.OnTutorialCompleted -= HandleTutorialCompleted;
        }

        public void StartNewSession(string companyName, SectorType sector, DifficultyTier difficulty = DifficultyTier.Normal)
        {
            CompanyName = string.IsNullOrWhiteSpace(companyName) ? "Karo Sanayi A.Ş." : companyName.Trim();
            ActiveSector = sector;
            ApplyDifficultyProfile(difficulty, resetCashToStarting: true);
            _selectedProductId = ActiveStarterProductId;
            IsSessionStarted = true;
            Tutorial.ResetForNewGame();
            LogTelemetry("Oturum", $"Yeni oyun başladı: '{CompanyName}' | Sektör: {sector} | Zorluk: {GetDifficultyDisplayNameTr(difficulty)} | Başlangıç Nakit: {Finances.Cash:N0} $");
            NotifyChanged();
            OnNotification?.Invoke(Loc.Bi(
                $"{CompanyName} ({GetDifficultyDisplayNameTr(difficulty)}) kuruldu! İlk olarak 4 zorunlu binayı 4×4 arsaya yerleştir.",
                $"{CompanyName} ({GetDifficultyDisplayNameTr(difficulty)}) founded! Place the 4 starter buildings on your 4×4 plot."));
        }

        private void ApplyDifficultyProfile(DifficultyTier difficulty, bool resetCashToStarting)
        {
            ActiveDifficulty = difficulty;
            var preset = GetDifficultyPreset(difficulty);
            Balance = preset != null
                ? preset.BuildEconomyConfig()
                : (difficulty == DifficultyTier.Normal && _catalogAsset != null
                    ? _catalogAsset.BuildBalanceConfig()
                    : GameDifficultyPreset.CreateFallbackEconomyConfig(difficulty));

            EventsBalance = preset != null
                ? preset.BuildEventsConfig()
                : (difficulty == DifficultyTier.Normal && _eventsBalanceProfile != null
                    ? _eventsBalanceProfile.ToConfig()
                    : GameDifficultyPreset.CreateFallbackEventsConfig(difficulty));

            if (resetCashToStarting && Finances != null)
            {
                Finances.RestoreCash(Balance.StartingCash);
            }

            // Re-wire difficulty-dependent subsystems cleanly (preserving event subscriptions)
            if (Production != null)
            {
                Production.OnUnitProduced -= HandleUnitProduced;
                Production.OnOrderCompleted -= HandleOrderCompleted;
            }
            if (Strike != null)
            {
                Strike.OnStrikeStarted -= HandleStrikeStarted;
                Strike.OnStrikeAccepted -= HandleStrikeAcceptedLog;
                Strike.OnStrikeRejected -= HandleStrikeRejectedLog;
                Strike.OnStrikeFulfilled -= HandleStrikeFulfilled;
                Strike.OnStrikePromiseBreached -= HandleStrikeBreached;
                Strike.OnStrikeEndedNaturally -= HandleStrikeEndedNaturally;
            }
            if (UnusualEvents != null)
            {
                UnusualEvents.OnEventTriggered -= HandleUnusualEventTriggered;
            }

            Production = new ProductionEngine(Catalog, RawWarehouse, ShippingWarehouse, randomSeed: 2026, useDeterministicExpectedDefects: false, balance: Balance);
            Contracts = new ContractManager(Catalog, Balance);
            Ledger = new PeriodFinanceLedger(Balance);
            Strike = new StrikeSystem(EventsBalance);
            UnusualEvents = new UnusualEventSystem(EventsBalance, randomSeed: 2026);

            Production.OnUnitProduced += HandleUnitProduced;
            Production.OnOrderCompleted += HandleOrderCompleted;
            Strike.OnStrikeStarted += HandleStrikeStarted;
            Strike.OnStrikeAccepted += HandleStrikeAcceptedLog;
            Strike.OnStrikeRejected += HandleStrikeRejectedLog;
            Strike.OnStrikeFulfilled += HandleStrikeFulfilled;
            Strike.OnStrikePromiseBreached += HandleStrikeBreached;
            Strike.OnStrikeEndedNaturally += HandleStrikeEndedNaturally;
            UnusualEvents.OnEventTriggered += HandleUnusualEventTriggered;
            Tutorial.OnTutorialCompleted += HandleTutorialCompleted;
            OnSubsystemsRebuilt?.Invoke();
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

            var starterRoles = new (StaffRole role, string name, int minAge, int maxAge, int salary)[]
            {
                (StaffRole.Accounting, "Murat Yılmaz", 29, 39, 1_600),
                (StaffRole.Purchasing, "Burak Demir", 27, 36, 1_500),
                (StaffRole.SalesMarketing, "Zeynep Kaya", 25, 34, 1_700),
                (StaffRole.RawWarehouse, "Ahmet Çelik", 23, 33, 1_100),
                (StaffRole.ShippingWarehouse, "Mehmet Koç", 24, 34, 1_100),
                (StaffRole.ProductionOperator, "Emre Arslan", 22, 31, 1_200),
                (StaffRole.ProductionOperator, "Can Öztürk", 23, 32, 1_200)
            };

            for (int i = 0; i < starterRoles.Length; i++)
            {
                var r = starterRoles[i];
                int age = _sessionRng.Next(r.minAge, r.maxAge + 1);
                var stats = GenerateBalancedStarterStats(_sessionRng, targetAverage: 72, spread: 14);
                Hr.HireEmployee(new Employee($"emp_starter_{i + 2}", r.name, r.role, age, r.salary, stats));
            }

            SyncHrEffectsToSystems();
            RecalculatePrestigeAndMilestones();
            NotifyChanged();
            OnNotification?.Invoke($"8 kişilik başlangıç kadrosu kuruldu ({Hr.GetTotalPeriodPayroll():N0} $/dönem).");
            return true;
        }

        private static EmployeeRadarStats GenerateBalancedStarterStats(System.Random rng, int targetAverage, int spread)
        {
            // Generate 6 distinct stats around targetAverage, then normalize so overall average stays fair (~71-74)
            int[] raw = new int[6];
            int sum = 0;
            for (int i = 0; i < 6; i++)
            {
                raw[i] = Math.Clamp(targetAverage + rng.Next(-spread, spread + 1), 54, 90);
                sum += raw[i];
            }

            int desiredSum = targetAverage * 6 + rng.Next(-6, 7); // average within [target-1 .. target+1]
            int guard = 0;
            while (sum != desiredSum && guard++ < 80)
            {
                int idx = rng.Next(0, 6);
                if (sum < desiredSum && raw[idx] < 90) { raw[idx]++; sum++; }
                else if (sum > desiredSum && raw[idx] > 54) { raw[idx]--; sum--; }
            }

            return new EmployeeRadarStats(raw[0], raw[1], raw[2], raw[3], raw[4], raw[5]);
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
                Progression.MarkExtraParcelPurchased();
                RecalculatePrestigeAndMilestones();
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

            string prodId = SelectedProductId;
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

            string targetProductId = SelectedProductId;
            var spec = Catalog.FindMachineSpec(targetProductId, tier);
            if (spec == null)
            {
                string fallbackId = GetStarterMachineSpecId(tier);
                Catalog.Machines.TryGetValue(fallbackId, out spec);
            }
            if (spec == null) return false;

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

            if (unitCount <= 0 || !Catalog.Products.TryGetValue(SelectedProductId, out var product)) return false;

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
            _timeController?.Clock.ClearCriticalAlert("raw_parts_depleted");
            OnSupplyTruckDispatched?.Invoke(product.Id);
            NotifyChanged();
            OnNotification?.Invoke($"{unitCount} adet {product.DisplayName} için parça alındı (-{totalCost:N0} $).");
            return true;
        }

        public bool TryCreateStockOrder(int quantity)
        {
            string prodId = SelectedProductId;
            bool hasMachineForProduct = false;
            for (int i = 0; i < Production.Machines.Count; i++)
            {
                if (Production.Machines[i].Spec.ProductId == prodId) { hasMachineForProduct = true; break; }
            }

            if (!hasMachineForProduct)
            {
                OnNotification?.Invoke($"{GetProductDisplayNameTr(prodId)} üretmek için önce bu ürüne ait bir makine satın alınmalı.");
                return false;
            }

            string orderId = $"stk_{_nextOrderNumber++:D4}";
            int prodLevel = Math.Max(1, Research.GetProductLevel(prodId));
            Production.EnqueueStockOrder(orderId, prodId, quantity, prodLevel);
            NotifyChanged();

            int fixedWarning = EstimatedPeriodPayroll + Balance.BaseOtherFixedExpenses + EstimatedPeriodServicesCost;
            if (Finances.Cash < fixedWarning)
            {
                OnNotification?.Invoke($"Stok emri eklendi ({quantity}× {GetProductDisplayNameTr(prodId)}). Uyarı: Nakit 1 dönemlik sabit giderin ({fixedWarning:N0} $) altında!");
            }
            else
            {
                OnNotification?.Invoke($"{quantity} adet {GetProductDisplayNameTr(prodId)} stok üretim emri kuyruğa eklendi.");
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
                LastNegotiationFeedback = Loc.Bi(
                    "İlk müşteri teklif bekliyor. Güvenli veya iddialı kâr marjı seç!",
                    "Your first customer is waiting for an offer. Pick a safe or bold profit margin!");
                NotifyChanged();
                string starterName = GetProductDisplayNameTr(CurrentInquiry.ProductId);
                OnNotification?.Invoke(Loc.Bi(
                    $"İlk müşteri talebi geldi: {CurrentInquiry.Quantity} adet {starterName}!",
                    $"First customer inquiry arrived: {CurrentInquiry.Quantity}× {starterName}!"));
                return CurrentInquiry;
            }

            string chosenProdId = SelectedProductId;
            var product = Catalog.Products[chosenProdId];
            bool isFurniture = ActiveSector == SectorType.Furniture;
            int baseQty = product.VolumePerUnit >= 3 ? 30 : product.VolumePerUnit == 2 ? 60 : 100;
            int qty = baseQty + _sessionRng.Next(0, 4) * (product.VolumePerUnit >= 3 ? 10 : 20);
            int deadline = 7 + _sessionRng.Next(0, 5);
            int prodLevel = Math.Max(1, Research.GetProductLevel(product.Id));

            // Realistic buyer budget tolerance (0.83x .. 0.99x of reference price) so +35%/+50% genuinely requires negotiation
            double budgetFactor = 0.83 + (_sessionRng.NextDouble() * 0.16);
            int maxPrice = (int)Math.Round(product.ReferenceSellPrice * budgetFactor * (1.0 + (prodLevel - 1) * 0.12) * Hr.AnnualPriceIndex);
            var pool = isFurniture ? FurnitureCustomerNames : AppliancesCustomerNames;
            string customerName = pool[_sessionRng.Next(pool.Length)];
            int patience = _sessionRng.Next(2, 4); // 2 or 3 rounds

            CurrentInquiry = new ContractInquiry(
                $"inq_{_nextInquiryNumber++:D4}",
                customerName,
                product.Id,
                qty,
                minQuality: 60 + _sessionRng.Next(0, 16),
                deadlineDays: deadline,
                maxAcceptableUnitPrice: Math.Max(1, maxPrice),
                patience: patience,
                productLevel: prodLevel);

            LastNegotiationFeedback = $"Pazarlık başladı ({patience} tur sabır). Müşteri fiyatını gizli tutuyor.";
            NotifyChanged();
            OnNotification?.Invoke($"Yeni müşteri talebi: {CurrentInquiry.CustomerName} ({qty}× {product.DisplayName}, Sv.{prodLevel}).");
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
            LogTelemetry("Pazarlık", $"Müşteri: {CurrentInquiry.CustomerName} | Adet: {CurrentInquiry.Quantity} | Tahmini Maliyet: {unitCost} $ | Müşteri Tavan: {CurrentInquiry.MaxAcceptableUnitPrice} $ | Satış Beceri: {salesSkill} | Teklif: {proposedPrice} $ (+%{marginPercent}) => {outcome}");
            if (outcome == NegotiationOutcome.Accepted && signed != null)
            {
                string orderId = $"ord_{_nextOrderNumber++:D4}";
                Production.EnqueueContractOrder(orderId, signed.ContractId, signed.ProductId, signed.Quantity, signed.ProductLevel, signed.MinQuality);
                _contractToOrderId[signed.ContractId] = orderId;
                LastNegotiationFeedback = $"Anlaşma sağlandı! {signed.CustomerName} × {signed.UnitSellPrice} $/adet (+%{marginPercent}).";
                CurrentInquiry = null;
                OnNotification?.Invoke($"Sözleşme imzalandı! {signed.Quantity} adet × {signed.UnitSellPrice} $ = {signed.TotalRevenue:N0} $");
            }
            else if (outcome == NegotiationOutcome.RejectedRetry)
            {
                LastNegotiationFeedback = $"Teklifin ({proposedPrice} $/adet, +%{marginPercent}) reddedildi! Daha düşük marj dene (Kalan sabır: {CurrentInquiry.RemainingPatience}).";
                OnNotification?.Invoke($"Teklif ({proposedPrice} $) yüksek bulundu! Kalan sabır: {CurrentInquiry.RemainingPatience}");
            }
            else
            {
                LastNegotiationFeedback = $"Müşteri {proposedPrice} $/adet (+%{marginPercent}) teklifini fazla bularak masadan kalktı!";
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
                var candidate = Contracts.ActiveContracts[i];
                if (!candidate.IsDelivered && candidate.ContractId == contractId)
                {
                    target = candidate;
                    break;
                }
            }

            if (target == null || !_contractToOrderId.TryGetValue(contractId, out string orderId)) return false;

            int currentDay = _timeController != null ? _timeController.Clock.CurrentDate.TotalDaysElapsed : 0;
            double shippingDiscount = ActiveShippingDiscountRatio;
            bool delivered = Contracts.TryDeliverContract(target, orderId, ShippingWarehouse, Finances, Ledger, currentDay, out int net, shippingDiscount);
            if (delivered)
            {
                bool onTime = currentDay <= target.DeadlineDay;
                int avgQ = Math.Max(60, ShippingWarehouse.GetAverageQuality(target.ProductId));
                Progression.RecordDelivery(onTime, target.TotalRevenue, avgQ);
                RecalculatePrestigeAndMilestones();
                OnShippingTruckDispatched?.Invoke(target.ProductId);
                NotifyChanged();
                string fleetTag = shippingDiscount > 0.01 ? $" · Filo -%{shippingDiscount * 100:0}" : "";
                OnNotification?.Invoke($"Teslimat tamamlandı! Net tahsilat: +{net:N0} ${fleetTag} · Prestij: {Prestige}");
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

            if (_gridSystemView != null)
            {
                int staffedMachines = 0;
                for (int i = 0; i < Production.Machines.Count; i++)
                {
                    if (Production.Machines[i].AssignedOperators > 0) staffedMachines++;
                }
                _gridSystemView.SyncProductionInteriorMachines(Production.Machines.Count, staffedMachines);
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
            if (Strike == null || !Strike.IsProductionHalted)
            {
                Production.AdvanceTick(isWorkTick);
                if (isWorkTick)
                {
                    CheckRawMaterialsDepleted();
                }
            }
            Research.AdvanceTick();
            BuildingUpgrades.AdvanceTick();
        }

        private void CheckRawMaterialsDepleted()
        {
            if (_timeController == null || Production == null || Production.Machines.Count == 0 || Production.Orders.Count == 0)
            {
                return;
            }

            bool hasActiveStaffedMachine = false;
            for (int i = 0; i < Production.Machines.Count; i++)
            {
                var m = Production.Machines[i];
                if (!m.IsPausedByPlayer && m.AssignedOperators > 0)
                {
                    hasActiveStaffedMachine = true;
                    break;
                }
            }
            if (!hasActiveStaffedMachine) return;

            bool hasIncompleteOrder = false;
            bool anyOrderHasIngredients = false;

            for (int i = 0; i < Production.Orders.Count; i++)
            {
                var ord = Production.Orders[i];
                if (ord.IsCompleted) continue;
                if (!Catalog.Products.TryGetValue(ord.ProductId, out var prod)) continue;

                hasIncompleteOrder = true;
                bool hasAllParts = true;
                for (int p = 0; p < prod.Ingredients.Count; p++)
                {
                    var ing = prod.Ingredients[p];
                    int avail = RawWarehouse.GetReservedForOrder(ord.OrderId, ing.PartId) + RawWarehouse.GetUnreservedQuantity(ing.PartId);
                    if (avail < ing.Quantity)
                    {
                        hasAllParts = false;
                        break;
                    }
                }

                if (hasAllParts)
                {
                    anyOrderHasIngredients = true;
                    break;
                }
            }

            if (hasIncompleteOrder && !anyOrderHasIngredients)
            {
                if (_timeController.Clock.RequestCriticalPause("raw_parts_depleted"))
                {
                    OnRawMaterialsDepleted?.Invoke();
                    OnNotification?.Invoke("UYARI: Depoda hammadde bitti! Oyun duraklatıldı — Tedarik ekranından yeni parça al.");
                }
            }
            else if (anyOrderHasIngredients)
            {
                _timeController.Clock.ClearCriticalAlert("raw_parts_depleted");
            }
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

            if (_hourlyGoodProduced > 0 || _hourlyDefectProduced > 0 || elec > 0)
            {
                LogTelemetry("Üretim", $"Saatlik özet: +{_hourlyGoodProduced} sağlam / {_hourlyDefectProduced} hurda | Elektrik: -{elec} $ | HM Depo: {RawWarehouse.UsedVolume}/{RawWarehouse.TotalCapacity} | SV Depo: {ShippingWarehouse.UsedVolume}/{ShippingWarehouse.TotalCapacity}");
                _hourlyGoodProduced = 0;
                _hourlyDefectProduced = 0;
            }

            NotifyChanged();
        }

        private void HandleDayPassed(CalendarDate date)
        {
            bool isWeeklyCheck = date.TotalDaysElapsed > 0 && date.TotalDaysElapsed % SimulationClock.DaysPerWeek == 0;
            Hr.AdvanceCalendarDay(Finances, isWeeklyCheck);

            // Phase 5: Evaluate Factory-Wide Strike & Rare Unusual Events (protected during first 28 days)
            bool hasRunningMachines = Production != null && Production.Machines.Count > 0;
            Strike?.EvaluateDaily(date.TotalDaysElapsed, Hr, Finances.IsNegative, date.Year);
            UnusualEvents?.EvaluateDaily(
                date.TotalDaysElapsed,
                Hr,
                Finances,
                hasRunningMachines,
                Hr.AnnualPriceIndex,
                hasSecurityPostBuilding: HasSecurityPostReady,
                securityPostMitigation: ScalingBalance.SecurityPostTheftMitigation);

            if (HasRetailStoreReady)
            {
                int retailStaff = Hr.CountByRole(StaffRole.RetailSales);
                var unlocked = GetUnlockedSectorProducts();
                for (int u = 0; u < unlocked.Count; u++)
                {
                    var prod = unlocked[u];
                    if (ShippingWarehouse.GetUnreservedQuantity(prod.Id) <= 0) continue;
                    var sale = MultiFactory.ProcessDailyRetailSales(
                        hasCompletedRetailStore: true,
                        productId: prod.Id,
                        productReferencePrice: prod.ReferenceSellPrice,
                        shippingWarehouse: ShippingWarehouse,
                        finances: Finances,
                        retailStaffCount: retailStaff,
                        priceIndex: Hr.AnnualPriceIndex);

                    if (sale.UnitsSold > 0)
                    {
                        Ledger.RecordSale(sale.RevenueEarned, 0);
                        Progression.RecordRetailSaleRevenue(sale.RevenueEarned);
                        break; // Daily customer footfall cap across showroom
                    }
                }
            }

            SyncHrEffectsToSystems();
            RecalculatePrestigeAndMilestones();
            int activeContractsCount = 0;
            for (int i = 0; i < Contracts.ActiveContracts.Count; i++)
            {
                if (!Contracts.ActiveContracts[i].IsDelivered) activeContractsCount++;
            }
            LogTelemetry("Gün Sonu", $"Nakit: {Finances.Cash:N0} $ | Şirket Değeri: {CompanyValue:N0} $ | Prestij: {Prestige} | Mutluluk: %{Happiness} | Personel: {TotalStaffCount} | HM: {RawWarehouse.UsedVolume}/{RawWarehouse.TotalCapacity} | SV: {ShippingWarehouse.UsedVolume}/{ShippingWarehouse.TotalCapacity} | Aktif Sözleşme: {activeContractsCount}");
            NotifyChanged();
        }

        private void HandlePeriodPassed(CalendarDate date)
        {
            Hr.ProcessPeriodGrowthAndMorale(_workedHoursThisPeriod, ActiveFacilityMoraleBonus);
            _workedHoursThisPeriod.Clear();
            SyncHrEffectsToSystems();

            int payroll = Hr.GetTotalPeriodPayroll();
            int otherFixed = Balance.BaseOtherFixedExpenses + Hr.CalculatePeriodServicesCost();
            double taxDiscount = Hr.GetAccountingTaxIncentiveDiscount(Balance.MaxTaxIncentiveDiscount);

            var result = Ledger.SettlePeriodEnd(Finances, payroll, otherFixed, taxDiscount);
            int loanInstallment = Loans.ProcessPeriodInstallment(Finances);
            Progression.AdvanceCompetitorsOnePeriod(Hr.AnnualPriceIndex);
            MultiFactory.ResetPeriodAutomationCaps();
            RecalculatePrestigeAndMilestones();

            LastPeriodResult = result;
            OnPeriodSettled?.Invoke(result);
            string loanNote = loanInstallment > 0 ? $" · Kredi: -{loanInstallment:N0} $" : string.Empty;
            LogTelemetry("Dönem Sonu", $"Gelir: +{result.Revenue:N0} $ | Parça: -{result.PartsCost:N0} $ | Elektrik: -{result.ElectricityCost:N0} $ | Sevkiyat: -{result.ShippingCost:N0} $ | Maaş+Sabit: -{result.PayrollCost + result.OtherFixedCost:N0} $ | Vergi: -{result.TaxPaid:N0} $ (Teşvik -%{taxDiscount * 100:0.#}) | Net Kâr: {result.NetProfit:N0} ${loanNote} | Kasa: {Finances.Cash:N0} $");
            OnNotification?.Invoke($"Dönem kapandı! Net Kâr: {result.NetProfit:N0} $ (Vergi: {result.TaxPaid:N0} ${loanNote})");

            SaveQuickGame("autosave", silent: true);

            if (Finances.IsNegative && _timeController != null)
            {
                _timeController.Clock.RequestCriticalPause("cash_negative");
                OnNotification?.Invoke("KRİTİK: Nakit eksiye düştü! Kurtarma için Finans sekmesinden Küçük Kredi alabilirsin.");
            }

            NotifyChanged();
        }

        private void HandleYearPassed(CalendarDate date)
        {
            double rate = Hr.RollAnnualMarketInflation();
            LogTelemetry("Yıl Sonu", $"Yıl {date.Year} başladı | Enflasyon: +%{rate * 100:0} | Fiyat Endeksi: {Hr.AnnualPriceIndex:0.00}x");
            OnNotification?.Invoke($"Yıl {date.Year} başladı! Piyasa artışı +%{rate * 100:0} (Fiyat Endeksi: {Hr.AnnualPriceIndex:0.00}x). İK'dan yıllık zam verebilirsin.");
            NotifyChanged();
        }

        private void HandleEmployeeDeparted(Employee emp, string reason)
        {
            SyncHrEffectsToSystems();
            string trReason = reason == "Retired" ? "emekli oldu" : reason == "Resigned" ? "istifa etti" : "işten çıkarıldı";
            LogTelemetry("İK", $"Personel ayrıldı: {emp.FullName} ({GetStaffRoleDisplayNameTr(emp.Role)}) => {trReason}");
            OnNotification?.Invoke($"{emp.FullName} {trReason}.");
            NotifyChanged();
        }

        private void HandleRetirementAlert(Employee emp, int age)
        {
            LogTelemetry("İK", $"Emeklilik uyarısı: {emp.FullName} {age} yaşına girdi", isWarning: true);
            OnNotification?.Invoke($"{emp.FullName} {age} yaşına girdi (Emeklilik uyarısı).");
        }

        private void HandleAnnualInflation(double rate, double index) => NotifyChanged();

        private void HandleProductUnlocked(string productId)
        {
            Progression.MarkNewProductDiscovered();
            RecalculatePrestigeAndMilestones();
            LogTelemetry("AR-GE", $"Yeni ürün açıldı: {GetProductDisplayNameTr(productId)}");
            OnNotification?.Invoke($"AR-GE tamamlandı! Yeni ürün açıldı: {GetProductDisplayNameTr(productId)}");
            NotifyChanged();
        }

        private void HandleProductUpgraded(string productId, int level)
        {
            LogTelemetry("ÜR-GE", $"Ürün seviyesi yükseldi: {GetProductDisplayNameTr(productId)} => Sv.{level}");
            OnNotification?.Invoke($"ÜR-GE tamamlandı! {GetProductDisplayNameTr(productId)} artık Seviye {level}!");
            NotifyChanged();
        }

        private void HandleBuildingCompleted(ConstructionRecord record)
        {
            LogTelemetry("İnşaat", $"Bina inşaatı tamamlandı: {record.DefinitionId} (ID:{record.InstanceId})");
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
            LogTelemetry("Finans", $"Nakit {(delta >= 0 ? "+" : "")}{delta:N0} $ => {newBalance:N0} $ ({reason})");
            if (newBalance >= 0 && _timeController != null)
            {
                _timeController.Clock.ClearCriticalAlert("cash_negative");
            }
            NotifyChanged();
        }

        private void HandleUnitProduced(ProductionOrder order, int quality, bool isDefective)
        {
            if (isDefective)
            {
                _hourlyDefectProduced++;
            }
            else
            {
                _hourlyGoodProduced++;
                Progression.RecordUnitProduced(quality);
            }
            NotifyChanged();
        }

        // ==================== CONSOLE TELEMETRY LOGGING ====================

        private void LogTelemetry(string category, string message, bool isWarning = false)
        {
            if (!_logEventsToConsole) return;
            string stamp = _timeController != null
                ? $"Y{_timeController.Clock.CurrentDate.Year} D{_timeController.Clock.CurrentDate.Period:D2} G{_timeController.Clock.CurrentDate.DayOfPeriod:D2} {_timeController.Clock.CurrentDate.Hour:D2}:{_timeController.Clock.CurrentDate.Minute:D2}"
                : "INIT";
            string line = $"[FT][{stamp}][{category}] {message}";
            if (isWarning) Debug.LogWarning(line);
            else Debug.Log(line);
        }

        private void HandleSpeedChangedLog(GameSpeed speed) => LogTelemetry("Zaman", $"Hız değişti => {speed}");
        private void HandleCriticalPauseLog(string alertKey) => LogTelemetry("UYARI", $"Otomatik kritik duraklatma tetiklendi: {alertKey}", isWarning: true);
        private void HandleBuildingPlacedLog(PlacedBuilding b)
        {
            LogTelemetry("İnşaat", $"Bina yerleştirildi: {b.DefinitionId} @ ({b.Origin.X},{b.Origin.Z}) Rot:{b.Rotation} (ID:{b.InstanceId})");
            EvaluateTutorialProgress();
            NotifyChanged();
        }
        private void HandleBuildingRemovedLog(PlacedBuilding b) => LogTelemetry("İnşaat", $"Bina kaldırıldı: {b.DefinitionId} (ID:{b.InstanceId})");
        private void HandleEmployeeHired(Employee e)
        {
            double avg = (e.Stats.Loyalty + e.Stats.Resilience + e.Stats.Intelligence + e.Stats.PrimarySkill + e.Stats.SecondarySkill + e.Stats.TertiarySkill) / 6.0;
            LogTelemetry("İK", $"İşe alındı: {e.FullName} ({GetStaffRoleDisplayNameTr(e.Role)}, {e.AgeYears} yaş, {e.PeriodSalary:N0} $/dönem, Ort. Radar: {avg:0.0})");
            SyncHrEffectsToSystems();
            NotifyChanged();
        }
        private void HandleEmergencyHrReady(Employee e)
        {
            LogTelemetry("İK", $"Acil ücretsiz İK adayı oluşturuldu: {e.FullName}", isWarning: true);
            OnNotification?.Invoke("İK ayrıldı! Ücretsiz acil İK adayı hazır.");
        }
        private void HandleResearchStartedLog(ResearchProject p) => LogTelemetry("AR-GE", $"Proje başladı: {p.Kind} -> {GetProductDisplayNameTr(p.TargetProductId)} Sv.{p.TargetLevel}");
        private void HandleLoanTakenLog(ActiveBankLoan l) => LogTelemetry("Kredi", $"Kredi alındı: {l.DisplayName} (+{l.Principal:N0} $, {l.TermPeriods} dönem × {l.GetNextInstallmentAmount():N0} $)");
        private void HandleLoanInstallmentLog(ActiveBankLoan l, int paid) => LogTelemetry("Kredi", $"Kredi taksiti ödendi: -{paid:N0} $ (Kalan: {l.RemainingPeriods}/{l.TermPeriods} dönem)");
        private void HandleLoanClosedLog(ActiveBankLoan l) => LogTelemetry("Kredi", $"Kredi tamamen kapandı: {l.DisplayName} (Toplam ödenen: {l.TotalPaidSoFar:N0} $)");
        private void HandleBuildingUpgradeStartedLog(BuildingUpgradeTask t) => LogTelemetry("Yükseltme", $"Bina yükseltme başladı: {t.BuildingInstanceId} Sv.{t.FromLevel} -> Sv.{t.TargetLevel}");
        private void HandleFactorySiteAddedLog(FactorySiteRecord site) => LogTelemetry("Şirket", $"Yeni bağımsız fabrika açıldı: {site.Name} @ ({site.PlotOriginX},{site.PlotOriginZ}) | Arsa: -{site.LandPurchasePrice:N0} $");
        private void HandleRetailSaleLog(RetailSaleResult sale) => LogTelemetry("Mağaza", $"Fabrika Mağazası günlük satış: {sale.UnitsSold}× {GetProductDisplayNameTr(sale.ProductId)} => +{sale.RevenueEarned:N0} $");
        private void HandleStrikeAcceptedLog(StrikeDemand d) => LogTelemetry("GREV", $"Grev talepleri KABUL EDİLDİ! Üretim başladı. Termin gün: {d.DeadlineDay}", isWarning: true);
        private void HandleStrikeRejectedLog(StrikeDemand d) => LogTelemetry("GREV", "Grev talepleri REDDEDİLDİ! Üretim durmaya devam ediyor.", isWarning: true);

        // ==================== PHASE 4: LOANS, UPGRADES, MULTI-FACTORY & SAVE/LOAD ====================

        public int CalculateCurrentCompanyValue()
        {
            if (Finances == null || Loans == null) return 150_000;
            int buildingResale = _gridSystemView != null
                ? _gridSystemView.CalculateTotalBuildingResaleValue(ScalingBalance.BuildingResaleFactor)
                : 0;

            double machineResale = 0.0;
            if (Production != null)
            {
                for (int i = 0; i < Production.Machines.Count; i++)
                {
                    machineResale += Production.Machines[i].Spec.PurchaseCost * ScalingBalance.MachineResaleFactor;
                }
            }

            int stockCost = (int)Math.Round(
                (RawWarehouse != null ? RawWarehouse.GetTotalStockCostValue() : 0.0) +
                (ShippingWarehouse != null ? ShippingWarehouse.GetTotalStockCostValue() : 0.0));

            return Loans.CalculateCompanyValue(Finances.Cash, buildingResale, (int)Math.Round(machineResale), stockCost);
        }

        public void RecalculatePrestigeAndMilestones()
        {
            if (Progression == null || Finances == null || Hr == null) return;
            MultiFactory?.CheckAndLatchPermanentAutomation(TotalStaffCount);

            Progression.RecalculatePrestige(
                cash: Finances.Cash,
                remainingDebt: Loans != null ? Loans.RemainingLoanPrincipal : 0,
                averageEmployeeHappiness: Hr.GetAverageHappiness(),
                hasSecurity: HasSecurityPostReady || Hr.CountByRole(StaffRole.Security) > 0,
                hasRetailStore: HasRetailStoreReady,
                completedLabCount: ActiveRndLabCount + ActiveProductLabCount + (HasHousingBuildingReady ? 1 : 0));

            Progression.EvaluateMilestones(TotalStaffCount, Finances);
        }

        public bool TryTakeBankLoan(LoanPackageTier tier)
        {
            int val = CompanyValue;
            if (!Loans.TryTakeLoan(tier, val, Finances, out string reason))
            {
                OnNotification?.Invoke(reason);
                return false;
            }

            RecalculatePrestigeAndMilestones();
            NotifyChanged();
            var loan = Loans.ActiveLoan;
            OnNotification?.Invoke($"{loan.DisplayName} kullanıldı (+{loan.Principal:N0} $ · {loan.TermPeriods} dönem × {loan.GetNextInstallmentAmount():N0} $).");
            return true;
        }

        public bool TryStartProductionBuildingUpgrade(string buildingInstanceId)
        {
            if (!BuildingUpgrades.TryStartUpgrade(buildingInstanceId, Finances, Hr.AnnualPriceIndex, out string reason))
            {
                OnNotification?.Invoke(reason);
                return false;
            }

            int nextLvl = BuildingUpgrades.GetLevel(buildingInstanceId) + 1;
            NotifyChanged();
            OnNotification?.Invoke($"Üretim binası Seviye {nextLvl} yükseltmesi başladı (3 gün · makineler durmadan çalışır).");
            return true;
        }

        public bool TryBuyIndependentFactory(int distanceKm = 40)
        {
            if (!MultiFactory.TryBuyIndependentFactory(
                name: $"Fabrika #{MultiFactory.Factories.Count + 1} ({distanceKm} km)",
                distanceFromCenterKm: distanceKm,
                isUnlockedByProgression: Progression.IsSecondFactoryUnlocked,
                finances: Finances,
                priceIndex: Hr.AnnualPriceIndex,
                out var created,
                out string reason))
            {
                OnNotification?.Invoke(reason);
                return false;
            }

            if (_gridSystemView != null)
            {
                Vector3 plotCenter = _gridSystemView.UnlockIndependentFactoryPlot(new GridCoord(created.PlotOriginX, created.PlotOriginZ), 4, 4);
                OnCameraFocusRequested?.Invoke(plotCenter);
            }

            RecalculatePrestigeAndMilestones();
            NotifyChanged();
            OnNotification?.Invoke($"{created.Name} arsası (4×4) açıldı! Kamera yeni sahaya odaklandı (-{created.LandPurchasePrice:N0} $).");
            return true;
        }

        public void FocusFactorySite(string factoryId)
        {
            var site = MultiFactory?.FindFactory(factoryId);
            if (site == null || _gridSystemView == null) return;
            Vector3 center = _gridSystemView.GridToWorldCenter(new GridCoord(site.PlotOriginX, site.PlotOriginZ), new BuildingFootprint(4, 4));
            OnCameraFocusRequested?.Invoke(center);
        }

        public static bool TryPeekSaveSlot(string slot, out SaveGameSnapshot snapshot)
        {
            string path = SaveGameSerializer.GetDefaultSavePath(slot);
            return SaveGameSerializer.TryLoadFromFile(path, out snapshot);
        }

        public static bool TryGetLatestSaveSlot(out string bestSlot, out SaveGameSnapshot bestSnapshot)
        {
            bestSlot = null;
            bestSnapshot = null;
            string[] candidates = { "quicksave", "autosave" };
            DateTime bestTime = DateTime.MinValue;

            for (int i = 0; i < candidates.Length; i++)
            {
                if (TryPeekSaveSlot(candidates[i], out var snap))
                {
                    DateTime t = DateTime.TryParse(snap.SavedAtUtc, out var parsed) ? parsed : DateTime.MinValue;
                    if (bestSnapshot == null || t >= bestTime)
                    {
                        bestTime = t;
                        bestSlot = candidates[i];
                        bestSnapshot = snap;
                    }
                }
            }

            return bestSnapshot != null;
        }

        public bool TryTogglePrimaryFactoryAutomation()
        {
            var site = MultiFactory.FindFactory("factory_1");
            if (site == null) return false;
            bool next = !site.IsAutomated;
            if (!MultiFactory.TrySetFactoryAutomation(site.FactoryId, next, site.AutomationSpendCap, out string reason))
            {
                OnNotification?.Invoke(reason);
                return false;
            }

            NotifyChanged();
            OnNotification?.Invoke($"{site.Name} otomasyonu {(next ? $"açıldı (Tavan: {site.AutomationSpendCap:N0} $/dönem)" : "kapatıldı")}.");
            return true;
        }

        public bool SaveQuickGame(string slot = "quicksave", bool silent = false)
        {
            var snap = BuildSaveSnapshot();
            string path = SaveGameSerializer.GetDefaultSavePath(slot);
            bool ok = SaveGameSerializer.SaveToFile(snap, path);
            LogTelemetry("Kayıt", $"Oyun kaydedildi ({slot}.json): ok={ok} | Nakit={snap.Cash:N0} $ | Bina={snap.Buildings.Count} | Makine={snap.Machines.Count} | Sözleşme={snap.Contracts.Count} | Personel={snap.Employees.Count}");
            if (!silent)
            {
                OnNotification?.Invoke(ok ? $"Oyun kaydedildi ({slot}.json)." : "Kayıt yazılamadı!");
            }
            return ok;
        }

        public bool LoadQuickGame(string slot = "quicksave")
        {
            string path = SaveGameSerializer.GetDefaultSavePath(slot);
            if (!SaveGameSerializer.TryLoadFromFile(path, out var snap))
            {
                OnNotification?.Invoke($"Kayıt dosyası bulunamadı ({slot}.json).");
                return false;
            }

            ApplySaveSnapshot(snap);
            LogTelemetry("Kayıt", $"Oyun yüklendi ({slot}.json): '{CompanyName}' | Gün={snap.TotalDaysElapsed + 1} | Nakit={Finances.Cash:N0} $ | Bina={snap.Buildings.Count} | Makine={Production.Machines.Count} | Sözleşme={Contracts.ActiveContracts.Count} | Personel={Hr.Employees.Count}");
            NotifyChanged();
            OnNotification?.Invoke($"Kayıt yüklendi: {CompanyName} (Gün {snap.TotalDaysElapsed + 1} · {Finances.Cash:N0} $).");
            return true;
        }

        public SaveGameSnapshot BuildSaveSnapshot()
        {
            var date = _timeController != null ? _timeController.Clock.CurrentDate : new CalendarDate(0, 7, 0);
            var snap = new SaveGameSnapshot
            {
                CompanyName = CompanyName,
                ActiveSector = (int)ActiveSector,
                ActiveDifficulty = (int)ActiveDifficulty,
                IsSessionStarted = IsSessionStarted,
                TotalDaysElapsed = date.TotalDaysElapsed,
                CurrentHour = date.Hour,
                CurrentMinute = date.Minute,
                Cash = Finances.Cash,
                ParcelExpansionCount = _parcelExpansionIndex,
                HasActiveLoan = Loans.HasActiveLoan,
                ActiveLoanTier = Loans.HasActiveLoan ? (int)Loans.ActiveLoan.Tier : 0,
                ActiveLoanPeriodsPaid = Loans.HasActiveLoan ? Loans.ActiveLoan.PeriodsPaid : 0,
                ActiveLoanTotalPaid = Loans.HasActiveLoan ? Loans.ActiveLoan.TotalPaidSoFar : 0,
                ActiveLoanRemainingPrincipal = Loans.RemainingLoanPrincipal,
                ClosedLoanCount = Loans.ClosedLoanCount,
                TotalInterestPaid = Loans.TotalInterestPaid,
                TotalDeliveries = Progression.TotalDeliveries,
                OnTimeDeliveries = Progression.OnTimeDeliveries,
                TotalUnitsProduced = Progression.TotalUnitsProduced,
                TotalQualitySum = Progression.TotalQualitySum,
                TotalRevenueEarned = Progression.TotalRevenueEarned,
                CustomerSatisfactionScore = Progression.CustomerSatisfactionScore,
                HasExtraParcel = Progression.HasBoughtFirstExtraParcel,
                HasDiscoveredNewProduct = Progression.HasDiscoveredFirstNewProduct,
                IsStaffTrainingUnlocked = Progression.IsStaffTrainingUnlocked,
                CompletedMilestones = new List<string>(Progression.CompletedMilestoneIds),
                IsAutomationPermanentlyUnlocked = MultiFactory.IsAutomationPermanentlyUnlocked,
                TotalRetailUnitsSold = MultiFactory.TotalRetailUnitsSold,
                TotalRetailRevenue = MultiFactory.TotalRetailRevenue,
                AnnualPriceIndex = Hr.AnnualPriceIndex,
                UnlockedProducts = new List<string>(Research.UnlockedProducts),
                RawStock = RawWarehouse.ExportTotalSnapshot(),
                ShippingStock = ShippingWarehouse.ExportTotalSnapshot()
            };

            foreach (var prodId in Research.UnlockedProducts)
            {
                snap.ProductLevels.Add(new SavedProductLevel { ProductId = prodId, Level = Research.GetProductLevel(prodId) });
            }

            for (int i = 0; i < MultiFactory.Factories.Count; i++)
            {
                var f = MultiFactory.Factories[i];
                snap.Factories.Add(new SavedFactorySite
                {
                    FactoryId = f.FactoryId,
                    Name = f.Name,
                    DistanceFromCenterKm = f.DistanceFromCenterKm,
                    LandPurchasePrice = f.LandPurchasePrice,
                    IsAutomated = f.IsAutomated,
                    AutomationSpendCap = f.AutomationSpendCap,
                    PlotOriginX = f.PlotOriginX,
                    PlotOriginZ = f.PlotOriginZ
                });
            }

            for (int i = 0; i < Production.Machines.Count; i++)
            {
                var m = Production.Machines[i];
                snap.Machines.Add(new SavedMachineRecord
                {
                    InstanceId = m.InstanceId,
                    SpecId = m.Spec.Id,
                    IsPausedByPlayer = m.IsPausedByPlayer
                });
            }

            for (int i = 0; i < Contracts.ActiveContracts.Count; i++)
            {
                var c = Contracts.ActiveContracts[i];
                TryGetOrderForContract(c.ContractId, out var ord);
                snap.Contracts.Add(new SavedContractRecord
                {
                    ContractId = c.ContractId,
                    CustomerName = c.CustomerName,
                    ProductId = c.ProductId,
                    ProductLevel = c.ProductLevel,
                    Quantity = c.Quantity,
                    MinQuality = c.MinQuality,
                    UnitSellPrice = c.UnitSellPrice,
                    DeadlineDay = c.DeadlineDay,
                    IsDelivered = c.IsDelivered,
                    OrderId = ord != null ? ord.OrderId : string.Empty,
                    ProducedGoodCount = ord != null ? ord.ProducedGoodCount : 0,
                    DefectiveCount = ord != null ? ord.DefectiveCount : 0,
                    QualitySum = ord != null ? ord.QualitySumForGoodUnits : 0
                });
            }

            for (int i = 0; i < Production.Orders.Count; i++)
            {
                var o = Production.Orders[i];
                if (!o.IsStockOrder || o.IsCompleted) continue;
                snap.StockOrders.Add(new SavedStockOrderRecord
                {
                    OrderId = o.OrderId,
                    ProductId = o.ProductId,
                    ProductLevel = o.ProductLevel,
                    TargetGoodQuantity = o.TargetGoodQuantity,
                    ProducedGoodCount = o.ProducedGoodCount,
                    DefectiveCount = o.DefectiveCount,
                    QualitySum = o.QualitySumForGoodUnits
                });
            }

            if (_gridSystemView != null)
            {
                foreach (var b in _gridSystemView.Grid.Buildings.Values)
                {
                    bool done = !_gridSystemView.Construction.Records.TryGetValue(b.InstanceId, out var rec) || rec.IsCompleted;
                    snap.Buildings.Add(new SavedBuildingRecord
                    {
                        InstanceId = b.InstanceId,
                        DefinitionId = b.DefinitionId,
                        OriginX = b.Origin.X,
                        OriginZ = b.Origin.Z,
                        RotationDeg = (int)b.Rotation,
                        IsCompleted = done,
                        Level = BuildingUpgrades.GetLevel(b.InstanceId)
                    });
                }
            }

            for (int i = 0; i < Hr.Employees.Count; i++)
            {
                var e = Hr.Employees[i];
                snap.Employees.Add(new SavedEmployeeRecord
                {
                    Id = e.Id,
                    FullName = e.FullName,
                    Role = (int)e.Role,
                    FactoryId = e.FactoryId,
                    AgeYears = e.AgeYears,
                    ServiceDays = e.ServiceDays,
                    ActiveWorkedHours = e.ActiveWorkedHours,
                    PeriodSalary = e.PeriodSalary,
                    Happiness = e.Happiness,
                    Loyalty = e.Stats.Loyalty,
                    Resilience = e.Stats.Resilience,
                    Intelligence = e.Stats.Intelligence,
                    PrimarySkill = e.Stats.PrimarySkill,
                    SecondarySkill = e.Stats.SecondarySkill,
                    TertiarySkill = e.Stats.TertiarySkill
                });
            }

            foreach (BusinessServiceType svc in Enum.GetValues(typeof(BusinessServiceType)))
            {
                if (Hr.IsServiceActive(svc)) snap.ActiveServices.Add((int)svc);
            }

            return snap;
        }

        public void ApplySaveSnapshot(SaveGameSnapshot snap)
        {
            if (snap == null) return;
            CompanyName = string.IsNullOrWhiteSpace(snap.CompanyName) ? "Karo Sanayi A.Ş." : snap.CompanyName;
            ActiveSector = (SectorType)snap.ActiveSector;
            ApplyDifficultyProfile((DifficultyTier)Math.Clamp(snap.ActiveDifficulty, 0, 2), resetCashToStarting: false);
            IsSessionStarted = snap.IsSessionStarted;
            _parcelExpansionIndex = Math.Max(0, snap.ParcelExpansionCount);
            HasExpandedParcel = _parcelExpansionIndex > 0;

            Finances.RestoreCash(snap.Cash);
            _timeController?.Clock.RestoreCalendarState(snap.TotalDaysElapsed, snap.CurrentHour, snap.CurrentMinute);

            ActiveBankLoan restoredLoan = null;
            if (snap.HasActiveLoan)
            {
                var spec = ScalingBalance.GetLoanPackage((LoanPackageTier)snap.ActiveLoanTier);
                restoredLoan = new ActiveBankLoan(spec, snap.ActiveLoanPeriodsPaid, snap.ActiveLoanTotalPaid, snap.ActiveLoanRemainingPrincipal);
            }
            Loans.RestoreState(restoredLoan, snap.ClosedLoanCount, snap.TotalInterestPaid);

            Progression.RestoreState(
                snap.TotalDeliveries,
                snap.OnTimeDeliveries,
                snap.TotalUnitsProduced,
                snap.TotalQualitySum,
                snap.TotalRevenueEarned,
                snap.CustomerSatisfactionScore,
                snap.HasExtraParcel,
                snap.HasDiscoveredNewProduct,
                snap.IsStaffTrainingUnlocked,
                snap.CompletedMilestones);

            var sites = new List<FactorySiteRecord>();
            if (snap.Factories != null)
            {
                for (int i = 0; i < snap.Factories.Count; i++)
                {
                    var sf = snap.Factories[i];
                    int px = sf.PlotOriginX;
                    int pz = sf.PlotOriginZ;
                    if (i > 0 && px == 0 && pz == 0) { px = 10; pz = (i - 1) * 8; }
                    sites.Add(new FactorySiteRecord(sf.FactoryId, sf.Name, sf.DistanceFromCenterKm, sf.LandPurchasePrice, sf.AutomationSpendCap, sf.IsAutomated, px, pz));
                }
            }
            MultiFactory.RestoreState(sites, snap.IsAutomationPermanentlyUnlocked, snap.TotalRetailUnitsSold, snap.TotalRetailRevenue);

            var emps = new List<Employee>();
            if (snap.Employees != null)
            {
                for (int i = 0; i < snap.Employees.Count; i++)
                {
                    var se = snap.Employees[i];
                    var stats = new EmployeeRadarStats(se.Loyalty, se.Resilience, se.Intelligence, se.PrimarySkill, se.SecondarySkill, se.TertiarySkill);
                    var emp = new Employee(se.Id, se.FullName, (StaffRole)se.Role, se.AgeYears, se.PeriodSalary, stats, se.Happiness, se.FactoryId, se.ServiceDays);
                    if (se.ActiveWorkedHours > 0) emp.RecordActiveWorkHours(se.ActiveWorkedHours);
                    emps.Add(emp);
                }
            }
            var svcs = new List<BusinessServiceType>();
            if (snap.ActiveServices != null)
            {
                for (int i = 0; i < snap.ActiveServices.Count; i++) svcs.Add((BusinessServiceType)snap.ActiveServices[i]);
            }
            Hr.RestoreState(emps, svcs, snap.AnnualPriceIndex);

            var levelMap = new Dictionary<string, int>();
            if (snap.ProductLevels != null)
            {
                for (int i = 0; i < snap.ProductLevels.Count; i++) levelMap[snap.ProductLevels[i].ProductId] = snap.ProductLevels[i].Level;
            }
            Research.RestoreState(snap.UnlockedProducts, levelMap);

            RawWarehouse.ClearAndRestoreSnapshot(snap.RawStock);
            ShippingWarehouse.ClearAndRestoreSnapshot(snap.ShippingStock);

            _gridSystemView?.RestoreBuildingsFromSave(snap.Buildings, _parcelExpansionIndex, snap.Factories);
            var bLevels = new Dictionary<string, int>();
            if (_gridSystemView != null && snap.Buildings != null)
            {
                foreach (var placed in _gridSystemView.Grid.Buildings.Values)
                {
                    for (int i = 0; i < snap.Buildings.Count; i++)
                    {
                        var sb = snap.Buildings[i];
                        if (sb.DefinitionId == placed.DefinitionId && sb.OriginX == placed.Origin.X && sb.OriginZ == placed.Origin.Z)
                        {
                            bLevels[placed.InstanceId] = sb.Level;
                            break;
                        }
                    }
                }
            }
            BuildingUpgrades.RestoreState(bLevels, null);
            if (_gridSystemView != null)
            {
                foreach (var kvp in bLevels)
                {
                    _gridSystemView.SetBuildingVisualLevel(kvp.Key, kvp.Value);
                }
            }

            // Restore machines, active contracts & production orders
            Production.ClearMachinesAndOrders();
            _contractToOrderId.Clear();

            if (snap.Machines != null)
            {
                for (int i = 0; i < snap.Machines.Count; i++)
                {
                    var sm = snap.Machines[i];
                    if (sm != null && Catalog.Machines.ContainsKey(sm.SpecId))
                    {
                        var inst = Production.AddMachine(sm.InstanceId, sm.SpecId);
                        inst.IsPausedByPlayer = sm.IsPausedByPlayer;
                        _nextMachineNumber = Math.Max(_nextMachineNumber, i + 2);
                    }
                }
            }

            var restoredContracts = new List<ActiveContract>();
            int maxOrderNum = 0;
            if (snap.Contracts != null)
            {
                for (int i = 0; i < snap.Contracts.Count; i++)
                {
                    var sc = snap.Contracts[i];
                    if (sc == null) continue;
                    var ctr = new ActiveContract(sc.ContractId, sc.CustomerName, sc.ProductId, sc.ProductLevel, sc.Quantity, sc.MinQuality, sc.UnitSellPrice, sc.DeadlineDay);
                    if (sc.IsDelivered) ctr.MarkDelivered();
                    restoredContracts.Add(ctr);

                    if (!sc.IsDelivered)
                    {
                        string ordId = string.IsNullOrEmpty(sc.OrderId) ? $"ord_{_nextOrderNumber++:D4}" : sc.OrderId;
                        int us = ordId.LastIndexOf('_');
                        if (us >= 0 && int.TryParse(ordId.Substring(us + 1), out int parsedOrd) && parsedOrd > maxOrderNum)
                        {
                            maxOrderNum = parsedOrd;
                        }
                        var ord = Production.EnqueueContractOrder(ordId, ctr.ContractId, ctr.ProductId, ctr.Quantity, ctr.ProductLevel, ctr.MinQuality);
                        ord.RestoreProgress(sc.ProducedGoodCount, sc.DefectiveCount, sc.QualitySum);
                        _contractToOrderId[ctr.ContractId] = ordId;
                        if (ord.ProducedGoodCount > 0)
                        {
                            int toReserve = Math.Min(ord.ProducedGoodCount, ShippingWarehouse.GetUnreservedQuantity(ctr.ProductId));
                            if (toReserve > 0)
                            {
                                ShippingWarehouse.TryReserve(ord.OrderId, ctr.ProductId, toReserve);
                            }
                        }
                    }
                }
            }
            _nextOrderNumber = Math.Max(_nextOrderNumber, maxOrderNum + 1);
            Contracts.ClearAndRestoreContracts(restoredContracts, snap.TotalDeliveries, snap.OnTimeDeliveries);
            _starterInquirySpawned = snap.TotalDeliveries > 0 || restoredContracts.Count > 0;

            if (snap.StockOrders != null)
            {
                for (int i = 0; i < snap.StockOrders.Count; i++)
                {
                    var so = snap.StockOrders[i];
                    if (so == null) continue;
                    var ord = Production.EnqueueStockOrder(so.OrderId, so.ProductId, so.TargetGoodQuantity, so.ProductLevel);
                    ord.RestoreProgress(so.ProducedGoodCount, so.DefectiveCount, so.QualitySum);
                }
            }

            SyncHrEffectsToSystems();
            RecalculatePrestigeAndMilestones();
            Tutorial.SyncFromLoadedGame(BuildTutorialSnapshot());
        }

        private void HandleBuildingUpgradeCompleted(string buildingInstanceId, int newLevel)
        {
            _gridSystemView?.SetBuildingVisualLevel(buildingInstanceId, newLevel);
            LogTelemetry("Yükseltme", $"Üretim binası yükseltildi: {buildingInstanceId} => Seviye {newLevel} ({ScalingBalance.GetSlotsForLevel(newLevel)} makine yeri)");
            OnNotification?.Invoke($"Üretim binası Seviye {newLevel} oldu ({ScalingBalance.GetSlotsForLevel(newLevel)} makine yeri)!");
            NotifyChanged();
        }

        private void HandleMilestoneCompleted(MilestoneDefinition milestone)
        {
            LogTelemetry("Başarım", $"Kilometre Taşı tamamlandı: {milestone.Title} (+{milestone.CashReward:N0} $)");
            OnNotification?.Invoke($"Kilometre Taşı: {milestone.Title}! (+{milestone.CashReward:N0} $ ödül)");
            NotifyChanged();
        }

        private void HandlePermanentAutomationUnlocked()
        {
            LogTelemetry("Şirket", "201+ personele ulaşıldı! Tesis bazlı otomasyon KALICI açıldı!");
            OnNotification?.Invoke("201+ personele ulaşıldı! Tesis bazlı otomasyon kalıcı olarak açıldı!");
            NotifyChanged();
        }

        // ==================== PHASE 5: STRIKE NEGOTIATION & UNUSUAL EVENTS ====================

        public bool AcceptStrikeDemands()
        {
            int day = _timeController != null ? _timeController.Clock.CurrentDate.TotalDaysElapsed : 0;
            if (Strike == null || !Strike.AcceptDemands(day, Hr)) return false;

            _timeController?.Clock.ClearCriticalAlert("factory_strike");
            SyncHrEffectsToSystems();
            RecalculatePrestigeAndMilestones();
            NotifyChanged();
            OnNotification?.Invoke($"Grev talepleri kabul edildi! Üretim yeniden başladı (Termin: {EventsBalance.StrikeDeadlineDays} gün).");
            return true;
        }

        public bool RejectStrikeDemands()
        {
            if (Strike == null || !Strike.RejectDemands(Hr)) return false;

            SyncHrEffectsToSystems();
            RecalculatePrestigeAndMilestones();
            NotifyChanged();
            OnNotification?.Invoke("Grev talepleri reddedildi! Üretim durmaya devam ediyor ve moral düştü.");
            return true;
        }

        private void HandleStrikeStarted(StrikeDemand demand)
        {
            LogTelemetry("GREV", $"GREV BAŞLADI! Sebep: {demand.ReasonSummary} | Termin Gün: {demand.DeadlineDay} | Talepler: {demand.BuildDemandSummaryTr().Replace("\n", " ")}", isWarning: true);
            _timeController?.Clock.RequestCriticalPause("factory_strike");
            OnNotification?.Invoke("GREV BAŞLADI! Üretim durdu — üstteki pankarta tıklayarak talepleri incele.");
            NotifyChanged();
        }

        private void HandleStrikeFulfilled()
        {
            LogTelemetry("GREV", "Grev taahhüdü zamanında yerine getirildi! Çalışan morali yükseldi.");
            _timeController?.Clock.ClearCriticalAlert("factory_strike");
            OnNotification?.Invoke("Grev taahhüdü zamanında yerine getirildi! Çalışan morali yükseldi.");
            NotifyChanged();
        }

        private void HandleStrikeBreached(StrikeDemand demand)
        {
            LogTelemetry("GREV", "Grev termininde söz tutulmadı! Fabrika yeniden greve çıktı!", isWarning: true);
            OnNotification?.Invoke("KRİTİK: Grev termininde söz tutulmadı! Fabrika yeniden greve çıktı!");
            NotifyChanged();
        }

        private void HandleStrikeEndedNaturally()
        {
            LogTelemetry("GREV", "Çalışan morali toparlandığı için grev kendiliğinden sona erdi.");
            _timeController?.Clock.ClearCriticalAlert("factory_strike");
            OnNotification?.Invoke("Çalışan morali toparlandığı için grev kendiliğinden sona erdi!");
            NotifyChanged();
        }

        private void HandleUnusualEventTriggered(UnusualEventRecord rec)
        {
            if (rec == null) return;
            LogTelemetry("OLAY", $"{rec.Title} | Net Kayıp: -{rec.NetFinancialLoss:N0} $ | Önleme: {(rec.WasMitigated ? "Evet" : "Hayır")} | {rec.Description}", isWarning: true);
            OnNotification?.Invoke($"OLAY — {rec.Title}: {rec.Description}");
            RecalculatePrestigeAndMilestones();
            NotifyChanged();
        }

        private void HandleOrderCompleted(ProductionOrder order)
        {
            var prod = Catalog.Products[order.ProductId];
            LogTelemetry("Üretim", $"Sipariş tamamlandı: {order.OrderId} ({prod.DisplayName} × {order.ProducedGoodCount} sağlam, {order.DefectiveCount} hurda, Ort. Kalite: {order.AverageProducedQuality})");
            OnNotification?.Invoke($"{order.TargetGoodQuantity} adet {prod.DisplayName} üretimi tamamlandı! Teslim edebilirsin.");
            NotifyChanged();
        }

        public TutorialSnapshot BuildTutorialSnapshot()
        {
            int placedStarters = 0;
            if (_gridSystemView != null)
            {
                bool hasAdmin = false, hasProd = false, hasRaw = false, hasShip = false;
                foreach (var b in _gridSystemView.Grid.Buildings.Values)
                {
                    if (b.DefinitionId == "admin_office") hasAdmin = true;
                    else if (b.DefinitionId == "production") hasProd = true;
                    else if (b.DefinitionId == "raw_warehouse") hasRaw = true;
                    else if (b.DefinitionId == "shipping_warehouse") hasShip = true;
                }
                if (hasAdmin) placedStarters++;
                if (hasProd) placedStarters++;
                if (hasRaw) placedStarters++;
                if (hasShip) placedStarters++;
            }

            int completedStarters =
                (HasAdminOfficeReady ? 1 : 0) +
                (HasProductionReady ? 1 : 0) +
                (HasRawWarehouseReady ? 1 : 0) +
                (HasShippingWarehouseReady ? 1 : 0);

            return new TutorialSnapshot(
                placedStarterCount: placedStarters,
                completedStarterCount: completedStarters,
                staffCount: TotalStaffCount,
                machineCount: Production != null ? Production.Machines.Count : 0,
                rawWarehouseUsedVolume: RawWarehouse != null ? RawWarehouse.UsedVolume : 0,
                activeContractCount: Contracts != null ? Contracts.ActiveContracts.Count : 0,
                completedDeliveriesCount: Contracts != null ? Contracts.CompletedDeliveriesCount : 0);
        }

        private void EvaluateTutorialProgress()
        {
            if (IsSessionStarted && Tutorial.IsActive)
            {
                Tutorial.Evaluate(BuildTutorialSnapshot());
            }
        }

        private void HandleTutorialCompleted()
        {
            OnNotification?.Invoke(Loc.Get("tut.completed_toast"));
        }

        private void NotifyChanged()
        {
            EvaluateTutorialProgress();
            OnSessionStateChanged?.Invoke();
        }

        public static string GetStaffRoleDisplayNameTr(StaffRole role)
        {
            string key = $"role.{role}";
            string loc = Loc.Get(key);
            return loc != key ? loc : role.ToString();
        }

        public static string GetServiceDisplayNameTr(BusinessServiceType service)
        {
            string key = $"svc.{service}";
            string loc = Loc.Get(key);
            return loc != key ? loc : service.ToString();
        }

        public static string GetProductDisplayNameTr(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return string.Empty;
            string key = $"prod.{productId}";
            string loc = Loc.Get(key);
            return loc != key ? loc : productId;
        }
    }
}
