using System;
using System.Globalization;
using FactoryTycoon.Core;
using FactoryTycoon.Grid;
using UnityEngine;
using UnityEngine.UIElements;

namespace FactoryTycoon.UI
{
    /// <summary>
    /// Controls the Gameplay Top HUD (date, speed controls, KPI strip) and Bottom Build Drawer.
    /// Synchronizes live with TimeController and GridSystemView, and blocks 3D grid clicks while hovering UI.
    /// </summary>
    public sealed class GameplayHudController : MonoBehaviour
    {
        private static readonly CultureInfo TrCulture = new CultureInfo("tr-TR");
        private static readonly string[] DayShortNames = { "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz" };

        [SerializeField] private UIDocument _uiDocument;
        [SerializeField] private TimeController _timeController;
        [SerializeField] private GridSystemView _gridSystemView;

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

        private readonly (GameSpeed Speed, Button Btn)[] _speedButtons = new (GameSpeed, Button)[7];
        private readonly Button[] _buildCards = new Button[4];

        private int _pointerHoverDepth;
        private bool _isBound;

        private void Awake()
        {
            if (_uiDocument == null) _uiDocument = GetComponent<UIDocument>();
            if (_timeController == null) _timeController = FindAnyObjectByType<TimeController>();
            if (_gridSystemView == null) _gridSystemView = FindAnyObjectByType<GridSystemView>();
        }

        private void OnEnable()
        {
            BindUi();
            SubscribeSystems();
            RefreshAll();
        }

        private void OnDisable()
        {
            UnsubscribeSystems();
            _pointerHoverDepth = 0;
        }

        private void BindUi()
        {
            if (_uiDocument == null)
            {
                return;
            }

            Root = _uiDocument.rootVisualElement;
            if (Root == null)
            {
                return;
            }

            _dateMainLabel = Root.Q<Label>("DateMainLabel");
            _dateSubLabel = Root.Q<Label>("DateSubLabel");
            _cashLabel = Root.Q<Label>("CashValueLabel");
            _prestigeLabel = Root.Q<Label>("PrestigeValueLabel");
            _happinessLabel = Root.Q<Label>("HappinessValueLabel");
            _staffLabel = Root.Q<Label>("StaffValueLabel");
            _warehouseLabel = Root.Q<Label>("WarehouseValueLabel");

            _buildToggleBtn = Root.Q<Button>("BtnBuildToggle");
            _buildDrawer = Root.Q<VisualElement>("BuildDrawer");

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
                if (btn != null && !_isBound)
                {
                    btn.clicked += () =>
                    {
                        OnUiClickSfx?.Invoke();
                        _timeController?.SetSpeed(speed);
                    };
                }
            }

            if (_buildToggleBtn != null && !_isBound)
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

            for (int i = 0; i < _buildCards.Length; i++)
            {
                int index = i;
                var card = Root.Q<Button>($"BtnBuild{i}");
                _buildCards[i] = card;
                if (card != null && !_isBound)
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

            if (!_isBound)
            {
                RegisterHoverBlocking(Root.Q<VisualElement>("CalendarPanel"));
                RegisterHoverBlocking(Root.Q<VisualElement>("KpiPanel"));
                RegisterHoverBlocking(_buildToggleBtn);
                RegisterHoverBlocking(_buildDrawer);
            }

            _isBound = true;
            PopulateBuildingCardLabels();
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
            }

            SetCash(150000);
            SetPrestige(0);
            SetHappiness(80);
            SetStaffCount(1);
            SetWarehouseFill(0, 0);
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
            if (_cashLabel == null) return;
            _cashLabel.text = $"{amount.ToString("N0", TrCulture)} $";
            _cashLabel.EnableInClassList("kpi-value--cash", amount >= 0);
            _cashLabel.EnableInClassList("kpi-value--cash-negative", amount < 0);
        }

        public void SetPrestige(int prestige)
        {
            if (_prestigeLabel == null) return;
            _prestigeLabel.text = Mathf.Clamp(prestige, 0, 100).ToString();
        }

        public void SetHappiness(int percent)
        {
            if (_happinessLabel == null) return;
            _happinessLabel.text = $"{Mathf.Clamp(percent, 0, 100)}%";
        }

        public void SetStaffCount(int count)
        {
            if (_staffLabel == null) return;
            _staffLabel.text = Mathf.Max(0, count).ToString();
        }

        public void SetWarehouseFill(int rawPercent, int shippingPercent)
        {
            if (_warehouseLabel == null) return;
            _warehouseLabel.text = $"HM {Mathf.Clamp(rawPercent, 0, 100)}% · SV {Mathf.Clamp(shippingPercent, 0, 100)}%";
        }
    }
}
