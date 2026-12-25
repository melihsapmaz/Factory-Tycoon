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
        public event Action<EndgameOutcome> OnEndgameTriggered;
        public event Action<AchievementDefinition> OnAchievementUnlocked;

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
        public SimulationHistoryTracker History { get; } = new SimulationHistoryTracker();
        public AchievementTracker Achievements { get; private set; }

        public string CompanyName { get; private set; } = "Karo Sanayi A.Ş.";
        public SectorType ActiveSector { get; private set; } = SectorType.HomeAppliances;
        public DifficultyTier ActiveDifficulty { get; private set; } = DifficultyTier.Normal;
        public GameScenarioId ActiveScenario { get; private set; } = GameScenarioId.Sandbox;
        public bool IsEndlessMode { get; private set; }
        public EndgameOutcome CurrentEndgameOutcome { get; private set; } = EndgameOutcome.None;
        public int ConsecutiveInsolventDays { get; private set; }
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
        private bool _starterInquirySpawned;
        private int _hourlyGoodProduced;
        private int _hourlyDefectProduced;
        private int _dailyGoodProduced;
        private int _dailyDefectProduced;
        private int _dailyQualitySum;
        private int _periodGoodProduced;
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
            Achievements = new AchievementTracker(usePlayerPrefs: true);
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
            History.Reset(Finances.Cash, CompanyValue, TotalStaffCount, Happiness, Prestige);

            if (_gridSystemView != null)
            {
                _gridSystemView.BindExternalFinances(Finances);
                _gridSystemView.SetExternalPlacementGate(CheckBuildingPlacementGate);
            }
        }

        public string CheckBuildingPlacementGate(BuildingDefinition def)
        {
            if (def == null || Progression == null || ScalingBalance == null) return null;
            if ((def.Id == "rnd_lab" || def.Id == "product_lab") && !Progression.IsRndBuildingUnlocked)
            {
                return Loc.Bi(
                    $"AR-GE ve ÜR-GE binaları için Prestij {ScalingBalance.UnlockRndMinPrestige}+ (mevcut: {Prestige}) ve {Loc.FormatCash(ScalingBalance.UnlockRndMinCash)} nakit gerekir!",
                    $"R&D and Product Labs unlock at Prestige {ScalingBalance.UnlockRndMinPrestige}+ (current: {Prestige}) and {Loc.FormatCash(ScalingBalance.UnlockRndMinCash)} cash!");
            }
            return null;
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
            Progression.OnRndLabsUnlocked += HandleRndLabsUnlocked;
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
            Tutorial.OnTutorialCompleted -= HandleTutorialCompleted;
            Tutorial.OnTutorialCompleted += HandleTutorialCompleted;
            Achievements.OnAchievementUnlocked -= HandleAchievementUnlocked;
            Achievements.OnAchievementUnlocked += HandleAchievementUnlocked;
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
            Progression.OnRndLabsUnlocked -= HandleRndLabsUnlocked;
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
            Achievements.OnAchievementUnlocked -= HandleAchievementUnlocked;
        }

        public void StartNewSession(string companyName, SectorType sector, DifficultyTier difficulty = DifficultyTier.Normal, GameScenarioId scenario = GameScenarioId.Sandbox)
        {
            CompanyName = string.IsNullOrWhiteSpace(companyName) ? "Karo Sanayi A.Ş." : companyName.Trim();
            ActiveSector = sector;
            ActiveScenario = scenario;
            IsEndlessMode = false;
            CurrentEndgameOutcome = EndgameOutcome.None;
            ConsecutiveInsolventDays = 0;

            ApplyDifficultyProfile(difficulty, resetCashToStarting: true);

            // Apply Scenario rules (Debt Turnaround / Race to 500k / Quality Master)
            var scSpec = ScenarioCatalog.Get(scenario);
            if (scSpec.StartingCashOverride.HasValue)
            {
                Finances.RestoreCash(scSpec.StartingCashOverride.Value);
            }
            if (scSpec.StartsWithDebtLoan)
            {
                var debtLoanSpec = ScalingBalance.GetLoanPackage(LoanPackageTier.Medium);
                Loans.RestoreState(new ActiveBankLoan(debtLoanSpec), closedLoanCount: 0, totalInterestPaid: 0);
            }
            else
            {
                Loans.RestoreState(null, closedLoanCount: 0, totalInterestPaid: 0);
            }
            if (scSpec.StartingMoraleOverride != 80 && Hr != null)
            {
                for (int i = 0; i < Hr.Employees.Count; i++)
                {
                    Hr.Employees[i].SetHappiness(scSpec.StartingMoraleOverride);
                }
            }

            _selectedProductId = ActiveStarterProductId;
            IsSessionStarted = true;
            _dailyGoodProduced = 0;
            _dailyDefectProduced = 0;
            _dailyQualitySum = 0;
            _periodGoodProduced = 0;
            RecalculatePrestigeAndMilestones();
            History.Reset(Finances.Cash, CompanyValue, TotalStaffCount, Happiness, Prestige);
            Tutorial.ResetForNewGame();
            LogTelemetry("Oturum", $"Yeni oyun başladı: '{CompanyName}' | Senaryo: {scSpec.Title} | Sektör: {sector} | Zorluk: {GetDifficultyDisplayNameTr(difficulty)} | Başlangıç Nakit: {Finances.Cash:N0} $");
            NotifyChanged();
            OnNotification?.Invoke(Loc.Bi(
                $"{CompanyName} ({scSpec.Title} · {GetDifficultyDisplayNameTr(difficulty)}) kuruldu! Hedef: {scSpec.GoalSummary}",
                $"{CompanyName} ({scSpec.Title} · {GetDifficultyDisplayNameTr(difficulty)}) founded! Goal: {scSpec.GoalSummary}"));
        }

        public void ContinueInEndlessMode()
        {
            IsEndlessMode = true;
            CurrentEndgameOutcome = EndgameOutcome.None;
            NotifyChanged();
            OnNotification?.Invoke(Loc.Bi(
                "Sonsuz Mod aktif! Sanayi imparatorluğunu dilediğin kadar büyütebilirsin.",
                "Endless Mode active! Keep expanding your industrial empire!"));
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
            Tutorial.OnTutorialCompleted -= HandleTutorialCompleted;
            Tutorial.OnTutorialCompleted += HandleTutorialCompleted;
            OnSubsystemsRebuilt?.Invoke();
        }

        // ==================== HR ACTIONS ====================

        public bool TryHireStarterCrew()
        {
            if (!HasAdminOfficeReady)
            {
                OnNotification?.Invoke(Loc.Bi("Ekip işe almak için önce İdari Ofis inşaatı tamamlanmalı.", "Finish building the Admin Office before hiring staff."));
                return false;
            }

            if (Hr.Employees.Count >= 8)
            {
                OnNotification?.Invoke(Loc.Bi("8 kişilik başlangıç kadrosu zaten kurulu.", "Starter crew of 8 is already hired."));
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

            if (Finances.Cash <= ScenarioEndgameEvaluator.BankruptcyCashThreshold && Loans != null && Loans.HasActiveLoan)
            {
                ConsecutiveInsolventDays++;
            }
            else
            {
                ConsecutiveInsolventDays = 0;
            }

            SyncHrEffectsToSystems();
            RecalculatePrestigeAndMilestones();
            EvaluateEndgame();
            NotifyChanged();
            OnNotification?.Invoke(Loc.Bi(
                $"8 kişilik başlangıç kadrosu kuruldu ({Loc.FormatCash(Hr.GetTotalPeriodPayroll())}/dönem).",
                $"Starter crew of 8 hired ({Loc.FormatCash(Hr.GetTotalPeriodPayroll())}/per)."));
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
                OnNotification?.Invoke(Loc.Bi("Operatör işe almak için önce İdari Ofis tamamlanmalı.", "Finish the Admin Office before hiring operators."));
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
                OnNotification?.Invoke(Loc.Bi("Yeni personel işe almak için önce İdari Ofis tamamlanmalı.", "Finish the Admin Office before hiring new staff."));
                return false;
            }

            if (index < 0 || index >= Hr.CandidatePool.Count) return false;
            var cand = Hr.CandidatePool[index];
            Hr.HireEmployee(cand);
            SyncHrEffectsToSystems();
            NotifyChanged();
            OnNotification?.Invoke(Loc.Bi(
                $"{cand.FullName} işe alındı ({Loc.FormatCash(cand.PeriodSalary)}/dönem).",
                $"Hired {cand.FullName} ({Loc.FormatCash(cand.PeriodSalary)}/per)."));
            return true;
        }

        public void ToggleService(BusinessServiceType service)
        {
            bool next = !Hr.IsServiceActive(service);
            Hr.SetServiceActive(service, next);
            NotifyChanged();
            OnNotification?.Invoke(Loc.Bi(
                $"{GetServiceDisplayNameTr(service)} {(next ? "açıldı" : "kapatıldı")}.",
                $"{GetServiceDisplayNameTr(service)} {(next ? "enabled" : "disabled")}."));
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
                OnNotification?.Invoke(Loc.Bi(
                    $"Yıl {year} için {updated} çalışana %{capped:0.#} yıllık zam uygulandı.",
                    $"Applied {capped:0.#}% annual raise to {updated} staff for Year {year}."));
            }
            else
            {
                OnNotification?.Invoke(Loc.Bi(
                    $"Yıl {year} zamları zaten uygulanmış (yılda 1 kez, maks. %{HrBalance.MaxAnnualRaisePercent:0.#}).",
                    $"Year {year} raises already applied (once per year, max {HrBalance.MaxAnnualRaisePercent:0.#}%)."));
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
            string sevText = severancePaid > 0
                ? Loc.Bi($" (Kıdem tazminatı: -{Loc.FormatCash(severancePaid)})", $" (Severance: -{Loc.FormatCash(severancePaid)})")
                : Loc.Bi(" (Kıdem tazminatı yok)", " (No severance)");
            OnNotification?.Invoke(Loc.Bi($"{name} işten çıkarıldı.{sevText}", $"{name} dismissed.{sevText}"));
            return true;
        }

        // ==================== RESEARCH ACTIONS ====================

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
                OnNotification?.Invoke(Loc.Bi("AR-GE başlatmak için önce bir AR-GE Binası (2×2) kurmalısın.", "Build an R&D Lab (2×2) first to start research."));
                return false;
            }

            string nextId = GetNextAvailableRndProductId();
            if (string.IsNullOrEmpty(nextId))
            {
                OnNotification?.Invoke(Loc.Bi("Bu sektördeki tüm AR-GE ürünleri keşfedildi veya araştırılıyor.", "All R&D products in this sector are unlocked or being researched."));
                return false;
            }

            if (Research.TryStartRndProject(nextId, Finances, ActiveRndLabCount, out var proj))
            {
                NotifyChanged();
                OnNotification?.Invoke(Loc.Bi(
                    $"AR-GE başladı: {GetProductDisplayNameTr(nextId)} ({HrBalance.DefaultRndDurationDays} gün, -{Loc.FormatCash(HrBalance.DefaultRndProjectCost)}).",
                    $"R&D started: {GetProductDisplayNameTr(nextId)} ({HrBalance.DefaultRndDurationDays}d, -{Loc.FormatCash(HrBalance.DefaultRndProjectCost)})."));
                return true;
            }

            OnNotification?.Invoke(Loc.Bi("AR-GE başlatılamadı (yetersiz nakit veya laboratuvar dolu).", "Could not start R&D (insufficient cash or lab busy)."));
            return false;
        }

        public bool TryStartStarterProductUpgrade()
        {
            if (ActiveProductLabCount <= 0)
            {
                OnNotification?.Invoke(Loc.Bi("ÜR-GE başlatmak için önce bir ÜR-GE Binası (2×2) kurmalısın.", "Build a Product Lab (2×2) first to upgrade products."));
                return false;
            }

            string prodId = SelectedProductId;
            int curLvl = Research.GetProductLevel(prodId);
            if (curLvl >= HrBalance.MaxProductLevel)
            {
                OnNotification?.Invoke(Loc.Bi(
                    $"{GetProductDisplayNameTr(prodId)} zaten maksimum seviyede (Seviye {curLvl}).",
                    $"{GetProductDisplayNameTr(prodId)} is already at max level (Lv.{curLvl})."));
                return false;
            }

            if (Research.TryStartProductUpgrade(prodId, Finances, ActiveProductLabCount, out _))
            {
                NotifyChanged();
                OnNotification?.Invoke(Loc.Bi(
                    $"ÜR-GE başladı: {GetProductDisplayNameTr(prodId)} Seviye {curLvl + 1} ({HrBalance.DefaultProductUpgradeDurationDays} gün).",
                    $"Product upgrade started: {GetProductDisplayNameTr(prodId)} Lv.{curLvl + 1} ({HrBalance.DefaultProductUpgradeDurationDays}d)."));
                return true;
            }

            OnNotification?.Invoke(Loc.Bi("ÜR-GE başlatılamadı (yetersiz nakit veya laboratuvar dolu).", "Could not start product upgrade (insufficient cash or lab busy)."));
            return false;
        }

        // ==================== PRODUCTION, SUPPLY & CONTRACT ACTIONS ====================

        public bool TryBuyMachine(MachineTier tier)
        {
            if (!HasProductionReady)
            {
                OnNotification?.Invoke(Loc.Bi("Makine almak için önce Üretim Binası tamamlanmalı.", "Finish the Production Hall before buying machines."));
                return false;
            }

            if (Production.Machines.Count >= MachineSlotCapacity)
            {
                OnNotification?.Invoke(Loc.Bi(
                    $"Makine kapasitesi dolu ({Production.Machines.Count}/{MachineSlotCapacity}).",
                    $"Machine capacity full ({Production.Machines.Count}/{MachineSlotCapacity})."));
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
                OnNotification?.Invoke(Loc.Bi(
                    $"Yetersiz nakit ({Loc.FormatCash(spec.PurchaseCost)} gerekli).",
                    $"Insufficient funds ({Loc.FormatCash(spec.PurchaseCost)} required)."));
                return false;
            }

            Production.AddMachine($"m_{_nextMachineNumber++:D3}", spec.Id);
            SyncHrEffectsToSystems();
            NotifyChanged();

            string machineName = GetMachineDisplayName(spec);
            if (Finances.Cash < Balance.RecommendedMachineReserve)
            {
                OnNotification?.Invoke(Loc.Bi(
                    $"{machineName} alındı! Uyarı: Nakit önerilen {Loc.FormatCash(Balance.RecommendedMachineReserve)} rezervin altında.",
                    $"Purchased {machineName}! Warning: Cash is below recommended {Loc.FormatCash(Balance.RecommendedMachineReserve)} reserve."));
            }
            else
            {
                OnNotification?.Invoke(Loc.Bi(
                    $"{machineName} kuruldu ({spec.DailyOutputAtFullStaff} adet/gün).",
                    $"Installed {machineName} ({spec.DailyOutputAtFullStaff} pcs/day)."));
            }
            return true;
        }

        public bool TryBuyPartsForUnits(int unitCount)
        {
            if (!HasRawWarehouseReady)
            {
                OnNotification?.Invoke(Loc.Bi("Parça almak için önce Parça Deposu tamamlanmalı.", "Finish the Raw Warehouse before ordering parts."));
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
                OnNotification?.Invoke(Loc.Bi(
                    $"Parça deposunda yeterli alan yok ({totalVolume} birim gerekli, boş: {RawWarehouse.FreeVolume}).",
                    $"Not enough Raw Warehouse space ({totalVolume} needed, free: {RawWarehouse.FreeVolume})."));
                return false;
            }

            if (!Finances.TrySpend(totalCost, $"BuyParts:{unitCount}x{product.Id}"))
            {
                OnNotification?.Invoke(Loc.Bi(
                    $"Yetersiz nakit ({Loc.FormatCash(totalCost)} gerekli).",
                    $"Insufficient funds ({Loc.FormatCash(totalCost)} required)."));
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
            string prodName = GetProductDisplayNameTr(product.Id);
            OnNotification?.Invoke(Loc.Bi(
                $"{unitCount} adet {prodName} için parça alındı (-{Loc.FormatCash(totalCost)}).",
                $"Ordered parts for {unitCount}× {prodName} (-{Loc.FormatCash(totalCost)})."));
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
                OnNotification?.Invoke(Loc.Bi(
                    $"{GetProductDisplayNameTr(prodId)} üretmek için önce bu ürüne ait bir makine satın alınmalı.",
                    $"Buy a machine for {GetProductDisplayNameTr(prodId)} first before queueing production."));
                return false;
            }

            string orderId = $"stk_{_nextOrderNumber++:D4}";
            int prodLevel = Math.Max(1, Research.GetProductLevel(prodId));
            Production.EnqueueStockOrder(orderId, prodId, quantity, prodLevel);
            NotifyChanged();

            int fixedWarning = EstimatedPeriodPayroll + Balance.BaseOtherFixedExpenses + EstimatedPeriodServicesCost;
            if (Finances.Cash < fixedWarning)
            {
                OnNotification?.Invoke(Loc.Bi(
                    $"Stok emri eklendi ({quantity}× {GetProductDisplayNameTr(prodId)}). Uyarı: Nakit 1 dönemlik sabit giderin ({Loc.FormatCash(fixedWarning)}) altında!",
                    $"Queued stock order ({quantity}× {GetProductDisplayNameTr(prodId)}). Warning: Cash is below 1 period's fixed costs ({Loc.FormatCash(fixedWarning)})!"));
            }
            else
            {
                OnNotification?.Invoke(Loc.Bi(
                    $"{quantity} adet {GetProductDisplayNameTr(prodId)} stok üretim emri kuyruğa eklendi.",
                    $"Queued stock order for {quantity}× {GetProductDisplayNameTr(prodId)}."));
            }
            return true;
        }

        public ContractInquiry RequestNewCustomerInquiry()
        {
            if (!HasAdminOfficeReady)
            {
                OnNotification?.Invoke(Loc.Bi("Müşteri bulmak için önce İdari Ofis tamamlanmalı.", "Finish the Admin Office before finding customers."));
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

            LastNegotiationFeedback = Loc.Bi(
                $"Pazarlık başladı ({patience} tur sabır). Müşteri fiyatını gizli tutuyor.",
                $"Negotiation started ({patience} rounds patience). Customer budget is hidden.");
            NotifyChanged();
            string locProd = GetProductDisplayNameTr(product.Id);
            OnNotification?.Invoke(Loc.Bi(
                $"Yeni müşteri talebi: {CurrentInquiry.CustomerName} ({qty}× {locProd}, Sv.{prodLevel}).",
                $"New customer inquiry: {CurrentInquiry.CustomerName} ({qty}× {locProd}, Lv.{prodLevel})."));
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
                LastNegotiationFeedback = Loc.Bi(
                    $"Anlaşma sağlandı! {signed.CustomerName} × {Loc.FormatCash(signed.UnitSellPrice)}/adet (+%{marginPercent}).",
                    $"Deal signed! {signed.CustomerName} × {Loc.FormatCash(signed.UnitSellPrice)}/pc (+{marginPercent}%).");
                CurrentInquiry = null;
                OnNotification?.Invoke(Loc.Bi(
                    $"Sözleşme imzalandı! {signed.Quantity} adet × {Loc.FormatCash(signed.UnitSellPrice)} = {Loc.FormatCash(signed.TotalRevenue)}",
                    $"Contract signed! {signed.Quantity} pcs × {Loc.FormatCash(signed.UnitSellPrice)} = {Loc.FormatCash(signed.TotalRevenue)}"));
            }
            else if (outcome == NegotiationOutcome.RejectedRetry)
            {
                LastNegotiationFeedback = Loc.Bi(
                    $"Teklifin ({Loc.FormatCash(proposedPrice)}/adet, +%{marginPercent}) reddedildi! Daha düşük marj dene (Kalan sabır: {CurrentInquiry.RemainingPatience}).",
                    $"Offer ({Loc.FormatCash(proposedPrice)}/pc, +{marginPercent}%) rejected! Try a lower margin (Patience left: {CurrentInquiry.RemainingPatience}).");
                OnNotification?.Invoke(Loc.Bi(
                    $"Teklif ({Loc.FormatCash(proposedPrice)}) yüksek bulundu! Kalan sabır: {CurrentInquiry.RemainingPatience}",
                    $"Offer ({Loc.FormatCash(proposedPrice)}) was too high! Patience left: {CurrentInquiry.RemainingPatience}"));
            }
            else
            {
                LastNegotiationFeedback = Loc.Bi(
                    $"Müşteri {Loc.FormatCash(proposedPrice)}/adet (+%{marginPercent}) teklifini fazla bularak masadan kalktı!",
                    $"Customer walked away from your {Loc.FormatCash(proposedPrice)}/pc (+{marginPercent}%) offer!");
                OnNotification?.Invoke(Loc.Bi("Müşteri pazarlıktan çekildi. Yeni müşteri arayabilirsin.", "Customer walked away. Find a new customer."));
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
                string fleetTag = shippingDiscount > 0.01 ? Loc.Bi($" · Filo -%{shippingDiscount * 100:0}", $" · Fleet -{shippingDiscount * 100:0}%") : "";
                OnNotification?.Invoke(Loc.Bi(
                    $"Teslimat tamamlandı! Net tahsilat: +{Loc.FormatCash(net)}{fleetTag} · Prestij: {Prestige}",
                    $"Delivery complete! Net collected: +{Loc.FormatCash(net)}{fleetTag} · Prestige: {Prestige}"));
            }
            else
            {
                OnNotification?.Invoke(Loc.Bi("Teslimat için üretim henüz tamamlanmadı.", "Production is not yet complete for delivery."));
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
                    OnNotification?.Invoke(Loc.Bi(
                        "UYARI: Depoda hammadde bitti! Oyun duraklatıldı — Tedarik ekranından yeni parça al.",
                        "WARNING: Raw materials depleted! Game paused — order parts from the Supply tab."));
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

            ProcessAutomatedFactoriesDaily();

            if (Finances.Cash <= ScenarioEndgameEvaluator.BankruptcyCashThreshold && Loans != null && Loans.HasActiveLoan)
            {
                ConsecutiveInsolventDays++;
            }
            else
            {
                ConsecutiveInsolventDays = 0;
            }

            SyncHrEffectsToSystems();
            RecalculatePrestigeAndMilestones();
            EvaluateEndgame();

            int avgDailyQual = _dailyGoodProduced > 0 ? (int)Math.Round((double)_dailyQualitySum / _dailyGoodProduced) : 0;
            History.RecordDaily(new DailyHistorySample
            {
                DayNumber = date.TotalDaysElapsed + 1,
                Cash = Finances.Cash,
                CompanyValue = CompanyValue,
                GoodUnitsProduced = _dailyGoodProduced,
                DefectiveUnitsProduced = _dailyDefectProduced,
                AverageQuality = avgDailyQual,
                StaffCount = TotalStaffCount,
                Happiness = Happiness,
                Prestige = Prestige
            });
            _dailyGoodProduced = 0;
            _dailyDefectProduced = 0;
            _dailyQualitySum = 0;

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
            int totalPeriodExpenses = result.PartsCost + result.ElectricityCost + result.ShippingCost
                + result.PayrollCost + result.OtherFixedCost + result.TaxPaid + loanInstallment;
            History.RecordPeriod(new PeriodHistorySample
            {
                Year = date.Year,
                Period = Math.Max(1, date.Period > 1 ? date.Period - 1 : SimulationClock.PeriodsPerYear),
                Revenue = result.Revenue,
                TotalExpenses = totalPeriodExpenses,
                NetProfit = result.NetProfit - loanInstallment,
                EndingCash = Finances.Cash,
                EndingCompanyValue = CompanyValue,
                UnitsProduced = _periodGoodProduced
            });
            _periodGoodProduced = 0;

            OnPeriodSettled?.Invoke(result);
            string loanNote = loanInstallment > 0 ? Loc.Bi($" · Kredi: -{Loc.FormatCash(loanInstallment)}", $" · Loan: -{Loc.FormatCash(loanInstallment)}") : string.Empty;
            LogTelemetry("Dönem Sonu", $"Gelir: +{result.Revenue:N0} $ | Parça: -{result.PartsCost:N0} $ | Elektrik: -{result.ElectricityCost:N0} $ | Sevkiyat: -{result.ShippingCost:N0} $ | Maaş+Sabit: -{result.PayrollCost + result.OtherFixedCost:N0} $ | Vergi: -{result.TaxPaid:N0} $ (Teşvik -%{taxDiscount * 100:0.#}) | Net Kâr: {result.NetProfit:N0} ${loanNote} | Kasa: {Finances.Cash:N0} $");
            OnNotification?.Invoke(Loc.Bi(
                $"Dönem kapandı! Net Kâr: {Loc.FormatCash(result.NetProfit)} (Vergi: {Loc.FormatCash(result.TaxPaid)}{loanNote})",
                $"Period settled! Net Profit: {Loc.FormatCash(result.NetProfit)} (Tax: {Loc.FormatCash(result.TaxPaid)}{loanNote})"));

            SaveQuickGame("autosave", silent: true);

            if (Finances.IsNegative && _timeController != null)
            {
                _timeController.Clock.RequestCriticalPause("cash_negative");
                OnNotification?.Invoke(Loc.Bi(
                    "KRİTİK: Nakit eksiye düştü! Kurtarma için Finans sekmesinden Küçük Kredi alabilirsin.",
                    "CRITICAL: Cash is negative! Take a Small Loan from the Finance tab to recover."));
            }

            NotifyChanged();
        }

        private void HandleYearPassed(CalendarDate date)
        {
            double rate = Hr.RollAnnualMarketInflation();
            LogTelemetry("Yıl Sonu", $"Yıl {date.Year} başladı | Enflasyon: +%{rate * 100:0} | Fiyat Endeksi: {Hr.AnnualPriceIndex:0.00}x");
            OnNotification?.Invoke(Loc.Bi(
                $"Yıl {date.Year} başladı! Piyasa artışı +%{rate * 100:0} (Fiyat Endeksi: {Hr.AnnualPriceIndex:0.00}x). İK'dan yıllık zam verebilirsin.",
                $"Year {date.Year} started! Market inflation +{rate * 100:0}% (Price Index: {Hr.AnnualPriceIndex:0.00}x). You can grant annual raises in HR."));
            NotifyChanged();
        }

        private void HandleEmployeeDeparted(Employee emp, string reason)
        {
            SyncHrEffectsToSystems();
            string locReason = reason == "Retired"
                ? Loc.Bi("emekli oldu", "retired")
                : reason == "Resigned"
                    ? Loc.Bi("istifa etti", "resigned")
                    : Loc.Bi("işten çıkarıldı", "was dismissed");
            LogTelemetry("İK", $"Personel ayrıldı: {emp.FullName} ({GetStaffRoleDisplayNameTr(emp.Role)}) => {locReason}");
            OnNotification?.Invoke($"{emp.FullName} {locReason}.");
            NotifyChanged();
        }

        private void HandleRetirementAlert(Employee emp, int age)
        {
            LogTelemetry("İK", $"Emeklilik uyarısı: {emp.FullName} {age} yaşına girdi", isWarning: true);
            OnNotification?.Invoke(Loc.Bi(
                $"{emp.FullName} {age} yaşına girdi (Emeklilik uyarısı).",
                $"{emp.FullName} turned {age} (Retirement notice)."));
        }

        private void HandleAnnualInflation(double rate, double index) => NotifyChanged();

        private void HandleProductUnlocked(string productId)
        {
            Progression.MarkNewProductDiscovered();
            RecalculatePrestigeAndMilestones();
            LogTelemetry("AR-GE", $"Yeni ürün açıldı: {GetProductDisplayNameTr(productId)}");
            OnNotification?.Invoke(Loc.Bi(
                $"AR-GE tamamlandı! Yeni ürün açıldı: {GetProductDisplayNameTr(productId)}",
                $"R&D complete! New product unlocked: {GetProductDisplayNameTr(productId)}"));
            NotifyChanged();
        }

        private void HandleProductUpgraded(string productId, int level)
        {
            LogTelemetry("ÜR-GE", $"Ürün seviyesi yükseldi: {GetProductDisplayNameTr(productId)} => Sv.{level}");
            OnNotification?.Invoke(Loc.Bi(
                $"ÜR-GE tamamlandı! {GetProductDisplayNameTr(productId)} artık Seviye {level}!",
                $"Product upgrade complete! {GetProductDisplayNameTr(productId)} is now Lv.{level}!"));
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
            Progression?.CheckAndLatchRndUnlock(newBalance);
            NotifyChanged();
        }

        private void HandleRndLabsUnlocked()
        {
            LogTelemetry("AR-GE", $"AR-GE ve ÜR-GE binaları açıldı! (Prestij {ScalingBalance.UnlockRndMinPrestige}+ ve {ScalingBalance.UnlockRndMinCash:N0} $ eşiği geçildi)");
            OnNotification?.Invoke(Loc.Bi(
                $"Tebrikler! Prestij {ScalingBalance.UnlockRndMinPrestige}+ ve {Loc.FormatCash(ScalingBalance.UnlockRndMinCash)} eşiğine ulaştın — AR-GE & ÜR-GE binaları artık inşa edilebilir!",
                $"Milestone reached! Prestige {ScalingBalance.UnlockRndMinPrestige}+ & {Loc.FormatCash(ScalingBalance.UnlockRndMinCash)} achieved — R&D & Product Labs are now unlocked!"));
            NotifyChanged();
        }

        private void HandleUnitProduced(ProductionOrder order, int quality, bool isDefective)
        {
            if (isDefective)
            {
                _hourlyDefectProduced++;
                _dailyDefectProduced++;
            }
            else
            {
                _hourlyGoodProduced++;
                _dailyGoodProduced++;
                _dailyQualitySum += Math.Clamp(quality, 1, 100);
                _periodGoodProduced++;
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
            OnNotification?.Invoke(Loc.Bi("İK ayrıldı! Ücretsiz acil İK adayı hazır.", "HR left! Free emergency HR candidate is ready."));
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
            EvaluateAchievements();
        }

        public ScenarioEvaluationInput BuildScenarioEvaluationInput()
        {
            int day = _timeController != null ? _timeController.Clock.CurrentDate.TotalDaysElapsed : 0;
            int avgQual = Progression != null && Progression.TotalUnitsProduced > 0
                ? (int)Math.Round((double)Progression.TotalQualitySum / Progression.TotalUnitsProduced)
                : 0;
            int rank = Progression != null ? Progression.GetPlayerRank(CompanyName, CompanyValue) : 5;

            return new ScenarioEvaluationInput
            {
                ScenarioId = ActiveScenario,
                CurrentDay = day,
                Cash = Finances != null ? Finances.Cash : 0,
                CompanyValue = CompanyValue,
                Prestige = Prestige,
                PlayerRank = rank,
                TotalDeliveries = Progression != null ? Progression.TotalDeliveries : 0,
                AverageQuality = avgQual,
                HasActiveLoan = Loans != null && Loans.HasActiveLoan,
                ClosedLoanCount = Loans != null ? Loans.ClosedLoanCount : 0,
                ConsecutiveInsolventDays = ConsecutiveInsolventDays,
                AlreadyWonEndless = IsEndlessMode
            };
        }

        private void EvaluateAchievements()
        {
            if (!IsSessionStarted || Progression == null || Research == null) return;
            int maxProdLvl = 1;
            foreach (var pid in Research.UnlockedProducts)
            {
                maxProdLvl = Math.Max(maxProdLvl, Research.GetProductLevel(pid));
            }

            int rank = Progression.GetPlayerRank(CompanyName, CompanyValue);
            Achievements.Evaluate(new AchievementEvaluationSnapshot
            {
                AllStarterBuildingsCompleted = AllFourStartersReady,
                TotalDeliveries = Progression.TotalDeliveries,
                TotalStaffCount = TotalStaffCount,
                TotalUnitsProduced = Progression.TotalUnitsProduced,
                HasDiscoveredRndProduct = Progression.HasDiscoveredFirstNewProduct,
                MaxProductLevel = maxProdLvl,
                CompanyValue = CompanyValue,
                ClosedLoanCount = Loans != null ? Loans.ClosedLoanCount : 0,
                FactorySiteCount = MultiFactory != null ? MultiFactory.Factories.Count : 1,
                TotalRetailRevenue = MultiFactory != null ? MultiFactory.TotalRetailRevenue : 0,
                TotalStrikesResolved = Strike != null ? Strike.TotalStrikesResolved : 0,
                PlayerRank = rank
            });
        }

        private void EvaluateEndgame()
        {
            if (!IsSessionStarted || CurrentEndgameOutcome != EndgameOutcome.None) return;
            var outcome = ScenarioEndgameEvaluator.Evaluate(BuildScenarioEvaluationInput());
            if (outcome == EndgameOutcome.None) return;

            CurrentEndgameOutcome = outcome;
            _timeController?.SetSpeed(GameSpeed.Paused);
            OnEndgameTriggered?.Invoke(outcome);
            NotifyChanged();
        }

        private void HandleAchievementUnlocked(AchievementDefinition ach)
        {
            if (ach == null) return;
            LogTelemetry("Başarım", $"STEAM BAŞARIMI AÇILDI: [{ach.Id}] {ach.Title} — {ach.Description}");
            OnAchievementUnlocked?.Invoke(ach);
            OnNotification?.Invoke(Loc.Bi($"★ Başarım Açıldı: {ach.Title}!", $"★ Achievement Unlocked: {ach.Title}!"));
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
            OnNotification?.Invoke(Loc.Bi(
                $"{loan.DisplayName} kullanıldı (+{Loc.FormatCash(loan.Principal)} · {loan.TermPeriods} dönem × {Loc.FormatCash(loan.GetNextInstallmentAmount())}).",
                $"{loan.DisplayName} approved (+{Loc.FormatCash(loan.Principal)} · {loan.TermPeriods} per × {Loc.FormatCash(loan.GetNextInstallmentAmount())})."));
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
            OnNotification?.Invoke(Loc.Bi(
                $"Üretim binası Seviye {nextLvl} yükseltmesi başladı (3 gün · makineler durmadan çalışır).",
                $"Production Hall upgrade to Lv.{nextLvl} started (3 days · machines keep running)."));
            return true;
        }

        public bool TryBuyOsbPlot(string plotSlotId)
        {
            if (!MultiFactory.TryBuyPlot(
                plotSlotId: plotSlotId,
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
                Vector3 plotCenter = _gridSystemView.UnlockIndependentFactoryPlot(
                    new GridCoord(created.PlotOriginX, created.PlotOriginZ),
                    created.PlotWidth,
                    created.PlotDepth);
                OnCameraFocusRequested?.Invoke(plotCenter);
            }

            RecalculatePrestigeAndMilestones();
            NotifyChanged();
            OnNotification?.Invoke(Loc.Bi(
                $"{created.Name} ({created.PlotAreaCells} birim) açıldı! Kamera yeni arsaya odaklandı (-{Loc.FormatCash(created.LandPurchasePrice)}).",
                $"{created.Name} ({created.PlotAreaCells} cells) unlocked! Camera focused on new plot (-{Loc.FormatCash(created.LandPurchasePrice)})."));
            return true;
        }

        public void FocusOsbPlotPreview(string plotSlotId)
        {
            var plot = MultiFactory?.FindPlotSpec(plotSlotId);
            if (plot == null || _gridSystemView == null) return;
            Vector3 center = _gridSystemView.GridToWorldCenter(new GridCoord(plot.OriginX, plot.OriginZ), new BuildingFootprint(plot.Width, plot.Depth));
            OnCameraFocusRequested?.Invoke(center);
        }

        public bool TryBuyIndependentFactory(int distanceKm = 40)
        {
            if (!MultiFactory.TryBuyIndependentFactory(
                name: null,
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
                Vector3 plotCenter = _gridSystemView.UnlockIndependentFactoryPlot(
                    new GridCoord(created.PlotOriginX, created.PlotOriginZ),
                    created.PlotWidth,
                    created.PlotDepth);
                OnCameraFocusRequested?.Invoke(plotCenter);
            }

            RecalculatePrestigeAndMilestones();
            NotifyChanged();
            OnNotification?.Invoke(Loc.Bi(
                $"{created.Name} ({created.PlotAreaCells} birim) açıldı! Kamera yeni sahaya odaklandı (-{Loc.FormatCash(created.LandPurchasePrice)}).",
                $"{created.Name} ({created.PlotAreaCells} cells) unlocked! Camera focused on new site (-{Loc.FormatCash(created.LandPurchasePrice)})."));
            return true;
        }

        public void FocusFactorySite(string factoryId)
        {
            var site = MultiFactory?.FindFactory(factoryId);
            if (site == null || _gridSystemView == null) return;
            Vector3 center = _gridSystemView.GridToWorldCenter(new GridCoord(site.PlotOriginX, site.PlotOriginZ), new BuildingFootprint(site.PlotWidth, site.PlotDepth));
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
            var candidates = SaveGameSerializer.AllSaveSlots;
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

        public bool DeleteSaveSlot(string slot)
        {
            string path = SaveGameSerializer.GetDefaultSavePath(slot);
            bool deleted = SaveGameSerializer.DeleteSaveFile(path);
            if (deleted)
            {
                NotifyChanged();
                OnNotification?.Invoke(Loc.Bi($"Kayıt silindi ({slot}).", $"Save deleted ({slot})."));
            }
            return deleted;
        }

        public void ReturnToMainMenu(bool autoSaveBeforeExit = true)
        {
            if (IsSessionStarted && autoSaveBeforeExit)
            {
                SaveQuickGame("autosave", silent: true);
            }

            _timeController?.SetSpeed(GameSpeed.Paused);
            if (_gridSystemView != null)
            {
                if (_gridSystemView.IsRelocating) _gridSystemView.CancelRelocation();
                _gridSystemView.SetBuildMode(false);
                _gridSystemView.ClearInspection();
            }

            IsSessionStarted = false;
            NotifyChanged();
        }

        public bool TryTogglePrimaryFactoryAutomation() => TryToggleFactoryAutomation("factory_1");

        public bool TryToggleFactoryAutomation(string factoryId)
        {
            var site = MultiFactory.FindFactory(factoryId);
            if (site == null) return false;
            bool next = !site.IsAutomated;
            if (!MultiFactory.TrySetFactoryAutomation(site.FactoryId, next, site.AutomationSpendCap, out string reason))
            {
                OnNotification?.Invoke(reason);
                return false;
            }

            NotifyChanged();
            string siteName = GetFactoryDisplayName(site.FactoryId);
            OnNotification?.Invoke(Loc.Bi(
                $"{siteName} otomasyonu {(next ? $"açıldı (Tavan: {Loc.FormatCash(site.AutomationSpendCap)}/dönem)" : "kapatıldı")}.",
                $"{siteName} automation {(next ? $"enabled (Cap: {Loc.FormatCash(site.AutomationSpendCap)}/per)" : "disabled")}."));
            return true;
        }

        public int CycleFactoryAutomationCap(string factoryId)
        {
            int newCap = MultiFactory.CycleAutomationSpendCap(factoryId);
            if (newCap > 0)
            {
                NotifyChanged();
                string siteName = GetFactoryDisplayName(factoryId);
                OnNotification?.Invoke(Loc.Bi(
                    $"{siteName} otomasyon harcama tavanı: {Loc.FormatCash(newCap)}/dönem.",
                    $"{siteName} automation spend cap: {Loc.FormatCash(newCap)}/per."));
            }
            return newCap;
        }

        public bool TryTransferEmployeeToFactory(string employeeId, string targetFactoryId)
        {
            if (string.IsNullOrEmpty(employeeId) || MultiFactory == null || Hr == null) return false;
            var targetSite = MultiFactory.FindFactory(targetFactoryId);
            if (targetSite == null) return false;

            Employee emp = null;
            for (int i = 0; i < Hr.Employees.Count; i++)
            {
                if (Hr.Employees[i].Id == employeeId) { emp = Hr.Employees[i]; break; }
            }
            if (emp == null || emp.FactoryId == targetFactoryId) return false;

            emp.TransferToFactory(targetFactoryId);
            SyncHrEffectsToSystems();
            NotifyChanged();
            string siteName = GetFactoryDisplayName(targetFactoryId);
            LogTelemetry("İK", $"Personel transfer edildi: {emp.FullName} -> {siteName} (Kıdem korundu: {emp.ServiceYears:0.0} yıl)");
            OnNotification?.Invoke(Loc.Bi(
                $"{emp.FullName} → {siteName} tesisine transfer edildi (kıdem korundu).",
                $"Transferred {emp.FullName} → {siteName} (tenure preserved)."));
            return true;
        }

        public string GetFactoryDisplayName(string factoryId)
        {
            if (factoryId == "factory_1") return Loc.Bi("Ana Fabrika #1", "Main Factory #1");
            var site = MultiFactory?.FindFactory(factoryId);
            return site != null ? site.Name : factoryId;
        }

        public (int buildings, int staff, int avgHappiness, int periodPayroll) GetFactorySiteMetrics(string factoryId)
        {
            int buildings = 0;
            if (_gridSystemView != null && MultiFactory != null)
            {
                foreach (var b in _gridSystemView.Grid.Buildings.Values)
                {
                    if (MultiFactory.ResolveOwningFactoryId(b.Origin.X, b.Origin.Z) == factoryId)
                    {
                        buildings++;
                    }
                }
            }

            int staff = 0;
            int payroll = 0;
            if (Hr != null)
            {
                for (int i = 0; i < Hr.Employees.Count; i++)
                {
                    if (Hr.Employees[i].FactoryId == factoryId)
                    {
                        staff++;
                        payroll += Hr.Employees[i].PeriodSalary;
                    }
                }
            }

            int avgHap = Hr != null ? Hr.GetAverageHappiness(factoryId) : 80;
            return (buildings, staff, avgHap, payroll);
        }

        private void ProcessAutomatedFactoriesDaily()
        {
            if (MultiFactory == null || Production == null || RawWarehouse == null || (Strike != null && Strike.IsProductionHalted))
            {
                return;
            }

            bool anyAutomated = false;
            for (int i = 0; i < MultiFactory.Factories.Count; i++)
            {
                var site = MultiFactory.Factories[i];
                if (!site.IsAutomated) continue;
                anyAutomated = true;

                int prodLvl = Math.Max(1, Research.GetProductLevel(SelectedProductId));
                var res = MultiFactory.ExecuteDailyAutomation(
                    site, Catalog, SelectedProductId, prodLvl, RawWarehouse, Production, Finances, Ledger, Hr.AnnualPriceIndex, restockUnits: 100);

                if (res.PartsRestockedUnits > 0)
                {
                    _timeController?.Clock.ClearCriticalAlert("raw_parts_depleted");
                    OnSupplyTruckDispatched?.Invoke(SelectedProductId);
                    LogTelemetry("Otomasyon", $"{site.Name}: +{res.PartsRestockedUnits} ürünlük parça otomatik alındı (-{res.PartsCostSpent:N0} $ | Tavan: {site.AutomationSpentThisPeriod:N0}/{site.AutomationSpendCap:N0} $)");
                }
            }

            // Auto-deliver any 100% completed contract when at least one site runs automation
            if (anyAutomated && Contracts != null)
            {
                for (int i = 0; i < Contracts.ActiveContracts.Count; i++)
                {
                    var ctr = Contracts.ActiveContracts[i];
                    if (ctr.IsDelivered) continue;
                    if (TryGetOrderForContract(ctr.ContractId, out var ord) && ord != null && ord.IsCompleted)
                    {
                        TryDeliverContract(ctr.ContractId);
                    }
                }
            }
        }

        public bool SaveQuickGame(string slot = "quicksave", bool silent = false)
        {
            var snap = BuildSaveSnapshot();
            string path = SaveGameSerializer.GetDefaultSavePath(slot);
            bool ok = SaveGameSerializer.SaveToFile(snap, path);
            LogTelemetry("Kayıt", $"Oyun kaydedildi ({slot}.json): ok={ok} | Nakit={snap.Cash:N0} $ | Bina={snap.Buildings.Count} | Makine={snap.Machines.Count} | Sözleşme={snap.Contracts.Count} | Personel={snap.Employees.Count}");
            if (!silent)
            {
                OnNotification?.Invoke(ok
                    ? Loc.Bi($"Oyun kaydedildi ({slot}.json).", $"Game saved ({slot}.json).")
                    : Loc.Bi("Kayıt yazılamadı!", "Failed to save game!"));
            }
            return ok;
        }

        public bool LoadQuickGame(string slot = "quicksave")
        {
            string path = SaveGameSerializer.GetDefaultSavePath(slot);
            if (!SaveGameSerializer.TryLoadFromFile(path, out var snap))
            {
                OnNotification?.Invoke(Loc.Bi($"Kayıt dosyası bulunamadı ({slot}.json).", $"Save file not found ({slot}.json)."));
                return false;
            }

            ApplySaveSnapshot(snap);
            LogTelemetry("Kayıt", $"Oyun yüklendi ({slot}.json): '{CompanyName}' | Gün={snap.TotalDaysElapsed + 1} | Nakit={Finances.Cash:N0} $ | Bina={snap.Buildings.Count} | Makine={Production.Machines.Count} | Sözleşme={Contracts.ActiveContracts.Count} | Personel={Hr.Employees.Count}");
            NotifyChanged();
            OnNotification?.Invoke(Loc.Bi(
                $"Kayıt yüklendi: {CompanyName} (Gün {snap.TotalDaysElapsed + 1} · {Loc.FormatCash(Finances.Cash)}).",
                $"Save loaded: {CompanyName} (Day {snap.TotalDaysElapsed + 1} · {Loc.FormatCash(Finances.Cash)})."));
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
                ActiveScenario = (int)ActiveScenario,
                IsEndlessMode = IsEndlessMode,
                ConsecutiveInsolventDays = ConsecutiveInsolventDays,
                IsSessionStarted = IsSessionStarted,
                TotalDaysElapsed = date.TotalDaysElapsed,
                CurrentHour = date.Hour,
                CurrentMinute = date.Minute,
                Cash = Finances.Cash,
                ParcelExpansionCount = 0,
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
                HasExtraParcel = false,
                IsRndUnlocked = Progression.IsRndAndProductLabUnlocked,
                HasDiscoveredNewProduct = Progression.HasDiscoveredFirstNewProduct,
                IsStaffTrainingUnlocked = Progression.IsStaffTrainingUnlocked,
                CompletedMilestones = new List<string>(Progression.CompletedMilestoneIds),
                IsAutomationPermanentlyUnlocked = MultiFactory.IsAutomationPermanentlyUnlocked,
                TotalRetailUnitsSold = MultiFactory.TotalRetailUnitsSold,
                TotalRetailRevenue = MultiFactory.TotalRetailRevenue,
                AnnualPriceIndex = Hr.AnnualPriceIndex,
                UnlockedProducts = new List<string>(Research.UnlockedProducts),
                RawStock = RawWarehouse.ExportTotalSnapshot(),
                ShippingStock = ShippingWarehouse.ExportTotalSnapshot(),
                DailyHistory = History.ExportDailySnapshot(),
                PeriodHistory = History.ExportPeriodSnapshot()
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
                    PlotOriginZ = f.PlotOriginZ,
                    PlotWidth = f.PlotWidth,
                    PlotDepth = f.PlotDepth,
                    PlotSlotId = f.PlotSlotId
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
            ActiveScenario = (GameScenarioId)Math.Clamp(snap.ActiveScenario, 0, 3);
            IsEndlessMode = snap.IsEndlessMode;
            ConsecutiveInsolventDays = Math.Max(0, snap.ConsecutiveInsolventDays);
            CurrentEndgameOutcome = EndgameOutcome.None;
            ApplyDifficultyProfile((DifficultyTier)Math.Clamp(snap.ActiveDifficulty, 0, 2), resetCashToStarting: false);
            IsSessionStarted = snap.IsSessionStarted;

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
                snap.IsRndUnlocked || snap.HasExtraParcel,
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
                    int pw = sf.PlotWidth > 0 ? sf.PlotWidth : (i == 0 ? 7 : 4);
                    int pd = sf.PlotDepth > 0 ? sf.PlotDepth : (i == 0 ? 7 : 4);
                    string slotId = !string.IsNullOrEmpty(sf.PlotSlotId) ? sf.PlotSlotId : (i == 0 ? "P1" : sf.FactoryId);
                    sites.Add(new FactorySiteRecord(sf.FactoryId, sf.Name, sf.DistanceFromCenterKm, sf.LandPurchasePrice, sf.AutomationSpendCap, sf.IsAutomated, px, pz, pw, pd, slotId));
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

            _gridSystemView?.RestoreBuildingsFromSave(snap.Buildings, snap.Factories);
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

            if (Finances.Cash <= ScenarioEndgameEvaluator.BankruptcyCashThreshold && Loans != null && Loans.HasActiveLoan)
            {
                ConsecutiveInsolventDays++;
            }
            else
            {
                ConsecutiveInsolventDays = 0;
            }

            SyncHrEffectsToSystems();
            RecalculatePrestigeAndMilestones();
            EvaluateEndgame();
            _dailyGoodProduced = 0;
            _dailyDefectProduced = 0;
            _dailyQualitySum = 0;
            _periodGoodProduced = 0;
            History.Restore(snap.DailyHistory, snap.PeriodHistory, Finances.Cash, CompanyValue, TotalStaffCount, Happiness, Prestige);
            Tutorial.SyncFromLoadedGame(BuildTutorialSnapshot());
        }

        private void HandleBuildingUpgradeCompleted(string buildingInstanceId, int newLevel)
        {
            _gridSystemView?.SetBuildingVisualLevel(buildingInstanceId, newLevel);
            LogTelemetry("Yükseltme", $"Üretim binası yükseltildi: {buildingInstanceId} => Seviye {newLevel} ({ScalingBalance.GetSlotsForLevel(newLevel)} makine yeri)");
            OnNotification?.Invoke(Loc.Bi(
                $"Üretim binası Seviye {newLevel} oldu ({ScalingBalance.GetSlotsForLevel(newLevel)} makine yeri)!",
                $"Production Hall upgraded to Lv.{newLevel} ({ScalingBalance.GetSlotsForLevel(newLevel)} machine slots)!"));
            NotifyChanged();
        }

        private void HandleMilestoneCompleted(MilestoneDefinition milestone)
        {
            LogTelemetry("Başarım", $"Kilometre Taşı tamamlandı: {milestone.Title} (+{milestone.CashReward:N0} $)");
            OnNotification?.Invoke(Loc.Bi(
                $"Kilometre Taşı: {milestone.Title}! (+{Loc.FormatCash(milestone.CashReward)} ödül)",
                $"Milestone: {milestone.Title}! (+{Loc.FormatCash(milestone.CashReward)} reward)"));
            NotifyChanged();
        }

        private void HandlePermanentAutomationUnlocked()
        {
            LogTelemetry("Şirket", "201+ personele ulaşıldı! Tesis bazlı otomasyon KALICI açıldı!");
            OnNotification?.Invoke(Loc.Bi(
                "201+ personele ulaşıldı! Tesis bazlı otomasyon kalıcı olarak açıldı!",
                "Reached 201+ staff! Site automation permanently unlocked!"));
            NotifyChanged();
        }

        // ==================== PHASE 5: STRIKE NEGOTIATION & UNUSUAL EVENTS ====================

        public bool AcceptStrikeDemands()
        {
            int day = _timeController != null ? _timeController.Clock.CurrentDate.TotalDaysElapsed : 0;
            if (Strike == null || !Strike.AcceptDemands(day, Hr)) return false;

            _timeController?.Clock.ClearCriticalAlert("factory_strike");
            if (Finances.Cash <= ScenarioEndgameEvaluator.BankruptcyCashThreshold && Loans != null && Loans.HasActiveLoan)
            {
                ConsecutiveInsolventDays++;
            }
            else
            {
                ConsecutiveInsolventDays = 0;
            }

            SyncHrEffectsToSystems();
            RecalculatePrestigeAndMilestones();
            EvaluateEndgame();
            NotifyChanged();
            OnNotification?.Invoke(Loc.Bi(
                $"Grev talepleri kabul edildi! Üretim yeniden başladı (Termin: {EventsBalance.StrikeDeadlineDays} gün).",
                $"Strike demands accepted! Production resumed (Deadline: {EventsBalance.StrikeDeadlineDays} days)."));
            return true;
        }

        public bool RejectStrikeDemands()
        {
            if (Strike == null || !Strike.RejectDemands(Hr)) return false;

            if (Finances.Cash <= ScenarioEndgameEvaluator.BankruptcyCashThreshold && Loans != null && Loans.HasActiveLoan)
            {
                ConsecutiveInsolventDays++;
            }
            else
            {
                ConsecutiveInsolventDays = 0;
            }

            SyncHrEffectsToSystems();
            RecalculatePrestigeAndMilestones();
            EvaluateEndgame();
            NotifyChanged();
            OnNotification?.Invoke(Loc.Bi(
                "Grev talepleri reddedildi! Üretim durmaya devam ediyor ve moral düştü.",
                "Strike demands rejected! Production remains halted and morale dropped."));
            return true;
        }

        private void HandleStrikeStarted(StrikeDemand demand)
        {
            LogTelemetry("GREV", $"GREV BAŞLADI! Sebep: {demand.ReasonSummary} | Termin Gün: {demand.DeadlineDay} | Talepler: {demand.BuildDemandSummaryTr().Replace("\n", " ")}", isWarning: true);
            _timeController?.Clock.RequestCriticalPause("factory_strike");
            OnNotification?.Invoke(Loc.Bi(
                "GREV BAŞLADI! Üretim durdu — üstteki pankarta tıklayarak talepleri incele.",
                "STRIKE STARTED! Production halted — click the top banner to review demands."));
            NotifyChanged();
        }

        private void HandleStrikeFulfilled()
        {
            LogTelemetry("GREV", "Grev taahhüdü zamanında yerine getirildi! Çalışan morali yükseldi.");
            _timeController?.Clock.ClearCriticalAlert("factory_strike");
            OnNotification?.Invoke(Loc.Bi(
                "Grev taahhüdü zamanında yerine getirildi! Çalışan morali yükseldi.",
                "Strike promise fulfilled on time! Staff morale increased."));
            NotifyChanged();
        }

        private void HandleStrikeBreached(StrikeDemand demand)
        {
            LogTelemetry("GREV", "Grev termininde söz tutulmadı! Fabrika yeniden greve çıktı!", isWarning: true);
            OnNotification?.Invoke(Loc.Bi(
                "KRİTİK: Grev termininde söz tutulmadı! Fabrika yeniden greve çıktı!",
                "CRITICAL: Strike deadline missed! Factory went back on strike!"));
            NotifyChanged();
        }

        private void HandleStrikeEndedNaturally()
        {
            LogTelemetry("GREV", "Çalışan morali toparlandığı için grev kendiliğinden sona erdi.");
            _timeController?.Clock.ClearCriticalAlert("factory_strike");
            OnNotification?.Invoke(Loc.Bi(
                "Çalışan morali toparlandığı için grev kendiliğinden sona erdi!",
                "Staff morale recovered and the strike ended naturally!"));
            NotifyChanged();
        }

        private void HandleUnusualEventTriggered(UnusualEventRecord rec)
        {
            if (rec == null) return;
            LogTelemetry("OLAY", $"{rec.Title} | Net Kayıp: -{rec.NetFinancialLoss:N0} $ | Önleme: {(rec.WasMitigated ? "Evet" : "Hayır")} | {rec.Description}", isWarning: true);
            OnNotification?.Invoke(Loc.Bi($"OLAY — {rec.Title}: {rec.Description}", $"EVENT — {rec.Title}: {rec.Description}"));
            RecalculatePrestigeAndMilestones();
            NotifyChanged();
        }

        private void HandleOrderCompleted(ProductionOrder order)
        {
            var prod = Catalog.Products[order.ProductId];
            string prodName = GetProductDisplayNameTr(order.ProductId);
            LogTelemetry("Üretim", $"Sipariş tamamlandı: {order.OrderId} ({prod.DisplayName} × {order.ProducedGoodCount} sağlam, {order.DefectiveCount} hurda, Ort. Kalite: {order.AverageProducedQuality})");
            OnNotification?.Invoke(Loc.Bi(
                $"{order.TargetGoodQuantity} adet {prodName} üretimi tamamlandı! Teslim edebilirsin.",
                $"Finished producing {order.TargetGoodQuantity}× {prodName}! Ready to deliver."));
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
            SyncBuildingStatusBeacons();
            OnSessionStateChanged?.Invoke();
        }

        private void SyncBuildingStatusBeacons()
        {
            if (_gridSystemView == null || Production == null || Contracts == null) return;
            bool strike = Strike != null && Strike.IsProductionHalted;
            bool running = IsAnyMachineActivelyRunning;

            bool hasReadyContract = false;
            for (int i = 0; i < Contracts.ActiveContracts.Count; i++)
            {
                var c = Contracts.ActiveContracts[i];
                if (!c.IsDelivered && TryGetOrderForContract(c.ContractId, out var ord) && ord != null && ord.IsCompleted)
                {
                    hasReadyContract = true;
                    break;
                }
            }

            bool hasIncompleteOrder = false;
            bool anyHasParts = false;
            for (int i = 0; i < Production.Orders.Count; i++)
            {
                var ord = Production.Orders[i];
                if (ord.IsCompleted) continue;
                hasIncompleteOrder = true;
                if (Catalog.Products.TryGetValue(ord.ProductId, out var prod))
                {
                    bool ok = true;
                    for (int p = 0; p < prod.Ingredients.Count; p++)
                    {
                        var ing = prod.Ingredients[p];
                        int avail = RawWarehouse.GetReservedForOrder(ord.OrderId, ing.PartId) + RawWarehouse.GetUnreservedQuantity(ing.PartId);
                        if (avail < ing.Quantity) { ok = false; break; }
                    }
                    if (ok) { anyHasParts = true; break; }
                }
            }

            bool rawDepleted = Production.Machines.Count > 0 && hasIncompleteOrder && !anyHasParts;
            _gridSystemView.SyncBuildingStatusBeacons(strike, running, rawDepleted, hasReadyContract);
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

        public static string GetMachineDisplayName(MachineSpec spec)
        {
            if (spec == null) return string.Empty;
            string prod = GetProductDisplayNameTr(spec.ProductId);
            string tier = spec.Tier switch
            {
                MachineTier.Economic => Loc.Bi("Ekonomik", "Economy"),
                MachineTier.Advanced => Loc.Bi("Gelişmiş", "Advanced"),
                _ => Loc.Bi("Standart", "Standard")
            };
            return Loc.Bi($"{tier} {prod} Makinesi", $"{tier} {prod} Machine");
        }
    }
}
