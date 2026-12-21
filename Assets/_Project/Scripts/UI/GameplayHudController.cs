using System;
using System.Globalization;
using FactoryTycoon.Core;
using FactoryTycoon.Grid;
using UnityEngine;
using UnityEngine.UIElements;

namespace FactoryTycoon.UI
{
    /// <summary>
    /// Controls the Gameplay Top HUD (date, speed controls, KPI strip),
    /// Building Construction Inspector Card, feedback toast, and Bottom Build Drawer
    /// using Unity 6's PanelRenderer with versioned UI reload callbacks.
    /// </summary>
    public sealed class GameplayHudController : MonoBehaviour
    {
        private static readonly CultureInfo TrCulture = new CultureInfo("tr-TR");
        private static readonly string[] DayShortNames = { "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz" };

        [SerializeField] private PanelRenderer _panelRenderer;
        [SerializeField] private TimeController _timeController;
        [SerializeField] private GridSystemView _gridSystemView;
        [SerializeField, Min(1f)] private float _toastDurationSeconds = 3.5f;

        public event Action OnUiClickSfx;

        public VisualElement Root { get; private set; }
        public bool IsPointerOverHud => _pointerHoverDepth > 0;

        private Label _dateMainLabel;
        private Label _dateSubLabel;
        private Label _cashLabel;
        private Label _prestigeLabel;
        private Label _happinessLabel;
        private Label _staffLabel;
        private Label _warehouseLabel;

        private Button _buildToggleBtn;
        private VisualElement _buildDrawer;

        private Label _toastBanner;
        private VisualElement _inspectorCard;
        private Label _inspectorTitle;
        private Label _inspectorSub;
        private VisualElement _inspectorProgressFill;
        private Label _inspectorStage;
        private Button _inspectorCloseBtn;
        private Button _inspectorMoveBtn;

        private readonly (GameSpeed Speed, Button Btn)[] _speedButtons = new (GameSpeed, Button)[7];
        private readonly Button[] _buildCards = new Button[4];

        private int _pointerHoverDepth;
        private int _lastBoundVersion = -1;
        private float _toastTimer;
        private string _inspectedInstanceId;

        private int _cash = 150000;
        private int _prestige;
        private int _happiness = 80;
        private int _staffCount = 1;
        private int _rawWarehousePercent;
        private int _shippingWarehousePercent;

        private void Awake()
        {
            if (!_panelRenderer) _panelRenderer = GetComponent<PanelRenderer>();
            if (!_timeController) _timeController = FindAnyObjectByType<TimeController>();
            if (!_gridSystemView) _gridSystemView = FindAnyObjectByType<GridSystemView>();
        }

        private void OnEnable()
        {
            SubscribeSystems();
            if (_panelRenderer)
            {
                _panelRenderer.RegisterUIReloadCallback(HandleUiReloaded);
            }
        }

        private void OnDisable()
        {
            if (_panelRenderer)
            {
                _panelRenderer.UnregisterUIReloadCallback(HandleUiReloaded);
            }

            UnsubscribeSystems();
            _pointerHoverDepth = 0;
        }

        private void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f && _toastBanner != null)
                {
                    _toastBanner.AddToClassList("toast-banner--hidden");
                }
            }
        }

        private void HandleUiReloaded(PanelRenderer panelRenderer, VisualElement root, int version)
        {
            if (root == null)
            {
                return;
            }

            if (version == _lastBoundVersion && ReferenceEquals(Root, root))
            {
                RefreshAll();
                return;
            }

            _lastBoundVersion = version;
            _pointerHoverDepth = 0;
            Root = root;

            _dateMainLabel = Root.Q<Label>("DateMainLabel");
            _dateSubLabel = Root.Q<Label>("DateSubLabel");
            _cashLabel = Root.Q<Label>("CashValueLabel");
            _prestigeLabel = Root.Q<Label>("PrestigeValueLabel");
            _happinessLabel = Root.Q<Label>("HappinessValueLabel");
            _staffLabel = Root.Q<Label>("StaffValueLabel");
            _warehouseLabel = Root.Q<Label>("WarehouseValueLabel");

            _buildToggleBtn = Root.Q<Button>("BtnBuildToggle");
            _buildDrawer = Root.Q<VisualElement>("BuildDrawer");

            _toastBanner = Root.Q<Label>("ToastBanner");
            _inspectorCard = Root.Q<VisualElement>("InspectorCard");
            _inspectorTitle = Root.Q<Label>("InspectorTitle");
            _inspectorSub = Root.Q<Label>("InspectorSub");
            _inspectorProgressFill = Root.Q<VisualElement>("InspectorProgressFill");
            _inspectorStage = Root.Q<Label>("InspectorStage");
            _inspectorCloseBtn = Root.Q<Button>("BtnInspectorClose");
            _inspectorMoveBtn = Root.Q<Button>("BtnInspectorMove");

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
                    if (_gridSystemView != null)
                    {
                        _gridSystemView.SetBuildMode(!_gridSystemView.IsBuildMode);
                    }
                };
            }

            if (_inspectorCloseBtn != null)
            {
                _inspectorCloseBtn.clicked += () =>
                {
                    OnUiClickSfx?.Invoke();
                    _gridSystemView?.ClearInspection();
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

            for (int i = 0; i < _buildCards.Length; i++)
            {
                int index = i;
                var card = Root.Q<Button>($"BtnBuild{i}");
                _buildCards[i] = card;
                if (card != null)
                {
                    card.clicked += () =>
                    {
                        OnUiClickSfx?.Invoke();
                        if (_gridSystemView != null)
                        {
                            _gridSystemView.SelectBuilding(index);
                            if (!_gridSystemView.IsBuildMode)
                            {
                                _gridSystemView.SetBuildMode(true);
                            }
                        }
                    };
                }
            }

            RegisterHoverBlocking(Root.Q<VisualElement>("CalendarPanel"));
            RegisterHoverBlocking(Root.Q<VisualElement>("KpiPanel"));
            RegisterHoverBlocking(_buildToggleBtn);
            RegisterHoverBlocking(_buildDrawer);
            RegisterHoverBlocking(_inspectorCard);

            PopulateBuildingCardLabels();
            RefreshAll();
        }

        private void RegisterHoverBlocking(VisualElement element)
        {
            if (element == null)
            {
                return;
            }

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
                _gridSystemView.OnBuildModeChanged += HandleBuildModeChanged;
                _gridSystemView.OnSelectedBuildingChanged += HandleSelectedBuildingChanged;
                _gridSystemView.OnBuildingInspected += HandleBuildingInspected;
                _gridSystemView.OnPlacementFeedback += ShowToast;

                if (_gridSystemView.Finances != null)
                {
                    _gridSystemView.Finances.OnCashChanged += HandleCashChanged;
                    _cash = _gridSystemView.Finances.Cash;
                }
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
                _gridSystemView.OnBuildModeChanged -= HandleBuildModeChanged;
                _gridSystemView.OnSelectedBuildingChanged -= HandleSelectedBuildingChanged;
                _gridSystemView.OnBuildingInspected -= HandleBuildingInspected;
                _gridSystemView.OnPlacementFeedback -= ShowToast;

                if (_gridSystemView.Finances != null)
                {
                    _gridSystemView.Finances.OnCashChanged -= HandleCashChanged;
                }
            }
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
                if (_gridSystemView.Finances != null)
                {
                    _cash = _gridSystemView.Finances.Cash;
                }
            }

            SetCash(_cash);
            SetPrestige(_prestige);
            SetHappiness(_happiness);
            SetStaffCount(_staffCount);
            SetWarehouseFill(_rawWarehousePercent, _shippingWarehousePercent);
        }

        private void PopulateBuildingCardLabels()
        {
            if (Root == null || _gridSystemView == null || _gridSystemView.AvailableBuildings == null)
            {
                return;
            }

            var defs = _gridSystemView.AvailableBuildings;
            for (int i = 0; i < _buildCards.Length && i < defs.Length; i++)
            {
                var def = defs[i];
                if (def == null)
                {
                    continue;
                }

                var title = Root.Q<Label>($"BuildTitle{i}");
                var size = Root.Q<Label>($"BuildSize{i}");
                var cost = Root.Q<Label>($"BuildCost{i}");

                if (title != null) title.text = def.DisplayName;
                if (size != null) size.text = $"{def.Footprint} · {def.BuildDurationDays} gün";
                if (cost != null) cost.text = $"{def.Cost.ToString("N0", TrCulture)} $";
            }
        }

        private void HandleCashChanged(int newBalance, int delta, string reason)
        {
            SetCash(newBalance);
        }

        private void HandleSimulationTick(CalendarDate date, bool isWorkTick)
        {
            UpdateCalendar(date, _timeController != null ? _timeController.Clock.Speed : GameSpeed.Paused);
        }

        private void HandleSpeedChanged(GameSpeed speed)
        {
            UpdateSpeedHighlight(speed);
            if (_timeController != null)
            {
                UpdateCalendar(_timeController.Clock.CurrentDate, speed);
            }
        }

        private void HandleBuildingInspected(PlacedBuilding placed, BuildingDefinition def, ConstructionRecord record)
        {
            if (_inspectorCard == null)
            {
                return;
            }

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
            string stageText = record != null
                ? ConstructionRecord.GetStageDisplayNameTr(record.Stage)
                : "Faaliyette";

            if (_inspectorTitle != null)
            {
                _inspectorTitle.text = def != null ? def.DisplayName : placed.DefinitionId;
            }

            if (_inspectorSub != null)
            {
                _inspectorSub.text = $"{placed.RotatedFootprint} · {(completed ? "Faaliyette" : "İnşaat Halinde")}";
            }

            if (_inspectorProgressFill != null)
            {
                _inspectorProgressFill.style.width = Length.Percent(pct);
                _inspectorProgressFill.EnableInClassList("progress-fill--done", completed);
            }

            if (_inspectorStage != null)
            {
                _inspectorStage.text = completed
                    ? "%100 · Faaliyette"
                    : $"%{pct} · {stageText} · {record.RemainingDays:0.0} gün";
                _inspectorStage.EnableInClassList("inspector-stage--done", completed);
            }

            if (_inspectorMoveBtn != null)
            {
                bool canMoveFree = _gridSystemView != null && _gridSystemView.IsFreeSetupPhase;
                _inspectorMoveBtn.EnableInClassList("inspector-move-btn--hidden", !canMoveFree);
            }
        }

        public void ShowToast(string message)
        {
            if (_toastBanner == null || string.IsNullOrEmpty(message))
            {
                return;
            }

            _toastBanner.text = message;
            _toastBanner.RemoveFromClassList("toast-banner--hidden");
            _toastTimer = _toastDurationSeconds;
        }

        private void UpdateCalendar(CalendarDate date, GameSpeed speed)
        {
            if (_dateMainLabel != null)
            {
                _dateMainLabel.text = $"Y{date.Year} · D{date.Period:D2} · G{date.DayOfPeriod:D2}";
            }

            if (_dateSubLabel != null)
            {
                string dayName = DayShortNames[(int)date.DayOfWeek];
                string status;
                bool activeShift = false;

                if (speed == GameSpeed.Paused)
                {
                    status = "DURAKLATILDI";
                }
                else if (date.IsShiftActive)
                {
                    status = "VARDİYA";
                    activeShift = true;
                }
                else if (date.IsWorkday)
                {
                    status = "MESAİ DIŞI";
                }
                else
                {
                    status = "HAFTA SONU";
                }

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

        private void HandleBuildModeChanged(bool active)
        {
            if (_buildToggleBtn != null)
            {
                _buildToggleBtn.EnableInClassList("build-toggle-btn--active", active);
            }

            if (_buildDrawer != null)
            {
                _buildDrawer.EnableInClassList("build-drawer--hidden", !active);
                if (!active)
                {
                    _pointerHoverDepth = 0;
                }
            }
        }

        private void HandleSelectedBuildingChanged(int selectedIndex)
        {
            for (int i = 0; i < _buildCards.Length; i++)
            {
                if (_buildCards[i] != null)
                {
                    _buildCards[i].EnableInClassList("build-card--selected", i == selectedIndex);
                }
            }
        }

        // ==================== PUBLIC KPI SETTERS ====================

        public void SetCash(int amount)
        {
            _cash = amount;
            if (_cashLabel == null) return;
            _cashLabel.text = $"{amount.ToString("N0", TrCulture)} $";
            _cashLabel.EnableInClassList("kpi-value--cash", amount >= 0);
            _cashLabel.EnableInClassList("kpi-value--cash-negative", amount < 0);
        }

        public void SetPrestige(int prestige)
        {
            _prestige = Mathf.Clamp(prestige, 0, 100);
            if (_prestigeLabel == null) return;
            _prestigeLabel.text = _prestige.ToString();
        }

        public void SetHappiness(int percent)
        {
            _happiness = Mathf.Clamp(percent, 0, 100);
            if (_happinessLabel == null) return;
            _happinessLabel.text = $"{_happiness}%";
        }

        public void SetStaffCount(int count)
        {
            _staffCount = Mathf.Max(0, count);
            if (_staffLabel == null) return;
            _staffLabel.text = _staffCount.ToString();
        }

        public void SetWarehouseFill(int rawPercent, int shippingPercent)
        {
            _rawWarehousePercent = Mathf.Clamp(rawPercent, 0, 100);
            _shippingWarehousePercent = Mathf.Clamp(shippingPercent, 0, 100);
            if (_warehouseLabel == null) return;
            _warehouseLabel.text = $"HM {_rawWarehousePercent}% · SV {_shippingWarehousePercent}%";
        }
    }
}
