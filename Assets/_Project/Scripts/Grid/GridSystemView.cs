using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Renders the buildable industrial parcel, toggles grid lines exclusively in Build Mode,
    /// and handles mouse-raycast building placement with 90-degree rotation.
    /// Controls (Sandbox / Phase 1): B = toggle Build Mode, 1-4 = select starter building,
    /// R = rotate 90°, Left Click = place, Esc = exit Build Mode.
    /// </summary>
    public sealed class GridSystemView : MonoBehaviour
    {
        [Header("Grid Settings")]
        [SerializeField, Min(1f)] private float _cellSize = 4f;
        [SerializeField, Min(1)] private int _starterWidth = 4;
        [SerializeField, Min(1)] private int _starterDepth = 4;
        [SerializeField, Range(0.2f, 2.5f)] private float _buildingMargin = 1.1f;

        [Header("Palette Materials")]
        [SerializeField] private Material _concreteMaterial;
        [SerializeField] private Material _safetyYellowMaterial;
        [SerializeField] private Material _validGhostMaterial;
        [SerializeField] private Material _invalidGhostMaterial;

        [Header("Starter Buildings")]
        [SerializeField] private BuildingDefinition[] _availableBuildings;

        private FactoryGrid _grid;
        private readonly Dictionary<string, GameObject> _buildingVisuals = new Dictionary<string, GameObject>();
        private Func<bool> _isPointerOverUi;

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

        public event Action<bool> OnBuildModeChanged;
        public event Action<int> OnSelectedBuildingChanged;

        public FactoryGrid Grid => _grid;
        public bool IsBuildMode => _isBuildMode;
        public int SelectedBuildingIndex => _selectedBuildingIndex;
        public BuildingDefinition[] AvailableBuildings => _availableBuildings;
        public float CellSize => _cellSize;

        public void SetPointerOverUiCheck(Func<bool> check)
        {
            _isPointerOverUi = check;
        }

        private void Awake()
        {
            _grid = new FactoryGrid(_starterWidth, _starterDepth);
            _grid.OnBuildingPlaced += HandleBuildingPlaced;
            _grid.OnBuildingRemoved += HandleBuildingRemoved;

            EnsureHierarchyRoots();
            RebuildGroundAndOverlay();
            CreateGhostVisual();
            SetBuildMode(false);
        }

        private void OnDestroy()
        {
            if (_grid != null)
            {
                _grid.OnBuildingPlaced -= HandleBuildingPlaced;
                _grid.OnBuildingRemoved -= HandleBuildingRemoved;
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

            if (keyboard.bKey.wasPressedThisFrame)
            {
                SetBuildMode(!_isBuildMode);
            }

            if (HandleSelectionHotkeys(keyboard) && !_isBuildMode)
            {
                SetBuildMode(true);
            }

            if (!_isBuildMode)
            {
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                SetBuildMode(false);
                return;
            }

            if (keyboard.rKey.wasPressedThisFrame)
            {
                _currentRotation = BuildingFootprint.RotateClockwise(_currentRotation);
            }

            UpdateHoverAndGhost(mouse);

            if ((keyboard.xKey.wasPressedThisFrame || keyboard.deleteKey.wasPressedThisFrame) && _hasHover)
            {
                TryRemoveAtHovered();
            }

            if (mouse.leftButton.wasPressedThisFrame && _hasHover && !IsPointerBlockedByUi())
            {
                TryPlaceSelected();
            }
        }

        private bool IsPointerBlockedByUi() => _isPointerOverUi != null && _isPointerOverUi();

        public void SetBuildMode(bool active)
        {
            _isBuildMode = active;
            if (_gridOverlayRoot != null)
            {
                _gridOverlayRoot.gameObject.SetActive(active);
            }

            if (_ghostVisual != null)
            {
                _ghostVisual.SetActive(active && GetSelectedBuilding() != null && _hasHover);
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

        private BuildingDefinition GetSelectedBuilding()
        {
            if (_availableBuildings == null || _availableBuildings.Length == 0)
            {
                return null;
            }

            return _availableBuildings[Mathf.Clamp(_selectedBuildingIndex, 0, _availableBuildings.Length - 1)];
        }

        private bool HandleSelectionHotkeys(Keyboard keyboard)
        {
            if (keyboard.digit1Key.wasPressedThisFrame) { SelectBuilding(0); return true; }
            if (keyboard.digit2Key.wasPressedThisFrame) { SelectBuilding(1); return true; }
            if (keyboard.digit3Key.wasPressedThisFrame) { SelectBuilding(2); return true; }
            if (keyboard.digit4Key.wasPressedThisFrame) { SelectBuilding(3); return true; }
            return false;
        }

        private void TryRemoveAtHovered()
        {
            foreach (var kvp in _grid.Buildings)
            {
                foreach (var cell in kvp.Value.GetOccupiedCells())
                {
                    if (cell == _hoveredCoord)
                    {
                        _grid.TryRemove(kvp.Key, out _);
                        return;
                    }
                }
            }
        }

        private void UpdateHoverAndGhost(Mouse mouse)
        {
            var cam = UnityEngine.Camera.main;
            var def = GetSelectedBuilding();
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

            bool valid = _grid.CanPlace(_hoveredCoord, def.Footprint, _currentRotation);
            if (_ghostRenderer != null)
            {
                _ghostRenderer.sharedMaterial = valid ? _validGhostMaterial : _invalidGhostMaterial;
            }
        }

        private void TryPlaceSelected()
        {
            var def = GetSelectedBuilding();
            if (def == null)
            {
                return;
            }

            _grid.TryPlace(def.Id, _hoveredCoord, def.Footprint, _currentRotation, out _);
        }

        private void HandleBuildingPlaced(PlacedBuilding placed)
        {
            var def = FindDefinition(placed.DefinitionId);
            float height = def != null ? def.PlaceholderHeight : 3.5f;
            Material mat = def != null && def.PlaceholderMaterial != null ? def.PlaceholderMaterial : _concreteMaterial;

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = $"{placed.DefinitionId}_{placed.InstanceId}";
            go.transform.SetParent(_buildingsRoot, false);

            Vector3 center = GridToWorldCenter(placed.Origin, placed.RotatedFootprint);
            float visualMargin = Mathf.Min(_buildingMargin, _cellSize * 0.6f);
            go.transform.position = center + new Vector3(0f, height * 0.5f, 0f);
            go.transform.localScale = new Vector3(
                placed.RotatedFootprint.Width * _cellSize - visualMargin,
                height,
                placed.RotatedFootprint.Depth * _cellSize - visualMargin);

            if (go.TryGetComponent<Renderer>(out var rend) && mat != null)
            {
                rend.sharedMaterial = mat;
            }

            _buildingVisuals[placed.InstanceId] = go;
        }

        private void HandleBuildingRemoved(PlacedBuilding removed)
        {
            if (_buildingVisuals.TryGetValue(removed.InstanceId, out var go))
            {
                Destroy(go);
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
            float totalW = _starterWidth * _cellSize;
            float totalD = _starterDepth * _cellSize;

            // Industrial concrete slab
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "ConcreteParcel_4x4";
            slab.transform.SetParent(_groundRoot, false);
            slab.transform.position = transform.position + new Vector3(totalW * 0.5f, -0.15f, totalD * 0.5f);
            slab.transform.localScale = new Vector3(totalW, 0.3f, totalD);
            if (slab.TryGetComponent<Renderer>(out var slabRend) && _concreteMaterial != null)
            {
                slabRend.sharedMaterial = _concreteMaterial;
            }

            // Yellow safety outer frame matching ArtStyle reference
            const float borderThickness = 0.35f;
            CreateBorderStrip("Border_South", new Vector3(totalW * 0.5f, 0.01f, -borderThickness * 0.5f), new Vector3(totalW + borderThickness * 2f, 0.04f, borderThickness), _groundRoot, _safetyYellowMaterial);
            CreateBorderStrip("Border_North", new Vector3(totalW * 0.5f, 0.01f, totalD + borderThickness * 0.5f), new Vector3(totalW + borderThickness * 2f, 0.04f, borderThickness), _groundRoot, _safetyYellowMaterial);
            CreateBorderStrip("Border_West", new Vector3(-borderThickness * 0.5f, 0.01f, totalD * 0.5f), new Vector3(borderThickness, 0.04f, totalD), _groundRoot, _safetyYellowMaterial);
            CreateBorderStrip("Border_East", new Vector3(totalW + borderThickness * 0.5f, 0.01f, totalD * 0.5f), new Vector3(borderThickness, 0.04f, totalD), _groundRoot, _safetyYellowMaterial);

            // Grid lines (shown ONLY in Build Mode)
            const float lineWidth = 0.08f;
            for (int x = 0; x <= _starterWidth; x++)
            {
                CreateBorderStrip(
                    $"GridLine_X_{x}",
                    new Vector3(x * _cellSize, 0.025f, totalD * 0.5f),
                    new Vector3(lineWidth, 0.02f, totalD),
                    _gridOverlayRoot,
                    _safetyYellowMaterial);
            }

            for (int z = 0; z <= _starterDepth; z++)
            {
                CreateBorderStrip(
                    $"GridLine_Z_{z}",
                    new Vector3(totalW * 0.5f, 0.025f, z * _cellSize),
                    new Vector3(totalW, 0.02f, lineWidth),
                    _gridOverlayRoot,
                    _safetyYellowMaterial);
            }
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
