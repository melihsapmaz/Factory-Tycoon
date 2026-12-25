using System;
using System.Collections.Generic;
using System.Globalization;
using FactoryTycoon.Audio;
using FactoryTycoon.Camera;
using FactoryTycoon.Core;
using FactoryTycoon.Grid;
using FactoryTycoon.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace FactoryTycoon.UI
{
    /// <summary>
    /// Controls the full Phase 2 & Phase 3 Gameplay UI via Unity 6 PanelRenderer:
    /// Top HUD, Startup Sector Modal, 6-Tab Left Operations Drawer (Production, Supply, Contracts,
    /// HR with 6-axis positive radar/raises/services, Shared R&D/ÜR-GE, Finance),
    /// Building Inspector Card, Feedback Toast, and 6-Card Bottom Build Drawer.
    /// </summary>
    public sealed class GameplayHudController : MonoBehaviour
    {
        private static readonly CultureInfo TrCulture = new CultureInfo("tr-TR");
        private static readonly string[] DayShortNames = { "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz" };

        private enum OpsTab { None = -1, Production = 0, Supply = 1, Contracts = 2, Hr = 3, Research = 4, Company = 5, Finance = 6 }

        [SerializeField] private PanelRenderer _panelRenderer;
        [SerializeField] private TimeController _timeController;
        [SerializeField] private GridSystemView _gridSystemView;
        [SerializeField] private FactorySessionController _session;
        [SerializeField] private IsometricCameraController _cameraController;
        [SerializeField] private FactoryAudioManager _audioManager;
        [SerializeField, Min(1f)] private float _toastDurationSeconds = 5f;

        public event Action OnUiClickSfx;

        public VisualElement Root { get; private set; }
        public bool IsModalBlockingWorld =>
            (_session != null && !_session.IsSessionStarted)
            || _isShowingNewGameSetup
            || _isPauseMenuOpen
            || _isAchievementsModalOpen
            || _isEndgameModalOpen
            || _isStrikeModalOpen;

        public bool IsPointerOverHud => _pointerHoverDepth > 0 || IsModalBlockingWorld;

        public bool IsKeyboardCapturedByUi
        {
            get
            {
                if (IsModalBlockingWorld) return true;
                var focused = Root?.panel?.focusController?.focusedElement as VisualElement;
                while (focused != null)
                {
                    if (focused is TextField || focused is TextInputBaseField<string>) return true;
                    focused = focused.parent;
                }
                return false;
            }
        }

        // Top HUD
        private Label _dateMainLabel;
        private Label _dateSubLabel;
        private Label _cashLabel;
        private Label _prestigeLabel;
        private Label _happinessLabel;
        private Label _staffLabel;
        private Label _warehouseLabel;
        private Button _buildToggleBtn;
        private VisualElement _buildDrawer;
        private Button _audioToggleBtn;
        private VisualElement _audioSettingsCard;
        private Label _lblAudioMaster;
        private Label _lblAudioMusic;
        private Label _lblAudioSfx;
        private Label _lblAudioAmbient;
        private Slider _sldAudioMaster;
        private Slider _sldAudioMusic;
        private Slider _sldAudioSfx;
        private Slider _sldAudioAmbient;
        private Button _btnAudioMute;
        private Button _btnMenuLangTr;
        private Button _btnMenuLangEn;
        private Button _btnSetLangTr;
        private Button _btnSetLangEn;
        private readonly Button[] _gfxResBtns = new Button[3];
        private readonly Button[] _gfxQualBtns = new Button[3];
        private Button _gfxScreenModeBtn;
        private Button _gfxVSyncBtn;
        private Button _gfxFpsBtn;
        private Label _lblSettingsSecLight;
        private readonly Button[] _atmoModeBtns = new Button[4];
        private readonly DisplaySettingsManager _displaySettings = new DisplaySettingsManager();
        private bool _isAudioPanelOpen;

        // Interactive Onboarding Tutorial Card
        private VisualElement _tutorialCard;
        private Label _tutorialHeaderLabel;
        private VisualElement _tutorialProgressFill;
        private Label _tutorialTitleLabel;
        private Label _tutorialDescLabel;
        private Button _tutorialActionBtn;
        private Button _tutorialHideBtn;
        private Button _tutorialSkipBtn;
        private Button _tutorialExpandBtn;

        // Toast Stack & Inspector
        private sealed class ActiveToastEntry
        {
            public Label Element;
            public float RemainingSeconds;
        }

        private VisualElement _toastStack;
        private readonly List<ActiveToastEntry> _activeToasts = new List<ActiveToastEntry>();
        private VisualElement _inspectorCard;
        private Label _inspectorTitle;
        private Label _inspectorSub;
        private VisualElement _inspectorProgressFill;
        private Label _inspectorStage;
        private Button _inspectorCloseBtn;
        private Button _inspectorRoofBtn;
        private Button _inspectorUpgradeBtn;
        private Button _inspectorMoveBtn;

        // Left Nav & Ops Drawer (7 tabs)
        private readonly Button[] _navButtons = new Button[7];
        private VisualElement _opsDrawer;
        private Label _opsDrawerTitle;
        private readonly VisualElement[] _opsTabPanels = new VisualElement[7];

        // Production / Supply / Contracts / Finance
        private VisualElement _productSelectorBar;
        private Label _productSelectorTitle;
        private VisualElement _productPillsWrap;
        private readonly Dictionary<string, Button> _productPillButtons = new Dictionary<string, Button>();
        private readonly HashSet<string> _seenProductIdsScratch = new HashSet<string>();
        private readonly List<string> _staleProductIdsScratch = new List<string>();
        private Button _buyEcoMachineBtn;
        private Button _buyStdMachineBtn;
        private Button _buyAdvMachineBtn;
        private Button _stockOrderBtn;
        private Button _searchCustomerBtn;
        private Button _startUrgeBtn;
        private Label _prodSummaryLabel;
        private Label _prodQueueLabel;
        private Label _supplyRawLabel;
        private Label _supplyShipLabel;
        private Label _supplyRecipeLabel;
        private Label _inquiryInfoLabel;
        private Label _inquiryCostHintLabel;
        private Label _inquiryFeedbackLabel;
        private VisualElement _inquiryOfferRow;
        private Label _activeContractsTitle;
        private ScrollView _activeContractsScroll;
        private Label _contractsEmptyLabel;

        private sealed class ContractCardView
        {
            public VisualElement Root;
            public Label Title;
            public Label Meta;
            public VisualElement ProgressFill;
            public Button DeliverBtn;
        }

        private readonly Dictionary<string, ContractCardView> _contractCardViews = new Dictionary<string, ContractCardView>();
        private readonly HashSet<string> _seenContractIdsScratch = new HashSet<string>();
        private readonly List<string> _staleContractIdsScratch = new List<string>();
        private Label _financeCurrentLabel;
        private Label _financeFixedLabel;
        private Label _financeLastPeriodLabel;
        private Label _loanStatusLabel;

        // Interactive Vector Charts (Finance & Production)
        private FactoryChartElement _prodChart;
        private FactoryChartElement _finChart;
        private Label _prodChartTitle;
        private Label _prodChartLegend;
        private Label _finChartTitle;
        private Label _finChartLegend;
        private Button _btnFinChartDaily;
        private Button _btnFinChartPeriod;
        private bool _finChartPeriodMode;

        // Global Floating Hover Tooltip
        private VisualElement _tooltipBox;
        private Label _tooltipTitle;
        private Label _tooltipBody;
        private Func<(string title, string body)> _activeTooltipProvider;

        // Company / Phase 4 Tab
        private Label _companyValuationLabel;
        private Label _prestigeBreakdownLabel;
        private VisualElement _leaderboardList;
        private VisualElement _factorySitesList;
        private Label _unlockRoadmapLabel;
        private Label _unlockStatusLabel;
        private Label _plotPickerLabel;
        private Button _buyFactory2Btn;
        private Button _toggleAutomationBtn;
        private readonly Button[] _factoryDistBtns = new Button[3];
        private int _selectedPlotCatalogIndex;
        private Button _transferEmployeeBtn;

        // HR Tab
        private enum HrSubTab { Roster = 0, Recruit = 1 }
        private enum StaffFilter { All = 0, Office = 1, Production = 2, Warehouse = 3, Engineering = 4 }

        private Label _hrSummaryLabel;
        private Label _hrSeveranceLabel;
        private Button _hrSubRosterBtn;
        private Button _hrSubRecruitBtn;
        private VisualElement _hrPanelRoster;
        private VisualElement _hrPanelRecruit;
        private readonly Button[] _staffFilterButtons = new Button[5];
        private ScrollView _staffRosterScroll;
        private VisualElement _staffDetailBox;
        private Label _staffDetailHeader;
        private Label _staffDetailMeta;
        private readonly Label[] _staffRadarLabels = new Label[6];
        private readonly VisualElement[] _staffRadarFills = new VisualElement[6];
        private readonly Label[] _staffRadarVals = new Label[6];
        private Button _fireEmployeeBtn;
        private HrSubTab _activeHrSubTab = HrSubTab.Roster;
        private StaffFilter _activeStaffFilter = StaffFilter.All;
        private string _selectedEmployeeId;

        private Label _candidateHeaderLabel;
        private readonly Label[] _radarLabels = new Label[6];
        private readonly VisualElement[] _radarFills = new VisualElement[6];
        private readonly Label[] _radarVals = new Label[6];
        private Button _svcCleaningBtn;
        private Button _svcOshaBtn;
        private Button _svcCafeteriaBtn;
        private Button _svcTrainingBtn;
        private Button _svcInsuranceBtn;

        // Phase 5: Strike Banner, Negotiation Modal & Events
        private Button _strikeBannerBtn;
        private VisualElement _strikeModalOverlay;
        private Label _strikeModalTitle;
        private Label _strikeReasonLabel;
        private Label _strikeDemandBodyLabel;
        private Label _strikeDeadlineLabel;
        private Button _strikeAcceptBtn;
        private Button _strikeRejectBtn;
        private Label _eventsStatusLabel;
        private bool _isStrikeModalOpen;

        // Research Tab
        private Label _researchLabsLabel;
        private Label _rndStatusLabel;
        private VisualElement _rndProgressFill;
        private Label _urgeStatusLabel;
        private VisualElement _urgeProgressFill;

        // Main Menu & Startup Modal
        private VisualElement _mainMenuOverlay;
        private Button _menuContinueBtn;
        private Label _menuContinueMeta;
        private VisualElement _menuLoadSlotsPanel;
        private VisualElement _menuSlotsContainer;
        private bool _isShowingNewGameSetup;
        private bool _isLoadPanelExpanded;

        // In-Game Esc Pause Menu & Multi-Slot Save Manager
        private VisualElement _pauseMenuOverlay;
        private Label _pauseTitleLabel;
        private Label _pauseMetaLabel;
        private Button _pauseResumeBtn;
        private Button _pauseSavesToggleBtn;
        private VisualElement _pauseSaveSlotsPanel;
        private VisualElement _pauseSlotsContainer;
        private Button _pauseSettingsBtn;
        private Button _pauseMainMenuBtn;
        private Button _pauseQuitBtn;
        private Label _pauseShortcutsLabel;
        private Button _openSaveSlotsBtn;
        private bool _isPauseMenuOpen;
        private bool _isPauseSavesExpanded;
        private GameSpeed _speedBeforePauseMenu = GameSpeed.Paused;

        private VisualElement _startupOverlay;
        private TextField _companyNameField;
        private Button _sectorAppliancesBtn;
        private Button _sectorFurnitureBtn;
        private SectorType _pendingSector = SectorType.HomeAppliances;
        private readonly Button[] _difficultyBtns = new Button[3];
        private DifficultyTier _pendingDifficulty = DifficultyTier.Normal;
        private readonly Button[] _scenarioBtns = new Button[4];
        private Label _lblStartupScenario;
        private Label _scenarioGoalPreview;
        private GameScenarioId _pendingScenario = GameScenarioId.Sandbox;

        // Achievements & Endgame Modals
        private Button _menuAchievementsBtn;
        private Button _openAchievementsBtn;
        private Label _scenarioProgressLabel;
        private VisualElement _achievementsOverlay;
        private Label _achievementsTitleLabel;
        private Label _achievementsSubLabel;
        private ScrollView _achievementsScroll;
        private bool _isAchievementsModalOpen;

        private VisualElement _endgameOverlay;
        private VisualElement _endgameModalCard;
        private Label _endgameKickerLabel;
        private Label _endgameTitleLabel;
        private Label _endgameSubtitleLabel;
        private Label _endgameSummaryHeaderLabel;
        private Label _endgameStatsLabel;
        private Button _endgameEndlessBtn;
        private Button _endgameLoadBtn;
        private Button _endgameMainMenuBtn;
        private bool _isEndgameModalOpen;
        private EndgameOutcome _displayedEndgameOutcome = EndgameOutcome.None;

        private readonly (GameSpeed Speed, Button Btn)[] _speedButtons = new (GameSpeed, Button)[7];
        private readonly Button[] _buildCards = new Button[11];

        private OpsTab _activeTab = OpsTab.None;
        private int _pointerHoverDepth;
        private int _lastBoundVersion = -1;
        private string _inspectedInstanceId;

        private void Awake()
        {
            Loc.EnsureInitialized();
            if (!_panelRenderer) _panelRenderer = GetComponent<PanelRenderer>();
            if (!_timeController) _timeController = FindAnyObjectByType<TimeController>();
            if (!_gridSystemView) _gridSystemView = FindAnyObjectByType<GridSystemView>();
            if (!_session) _session = FindAnyObjectByType<FactorySessionController>();
            if (!_cameraController) _cameraController = FindAnyObjectByType<IsometricCameraController>();
            if (!_audioManager) _audioManager = FindAnyObjectByType<FactoryAudioManager>();
            _displaySettings.LoadAndApply();
        }

        private void OnEnable()
        {
            Loc.OnLanguageChanged += HandleLanguageChanged;
            SubscribeSystems();
            if (_panelRenderer)
            {
                _panelRenderer.RegisterUIReloadCallback(HandleUiReloaded);
            }
        }

        private void OnDisable()
        {
            Loc.OnLanguageChanged -= HandleLanguageChanged;
            if (_panelRenderer)
            {
                _panelRenderer.UnregisterUIReloadCallback(HandleUiReloaded);
            }

            UnsubscribeSystems();
            _pointerHoverDepth = 0;
        }

        private void Update()
        {
            if (_activeToasts.Count == 0) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = _activeToasts.Count - 1; i >= 0; i--)
            {
                _activeToasts[i].RemainingSeconds -= dt;
                if (_activeToasts[i].RemainingSeconds <= 0f)
                {
                    _activeToasts[i].Element?.RemoveFromHierarchy();
                    _activeToasts.RemoveAt(i);
                }
            }
        }

        private void HandleUiReloaded(PanelRenderer panelRenderer, VisualElement root, int version)
        {
            if (root == null) return;
            if (version == _lastBoundVersion && ReferenceEquals(Root, root))
            {
                RefreshAll();
                return;
            }

            _lastBoundVersion = version;
            _pointerHoverDepth = 0;
            Root = root;

            QueryTopBar();
            QueryInspectorAndToast();
            QueryLeftNavAndOpsDrawer();
            QueryStartupModal();
            QueryTutorialCard();
            QueryChartsAndTooltips();

            RegisterHoverBlocking(Root.Q<VisualElement>("CalendarPanel"));
            RegisterHoverBlocking(Root.Q<VisualElement>("KpiPanel"));
            RegisterHoverBlocking(_audioToggleBtn);
            RegisterHoverBlocking(_audioSettingsCard);
            RegisterHoverBlocking(_buildToggleBtn);
            RegisterHoverBlocking(_buildDrawer);
            RegisterHoverBlocking(_inspectorCard);
            RegisterHoverBlocking(Root.Q<VisualElement>("LeftNav"));
            RegisterHoverBlocking(_opsDrawer);
            RegisterHoverBlocking(_tutorialCard);
            RegisterHoverBlocking(_tutorialExpandBtn);

            ApplyStaticLocalization();
            PopulateBuildingCardLabels();
            RefreshAll();
        }

        private void HandleLanguageChanged(GameLanguage _)
        {
            ApplyStaticLocalization();
            PopulateBuildingCardLabels();
            RefreshAudioLabelsOnly();
            RefreshDisplayControls();
            RefreshAll();
        }

        private void SetText(string elementName, string locKey)
        {
            var el = Root?.Q<TextElement>(elementName);
            if (el != null) el.text = Loc.Get(locKey);
        }

        private void ApplyStaticLocalization()
        {
            if (Root == null) return;

            // Top KPIs & Actions
            SetText("LblKpiCash", "kpi.cash");
            SetText("LblKpiPrestige", "kpi.prestige");
            SetText("LblKpiHappiness", "kpi.happiness");
            SetText("LblKpiStaff", "kpi.staff");
            SetText("LblKpiWarehouse", "kpi.warehouse");
            SetText("BtnBuildToggle", "top.build");

            // Left Navigation
            SetText("BtnNavProduction", "nav.production");
            SetText("BtnNavSupply", "nav.supply");
            SetText("BtnNavContracts", "nav.contracts");
            SetText("BtnNavHr", "nav.hr");
            SetText("BtnNavResearch", "nav.research");
            SetText("BtnNavCompany", "nav.company");
            SetText("BtnNavFinance", "nav.finance");

            // Tab Section Headers & Buttons
            SetText("LblSecProdLine", "prod.section_line");
            SetText("BtnHireStarterCrew", "prod.hire_starter");
            SetText("BtnHireOperator", "prod.hire_operator");

            SetText("LblSecSupplyWh", "supply.section_warehouses");
            SetText("LblSecSupplyQuick", "supply.section_quick");
            SetText("BtnBuyParts50", "supply.buy_50");
            SetText("BtnBuyParts100", "supply.buy_100");
            SetText("BtnBuyParts200", "supply.buy_200");

            SetText("LblSecInquiry", "contracts.section_inquiry");
            SetText("BtnSearchCustomer", "contracts.search");

            SetText("LblSecHrSummary", "hr.section_summary");
            SetText("BtnHrSubRecruit", "hr.sub_recruit");
            SetText("BtnFilterAll", "hr.filter_all");
            SetText("BtnFilterOffice", "hr.filter_office");
            SetText("BtnFilterProd", "hr.filter_prod");
            SetText("BtnFilterWarehouse", "hr.filter_warehouse");
            SetText("BtnFilterEng", "hr.filter_eng");
            SetText("LblSecHrScout", "hr.section_scout");
            SetText("BtnScoutOp", "hr.scout_op");
            SetText("BtnScoutAcc", "hr.scout_acc");
            SetText("BtnScoutSales", "hr.scout_sales");
            SetText("BtnScoutRnd", "hr.scout_rnd");
            SetText("BtnHireTopCandidate", "hr.hire_top");
            SetText("LblSecHrRaises", "hr.section_raises");
            SetText("BtnRaise0", "hr.raise_0");
            SetText("BtnRaise3", "hr.raise_3");
            SetText("BtnRaise5", "hr.raise_5");
            SetText("BtnSvcCleaning", "svc.Cleaning");
            SetText("BtnSvcOsha", "svc.Osha");
            SetText("BtnSvcCafeteria", "svc.Cafeteria");
            SetText("BtnSvcTraining", "svc.StaffTraining");
            SetText("BtnSvcInsurance", "svc.DisasterInsurance");

            SetText("LblSecResLabs", "research.section_labs");
            SetText("LblSecResRnd", "research.section_rnd");
            SetText("BtnStartRnd", "research.start_rnd");
            SetText("LblSecResUrge", "research.section_urge");

            SetText("LblSecCompVal", "company.section_val");
            SetText("LblSecCompRivals", "company.section_rivals");
            SetText("LblSecCompRoadmap", "company.section_roadmap");
            SetText("BtnBuyFactory2", "company.buy_factory2");
            SetText("LblSecCompEvents", "company.section_events");

            SetText("LblSecFinCurrent", "finance.section_current");
            SetText("LblSecFinLast", "finance.section_last");
            SetText("LblSecFinLoans", "finance.section_loans");
            SetText("BtnLoanSmall", "finance.loan_small");
            SetText("BtnLoanMedium", "finance.loan_medium");
            SetText("BtnLoanLarge", "finance.loan_large");
            SetText("LblSecFinSave", "finance.section_save");
            SetText("BtnQuickSave", "finance.quick_save");
            SetText("BtnQuickLoad", "finance.quick_load");

            // Build Drawer & Inspector
            SetText("LblBuildHints", "build.hints");
            SetText("BtnInspectorMove", "inspector.move_free");

            // Main Menu & Startup Modal
            SetText("LblMenuSubtitle", "menu.subtitle");
            SetText("BtnMenuContinue", "menu.continue");
            SetText("BtnMenuNewGame", "menu.new_game");
            SetText("BtnMenuLoadToggle", "menu.load_game");
            SetText("BtnMenuSettings", "menu.settings");
            SetText("BtnMenuQuit", "menu.quit");

            SetText("LblStartupTitle", "startup.title");
            SetText("LblStartupSubtitle", "startup.subtitle");
            SetText("LblStartupCompany", "startup.field_company");
            SetText("LblStartupSector", "startup.field_sector");
            SetText("LblSectorAppTitle", "startup.sector_app_title");
            SetText("LblSectorAppDesc", "startup.sector_app_desc");
            SetText("LblSectorAppStat", "startup.sector_app_stat");
            SetText("LblSectorFurTitle", "startup.sector_fur_title");
            SetText("LblSectorFurDesc", "startup.sector_fur_desc");
            SetText("LblSectorFurStat", "startup.sector_fur_stat");
            SetText("LblStartupDiff", "startup.field_diff");
            SetText("LblDiffEasyTitle", "startup.diff_easy_title");
            SetText("LblDiffEasyStat", "startup.diff_easy_stat");
            SetText("LblDiffNormTitle", "startup.diff_norm_title");
            SetText("LblDiffNormStat", "startup.diff_norm_stat");
            SetText("LblDiffHardTitle", "startup.diff_hard_title");
            SetText("LblDiffHardStat", "startup.diff_hard_stat");
            SetText("BtnStartupBack", "startup.back");
            SetText("BtnStartFactory", "startup.confirm");

            // Strike Modal
            SetText("LblStrikeKicker", "strike.kicker");
            SetText("LblStrikeDemandsHeader", "strike.demands_header");
            SetText("LblStrikeNote", "strike.note");
            SetText("BtnStrikeAccept", "strike.accept");
            SetText("BtnStrikeReject", "strike.reject");

            // Settings Panel
            SetText("LblSettingsTitle", "settings.title");
            SetText("LblSettingsSecLang", "settings.sec_lang");
            SetText("LblSettingsSecAudio", "settings.sec_audio");
            SetText("LblSettingsSecGfx", "settings.sec_gfx");
            SetText("BtnAudioTest", "settings.test_sfx");
            SetText("BtnGfxQual0", "settings.qual_low");
            SetText("BtnGfxQual1", "settings.qual_med");
            SetText("BtnGfxQual2", "settings.qual_high");

            RefreshLanguageButtons();
        }

        private void RefreshLanguageButtons()
        {
            bool isTr = Loc.CurrentLanguage == GameLanguage.Turkish;
            _btnMenuLangTr?.EnableInClassList("ops-action-btn--primary", isTr);
            _btnMenuLangEn?.EnableInClassList("ops-action-btn--primary", !isTr);
            _btnSetLangTr?.EnableInClassList("ops-action-btn--primary", isTr);
            _btnSetLangEn?.EnableInClassList("ops-action-btn--primary", !isTr);
        }

        private void QueryTopBar()
        {
            _dateMainLabel = Root.Q<Label>("DateMainLabel");
            _dateSubLabel = Root.Q<Label>("DateSubLabel");
            _cashLabel = Root.Q<Label>("CashValueLabel");
            _prestigeLabel = Root.Q<Label>("PrestigeValueLabel");
            _happinessLabel = Root.Q<Label>("HappinessValueLabel");
            _staffLabel = Root.Q<Label>("StaffValueLabel");
            _warehouseLabel = Root.Q<Label>("WarehouseValueLabel");
            _buildToggleBtn = Root.Q<Button>("BtnBuildToggle");
            _buildDrawer = Root.Q<VisualElement>("BuildDrawer");
            QueryAudioControls();

            var speedMap = new (GameSpeed speed, string name)[]
            {
                (GameSpeed.Paused, "BtnSpeed0"),
                (GameSpeed.Normal1x, "BtnSpeed1"),
                (GameSpeed.Fast2x, "BtnSpeed2"),
                (GameSpeed.Fast3x, "BtnSpeed3"),
                (GameSpeed.Fast4x, "BtnSpeed4"),
                (GameSpeed.Fast6x, "BtnSpeed6"),
                (GameSpeed.Fast8x, "BtnSpeed8")
            };

            for (int i = 0; i < speedMap.Length; i++)
            {
                var speed = speedMap[i].speed;
                var btn = Root.Q<Button>(speedMap[i].name);
                _speedButtons[i] = (speed, btn);
                if (btn != null)
                {
                    btn.clicked += () =>
                    {
                        OnUiClickSfx?.Invoke();
                        _timeController?.SetSpeed(speed);
                    };
                }
            }

            if (_buildToggleBtn != null)
            {
                _buildToggleBtn.clicked += () =>
                {
                    OnUiClickSfx?.Invoke();
                    if (_gridSystemView != null) _gridSystemView.SetBuildMode(!_gridSystemView.IsBuildMode);
                };
            }

            for (int i = 0; i < _buildCards.Length; i++)
            {
                int idx = i;
                var card = Root.Q<Button>($"BtnBuild{i}");
                _buildCards[i] = card;
                if (card != null)
                {
                    card.clicked += () =>
                    {
                        OnUiClickSfx?.Invoke();
                        if (_gridSystemView != null)
                        {
                            _gridSystemView.SelectBuilding(idx);
                            if (!_gridSystemView.IsBuildMode) _gridSystemView.SetBuildMode(true);
                        }
                    };
                }
            }
        }

        private void QueryAudioControls()
        {
            _audioToggleBtn = Root.Q<Button>("BtnAudioToggle");
            _audioSettingsCard = Root.Q<VisualElement>("AudioSettingsCard");
            _lblAudioMaster = Root.Q<Label>("LblAudioMaster");
            _lblAudioMusic = Root.Q<Label>("LblAudioMusic");
            _lblAudioSfx = Root.Q<Label>("LblAudioSfx");
            _lblAudioAmbient = Root.Q<Label>("LblAudioAmbient");
            _sldAudioMaster = Root.Q<Slider>("SldAudioMaster");
            _sldAudioMusic = Root.Q<Slider>("SldAudioMusic");
            _sldAudioSfx = Root.Q<Slider>("SldAudioSfx");
            _sldAudioAmbient = Root.Q<Slider>("SldAudioAmbient");
            _btnAudioMute = Root.Q<Button>("BtnAudioMute");
            _btnSetLangTr = Root.Q<Button>("BtnSetLangTr");
            _btnSetLangEn = Root.Q<Button>("BtnSetLangEn");
            _btnMenuLangTr = Root.Q<Button>("BtnMenuLangTr");
            _btnMenuLangEn = Root.Q<Button>("BtnMenuLangEn");

            BindButton("BtnSetLangTr", () => Loc.SetLanguage(GameLanguage.Turkish));
            BindButton("BtnSetLangEn", () => Loc.SetLanguage(GameLanguage.English));
            BindButton("BtnMenuLangTr", () => Loc.SetLanguage(GameLanguage.Turkish));
            BindButton("BtnMenuLangEn", () => Loc.SetLanguage(GameLanguage.English));

            if (_audioToggleBtn != null)
            {
                _audioToggleBtn.clicked += () =>
                {
                    OnUiClickSfx?.Invoke();
                    SetAudioPanelOpen(!_isAudioPanelOpen);
                };
            }

            BindButton("BtnAudioClose", () => SetAudioPanelOpen(false));
            BindButton("BtnAudioMute", () =>
            {
                _audioManager?.ToggleMute();
                RefreshAudioControls();
            });
            BindButton("BtnAudioTest", () => _audioManager?.PlaySfx(SoundEffectId.CashRegister, 1.0f, 0f));

            // Graphics & Display Settings
            for (int i = 0; i < 3; i++)
            {
                int resIdx = i;
                _gfxResBtns[i] = Root.Q<Button>($"BtnGfxRes{i}");
                if (_gfxResBtns[i] != null)
                {
                    _gfxResBtns[i].clicked += () =>
                    {
                        OnUiClickSfx?.Invoke();
                        _displaySettings.SetResolutionIndex(resIdx);
                        RefreshDisplayControls();
                    };
                }

                int qualIdx = i;
                _gfxQualBtns[i] = Root.Q<Button>($"BtnGfxQual{i}");
                if (_gfxQualBtns[i] != null)
                {
                    _gfxQualBtns[i].clicked += () =>
                    {
                        OnUiClickSfx?.Invoke();
                        _displaySettings.SetQualityTier(qualIdx);
                        RefreshDisplayControls();
                    };
                }
            }

            _gfxScreenModeBtn = Root.Q<Button>("BtnGfxScreenMode");
            _gfxVSyncBtn = Root.Q<Button>("BtnGfxVSync");
            _gfxFpsBtn = Root.Q<Button>("BtnGfxFps");
            BindButton("BtnGfxScreenMode", () => { _displaySettings.ToggleFullScreen(); RefreshDisplayControls(); });
            BindButton("BtnGfxVSync", () => { _displaySettings.ToggleVSync(); RefreshDisplayControls(); });
            BindButton("BtnGfxFps", () => { _displaySettings.CycleFpsCap(); RefreshDisplayControls(); });

            _lblSettingsSecLight = Root.Q<Label>("LblSettingsSecLight");
            var atmoBtnNames = new[] { "BtnAtmoAuto", "BtnAtmoDay", "BtnAtmoSunset", "BtnAtmoNight" };
            for (int i = 0; i < 4; i++)
            {
                var mode = (AtmosphereLightingMode)i;
                _atmoModeBtns[i] = Root.Q<Button>(atmoBtnNames[i]);
                if (_atmoModeBtns[i] != null)
                {
                    _atmoModeBtns[i].clicked += () =>
                    {
                        OnUiClickSfx?.Invoke();
                        IndustrialAtmosphereController.SetLightingMode(mode);
                        RefreshDisplayControls();
                    };
                }
            }

            RefreshDisplayControls();

            _sldAudioMaster?.RegisterValueChangedCallback(evt =>
            {
                _audioManager?.SetMasterVolume(evt.newValue / 100f);
                RefreshAudioLabelsOnly();
            });
            _sldAudioMusic?.RegisterValueChangedCallback(evt =>
            {
                _audioManager?.SetMusicVolume(evt.newValue / 100f);
                RefreshAudioLabelsOnly();
            });
            _sldAudioSfx?.RegisterValueChangedCallback(evt =>
            {
                _audioManager?.SetSfxVolume(evt.newValue / 100f);
                RefreshAudioLabelsOnly();
            });
            _sldAudioAmbient?.RegisterValueChangedCallback(evt =>
            {
                _audioManager?.SetAmbientVolume(evt.newValue / 100f);
                RefreshAudioLabelsOnly();
            });

            RefreshAudioControls();
        }

        public void SetAudioPanelOpen(bool open)
        {
            _isAudioPanelOpen = open;
            _audioSettingsCard?.EnableInClassList("audio-settings-card--hidden", !open);
            if (!open) _pointerHoverDepth = 0;
            RefreshAudioControls();
        }

        private void RefreshAudioControls()
        {
            if (_audioManager == null) return;
            var s = _audioManager.Settings;
            _sldAudioMaster?.SetValueWithoutNotify(Mathf.Round(s.MasterVolume * 100f));
            _sldAudioMusic?.SetValueWithoutNotify(Mathf.Round(s.MusicVolume * 100f));
            _sldAudioSfx?.SetValueWithoutNotify(Mathf.Round(s.SfxVolume * 100f));
            _sldAudioAmbient?.SetValueWithoutNotify(Mathf.Round(s.AmbientVolume * 100f));
            RefreshAudioLabelsOnly();
        }

        private void RefreshAudioLabelsOnly()
        {
            if (_audioManager == null) return;
            var s = _audioManager.Settings;
            if (_lblAudioMaster != null) _lblAudioMaster.text = Loc.Bi($"Genel Ses: %{Mathf.RoundToInt(s.MasterVolume * 100f)}", $"Master Volume: {Mathf.RoundToInt(s.MasterVolume * 100f)}%");
            if (_lblAudioMusic != null) _lblAudioMusic.text = Loc.Bi($"Müzik: %{Mathf.RoundToInt(s.MusicVolume * 100f)}", $"Music: {Mathf.RoundToInt(s.MusicVolume * 100f)}%");
            if (_lblAudioSfx != null) _lblAudioSfx.text = Loc.Bi($"Efektler (SFX): %{Mathf.RoundToInt(s.SfxVolume * 100f)}", $"Effects (SFX): {Mathf.RoundToInt(s.SfxVolume * 100f)}%");
            if (_lblAudioAmbient != null) _lblAudioAmbient.text = Loc.Bi($"Fabrika Ortamı: %{Mathf.RoundToInt(s.AmbientVolume * 100f)}", $"Factory Ambient: {Mathf.RoundToInt(s.AmbientVolume * 100f)}%");
            if (_btnAudioMute != null)
            {
                _btnAudioMute.text = s.IsMuted ? Loc.Get("settings.unmute") : Loc.Get("settings.mute");
                _btnAudioMute.EnableInClassList("ops-action-btn--danger", s.IsMuted);
            }
            if (_audioToggleBtn != null)
            {
                _audioToggleBtn.text = s.IsMuted ? Loc.Get("top.muted") : Loc.Get("top.settings");
                _audioToggleBtn.EnableInClassList("audio-toggle-btn--muted", s.IsMuted);
                _audioToggleBtn.EnableInClassList("audio-toggle-btn--active", _isAudioPanelOpen && !s.IsMuted);
            }
        }

        private void RefreshDisplayControls()
        {
            for (int i = 0; i < 3; i++)
            {
                _gfxResBtns[i]?.EnableInClassList("ops-action-btn--primary", _displaySettings.ResolutionIndex == i);
                _gfxQualBtns[i]?.EnableInClassList("ops-action-btn--primary", _displaySettings.QualityTier == i);
            }

            if (_gfxScreenModeBtn != null)
            {
                _gfxScreenModeBtn.text = _displaySettings.IsFullScreen ? Loc.Get("settings.fullscreen") : Loc.Get("settings.windowed");
            }
            if (_gfxVSyncBtn != null)
            {
                _gfxVSyncBtn.text = _displaySettings.VSyncEnabled ? Loc.Get("settings.vsync_on") : Loc.Get("settings.vsync_off");
                _gfxVSyncBtn.EnableInClassList("ops-action-btn--success", _displaySettings.VSyncEnabled);
            }
            if (_gfxFpsBtn != null)
            {
                _gfxFpsBtn.text = $"FPS: {_displaySettings.CurrentFpsLabel}";
            }

            if (_lblSettingsSecLight != null)
            {
                _lblSettingsSecLight.text = Loc.Bi("IŞIKLANDIRMA & DÖNGÜ", "LIGHTING & DAY CYCLE");
            }
            var curAtmo = IndustrialAtmosphereController.LightingMode;
            string[] atmoLabels =
            {
                Loc.Bi("Oto", "Auto"),
                Loc.Bi("Gündüz", "Day"),
                Loc.Bi("Akşam", "Dusk"),
                Loc.Bi("Gece", "Night")
            };
            for (int i = 0; i < 4; i++)
            {
                if (_atmoModeBtns[i] != null)
                {
                    _atmoModeBtns[i].text = atmoLabels[i];
                    _atmoModeBtns[i].EnableInClassList("ops-action-btn--primary", (int)curAtmo == i);
                }
            }
        }

        private void QueryInspectorAndToast()
        {
            _toastStack = Root.Q<VisualElement>("ToastStack");
            _activeToasts.Clear();
            _inspectorCard = Root.Q<VisualElement>("InspectorCard");
            _inspectorTitle = Root.Q<Label>("InspectorTitle");
            _inspectorSub = Root.Q<Label>("InspectorSub");
            _inspectorProgressFill = Root.Q<VisualElement>("InspectorProgressFill");
            _inspectorStage = Root.Q<Label>("InspectorStage");
            _inspectorCloseBtn = Root.Q<Button>("BtnInspectorClose");
            _inspectorRoofBtn = Root.Q<Button>("BtnInspectorRoof");
            _inspectorUpgradeBtn = Root.Q<Button>("BtnInspectorUpgrade");
            _inspectorMoveBtn = Root.Q<Button>("BtnInspectorMove");

            if (_inspectorCloseBtn != null)
            {
                _inspectorCloseBtn.clicked += () => { OnUiClickSfx?.Invoke(); _gridSystemView?.ClearInspection(); };
            }

            if (_inspectorRoofBtn != null)
            {
                _inspectorRoofBtn.clicked += () =>
                {
                    OnUiClickSfx?.Invoke();
                    if (_gridSystemView != null && !string.IsNullOrEmpty(_inspectedInstanceId))
                    {
                        bool opened = _gridSystemView.ToggleRoofCutaway(_inspectedInstanceId);
                        ShowToast(opened
                            ? Loc.Bi("Çatı açıldı: Üretim binası içi ve makineler görünür.", "Roof opened: factory interior and machines are now visible.")
                            : Loc.Bi("Çatı kapatıldı.", "Roof closed."));
                        RefreshInspectedBuildingCard();
                    }
                };
            }

            if (_inspectorUpgradeBtn != null)
            {
                _inspectorUpgradeBtn.clicked += () =>
                {
                    OnUiClickSfx?.Invoke();
                    if (_session != null && !string.IsNullOrEmpty(_inspectedInstanceId))
                    {
                        _session.TryStartProductionBuildingUpgrade(_inspectedInstanceId);
                        RefreshInspectedBuildingCard();
                    }
                };
            }

            if (_inspectorMoveBtn != null)
            {
                _inspectorMoveBtn.clicked += () =>
                {
                    OnUiClickSfx?.Invoke();
                    if (_gridSystemView != null && !string.IsNullOrEmpty(_inspectedInstanceId))
                    {
                        _gridSystemView.TryStartRelocation(_inspectedInstanceId);
                    }
                };
            }
        }

        private void QueryLeftNavAndOpsDrawer()
        {
            _opsDrawer = Root.Q<VisualElement>("OpsDrawer");
            _opsDrawerTitle = Root.Q<Label>("OpsDrawerTitle");

            var navNames = new[] { "BtnNavProduction", "BtnNavSupply", "BtnNavContracts", "BtnNavHr", "BtnNavResearch", "BtnNavCompany", "BtnNavFinance" };
            var panelNames = new[] { "TabProduction", "TabSupply", "TabContracts", "TabHr", "TabResearch", "TabCompany", "TabFinance" };

            for (int i = 0; i < 7; i++)
            {
                var tab = (OpsTab)i;
                _navButtons[i] = Root.Q<Button>(navNames[i]);
                _opsTabPanels[i] = Root.Q<VisualElement>(panelNames[i]);
                if (_navButtons[i] != null)
                {
                    _navButtons[i].clicked += () => { OnUiClickSfx?.Invoke(); ToggleOpsTab(tab); };
                }
            }

            BindButton("BtnOpsClose", () => SetOpsTab(OpsTab.None));

            _productSelectorBar = Root.Q<VisualElement>("ProductSelectorBar");
            _productSelectorTitle = Root.Q<Label>("ProductSelectorTitle");
            _productPillsWrap = Root.Q<VisualElement>("ProductPillsWrap");
            _productPillButtons.Clear();

            _buyEcoMachineBtn = Root.Q<Button>("BtnBuyEcoMachine");
            _buyStdMachineBtn = Root.Q<Button>("BtnBuyStdMachine");
            _buyAdvMachineBtn = Root.Q<Button>("BtnBuyAdvMachine");
            _stockOrderBtn = Root.Q<Button>("BtnStockOrder50");
            _searchCustomerBtn = Root.Q<Button>("BtnSearchCustomer");
            _startUrgeBtn = Root.Q<Button>("BtnStartUrge");

            _prodSummaryLabel = Root.Q<Label>("ProdSummaryLabel");
            _prodQueueLabel = Root.Q<Label>("ProdQueueLabel");
            _supplyRawLabel = Root.Q<Label>("SupplyRawLabel");
            _supplyShipLabel = Root.Q<Label>("SupplyShipLabel");
            _supplyRecipeLabel = Root.Q<Label>("SupplyRecipeLabel");
            _inquiryInfoLabel = Root.Q<Label>("InquiryInfoLabel");
            _inquiryCostHintLabel = Root.Q<Label>("InquiryCostHintLabel");
            _inquiryFeedbackLabel = Root.Q<Label>("InquiryFeedbackLabel");
            _inquiryOfferRow = Root.Q<VisualElement>("InquiryOfferRow");
            _activeContractsTitle = Root.Q<Label>("ActiveContractsTitle");
            _activeContractsScroll = Root.Q<ScrollView>("ActiveContractsScroll");
            _contractCardViews.Clear();
            _contractsEmptyLabel = null;
            _financeCurrentLabel = Root.Q<Label>("FinanceCurrentLabel");
            _financeFixedLabel = Root.Q<Label>("FinanceFixedLabel");
            _financeLastPeriodLabel = Root.Q<Label>("FinanceLastPeriodLabel");
            _loanStatusLabel = Root.Q<Label>("LoanStatusLabel");

            // Company / Phase 4 elements
            _companyValuationLabel = Root.Q<Label>("CompanyValuationLabel");
            _prestigeBreakdownLabel = Root.Q<Label>("PrestigeBreakdownLabel");
            _leaderboardList = Root.Q<VisualElement>("LeaderboardList");
            _factorySitesList = Root.Q<VisualElement>("FactorySitesList");
            _unlockRoadmapLabel = Root.Q<Label>("UnlockRoadmapLabel");
            _unlockStatusLabel = Root.Q<Label>("UnlockStatusLabel");
            _buyFactory2Btn = Root.Q<Button>("BtnBuyFactory2");
            _toggleAutomationBtn = Root.Q<Button>("BtnToggleAutomation");

            // HR elements
            _hrSummaryLabel = Root.Q<Label>("HrSummaryLabel");
            _hrSeveranceLabel = Root.Q<Label>("HrSeveranceLabel");
            _hrSubRosterBtn = Root.Q<Button>("BtnHrSubRoster");
            _hrSubRecruitBtn = Root.Q<Button>("BtnHrSubRecruit");
            _hrPanelRoster = Root.Q<VisualElement>("HrPanelRoster");
            _hrPanelRecruit = Root.Q<VisualElement>("HrPanelRecruit");
            _staffRosterScroll = Root.Q<ScrollView>("StaffRosterScroll");
            _staffDetailBox = Root.Q<VisualElement>("StaffDetailBox");
            _staffDetailHeader = Root.Q<Label>("StaffDetailHeader");
            _staffDetailMeta = Root.Q<Label>("StaffDetailMeta");
            _transferEmployeeBtn = Root.Q<Button>("BtnTransferEmployee");
            _fireEmployeeBtn = Root.Q<Button>("BtnFireEmployee");

            var filterNames = new[] { "BtnFilterAll", "BtnFilterOffice", "BtnFilterProd", "BtnFilterWarehouse", "BtnFilterEng" };
            for (int i = 0; i < 5; i++)
            {
                var filter = (StaffFilter)i;
                _staffFilterButtons[i] = Root.Q<Button>(filterNames[i]);
                if (_staffFilterButtons[i] != null)
                {
                    _staffFilterButtons[i].clicked += () => { OnUiClickSfx?.Invoke(); SetStaffFilter(filter); };
                }
            }

            for (int i = 0; i < 6; i++)
            {
                _staffRadarLabels[i] = Root.Q<Label>($"StaffRadarLabel{i}");
                _staffRadarFills[i] = Root.Q<VisualElement>($"StaffRadarFill{i}");
                _staffRadarVals[i] = Root.Q<Label>($"StaffRadarVal{i}");
            }

            _candidateHeaderLabel = Root.Q<Label>("CandidateHeaderLabel");
            for (int i = 0; i < 6; i++)
            {
                _radarLabels[i] = Root.Q<Label>($"RadarLabel{i}");
                _radarFills[i] = Root.Q<VisualElement>($"RadarFill{i}");
                _radarVals[i] = Root.Q<Label>($"RadarVal{i}");
            }
            _svcCleaningBtn = Root.Q<Button>("BtnSvcCleaning");
            _svcOshaBtn = Root.Q<Button>("BtnSvcOsha");
            _svcCafeteriaBtn = Root.Q<Button>("BtnSvcCafeteria");
            _svcTrainingBtn = Root.Q<Button>("BtnSvcTraining");
            _svcInsuranceBtn = Root.Q<Button>("BtnSvcInsurance");

            // Phase 5: Strike & Events elements
            _strikeBannerBtn = Root.Q<Button>("BtnStrikeBanner");
            _strikeModalOverlay = Root.Q<VisualElement>("StrikeModalOverlay");
            _strikeModalTitle = Root.Q<Label>("StrikeModalTitle");
            _strikeReasonLabel = Root.Q<Label>("StrikeReasonLabel");
            _strikeDemandBodyLabel = Root.Q<Label>("StrikeDemandBodyLabel");
            _strikeDeadlineLabel = Root.Q<Label>("StrikeDeadlineLabel");
            _strikeAcceptBtn = Root.Q<Button>("BtnStrikeAccept");
            _strikeRejectBtn = Root.Q<Button>("BtnStrikeReject");
            _eventsStatusLabel = Root.Q<Label>("EventsStatusLabel");

            // Research elements
            _researchLabsLabel = Root.Q<Label>("ResearchLabsLabel");
            _rndStatusLabel = Root.Q<Label>("RndStatusLabel");
            _rndProgressFill = Root.Q<VisualElement>("RndProgressFill");
            _urgeStatusLabel = Root.Q<Label>("UrgeStatusLabel");
            _urgeProgressFill = Root.Q<VisualElement>("UrgeProgressFill");

            // Bind Production / Supply / Contracts
            BindButton("BtnHireStarterCrew", () => _session?.TryHireStarterCrew());
            BindButton("BtnHireOperator", () => _session?.TryHireOperator());
            BindButton("BtnBuyEcoMachine", () => _session?.TryBuyMachine(MachineTier.Economic));
            BindButton("BtnBuyStdMachine", () => _session?.TryBuyMachine(MachineTier.Standard));
            BindButton("BtnBuyAdvMachine", () => _session?.TryBuyMachine(MachineTier.Advanced));
            BindButton("BtnStockOrder50", () => _session?.TryCreateStockOrder(50));

            BindButton("BtnBuyParts50", () => _session?.TryBuyPartsForUnits(50));
            BindButton("BtnBuyParts100", () => _session?.TryBuyPartsForUnits(100));
            BindButton("BtnBuyParts200", () => _session?.TryBuyPartsForUnits(200));

            BindButton("BtnOffer15", () => _session?.TrySubmitInquiryOffer(15));
            BindButton("BtnOffer25", () => _session?.TrySubmitInquiryOffer(25));
            BindButton("BtnOffer35", () => _session?.TrySubmitInquiryOffer(35));
            BindButton("BtnOffer50", () => _session?.TrySubmitInquiryOffer(50));
            BindButton("BtnSearchCustomer", () => _session?.RequestNewCustomerInquiry());

            // Bind HR & Services
            BindButton("BtnHrSubRoster", () => SetHrSubTab(HrSubTab.Roster));
            BindButton("BtnHrSubRecruit", () => SetHrSubTab(HrSubTab.Recruit));
            BindButton("BtnFireEmployee", () =>
            {
                if (!string.IsNullOrEmpty(_selectedEmployeeId))
                {
                    _session?.TryFireEmployee(_selectedEmployeeId);
                }
            });
            BindButton("BtnTransferEmployee", () =>
            {
                if (string.IsNullOrEmpty(_selectedEmployeeId) || _session?.MultiFactory == null || _session.MultiFactory.Factories.Count < 2) return;
                Employee emp = null;
                for (int i = 0; i < _session.Hr.Employees.Count; i++)
                {
                    if (_session.Hr.Employees[i].Id == _selectedEmployeeId) { emp = _session.Hr.Employees[i]; break; }
                }
                if (emp == null) return;
                var sites = _session.MultiFactory.Factories;
                int curIdx = 0;
                for (int i = 0; i < sites.Count; i++)
                {
                    if (sites[i].FactoryId == emp.FactoryId) { curIdx = i; break; }
                }
                string nextFactoryId = sites[(curIdx + 1) % sites.Count].FactoryId;
                _session.TryTransferEmployeeToFactory(emp.Id, nextFactoryId);
            });
            BindButton("BtnScoutOp", () => _session?.ScoutCandidates(StaffRole.ProductionOperator));
            BindButton("BtnScoutAcc", () => _session?.ScoutCandidates(StaffRole.Accounting));
            BindButton("BtnScoutSales", () => _session?.ScoutCandidates(StaffRole.SalesMarketing));
            BindButton("BtnScoutRnd", () => _session?.ScoutCandidates(StaffRole.RndEngineer));
            BindButton("BtnHireTopCandidate", () => _session?.TryHireCandidate(0));
            BindButton("BtnRaise0", () => _session?.ApplyAnnualRaiseToAll(0));
            BindButton("BtnRaise3", () => _session?.ApplyAnnualRaiseToAll(3));
            BindButton("BtnRaise5", () => _session?.ApplyAnnualRaiseToAll(5));
            BindButton("BtnSvcCleaning", () => _session?.ToggleService(BusinessServiceType.Cleaning));
            BindButton("BtnSvcOsha", () => _session?.ToggleService(BusinessServiceType.Osha));
            BindButton("BtnSvcCafeteria", () => _session?.ToggleService(BusinessServiceType.Cafeteria));
            BindButton("BtnSvcTraining", () => _session?.ToggleService(BusinessServiceType.StaffTraining));
            BindButton("BtnSvcInsurance", () => _session?.ToggleService(BusinessServiceType.DisasterInsurance));

            // Phase 5: Strike Banner & Modal
            BindButton("BtnStrikeBanner", () => OpenStrikeModal(true));
            BindButton("BtnStrikeClose", () => OpenStrikeModal(false));
            BindButton("BtnStrikeAccept", () =>
            {
                if (_session != null && _session.AcceptStrikeDemands())
                {
                    OpenStrikeModal(false);
                }
            });
            BindButton("BtnStrikeReject", () =>
            {
                _session?.RejectStrikeDemands();
                OpenStrikeModal(false);
            });

            // Bind Research
            BindButton("BtnStartRnd", () => _session?.TryStartNextRndProject());
            BindButton("BtnStartUrge", () => _session?.TryStartStarterProductUpgrade());

            // Bind Phase 4: Company, Fixed-Size OSB Plot Selector, Loans & Save/Load
            _plotPickerLabel = Root.Q<Label>("PlotPickerLabel");
            string[] plotNavNames = { "BtnDist20", "BtnDist40", "BtnDist60" };
            for (int i = 0; i < 3; i++)
            {
                _factoryDistBtns[i] = Root.Q<Button>(plotNavNames[i]);
            }
            if (_factoryDistBtns[0] != null)
            {
                _factoryDistBtns[0].clicked += () =>
                {
                    OnUiClickSfx?.Invoke();
                    CycleSelectedOsbPlot(-1);
                };
            }
            if (_factoryDistBtns[1] != null)
            {
                _factoryDistBtns[1].clicked += () =>
                {
                    OnUiClickSfx?.Invoke();
                    var sel = GetSelectedAvailableOsbPlot();
                    if (sel != null) _session?.FocusOsbPlotPreview(sel.SlotId);
                };
            }
            if (_factoryDistBtns[2] != null)
            {
                _factoryDistBtns[2].clicked += () =>
                {
                    OnUiClickSfx?.Invoke();
                    CycleSelectedOsbPlot(+1);
                };
            }
            BindButton("BtnBuyFactory2", () =>
            {
                var sel = GetSelectedAvailableOsbPlot();
                if (sel != null) _session?.TryBuyOsbPlot(sel.SlotId);
                else _session?.TryBuyIndependentFactory(20);
            });
            BindButton("BtnToggleAutomation", () => _session?.TryTogglePrimaryFactoryAutomation());
            BindButton("BtnLoanSmall", () => _session?.TryTakeBankLoan(LoanPackageTier.Small));
            BindButton("BtnLoanMedium", () => _session?.TryTakeBankLoan(LoanPackageTier.Medium));
            BindButton("BtnLoanLarge", () => _session?.TryTakeBankLoan(LoanPackageTier.Large));
            BindButton("BtnQuickSave", () => _session?.SaveQuickGame("quicksave"));
            BindButton("BtnQuickLoad", () => _session?.LoadQuickGame("quicksave"));
            _openSaveSlotsBtn = Root.Q<Button>("BtnOpenSaveSlots");
            BindButton("BtnOpenSaveSlots", () => OpenPauseMenu(expandSaves: true));
        }

        private void QueryStartupModal()
        {
            _mainMenuOverlay = Root.Q<VisualElement>("MainMenuOverlay");
            _menuContinueBtn = Root.Q<Button>("BtnMenuContinue");
            _menuContinueMeta = Root.Q<Label>("MenuContinueMeta");
            _menuLoadSlotsPanel = Root.Q<VisualElement>("MenuLoadSlotsPanel");
            _menuSlotsContainer = Root.Q<VisualElement>("MenuSlotsContainer");

            // Pause Menu
            _pauseMenuOverlay = Root.Q<VisualElement>("PauseMenuOverlay");
            _pauseTitleLabel = Root.Q<Label>("LblPauseTitle");
            _pauseMetaLabel = Root.Q<Label>("PauseMetaLabel");
            _pauseResumeBtn = Root.Q<Button>("BtnPauseResume");
            _pauseSavesToggleBtn = Root.Q<Button>("BtnPauseSavesToggle");
            _pauseSaveSlotsPanel = Root.Q<VisualElement>("PauseSaveSlotsPanel");
            _pauseSlotsContainer = Root.Q<VisualElement>("PauseSlotsContainer");
            _pauseSettingsBtn = Root.Q<Button>("BtnPauseSettings");
            _pauseMainMenuBtn = Root.Q<Button>("BtnPauseMainMenu");
            _pauseQuitBtn = Root.Q<Button>("BtnPauseQuit");
            _pauseShortcutsLabel = Root.Q<Label>("LblPauseShortcuts");

            BindButton("BtnPauseResume", () => ClosePauseMenu(restoreSpeed: true));
            BindButton("BtnPauseSavesToggle", () =>
            {
                _isPauseSavesExpanded = !_isPauseSavesExpanded;
                RefreshPauseMenu();
            });
            BindButton("BtnPauseSettings", () => SetAudioPanelOpen(!_isAudioPanelOpen));
            BindButton("BtnPauseMainMenu", () =>
            {
                ClosePauseMenu(restoreSpeed: false);
                SetAudioPanelOpen(false);
                SetOpsTab(OpsTab.None);
                _isShowingNewGameSetup = false;
                _isLoadPanelExpanded = false;
                _session?.ReturnToMainMenu(autoSaveBeforeExit: true);
                RefreshStartupModal();
            });
            BindButton("BtnPauseQuit", QuitApplication);

            BindButton("BtnMenuContinue", () =>
            {
                if (FactorySessionController.TryGetLatestSaveSlot(out string slot, out _))
                {
                    _isShowingNewGameSetup = false;
                    _session?.LoadQuickGame(slot);
                    RefreshStartupModal();
                }
            });

            BindButton("BtnMenuNewGame", () =>
            {
                _isShowingNewGameSetup = true;
                _isLoadPanelExpanded = false;
                RefreshStartupModal();
            });

            BindButton("BtnMenuLoadToggle", () =>
            {
                _isLoadPanelExpanded = !_isLoadPanelExpanded;
                RefreshStartupModal();
            });

            BindButton("BtnMenuSettings", () =>
            {
                SetAudioPanelOpen(!_isAudioPanelOpen);
            });

            _menuAchievementsBtn = Root.Q<Button>("BtnMenuAchievements");
            BindButton("BtnMenuAchievements", () => OpenAchievementsModal(true));

            _openAchievementsBtn = Root.Q<Button>("BtnOpenAchievements");
            _scenarioProgressLabel = Root.Q<Label>("ScenarioProgressLabel");
            BindButton("BtnOpenAchievements", () => OpenAchievementsModal(true));

            _achievementsOverlay = Root.Q<VisualElement>("AchievementsOverlay");
            _achievementsTitleLabel = Root.Q<Label>("LblAchievementsTitle");
            _achievementsSubLabel = Root.Q<Label>("LblAchievementsSub");
            _achievementsScroll = Root.Q<ScrollView>("AchievementsScroll");
            BindButton("BtnAchievementsClose", () => OpenAchievementsModal(false));

            _endgameOverlay = Root.Q<VisualElement>("EndgameOverlay");
            _endgameModalCard = Root.Q<VisualElement>("EndgameModalCard");
            _endgameKickerLabel = Root.Q<Label>("EndgameKicker");
            _endgameTitleLabel = Root.Q<Label>("EndgameTitle");
            _endgameSubtitleLabel = Root.Q<Label>("EndgameSubtitle");
            _endgameSummaryHeaderLabel = Root.Q<Label>("LblEndgameSummaryHeader");
            _endgameStatsLabel = Root.Q<Label>("EndgameStatsLabel");
            _endgameEndlessBtn = Root.Q<Button>("BtnEndgameEndless");
            _endgameLoadBtn = Root.Q<Button>("BtnEndgameLoad");
            _endgameMainMenuBtn = Root.Q<Button>("BtnEndgameMainMenu");

            BindButton("BtnEndgameEndless", () =>
            {
                _isEndgameModalOpen = false;
                _displayedEndgameOutcome = EndgameOutcome.None;
                _endgameOverlay?.AddToClassList("startup-overlay--hidden");
                _session?.ContinueInEndlessMode();
            });
            BindButton("BtnEndgameLoad", () =>
            {
                if (FactorySessionController.TryGetLatestSaveSlot(out string latest, out _) && _session != null && _session.LoadQuickGame(latest))
                {
                    _isEndgameModalOpen = false;
                    _displayedEndgameOutcome = EndgameOutcome.None;
                    _endgameOverlay?.AddToClassList("startup-overlay--hidden");
                    RefreshStartupModal();
                }
            });
            BindButton("BtnEndgameMainMenu", () =>
            {
                _isEndgameModalOpen = false;
                _displayedEndgameOutcome = EndgameOutcome.None;
                _endgameOverlay?.AddToClassList("startup-overlay--hidden");
                SetOpsTab(OpsTab.None);
                _isShowingNewGameSetup = false;
                _session?.ReturnToMainMenu(autoSaveBeforeExit: false);
                RefreshStartupModal();
            });

            BindButton("BtnMenuQuit", QuitApplication);

            _startupOverlay = Root.Q<VisualElement>("StartupOverlay");
            _companyNameField = Root.Q<TextField>("CompanyNameField");
            _sectorAppliancesBtn = Root.Q<Button>("BtnSectorAppliances");
            _sectorFurnitureBtn = Root.Q<Button>("BtnSectorFurniture");

            _difficultyBtns[0] = Root.Q<Button>("BtnDiffEasy");
            _difficultyBtns[1] = Root.Q<Button>("BtnDiffNormal");
            _difficultyBtns[2] = Root.Q<Button>("BtnDiffHard");
            for (int i = 0; i < 3; i++)
            {
                var tier = (DifficultyTier)i;
                if (_difficultyBtns[i] != null)
                {
                    _difficultyBtns[i].clicked += () => { OnUiClickSfx?.Invoke(); SelectPendingDifficulty(tier); };
                }
            }
            SelectPendingDifficulty(_pendingDifficulty);

            _lblStartupScenario = Root.Q<Label>("LblStartupScenario");
            _scenarioGoalPreview = Root.Q<Label>("ScenarioGoalPreview");
            for (int i = 0; i < 4; i++)
            {
                var sc = (GameScenarioId)i;
                _scenarioBtns[i] = Root.Q<Button>($"BtnScen{i}");
                if (_scenarioBtns[i] != null)
                {
                    _scenarioBtns[i].clicked += () => { OnUiClickSfx?.Invoke(); SelectPendingScenario(sc); };
                }
            }
            SelectPendingScenario(_pendingScenario);

            if (_sectorAppliancesBtn != null)
            {
                _sectorAppliancesBtn.clicked += () => { OnUiClickSfx?.Invoke(); SelectPendingSector(SectorType.HomeAppliances); };
            }

            if (_sectorFurnitureBtn != null)
            {
                _sectorFurnitureBtn.clicked += () => { OnUiClickSfx?.Invoke(); SelectPendingSector(SectorType.Furniture); };
            }

            BindButton("BtnStartupBack", () =>
            {
                _isShowingNewGameSetup = false;
                RefreshStartupModal();
            });

            BindButton("BtnStartFactory", () =>
            {
                string companyName = _companyNameField != null ? _companyNameField.value : "Karo Sanayi A.Ş.";
                _isShowingNewGameSetup = false;
                _session?.StartNewSession(companyName, _pendingSector, _pendingDifficulty, _pendingScenario);
                RefreshStartupModal();
            });
        }

        private void SelectPendingScenario(GameScenarioId scenario)
        {
            _pendingScenario = scenario;
            if (_lblStartupScenario != null)
            {
                _lblStartupScenario.text = Loc.Bi("OYUN MODU / SENARYO", "GAME MODE / SCENARIO");
            }

            for (int i = 0; i < _scenarioBtns.Length; i++)
            {
                var spec = ScenarioCatalog.Get((GameScenarioId)i);
                if (_scenarioBtns[i] != null)
                {
                    _scenarioBtns[i].text = spec.Title;
                    _scenarioBtns[i].EnableInClassList("scen-pill--selected", i == (int)scenario);
                }
            }

            if (_scenarioGoalPreview != null)
            {
                var chosen = ScenarioCatalog.Get(scenario);
                _scenarioGoalPreview.text = Loc.Bi(
                    $"Hedef: {chosen.GoalSummary}",
                    $"Goal: {chosen.GoalSummary}");
            }
        }

        private void SelectPendingDifficulty(DifficultyTier tier)
        {
            _pendingDifficulty = tier;
            for (int i = 0; i < _difficultyBtns.Length; i++)
            {
                _difficultyBtns[i]?.EnableInClassList("diff-card--selected", i == (int)tier);
            }
        }

        private void SelectPendingSector(SectorType sector)
        {
            _pendingSector = sector;
            _sectorAppliancesBtn?.EnableInClassList("sector-card--selected", sector == SectorType.HomeAppliances);
            _sectorFurnitureBtn?.EnableInClassList("sector-card--selected", sector == SectorType.Furniture);
        }

        private void BindButton(string name, Action handler)
        {
            var btn = Root.Q<Button>(name);
            if (btn != null)
            {
                btn.clicked += () => { OnUiClickSfx?.Invoke(); handler?.Invoke(); };
            }
        }

        public void OpenOpsTab(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex > 6) SetOpsTab(OpsTab.None);
            else SetOpsTab((OpsTab)tabIndex);
        }

        public void ToggleOpsTabIndex(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex > 6) return;
            ToggleOpsTab((OpsTab)tabIndex);
        }

        public void HandleEscapeKey()
        {
            HideTooltip();

            if (_isEndgameModalOpen) return;

            if (_isAchievementsModalOpen)
            {
                OpenAchievementsModal(false);
                return;
            }

            if (_isAudioPanelOpen)
            {
                SetAudioPanelOpen(false);
                return;
            }

            if (_isPauseMenuOpen)
            {
                ClosePauseMenu(restoreSpeed: true);
                return;
            }

            if (_isStrikeModalOpen)
            {
                OpenStrikeModal(false);
                return;
            }

            if (_session != null && !_session.IsSessionStarted)
            {
                if (_isShowingNewGameSetup)
                {
                    _isShowingNewGameSetup = false;
                    RefreshStartupModal();
                }
                return;
            }

            if (_gridSystemView != null)
            {
                if (_gridSystemView.IsRelocating)
                {
                    _gridSystemView.CancelRelocation();
                    return;
                }
                if (_gridSystemView.IsBuildMode)
                {
                    _gridSystemView.SetBuildMode(false);
                    return;
                }
            }

            if (_inspectedInstanceId != null)
            {
                _gridSystemView?.ClearInspection();
                return;
            }

            if (_activeTab != OpsTab.None)
            {
                SetOpsTab(OpsTab.None);
                return;
            }

            OpenPauseMenu(expandSaves: false);
        }

        public void OpenPauseMenu(bool expandSaves = false)
        {
            if (_session == null || !_session.IsSessionStarted) return;
            if (!_isPauseMenuOpen && _timeController != null)
            {
                _speedBeforePauseMenu = _timeController.Clock.Speed;
                _timeController.SetSpeed(GameSpeed.Paused);
            }

            _isPauseMenuOpen = true;
            _isPauseSavesExpanded = expandSaves;
            HideTooltip();
            RefreshPauseMenu();
        }

        public void ClosePauseMenu(bool restoreSpeed)
        {
            if (!_isPauseMenuOpen) return;
            _isPauseMenuOpen = false;
            _isPauseSavesExpanded = false;
            _pauseMenuOverlay?.AddToClassList("startup-overlay--hidden");
            _pointerHoverDepth = 0;

            if (restoreSpeed && _timeController != null && _speedBeforePauseMenu != GameSpeed.Paused)
            {
                _timeController.SetSpeed(_speedBeforePauseMenu);
            }
        }

        private static void QuitApplication()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void OpenStrikeModal(bool open)
        {
            _isStrikeModalOpen = open && _session?.Strike != null && _session.Strike.State != StrikeState.None;
            _strikeModalOverlay?.EnableInClassList("startup-overlay--hidden", !_isStrikeModalOpen);
            RefreshStrikeAndEvents();
        }

        public void OpenHrSubTab(int subTabIndex)
        {
            SetHrSubTab(subTabIndex == 1 ? HrSubTab.Recruit : HrSubTab.Roster);
        }

        private void SetHrSubTab(HrSubTab subTab)
        {
            _activeHrSubTab = subTab;
            bool isRoster = subTab == HrSubTab.Roster;
            _hrPanelRoster?.EnableInClassList("ops-section--hidden", !isRoster);
            _hrPanelRecruit?.EnableInClassList("ops-section--hidden", isRoster);
            _hrSubRosterBtn?.EnableInClassList("hr-subtab-btn--active", isRoster);
            _hrSubRecruitBtn?.EnableInClassList("hr-subtab-btn--active", !isRoster);
            RefreshHrTab();
        }

        private void SetStaffFilter(StaffFilter filter)
        {
            _activeStaffFilter = filter;
            for (int i = 0; i < _staffFilterButtons.Length; i++)
            {
                _staffFilterButtons[i]?.EnableInClassList("staff-filter-btn--active", (int)filter == i);
            }
            RefreshHrTab();
        }

        private static bool MatchesStaffFilter(StaffRole role, StaffFilter filter)
        {
            return filter switch
            {
                StaffFilter.Office => role == StaffRole.Hr || role == StaffRole.Accounting || role == StaffRole.Purchasing || role == StaffRole.SalesMarketing || role == StaffRole.Security || role == StaffRole.RetailSales,
                StaffFilter.Production => role == StaffRole.ProductionOperator,
                StaffFilter.Warehouse => role == StaffRole.RawWarehouse || role == StaffRole.ShippingWarehouse || role == StaffRole.Driver,
                StaffFilter.Engineering => role == StaffRole.RndEngineer || role == StaffRole.ProductEngineer,
                _ => true
            };
        }

        private void ToggleOpsTab(OpsTab tab) => SetOpsTab(_activeTab == tab ? OpsTab.None : tab);

        private void SetOpsTab(OpsTab tab)
        {
            _activeTab = tab;
            bool open = tab != OpsTab.None;

            _opsDrawer?.EnableInClassList("ops-drawer--hidden", !open);
            if (!open) _pointerHoverDepth = 0;

            for (int i = 0; i < 7; i++)
            {
                bool active = (int)tab == i;
                _navButtons[i]?.EnableInClassList("nav-btn--active", active);
                _opsTabPanels[i]?.EnableInClassList("ops-section--hidden", !active);
            }

            if (_opsDrawerTitle != null)
            {
                _opsDrawerTitle.text = tab switch
                {
                    OpsTab.Production => Loc.Get("drawer.production"),
                    OpsTab.Supply => Loc.Get("drawer.supply"),
                    OpsTab.Contracts => Loc.Get("drawer.contracts"),
                    OpsTab.Hr => Loc.Get("drawer.hr"),
                    OpsTab.Research => Loc.Get("drawer.research"),
                    OpsTab.Company => Loc.Get("drawer.company"),
                    OpsTab.Finance => Loc.Get("drawer.finance"),
                    _ => string.Empty
                };
            }

            RefreshSessionPanels();
        }

        private void RegisterHoverBlocking(VisualElement element)
        {
            if (element == null) return;
            element.RegisterCallback<PointerEnterEvent>(_ => _pointerHoverDepth++);
            element.RegisterCallback<PointerLeaveEvent>(_ => _pointerHoverDepth = Mathf.Max(0, _pointerHoverDepth - 1));
        }

        private void SubscribeSystems()
        {
            if (_timeController != null)
            {
                var clock = _timeController.Clock;
                clock.OnSimulationTick += HandleSimulationTick;
                clock.OnSpeedChanged += HandleSpeedChanged;
            }

            if (_gridSystemView != null)
            {
                _gridSystemView.SetPointerOverUiCheck(() => IsPointerOverHud);
                _gridSystemView.SetKeyboardBlockedByUiCheck(() => IsKeyboardCapturedByUi);
                _gridSystemView.OnBuildModeChanged += HandleBuildModeChanged;
                _gridSystemView.OnSelectedBuildingChanged += HandleSelectedBuildingChanged;
                _gridSystemView.OnBuildingInspected += HandleBuildingInspected;
                _gridSystemView.OnPlacementFeedback += ShowToast;
            }

            if (_cameraController != null)
            {
                _cameraController.SetInputBlockChecks(() => IsKeyboardCapturedByUi, () => IsPointerOverHud);
            }

            if (_session != null)
            {
                _session.OnSessionStateChanged += RefreshSessionPanels;
                _session.OnNotification += ShowToast;
                _session.OnCameraFocusRequested += HandleCameraFocusRequested;
                _session.OnRawMaterialsDepleted += HandleRawMaterialsDepleted;
                _session.Tutorial.OnStepCompleted += HandleTutorialStepCompleted;
                _session.OnEndgameTriggered += HandleEndgameTriggered;
                _session.OnAchievementUnlocked += HandleAchievementUnlockedSfx;
            }
        }

        private void UnsubscribeSystems()
        {
            if (_timeController != null)
            {
                var clock = _timeController.Clock;
                clock.OnSimulationTick -= HandleSimulationTick;
                clock.OnSpeedChanged -= HandleSpeedChanged;
            }

            if (_gridSystemView != null)
            {
                _gridSystemView.SetPointerOverUiCheck(null);
                _gridSystemView.SetKeyboardBlockedByUiCheck(null);
                _gridSystemView.OnBuildModeChanged -= HandleBuildModeChanged;
                _gridSystemView.OnSelectedBuildingChanged -= HandleSelectedBuildingChanged;
                _gridSystemView.OnBuildingInspected -= HandleBuildingInspected;
                _gridSystemView.OnPlacementFeedback -= ShowToast;
            }

            if (_cameraController != null)
            {
                _cameraController.SetInputBlockChecks(null, null);
            }

            if (_session != null)
            {
                _session.OnSessionStateChanged -= RefreshSessionPanels;
                _session.OnNotification -= ShowToast;
                _session.OnCameraFocusRequested -= HandleCameraFocusRequested;
                _session.OnRawMaterialsDepleted -= HandleRawMaterialsDepleted;
                _session.Tutorial.OnStepCompleted -= HandleTutorialStepCompleted;
                _session.OnEndgameTriggered -= HandleEndgameTriggered;
                _session.OnAchievementUnlocked -= HandleAchievementUnlockedSfx;
            }
        }

        private void HandleTutorialStepCompleted(TutorialStepId completedStep)
        {
            // Automatically close Build Mode once starter buildings are placed or construction completes!
            if ((completedStep == TutorialStepId.PlaceStarterBuildings || completedStep == TutorialStepId.CompleteConstruction)
                && _gridSystemView != null && _gridSystemView.IsBuildMode)
            {
                _gridSystemView.SetBuildMode(false);
            }
        }

        private void HandleRawMaterialsDepleted()
        {
            SetOpsTab(OpsTab.Supply);
        }

        private void HandleCameraFocusRequested(Vector3 worldPos)
        {
            if (!_cameraController) _cameraController = FindAnyObjectByType<IsometricCameraController>();
            _cameraController?.FocusWorldPosition(worldPos);
        }

        private void RefreshAll()
        {
            if (_timeController != null)
            {
                UpdateCalendar(_timeController.Clock.CurrentDate, _timeController.Clock.Speed);
                UpdateSpeedHighlight(_timeController.Clock.Speed);
            }

            if (_gridSystemView != null)
            {
                HandleBuildModeChanged(_gridSystemView.IsBuildMode);
                HandleSelectedBuildingChanged(_gridSystemView.SelectedBuildingIndex);
            }

            RefreshStartupModal();
            SetOpsTab(_activeTab);
            RefreshSessionPanels();
        }

        private void RefreshStartupModal()
        {
            bool started = _session != null && _session.IsSessionStarted;
            bool showMainMenu = !started && !_isShowingNewGameSetup;
            bool showNewSetup = !started && _isShowingNewGameSetup;

            _mainMenuOverlay?.EnableInClassList("startup-overlay--hidden", !showMainMenu);
            _startupOverlay?.EnableInClassList("startup-overlay--hidden", !showNewSetup);

            if (showMainMenu)
            {
                bool hasLatest = FactorySessionController.TryGetLatestSaveSlot(out string latestSlot, out var latestSnap);
                _menuContinueBtn?.SetEnabled(hasLatest);
                if (_menuContinueMeta != null)
                {
                    _menuContinueMeta.text = hasLatest
                        ? Loc.Bi(
                            $"{latestSnap.CompanyName} · Gün {latestSnap.TotalDaysElapsed + 1} · {Loc.FormatCash(latestSnap.Cash)}",
                            $"{latestSnap.CompanyName} · Day {latestSnap.TotalDaysElapsed + 1} · {Loc.FormatCash(latestSnap.Cash)}")
                        : Loc.Get("menu.no_save");
                }

                _menuLoadSlotsPanel?.EnableInClassList("menu-load-panel--hidden", !_isLoadPanelExpanded);
                if (_isLoadPanelExpanded)
                {
                    PopulateSaveSlotsList(_menuSlotsContainer, allowSaving: false);
                }
            }

            RefreshPauseMenu();
            SelectPendingSector(_pendingSector);
            SelectPendingScenario(_pendingScenario);

            int achUnlocked = _session?.Achievements != null ? _session.Achievements.UnlockedCount : 0;
            int achTotal = _session?.Achievements != null ? _session.Achievements.TotalCount : 12;
            if (_menuAchievementsBtn != null)
            {
                _menuAchievementsBtn.text = Loc.Bi($"★ BAŞARIMLAR ({achUnlocked}/{achTotal})", $"★ ACHIEVEMENTS ({achUnlocked}/{achTotal})");
            }
            if (_isAchievementsModalOpen) RefreshAchievementsModal();
            if (_isEndgameModalOpen) RefreshEndgameModal();
        }

        public void OpenAchievementsModal(bool open)
        {
            _isAchievementsModalOpen = open;
            _achievementsOverlay?.EnableInClassList("startup-overlay--hidden", !open);
            if (open) RefreshAchievementsModal();
            else _pointerHoverDepth = 0;
        }

        private void RefreshAchievementsModal()
        {
            if (_achievementsScroll == null || _session == null) return;
            var tracker = _session.Achievements;
            if (_achievementsTitleLabel != null)
            {
                _achievementsTitleLabel.text = Loc.Bi(
                    $"★ BAŞARIMLAR ({tracker.UnlockedCount} / {tracker.TotalCount})",
                    $"★ ACHIEVEMENTS ({tracker.UnlockedCount} / {tracker.TotalCount})");
            }
            if (_achievementsSubLabel != null)
            {
                _achievementsSubLabel.text = Loc.Bi(
                    "Kilidi açılan başarımlar tüm oyun kayıtlarında kalıcı olarak saklanır.",
                    "Unlocked achievements persist permanently across all saves.");
            }

            _achievementsScroll.Clear();
            var list = tracker.All;
            for (int i = 0; i < list.Count; i++)
            {
                var def = list[i];
                bool unlocked = tracker.IsUnlocked(def.Id);

                var row = new VisualElement();
                row.AddToClassList("ach-row");
                if (unlocked) row.AddToClassList("ach-row--unlocked");

                var badge = new Label(unlocked ? "★" : "○") { pickingMode = PickingMode.Ignore };
                badge.AddToClassList("ach-badge");
                if (unlocked) badge.AddToClassList("ach-badge--unlocked");

                var col = new VisualElement { pickingMode = PickingMode.Ignore };
                col.AddToClassList("ach-text-col");

                var title = new Label(def.Title) { pickingMode = PickingMode.Ignore };
                title.AddToClassList("ach-title");
                var desc = new Label(def.Description) { pickingMode = PickingMode.Ignore };
                desc.AddToClassList("ach-desc");

                col.Add(title);
                col.Add(desc);
                row.Add(badge);
                row.Add(col);
                _achievementsScroll.Add(row);
            }
        }

        private void HandleAchievementUnlockedSfx(AchievementDefinition _)
        {
            _audioManager?.PlaySfx(SoundEffectId.MilestoneFanfare);
        }

        private void HandleEndgameTriggered(EndgameOutcome outcome)
        {
            ShowEndgameOutcome(outcome);
        }

        public void ShowEndgameOutcome(EndgameOutcome outcome)
        {
            if (outcome == EndgameOutcome.None) return;
            _displayedEndgameOutcome = outcome;
            _isEndgameModalOpen = true;
            ClosePauseMenu(restoreSpeed: false);
            OpenAchievementsModal(false);
            bool isVictory = outcome == EndgameOutcome.VictorySandboxLeader || outcome == EndgameOutcome.VictoryScenarioComplete;
            _audioManager?.PlaySfx(isVictory ? SoundEffectId.MilestoneFanfare : SoundEffectId.WarningAlert);
            RefreshEndgameModal();
        }

        private void RefreshEndgameModal()
        {
            if (_endgameOverlay == null || _session == null) return;
            _endgameOverlay.EnableInClassList("startup-overlay--hidden", !_isEndgameModalOpen);
            if (!_isEndgameModalOpen) return;

            bool isVictory = _displayedEndgameOutcome == EndgameOutcome.VictorySandboxLeader
                || _displayedEndgameOutcome == EndgameOutcome.VictoryScenarioComplete;

            _endgameModalCard?.EnableInClassList("endgame-modal--defeat", !isVictory);
            _endgameTitleLabel?.EnableInClassList("endgame-title--defeat", !isVictory);

            if (_endgameKickerLabel != null)
            {
                _endgameKickerLabel.text = isVictory
                    ? Loc.Bi("KARO GAMES · SANAYİ ZAFERİ", "KARO GAMES · INDUSTRIAL VICTORY")
                    : Loc.Bi("KARO GAMES · ŞİRKET KARNESİ", "KARO GAMES · COMPANY REPORT");
            }

            var scSpec = ScenarioCatalog.Get(_session.ActiveScenario);
            if (_endgameTitleLabel != null)
            {
                _endgameTitleLabel.text = _displayedEndgameOutcome switch
                {
                    EndgameOutcome.VictorySandboxLeader => Loc.Bi("ZAFER! SEKTÖR LİDERİSİN!", "VICTORY! INDUSTRY LEADER!"),
                    EndgameOutcome.VictoryScenarioComplete => Loc.Bi($"SENARYO TAMAMLANDI: {scSpec.Title}", $"SCENARIO CLEARED: {scSpec.Title}"),
                    EndgameOutcome.DefeatBankruptcy => Loc.Bi("İFLAS — ŞİRKET KAPANDI", "BANKRUPTCY — COMPANY INSOLVENT"),
                    _ => Loc.Bi("SENARYO SÜRESİ DOLDU", "SCENARIO DEADLINE EXPIRED")
                };
            }

            if (_endgameSubtitleLabel != null)
            {
                _endgameSubtitleLabel.text = _displayedEndgameOutcome switch
                {
                    EndgameOutcome.VictorySandboxLeader => Loc.Bi(
                        $"{_session.CompanyName}, tüm rakipleri geride bırakarak sektörün zirvesine yerleşti!",
                        $"{_session.CompanyName} surpassed every rival to claim #1 in the industry!"),
                    EndgameOutcome.VictoryScenarioComplete => Loc.Bi(
                        $"Hedef başarıyla tamamlandı: {scSpec.GoalSummary}",
                        $"Objective completed: {scSpec.GoalSummary}"),
                    EndgameOutcome.DefeatBankruptcy => Loc.Bi(
                        "Sürdürülemez nakit krizi ve ödenemeyen borçlar nedeniyle şirket tasfiye edildi.",
                        "Sustained insolvency and unpaid debt forced company liquidation."),
                    _ => Loc.Bi(
                        $"Belirlenen sürede hedefe ulaşılamadı: {scSpec.GoalSummary}",
                        $"Goal was not reached before the deadline: {scSpec.GoalSummary}")
                };
            }

            if (_endgameSummaryHeaderLabel != null)
            {
                _endgameSummaryHeaderLabel.text = Loc.Bi("ŞİRKET PERFORMANS ÖZETİ", "COMPANY PERFORMANCE REPORT");
            }

            if (_endgameStatsLabel != null)
            {
                var input = _session.BuildScenarioEvaluationInput();
                string diff = FactorySessionController.GetDifficultyDisplayNameTr(_session.ActiveDifficulty);
                int achU = _session.Achievements != null ? _session.Achievements.UnlockedCount : 0;
                int achT = _session.Achievements != null ? _session.Achievements.TotalCount : 12;
                _endgameStatsLabel.text = Loc.Bi(
                    $"Şirket: {_session.CompanyName} ({scSpec.Title} · {diff})\n" +
                    $"Geçen Süre: {input.CurrentDay + 1} gün · Liderlik Sırası: #{input.PlayerRank}\n" +
                    $"Nakit: {Loc.FormatCash(input.Cash)} · Şirket Değeri: {Loc.FormatCash(input.CompanyValue)}\n" +
                    $"Prestij: {input.Prestige}/100 · Teslimat: {input.TotalDeliveries} · Üretim: {_session.Progression.TotalUnitsProduced:N0} adet (Ort. Kalite: {input.AverageQuality})\n" +
                    $"Açılan Başarımlar: {achU} / {achT}",
                    $"Company: {_session.CompanyName} ({scSpec.Title} · {diff})\n" +
                    $"Elapsed: {input.CurrentDay + 1} days · Leaderboard Rank: #{input.PlayerRank}\n" +
                    $"Cash: {Loc.FormatCash(input.Cash)} · Company Valuation: {Loc.FormatCash(input.CompanyValue)}\n" +
                    $"Prestige: {input.Prestige}/100 · Deliveries: {input.TotalDeliveries} · Output: {_session.Progression.TotalUnitsProduced:N0} pcs (Avg Qual: {input.AverageQuality})\n" +
                    $"Achievements Unlocked: {achU} / {achT}");
            }

            if (_endgameEndlessBtn != null)
            {
                _endgameEndlessBtn.style.display = isVictory ? DisplayStyle.Flex : DisplayStyle.None;
                _endgameEndlessBtn.text = Loc.Bi("SONSUZ MODDA DEVAM ET", "CONTINUE ENDLESS MODE");
            }
            if (_endgameLoadBtn != null)
            {
                bool hasSave = FactorySessionController.TryGetLatestSaveSlot(out _, out _);
                _endgameLoadBtn.style.display = !isVictory ? DisplayStyle.Flex : DisplayStyle.None;
                _endgameLoadBtn.SetEnabled(hasSave);
                _endgameLoadBtn.text = Loc.Bi("SON KAYDI YÜKLE", "LOAD LAST SAVE");
            }
            if (_endgameMainMenuBtn != null)
            {
                _endgameMainMenuBtn.text = Loc.Bi("ANA MENÜ", "MAIN MENU");
            }
        }

        private void RefreshPauseMenu()
        {
            bool show = _isPauseMenuOpen && _session != null && _session.IsSessionStarted;
            _pauseMenuOverlay?.EnableInClassList("startup-overlay--hidden", !show);

            if (_openSaveSlotsBtn != null)
            {
                _openSaveSlotsBtn.text = Loc.Bi("Kayıt Yuvalarını Yönet (5 Slot)", "Manage Save Slots (5 Slots)");
            }

            if (!show) return;

            if (_pauseTitleLabel != null) _pauseTitleLabel.text = Loc.Bi("OYUN DURAKLATILDI", "GAME PAUSED");
            if (_pauseMetaLabel != null)
            {
                int day = _timeController != null ? _timeController.Clock.CurrentDate.TotalDaysElapsed + 1 : 1;
                string diff = FactorySessionController.GetDifficultyDisplayNameTr(_session.ActiveDifficulty);
                _pauseMetaLabel.text = Loc.Bi(
                    $"{_session.CompanyName} · Gün {day} · {Loc.FormatCash(_session.Finances.Cash)} · {diff}",
                    $"{_session.CompanyName} · Day {day} · {Loc.FormatCash(_session.Finances.Cash)} · {diff}");
            }
            if (_pauseResumeBtn != null) _pauseResumeBtn.text = Loc.Bi("DEVAM ET [Esc]", "RESUME [Esc]");
            if (_pauseSavesToggleBtn != null)
            {
                _pauseSavesToggleBtn.text = _isPauseSavesExpanded
                    ? Loc.Bi("KAYIT YUVALARINI GİZLE", "HIDE SAVE SLOTS")
                    : Loc.Bi("KAYDET / YÜKLE (5 YUVA)", "SAVE / LOAD SLOTS (5)");
            }
            if (_pauseSettingsBtn != null) _pauseSettingsBtn.text = Loc.Get("menu.settings");
            if (_pauseMainMenuBtn != null) _pauseMainMenuBtn.text = Loc.Bi("ANA MENÜYE DÖN (Oto-Kaydet)", "MAIN MENU (Auto-Save)");
            if (_pauseQuitBtn != null) _pauseQuitBtn.text = Loc.Get("menu.quit");
            if (_pauseShortcutsLabel != null)
            {
                _pauseShortcutsLabel.text = Loc.Bi(
                    "Space: Duraklat · +/-: Hız · B: İnşaat · R: Döndür · F1–F7: Sekmeler · F9: Hızlı Kayıt · Home: Fabrika",
                    "Space: Pause · +/-: Speed · B: Build · R: Rotate · F1–F7: Tabs · F9: Quick Save · Home: Center");
            }

            _pauseSaveSlotsPanel?.EnableInClassList("menu-load-panel--hidden", !_isPauseSavesExpanded);
            if (_isPauseSavesExpanded)
            {
                PopulateSaveSlotsList(_pauseSlotsContainer, allowSaving: true);
            }
        }

        private void PopulateSaveSlotsList(VisualElement container, bool allowSaving)
        {
            if (container == null) return;
            container.Clear();

            var slots = SaveGameSerializer.ListAllSlotSummaries();
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                string slotId = slot.SlotId;

                var row = new VisualElement();
                row.AddToClassList("save-slot-row");
                if (slot.Exists) row.AddToClassList("save-slot-row--occupied");

                var info = new VisualElement();
                info.AddToClassList("save-slot-info");
                info.pickingMode = PickingMode.Ignore;

                string slotTitle = GetSaveSlotDisplayName(slotId);
                string titleText = slot.Exists
                    ? $"{slotTitle} — {slot.CompanyName}"
                    : Loc.Bi($"{slotTitle} — Boş Yuva", $"{slotTitle} — Empty Slot");

                var titleLbl = new Label(titleText) { pickingMode = PickingMode.Ignore };
                titleLbl.AddToClassList("save-slot-title");
                info.Add(titleLbl);

                string metaText;
                if (slot.Exists)
                {
                    string diff = FactorySessionController.GetDifficultyDisplayNameTr((DifficultyTier)Mathf.Clamp(slot.DifficultyTier, 0, 2));
                    string stamp = DateTime.TryParse(slot.SavedAtUtc, out var dt) ? dt.ToLocalTime().ToString("dd.MM HH:mm") : string.Empty;
                    metaText = Loc.Bi(
                        $"Gün {slot.DayNumber} · {Loc.FormatCash(slot.Cash)} · {diff}" + (string.IsNullOrEmpty(stamp) ? "" : $" · {stamp}"),
                        $"Day {slot.DayNumber} · {Loc.FormatCash(slot.Cash)} · {diff}" + (string.IsNullOrEmpty(stamp) ? "" : $" · {stamp}"));
                }
                else
                {
                    metaText = slot.IsReadOnlySave
                        ? Loc.Bi("Dönem sonunda otomatik kaydedilir.", "Auto-saved at period end & menu exit.")
                        : Loc.Bi("Kaydetmek için sağdaki Kaydet butonuna tıkla.", "Click Save on the right to store progress.");
                }

                var metaLbl = new Label(metaText) { pickingMode = PickingMode.Ignore };
                metaLbl.AddToClassList("save-slot-meta");
                info.Add(metaLbl);

                var actions = new VisualElement();
                actions.AddToClassList("save-slot-actions");

                if (allowSaving && !slot.IsReadOnlySave)
                {
                    var saveBtn = new Button(() =>
                    {
                        OnUiClickSfx?.Invoke();
                        _session?.SaveQuickGame(slotId);
                        RefreshPauseMenu();
                    }) { text = Loc.Bi("Kaydet", "Save") };
                    saveBtn.AddToClassList("slot-mini-btn");
                    saveBtn.AddToClassList("slot-mini-btn--save");
                    actions.Add(saveBtn);
                }

                if (slot.Exists)
                {
                    var loadBtn = new Button(() =>
                    {
                        OnUiClickSfx?.Invoke();
                        if (_session != null && _session.LoadQuickGame(slotId))
                        {
                            _isShowingNewGameSetup = false;
                            _isLoadPanelExpanded = false;
                            ClosePauseMenu(restoreSpeed: false);
                            RefreshStartupModal();
                        }
                    }) { text = Loc.Bi("Yükle", "Load") };
                    loadBtn.AddToClassList("slot-mini-btn");
                    loadBtn.AddToClassList("slot-mini-btn--load");
                    actions.Add(loadBtn);

                    var delBtn = new Button(() =>
                    {
                        OnUiClickSfx?.Invoke();
                        _session?.DeleteSaveSlot(slotId);
                        RefreshStartupModal();
                    }) { text = "×" };
                    delBtn.AddToClassList("slot-mini-btn");
                    delBtn.AddToClassList("slot-mini-btn--del");
                    actions.Add(delBtn);
                }

                row.Add(info);
                row.Add(actions);
                container.Add(row);
            }
        }

        private static string GetSaveSlotDisplayName(string slotId)
        {
            return slotId switch
            {
                "autosave" => Loc.Bi("Oto Kayıt", "Auto Save"),
                "quicksave" => Loc.Bi("Hızlı Kayıt", "Quick Save"),
                "slot1" => Loc.Bi("Yuva 1", "Slot 1"),
                "slot2" => Loc.Bi("Yuva 2", "Slot 2"),
                "slot3" => Loc.Bi("Yuva 3", "Slot 3"),
                _ => slotId
            };
        }

        private void RefreshSessionPanels()
        {
            if (_session == null) return;

            RefreshStartupModal();
            SetCash(_session.Finances.Cash);
            SetPrestige(_session.Prestige);
            SetHappiness(_session.Happiness);
            SetStaffCount(_session.TotalStaffCount);
            SetWarehouseFill(_session.RawWarehouse.FillPercent, _session.ShippingWarehouse.FillPercent);

            if (Root == null) return;

            RefreshProductionAndSupply();
            RefreshProductSelectorBar();
            RefreshContracts();
            RefreshBuildCardLockStates();
            RefreshHrTab();
            RefreshResearchTab();
            RefreshCompanyTab();
            RefreshFinanceTab();
            RefreshInspectedBuildingCard();
            RefreshStrikeAndEvents();
            RefreshTutorialCard();
        }

        private void QueryTutorialCard()
        {
            _tutorialCard = Root.Q<VisualElement>("TutorialCard");
            _tutorialHeaderLabel = Root.Q<Label>("TutorialHeaderLabel");
            _tutorialProgressFill = Root.Q<VisualElement>("TutorialProgressFill");
            _tutorialTitleLabel = Root.Q<Label>("TutorialTitleLabel");
            _tutorialDescLabel = Root.Q<Label>("TutorialDescLabel");
            _tutorialActionBtn = Root.Q<Button>("BtnTutorialAction");
            _tutorialHideBtn = Root.Q<Button>("BtnTutorialHide");
            _tutorialSkipBtn = Root.Q<Button>("BtnTutorialSkip");
            _tutorialExpandBtn = Root.Q<Button>("BtnTutorialExpand");

            BindButton("BtnTutorialHide", () =>
            {
                _session?.Tutorial.SetCollapsed(true);
                _pointerHoverDepth = 0;
                RefreshTutorialCard();
            });
            BindButton("BtnTutorialExpand", () =>
            {
                _session?.Tutorial.SetCollapsed(false);
                RefreshTutorialCard();
            });
            BindButton("BtnTutorialSkip", () =>
            {
                _session?.Tutorial.Skip();
                _pointerHoverDepth = 0;
                RefreshTutorialCard();
            });
            BindButton("BtnTutorialAction", ExecuteTutorialStepAction);
        }

        private void ExecuteTutorialStepAction()
        {
            if (_session == null || !_session.Tutorial.IsActive) return;
            switch (_session.Tutorial.CurrentStep)
            {
                case TutorialStepId.PlaceStarterBuildings:
                    if (_gridSystemView != null)
                    {
                        _gridSystemView.SetBuildMode(true);
                        _gridSystemView.SelectBuilding(0);
                    }
                    break;
                case TutorialStepId.CompleteConstruction:
                    _gridSystemView?.SetBuildMode(false);
                    _timeController?.SetSpeed(GameSpeed.Fast4x);
                    break;
                case TutorialStepId.HireStarterCrew:
                case TutorialStepId.BuyFirstMachine:
                    SetOpsTab(OpsTab.Production);
                    break;
                case TutorialStepId.BuyRawParts:
                    SetOpsTab(OpsTab.Supply);
                    break;
                case TutorialStepId.SignFirstContract:
                case TutorialStepId.DeliverFirstContract:
                    SetOpsTab(OpsTab.Contracts);
                    break;
            }
        }

        private void RefreshTutorialCard()
        {
            if (_tutorialCard == null || _tutorialExpandBtn == null) return;

            bool show = _session != null && _session.IsSessionStarted && _session.Tutorial.IsActive;
            bool collapsed = show && _session.Tutorial.IsCollapsed;

            _tutorialCard.EnableInClassList("tutorial-card--hidden", !show || collapsed);
            _tutorialExpandBtn.EnableInClassList("tutorial-card--hidden", !collapsed);

            // Clear button highlights first
            _buildToggleBtn?.RemoveFromClassList("tutorial-target-highlight");
            for (int i = 0; i < _navButtons.Length; i++)
            {
                _navButtons[i]?.RemoveFromClassList("tutorial-target-highlight");
            }

            if (!show) return;

            var tut = _session.Tutorial;
            var snap = _session.BuildTutorialSnapshot();
            int stepIdx = (int)tut.CurrentStep;

            if (_tutorialHideBtn != null) _tutorialHideBtn.text = Loc.Get("tut.hide");
            if (_tutorialSkipBtn != null) _tutorialSkipBtn.text = Loc.Get("tut.skip");
            if (_tutorialExpandBtn != null) _tutorialExpandBtn.text = Loc.Format("tut.show", tut.CurrentStepNumber, OnboardingTutorialTracker.TotalSteps);

            if (_tutorialHeaderLabel != null)
            {
                _tutorialHeaderLabel.text = Loc.Format("tut.header", tut.CurrentStepNumber, OnboardingTutorialTracker.TotalSteps);
            }
            if (_tutorialProgressFill != null)
            {
                _tutorialProgressFill.style.width = Length.Percent(tut.ProgressPercent);
            }
            if (_tutorialTitleLabel != null)
            {
                _tutorialTitleLabel.text = Loc.Get($"tut.step{stepIdx}.title");
            }
            if (_tutorialDescLabel != null)
            {
                if (tut.CurrentStep == TutorialStepId.PlaceStarterBuildings)
                    _tutorialDescLabel.text = Loc.Format("tut.step0.desc", snap.PlacedStarterCount);
                else if (tut.CurrentStep == TutorialStepId.CompleteConstruction)
                    _tutorialDescLabel.text = Loc.Format("tut.step1.desc", snap.CompletedStarterCount);
                else
                    _tutorialDescLabel.text = Loc.Get($"tut.step{stepIdx}.desc");
            }
            if (_tutorialActionBtn != null)
            {
                _tutorialActionBtn.text = Loc.Get($"tut.step{stepIdx}.action");
            }

            // Subtle highlight on the target HUD button for the active tutorial step
            switch (tut.CurrentStep)
            {
                case TutorialStepId.PlaceStarterBuildings:
                    _buildToggleBtn?.AddToClassList("tutorial-target-highlight");
                    break;
                case TutorialStepId.HireStarterCrew:
                case TutorialStepId.BuyFirstMachine:
                    _navButtons[(int)OpsTab.Production]?.AddToClassList("tutorial-target-highlight");
                    break;
                case TutorialStepId.BuyRawParts:
                    _navButtons[(int)OpsTab.Supply]?.AddToClassList("tutorial-target-highlight");
                    break;
                case TutorialStepId.SignFirstContract:
                case TutorialStepId.DeliverFirstContract:
                    _navButtons[(int)OpsTab.Contracts]?.AddToClassList("tutorial-target-highlight");
                    break;
            }
        }

        private void RefreshProductSelectorBar()
        {
            if (_productSelectorBar == null || _productPillsWrap == null || _session == null) return;
            bool showBar = _activeTab == OpsTab.Production || _activeTab == OpsTab.Supply || _activeTab == OpsTab.Contracts || _activeTab == OpsTab.Research;
            _productSelectorBar.EnableInClassList("product-selector-bar--hidden", !showBar);
            if (!showBar) return;

            string selId = _session.SelectedProductId;
            int selLvl = Math.Max(1, _session.Research.GetProductLevel(selId));
            if (_productSelectorTitle != null)
            {
                _productSelectorTitle.text = Loc.Format("prod.active_product_fmt", FactorySessionController.GetProductDisplayNameTr(selId), selLvl);
            }

            var unlocked = _session.GetUnlockedSectorProducts();
            _seenProductIdsScratch.Clear();
            for (int i = 0; i < unlocked.Count; i++)
            {
                var p = unlocked[i];
                _seenProductIdsScratch.Add(p.Id);
                string locProdName = FactorySessionController.GetProductDisplayNameTr(p.Id);
                if (!_productPillButtons.TryGetValue(p.Id, out var btn))
                {
                    string capturedId = p.Id;
                    btn = new Button(() =>
                    {
                        OnUiClickSfx?.Invoke();
                        _session?.SetSelectedProduct(capturedId);
                    })
                    { text = locProdName };
                    btn.AddToClassList("product-pill");
                    _productPillButtons[p.Id] = btn;
                    _productPillsWrap.Add(btn);
                }

                btn.text = locProdName;
                btn.EnableInClassList("product-pill--active", p.Id == selId);
            }

            _staleProductIdsScratch.Clear();
            foreach (var key in _productPillButtons.Keys)
            {
                if (!_seenProductIdsScratch.Contains(key)) _staleProductIdsScratch.Add(key);
            }
            for (int i = 0; i < _staleProductIdsScratch.Count; i++)
            {
                string key = _staleProductIdsScratch[i];
                _productPillButtons[key].RemoveFromHierarchy();
                _productPillButtons.Remove(key);
            }
        }

        private void RefreshProductionAndSupply()
        {
            var prod = _session.Catalog.Products[_session.SelectedProductId];
            string prodName = FactorySessionController.GetProductDisplayNameTr(prod.Id);

            if (_prodSummaryLabel != null)
            {
                if (!_session.HasProductionReady)
                {
                    _prodSummaryLabel.text = Loc.Bi(
                        "Önce Üretim Binası (2×4) inşaatı tamamlanmalı.",
                        "Complete a Production Hall (2×4) first.");
                }
                else
                {
                    int running = 0;
                    int forSelected = 0;
                    for (int i = 0; i < _session.Production.Machines.Count; i++)
                    {
                        var m = _session.Production.Machines[i];
                        if (m.AssignedOperators > 0) running++;
                        if (m.Spec.ProductId == prod.Id) forSelected++;
                    }
                    _prodSummaryLabel.text = Loc.Bi(
                        $"Makine: {_session.Production.Machines.Count}/{_session.MachineSlotCapacity} ({prodName}: {forSelected} · Aktif: {running}) · Operatör: {_session.OperatorStaffCount}",
                        $"Machines: {_session.Production.Machines.Count}/{_session.MachineSlotCapacity} ({prodName}: {forSelected} · Active: {running}) · Ops: {_session.OperatorStaffCount}");
                }
            }

            var ecoSpec = _session.Catalog.FindMachineSpec(prod.Id, MachineTier.Economic);
            var stdSpec = _session.Catalog.FindMachineSpec(prod.Id, MachineTier.Standard);
            var advSpec = _session.Catalog.FindMachineSpec(prod.Id, MachineTier.Advanced);
            if (_buyEcoMachineBtn != null && ecoSpec != null) _buyEcoMachineBtn.text = Loc.Bi($"Eko {ecoSpec.PurchaseCost / 1000}k ({ecoSpec.DailyOutputAtFullStaff}/g)", $"Eco ${ecoSpec.PurchaseCost / 1000}k ({ecoSpec.DailyOutputAtFullStaff}/d)");
            if (_buyStdMachineBtn != null && stdSpec != null) _buyStdMachineBtn.text = Loc.Bi($"Std {stdSpec.PurchaseCost / 1000}k ({stdSpec.DailyOutputAtFullStaff}/g)", $"Std ${stdSpec.PurchaseCost / 1000}k ({stdSpec.DailyOutputAtFullStaff}/d)");
            if (_buyAdvMachineBtn != null && advSpec != null) _buyAdvMachineBtn.text = Loc.Bi($"Gel {advSpec.PurchaseCost / 1000}k ({advSpec.DailyOutputAtFullStaff}/g)", $"Adv ${advSpec.PurchaseCost / 1000}k ({advSpec.DailyOutputAtFullStaff}/d)");
            if (_stockOrderBtn != null) _stockOrderBtn.text = Loc.Bi($"+50 Adet {prodName} Stoğa Üret", $"+50 {prodName} Stock Order");
            if (_searchCustomerBtn != null) _searchCustomerBtn.text = Loc.Bi($"Yeni Müşteri Ara ({prodName})", $"Find Customer ({prodName})");

            if (_prodQueueLabel != null)
            {
                int pending = 0, goodDone = 0, defects = 0;
                for (int i = 0; i < _session.Production.Orders.Count; i++)
                {
                    var o = _session.Production.Orders[i];
                    if (!o.IsCompleted) pending++;
                    goodDone += o.ProducedGoodCount;
                    defects += o.DefectiveCount;
                }
                _prodQueueLabel.text = Loc.Bi(
                    $"Aktif Emir: {pending} · Üretilen: {goodDone} sağlam / {defects} hurda",
                    $"Active Orders: {pending} · Produced: {goodDone} good / {defects} scrap");
            }

            if (_supplyRawLabel != null)
            {
                _supplyRawLabel.text = Loc.Bi(
                    $"Parça Deposu: {_session.RawWarehouse.UsedVolume:N0} / {_session.RawWarehouse.TotalCapacity:N0} (%{_session.RawWarehouse.FillPercent})",
                    $"Parts Warehouse: {_session.RawWarehouse.UsedVolume:N0} / {_session.RawWarehouse.TotalCapacity:N0} ({_session.RawWarehouse.FillPercent}%)");
            }

            if (_supplyShipLabel != null)
            {
                int finishedQty = _session.ShippingWarehouse.GetTotalQuantity(prod.Id);
                string fleetNote = _session.HasVehicleGarageReady ? Loc.Bi(" · Filo -%35", " · Fleet -35%") : "";
                _supplyShipLabel.text = Loc.Bi(
                    $"Sevkiyat Deposu: {_session.ShippingWarehouse.UsedVolume:N0} / {_session.ShippingWarehouse.TotalCapacity:N0} · {finishedQty} {prodName}{fleetNote}",
                    $"Shipping Depot: {_session.ShippingWarehouse.UsedVolume:N0} / {_session.ShippingWarehouse.TotalCapacity:N0} · {finishedQty} {prodName}{fleetNote}");
            }

            if (_supplyRecipeLabel != null)
            {
                int baseCost = (int)Math.Round(prod.CalculateBasePartsCost(_session.Catalog.Parts) * _session.Hr.AnnualPriceIndex);
                int shipCost = (int)Math.Round(prod.ShippingCostPerUnit * (1.0 - _session.ActiveShippingDiscountRatio));
                _supplyRecipeLabel.text = Loc.Bi(
                    $"{prodName} parça: {baseCost} $/adet · Nakliye: {shipCost} $ · Hacim: {prod.VolumePerUnit}",
                    $"{prodName} parts: ${baseCost}/unit · Ship: ${shipCost} · Vol: {prod.VolumePerUnit}");
            }

            RefreshProductionChart();
        }

        private void RefreshContracts()
        {
            var inq = _session.CurrentInquiry;
            if (_inquiryInfoLabel != null && _inquiryCostHintLabel != null)
            {
                if (inq == null || inq.IsClosed)
                {
                    _inquiryInfoLabel.text = _session.HasAdminOfficeReady
                        ? Loc.Bi("Aktif müşteri talebi yok. 'Yeni Müşteri Ara' ile yeni teklif alabilirsin.", "No active inquiry. Click 'Find New Customer' to get an offer.")
                        : Loc.Bi("Müşteri teklifleri için önce İdari Ofis tamamlanmalı.", "Complete an Admin Office first to receive customer inquiries.");
                    _inquiryCostHintLabel.text = string.Empty;
                    _inquiryOfferRow?.SetEnabled(false);
                }
                else
                {
                    string inqProdName = FactorySessionController.GetProductDisplayNameTr(inq.ProductId);
                    int estCost = _session.EstimateFullUnitCost(inq.ProductId);
                    _inquiryInfoLabel.text = Loc.Bi(
                        $"{inq.CustomerName}: {inq.Quantity}× {inqProdName} (Sv.{inq.ProductLevel}, Kalite ≥{inq.MinQuality}, {inq.DeadlineDays} gün)",
                        $"{inq.CustomerName}: {inq.Quantity}× {inqProdName} (Lv.{inq.ProductLevel}, Qual ≥{inq.MinQuality}, {inq.DeadlineDays}d)");
                    _inquiryCostHintLabel.text = Loc.Bi(
                        $"Tahmini birim maliyet: {estCost} $ · Kalan sabır: {inq.RemainingPatience}",
                        $"Est. unit cost: ${estCost} · Patience left: {inq.RemainingPatience}");
                    _inquiryOfferRow?.SetEnabled(true);
                }
            }

            if (_inquiryFeedbackLabel != null)
            {
                _inquiryFeedbackLabel.text = _session.LastNegotiationFeedback ?? string.Empty;
            }

            if (_activeContractsScroll == null) return;

            int activeCount = 0;
            int currentDay = _timeController != null ? _timeController.Clock.CurrentDate.TotalDaysElapsed : 0;
            _seenContractIdsScratch.Clear();

            for (int i = 0; i < _session.Contracts.ActiveContracts.Count; i++)
            {
                var ctr = _session.Contracts.ActiveContracts[i];
                if (ctr.IsDelivered) continue;
                activeCount++;
                _seenContractIdsScratch.Add(ctr.ContractId);

                _session.TryGetOrderForContract(ctr.ContractId, out var ord);
                int done = ord != null ? ord.ProducedGoodCount : 0;
                bool ready = ord != null && ord.IsCompleted;
                int pct = ctr.Quantity > 0 ? Mathf.Clamp(Mathf.FloorToInt(100f * done / ctr.Quantity), 0, 100) : 100;
                int remDays = ctr.DeadlineDay - currentDay;
                string deadlineStr = remDays >= 0
                    ? Loc.Bi($"Kalan {remDays} gün", $"{remDays}d left")
                    : Loc.Bi($"{-remDays} gün gecikti!", $"{-remDays}d overdue!");

                if (!_contractCardViews.TryGetValue(ctr.ContractId, out var view))
                {
                    view = CreateContractCardView(ctr.ContractId);
                    _contractCardViews[ctr.ContractId] = view;
                    _activeContractsScroll.Add(view.Root);
                }

                view.Root.EnableInClassList("contract-card--ready", ready);
                view.Title.text = Loc.Bi(
                    $"{ctr.CustomerName} · {FactorySessionController.GetProductDisplayNameTr(ctr.ProductId)} Sv.{ctr.ProductLevel}",
                    $"{ctr.CustomerName} · {FactorySessionController.GetProductDisplayNameTr(ctr.ProductId)} Lv.{ctr.ProductLevel}");
                view.Meta.text = Loc.Bi(
                    $"{done}/{ctr.Quantity} adet · {ctr.UnitSellPrice} $/ad · {Loc.FormatCash(ctr.TotalRevenue)} · {deadlineStr}",
                    $"{done}/{ctr.Quantity} pcs · ${ctr.UnitSellPrice}/ea · {Loc.FormatCash(ctr.TotalRevenue)} · {deadlineStr}");
                view.ProgressFill.EnableInClassList("progress-fill--done", ready);
                view.ProgressFill.style.width = Length.Percent(pct);
                view.DeliverBtn.text = ready
                    ? Loc.Bi($"Teslim Et & Tahsil Et (+{Loc.FormatCash(ctr.TotalRevenue)})", $"Deliver & Collect (+{Loc.FormatCash(ctr.TotalRevenue)})")
                    : Loc.Bi($"Üretiliyor (%{pct})", $"Producing ({pct}%)");
                view.DeliverBtn.EnableInClassList("ops-action-btn--success", ready);
                view.DeliverBtn.SetEnabled(ready);
            }

            // Remove cards for contracts that were delivered or cleared (leaving active buttons untouched!)
            _staleContractIdsScratch.Clear();
            foreach (var key in _contractCardViews.Keys)
            {
                if (!_seenContractIdsScratch.Contains(key)) _staleContractIdsScratch.Add(key);
            }
            for (int i = 0; i < _staleContractIdsScratch.Count; i++)
            {
                string key = _staleContractIdsScratch[i];
                _contractCardViews[key].Root.RemoveFromHierarchy();
                _contractCardViews.Remove(key);
            }

            if (_activeContractsTitle != null)
            {
                _activeContractsTitle.text = Loc.Bi(
                    $"AKTİF SÖZLEŞMELER ({activeCount}) · Teslim: {_session.Contracts.CompletedDeliveriesCount}",
                    $"ACTIVE CONTRACTS ({activeCount}) · Delivered: {_session.Contracts.CompletedDeliveriesCount}");
            }

            if (activeCount == 0)
            {
                if (_contractsEmptyLabel == null)
                {
                    _contractsEmptyLabel = new Label();
                    _contractsEmptyLabel.AddToClassList("ops-info-muted");
                    _activeContractsScroll.Add(_contractsEmptyLabel);
                }
                _contractsEmptyLabel.text = Loc.Bi("İmzalanmış aktif sözleşme yok.", "No active signed contracts.");
            }
            else if (_contractsEmptyLabel != null)
            {
                _contractsEmptyLabel.RemoveFromHierarchy();
                _contractsEmptyLabel = null;
            }
        }

        private ContractCardView CreateContractCardView(string contractId)
        {
            var card = new VisualElement();
            card.AddToClassList("contract-card");

            var title = new Label { pickingMode = PickingMode.Ignore };
            title.AddToClassList("contract-card-title");

            var meta = new Label { pickingMode = PickingMode.Ignore };
            meta.AddToClassList("contract-card-meta");

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("progress-track");
            track.style.height = 8;
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("progress-fill");
            track.Add(fill);

            string capturedId = contractId;
            var deliverBtn = new Button(() =>
            {
                OnUiClickSfx?.Invoke();
                _session?.TryDeliverContract(capturedId);
            });
            deliverBtn.AddToClassList("ops-action-btn");
            deliverBtn.AddToClassList("ops-action-btn--full");
            deliverBtn.style.height = 28;

            card.Add(title);
            card.Add(meta);
            card.Add(track);
            card.Add(deliverBtn);

            return new ContractCardView
            {
                Root = card,
                Title = title,
                Meta = meta,
                ProgressFill = fill,
                DeliverBtn = deliverBtn
            };
        }

        private void RefreshHrTab()
        {
            if (_session == null || _session.Hr == null) return;
            var hr = _session.Hr;
            var forecast = hr.GetSeveranceAndRetirementForecast();
            double taxDiscPct = hr.GetAccountingTaxIncentiveDiscount(_session.Balance.MaxTaxIncentiveDiscount) * 100.0;

            if (_hrSummaryLabel != null)
            {
                _hrSummaryLabel.text = Loc.Bi(
                    $"Personel: {hr.Employees.Count} · Ort. Mutluluk: %{hr.GetAverageHappiness()} · Maaş: {Loc.FormatCash(hr.GetTotalPeriodPayroll())}/dönem",
                    $"Staff: {hr.Employees.Count} · Avg Morale: {hr.GetAverageHappiness()}% · Payroll: {Loc.FormatCash(hr.GetTotalPeriodPayroll())}/per");
            }

            if (_hrSeveranceLabel != null)
            {
                _hrSeveranceLabel.text = Loc.Bi(
                    $"Kıdem Yükü: {Loc.FormatCash(forecast.TotalPotentialSeverance)} · Vergi İnd.: -%{taxDiscPct:0.#} · Endeks: {hr.AnnualPriceIndex:0.00}x",
                    $"Severance: {Loc.FormatCash(forecast.TotalPotentialSeverance)} · Tax Cut: -{taxDiscPct:0.#}% · Index: {hr.AnnualPriceIndex:0.00}x");
            }

            if (_hrSubRosterBtn != null)
            {
                _hrSubRosterBtn.text = Loc.Bi($"Kadro ({hr.Employees.Count})", $"Roster ({hr.Employees.Count})");
            }

            if (_activeHrSubTab == HrSubTab.Roster)
            {
                RefreshStaffRoster(hr);
                return;
            }

            if (hr.CandidatePool.Count > 0)
            {
                var c = hr.CandidatePool[0];
                var axis = EmployeeRadarStats.GetRoleAxisLabelsTr(c.Role);
                if (_candidateHeaderLabel != null)
                {
                    _candidateHeaderLabel.text = Loc.Bi(
                        $"{c.FullName} ({c.AgeYears} yaş) · {Loc.FormatCash(c.PeriodSalary)}/dönem",
                        $"{c.FullName} (Age {c.AgeYears}) · {Loc.FormatCash(c.PeriodSalary)}/per");
                }

                SetRadarRow(0, Loc.Bi("Bağlılık", "Loyalty"), c.Stats.Loyalty);
                SetRadarRow(1, Loc.Bi("Dayanıklılık", "Resilience"), c.Stats.Resilience);
                SetRadarRow(2, Loc.Bi("Zekâ (Potansiyel)", "Intelligence"), c.Stats.Intelligence);
                SetRadarRow(3, axis.Primary, c.Stats.PrimarySkill);
                SetRadarRow(4, axis.Secondary, c.Stats.SecondarySkill);
                SetRadarRow(5, axis.Tertiary, c.Stats.TertiarySkill);
            }
            else if (_candidateHeaderLabel != null)
            {
                _candidateHeaderLabel.text = Loc.Bi("Rol seçerek yeni aday tara.", "Select a role above to scout candidates.");
            }

            _svcCleaningBtn?.EnableInClassList("service-pill--on", hr.IsServiceActive(BusinessServiceType.Cleaning));
            _svcOshaBtn?.EnableInClassList("service-pill--on", hr.IsServiceActive(BusinessServiceType.Osha));
            _svcCafeteriaBtn?.EnableInClassList("service-pill--on", hr.IsServiceActive(BusinessServiceType.Cafeteria));
            _svcTrainingBtn?.EnableInClassList("service-pill--on", hr.IsServiceActive(BusinessServiceType.StaffTraining));
            _svcInsuranceBtn?.EnableInClassList("service-pill--on", hr.IsServiceActive(BusinessServiceType.DisasterInsurance));
        }

        private void RefreshStaffRoster(HrSystem hr)
        {
            if (_staffRosterScroll == null) return;
            Vector2 prevOffset = _staffRosterScroll.scrollOffset;
            _staffRosterScroll.Clear();

            Employee selected = null;
            Employee firstVisible = null;

            for (int i = 0; i < hr.Employees.Count; i++)
            {
                var emp = hr.Employees[i];
                if (!MatchesStaffFilter(emp.Role, _activeStaffFilter)) continue;

                if (firstVisible == null) firstVisible = emp;
                if (emp.Id == _selectedEmployeeId) selected = emp;
            }

            if (selected == null)
            {
                selected = firstVisible;
                _selectedEmployeeId = selected != null ? selected.Id : null;
            }

            int shown = 0;
            for (int i = 0; i < hr.Employees.Count; i++)
            {
                var emp = hr.Employees[i];
                if (!MatchesStaffFilter(emp.Role, _activeStaffFilter)) continue;
                shown++;

                var row = new VisualElement();
                row.AddToClassList("staff-row");
                if (emp.Id == _selectedEmployeeId) row.AddToClassList("staff-row--selected");

                var left = new VisualElement();
                left.AddToClassList("staff-row-left");
                left.pickingMode = PickingMode.Ignore;

                var nameLbl = new Label(emp.FullName) { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("staff-row-name");

                string roleText = FactorySessionController.GetStaffRoleDisplayNameTr(emp.Role);
                if (emp.Role == StaffRole.ProductionOperator)
                {
                    roleText = $"{roleText} · {Employee.GetOperatorTitleTr(emp.GetOperatorTitle(_session.HrBalance))}";
                }
                var roleLbl = new Label(roleText) { pickingMode = PickingMode.Ignore };
                roleLbl.AddToClassList("staff-row-role");

                left.Add(nameLbl);
                left.Add(roleLbl);

                var right = new VisualElement();
                right.AddToClassList("staff-row-right");
                right.pickingMode = PickingMode.Ignore;

                var moodLbl = new Label(Loc.Bi($"%{emp.Happiness}", $"{emp.Happiness}%")) { pickingMode = PickingMode.Ignore };
                moodLbl.AddToClassList("staff-row-mood");
                if (emp.Happiness >= 70) moodLbl.AddToClassList("staff-row-mood--good");
                else if (emp.Happiness >= 40) moodLbl.AddToClassList("staff-row-mood--mid");
                else moodLbl.AddToClassList("staff-row-mood--low");

                var salLbl = new Label(Loc.FormatCash(emp.PeriodSalary)) { pickingMode = PickingMode.Ignore };
                salLbl.AddToClassList("staff-row-salary");

                right.Add(moodLbl);
                right.Add(salLbl);

                row.Add(left);
                row.Add(right);

                string capturedId = emp.Id;
                row.RegisterCallback<ClickEvent>(_ =>
                {
                    OnUiClickSfx?.Invoke();
                    _selectedEmployeeId = capturedId;
                    RefreshHrTab();
                });

                _staffRosterScroll.Add(row);
            }

            if (shown == 0)
            {
                var emptyLbl = new Label(Loc.Bi("Bu kategoride çalışan bulunmuyor.", "No employees in this category."));
                emptyLbl.AddToClassList("ops-info-muted");
                _staffRosterScroll.Add(emptyLbl);
            }

            _staffRosterScroll.scrollOffset = prevOffset;
            RefreshSelectedEmployeeDetail(selected);
        }

        private void RefreshSelectedEmployeeDetail(Employee emp)
        {
            if (_staffDetailBox == null) return;
            if (emp == null)
            {
                if (_staffDetailHeader != null) _staffDetailHeader.text = Loc.Bi("Çalışan seçili değil", "No employee selected");
                if (_staffDetailMeta != null) _staffDetailMeta.text = Loc.Bi("İşe Alım sekmesinden yeni personel ekleyebilirsin.", "Hire new staff from the Recruit & Services tab.");
                _fireEmployeeBtn?.SetEnabled(false);
                return;
            }

            string roleTitle = FactorySessionController.GetStaffRoleDisplayNameTr(emp.Role);
            if (emp.Role == StaffRole.ProductionOperator)
            {
                roleTitle = $"{roleTitle} ({Employee.GetOperatorTitleTr(emp.GetOperatorTitle(_session.HrBalance))})";
            }

            if (_staffDetailHeader != null)
            {
                _staffDetailHeader.text = $"{emp.FullName} · {roleTitle}";
            }

            if (_staffDetailMeta != null)
            {
                string extraBadge = emp.HasFiveYearProtection(_session.HrBalance) ? Loc.Bi(" · 5Y Koruma", " · 5Y Protected") : string.Empty;
                if (emp.AgeYears >= _session.HrBalance.RetirementNoticeAge) extraBadge += Loc.Bi(" · Emeklilik Yakın", " · Near Retirement");
                string siteLabel = _session.GetFactoryDisplayName(emp.FactoryId);
                _staffDetailMeta.text = Loc.Bi(
                    $"{siteLabel} · {emp.AgeYears} yaş · Kıdem: {emp.ServiceYears:0.0} yıl ({emp.ActiveWorkedHours:0} sa)\nMutluluk: %{emp.Happiness} (x{emp.EfficiencyMultiplier:0.00}) · Maaş: {emp.PeriodSalary:N0} $/dönem{extraBadge}",
                    $"{siteLabel} · Age {emp.AgeYears} · Tenure: {emp.ServiceYears:0.0}y ({emp.ActiveWorkedHours:0}h)\nMorale: {emp.Happiness}% (x{emp.EfficiencyMultiplier:0.00}) · Wage: {Loc.FormatCash(emp.PeriodSalary)}/per{extraBadge}");
            }

            var axis = EmployeeRadarStats.GetRoleAxisLabelsTr(emp.Role);
            SetStaffRadarRow(0, Loc.Bi("Bağlılık", "Loyalty"), emp.Stats.Loyalty);
            SetStaffRadarRow(1, Loc.Bi("Dayanıklılık", "Resilience"), emp.Stats.Resilience);
            SetStaffRadarRow(2, Loc.Bi("Zekâ (Potansiyel)", "Intelligence"), emp.Stats.Intelligence);
            SetStaffRadarRow(3, axis.Primary, emp.Stats.PrimarySkill);
            SetStaffRadarRow(4, axis.Secondary, emp.Stats.SecondarySkill);
            SetStaffRadarRow(5, axis.Tertiary, emp.Stats.TertiarySkill);

            if (_transferEmployeeBtn != null)
            {
                bool canTransfer = _session.MultiFactory != null && _session.MultiFactory.Factories.Count > 1;
                _transferEmployeeBtn.style.display = canTransfer ? DisplayStyle.Flex : DisplayStyle.None;
                if (canTransfer)
                {
                    var sites = _session.MultiFactory.Factories;
                    int curIdx = 0;
                    for (int i = 0; i < sites.Count; i++)
                    {
                        if (sites[i].FactoryId == emp.FactoryId) { curIdx = i; break; }
                    }
                    string nextName = _session.GetFactoryDisplayName(sites[(curIdx + 1) % sites.Count].FactoryId);
                    _transferEmployeeBtn.text = Loc.Bi($"Transfer → {nextName}", $"Transfer → {nextName}");
                }
            }

            if (_fireEmployeeBtn != null)
            {
                int sev = emp.CalculateSeverancePay(isVoluntaryResignation: false);
                _fireEmployeeBtn.text = Loc.Bi($"İşten Çıkar ({sev:N0} $)", $"Dismiss ({Loc.FormatCash(sev)})");
                _fireEmployeeBtn.SetEnabled(true);
            }
        }

        private void SetStaffRadarRow(int idx, string label, int value)
        {
            if (_staffRadarLabels[idx] != null) _staffRadarLabels[idx].text = label;
            if (_staffRadarFills[idx] != null) _staffRadarFills[idx].style.width = Length.Percent(Mathf.Clamp(value, 0, 100));
            if (_staffRadarVals[idx] != null) _staffRadarVals[idx].text = value.ToString();
        }

        private void SetRadarRow(int idx, string label, int value)
        {
            if (_radarLabels[idx] != null) _radarLabels[idx].text = label;
            if (_radarFills[idx] != null) _radarFills[idx].style.width = Length.Percent(Mathf.Clamp(value, 0, 100));
            if (_radarVals[idx] != null) _radarVals[idx].text = value.ToString();
        }

        private OsbPlotSpec GetSelectedAvailableOsbPlot()
        {
            var avail = _session?.MultiFactory?.GetAvailablePlots();
            if (avail == null || avail.Count == 0) return null;
            _selectedPlotCatalogIndex = ((_selectedPlotCatalogIndex % avail.Count) + avail.Count) % avail.Count;
            return avail[_selectedPlotCatalogIndex];
        }

        private void CycleSelectedOsbPlot(int delta)
        {
            var avail = _session?.MultiFactory?.GetAvailablePlots();
            if (avail == null || avail.Count == 0) return;
            _selectedPlotCatalogIndex = ((_selectedPlotCatalogIndex + delta) % avail.Count + avail.Count) % avail.Count;
            RefreshCompanyTab();
        }

        private void RefreshResearchTab()
        {
            if (_researchLabsLabel != null)
            {
                bool rndUnlocked = _session.Progression.IsRndBuildingUnlocked;
                if (!rndUnlocked)
                {
                    int reqP = _session.ScalingBalance.UnlockRndMinPrestige;
                    int reqCash = _session.ScalingBalance.UnlockRndMinCash;
                    _researchLabsLabel.text = Loc.Bi(
                        $"AR-GE & ÜR-GE Binaları Kilitli!\nGereksinim: Prestij {_session.Prestige}/{reqP} · Nakit {Loc.FormatCash(_session.Finances.Cash)}/{Loc.FormatCash(reqCash)}",
                        $"R&D & Product Labs Locked!\nRequirement: Prestige {_session.Prestige}/{reqP} · Cash {Loc.FormatCash(_session.Finances.Cash)}/{Loc.FormatCash(reqCash)}");
                }
                else
                {
                    _researchLabsLabel.text = Loc.Bi(
                        $"AÇIK · AR-GE Lab: {_session.ActiveRndLabCount} · ÜR-GE Lab: {_session.ActiveProductLabCount} · Açık Ürün: {_session.Research.UnlockedProducts.Count}",
                        $"UNLOCKED · R&D Labs: {_session.ActiveRndLabCount} · Product Labs: {_session.ActiveProductLabCount} · Products: {_session.Research.UnlockedProducts.Count}");
                }
            }

            ResearchProject activeRnd = null;
            ResearchProject activeUrge = null;
            for (int i = 0; i < _session.Research.ActiveProjects.Count; i++)
            {
                var p = _session.Research.ActiveProjects[i];
                if (p.Kind == ResearchKind.RndNewProduct) activeRnd = p;
                else activeUrge = p;
            }

            if (_rndStatusLabel != null && _rndProgressFill != null)
            {
                if (activeRnd != null)
                {
                    _rndStatusLabel.text = Loc.Bi(
                        $"Araştırılıyor: {FactorySessionController.GetProductDisplayNameTr(activeRnd.TargetProductId)} (%{activeRnd.ProgressPercent})",
                        $"Researching: {FactorySessionController.GetProductDisplayNameTr(activeRnd.TargetProductId)} ({activeRnd.ProgressPercent}%)");
                    _rndProgressFill.style.width = Length.Percent(activeRnd.ProgressPercent);
                }
                else
                {
                    string next = _session.GetNextAvailableRndProductId();
                    _rndStatusLabel.text = next != null
                        ? Loc.Bi($"Sıradaki keşif: {FactorySessionController.GetProductDisplayNameTr(next)}", $"Next discovery: {FactorySessionController.GetProductDisplayNameTr(next)}")
                        : Loc.Bi("Sektördeki tüm ürünler keşfedildi!", "All products in this sector unlocked!");
                    _rndProgressFill.style.width = Length.Percent(0);
                }
            }

            if (_urgeStatusLabel != null && _urgeProgressFill != null)
            {
                string selectedId = _session.SelectedProductId;
                string selectedName = FactorySessionController.GetProductDisplayNameTr(selectedId);
                int lvl = _session.Research.GetProductLevel(selectedId);
                if (activeUrge != null)
                {
                    _urgeStatusLabel.text = Loc.Bi(
                        $"Geliştiriliyor: {FactorySessionController.GetProductDisplayNameTr(activeUrge.TargetProductId)} Sv.{activeUrge.TargetLevel} (%{activeUrge.ProgressPercent})",
                        $"Upgrading: {FactorySessionController.GetProductDisplayNameTr(activeUrge.TargetProductId)} Lv.{activeUrge.TargetLevel} ({activeUrge.ProgressPercent}%)");
                    _urgeProgressFill.style.width = Length.Percent(activeUrge.ProgressPercent);
                }
                else
                {
                    _urgeStatusLabel.text = Loc.Bi(
                        $"{selectedName}: Seviye {lvl} / {_session.HrBalance.MaxProductLevel}",
                        $"{selectedName}: Level {lvl} / {_session.HrBalance.MaxProductLevel}");
                    _urgeProgressFill.style.width = Length.Percent(lvl * 20);
                }

                if (_startUrgeBtn != null)
                {
                    _startUrgeBtn.text = lvl < _session.HrBalance.MaxProductLevel
                        ? Loc.Bi(
                            $"{selectedName} Sv.{lvl + 1} Yükselt ({Loc.FormatCash(_session.HrBalance.DefaultProductUpgradeCost)})",
                            $"Upgrade {selectedName} Lv.{lvl + 1} ({Loc.FormatCash(_session.HrBalance.DefaultProductUpgradeCost)})")
                        : Loc.Bi($"{selectedName} Maks. Seviye (Sv.{lvl})", $"{selectedName} Max Level (Lv.{lvl})");
                }
            }
        }

        private void RefreshStrikeAndEvents()
        {
            if (_session == null) return;

            var strike = _session.Strike;
            var events = _session.UnusualEvents;
            int currentDay = _timeController != null ? _timeController.Clock.CurrentDate.TotalDaysElapsed : 0;

            if (_strikeBannerBtn != null && strike != null)
            {
                bool showBanner = strike.State != StrikeState.None;
                _strikeBannerBtn.EnableInClassList("strike-banner--hidden", !showBanner);
                _strikeBannerBtn.EnableInClassList("strike-banner--promise", strike.State == StrikeState.PromiseDeadlineActive);

                if (strike.State == StrikeState.ActiveStrike)
                {
                    _strikeBannerBtn.text = Loc.Bi(
                        "GREV VAR! ÜRETİM DURDU — TALEPLERİ GÖR & PAZARLIK ET",
                        "STRIKE ACTIVE! PRODUCTION HALTED — VIEW DEMANDS & NEGOTIATE");
                }
                else if (strike.State == StrikeState.PromiseDeadlineActive && strike.CurrentDemand != null)
                {
                    int remDays = Mathf.Max(0, strike.CurrentDemand.DeadlineDay - currentDay);
                    _strikeBannerBtn.text = Loc.Bi(
                        $"GREV TAAHHÜDÜ AKTİF · Kalan Süre: {remDays} gün — Talepleri Gör",
                        $"STRIKE COMMITMENT ACTIVE · {remDays}d Left — View Demands");
                }
            }

            if (strike != null && strike.State == StrikeState.None && _isStrikeModalOpen)
            {
                _isStrikeModalOpen = false;
                _strikeModalOverlay?.AddToClassList("startup-overlay--hidden");
            }

            if (_isStrikeModalOpen && strike != null && strike.CurrentDemand != null)
            {
                var d = strike.CurrentDemand;
                bool isActive = strike.State == StrikeState.ActiveStrike;
                if (_strikeModalTitle != null)
                {
                    _strikeModalTitle.text = isActive ? Loc.Get("strike.title_active") : Loc.Get("strike.title_promise");
                }
                if (_strikeReasonLabel != null) _strikeReasonLabel.text = d.ReasonSummary;
                if (_strikeDemandBodyLabel != null) _strikeDemandBodyLabel.text = d.BuildDemandSummaryTr();
                if (_strikeDeadlineLabel != null)
                {
                    int rem = Mathf.Max(0, d.DeadlineDay - currentDay);
                    _strikeDeadlineLabel.text = isActive
                        ? Loc.Bi($"Termin: Kabul edildiğinde {rem} gün içinde yerine getirilmeli", $"Deadline: Must fulfill within {rem} days if accepted")
                        : Loc.Bi($"Kalan Termin: {rem} gün (Söz tutulmazsa grev yeniden başlar!)", $"Remaining Deadline: {rem}d (Breaking promise re-triggers strike!)");
                }

                _strikeAcceptBtn?.SetEnabled(isActive);
                _strikeRejectBtn?.SetEnabled(isActive);
            }

            if (_eventsStatusLabel != null)
            {
                string strikeText = strike != null && strike.State == StrikeState.ActiveStrike
                    ? Loc.Bi("GREV AKTİF (Üretim Durdu)", "STRIKE ACTIVE (Production Halted)")
                    : strike != null && strike.State == StrikeState.PromiseDeadlineActive
                        ? Loc.Bi("Grev Taahhüdü Devam Ediyor", "Strike Commitment Active")
                        : Loc.Bi("Aktif grev yok", "No active strike");

                if (events != null && events.LatestEvent != null)
                {
                    var latest = events.LatestEvent;
                    string lossStr = latest.NetFinancialLoss > 0 ? $"-{Loc.FormatCash(latest.NetFinancialLoss)}" : Loc.Bi("Hasarsız", "No loss");
                    _eventsStatusLabel.text = Loc.Bi(
                        $"{strikeText}\nSon Olay (Gün {latest.DayOccurred + 1}): {latest.Title} ({lossStr})",
                        $"{strikeText}\nLast Event (Day {latest.DayOccurred + 1}): {latest.Title} ({lossStr})");
                }
                else
                {
                    string shield = currentDay < _session.EventsBalance.InitialGracePeriodDays
                        ? Loc.Bi($"İlk {_session.EventsBalance.InitialGracePeriodDays} gün olay koruması aktif", $"Grace shield active (first {_session.EventsBalance.InitialGracePeriodDays}d)")
                        : Loc.Bi("Henüz olağandışı olay yaşanmadı", "No unusual events yet");
                    _eventsStatusLabel.text = $"{strikeText} · {shield}.";
                }
            }
        }

        private void RefreshCompanyTab()
        {
            if (_session == null || _session.Progression == null || _session.MultiFactory == null) return;

            var prog = _session.Progression;
            var mf = _session.MultiFactory;
            int val = _session.CompanyValue;
            int rank = prog.GetPlayerRank(_session.CompanyName, val);
            var pb = prog.LastPrestige;

            if (_companyValuationLabel != null)
            {
                _companyValuationLabel.text = Loc.Bi(
                    $"Şirket Değeri: {Loc.FormatCash(val)} · Sıralama: #{rank} / {prog.Rivals.Count + 1}",
                    $"Valuation: {Loc.FormatCash(val)} · Rank: #{rank} / {prog.Rivals.Count + 1}");
            }

            if (_scenarioProgressLabel != null)
            {
                var scSpec = ScenarioCatalog.Get(_session.ActiveScenario);
                string progText = ScenarioEndgameEvaluator.BuildLiveProgressText(_session.BuildScenarioEvaluationInput());
                _scenarioProgressLabel.text = $"{scSpec.Title} · {progText}";
            }

            if (_openAchievementsBtn != null)
            {
                _openAchievementsBtn.text = Loc.Bi(
                    $"★ Başarımlar ({_session.Achievements.UnlockedCount}/{_session.Achievements.TotalCount})",
                    $"★ Achievements ({_session.Achievements.UnlockedCount}/{_session.Achievements.TotalCount})");
            }

            if (_prestigeBreakdownLabel != null)
            {
                _prestigeBreakdownLabel.text = Loc.Bi(
                    $"Prestij: {pb.TotalPrestige}/100 (Teslimat {pb.OnTimeScore} · Kalite {pb.QualityScore} · Müşteri {pb.CustomerScore} · Finans {pb.FinancialScore} · İK {pb.EmployeeScore} · Altyapı {pb.InfrastructureScore})",
                    $"Prestige: {pb.TotalPrestige}/100 (Delivery {pb.OnTimeScore} · Quality {pb.QualityScore} · Client {pb.CustomerScore} · Finance {pb.FinancialScore} · HR {pb.EmployeeScore} · Infra {pb.InfrastructureScore})");
            }

            if (_leaderboardList != null)
            {
                _leaderboardList.Clear();
                var board = prog.BuildLeaderboard(_session.CompanyName, val);
                for (int i = 0; i < board.Count; i++)
                {
                    var entry = board[i];
                    var row = new VisualElement { pickingMode = PickingMode.Ignore };
                    row.AddToClassList("lb-row");
                    if (entry.IsPlayer) row.AddToClassList("lb-row--player");

                    var rLbl = new Label($"#{i + 1}") { pickingMode = PickingMode.Ignore };
                    rLbl.AddToClassList("lb-rank");
                    var nLbl = new Label($"{entry.CompanyName} (P:{entry.Prestige})") { pickingMode = PickingMode.Ignore };
                    nLbl.AddToClassList("lb-name");
                    var vLbl = new Label(Loc.FormatCash(entry.CompanyValue)) { pickingMode = PickingMode.Ignore };
                    vLbl.AddToClassList("lb-val");

                    row.Add(rLbl);
                    row.Add(nLbl);
                    row.Add(vLbl);
                    _leaderboardList.Add(row);
                }
            }

            if (_unlockRoadmapLabel != null)
            {
                _unlockRoadmapLabel.text = Loc.Bi(
                    $"Başarım: {prog.CompletedMilestoneIds.Count}/{prog.Milestones.Count} · Tesis: {mf.Factories.Count} · Mağaza: {mf.TotalRetailUnitsSold} adet ({Loc.FormatCash(mf.TotalRetailRevenue)})",
                    $"Milestones: {prog.CompletedMilestoneIds.Count}/{prog.Milestones.Count} · Sites: {mf.Factories.Count} · Store: {mf.TotalRetailUnitsSold} pcs ({Loc.FormatCash(mf.TotalRetailRevenue)})");
            }

            if (_unlockStatusLabel != null)
            {
                string rndStatus = prog.IsRndBuildingUnlocked
                    ? Loc.Bi("AÇIK", "UNLOCKED")
                    : Loc.Bi($"Kilitli (P:{_session.Prestige}/{_session.ScalingBalance.UnlockRndMinPrestige} · {Loc.FormatCash(_session.Finances.Cash)}/{Loc.FormatCash(_session.ScalingBalance.UnlockRndMinCash)})",
                             $"Locked (P:{_session.Prestige}/{_session.ScalingBalance.UnlockRndMinPrestige} · {Loc.FormatCash(_session.Finances.Cash)}/{Loc.FormatCash(_session.ScalingBalance.UnlockRndMinCash)})");
                string f2Status = prog.IsSecondFactoryUnlocked
                    ? Loc.Bi("AÇIK", "UNLOCKED")
                    : Loc.Bi($"Kilitli (P:{_session.ScalingBalance.UnlockSecondFactoryMinPrestige}+ & {_session.ScalingBalance.UnlockSecondFactoryMinDeliveries} teslimat)", $"Locked (P:{_session.ScalingBalance.UnlockSecondFactoryMinPrestige}+ & {_session.ScalingBalance.UnlockSecondFactoryMinDeliveries} deliveries)");
                string autoStatus = mf.IsAutomationPermanentlyUnlocked
                    ? Loc.Bi("KALICI AÇIK", "PERMANENTLY ON")
                    : Loc.Bi($"Kilitli ({_session.TotalStaffCount}/{_session.ScalingBalance.AutomationPermanentStaffThreshold})", $"Locked ({_session.TotalStaffCount}/{_session.ScalingBalance.AutomationPermanentStaffThreshold})");
                _unlockStatusLabel.text = Loc.Bi(
                    $"AR-GE/ÜR-GE: {rndStatus}\nYeni Arsa: {f2Status}\nOtomasyon: {autoStatus}",
                    $"R&D/Prod Lab: {rndStatus}\nNew Plots: {f2Status}\nAutomation: {autoStatus}");
            }

            if (_factorySitesList != null)
            {
                _factorySitesList.Clear();
                for (int i = 0; i < mf.Factories.Count; i++)
                {
                    var site = mf.Factories[i];
                    var card = new VisualElement();
                    card.AddToClassList("factory-site-card");
                    if (site.IsAutomated) card.AddToClassList("factory-site-card--auto");

                    var topRow = new VisualElement();
                    topRow.AddToClassList("factory-site-top");

                    double shipMult = mf.GetShippingCostMultiplier(site.FactoryId);
                    string siteName = _session.GetFactoryDisplayName(site.FactoryId);
                    var lbl = new Label(Loc.Bi($"{siteName} ({site.PlotWidth}×{site.PlotDepth}) · Nakliye x{shipMult:0.00}", $"{siteName} ({site.PlotWidth}×{site.PlotDepth}) · Ship x{shipMult:0.00}")) { pickingMode = PickingMode.Ignore };
                    lbl.AddToClassList("factory-site-label");

                    var btns = new VisualElement();
                    btns.AddToClassList("factory-site-btns");

                    string capturedSiteId = site.FactoryId;
                    var goBtn = new Button(() =>
                    {
                        OnUiClickSfx?.Invoke();
                        _session?.FocusFactorySite(capturedSiteId);
                    }) { text = Loc.Bi("Git", "Focus") };
                    goBtn.AddToClassList("slot-mini-btn");
                    btns.Add(goBtn);

                    if (mf.IsAutomationPermanentlyUnlocked)
                    {
                        var autoBtn = new Button(() =>
                        {
                            OnUiClickSfx?.Invoke();
                            _session?.TryToggleFactoryAutomation(capturedSiteId);
                        }) { text = site.IsAutomated ? Loc.Bi("Oto: AÇIK", "Auto: ON") : Loc.Bi("Oto: KAPALI", "Auto: OFF") };
                        autoBtn.AddToClassList("slot-mini-btn");
                        if (site.IsAutomated) autoBtn.AddToClassList("slot-mini-btn--save");
                        btns.Add(autoBtn);

                        var capBtn = new Button(() =>
                        {
                            OnUiClickSfx?.Invoke();
                            _session?.CycleFactoryAutomationCap(capturedSiteId);
                        }) { text = $"{site.AutomationSpendCap / 1000}k" };
                        capBtn.AddToClassList("slot-mini-btn");
                        btns.Add(capBtn);
                    }

                    topRow.Add(lbl);
                    topRow.Add(btns);
                    card.Add(topRow);

                    var metrics = _session.GetFactorySiteMetrics(site.FactoryId);
                    string autoDetail = site.IsAutomated
                        ? Loc.Bi($" · Oto Harcama: {Loc.FormatCash(site.AutomationSpentThisPeriod)}/{Loc.FormatCash(site.AutomationSpendCap)}", $" · Auto Spend: {Loc.FormatCash(site.AutomationSpentThisPeriod)}/{Loc.FormatCash(site.AutomationSpendCap)}")
                        : string.Empty;
                    var subLbl = new Label(Loc.Bi(
                        $"Bina: {metrics.buildings} · Kadro: {metrics.staff} · Moral: %{metrics.avgHappiness}{autoDetail}",
                        $"Buildings: {metrics.buildings} · Staff: {metrics.staff} · Morale: {metrics.avgHappiness}%{autoDetail}")) { pickingMode = PickingMode.Ignore };
                    subLbl.AddToClassList("factory-site-sub");
                    card.Add(subLbl);

                    _factorySitesList.Add(card);
                }
            }

            var availablePlots = mf.GetAvailablePlots();
            var selectedPlot = GetSelectedAvailableOsbPlot();

            if (_factoryDistBtns[0] != null) _factoryDistBtns[0].text = Loc.Bi("◀ Önceki", "◀ Prev");
            if (_factoryDistBtns[1] != null) _factoryDistBtns[1].text = Loc.Bi("Haritada Gör", "View Plot");
            if (_factoryDistBtns[2] != null) _factoryDistBtns[2].text = Loc.Bi("Sonraki ▶", "Next ▶");

            if (_plotPickerLabel != null)
            {
                if (selectedPlot != null)
                {
                    int landCost = mf.CalculatePlotLandCost(selectedPlot, _session.Hr.AnnualPriceIndex);
                    double shipPreview = 1.0 + (selectedPlot.DistanceFromCenterKm / 10.0) * _session.ScalingBalance.DistanceShippingCostFactorPer10Km;
                    _plotPickerLabel.text = Loc.Bi(
                        $"Satılık ({_selectedPlotCatalogIndex + 1}/{availablePlots.Count}): {selectedPlot.SlotId} · {selectedPlot.Title}\nBoyut: {selectedPlot.Width}×{selectedPlot.Depth} ({selectedPlot.AreaCells} birim) · {selectedPlot.DistanceFromCenterKm} km · Nakliye x{shipPreview:0.00} · {Loc.FormatCash(landCost)}",
                        $"For Sale ({_selectedPlotCatalogIndex + 1}/{availablePlots.Count}): {selectedPlot.SlotId} · {selectedPlot.Title}\nSize: {selectedPlot.Width}×{selectedPlot.Depth} ({selectedPlot.AreaCells} cells) · {selectedPlot.DistanceFromCenterKm} km · Ship x{shipPreview:0.00} · {Loc.FormatCash(landCost)}");
                }
                else
                {
                    _plotPickerLabel.text = Loc.Bi("Tüm OSB arsaları satın alındı!", "All OSB plots have been purchased!");
                }
            }

            if (_buyFactory2Btn != null)
            {
                if (selectedPlot != null)
                {
                    int landCost = mf.CalculatePlotLandCost(selectedPlot, _session.Hr.AnnualPriceIndex);
                    _buyFactory2Btn.text = Loc.Bi(
                        $"{selectedPlot.SlotId} ({selectedPlot.Width}×{selectedPlot.Depth}) Al · {Loc.FormatCash(landCost)}",
                        $"Buy {selectedPlot.SlotId} ({selectedPlot.Width}×{selectedPlot.Depth}) · {Loc.FormatCash(landCost)}");
                    _buyFactory2Btn.SetEnabled(true);
                }
                else
                {
                    _buyFactory2Btn.text = Loc.Bi("Boş Arsa Yok", "No Plots Left");
                    _buyFactory2Btn.SetEnabled(false);
                }
            }

            if (_toggleAutomationBtn != null)
            {
                var mainSite = mf.FindFactory("factory_1");
                bool isOn = mainSite != null && mainSite.IsAutomated;
                _toggleAutomationBtn.text = mf.IsAutomationPermanentlyUnlocked
                    ? Loc.Bi(isOn ? "Otomasyon: AÇIK" : "Otomasyon: KAPALI", isOn ? "Automation: ON" : "Automation: OFF")
                    : Loc.Bi($"Otomasyon ({_session.TotalStaffCount}/201)", $"Automation ({_session.TotalStaffCount}/201)");
            }
        }

        private void RefreshFinanceTab()
        {
            if (_financeCurrentLabel != null && _financeFixedLabel != null)
            {
                var l = _session.Ledger;
                _financeCurrentLabel.text = Loc.Bi(
                    $"Gelir: +{Loc.FormatCash(l.PeriodRevenue)} · Parça: -{Loc.FormatCash(l.PeriodPartsCost)}\nElektrik: -{Loc.FormatCash(l.PeriodElectricityCost)} · Sevkiyat: -{Loc.FormatCash(l.PeriodShippingCost)}",
                    $"Revenue: +{Loc.FormatCash(l.PeriodRevenue)} · Parts: -{Loc.FormatCash(l.PeriodPartsCost)}\nPower: -{Loc.FormatCash(l.PeriodElectricityCost)} · Shipping: -{Loc.FormatCash(l.PeriodShippingCost)}");
                int svcCost = _session.EstimatedPeriodServicesCost;
                int estFixed = _session.EstimatedPeriodPayroll + _session.Balance.BaseOtherFixedExpenses + svcCost;
                _financeFixedLabel.text = Loc.Bi(
                    $"Sabit Gider: {Loc.FormatCash(estFixed)} (Maaş {Loc.FormatCash(_session.EstimatedPeriodPayroll)} + Hizmet {Loc.FormatCash(svcCost)} + Temel {Loc.FormatCash(_session.Balance.BaseOtherFixedExpenses)})",
                    $"Fixed Costs: {Loc.FormatCash(estFixed)} (Wages {Loc.FormatCash(_session.EstimatedPeriodPayroll)} + Svc {Loc.FormatCash(svcCost)} + Base {Loc.FormatCash(_session.Balance.BaseOtherFixedExpenses)})");
            }

            if (_financeLastPeriodLabel != null)
            {
                if (_session.LastPeriodResult.HasValue)
                {
                    var r = _session.LastPeriodResult.Value;
                    _financeLastPeriodLabel.text = Loc.Bi(
                        $"Gelir: {Loc.FormatCash(r.Revenue)} · Vergi: {Loc.FormatCash(r.TaxPaid)} · Net Kâr: {Loc.FormatCash(r.NetProfit)}",
                        $"Revenue: {Loc.FormatCash(r.Revenue)} · Tax: {Loc.FormatCash(r.TaxPaid)} · Net Profit: {Loc.FormatCash(r.NetProfit)}");
                }
                else
                {
                    _financeLastPeriodLabel.text = Loc.Bi(
                        "Henüz dönem kapanışı gerçekleşmedi (Her 28 günde bir).",
                        "No settled period yet (settles every 28 days).");
                }
            }

            if (_loanStatusLabel != null && _session.Loans != null)
            {
                if (_session.Loans.HasActiveLoan)
                {
                    var loan = _session.Loans.ActiveLoan;
                    string loanTitle = loan.Tier switch
                    {
                        LoanPackageTier.Small => Loc.Bi("Küçük Kredi (Kurtarma)", "Small Loan (Rescue)"),
                        LoanPackageTier.Medium => Loc.Bi("Orta Kredi (Büyüme)", "Medium Loan (Growth)"),
                        _ => Loc.Bi("Büyük Kredi (Yatırım)", "Large Loan (Expansion)")
                    };
                    _loanStatusLabel.text = Loc.Bi(
                        $"Aktif: {loanTitle}\nKalan: {loan.RemainingPeriods}/{loan.TermPeriods} dönem · Taksit: {Loc.FormatCash(loan.GetNextInstallmentAmount())}",
                        $"Active: {loanTitle}\nRemaining: {loan.RemainingPeriods}/{loan.TermPeriods} per · Payment: {Loc.FormatCash(loan.GetNextInstallmentAmount())}");
                }
                else
                {
                    _loanStatusLabel.text = Loc.Bi(
                        $"Aktif kredi yok · Kapanan: {_session.Loans.ClosedLoanCount} · Şirket Değeri: {Loc.FormatCash(_session.CompanyValue)}",
                        $"No active loan · Closed: {_session.Loans.ClosedLoanCount} · Valuation: {Loc.FormatCash(_session.CompanyValue)}");
                }
            }

            RefreshFinanceChart();
        }

        // ==================== INTERACTIVE CHARTS & GLOBAL HOVER TOOLTIPS ====================

        public void SetFinanceChartMode(bool periodMode)
        {
            _finChartPeriodMode = periodMode;
            _btnFinChartDaily?.EnableInClassList("chart-toggle-btn--active", !periodMode);
            _btnFinChartPeriod?.EnableInClassList("chart-toggle-btn--active", periodMode);
            RefreshFinanceChart();
        }

        public void ShowTooltipAt(string title, string body, Vector2 panelPos)
        {
            if (_tooltipBox == null || string.IsNullOrEmpty(title))
            {
                HideTooltip();
                return;
            }

            if (_tooltipTitle != null) _tooltipTitle.text = title;
            if (_tooltipBody != null)
            {
                _tooltipBody.text = body ?? string.Empty;
                _tooltipBody.style.display = string.IsNullOrEmpty(body) ? DisplayStyle.None : DisplayStyle.Flex;
            }

            _tooltipBox.RemoveFromClassList("hud-tooltip--hidden");
            PositionTooltip(panelPos);
        }

        public void HideTooltip()
        {
            _activeTooltipProvider = null;
            _tooltipBox?.AddToClassList("hud-tooltip--hidden");
        }

        private void PositionTooltip(Vector2 panelPos)
        {
            if (_tooltipBox == null || Root == null) return;
            float rootW = Root.worldBound.width > 10f ? Root.worldBound.width : 1280f;
            float rootH = Root.worldBound.height > 10f ? Root.worldBound.height : 720f;
            float tipW = _tooltipBox.resolvedStyle.width > 20f ? _tooltipBox.resolvedStyle.width : 250f;
            float tipH = _tooltipBox.resolvedStyle.height > 20f ? _tooltipBox.resolvedStyle.height : 84f;

            float x = panelPos.x + 16f;
            float y = panelPos.y + 16f;
            if (x + tipW > rootW - 12f) x = Mathf.Max(12f, panelPos.x - tipW - 14f);
            if (y + tipH > rootH - 12f) y = Mathf.Max(12f, panelPos.y - tipH - 14f);

            _tooltipBox.style.left = x;
            _tooltipBox.style.top = y;
        }

        private void RegisterTooltip(VisualElement el, Func<(string title, string body)> provider)
        {
            if (el == null || provider == null) return;
            el.RegisterCallback<PointerEnterEvent>(evt =>
            {
                _activeTooltipProvider = provider;
                var info = provider();
                ShowTooltipAt(info.title, info.body, evt.position);
            });
            el.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (_activeTooltipProvider == provider)
                {
                    PositionTooltip(evt.position);
                }
            });
            el.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (_activeTooltipProvider == provider)
                {
                    HideTooltip();
                }
            });
        }

        private void QueryChartsAndTooltips()
        {
            _tooltipBox = Root.Q<VisualElement>("HudTooltip");
            _tooltipTitle = Root.Q<Label>("HudTooltipTitle");
            _tooltipBody = Root.Q<Label>("HudTooltipBody");

            // 1. Mount Vector Charts
            _prodChartTitle = Root.Q<Label>("LblSecProdChart");
            _prodChartLegend = Root.Q<Label>("ProdChartLegend");
            var prodHost = Root.Q<VisualElement>("ProdChartHost");
            if (prodHost != null)
            {
                prodHost.Clear();
                _prodChart = new FactoryChartElement();
                _prodChart.OnHoverPointChanged += HandleProdChartHover;
                prodHost.Add(_prodChart);
            }

            _finChartTitle = Root.Q<Label>("LblSecFinChart");
            _finChartLegend = Root.Q<Label>("FinChartLegend");
            _btnFinChartDaily = Root.Q<Button>("BtnFinChartDaily");
            _btnFinChartPeriod = Root.Q<Button>("BtnFinChartPeriod");
            BindButton("BtnFinChartDaily", () => SetFinanceChartMode(false));
            BindButton("BtnFinChartPeriod", () => SetFinanceChartMode(true));

            var finHost = Root.Q<VisualElement>("FinChartHost");
            if (finHost != null)
            {
                finHost.Clear();
                _finChart = new FactoryChartElement();
                _finChart.OnHoverPointChanged += HandleFinChartHover;
                finHost.Add(_finChart);
            }

            // 2. Wire Rich Bilingual Hover Tooltips across the HUD
            WireKpiTooltips();
            WireSpeedTooltips();
            WireBuildCardTooltips();
            WireOperationsTooltips();
        }

        private void WireKpiTooltips()
        {
            RegisterTooltip(Root.Q<VisualElement>("KpiCashItem"), () =>
            {
                if (_session == null) return default;
                int fixedCost = _session.EstimatedPeriodPayroll + _session.Balance.BaseOtherFixedExpenses + _session.EstimatedPeriodServicesCost;
                int debt = _session.Loans != null ? _session.Loans.RemainingLoanPrincipal : 0;
                return (
                    Loc.Bi("Şirket Nakit Durumu", "Company Cash Balance"),
                    Loc.Bi(
                        $"Nakit: {Loc.FormatCash(_session.Finances.Cash)}\nŞirket Değeri: {Loc.FormatCash(_session.CompanyValue)}\nTahmini Sabit Gider/Dönem: {Loc.FormatCash(fixedCost)}\nKalan Kredi Anaparası: {Loc.FormatCash(debt)}",
                        $"Cash: {Loc.FormatCash(_session.Finances.Cash)}\nCompany Valuation: {Loc.FormatCash(_session.CompanyValue)}\nEst. Fixed Costs/Period: {Loc.FormatCash(fixedCost)}\nRemaining Loan Debt: {Loc.FormatCash(debt)}"));
            });

            RegisterTooltip(Root.Q<VisualElement>("KpiPrestigeItem"), () =>
            {
                if (_session?.Progression == null) return default;
                var p = _session.Progression.LastPrestige;
                return (
                    Loc.Bi($"Şirket Prestiji ({p.TotalPrestige}/100)", $"Company Prestige ({p.TotalPrestige}/100)"),
                    Loc.Bi(
                        $"Zamanında Teslimat (%30): {p.OnTimeScore}\nÜretim Kalitesi (%25): {p.QualityScore}\nMüşteri Memnuniyeti (%20): {p.CustomerScore}\nFinansal Güç (%10): {p.FinancialScore} · İK (%10): {p.EmployeeScore}\nAltyapı (%5): {p.InfrastructureScore}",
                        $"On-Time Delivery (30%): {p.OnTimeScore}\nProduct Quality (25%): {p.QualityScore}\nClient Satisfaction (20%): {p.CustomerScore}\nFinancials (10%): {p.FinancialScore} · HR (10%): {p.EmployeeScore}\nInfrastructure (5%): {p.InfrastructureScore}"));
            });

            RegisterTooltip(Root.Q<VisualElement>("KpiHappinessItem"), () =>
            {
                if (_session == null) return default;
                int h = _session.Happiness;
                double mult = HrAndResearchBalanceConfig.GetEfficiencyMultiplierForHappiness(h);
                int facilityBonus = _session.ActiveFacilityMoraleBonus;
                return (
                    Loc.Bi($"Çalışan Morali (%{h})", $"Staff Morale ({h}%)"),
                    Loc.Bi(
                        $"Üretim Verim Çarpanı: x{mult:0.00}\nTesis Moral Bonusu: +{facilityBonus}/dönem\nGrev Risk Eşiği: <%35 (ilk 28 gün korumalı)",
                        $"Production Efficiency: x{mult:0.00}\nFacility Morale Bonus: +{facilityBonus}/period\nStrike Risk Threshold: <35% (28-day grace shield)"));
            });

            RegisterTooltip(Root.Q<VisualElement>("KpiStaffItem"), () =>
            {
                if (_session == null) return default;
                return (
                    Loc.Bi($"Toplam Kadro ({_session.TotalStaffCount} Kişi)", $"Total Workforce ({_session.TotalStaffCount} Staff)"),
                    Loc.Bi(
                        $"Üretim Operatörü: {_session.OperatorStaffCount}\nDönemlik Maaş Yükü: {Loc.FormatCash(_session.EstimatedPeriodPayroll)}\nTesis Otomasyonu Kilidi: {_session.TotalStaffCount}/201",
                        $"Production Operators: {_session.OperatorStaffCount}\nPeriod Payroll: {Loc.FormatCash(_session.EstimatedPeriodPayroll)}\nSite Automation Unlock: {_session.TotalStaffCount}/201"));
            });

            RegisterTooltip(Root.Q<VisualElement>("KpiWarehouseItem"), () =>
            {
                if (_session == null) return default;
                var raw = _session.RawWarehouse;
                var ship = _session.ShippingWarehouse;
                return (
                    Loc.Bi("Depo Doluluk & Kapasite", "Warehouse Capacity & Fill"),
                    Loc.Bi(
                        $"Parça Deposu: {raw.UsedVolume:N0}/{raw.TotalCapacity:N0} (Boş: {raw.FreeVolume:N0})\nSevkiyat Deposu: {ship.UsedVolume:N0}/{ship.TotalCapacity:N0} (Boş: {ship.FreeVolume:N0})\nDepo çalışanları alan bonusu sağlar.",
                        $"Parts Warehouse: {raw.UsedVolume:N0}/{raw.TotalCapacity:N0} (Free: {raw.FreeVolume:N0})\nShipping Depot: {ship.UsedVolume:N0}/{ship.TotalCapacity:N0} (Free: {ship.FreeVolume:N0})\nWarehouse staff add bonus space capacity."));
            });
        }

        private void WireSpeedTooltips()
        {
            for (int i = 0; i < _speedButtons.Length; i++)
            {
                var speed = _speedButtons[i].Speed;
                var btn = _speedButtons[i].Btn;
                RegisterTooltip(btn, () => speed == GameSpeed.Paused
                    ? (Loc.Bi("Simülasyonu Duraklat [Space]", "Pause Simulation [Space]"), Loc.Bi("Zaman akışını durdurur. Planlama ve inşaat için idealdir.", "Pauses simulation time. Ideal for layout and planning."))
                    : (Loc.Bi($"Oyun Hızı: {(int)speed}x", $"Simulation Speed: {(int)speed}x"), Loc.Bi("1x–8x hızlar tamamen deterministiktir; üretim ve inşaat eşit sonuç verir.", "1x–8x speeds are 100% deterministic with identical output.")));
            }
        }

        private void WireBuildCardTooltips()
        {
            for (int i = 0; i < _buildCards.Length; i++)
            {
                int idx = i;
                RegisterTooltip(_buildCards[i], () =>
                {
                    if (_gridSystemView?.AvailableBuildings == null || idx >= _gridSystemView.AvailableBuildings.Length) return default;
                    var def = _gridSystemView.AvailableBuildings[idx];
                    if (def == null) return default;
                    string title = FactorySessionController.GetBuildingDisplayName(def.Id, def.DisplayName);
                    string effect = def.Id switch
                    {
                        "admin_office" => Loc.Bi("İK işe alım, müşteri sözleşmeleri ve şirket yönetimini açar.", "Unlocks HR hiring, customer contracts & management."),
                        "production" => Loc.Bi("Makine kurulum alanı (Sv.1: 2 → Sv.5: 10 slot). Çift tıklayarak çatıyı açabilirsin.", "Houses machines (Lv.1: 2 → Lv.5: 10 slots). Double-click to open roof."),
                        "raw_warehouse" => Loc.Bi("Üretim için hammadde/parça depolar. Her bina ek hacim sağlar.", "Stores raw parts for production. Each depot expands volume."),
                        "shipping_warehouse" => Loc.Bi("Üretilen ürünleri sözleşme teslimatı ve mağaza satışı için saklar.", "Stores finished goods for contract delivery & retail sales."),
                        "rnd_lab" => _session != null && !_session.Progression.IsRndBuildingUnlocked
                            ? Loc.Bi($"KİLİTLİ — Prestij {_session.Prestige}/{_session.ScalingBalance.UnlockRndMinPrestige} ve Nakit {Loc.FormatCash(_session.Finances.Cash)}/{Loc.FormatCash(_session.ScalingBalance.UnlockRndMinCash)} gerekir. Sektörde yeni ürün keşfini açar.",
                                     $"LOCKED — Requires Prestige {_session.Prestige}/{_session.ScalingBalance.UnlockRndMinPrestige} & Cash {Loc.FormatCash(_session.Finances.Cash)}/{Loc.FormatCash(_session.ScalingBalance.UnlockRndMinCash)}. Unlocks new product R&D.")
                            : Loc.Bi("Sektördeki yeni ürünleri keşfetmek için AR-GE projelerini açar.", "Unlocks company-wide R&D to discover new products."),
                        "product_lab" => _session != null && !_session.Progression.IsRndBuildingUnlocked
                            ? Loc.Bi($"KİLİTLİ — Prestij {_session.Prestige}/{_session.ScalingBalance.UnlockRndMinPrestige} ve Nakit {Loc.FormatCash(_session.Finances.Cash)}/{Loc.FormatCash(_session.ScalingBalance.UnlockRndMinCash)} gerekir. Ürünleri Sv.1 → Sv.5 yükseltir.",
                                     $"LOCKED — Requires Prestige {_session.Prestige}/{_session.ScalingBalance.UnlockRndMinPrestige} & Cash {Loc.FormatCash(_session.Finances.Cash)}/{Loc.FormatCash(_session.ScalingBalance.UnlockRndMinCash)}. Upgrades products Lv.1 → Lv.5.")
                            : Loc.Bi("Ürünleri Sv.1 → Sv.5 yükseltip satış fiyatını artırır.", "Upgrades products Lv.1 → Lv.5 for higher selling prices."),
                        "retail_store" => Loc.Bi("Sevkiyat deposundaki serbest stoktan günlük direkt satış geliri sağlar.", "Generates daily direct sales from unreserved finished stock."),
                        "security_post" => Loc.Bi("Hırsızlık kayıplarını %65 azaltır ve altyapı prestijini yükseltir.", "Reduces theft losses by 65% and boosts infrastructure prestige."),
                        "cafeteria" => Loc.Bi("Tüm kadroya her dönem +4 moral bonusu sağlar.", "Grants +4 morale per period to all employees."),
                        "housing" => Loc.Bi("Tüm kadroya her dönem +6 moral bonusu ve altyapı prestiji sağlar.", "Grants +6 morale per period and infrastructure prestige."),
                        "vehicle_garage" => Loc.Bi("Sözleşme teslimatlarında sevkiyat maliyetini %35 düşürür.", "Cuts contract delivery shipping costs by 35%."),
                        _ => Loc.Bi("Endüstriyel tesis binası.", "Industrial facility building.")
                    };
                    return (
                        title,
                        Loc.Bi(
                            $"Boyut: {def.Footprint} · Maliyet: {Loc.FormatCash(def.Cost)} · Süre: {def.BuildDurationDays} gün\n{effect}",
                            $"Footprint: {def.Footprint} · Cost: {Loc.FormatCash(def.Cost)} · Build: {def.BuildDurationDays}d\n{effect}"));
                });
            }
        }

        private void WireOperationsTooltips()
        {
            RegisterMachineTooltip(_buyEcoMachineBtn, MachineTier.Economic);
            RegisterMachineTooltip(_buyStdMachineBtn, MachineTier.Standard);
            RegisterMachineTooltip(_buyAdvMachineBtn, MachineTier.Advanced);

            RegisterMarginTooltip("BtnOffer15", 15);
            RegisterMarginTooltip("BtnOffer25", 25);
            RegisterMarginTooltip("BtnOffer35", 35);
            RegisterMarginTooltip("BtnOffer50", 50);

            RegisterServiceTooltip(_svcCleaningBtn, BusinessServiceType.Cleaning,
                Loc.Bi("Tesis hijyenini korur; her dönem +2 moral sağlar.", "Keeps the plant clean; +2 morale per period."));
            RegisterServiceTooltip(_svcOshaBtn, BusinessServiceType.Osha,
                Loc.Bi("İş kazası maliyet ve moral hasarını ciddi oranda düşürür.", "Significantly mitigates workplace accident costs & morale loss."));
            RegisterServiceTooltip(_svcCafeteriaBtn, BusinessServiceType.Cafeteria,
                Loc.Bi("Dönemlik yemek hizmeti; çalışan memnuniyetini artırır.", "Period catering service; boosts employee satisfaction."));
            RegisterServiceTooltip(_svcTrainingBtn, BusinessServiceType.StaffTraining,
                Loc.Bi("Personel yetenek gelişim hızını artırır (15+ kadro başarımı).", "Accelerates staff skill growth (15+ staff milestone)."));
            RegisterServiceTooltip(_svcInsuranceBtn, BusinessServiceType.DisasterInsurance,
                Loc.Bi("Doğal afet hasarının %75'ini karşılar.", "Covers 75% of natural disaster repair damage."));

            RegisterLoanTooltip("BtnLoanSmall", LoanPackageTier.Small);
            RegisterLoanTooltip("BtnLoanMedium", LoanPackageTier.Medium);
            RegisterLoanTooltip("BtnLoanLarge", LoanPackageTier.Large);

            RegisterTooltip(_atmoModeBtns[0], () => (
                Loc.Bi("Otomatik Yavaş Döngü", "Auto Slow Cycle"),
                Loc.Bi("Oyun hızından (1x–8x) bağımsız ~6 gerçek dakikalık sakin gece/gündüz döngüsü. Gölgeler göz yormadan akar.", "Relaxed ~6 real-minute day/night cycle decoupled from 1x–8x sim speed. Zero rapid shadow flicker.")));
            RegisterTooltip(_atmoModeBtns[1], () => (
                Loc.Bi("Sabit Gündüz", "Fixed Daylight"),
                Loc.Bi("En yüksek okunabilirlik için ışığı sürekli net gündüzde sabitler.", "Locks lighting to crisp bright daylight for maximum clarity.")));
            RegisterTooltip(_atmoModeBtns[2], () => (
                Loc.Bi("Sabit Gün Batımı", "Fixed Golden Hour"),
                Loc.Bi("Sıcak akşam ışığı ve yanan sokak lambalarıyla sabit atmosfer.", "Locks warm sunset lighting with glowing streetlamps.")));
            RegisterTooltip(_atmoModeBtns[3], () => (
                Loc.Bi("Sabit Gece", "Fixed Night"),
                Loc.Bi("Sokak lambaları ve sıcak fabrika pencereleriyle sabit gece modu.", "Locks twilight night lighting with streetlamps & glowing windows.")));
        }

        private void RegisterMachineTooltip(Button btn, MachineTier tier)
        {
            RegisterTooltip(btn, () =>
            {
                if (_session == null) return default;
                var spec = _session.Catalog.FindMachineSpec(_session.SelectedProductId, tier);
                if (spec == null) return default;
                string name = FactorySessionController.GetMachineDisplayName(spec);
                return (
                    name,
                    Loc.Bi(
                        $"Maliyet: {Loc.FormatCash(spec.PurchaseCost)} · Günlük Çıktı: {spec.DailyOutputAtFullStaff} adet\nGereken Operatör: {spec.RequiredOperators} · Taban Kalite: {spec.QualityScore}\nHurda Oranı: %{spec.DefectRate * 100:0.#}",
                        $"Cost: {Loc.FormatCash(spec.PurchaseCost)} · Output: {spec.DailyOutputAtFullStaff} pcs/day\nOperators Needed: {spec.RequiredOperators} · Base Quality: {spec.QualityScore}\nDefect Rate: {spec.DefectRate * 100:0.#}%"));
            });
        }

        private void RegisterMarginTooltip(string btnName, int marginPct)
        {
            RegisterTooltip(Root.Q<Button>(btnName), () =>
            {
                if (_session?.CurrentInquiry == null) return (
                    Loc.Bi($"Teklif Marjı (+%{marginPct})", $"Offer Margin (+{marginPct}%)"),
                    Loc.Bi("Önce bir müşteri talebi oluştur.", "Find a customer inquiry first."));
                int unitCost = _session.EstimateFullUnitCost(_session.CurrentInquiry.ProductId);
                int price = (int)Math.Round(unitCost * (1.0 + marginPct / 100.0));
                int total = price * _session.CurrentInquiry.Quantity;
                string risk = marginPct <= 15
                    ? Loc.Bi("Düşük risk · Çok yüksek kabul olasılığı", "Low risk · Very high acceptance chance")
                    : marginPct <= 25
                        ? Loc.Bi("Dengeli kâr · İyi kabul şansı", "Balanced margin · Solid acceptance chance")
                        : marginPct <= 35
                            ? Loc.Bi("Yüksek kâr · Satış yeteneğine bağlı", "High margin · Relies on Sales negotiation skill")
                            : Loc.Bi("Çok yüksek risk · Müşteri 2 sabır kaybedebilir", "Very high risk · May cost 2 customer patience");
                return (
                    Loc.Bi($"Teklif: {Loc.FormatCash(price)}/adet (+%{marginPct})", $"Offer: {Loc.FormatCash(price)}/pc (+{marginPct}%)"),
                    Loc.Bi($"Toplam Gelir: {Loc.FormatCash(total)}\n{risk}", $"Total Revenue: {Loc.FormatCash(total)}\n{risk}"));
            });
        }

        private void RegisterServiceTooltip(Button btn, BusinessServiceType svc, string effectText)
        {
            RegisterTooltip(btn, () =>
            {
                if (_session?.Hr == null) return default;
                int baseCost = svc switch
                {
                    BusinessServiceType.Cleaning => _session.HrBalance.CleaningServicePeriodCost,
                    BusinessServiceType.Osha => _session.HrBalance.OshaServicePeriodCost,
                    BusinessServiceType.Cafeteria => _session.HrBalance.CafeteriaPeriodCostPerStaff * Math.Max(1, _session.TotalStaffCount),
                    BusinessServiceType.StaffTraining => _session.HrBalance.StaffTrainingPeriodCost,
                    _ => _session.HrBalance.DisasterInsurancePeriodCost
                };
                int scaled = (int)Math.Round(baseCost * _session.Hr.AnnualPriceIndex);
                bool active = _session.Hr.IsServiceActive(svc);
                string status = active ? Loc.Bi("Durum: AÇIK", "Status: ACTIVE") : Loc.Bi("Durum: KAPALI", "Status: OFF");
                return (
                    FactorySessionController.GetServiceDisplayNameTr(svc),
                    Loc.Bi($"{status} · Maliyet: {Loc.FormatCash(scaled)}/dönem\n{effectText}", $"{status} · Cost: {Loc.FormatCash(scaled)}/per\n{effectText}"));
            });
        }

        private void RegisterLoanTooltip(string btnName, LoanPackageTier tier)
        {
            RegisterTooltip(Root.Q<Button>(btnName), () =>
            {
                if (_session?.ScalingBalance == null) return default;
                var spec = _session.ScalingBalance.GetLoanPackage(tier);
                int inst = spec.TotalRepayment / Math.Max(1, spec.TermPeriods);
                string req = spec.MinCompanyValue > 0 || spec.MinClosedLoans > 0
                    ? Loc.Bi(
                        $"\nGereksinim: {Loc.FormatCash(spec.MinCompanyValue)} değer" + (spec.MinClosedLoans > 0 ? $" · {spec.MinClosedLoans} kapalı kredi" : ""),
                        $"\nRequires: {Loc.FormatCash(spec.MinCompanyValue)} valuation" + (spec.MinClosedLoans > 0 ? $" · {spec.MinClosedLoans} closed loan(s)" : ""))
                    : Loc.Bi("\nGereksinim: Her zaman açık (Kurtarma)", "\nRequires: Always available (Rescue)");
                return (
                    spec.DisplayName,
                    Loc.Bi(
                        $"Anapara: +{Loc.FormatCash(spec.Principal)}\nToplam Geri Ödeme: {Loc.FormatCash(spec.TotalRepayment)} ({spec.TermPeriods} dönem × {Loc.FormatCash(inst)}){req}",
                        $"Principal: +{Loc.FormatCash(spec.Principal)}\nTotal Repayment: {Loc.FormatCash(spec.TotalRepayment)} ({spec.TermPeriods} per × {Loc.FormatCash(inst)}){req}"));
            });
        }

        private void RefreshProductionChart()
        {
            if (_prodChart == null || _session?.History == null) return;
            if (_prodChartTitle != null)
            {
                _prodChartTitle.text = Loc.Bi("ÜRETİM GEÇMİŞİ (GÜNLÜK)", "PRODUCTION HISTORY (DAILY)");
            }
            if (_prodChartLegend != null)
            {
                _prodChartLegend.text = Loc.Bi("● Sağlam   ● Hurda", "● Good   ● Scrap");
            }

            var daily = _session.History.Daily;
            var good = new List<float>(daily.Count);
            var defects = new List<float>(daily.Count);
            var labels = new List<string>(daily.Count);
            for (int i = 0; i < daily.Count; i++)
            {
                good.Add(daily[i].GoodUnitsProduced);
                defects.Add(daily[i].DefectiveUnitsProduced);
                labels.Add(Loc.Bi($"G{daily[i].DayNumber}", $"D{daily[i].DayNumber}"));
            }

            _prodChart.SetData(
                FactoryChartMode.DualLine,
                good,
                defects,
                labels,
                colorA: new Color(0.46f, 0.78f, 0.35f, 1f),
                colorB: new Color(0.92f, 0.36f, 0.32f, 1f),
                yFormatter: FormatCompactNumber,
                emptyMessage: Loc.Bi("Üretim verisi gün sonunda birikir.", "Production data records each day."),
                forceZeroBaseline: true);
        }

        private void RefreshFinanceChart()
        {
            if (_finChart == null || _session?.History == null) return;
            if (_finChartTitle != null)
            {
                _finChartTitle.text = Loc.Bi("FİNANSAL GEÇMİŞ", "FINANCIAL HISTORY");
            }
            if (_btnFinChartDaily != null)
            {
                _btnFinChartDaily.text = Loc.Bi("Nakit", "Cash");
            }
            if (_btnFinChartPeriod != null)
            {
                _btnFinChartPeriod.text = Loc.Bi("Dönem K/Z", "Period P&L");
            }

            if (!_finChartPeriodMode)
            {
                if (_finChartLegend != null)
                {
                    _finChartLegend.text = Loc.Bi("● Nakit   ● Şirket Değeri", "● Cash   ● Company Valuation");
                }
                var daily = _session.History.Daily;
                var cash = new List<float>(daily.Count);
                var val = new List<float>(daily.Count);
                var labels = new List<string>(daily.Count);
                for (int i = 0; i < daily.Count; i++)
                {
                    cash.Add(daily[i].Cash);
                    val.Add(daily[i].CompanyValue);
                    labels.Add(Loc.Bi($"G{daily[i].DayNumber}", $"D{daily[i].DayNumber}"));
                }

                _finChart.SetData(
                    FactoryChartMode.DualLine,
                    cash,
                    val,
                    labels,
                    colorA: new Color(0.46f, 0.78f, 0.35f, 1f),
                    colorB: new Color(0.95f, 0.76f, 0.18f, 1f),
                    yFormatter: FormatCompactCash,
                    emptyMessage: Loc.Bi("Finansal veriler gün sonunda kaydedilir.", "Financial data records daily."));
            }
            else
            {
                if (_finChartLegend != null)
                {
                    _finChartLegend.text = Loc.Bi("■ Gelir   ■ Gider   ● Net Kâr", "■ Revenue   ■ Expenses   ● Net Profit");
                }
                var periods = _session.History.Periods;
                var rev = new List<float>(periods.Count);
                var exp = new List<float>(periods.Count);
                var net = new List<float>(periods.Count);
                var labels = new List<string>(periods.Count);
                for (int i = 0; i < periods.Count; i++)
                {
                    rev.Add(periods[i].Revenue);
                    exp.Add(periods[i].TotalExpenses);
                    net.Add(periods[i].NetProfit);
                    labels.Add(Loc.Bi($"Y{periods[i].Year}D{periods[i].Period}", $"Y{periods[i].Year}P{periods[i].Period}"));
                }

                _finChart.SetData(
                    FactoryChartMode.GroupedBars,
                    rev,
                    exp,
                    labels,
                    colorA: new Color(0.46f, 0.78f, 0.35f, 0.92f),
                    colorB: new Color(0.91f, 0.46f, 0.14f, 0.92f),
                    yFormatter: FormatCompactCash,
                    emptyMessage: Loc.Bi("İlk 28 günlük dönem kapandığında gelir/gider grafiği burada görünür.", "Period revenue vs expenses bars appear after your first 28-day period settles."),
                    forceZeroBaseline: true,
                    seriesC: net,
                    colorC: new Color(0.42f, 0.80f, 0.98f, 1f));
            }
        }

        private void HandleProdChartHover(int index, Vector2 panelPos)
        {
            if (index < 0 || _session?.History == null || index >= _session.History.Daily.Count)
            {
                HideTooltip();
                return;
            }

            var d = _session.History.Daily[index];
            string qualText = d.GoodUnitsProduced > 0 ? $"{d.AverageQuality}" : "—";
            ShowTooltipAt(
                Loc.Bi($"Gün {d.DayNumber} · Üretim Özeti", $"Day {d.DayNumber} · Production"),
                Loc.Bi(
                    $"Sağlam Ürün: {d.GoodUnitsProduced:N0} adet\nHurda: {d.DefectiveUnitsProduced:N0} adet · Ort. Kalite: {qualText}\nKadro: {d.StaffCount} · Moral: %{d.Happiness}",
                    $"Good Units: {d.GoodUnitsProduced:N0} pcs\nScrap: {d.DefectiveUnitsProduced:N0} pcs · Avg Quality: {qualText}\nStaff: {d.StaffCount} · Morale: {d.Happiness}%"),
                panelPos);
        }

        private void HandleFinChartHover(int index, Vector2 panelPos)
        {
            if (index < 0 || _session?.History == null)
            {
                HideTooltip();
                return;
            }

            if (!_finChartPeriodMode)
            {
                if (index >= _session.History.Daily.Count) { HideTooltip(); return; }
                var d = _session.History.Daily[index];
                ShowTooltipAt(
                    Loc.Bi($"Gün {d.DayNumber} · Finans Özeti", $"Day {d.DayNumber} · Finances"),
                    Loc.Bi(
                        $"Nakit: {Loc.FormatCash(d.Cash)}\nŞirket Değeri: {Loc.FormatCash(d.CompanyValue)}\nPrestij: {d.Prestige} · Kadro: {d.StaffCount}",
                        $"Cash: {Loc.FormatCash(d.Cash)}\nCompany Valuation: {Loc.FormatCash(d.CompanyValue)}\nPrestige: {d.Prestige} · Staff: {d.StaffCount}"),
                    panelPos);
            }
            else
            {
                if (index >= _session.History.Periods.Count) { HideTooltip(); return; }
                var p = _session.History.Periods[index];
                string sign = p.NetProfit >= 0 ? "+" : "";
                ShowTooltipAt(
                    Loc.Bi($"Yıl {p.Year} · Dönem {p.Period} (28 Gün)", $"Year {p.Year} · Period {p.Period} (28d)"),
                    Loc.Bi(
                        $"Gelir: +{Loc.FormatCash(p.Revenue)}\nToplam Gider: -{Loc.FormatCash(p.TotalExpenses)}\nNet Kâr: {sign}{Loc.FormatCash(p.NetProfit)}\nÜretim: {p.UnitsProduced:N0} adet · Kasa: {Loc.FormatCash(p.EndingCash)}",
                        $"Revenue: +{Loc.FormatCash(p.Revenue)}\nTotal Expenses: -{Loc.FormatCash(p.TotalExpenses)}\nNet Profit: {sign}{Loc.FormatCash(p.NetProfit)}\nOutput: {p.UnitsProduced:N0} pcs · Cash: {Loc.FormatCash(p.EndingCash)}"),
                    panelPos);
            }
        }

        private static string FormatCompactCash(float value)
        {
            float abs = Mathf.Abs(value);
            string sign = value < 0f ? "-" : "";
            string body = abs >= 1_000_000f
                ? $"{abs / 1_000_000f:0.#}M"
                : abs >= 1_000f
                    ? $"{abs / 1_000f:0.#}k"
                    : $"{abs:0}";
            return Loc.CurrentLanguage == GameLanguage.English ? $"{sign}${body}" : $"{sign}{body}$";
        }

        private static string FormatCompactNumber(float value)
        {
            float abs = Mathf.Abs(value);
            if (abs >= 1_000f) return $"{value / 1_000f:0.#}k";
            return $"{value:0}";
        }

        private void PopulateBuildingCardLabels()
        {
            if (Root == null || _gridSystemView == null || _gridSystemView.AvailableBuildings == null) return;
            var defs = _gridSystemView.AvailableBuildings;
            for (int i = 0; i < _buildCards.Length && i < defs.Length; i++)
            {
                var def = defs[i];
                if (def == null) continue;
                var title = Root.Q<Label>($"BuildTitle{i}");
                var size = Root.Q<Label>($"BuildSize{i}");
                var cost = Root.Q<Label>($"BuildCost{i}");
                if (title != null) title.text = FactorySessionController.GetBuildingDisplayName(def.Id, def.DisplayName);
                if (size != null) size.text = Loc.Bi($"{def.Footprint} · {def.BuildDurationDays} gün", $"{def.Footprint} · {def.BuildDurationDays}d");
                if (cost != null) cost.text = Loc.FormatCash(def.Cost);
            }
        }

        private void HandleSimulationTick(CalendarDate date, bool isWorkTick)
        {
            UpdateCalendar(date, _timeController != null ? _timeController.Clock.Speed : GameSpeed.Paused);
            if (_activeTab == OpsTab.Research)
            {
                RefreshResearchTab();
            }
            if (!string.IsNullOrEmpty(_inspectedInstanceId))
            {
                RefreshInspectedBuildingCard();
            }
        }

        private void HandleSpeedChanged(GameSpeed speed)
        {
            UpdateSpeedHighlight(speed);
            if (_timeController != null) UpdateCalendar(_timeController.Clock.CurrentDate, speed);
        }

        private void RefreshInspectedBuildingCard()
        {
            if (string.IsNullOrEmpty(_inspectedInstanceId) || _gridSystemView == null) return;
            if (!_gridSystemView.Grid.Buildings.TryGetValue(_inspectedInstanceId, out var placed)) return;
            _gridSystemView.Construction.Records.TryGetValue(_inspectedInstanceId, out var rec);
            BuildingDefinition def = null;
            if (_gridSystemView.AvailableBuildings != null)
            {
                for (int i = 0; i < _gridSystemView.AvailableBuildings.Length; i++)
                {
                    if (_gridSystemView.AvailableBuildings[i] != null && _gridSystemView.AvailableBuildings[i].Id == placed.DefinitionId)
                    {
                        def = _gridSystemView.AvailableBuildings[i];
                        break;
                    }
                }
            }
            HandleBuildingInspected(placed, def, rec);
        }

        private void HandleBuildingInspected(PlacedBuilding placed, BuildingDefinition def, ConstructionRecord record)
        {
            if (_inspectorCard == null) return;
            if (placed == null)
            {
                _inspectedInstanceId = null;
                _inspectorCard.AddToClassList("inspector-card--hidden");
                _pointerHoverDepth = 0;
                return;
            }

            _inspectedInstanceId = placed.InstanceId;
            _inspectorCard.RemoveFromClassList("inspector-card--hidden");

            bool completed = record == null || record.IsCompleted;
            int pct = record != null ? record.ProgressPercent : 100;
            string stageText = record != null ? ConstructionRecord.GetStageDisplayNameTr(record.Stage) : Loc.Bi("Faaliyette", "Operational");
            bool isProd = placed.DefinitionId == "production";
            string localizedBuildingName = FactorySessionController.GetBuildingDisplayName(placed.DefinitionId, def != null ? def.DisplayName : placed.DefinitionId);

            if (_inspectorTitle != null)
            {
                if (isProd && completed && _session?.BuildingUpgrades != null)
                {
                    int lvl = _session.BuildingUpgrades.GetLevel(placed.InstanceId);
                    _inspectorTitle.text = Loc.Bi($"{localizedBuildingName} (Sv.{lvl})", $"{localizedBuildingName} (Lv.{lvl})");
                }
                else
                {
                    _inspectorTitle.text = localizedBuildingName;
                }
            }

            if (_inspectorSub != null)
            {
                if (isProd && completed && _session?.BuildingUpgrades != null)
                {
                    int lvl = _session.BuildingUpgrades.GetLevel(placed.InstanceId);
                    int slots = _session.BuildingUpgrades.GetMachineSlotCapacity(placed.InstanceId);
                    _inspectorSub.text = Loc.Bi(
                        $"{ProductionBuildingUpgradeSystem.GetLevelArchitectureNameTr(lvl)} · {slots} Makine Yeri",
                        $"{ProductionBuildingUpgradeSystem.GetLevelArchitectureNameTr(lvl)} · {slots} Machine Slots");
                }
                else
                {
                    string bonusTag = placed.DefinitionId switch
                    {
                        "security_post" when completed => Loc.Bi(" · Hırsızlık -%65 & Prestij", " · Theft -65% & Prestige"),
                        "cafeteria" when completed => Loc.Bi($" · +{_session?.ScalingBalance.CafeteriaBuildingMoraleBonus ?? 4} Moral/dönem", $" · +{_session?.ScalingBalance.CafeteriaBuildingMoraleBonus ?? 4} Morale/per"),
                        "housing" when completed => Loc.Bi($" · +{_session?.ScalingBalance.HousingBuildingMoraleBonus ?? 6} Moral/dönem", $" · +{_session?.ScalingBalance.HousingBuildingMoraleBonus ?? 6} Morale/per"),
                        "vehicle_garage" when completed => Loc.Bi($" · Filo Nakliye -%{(_session?.ScalingBalance.VehicleGarageShippingDiscount ?? 0.35) * 100:0}", $" · Fleet Ship -{(_session?.ScalingBalance.VehicleGarageShippingDiscount ?? 0.35) * 100:0}%"),
                        _ => string.Empty
                    };
                    _inspectorSub.text = $"{placed.RotatedFootprint} · {(completed ? Loc.Bi("Faaliyette", "Operational") : Loc.Bi("İnşaat Halinde", "Under Construction"))}{bonusTag}";
                }
            }

            bool upgrading = isProd && completed && _session?.BuildingUpgrades != null && _session.BuildingUpgrades.TryGetActiveUpgrade(placed.InstanceId, out var upgTask);
            if (upgrading && _session.BuildingUpgrades.TryGetActiveUpgrade(placed.InstanceId, out var activeUpg))
            {
                if (_inspectorProgressFill != null)
                {
                    _inspectorProgressFill.style.width = Length.Percent(activeUpg.ProgressPercent);
                    _inspectorProgressFill.EnableInClassList("progress-fill--done", false);
                }
                if (_inspectorStage != null)
                {
                    _inspectorStage.text = Loc.Bi(
                        $"Seviye {activeUpg.TargetLevel} Yükseltiliyor · %{activeUpg.ProgressPercent} (Üretim devam eder)",
                        $"Upgrading to Lv.{activeUpg.TargetLevel} · {activeUpg.ProgressPercent}% (Production continues)");
                    _inspectorStage.EnableInClassList("inspector-stage--done", false);
                }
            }
            else
            {
                if (_inspectorProgressFill != null)
                {
                    _inspectorProgressFill.style.width = Length.Percent(pct);
                    _inspectorProgressFill.EnableInClassList("progress-fill--done", completed);
                }
                if (_inspectorStage != null)
                {
                    _inspectorStage.text = completed
                        ? Loc.Bi("%100 · Faaliyette", "100% · Operational")
                        : Loc.Bi($"%{pct} · {stageText} · {record.RemainingDays:0.0} gün", $"{pct}% · {stageText} · {record.RemainingDays:0.0}d");
                    _inspectorStage.EnableInClassList("inspector-stage--done", completed);
                }
            }

            if (_inspectorRoofBtn != null)
            {
                bool showRoofBtn = isProd && completed && _gridSystemView != null;
                _inspectorRoofBtn.EnableInClassList("inspector-move-btn--hidden", !showRoofBtn);
                if (showRoofBtn)
                {
                    bool isOpen = _gridSystemView.IsBuildingRoofOpen(placed.InstanceId);
                    _inspectorRoofBtn.text = isOpen ? Loc.Bi("Çatıyı Kapat", "Close Roof") : Loc.Bi("Çatıyı Aç (İç Mekan · Çift Tık)", "Open Roof (Interior · Double-Click)");
                }
            }

            if (_inspectorUpgradeBtn != null)
            {
                bool showUpgrade = isProd && completed && !upgrading && _session?.BuildingUpgrades != null
                    && _session.BuildingUpgrades.GetLevel(placed.InstanceId) < _session.ScalingBalance.MaxProductionBuildingLevel;
                _inspectorUpgradeBtn.EnableInClassList("inspector-move-btn--hidden", !showUpgrade);
                if (showUpgrade)
                {
                    int nextLvl = _session.BuildingUpgrades.GetLevel(placed.InstanceId) + 1;
                    int nextCost = _session.BuildingUpgrades.GetNextUpgradeCost(placed.InstanceId, _session.Hr.AnnualPriceIndex);
                    _inspectorUpgradeBtn.text = Loc.Bi(
                        $"Seviye Yükselt (Sv.{nextLvl} · {nextCost:N0} $ · 3 gün)",
                        $"Upgrade Building (Lv.{nextLvl} · {Loc.FormatCash(nextCost)} · 3d)");
                }
            }

            if (_inspectorMoveBtn != null)
            {
                bool canMoveFree = _gridSystemView != null && _gridSystemView.IsFreeSetupPhase;
                _inspectorMoveBtn.EnableInClassList("inspector-move-btn--hidden", !canMoveFree);
            }
        }

        public void ShowToast(string message)
        {
            if (_toastStack == null || string.IsNullOrEmpty(message)) return;

            var lbl = new Label(message) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("toast-item");

            // Insert at index 0 so newest notifications always appear at the top and older ones flow downward
            _toastStack.Insert(0, lbl);
            _activeToasts.Insert(0, new ActiveToastEntry { Element = lbl, RemainingSeconds = _toastDurationSeconds });

            const int maxVisibleToasts = 5;
            while (_activeToasts.Count > maxVisibleToasts)
            {
                int lastIdx = _activeToasts.Count - 1;
                _activeToasts[lastIdx].Element?.RemoveFromHierarchy();
                _activeToasts.RemoveAt(lastIdx);
            }
        }

        private void UpdateCalendar(CalendarDate date, GameSpeed speed)
        {
            if (_dateMainLabel != null)
            {
                _dateMainLabel.text = Loc.Format("cal.date_fmt", date.Year, date.Period, date.DayOfPeriod);
            }

            if (_dateSubLabel != null)
            {
                string dayName = Loc.Get($"day.{(int)date.DayOfWeek}");
                string status;
                bool activeShift = false;

                if (speed == GameSpeed.Paused) status = Loc.Get("cal.paused");
                else if (date.IsShiftActive) { status = Loc.Get("cal.shift"); activeShift = true; }
                else if (date.IsWorkday) status = Loc.Get("cal.off_shift");
                else status = Loc.Get("cal.weekend");

                _dateSubLabel.text = $"{dayName} {date.Hour:D2}:{date.Minute:D2} · {status}";
                _dateSubLabel.EnableInClassList("date-sub--shift", activeShift);
                _dateSubLabel.EnableInClassList("date-sub--off", !activeShift);
            }
        }

        private void UpdateSpeedHighlight(GameSpeed currentSpeed)
        {
            for (int i = 0; i < _speedButtons.Length; i++)
            {
                var (speed, btn) = _speedButtons[i];
                if (btn == null) continue;
                bool isMatch = speed == currentSpeed;
                btn.EnableInClassList("speed-btn--paused-active", isMatch && speed == GameSpeed.Paused);
                btn.EnableInClassList("speed-btn--active", isMatch && speed != GameSpeed.Paused);
            }
        }

        private void RefreshBuildCardLockStates()
        {
            if (_gridSystemView?.AvailableBuildings == null || _session == null) return;
            for (int i = 0; i < _buildCards.Length && i < _gridSystemView.AvailableBuildings.Length; i++)
            {
                var card = _buildCards[i];
                var def = _gridSystemView.AvailableBuildings[i];
                if (card == null || def == null) continue;
                bool locked = !string.IsNullOrEmpty(_session.CheckBuildingPlacementGate(def));
                card.style.opacity = locked ? 0.50f : 1.0f;
            }
        }

        private void HandleBuildModeChanged(bool active)
        {
            _buildToggleBtn?.EnableInClassList("build-toggle-btn--active", active);
            if (_buildDrawer != null)
            {
                _buildDrawer.EnableInClassList("build-drawer--hidden", !active);
                if (!active) _pointerHoverDepth = 0;
            }
            if (active) RefreshBuildCardLockStates();
        }

        private void HandleSelectedBuildingChanged(int selectedIndex)
        {
            for (int i = 0; i < _buildCards.Length; i++)
            {
                _buildCards[i]?.EnableInClassList("build-card--selected", i == selectedIndex);
            }
        }

        public void SetCash(int amount)
        {
            if (_cashLabel == null) return;
            _cashLabel.text = Loc.FormatCash(amount);
            _cashLabel.EnableInClassList("kpi-value--cash", amount >= 0);
            _cashLabel.EnableInClassList("kpi-value--cash-negative", amount < 0);
        }

        public void SetPrestige(int prestige)
        {
            if (_prestigeLabel != null) _prestigeLabel.text = Mathf.Clamp(prestige, 0, 100).ToString();
        }

        public void SetHappiness(int percent)
        {
            if (_happinessLabel != null) _happinessLabel.text = $"{Mathf.Clamp(percent, 0, 100)}%";
        }

        public void SetStaffCount(int count)
        {
            if (_staffLabel != null) _staffLabel.text = Mathf.Max(0, count).ToString();
        }

        public void SetWarehouseFill(int rawPercent, int shippingPercent)
        {
            if (_warehouseLabel != null)
            {
                _warehouseLabel.text = Loc.Format("kpi.warehouse_fmt", Mathf.Clamp(rawPercent, 0, 100), Mathf.Clamp(shippingPercent, 0, 100));
            }
        }
    }
}
