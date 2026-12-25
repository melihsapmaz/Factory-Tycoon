using System;
using System.Collections;
using System.Collections.Generic;
using FactoryTycoon.Core;
using FactoryTycoon.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Renders the buildable industrial parcel, 7-stage procedural building construction,
    /// Build Mode grid lines, 4x4 starter soft-lock protection, pre-opening free relocation,
    /// and click-to-inspect selection.
    /// Controls: B = Build Mode, 1-4 = Select building, R = Rotate 90°, Left Click = Place/Inspect,
    /// M = Move (free before opening), X / Del = Remove (refunded before opening), Esc = Cancel/Exit.
    /// </summary>
    public sealed class GridSystemView : MonoBehaviour
    {
        [Header("Grid Settings")]
        [SerializeField, Min(1f)] private float _cellSize = 4f;
        [SerializeField, Min(1)] private int _starterWidth = 7;
        [SerializeField, Min(1)] private int _starterDepth = 7;
        [SerializeField, Range(0.2f, 2.5f)] private float _buildingMargin = 1.1f;

        [Header("System References")]
        [SerializeField] private TimeController _timeController;

        [Header("Palette Materials")]
        [SerializeField] private Material _concreteMaterial;
        [SerializeField] private Material _safetyYellowMaterial;
        [SerializeField] private Material _anthraciteMaterial;
        [SerializeField] private Material _skylightMaterial;
        [SerializeField] private Material _accentOrangeMaterial;
        [SerializeField] private Material _foliageGreenMaterial;
        [SerializeField] private Material _validGhostMaterial;
        [SerializeField] private Material _invalidGhostMaterial;

        [Header("Starter Buildings")]
        [SerializeField] private BuildingDefinition[] _availableBuildings;

        private FactoryGrid _grid;
        private BuildingConstructionTracker _construction;
        private CompanyFinances _finances;
        private readonly Dictionary<string, BuildingConstructionVisual> _buildingVisuals = new Dictionary<string, BuildingConstructionVisual>();
        private Func<bool> _isPointerOverUi;
        private Func<bool> _isKeyboardBlockedByUi;
        private Func<BuildingDefinition, string> _externalPlacementGate;
        private Material _runtimeSkylightMat;
        private Material _runtimeConcreteMat;
        private Material _runtimeSubtleGridMat;

        private Transform _groundRoot;
        private Transform _gridOverlayRoot;
        private Transform _buildingsRoot;
        private GameObject _ghostVisual;
        private Renderer _ghostRenderer;

        private bool _isBuildMode;
        private int _selectedBuildingIndex;
        private BuildingRotation _currentRotation = BuildingRotation.Deg0;
        private GridCoord _hoveredCoord;
        private bool _hasHover;

        // Free relocation state (allowed while SimulationClock.TotalTicks == 0)
        private PlacedBuilding _movingBuilding;
        private string _inspectedInstanceId;
        private string _lastClickedInstanceId;
        private float _lastClickTime;

        public event Action<bool> OnBuildModeChanged;
        public event Action<int> OnSelectedBuildingChanged;
        public event Action<PlacedBuilding, BuildingDefinition, ConstructionRecord> OnBuildingInspected;
        public event Action<string> OnPlacementFeedback;
        public event Action<Rect, bool> OnParcelUnlocked;

        public FactoryGrid Grid => _grid ??= new FactoryGrid(_starterWidth, _starterDepth);
        public BuildingConstructionTracker Construction => _construction ??= new BuildingConstructionTracker();
        public CompanyFinances Finances => _finances ??= new CompanyFinances(CompanyFinances.DefaultStartingCash);
        public bool IsBuildMode => _isBuildMode;
        public bool IsRelocating => _movingBuilding != null;
        public bool IsFreeSetupPhase => _timeController == null || _timeController.Clock.TotalTicks == 0;
        public int SelectedBuildingIndex => _selectedBuildingIndex;
        public BuildingDefinition[] AvailableBuildings => _availableBuildings;
        public float CellSize => _cellSize;

        public void SetPointerOverUiCheck(Func<bool> check)
        {
            _isPointerOverUi = check;
        }

        public void SetKeyboardBlockedByUiCheck(Func<bool> check)
        {
            _isKeyboardBlockedByUi = check;
        }

        public void SetExternalPlacementGate(Func<BuildingDefinition, string> gate)
        {
            _externalPlacementGate = gate;
        }

        public void BindExternalFinances(CompanyFinances externalFinances)
        {
            if (externalFinances != null)
            {
                _finances = externalFinances;
            }
        }

        public bool HasCompletedBuilding(string definitionId)
        {
            var tracker = Construction;
            foreach (var rec in tracker.Records.Values)
            {
                if (rec.DefinitionId == definitionId && rec.IsCompleted)
                {
                    return true;
                }
            }
            return false;
        }

        public int CountCompletedBuildings(string definitionId)
        {
            var tracker = Construction;
            int count = 0;
            foreach (var rec in tracker.Records.Values)
            {
                if (rec.DefinitionId == definitionId && rec.IsCompleted)
                {
                    count++;
                }
            }
            return count;
        }

        public List<string> GetCompletedBuildingInstanceIds(string definitionId)
        {
            var ids = new List<string>();
            var tracker = Construction;
            foreach (var rec in tracker.Records.Values)
            {
                if (rec.DefinitionId == definitionId && rec.IsCompleted)
                {
                    ids.Add(rec.InstanceId);
                }
            }
            return ids;
        }

        public int CalculateTotalBuildingResaleValue(double resaleFactor)
        {
            double sum = 0.0;
            foreach (var placed in Grid.Buildings.Values)
            {
                var def = FindDefinition(placed.DefinitionId);
                if (def != null)
                {
                    sum += def.Cost * resaleFactor;
                }
            }
            return (int)Math.Round(sum);
        }

        public bool ToggleRoofCutaway(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId) || !_buildingVisuals.TryGetValue(instanceId, out var vis)) return false;
            if (!vis.SupportsRoofCutaway) return false;
            vis.SetRoofOpen(!vis.IsRoofOpen);
            return vis.IsRoofOpen;
        }

        public bool IsBuildingRoofOpen(string instanceId)
        {
            return !string.IsNullOrEmpty(instanceId) && _buildingVisuals.TryGetValue(instanceId, out var vis) && vis.IsRoofOpen;
        }

        public bool TryGetProductionSmokePosition(string instanceId, out Vector3 worldPos)
        {
            if (!string.IsNullOrEmpty(instanceId) && _buildingVisuals.TryGetValue(instanceId, out var vis) && vis != null)
            {
                worldPos = vis.GetSmokeEmitWorldPosition();
                return true;
            }
            worldPos = Vector3.zero;
            return false;
        }

        public void SetBuildingVisualLevel(string instanceId, int level)
        {
            if (!string.IsNullOrEmpty(instanceId) && _buildingVisuals.TryGetValue(instanceId, out var vis))
            {
                vis.SetBuildingLevel(level);
            }
        }

        public void SetWindowNightGlow(float glow01)
        {
            if (_runtimeSkylightMat == null) return;
            IndustrialTextureFactory.SetEmission(
                _runtimeSkylightMat,
                new Color(1.0f, 0.78f, 0.44f) * (Mathf.Clamp01(glow01) * 0.92f));
        }

        public void SyncBuildingStatusBeacons(bool isStrikeActive, bool isProductionRunning, bool isRawDepleted, bool hasContractReadyToDeliver)
        {
            foreach (var kvp in _buildingVisuals)
            {
                var vis = kvp.Value;
                if (vis == null) continue;
                if (_construction.TryGetRecord(kvp.Key, out var rec) && !rec.IsCompleted)
                {
                    vis.SetConstructionProgress(rec.Progress01, false);
                    continue;
                }

                BuildingStatusBeaconState state = BuildingStatusBeaconState.None;
                if (vis.DefinitionId == "production")
                {
                    if (isStrikeActive) state = BuildingStatusBeaconState.StrikeAlert;
                    else if (isRawDepleted) state = BuildingStatusBeaconState.MissingRawMaterials;
                    else if (isProductionRunning) state = BuildingStatusBeaconState.ProductionRunning;
                }
                else if (vis.DefinitionId == "raw_warehouse" && isRawDepleted)
                {
                    state = BuildingStatusBeaconState.MissingRawMaterials;
                }
                else if (vis.DefinitionId == "shipping_warehouse" && hasContractReadyToDeliver)
                {
                    state = BuildingStatusBeaconState.ReadyToDeliver;
                }

                vis.SetStatusBeacon(state);
            }
        }

        public void SyncProductionInteriorMachines(int totalMachines, int activeStaffedMachines)
        {
            int remMachines = Mathf.Max(0, totalMachines);
            int remStaffed = Mathf.Max(0, activeStaffedMachines);
            foreach (var kvp in _buildingVisuals)
            {
                var vis = kvp.Value;
                if (vis == null || vis.DefinitionId != "production") continue;
                int assignM = Mathf.Min(10, remMachines);
                int assignS = Mathf.Min(assignM, remStaffed);
                vis.SyncInteriorMachines(assignM, assignS);
                remMachines -= assignM;
                remStaffed -= assignS;
            }
        }

        public Vector3 UnlockIndependentFactoryPlot(GridCoord origin, int width, int depth, bool animate = true)
        {
            int added = Grid.UnlockParcel(origin, width, depth);
            if (added > 0)
            {
                BuildParcelVisuals(origin, width, depth, animate);
            }
            return GridToWorldCenter(origin, new BuildingFootprint(width, depth));
        }

        public void RestoreBuildingsFromSave(List<SavedBuildingRecord> savedBuildings, List<SavedFactorySite> savedFactories = null)
        {
            ClearInspection();
            var existingIds = new List<string>(Grid.Buildings.Keys);
            for (int i = 0; i < existingIds.Count; i++)
            {
                Grid.TryRemove(existingIds[i], out _);
            }

            if (savedFactories != null)
            {
                for (int i = 1; i < savedFactories.Count; i++)
                {
                    var f = savedFactories[i];
                    int pw = f.PlotWidth > 0 ? f.PlotWidth : 4;
                    int pd = f.PlotDepth > 0 ? f.PlotDepth : 4;
                    UnlockIndependentFactoryPlot(new GridCoord(f.PlotOriginX, f.PlotOriginZ), pw, pd, animate: false);
                }
            }

            if (savedBuildings == null) return;
            for (int i = 0; i < savedBuildings.Count; i++)
            {
                var b = savedBuildings[i];
                var def = FindDefinition(b.DefinitionId);
                if (def == null) continue;
                var rot = (BuildingRotation)b.RotationDeg;
                var origin = new GridCoord(b.OriginX, b.OriginZ);
                if (Grid.TryPlace(def.Id, origin, def.Footprint, rot, out var placed) && b.IsCompleted)
                {
                    if (Construction.Records.TryGetValue(placed.InstanceId, out var rec))
                    {
                        for (int t = 0; t < rec.TotalTicksRequired + 2 && !rec.IsCompleted; t++)
                        {
                            Construction.AdvanceTick();
                        }
                    }
                }
            }
        }

        private void Awake()
        {
            if (!_timeController) _timeController = FindAnyObjectByType<TimeController>();

            _ = Grid;
            _ = Construction;
            _ = Finances;

            _grid.OnBuildingPlaced += HandleBuildingPlaced;
            _grid.OnBuildingRemoved += HandleBuildingRemoved;

            _construction.OnStageChanged += HandleConstructionStageChanged;
            _construction.OnCompleted += HandleConstructionCompleted;
            _construction.OnTickProgressed += HandleConstructionTickProgressed;

            EnsureHierarchyRoots();
            RebuildGroundAndOverlay();
            CreateGhostVisual();
            SetBuildMode(false);
        }

        private void OnEnable()
        {
            if (_timeController != null)
            {
                _timeController.Clock.OnSimulationTick += HandleSimulationTick;
            }
        }

        private void OnDisable()
        {
            if (_timeController != null)
            {
                _timeController.Clock.OnSimulationTick -= HandleSimulationTick;
            }
        }

        private void OnDestroy()
        {
            if (_grid != null)
            {
                _grid.OnBuildingPlaced -= HandleBuildingPlaced;
                _grid.OnBuildingRemoved -= HandleBuildingRemoved;
            }

            if (_construction != null)
            {
                _construction.OnStageChanged -= HandleConstructionStageChanged;
                _construction.OnCompleted -= HandleConstructionCompleted;
                _construction.OnTickProgressed -= HandleConstructionTickProgressed;
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null)
            {
                return;
            }

            if (_isKeyboardBlockedByUi != null && _isKeyboardBlockedByUi())
            {
                return;
            }

            if (keyboard.bKey.wasPressedThisFrame)
            {
                if (IsRelocating) CancelRelocation();
                SetBuildMode(!_isBuildMode);
            }

            if (HandleSelectionHotkeys(keyboard))
            {
                if (IsRelocating) CancelRelocation();
                if (!_isBuildMode) SetBuildMode(true);
            }

            if (!_isBuildMode && !IsRelocating)
            {
                if (keyboard.mKey.wasPressedThisFrame && _inspectedInstanceId != null)
                {
                    TryStartRelocation(_inspectedInstanceId);
                    return;
                }

                if (mouse.leftButton.wasPressedThisFrame && !IsPointerBlockedByUi())
                {
                    TryInspectBuildingUnderMouse(mouse);
                }
                return;
            }

            if (keyboard.rKey.wasPressedThisFrame)
            {
                _currentRotation = BuildingFootprint.RotateClockwise(_currentRotation);
            }

            UpdateHoverAndGhost(mouse);

            if (!IsRelocating && (keyboard.xKey.wasPressedThisFrame || keyboard.deleteKey.wasPressedThisFrame) && _hasHover)
            {
                TryRemoveAtHovered();
            }

            if (!IsRelocating && keyboard.mKey.wasPressedThisFrame && _hasHover)
            {
                var hoveredBuilding = FindBuildingAt(_hoveredCoord);
                if (hoveredBuilding != null)
                {
                    TryStartRelocation(hoveredBuilding.InstanceId);
                    return;
                }
            }

            if (mouse.leftButton.wasPressedThisFrame && _hasHover && !IsPointerBlockedByUi())
            {
                if (IsRelocating)
                {
                    TryCompleteRelocation();
                }
                else
                {
                    TryPlaceSelected();
                }
            }
        }

        public void SetBuildMode(bool active)
        {
            _isBuildMode = active;
            if (active)
            {
                ClearInspection();
            }

            if (_gridOverlayRoot != null)
            {
                _gridOverlayRoot.gameObject.SetActive(active || IsRelocating);
            }

            if (_ghostVisual != null)
            {
                _ghostVisual.SetActive((active || IsRelocating) && GetActiveGhostDefinition() != null && _hasHover);
            }

            OnBuildModeChanged?.Invoke(_isBuildMode);
        }

        public void SelectBuilding(int index)
        {
            if (_availableBuildings == null || _availableBuildings.Length == 0)
            {
                return;
            }

            _selectedBuildingIndex = Mathf.Clamp(index, 0, _availableBuildings.Length - 1);
            if (_ghostVisual != null)
            {
                _ghostVisual.SetActive(_isBuildMode && GetSelectedBuilding() != null && _hasHover);
            }

            OnSelectedBuildingChanged?.Invoke(_selectedBuildingIndex);
        }

        public bool TryStartRelocation(string instanceId)
        {
            if (!IsFreeSetupPhase)
            {
                OnPlacementFeedback?.Invoke(Loc.Bi("Zaman başladıktan sonra ücretsiz taşıma kapalıdır.", "Free relocation is disabled once time has started."));
                return false;
            }

            if (!_grid.Buildings.TryGetValue(instanceId, out var existing))
            {
                return false;
            }

            _movingBuilding = existing;
            _currentRotation = existing.Rotation;

            if (_buildingVisuals.TryGetValue(instanceId, out var vis))
            {
                vis.gameObject.SetActive(false);
            }

            if (_gridOverlayRoot != null)
            {
                _gridOverlayRoot.gameObject.SetActive(true);
            }

            OnPlacementFeedback?.Invoke(Loc.Bi(
                "Taşıma modu: Yeni konuma sol tıkla (R: Döndür, Esc: İptal)",
                "Move mode: Left-click new spot (R: Rotate, Esc: Cancel)"));
            return true;
        }

        public void CancelRelocation()
        {
            if (_movingBuilding == null)
            {
                return;
            }

            if (_buildingVisuals.TryGetValue(_movingBuilding.InstanceId, out var vis))
            {
                vis.gameObject.SetActive(true);
            }

            _movingBuilding = null;
            if (_gridOverlayRoot != null)
            {
                _gridOverlayRoot.gameObject.SetActive(_isBuildMode);
            }

            if (_ghostVisual != null && !_isBuildMode)
            {
                _ghostVisual.SetActive(false);
            }
        }

        public void ClearInspection()
        {
            if (_inspectedInstanceId == null)
            {
                return;
            }

            _inspectedInstanceId = null;
            OnBuildingInspected?.Invoke(null, null, null);
        }

        public Vector3 GridToWorldCenter(GridCoord origin, BuildingFootprint rotatedFootprint)
        {
            float x = (origin.X + rotatedFootprint.Width * 0.5f) * _cellSize;
            float z = (origin.Z + rotatedFootprint.Depth * 0.5f) * _cellSize;
            return transform.position + new Vector3(x, 0f, z);
        }

        public GridCoord WorldToGrid(Vector3 worldPos)
        {
            Vector3 local = worldPos - transform.position;
            int x = Mathf.FloorToInt(local.x / _cellSize);
            int z = Mathf.FloorToInt(local.z / _cellSize);
            return new GridCoord(x, z);
        }

        private bool IsPointerBlockedByUi() => _isPointerOverUi != null && _isPointerOverUi();

        private BuildingDefinition GetSelectedBuilding()
        {
            if (_availableBuildings == null || _availableBuildings.Length == 0)
            {
                return null;
            }

            return _availableBuildings[Mathf.Clamp(_selectedBuildingIndex, 0, _availableBuildings.Length - 1)];
        }

        private BuildingDefinition GetActiveGhostDefinition()
        {
            return _movingBuilding != null
                ? FindDefinition(_movingBuilding.DefinitionId)
                : GetSelectedBuilding();
        }

        private bool HandleSelectionHotkeys(Keyboard keyboard)
        {
            if (keyboard.digit1Key.wasPressedThisFrame) { SelectBuilding(0); return true; }
            if (keyboard.digit2Key.wasPressedThisFrame) { SelectBuilding(1); return true; }
            if (keyboard.digit3Key.wasPressedThisFrame) { SelectBuilding(2); return true; }
            if (keyboard.digit4Key.wasPressedThisFrame) { SelectBuilding(3); return true; }
            if (keyboard.digit5Key.wasPressedThisFrame) { SelectBuilding(4); return true; }
            if (keyboard.digit6Key.wasPressedThisFrame) { SelectBuilding(5); return true; }
            if (keyboard.digit7Key.wasPressedThisFrame) { SelectBuilding(6); return true; }
            if (keyboard.digit8Key.wasPressedThisFrame) { SelectBuilding(7); return true; }
            if (keyboard.digit9Key.wasPressedThisFrame) { SelectBuilding(8); return true; }
            if (keyboard.digit0Key.wasPressedThisFrame) { SelectBuilding(9); return true; }
            if (keyboard.minusKey.wasPressedThisFrame) { SelectBuilding(10); return true; }
            return false;
        }

        private void UpdateHoverAndGhost(Mouse mouse)
        {
            var cam = UnityEngine.Camera.main;
            var def = GetActiveGhostDefinition();
            if (cam == null || def == null || _ghostVisual == null)
            {
                _hasHover = false;
                return;
            }

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var groundPlane = new Plane(Vector3.up, transform.position);
            if (!groundPlane.Raycast(ray, out float enter))
            {
                _hasHover = false;
                _ghostVisual.SetActive(false);
                return;
            }

            Vector3 hitPoint = ray.GetPoint(enter);
            _hoveredCoord = WorldToGrid(hitPoint);
            _hasHover = true;

            var rotated = def.Footprint.GetRotated(_currentRotation);
            Vector3 center = GridToWorldCenter(_hoveredCoord, rotated);
            const float ghostPadding = 0.08f;
            float h = def.PlaceholderHeight + ghostPadding;
            float visualMargin = Mathf.Min(_buildingMargin, _cellSize * 0.6f);

            _ghostVisual.SetActive(true);
            _ghostVisual.transform.position = center + new Vector3(0f, h * 0.5f + 0.02f, 0f);
            _ghostVisual.transform.localScale = new Vector3(
                rotated.Width * _cellSize - visualMargin + ghostPadding,
                h,
                rotated.Depth * _cellSize - visualMargin + ghostPadding);

            bool valid = ValidatePlacement(def, _hoveredCoord, _currentRotation, out _);
            if (_ghostRenderer != null)
            {
                _ghostRenderer.sharedMaterial = valid ? _validGhostMaterial : _invalidGhostMaterial;
            }
        }

        private bool ValidatePlacement(BuildingDefinition def, GridCoord origin, BuildingRotation rotation, out string errorReason)
        {
            errorReason = null;

            if (_movingBuilding != null)
            {
                // Temporarily evaluate relocation ignoring the moving building's own cells
                bool canMove = CanRelocateTo(_movingBuilding, origin, rotation, out errorReason);
                return canMove;
            }

            if (_externalPlacementGate != null)
            {
                string gateError = _externalPlacementGate(def);
                if (!string.IsNullOrEmpty(gateError))
                {
                    errorReason = gateError;
                    return false;
                }
            }

            if (!_grid.CanPlace(origin, def.Footprint, rotation))
            {
                errorReason = Loc.Bi("Alan dolu veya arsa sınırları dışında.", "Space is occupied or outside plot bounds.");
                return false;
            }

            if (!_finances.CanAfford(def.Cost))
            {
                errorReason = Loc.Bi(
                    $"Yetersiz nakit ({Loc.FormatCash(def.Cost)} gerekli).",
                    $"Insufficient funds ({Loc.FormatCash(def.Cost)} required).");
                return false;
            }

            var remainingRequired = GetRemainingRequiredFootprints(excludingDefId: def.Id);
            if (remainingRequired.Count > 0 && !_grid.CanFitAfterPlacement(origin, def.Footprint, rotation, remainingRequired))
            {
                errorReason = Loc.Bi("Bu yerleşim kalan zorunlu binalara yer bırakmıyor!", "This layout leaves no room for the remaining starter buildings!");
                return false;
            }

            return true;
        }

        private bool CanRelocateTo(PlacedBuilding moving, GridCoord targetOrigin, BuildingRotation targetRot, out string errorReason)
        {
            errorReason = null;
            var rotated = moving.BaseFootprint.GetRotated(targetRot);
            var ownCells = new HashSet<GridCoord>(moving.GetOccupiedCells());

            for (int x = 0; x < rotated.Width; x++)
            {
                for (int z = 0; z < rotated.Depth; z++)
                {
                    var cell = new GridCoord(targetOrigin.X + x, targetOrigin.Z + z);
                    if (!_grid.IsCellOwned(cell))
                    {
                        errorReason = Loc.Bi("Arsa sınırları dışında.", "Outside plot boundaries.");
                        return false;
                    }

                    if (_grid.IsCellOccupied(cell) && !ownCells.Contains(cell))
                    {
                        errorReason = Loc.Bi("Hedef alan başka bir bina ile çakışıyor.", "Target area overlaps another building.");
                        return false;
                    }
                }
            }

            return true;
        }

        private List<BuildingFootprint> GetRemainingRequiredFootprints(string excludingDefId)
        {
            var result = new List<BuildingFootprint>();
            if (_availableBuildings == null)
            {
                return result;
            }

            var placedDefIds = new HashSet<string>();
            foreach (var kvp in _grid.Buildings)
            {
                placedDefIds.Add(kvp.Value.DefinitionId);
            }

            if (!string.IsNullOrEmpty(excludingDefId))
            {
                placedDefIds.Add(excludingDefId);
            }

            for (int i = 0; i < _availableBuildings.Length; i++)
            {
                var def = _availableBuildings[i];
                if (def != null && def.IsRequiredStarter && !placedDefIds.Contains(def.Id))
                {
                    result.Add(def.Footprint);
                }
            }

            return result;
        }

        private void TryPlaceSelected()
        {
            var def = GetSelectedBuilding();
            if (def == null)
            {
                return;
            }

            if (!ValidatePlacement(def, _hoveredCoord, _currentRotation, out string errorReason))
            {
                if (!string.IsNullOrEmpty(errorReason))
                {
                    OnPlacementFeedback?.Invoke(errorReason);
                }
                return;
            }

            if (!_finances.TrySpend(def.Cost, $"Build:{def.Id}"))
            {
                OnPlacementFeedback?.Invoke(Loc.Bi("Yetersiz nakit.", "Insufficient funds."));
                return;
            }

            if (!_grid.TryPlace(def.Id, _hoveredCoord, def.Footprint, _currentRotation, out _))
            {
                _finances.Credit(def.Cost, $"Refund:{def.Id}");
            }
        }

        private void TryCompleteRelocation()
        {
            if (_movingBuilding == null)
            {
                return;
            }

            var moving = _movingBuilding;
            var def = FindDefinition(moving.DefinitionId);
            if (!CanRelocateTo(moving, _hoveredCoord, _currentRotation, out string errorReason))
            {
                if (!string.IsNullOrEmpty(errorReason))
                {
                    OnPlacementFeedback?.Invoke(errorReason);
                }
                return;
            }

            // Preserve construction record across move
            _construction.TryGetRecord(moving.InstanceId, out var savedRecord);

            _movingBuilding = null;
            if (_grid.TryMove(moving.InstanceId, _hoveredCoord, _currentRotation))
            {
                if (savedRecord != null && _buildingVisuals.TryGetValue(moving.InstanceId, out var vis))
                {
                    vis.ApplyStage(savedRecord.Stage);
                }

                if (_gridOverlayRoot != null) _gridOverlayRoot.gameObject.SetActive(_isBuildMode);
                if (_ghostVisual != null && !_isBuildMode) _ghostVisual.SetActive(false);

                if (_inspectedInstanceId == moving.InstanceId && _grid.Buildings.TryGetValue(moving.InstanceId, out var updated))
                {
                    OnBuildingInspected?.Invoke(updated, def, savedRecord);
                }
                string locName = def != null ? FactorySessionController.GetBuildingDisplayName(def.Id, def.DisplayName) : Loc.Bi("Bina", "Building");
                OnPlacementFeedback?.Invoke(Loc.Bi($"{locName} ücretsiz taşındı.", $"{locName} moved for free."));
            }
        }

        private void TryRemoveAtHovered()
        {
            var target = FindBuildingAt(_hoveredCoord);
            if (target == null)
            {
                return;
            }

            var def = FindDefinition(target.DefinitionId);
            if (_grid.TryRemove(target.InstanceId, out _))
            {
                _construction.Unregister(target.InstanceId);
                if (IsFreeSetupPhase && def != null)
                {
                    _finances.Credit(def.Cost, $"CancelSetup:{def.Id}");
                    string locName = FactorySessionController.GetBuildingDisplayName(def.Id, def.DisplayName);
                    OnPlacementFeedback?.Invoke(Loc.Bi(
                        $"{locName} kaldırıldı ({Loc.FormatCash(def.Cost)} iade).",
                        $"{locName} removed ({Loc.FormatCash(def.Cost)} refunded)."));
                }

                if (_inspectedInstanceId == target.InstanceId)
                {
                    ClearInspection();
                }
            }
        }

        private void TryInspectBuildingUnderMouse(Mouse mouse)
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null)
            {
                return;
            }

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit, 500f))
            {
                var vis = hit.collider.GetComponentInParent<BuildingConstructionVisual>();
                if (vis != null && _grid.Buildings.TryGetValue(vis.InstanceId, out var placed))
                {
                    float now = Time.unscaledTime;
                    if (vis.SupportsRoofCutaway && _lastClickedInstanceId == placed.InstanceId && (now - _lastClickTime) <= 0.35f)
                    {
                        vis.SetRoofOpen(!vis.IsRoofOpen);
                        OnPlacementFeedback?.Invoke(vis.IsRoofOpen
                            ? Loc.Bi("Çatı açıldı: Üretim binası içi ve makineler görünür.", "Roof opened: Production Hall interior & machines visible.")
                            : Loc.Bi("Çatı kapatıldı.", "Roof closed."));
                        _lastClickedInstanceId = null;
                    }
                    else
                    {
                        _lastClickedInstanceId = placed.InstanceId;
                        _lastClickTime = now;
                    }

                    _inspectedInstanceId = placed.InstanceId;
                    _construction.TryGetRecord(placed.InstanceId, out var rec);
                    OnBuildingInspected?.Invoke(placed, FindDefinition(placed.DefinitionId), rec);
                    return;
                }
            }

            ClearInspection();
        }

        private PlacedBuilding FindBuildingAt(GridCoord coord)
        {
            foreach (var kvp in _grid.Buildings)
            {
                foreach (var cell in kvp.Value.GetOccupiedCells())
                {
                    if (cell == coord)
                    {
                        return kvp.Value;
                    }
                }
            }
            return null;
        }

        private void HandleSimulationTick(CalendarDate date, bool isWorkTick)
        {
            _construction.AdvanceTick();
        }

        private void HandleConstructionStageChanged(ConstructionRecord record)
        {
            if (_buildingVisuals.TryGetValue(record.InstanceId, out var vis))
            {
                vis.ApplyStage(record.Stage);
            }
        }

        private void HandleConstructionCompleted(ConstructionRecord record)
        {
            if (_buildingVisuals.TryGetValue(record.InstanceId, out var vis))
            {
                vis.SetConstructionProgress(1f, true);
            }
            var def = FindDefinition(record.DefinitionId);
            string bName = FactorySessionController.GetBuildingDisplayName(record.DefinitionId, def != null ? def.DisplayName : "Building");
            OnPlacementFeedback?.Invoke(Loc.Bi($"{bName} inşaatı tamamlandı!", $"{bName} construction complete!"));
        }

        private void HandleConstructionTickProgressed()
        {
            foreach (var kvp in _buildingVisuals)
            {
                if (_construction.TryGetRecord(kvp.Key, out var r) && !r.IsCompleted)
                {
                    kvp.Value.SetConstructionProgress(r.Progress01, false);
                }
            }

            if (_inspectedInstanceId != null &&
                _grid.Buildings.TryGetValue(_inspectedInstanceId, out var placed) &&
                _construction.TryGetRecord(_inspectedInstanceId, out var rec))
            {
                OnBuildingInspected?.Invoke(placed, FindDefinition(placed.DefinitionId), rec);
            }
        }

        private void HandleBuildingPlaced(PlacedBuilding placed)
        {
            var def = FindDefinition(placed.DefinitionId);
            float height = def != null ? def.PlaceholderHeight : 3.5f;
            Material rawWallMat = def != null && def.PlaceholderMaterial != null ? def.PlaceholderMaterial : _concreteMaterial;
            Material wallMat = IndustrialTextureFactory.GetTexturedCorrugatedWall(rawWallMat);
            if (_runtimeConcreteMat == null && _concreteMaterial != null)
            {
                _runtimeConcreteMat = IndustrialTextureFactory.GetTexturedConcrete(_concreteMaterial);
            }
            if (_runtimeSkylightMat == null && _skylightMaterial != null && Application.isPlaying)
            {
                _runtimeSkylightMat = IndustrialTextureFactory.CreateEmissiveClone(_skylightMaterial, new Color(0.62f, 0.84f, 0.92f, 1f));
            }
            float visualMargin = Mathf.Min(_buildingMargin, _cellSize * 0.6f);
            float visW = placed.RotatedFootprint.Width * _cellSize - visualMargin;
            float visD = placed.RotatedFootprint.Depth * _cellSize - visualMargin;

            var go = new GameObject($"{placed.DefinitionId}_{placed.InstanceId}");
            go.transform.SetParent(_buildingsRoot, false);
            go.transform.position = GridToWorldCenter(placed.Origin, placed.RotatedFootprint);

            var visual = go.AddComponent<BuildingConstructionVisual>();
            visual.Initialize(
                placed.InstanceId,
                placed.DefinitionId,
                visW,
                visD,
                height,
                wallMat,
                _runtimeConcreteMat != null ? _runtimeConcreteMat : _concreteMaterial,
                _anthraciteMaterial != null ? _anthraciteMaterial : wallMat,
                _safetyYellowMaterial != null ? _safetyYellowMaterial : wallMat,
                _runtimeSkylightMat != null ? _runtimeSkylightMat : (_skylightMaterial != null ? _skylightMaterial : wallMat),
                _accentOrangeMaterial != null ? _accentOrangeMaterial : wallMat,
                _foliageGreenMaterial != null ? _foliageGreenMaterial : _skylightMaterial,
                sourceDefinition: def,
                placedRotationYaw: (float)placed.Rotation);

            _buildingVisuals[placed.InstanceId] = visual;

            // Register for 7-stage construction unless already tracked (e.g. during relocation)
            if (!_construction.TryGetRecord(placed.InstanceId, out var rec))
            {
                int durationDays = def != null ? def.BuildDurationDays : 2;
                rec = _construction.Register(placed.InstanceId, placed.DefinitionId, durationDays);
            }

            visual.ApplyStage(rec.Stage);
            visual.SetConstructionProgress(rec.Progress01, rec.IsCompleted);
        }

        private void HandleBuildingRemoved(PlacedBuilding removed)
        {
            if (_buildingVisuals.TryGetValue(removed.InstanceId, out var vis))
            {
                Destroy(vis.gameObject);
                _buildingVisuals.Remove(removed.InstanceId);
            }
        }

        private BuildingDefinition FindDefinition(string id)
        {
            if (_availableBuildings == null)
            {
                return null;
            }

            for (int i = 0; i < _availableBuildings.Length; i++)
            {
                if (_availableBuildings[i] != null && _availableBuildings[i].Id == id)
                {
                    return _availableBuildings[i];
                }
            }
            return null;
        }

        private void EnsureHierarchyRoots()
        {
            _groundRoot = new GameObject("ParcelGround").transform;
            _groundRoot.SetParent(transform, false);

            _gridOverlayRoot = new GameObject("BuildModeGridOverlay").transform;
            _gridOverlayRoot.SetParent(transform, false);

            _buildingsRoot = new GameObject("PlacedBuildings").transform;
            _buildingsRoot.SetParent(transform, false);
        }

        private void RebuildGroundAndOverlay()
        {
            BuildParcelVisuals(new GridCoord(0, 0), _starterWidth, _starterDepth);
        }

        private void BuildParcelVisuals(GridCoord origin, int width, int depth, bool animate = false)
        {
            float baseX = origin.X * _cellSize;
            float baseZ = origin.Z * _cellSize;
            float totalW = width * _cellSize;
            float totalD = depth * _cellSize;

            var worldRect = new Rect(transform.position.x + baseX, transform.position.z + baseZ, totalW, totalD);
            var envBuilder = FindAnyObjectByType<IndustrialEnvironmentBuilder>();
            if (envBuilder != null)
            {
                envBuilder.ClearReserveParcel(worldRect, animate);
            }
            OnParcelUnlocked?.Invoke(worldRect, animate);

            Vector3 parcelCenterWorld = transform.position + new Vector3(baseX + totalW * 0.5f, 0f, baseZ + totalD * 0.5f);
            var pivotGo = new GameObject($"ParcelHolder_{origin.X}_{origin.Z}_{width}x{depth}");
            pivotGo.transform.SetParent(_groundRoot, false);
            pivotGo.transform.position = parcelCenterWorld;

            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = $"ConcreteParcel_{origin.X}_{origin.Z}_{width}x{depth}";
            slab.transform.SetParent(pivotGo.transform, true);
            slab.transform.position = transform.position + new Vector3(baseX + totalW * 0.5f, -0.15f, baseZ + totalD * 0.5f);
            slab.transform.localScale = new Vector3(totalW, 0.3f, totalD);
            if (slab.TryGetComponent<Renderer>(out var slabRend) && _concreteMaterial != null)
            {
                if (_runtimeConcreteMat == null) _runtimeConcreteMat = IndustrialTextureFactory.GetTexturedConcrete(_concreteMaterial);
                slabRend.sharedMaterial = _runtimeConcreteMat != null ? _runtimeConcreteMat : _concreteMaterial;
            }

            // Clean realistic concrete pad (ZERO permanent solid yellow borders in normal view!)
            // Subtle recessed gray curb framing the concrete pad cleanly against surrounding grass.
            const float curbW = 0.28f;
            Material curbMat = _anthraciteMaterial != null ? _anthraciteMaterial : (_runtimeConcreteMat != null ? _runtimeConcreteMat : _concreteMaterial);
            CreateBorderStrip($"Curb_{origin.X}_{origin.Z}_S", new Vector3(baseX + totalW * 0.5f, -0.02f, baseZ - curbW * 0.5f), new Vector3(totalW + curbW * 2f, 0.08f, curbW), pivotGo.transform, curbMat);
            CreateBorderStrip($"Curb_{origin.X}_{origin.Z}_N", new Vector3(baseX + totalW * 0.5f, -0.02f, baseZ + totalD + curbW * 0.5f), new Vector3(totalW + curbW * 2f, 0.08f, curbW), pivotGo.transform, curbMat);
            CreateBorderStrip($"Curb_{origin.X}_{origin.Z}_W", new Vector3(baseX - curbW * 0.5f, -0.02f, baseZ + totalD * 0.5f), new Vector3(curbW, 0.08f, totalD), pivotGo.transform, curbMat);
            CreateBorderStrip($"Curb_{origin.X}_{origin.Z}_E", new Vector3(baseX + totalW + curbW * 0.5f, -0.02f, baseZ + totalD * 0.5f), new Vector3(curbW, 0.08f, totalD), pivotGo.transform, curbMat);

            // BUILD MODE ONLY (_gridOverlayRoot): Crisp DASHED YELLOW PERIMETER around player-owned parcels!
            BuildDashedYellowPerimeter(origin, baseX, baseZ, totalW, totalD);

            // Subtle interior cell grid lines inside Build Mode so the dashed yellow border clearly defines plot bounds
            if (_runtimeSubtleGridMat == null && _safetyYellowMaterial != null)
            {
                _runtimeSubtleGridMat = new Material(_safetyYellowMaterial);
                _runtimeSubtleGridMat.name = "M_BuildModeInnerGrid";
                if (_runtimeSubtleGridMat.HasProperty("_BaseColor"))
                {
                    _runtimeSubtleGridMat.SetColor("_BaseColor", new Color(0.95f, 0.85f, 0.35f, 0.55f));
                }
            }
            Material innerLineMat = _runtimeSubtleGridMat != null ? _runtimeSubtleGridMat : _safetyYellowMaterial;

            const float lineWidth = 0.06f;
            for (int x = 1; x < width; x++)
            {
                CreateBorderStrip(
                    $"GridLine_{origin.X}_{origin.Z}_X_{x}",
                    new Vector3(baseX + x * _cellSize, 0.022f, baseZ + totalD * 0.5f),
                    new Vector3(lineWidth, 0.015f, totalD),
                    _gridOverlayRoot,
                    innerLineMat);
            }

            for (int z = 1; z < depth; z++)
            {
                CreateBorderStrip(
                    $"GridLine_{origin.X}_{origin.Z}_Z_{z}",
                    new Vector3(baseX + totalW * 0.5f, 0.022f, baseZ + z * _cellSize),
                    new Vector3(totalW, 0.015f, lineWidth),
                    _gridOverlayRoot,
                    innerLineMat);
            }

            if (animate && Application.isPlaying)
            {
                StartCoroutine(AnimateParcelRevealCoroutine(pivotGo.transform, parcelCenterWorld, totalW, totalD));
            }
        }

        /// <summary>
        /// Builds a crisp dashed yellow perimeter around an owned plot under _gridOverlayRoot
        /// so it ONLY appears when the player enters Build Mode (or Move Mode).
        /// </summary>
        private void BuildDashedYellowPerimeter(GridCoord origin, float baseX, float baseZ, float totalW, float totalD)
        {
            const float dashLen = 1.45f;
            const float gapLen = 0.95f;
            const float step = dashLen + gapLen;
            const float thick = 0.32f;
            const float y = 0.036f;

            // South (z = baseZ) and North (z = baseZ + totalD) horizontal dashed runs
            for (float offset = 0.15f; offset < totalW - 0.15f; offset += step)
            {
                float segLen = Mathf.Min(dashLen, totalW - 0.15f - offset);
                if (segLen < 0.35f) break;
                float cx = baseX + offset + segLen * 0.5f;
                CreateBorderStrip($"DashPerim_{origin.X}_{origin.Z}_S_{offset:F1}", new Vector3(cx, y, baseZ - thick * 0.35f), new Vector3(segLen, 0.03f, thick), _gridOverlayRoot, _safetyYellowMaterial);
                CreateBorderStrip($"DashPerim_{origin.X}_{origin.Z}_N_{offset:F1}", new Vector3(cx, y, baseZ + totalD + thick * 0.35f), new Vector3(segLen, 0.03f, thick), _gridOverlayRoot, _safetyYellowMaterial);
            }

            // West (x = baseX) and East (x = baseX + totalW) vertical dashed runs
            for (float offset = 0.15f; offset < totalD - 0.15f; offset += step)
            {
                float segLen = Mathf.Min(dashLen, totalD - 0.15f - offset);
                if (segLen < 0.35f) break;
                float cz = baseZ + offset + segLen * 0.5f;
                CreateBorderStrip($"DashPerim_{origin.X}_{origin.Z}_W_{offset:F1}", new Vector3(baseX - thick * 0.35f, y, cz), new Vector3(thick, 0.03f, segLen), _gridOverlayRoot, _safetyYellowMaterial);
                CreateBorderStrip($"DashPerim_{origin.X}_{origin.Z}_E_{offset:F1}", new Vector3(baseX + totalW + thick * 0.35f, y, cz), new Vector3(thick, 0.03f, segLen), _gridOverlayRoot, _safetyYellowMaterial);
            }
        }

        private IEnumerator AnimateParcelRevealCoroutine(Transform pivot, Vector3 finalPos, float totalW, float totalD)
        {
            if (pivot == null) yield break;

            // Start tucked slightly underground while trees clear out
            pivot.position = finalPos + new Vector3(0f, -0.45f, 0f);
            pivot.localScale = new Vector3(0.01f, 0.2f, 0.01f);

            // Temporary safety orange corner construction markers flashing during site prep
            var markersHolder = new GameObject("ParcelPrepMarkers").transform;
            markersHolder.SetParent(_groundRoot, false);
            markersHolder.position = finalPos;
            var markerTransforms = new Transform[4];
            float hw = totalW * 0.5f - 0.55f;
            float hd = totalD * 0.5f - 0.55f;
            Vector3[] cornerOffsets =
            {
                new Vector3(-hw, 0.35f, -hd),
                new Vector3( hw, 0.35f, -hd),
                new Vector3(-hw, 0.35f,  hd),
                new Vector3( hw, 0.35f,  hd)
            };
            Material markerMat = _accentOrangeMaterial != null ? _accentOrangeMaterial : _safetyYellowMaterial;
            for (int i = 0; i < 4; i++)
            {
                var cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cone.name = $"SitePrepMarker_{i}";
                cone.transform.SetParent(markersHolder, false);
                cone.transform.localPosition = cornerOffsets[i];
                cone.transform.localScale = new Vector3(0.45f, 0.38f, 0.45f);
                if (cone.TryGetComponent<Collider>(out var col)) Destroy(col);
                if (cone.TryGetComponent<Renderer>(out var r) && markerMat != null) r.sharedMaterial = markerMat;
                markerTransforms[i] = cone.transform;
            }

            // Wait briefly for the wooded trees to begin popping out of the way
            float elapsed = 0f;
            const float leadIn = 0.32f;
            while (elapsed < leadIn)
            {
                elapsed += Time.unscaledDeltaTime;
                float pulse = 0.85f + Mathf.Sin(elapsed * 18f) * 0.15f;
                for (int i = 0; i < 4; i++)
                {
                    if (markerTransforms[i] != null)
                        markerTransforms[i].localScale = new Vector3(0.45f * pulse, 0.42f * pulse, 0.45f * pulse);
                }
                yield return null;
            }

            // Smoothly rise & expand the concrete foundation + yellow border with EaseOutBack bounce
            elapsed = 0f;
            const float riseDuration = 0.88f;
            while (elapsed < riseDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / riseDuration);
                float smooth = Mathf.SmoothStep(0f, 1f, t);
                // Subtle EaseOutBack overshoot on horizontal expansion
                float c1 = 1.45f;
                float c3 = c1 + 1f;
                float back = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
                float scaleXZ = Mathf.Lerp(0.18f, 1.0f, Mathf.Clamp(back, 0f, 1.045f));

                if (pivot != null)
                {
                    pivot.position = finalPos + new Vector3(0f, Mathf.Lerp(-0.42f, 0f, smooth), 0f);
                    pivot.localScale = new Vector3(scaleXZ, Mathf.Lerp(0.35f, 1f, smooth), scaleXZ);
                }

                float coneFade = t > 0.72f ? Mathf.InverseLerp(1f, 0.72f, t) : 1f;
                for (int i = 0; i < 4; i++)
                {
                    if (markerTransforms[i] != null)
                        markerTransforms[i].localScale = new Vector3(0.45f, 0.38f, 0.45f) * coneFade;
                }
                yield return null;
            }

            if (pivot != null)
            {
                pivot.position = finalPos;
                pivot.localScale = Vector3.one;
            }

            if (markersHolder != null) Destroy(markersHolder.gameObject);
        }

        private void CreateBorderStrip(string stripName, Vector3 localPos, Vector3 scale, Transform parent, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = stripName;
            go.transform.SetParent(parent, false);
            go.transform.position = transform.position + localPos;
            go.transform.localScale = scale;

            if (go.TryGetComponent<Collider>(out var col))
            {
                Destroy(col);
            }

            if (go.TryGetComponent<Renderer>(out var rend) && mat != null)
            {
                rend.sharedMaterial = mat;
            }
        }

        private void CreateGhostVisual()
        {
            _ghostVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ghostVisual.name = "PlacementGhost";
            _ghostVisual.transform.SetParent(transform, false);

            if (_ghostVisual.TryGetComponent<Collider>(out var col))
            {
                Destroy(col);
            }

            _ghostRenderer = _ghostVisual.GetComponent<Renderer>();
            _ghostVisual.SetActive(false);
        }
    }
}
