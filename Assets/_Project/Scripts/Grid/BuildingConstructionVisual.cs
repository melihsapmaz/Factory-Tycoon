using System.Collections.Generic;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    public enum BuildingStatusBeaconState
    {
        None = 0,
        ConstructionProgress = 1,
        ProductionRunning = 2,
        MissingRawMaterials = 3,
        ReadyToDeliver = 4,
        StrikeAlert = 5
    }

    /// <summary>
    /// Procedural low-poly 7-stage construction visual with distinct architecture per building type,
    /// Production Building Level 1-5 visual evolution, Roof-Cutaway interior view, and floating 3D status badges.
    /// Uses shared URP HEX palette materials (SRP Batcher compatible).
    /// </summary>
    public sealed class BuildingConstructionVisual : MonoBehaviour
    {
        private GameObject _barriersGroup;
        private GameObject _foundationGroup;
        private GameObject _columnsGroup;
        private GameObject _wallsGroup;
        private GameObject _roofWindowsGroup;
        private GameObject _detailsGroup;
        private GameObject _interiorGroup;
        private GameObject _realModelRoot;
        private GameObject _activeRealModelInstance;
        private BuildingDefinition _sourceDefinition;
        private float _modelRotationYaw;
        private bool _usesRealModel;
        private Transform _statusRoot;
        private GameObject _progressBarGroup;
        private Transform _progressFillTransform;
        private GameObject _beaconGroup;
        private Renderer _beaconRenderer;
        private Material _beaconRuntimeMat;
        private BuildingStatusBeaconState _beaconState = BuildingStatusBeaconState.None;
        private float _constructionProgress01;
        private float _statusBaseY;

        private readonly Dictionary<int, GameObject> _levelUpgradeGroups = new Dictionary<int, GameObject>();
        private readonly List<GameObject> _interiorMachineSlots = new List<GameObject>();
        private readonly List<Renderer> _machineStatusRenderers = new List<Renderer>();

        private Material _accentOrangeMat;
        private Material _anthraciteMat;
        private Material _safetyYellowMat;
        private Material _foliageGreenMat;
        private Material _concreteMat;

        private float _width;
        private float _depth;
        private float _height;
        private ConstructionStage _currentStage = ConstructionStage.Barriers;
        private int _currentLevel = 1;

        public string InstanceId { get; private set; }
        public string DefinitionId { get; private set; }
        public bool IsRoofOpen { get; private set; }
        public bool SupportsRoofCutaway => DefinitionId == "production" && _currentStage == ConstructionStage.Completed;

        public void Initialize(
            string instanceId,
            string definitionId,
            float width,
            float depth,
            float height,
            Material mainWallMat,
            Material concreteMat,
            Material anthraciteMat,
            Material safetyYellowMat,
            Material skylightMat,
            Material accentOrangeMat,
            Material foliageGreenMat = null,
            BuildingDefinition sourceDefinition = null,
            float placedRotationYaw = 0f)
        {
            InstanceId = instanceId;
            DefinitionId = definitionId ?? "building";
            _width = width;
            _depth = depth;
            _height = height;
            _sourceDefinition = sourceDefinition;
            _modelRotationYaw = placedRotationYaw;
            _usesRealModel = sourceDefinition != null && sourceDefinition.GetModelPrefabForLevel(1) != null;
            _concreteMat = concreteMat;
            _anthraciteMat = anthraciteMat;
            _safetyYellowMat = safetyYellowMat;
            _accentOrangeMat = accentOrangeMat;
            _foliageGreenMat = foliageGreenMat != null ? foliageGreenMat : skylightMat;

            // Single root BoxCollider for reliable click-to-inspect & double-click roof cutaway raycasting
            var rootCol = gameObject.AddComponent<BoxCollider>();
            rootCol.center = new Vector3(0f, height * 0.5f, 0f);
            rootCol.size = new Vector3(width, height, depth);

            // Stage 1: Perimeter safety barriers (0-15%, hidden on Completed)
            _barriersGroup = CreateGroup("Stage1_Barriers");
            float bw = width + 0.35f;
            float bd = depth + 0.35f;
            CreatePart(_barriersGroup.transform, "Barrier_N", new Vector3(0f, 0.35f, bd * 0.5f), new Vector3(bw, 0.7f, 0.12f), safetyYellowMat);
            CreatePart(_barriersGroup.transform, "Barrier_S", new Vector3(0f, 0.35f, -bd * 0.5f), new Vector3(bw, 0.7f, 0.12f), safetyYellowMat);
            CreatePart(_barriersGroup.transform, "Barrier_E", new Vector3(bw * 0.5f, 0.35f, 0f), new Vector3(0.12f, 0.7f, bd), safetyYellowMat);
            CreatePart(_barriersGroup.transform, "Barrier_W", new Vector3(-bw * 0.5f, 0.35f, 0f), new Vector3(0.12f, 0.7f, bd), safetyYellowMat);

            // Stage 2: Concrete foundation slab (15-30%)
            _foundationGroup = CreateGroup("Stage2_Foundation");
            CreatePart(_foundationGroup.transform, "FoundationPad", new Vector3(0f, 0.16f, 0f), new Vector3(width + 0.16f, 0.32f, depth + 0.16f), concreteMat);

            // Stage 3: Anthracite steel structural columns (30-50%)
            _columnsGroup = CreateGroup("Stage3_SteelColumns");
            float colH = height * 0.88f;
            float cx = width * 0.5f - 0.18f;
            float cz = depth * 0.5f - 0.18f;
            CreatePart(_columnsGroup.transform, "Col_NW", new Vector3(-cx, colH * 0.5f, cz), new Vector3(0.28f, colH, 0.28f), anthraciteMat);
            CreatePart(_columnsGroup.transform, "Col_NE", new Vector3(cx, colH * 0.5f, cz), new Vector3(0.28f, colH, 0.28f), anthraciteMat);
            CreatePart(_columnsGroup.transform, "Col_SW", new Vector3(-cx, colH * 0.5f, -cz), new Vector3(0.28f, colH, 0.28f), anthraciteMat);
            CreatePart(_columnsGroup.transform, "Col_SE", new Vector3(cx, colH * 0.5f, -cz), new Vector3(0.28f, colH, 0.28f), anthraciteMat);
            if (depth > width * 1.35f)
            {
                CreatePart(_columnsGroup.transform, "Col_MW", new Vector3(-cx, colH * 0.5f, 0f), new Vector3(0.26f, colH, 0.26f), anthraciteMat);
                CreatePart(_columnsGroup.transform, "Col_ME", new Vector3(cx, colH * 0.5f, 0f), new Vector3(0.26f, colH, 0.26f), anthraciteMat);
            }
            else if (width > depth * 1.35f)
            {
                CreatePart(_columnsGroup.transform, "Col_MN", new Vector3(0f, colH * 0.5f, cz), new Vector3(0.26f, colH, 0.26f), anthraciteMat);
                CreatePart(_columnsGroup.transform, "Col_MS", new Vector3(0f, colH * 0.5f, -cz), new Vector3(0.26f, colH, 0.26f), anthraciteMat);
            }

            // Stage 4, 5, 6: Specialized Architecture (Real 3D Model Prefab if assigned, else Procedural Fallback)
            _wallsGroup = CreateGroup("Stage4_Walls");
            _roofWindowsGroup = CreateGroup("Stage5_RoofAndWindows");
            _detailsGroup = CreateGroup("Stage6_IndustrialDetails");

            float wallH = height * 0.84f;
            float wallCenterY = 0.32f + wallH * 0.5f;
            float roofY = 0.32f + wallH + 0.14f;

            if (_usesRealModel)
            {
                _realModelRoot = CreateGroup("RealModel3D");
                RebuildRealModelForCurrentLevel();
                if (DefinitionId == "production")
                {
                    BuildProductionInterior(concreteMat, safetyYellowMat, anthraciteMat, accentOrangeMat);
                }
            }
            else
            {
                switch (DefinitionId)
                {
                    case "production":
                        BuildProductionArchitecture(wallH, wallCenterY, roofY, mainWallMat, concreteMat, anthraciteMat, safetyYellowMat, skylightMat, accentOrangeMat);
                        break;
                    case "admin_office":
                        BuildAdminOfficeArchitecture(wallH, wallCenterY, roofY, mainWallMat, concreteMat, anthraciteMat, safetyYellowMat, skylightMat, accentOrangeMat);
                        break;
                    case "raw_warehouse":
                    case "shipping_warehouse":
                        BuildWarehouseArchitecture(DefinitionId == "shipping_warehouse", wallH, wallCenterY, roofY, mainWallMat, concreteMat, anthraciteMat, safetyYellowMat, skylightMat, accentOrangeMat);
                        break;
                    case "rnd_lab":
                    case "product_lab":
                        BuildLabArchitecture(DefinitionId == "rnd_lab", wallH, wallCenterY, roofY, mainWallMat, concreteMat, anthraciteMat, safetyYellowMat, skylightMat, accentOrangeMat);
                        break;
                    case "retail_store":
                        BuildRetailStoreArchitecture(wallH, wallCenterY, roofY, mainWallMat, concreteMat, anthraciteMat, safetyYellowMat, skylightMat, accentOrangeMat);
                        break;
                    case "security_post":
                        BuildSecurityPostArchitecture(wallH, wallCenterY, roofY, mainWallMat, concreteMat, anthraciteMat, safetyYellowMat, skylightMat, accentOrangeMat);
                        break;
                    case "cafeteria":
                        BuildCafeteriaArchitecture(wallH, wallCenterY, roofY, mainWallMat, concreteMat, anthraciteMat, safetyYellowMat, skylightMat, accentOrangeMat);
                        break;
                    case "housing":
                        BuildHousingArchitecture(wallH, wallCenterY, roofY, mainWallMat, concreteMat, anthraciteMat, safetyYellowMat, skylightMat, accentOrangeMat);
                        break;
                    case "vehicle_garage":
                        BuildVehicleGarageArchitecture(wallH, wallCenterY, roofY, mainWallMat, concreteMat, anthraciteMat, safetyYellowMat, skylightMat, accentOrangeMat);
                        break;
                    default:
                        BuildDefaultArchitecture(wallH, wallCenterY, roofY, mainWallMat, anthraciteMat, skylightMat, accentOrangeMat);
                        break;
                }
            }

            ApplyStage(ConstructionStage.Barriers);
        }

        private void BuildProductionArchitecture(
            float wallH, float wallCenterY, float roofY,
            Material mainWallMat, Material concreteMat, Material anthraciteMat,
            Material safetyYellowMat, Material skylightMat, Material accentOrangeMat)
        {
            // Hollow 4-wall industrial hall so opening the roof reveals the real interior factory floor!
            float t = 0.28f;
            CreatePart(_wallsGroup.transform, "Wall_N", new Vector3(0f, wallCenterY, _depth * 0.5f - t * 0.5f), new Vector3(_width - 0.1f, wallH, t), mainWallMat);
            CreatePart(_wallsGroup.transform, "Wall_S", new Vector3(0f, wallCenterY, -_depth * 0.5f + t * 0.5f), new Vector3(_width - 0.1f, wallH, t), mainWallMat);
            CreatePart(_wallsGroup.transform, "Wall_E", new Vector3(_width * 0.5f - t * 0.5f, wallCenterY, 0f), new Vector3(t, wallH, _depth - 0.1f), mainWallMat);
            CreatePart(_wallsGroup.transform, "Wall_W", new Vector3(-_width * 0.5f + t * 0.5f, wallCenterY, 0f), new Vector3(t, wallH, _depth - 0.1f), mainWallMat);

            // Clerestory side window strips + safety yellow base trim
            CreatePart(_wallsGroup.transform, "WindowStrip_E", new Vector3(_width * 0.5f + 0.02f, 0.32f + wallH * 0.72f, 0f), new Vector3(0.08f, wallH * 0.22f, _depth * 0.72f), skylightMat);
            CreatePart(_wallsGroup.transform, "WindowStrip_W", new Vector3(-_width * 0.5f - 0.02f, 0.32f + wallH * 0.72f, 0f), new Vector3(0.08f, wallH * 0.22f, _depth * 0.72f), skylightMat);

            // Twin industrial loading dock doors & aprons on South facade (matching reference screenshot!)
            float dockOffset = Mathf.Min(_width, _depth) * 0.22f;
            bool longAlongZ = _depth >= _width;
            if (longAlongZ)
            {
                CreateLoadingDock(_wallsGroup.transform, new Vector3(-dockOffset, 0.32f, -_depth * 0.5f), false, anthraciteMat, concreteMat, safetyYellowMat);
                CreateLoadingDock(_wallsGroup.transform, new Vector3(dockOffset, 0.32f, -_depth * 0.5f), false, anthraciteMat, concreteMat, safetyYellowMat);
            }
            else
            {
                CreateLoadingDock(_wallsGroup.transform, new Vector3(-_width * 0.5f, 0.32f, -dockOffset), true, anthraciteMat, concreteMat, safetyYellowMat);
                CreateLoadingDock(_wallsGroup.transform, new Vector3(-_width * 0.5f, 0.32f, dockOffset), true, anthraciteMat, concreteMat, safetyYellowMat);
            }

            // Roof & Sawtooth Skylights (hidden during Roof Cutaway!)
            CreatePart(_roofWindowsGroup.transform, "RoofCap", new Vector3(0f, roofY, 0f), new Vector3(_width + 0.12f, 0.28f, _depth + 0.12f), anthraciteMat);
            CreatePart(_roofWindowsGroup.transform, "SkylightFrame", new Vector3(0f, roofY + 0.18f, 0f), new Vector3(_width * 0.58f, 0.16f, _depth * 0.56f), anthraciteMat);
            CreatePart(_roofWindowsGroup.transform, "SkylightGlass", new Vector3(0f, roofY + 0.26f, 0f), new Vector3(_width * 0.52f, 0.08f, _depth * 0.50f), skylightMat);

            // Base Lv1 Details: Rooftop HVAC + Exhaust Chimney Stack (smoke emits from here!)
            float detailY = roofY + 0.42f;
            CreatePart(_detailsGroup.transform, "HVAC_Main", new Vector3(-_width * 0.32f, detailY, -_depth * 0.32f), new Vector3(0.95f, 0.55f, 0.95f), anthraciteMat);
            CreatePart(_detailsGroup.transform, "HVAC_FanAccent", new Vector3(_width * 0.32f, detailY, _depth * 0.32f), new Vector3(0.75f, 0.48f, 0.75f), accentOrangeMat);
            CreatePart(_detailsGroup.transform, "BaseExhaustChimney", new Vector3(_width * 0.36f, roofY + 0.85f, -_depth * 0.34f), new Vector3(0.50f, 1.55f, 0.50f), anthraciteMat);
            CreatePart(_detailsGroup.transform, "BaseExhaustCollar", new Vector3(_width * 0.36f, roofY + 1.48f, -_depth * 0.34f), new Vector3(0.58f, 0.18f, 0.58f), safetyYellowMat);

            // Build Interior Floor + 10 Machine Slots (visible when Roof is Opened!)
            BuildProductionInterior(concreteMat, safetyYellowMat, anthraciteMat, accentOrangeMat);

            // Build Level 2, 3, 4, 5 Architectural Upgrade Modules (initially inactive)
            BuildProductionUpgradeTiers(roofY, mainWallMat, anthraciteMat, safetyYellowMat, skylightMat, accentOrangeMat, concreteMat);
        }

        private void BuildProductionInterior(Material concreteMat, Material safetyYellowMat, Material anthraciteMat, Material accentOrangeMat)
        {
            _interiorGroup = CreateGroup("Interior_FactoryFloor");
            // Interior concrete deck & bold yellow safety center aisle
            bool longAlongZ = _depth >= _width;
            CreatePart(_interiorGroup.transform, "InteriorDeck", new Vector3(0f, 0.33f, 0f), new Vector3(_width - 0.55f, 0.06f, _depth - 0.55f), concreteMat);
            CreatePart(_interiorGroup.transform, "SafetyAisle", new Vector3(0f, 0.37f, 0f),
                longAlongZ ? new Vector3(0.40f, 0.03f, _depth * 0.84f) : new Vector3(_width * 0.84f, 0.03f, 0.40f), safetyYellowMat);

            // Create 10 neat machine slots in 2 rows (Lv1=2 .. Lv5=10)
            _interiorMachineSlots.Clear();
            _machineStatusRenderers.Clear();

            float innerW = _width - 1.4f;
            float innerD = _depth - 1.6f;

            for (int i = 0; i < 10; i++)
            {
                int row = i % 2;       // 0 = left/west, 1 = right/east
                int col = i / 2;       // 0..4 along the hall length
                float tCol = (col + 0.5f) / 5f - 0.5f;
                float side = row == 0 ? -0.28f : 0.28f;

                Vector3 slotPos = longAlongZ
                    ? new Vector3(side * innerW, 0.36f, tCol * innerD)
                    : new Vector3(tCol * innerW, 0.36f, side * innerD);

                var mGo = new GameObject($"InteriorMachine_{i + 1}");
                mGo.transform.SetParent(_interiorGroup.transform, false);
                mGo.transform.localPosition = slotPos;

                CreatePart(mGo.transform, "MachineBase", new Vector3(0f, 0.32f, 0f), new Vector3(1.18f, 0.64f, 1.38f), anthraciteMat);
                CreatePart(mGo.transform, "MachineBody", new Vector3(0f, 0.80f, 0f), new Vector3(0.94f, 0.58f, 1.02f), accentOrangeMat);
                CreatePart(mGo.transform, "ControlHead", new Vector3(row == 0 ? 0.42f : -0.42f, 0.92f, 0.32f), new Vector3(0.28f, 0.42f, 0.36f), anthraciteMat);
                CreatePart(mGo.transform, "PalletCrate", new Vector3(row == 0 ? 0.84f : -0.84f, 0.24f, 0f), new Vector3(0.46f, 0.48f, 0.56f), safetyYellowMat);

                // Status beacon cube (green when staffed/active, yellow when idle)
                var beacon = CreatePart(mGo.transform, "StatusBeacon", new Vector3(0f, 1.22f, 0f), new Vector3(0.26f, 0.24f, 0.26f), _foliageGreenMat);
                _machineStatusRenderers.Add(beacon.GetComponent<Renderer>());

                mGo.SetActive(false);
                _interiorMachineSlots.Add(mGo);
            }

            _interiorGroup.SetActive(false);
        }

        private void BuildProductionUpgradeTiers(
            float roofY, Material mainWallMat, Material anthraciteMat,
            Material safetyYellowMat, Material skylightMat, Material accentOrangeMat, Material concreteMat)
        {
            // Level 2: Twin Industrial Exhaust Chimneys + Upper Safety Trim
            var lv2 = CreateGroup("UpgradeTier_Lv2");
            CreatePart(lv2.transform, "Chimney_1", new Vector3(_width * 0.36f, roofY + 1.35f, -_depth * 0.34f), new Vector3(0.55f, 2.5f, 0.55f), anthraciteMat);
            CreatePart(lv2.transform, "Chimney_1_Band", new Vector3(_width * 0.36f, roofY + 2.25f, -_depth * 0.34f), new Vector3(0.62f, 0.26f, 0.62f), safetyYellowMat);
            CreatePart(lv2.transform, "Chimney_2", new Vector3(_width * 0.36f, roofY + 1.15f, -_depth * 0.16f), new Vector3(0.48f, 2.1f, 0.48f), anthraciteMat);
            lv2.SetActive(false);
            _levelUpgradeGroups[2] = lv2;

            // Level 3: Second-Tier Clerestory Deck + Rooftop Solar Panels
            var lv3 = CreateGroup("UpgradeTier_Lv3");
            CreatePart(lv3.transform, "UpperDeck", new Vector3(0f, roofY + 0.65f, 0.15f), new Vector3(_width * 0.68f, 1.1f, _depth * 0.48f), mainWallMat);
            CreatePart(lv3.transform, "UpperDeckRoof", new Vector3(0f, roofY + 1.25f, 0.15f), new Vector3(_width * 0.72f, 0.2f, _depth * 0.52f), anthraciteMat);
            CreatePart(lv3.transform, "SolarPanel_A", new Vector3(-_width * 0.14f, roofY + 1.42f, 0.15f), new Vector3(_width * 0.24f, 0.08f, _depth * 0.32f), skylightMat);
            CreatePart(lv3.transform, "SolarPanel_B", new Vector3(_width * 0.14f, roofY + 1.42f, 0.15f), new Vector3(_width * 0.24f, 0.08f, _depth * 0.32f), skylightMat);
            lv3.SetActive(false);
            _levelUpgradeGroups[3] = lv3;

            // Level 4: Heavy Side Industrial Silos / Material Tanks (seated flush on roof deck)
            var lv4 = CreateGroup("UpgradeTier_Lv4");
            CreatePart(lv4.transform, "Silo_1", new Vector3(-_width * 0.38f, roofY + 0.96f, _depth * 0.36f), new Vector3(0.95f, 1.85f, 0.95f), concreteMat);
            CreatePart(lv4.transform, "Silo_1_Cap", new Vector3(-_width * 0.38f, roofY + 1.96f, _depth * 0.36f), new Vector3(1.04f, 0.22f, 1.04f), accentOrangeMat);
            CreatePart(lv4.transform, "Silo_2", new Vector3(-_width * 0.38f, roofY + 0.76f, _depth * 0.14f), new Vector3(0.85f, 1.45f, 0.85f), concreteMat);
            CreatePart(lv4.transform, "Silo_2_Cap", new Vector3(-_width * 0.38f, roofY + 1.56f, _depth * 0.14f), new Vector3(0.94f, 0.20f, 0.94f), accentOrangeMat);
            lv4.SetActive(false);
            _levelUpgradeGroups[4] = lv4;

            // Level 5: Flagship Industrial Complex Parapet Trim & Control Tower (seated solidly on roof)
            var lv5 = CreateGroup("UpgradeTier_Lv5");
            CreatePart(lv5.transform, "FlagshipParapetN", new Vector3(0f, roofY + 0.24f, _depth * 0.5f - 0.04f), new Vector3(_width * 0.94f, 0.24f, 0.22f), safetyYellowMat);
            CreatePart(lv5.transform, "FlagshipParapetS", new Vector3(0f, roofY + 0.24f, -_depth * 0.5f + 0.04f), new Vector3(_width * 0.94f, 0.24f, 0.22f), safetyYellowMat);
            CreatePart(lv5.transform, "ControlTower", new Vector3(0f, roofY + 1.72f, 0.15f), new Vector3(_width * 0.34f, 0.88f, _depth * 0.20f), anthraciteMat);
            CreatePart(lv5.transform, "ControlGlass", new Vector3(0f, roofY + 1.80f, 0.15f), new Vector3(_width * 0.36f, 0.44f, _depth * 0.22f), skylightMat);
            lv5.SetActive(false);
            _levelUpgradeGroups[5] = lv5;
        }

        private void BuildAdminOfficeArchitecture(
            float wallH, float wallCenterY, float roofY,
            Material mainWallMat, Material concreteMat, Material anthraciteMat,
            Material safetyYellowMat, Material skylightMat, Material accentOrangeMat)
        {
            CreatePart(_wallsGroup.transform, "OfficeBody", new Vector3(0f, wallCenterY, 0f), new Vector3(_width - 0.12f, wallH, _depth - 0.12f), mainWallMat);
            // Two wrap-around panoramic glass office floors
            CreatePart(_wallsGroup.transform, "GlassBand_F1", new Vector3(0f, 0.32f + wallH * 0.32f, 0f), new Vector3(_width - 0.02f, wallH * 0.20f, _depth - 0.02f), skylightMat);
            CreatePart(_wallsGroup.transform, "GlassBand_F2", new Vector3(0f, 0.32f + wallH * 0.70f, 0f), new Vector3(_width - 0.02f, wallH * 0.22f, _depth - 0.02f), skylightMat);
            // Front entrance canopy & steps
            CreatePart(_wallsGroup.transform, "EntranceCanopy", new Vector3(0f, 1.55f, -_depth * 0.5f - 0.35f), new Vector3(_width * 0.45f, 0.18f, 0.8f), anthraciteMat);
            CreatePart(_wallsGroup.transform, "EntranceSign", new Vector3(0f, 1.72f, -_depth * 0.5f - 0.35f), new Vector3(_width * 0.42f, 0.14f, 0.12f), safetyYellowMat);
            CreatePart(_wallsGroup.transform, "EntranceSteps", new Vector3(0f, 0.22f, -_depth * 0.5f - 0.32f), new Vector3(_width * 0.42f, 0.26f, 0.65f), concreteMat);

            CreatePart(_roofWindowsGroup.transform, "RoofCap", new Vector3(0f, roofY, 0f), new Vector3(_width + 0.08f, 0.24f, _depth + 0.08f), anthraciteMat);
            CreatePart(_roofWindowsGroup.transform, "PenthouseSkylight", new Vector3(0f, roofY + 0.28f, 0f), new Vector3(_width * 0.46f, 0.34f, _depth * 0.46f), skylightMat);

            CreatePart(_detailsGroup.transform, "AC_Unit", new Vector3(-_width * 0.28f, roofY + 0.38f, _depth * 0.26f), new Vector3(0.85f, 0.48f, 0.85f), anthraciteMat);
            CreatePart(_detailsGroup.transform, "AccentBeacon", new Vector3(_width * 0.28f, roofY + 0.34f, -_depth * 0.26f), new Vector3(0.55f, 0.42f, 0.55f), accentOrangeMat);
        }

        private void BuildWarehouseArchitecture(
            bool isShipping, float wallH, float wallCenterY, float roofY,
            Material mainWallMat, Material concreteMat, Material anthraciteMat,
            Material safetyYellowMat, Material skylightMat, Material accentOrangeMat)
        {
            CreatePart(_wallsGroup.transform, "DepotBody", new Vector3(0f, wallCenterY, 0f), new Vector3(_width - 0.12f, wallH, _depth - 0.12f), mainWallMat);
            // Wide roll-up bay door on front
            bool longAlongX = _width >= _depth;
            Vector3 doorPos = longAlongX ? new Vector3(0f, 0.32f + wallH * 0.34f, -_depth * 0.5f) : new Vector3(-_width * 0.5f, 0.32f + wallH * 0.34f, 0f);
            Vector3 doorScale = longAlongX ? new Vector3(_width * 0.55f, wallH * 0.65f, 0.16f) : new Vector3(0.16f, wallH * 0.65f, _depth * 0.55f);
            CreatePart(_wallsGroup.transform, "RollupDoor", doorPos, doorScale, anthraciteMat);

            // Dispatch awning & safety stripe
            Material trimMat = isShipping ? accentOrangeMat : safetyYellowMat;
            Vector3 awningPos = longAlongX ? new Vector3(0f, 0.32f + wallH * 0.72f, -_depth * 0.5f - 0.28f) : new Vector3(-_width * 0.5f - 0.28f, 0.32f + wallH * 0.72f, 0f);
            Vector3 awningScale = longAlongX ? new Vector3(_width * 0.64f, 0.18f, 0.65f) : new Vector3(0.65f, 0.18f, _depth * 0.64f);
            CreatePart(_wallsGroup.transform, "BayAwning", awningPos, awningScale, trimMat);

            CreatePart(_roofWindowsGroup.transform, "RoofCap", new Vector3(0f, roofY, 0f), new Vector3(_width + 0.08f, 0.24f, _depth + 0.08f), anthraciteMat);
            CreatePart(_roofWindowsGroup.transform, "RidgeSkylight", new Vector3(0f, roofY + 0.16f, 0f), new Vector3(_width * 0.56f, 0.12f, _depth * 0.28f), skylightMat);

            // Side pallet stack outside warehouse
            Vector3 cratePos = longAlongX ? new Vector3(_width * 0.35f, 0.54f, -_depth * 0.5f - 0.3f) : new Vector3(-_width * 0.5f - 0.3f, 0.54f, _depth * 0.35f);
            CreatePart(_detailsGroup.transform, "OutdoorPallets", cratePos, new Vector3(0.62f, 0.55f, 0.52f), isShipping ? safetyYellowMat : concreteMat);
            CreatePart(_detailsGroup.transform, "RoofVent", new Vector3(-_width * 0.25f, roofY + 0.32f, 0f), new Vector3(0.58f, 0.36f, 0.58f), anthraciteMat);
        }

        private void BuildLabArchitecture(
            bool isRnd, float wallH, float wallCenterY, float roofY,
            Material mainWallMat, Material concreteMat, Material anthraciteMat,
            Material safetyYellowMat, Material skylightMat, Material accentOrangeMat)
        {
            CreatePart(_wallsGroup.transform, "LabBody", new Vector3(0f, wallCenterY, 0f), new Vector3(_width - 0.12f, wallH, _depth - 0.12f), mainWallMat);
            // Clean futuristic glass laboratory ring
            CreatePart(_wallsGroup.transform, "LabGlassRing", new Vector3(0f, 0.32f + wallH * 0.54f, 0f), new Vector3(_width - 0.02f, wallH * 0.32f, _depth - 0.02f), skylightMat);
            CreatePart(_wallsGroup.transform, "LabAccentBand", new Vector3(0f, 0.32f + wallH * 0.86f, 0f), new Vector3(_width + 0.04f, 0.22f, _depth + 0.04f), anthraciteMat);

            CreatePart(_roofWindowsGroup.transform, "RoofCap", new Vector3(0f, roofY, 0f), new Vector3(_width + 0.1f, 0.26f, _depth + 0.1f), anthraciteMat);
            CreatePart(_roofWindowsGroup.transform, "CleanroomSkylight", new Vector3(0f, roofY + 0.20f, 0f), new Vector3(_width * 0.5f, 0.16f, _depth * 0.5f), skylightMat);

            if (isRnd)
            {
                // AR-GE: rooftop research antenna tower & sensor dome
                CreatePart(_detailsGroup.transform, "SensorBase", new Vector3(-_width * 0.24f, roofY + 0.5f, -_depth * 0.24f), new Vector3(0.85f, 0.65f, 0.85f), concreteMat);
                CreatePart(_detailsGroup.transform, "AntennaMast", new Vector3(-_width * 0.24f, roofY + 1.45f, -_depth * 0.24f), new Vector3(0.14f, 1.5f, 0.14f), anthraciteMat);
                CreatePart(_detailsGroup.transform, "AntennaBeacon", new Vector3(-_width * 0.24f, roofY + 2.25f, -_depth * 0.24f), new Vector3(0.32f, 0.24f, 0.32f), safetyYellowMat);
            }
            else
            {
                // ÜR-GE: twin prototype testing units & orange gantry
                CreatePart(_detailsGroup.transform, "TestUnit_1", new Vector3(-_width * 0.22f, roofY + 0.45f, _depth * 0.22f), new Vector3(0.9f, 0.6f, 0.9f), accentOrangeMat);
                CreatePart(_detailsGroup.transform, "TestUnit_2", new Vector3(_width * 0.22f, roofY + 0.40f, -_depth * 0.22f), new Vector3(0.75f, 0.5f, 0.75f), anthraciteMat);
            }
        }

        private void BuildRetailStoreArchitecture(
            float wallH, float wallCenterY, float roofY,
            Material mainWallMat, Material concreteMat, Material anthraciteMat,
            Material safetyYellowMat, Material skylightMat, Material accentOrangeMat)
        {
            CreatePart(_wallsGroup.transform, "StoreBody", new Vector3(0f, wallCenterY, 0f), new Vector3(_width - 0.12f, wallH, _depth - 0.12f), mainWallMat);
            // Large panoramic showroom glass facade
            CreatePart(_wallsGroup.transform, "ShowroomWindow", new Vector3(0f, 0.32f + wallH * 0.38f, -_depth * 0.5f + 0.02f), new Vector3(_width * 0.78f, wallH * 0.54f, 0.14f), skylightMat);
            // Bright orange storefront awning + yellow fascia sign
            CreatePart(_wallsGroup.transform, "StoreAwning", new Vector3(0f, 0.32f + wallH * 0.74f, -_depth * 0.5f - 0.42f), new Vector3(_width * 0.88f, 0.22f, 0.95f), accentOrangeMat);
            CreatePart(_wallsGroup.transform, "StoreSignBoard", new Vector3(0f, roofY + 0.52f, -_depth * 0.5f + 0.12f), new Vector3(_width * 0.74f, 0.68f, 0.18f), safetyYellowMat);
            CreatePart(_wallsGroup.transform, "StoreSteps", new Vector3(0f, 0.20f, -_depth * 0.5f - 0.35f), new Vector3(_width * 0.60f, 0.22f, 0.75f), concreteMat);

            CreatePart(_roofWindowsGroup.transform, "RoofCap", new Vector3(0f, roofY, 0f), new Vector3(_width + 0.1f, 0.24f, _depth + 0.1f), anthraciteMat);
            CreatePart(_detailsGroup.transform, "StoreHVAC", new Vector3(_width * 0.22f, roofY + 0.36f, _depth * 0.22f), new Vector3(0.75f, 0.45f, 0.75f), anthraciteMat);
        }

        private void BuildSecurityPostArchitecture(
            float wallH, float wallCenterY, float roofY,
            Material mainWallMat, Material concreteMat, Material anthraciteMat,
            Material safetyYellowMat, Material skylightMat, Material accentOrangeMat)
        {
            // Compact guardhouse booth with 360° observation glass & gate barrier
            CreatePart(_wallsGroup.transform, "BoothBase", new Vector3(0f, 0.32f + wallH * 0.26f, 0f), new Vector3(_width * 0.72f, wallH * 0.52f, _depth * 0.72f), mainWallMat);
            CreatePart(_wallsGroup.transform, "ObservationGlass", new Vector3(0f, 0.32f + wallH * 0.72f, 0f), new Vector3(_width * 0.76f, wallH * 0.38f, _depth * 0.76f), skylightMat);
            CreatePart(_wallsGroup.transform, "SecurityBand", new Vector3(0f, 0.32f + wallH * 0.50f, 0f), new Vector3(_width * 0.78f, 0.16f, _depth * 0.78f), safetyYellowMat);

            // Overhanging visor roof
            CreatePart(_roofWindowsGroup.transform, "GuardRoof", new Vector3(0f, roofY, 0f), new Vector3(_width * 0.96f, 0.24f, _depth * 0.96f), anthraciteMat);
            CreatePart(_roofWindowsGroup.transform, "RoofTrim", new Vector3(0f, roofY + 0.14f, 0f), new Vector3(_width * 0.88f, 0.10f, _depth * 0.88f), safetyYellowMat);

            // Rooftop amber beacon + security camera post + front boom barrier gate
            CreatePart(_detailsGroup.transform, "BeaconBase", new Vector3(0f, roofY + 0.32f, 0f), new Vector3(0.42f, 0.26f, 0.42f), anthraciteMat);
            CreatePart(_detailsGroup.transform, "SecurityBeacon", new Vector3(0f, roofY + 0.56f, 0f), new Vector3(0.28f, 0.28f, 0.28f), accentOrangeMat);
            CreatePart(_detailsGroup.transform, "BarrierPost", new Vector3(-_width * 0.42f, 0.76f, -_depth * 0.42f), new Vector3(0.24f, 0.92f, 0.24f), safetyYellowMat);
            CreatePart(_detailsGroup.transform, "BarrierArm", new Vector3(0.15f, 1.02f, -_depth * 0.42f), new Vector3(_width * 0.88f, 0.12f, 0.12f), accentOrangeMat);
        }

        private void BuildCafeteriaArchitecture(
            float wallH, float wallCenterY, float roofY,
            Material mainWallMat, Material concreteMat, Material anthraciteMat,
            Material safetyYellowMat, Material skylightMat, Material accentOrangeMat)
        {
            // Bright welcoming dining hall with panoramic glass & orange terrace canopy
            CreatePart(_wallsGroup.transform, "DiningBody", new Vector3(0f, wallCenterY, 0.35f), new Vector3(_width - 0.16f, wallH, _depth - 0.95f), mainWallMat);
            CreatePart(_wallsGroup.transform, "PanoramicGlassS", new Vector3(0f, 0.32f + wallH * 0.46f, -_depth * 0.5f + 0.85f), new Vector3(_width * 0.78f, wallH * 0.56f, 0.14f), skylightMat);
            CreatePart(_wallsGroup.transform, "SideGlassE", new Vector3(_width * 0.5f - 0.06f, 0.32f + wallH * 0.48f, 0.35f), new Vector3(0.12f, wallH * 0.48f, _depth * 0.52f), skylightMat);

            // Warm orange dining terrace awning & outdoor picnic tables
            CreatePart(_wallsGroup.transform, "TerraceAwning", new Vector3(0f, 0.32f + wallH * 0.76f, -_depth * 0.5f + 0.32f), new Vector3(_width * 0.86f, 0.18f, 1.15f), accentOrangeMat);
            CreatePart(_detailsGroup.transform, "PatioTable1", new Vector3(-_width * 0.22f, 0.58f, -_depth * 0.5f + 0.32f), new Vector3(1.15f, 0.46f, 0.68f), safetyYellowMat);
            CreatePart(_detailsGroup.transform, "PatioTable2", new Vector3(_width * 0.22f, 0.58f, -_depth * 0.5f + 0.32f), new Vector3(1.15f, 0.46f, 0.68f), safetyYellowMat);

            CreatePart(_roofWindowsGroup.transform, "RoofCap", new Vector3(0f, roofY, 0.35f), new Vector3(_width + 0.08f, 0.26f, _depth - 0.75f), anthraciteMat);
            CreatePart(_roofWindowsGroup.transform, "AtriumSkylight", new Vector3(0f, roofY + 0.22f, 0.35f), new Vector3(_width * 0.52f, 0.24f, _depth * 0.38f), skylightMat);
            CreatePart(_detailsGroup.transform, "KitchenHoodVent", new Vector3(_width * 0.28f, roofY + 0.46f, _depth * 0.28f), new Vector3(0.85f, 0.62f, 0.85f), concreteMat);
        }

        private void BuildHousingArchitecture(
            float wallH, float wallCenterY, float roofY,
            Material mainWallMat, Material concreteMat, Material anthraciteMat,
            Material safetyYellowMat, Material skylightMat, Material accentOrangeMat)
        {
            // Multi-story staff dormitory block with 3 residential window bands & concrete balconies
            CreatePart(_wallsGroup.transform, "DormBody", new Vector3(0f, wallCenterY, 0f), new Vector3(_width - 0.18f, wallH, _depth - 0.18f), mainWallMat);
            for (int floor = 0; floor < 3; floor++)
            {
                float fy = 0.32f + wallH * (0.20f + floor * 0.28f);
                CreatePart(_wallsGroup.transform, $"WindowBand_F{floor + 1}", new Vector3(0f, fy, 0f), new Vector3(_width - 0.04f, wallH * 0.14f, _depth - 0.04f), skylightMat);
                if (floor > 0)
                {
                    CreatePart(_wallsGroup.transform, $"Balcony_F{floor + 1}", new Vector3(0f, fy - wallH * 0.10f, -_depth * 0.5f - 0.22f), new Vector3(_width * 0.66f, 0.16f, 0.48f), concreteMat);
                    CreatePart(_wallsGroup.transform, $"BalconyRail_F{floor + 1}", new Vector3(0f, fy - wallH * 0.02f, -_depth * 0.5f - 0.42f), new Vector3(_width * 0.66f, 0.22f, 0.08f), accentOrangeMat);
                }
            }

            CreatePart(_wallsGroup.transform, "DormEntranceCanopy", new Vector3(0f, 1.42f, -_depth * 0.5f - 0.34f), new Vector3(_width * 0.38f, 0.18f, 0.72f), anthraciteMat);

            // Stepped residential roof parapet & rooftop solar water heaters
            CreatePart(_roofWindowsGroup.transform, "RoofSlab", new Vector3(0f, roofY, 0f), new Vector3(_width + 0.06f, 0.26f, _depth + 0.06f), anthraciteMat);
            CreatePart(_roofWindowsGroup.transform, "PenthouseCore", new Vector3(0f, roofY + 0.42f, _depth * 0.12f), new Vector3(_width * 0.44f, 0.58f, _depth * 0.36f), concreteMat);
            CreatePart(_detailsGroup.transform, "SolarHeater_1", new Vector3(-_width * 0.22f, roofY + 0.34f, -_depth * 0.26f), new Vector3(1.15f, 0.28f, 0.85f), skylightMat);
            CreatePart(_detailsGroup.transform, "SolarHeater_2", new Vector3(_width * 0.22f, roofY + 0.34f, -_depth * 0.26f), new Vector3(1.15f, 0.28f, 0.85f), skylightMat);
            CreatePart(_detailsGroup.transform, "WaterTank", new Vector3(0f, roofY + 0.88f, _depth * 0.12f), new Vector3(0.95f, 0.42f, 0.95f), safetyYellowMat);
        }

        private void BuildVehicleGarageArchitecture(
            float wallH, float wallCenterY, float roofY,
            Material mainWallMat, Material concreteMat, Material anthraciteMat,
            Material safetyYellowMat, Material skylightMat, Material accentOrangeMat)
        {
            // Heavy logistics fleet garage with twin oversized truck bays & concrete drive apron
            CreatePart(_wallsGroup.transform, "GarageBody", new Vector3(0f, wallCenterY, 0.22f), new Vector3(_width - 0.12f, wallH, _depth - 0.56f), mainWallMat);
            CreatePart(_wallsGroup.transform, "FleetStripe", new Vector3(0f, 0.32f + wallH * 0.84f, 0.22f), new Vector3(_width - 0.02f, 0.26f, _depth - 0.46f), accentOrangeMat);

            float bayOffset = _width * 0.24f;
            CreateLoadingDock(_wallsGroup.transform, new Vector3(-bayOffset, 0.32f, -_depth * 0.5f + 0.50f), false, anthraciteMat, concreteMat, safetyYellowMat);
            CreateLoadingDock(_wallsGroup.transform, new Vector3(bayOffset, 0.32f, -_depth * 0.5f + 0.50f), false, anthraciteMat, concreteMat, safetyYellowMat);

            CreatePart(_roofWindowsGroup.transform, "RoofCap", new Vector3(0f, roofY, 0.22f), new Vector3(_width + 0.10f, 0.28f, _depth - 0.38f), anthraciteMat);
            CreatePart(_roofWindowsGroup.transform, "GarageSkylight", new Vector3(0f, roofY + 0.18f, 0.22f), new Vector3(_width * 0.56f, 0.14f, _depth * 0.36f), skylightMat);
            CreatePart(_detailsGroup.transform, "CompressorUnit", new Vector3(-_width * 0.32f, roofY + 0.42f, _depth * 0.28f), new Vector3(0.88f, 0.54f, 0.88f), safetyYellowMat);
            CreatePart(_detailsGroup.transform, "FleetSign", new Vector3(0f, roofY + 0.50f, -_depth * 0.5f + 0.55f), new Vector3(_width * 0.56f, 0.52f, 0.16f), safetyYellowMat);
        }

        private void BuildDefaultArchitecture(
            float wallH, float wallCenterY, float roofY,
            Material mainWallMat, Material anthraciteMat, Material skylightMat, Material accentOrangeMat)
        {
            CreatePart(_wallsGroup.transform, "MainBody", new Vector3(0f, wallCenterY, 0f), new Vector3(_width - 0.1f, wallH, _depth - 0.1f), mainWallMat);
            CreatePart(_roofWindowsGroup.transform, "RoofCap", new Vector3(0f, roofY, 0f), new Vector3(_width + 0.08f, 0.28f, _depth + 0.08f), anthraciteMat);
            CreatePart(_roofWindowsGroup.transform, "Skylight", new Vector3(0f, roofY + 0.16f, 0f), new Vector3(_width * 0.45f, 0.08f, _depth * 0.45f), skylightMat);
            CreatePart(_detailsGroup.transform, "HVAC_1", new Vector3(-_width * 0.26f, roofY + 0.38f, -_depth * 0.24f), new Vector3(0.85f, 0.5f, 0.85f), anthraciteMat);
            CreatePart(_detailsGroup.transform, "HVAC_2", new Vector3(_width * 0.26f, roofY + 0.38f, _depth * 0.24f), new Vector3(0.65f, 0.45f, 0.65f), accentOrangeMat);
        }

        private static void CreateLoadingDock(Transform parent, Vector3 basePos, bool alongX, Material doorMat, Material rampMat, Material bollardMat)
        {
            Vector3 doorPos = basePos + new Vector3(0f, 1.05f, 0f);
            Vector3 doorScale = alongX ? new Vector3(0.20f, 2.0f, 1.55f) : new Vector3(1.55f, 2.0f, 0.20f);
            CreatePart(parent, "DockDoor", doorPos, doorScale, doorMat);

            Vector3 rampOffset = alongX ? new Vector3(-0.55f, -0.14f, 0f) : new Vector3(0f, -0.14f, -0.55f);
            Vector3 rampScale = alongX ? new Vector3(1.1f, 0.14f, 1.65f) : new Vector3(1.65f, 0.14f, 1.1f);
            CreatePart(parent, "DockApron", basePos + rampOffset, rampScale, rampMat);

            Vector3 b1 = alongX ? new Vector3(-0.2f, 0.35f, -0.92f) : new Vector3(-0.92f, 0.35f, -0.2f);
            Vector3 b2 = alongX ? new Vector3(-0.2f, 0.35f, 0.92f) : new Vector3(0.92f, 0.35f, -0.2f);
            CreatePart(parent, "Bollard_A", basePos + b1, new Vector3(0.16f, 0.65f, 0.16f), bollardMat);
            CreatePart(parent, "Bollard_B", basePos + b2, new Vector3(0.16f, 0.65f, 0.16f), bollardMat);
        }

        public void ApplyStage(ConstructionStage stage)
        {
            _currentStage = stage;
            int s = (int)stage;
            bool completed = stage == ConstructionStage.Completed;

            if (_barriersGroup != null) _barriersGroup.SetActive(stage != ConstructionStage.Completed && stage != ConstructionStage.ScaffoldingRemoval);
            if (_foundationGroup != null) _foundationGroup.SetActive(s >= (int)ConstructionStage.Foundation);
            if (_columnsGroup != null) _columnsGroup.SetActive(s >= (int)ConstructionStage.SteelColumns);
            if (_wallsGroup != null) _wallsGroup.SetActive(s >= (int)ConstructionStage.Walls);

            if (!completed) IsRoofOpen = false;
            RefreshRoofAndUpgradeVisibility();
        }

        public Vector3 GetSmokeEmitWorldPosition()
        {
            float roofY = _height + 0.32f;
            float topY = _currentLevel >= 2 ? roofY + 2.75f : roofY + 1.72f;
            return transform.TransformPoint(new Vector3(_width * 0.36f, topY, -_depth * 0.34f));
        }

        public void SetBuildingLevel(int level)
        {
            int next = Mathf.Clamp(level, 1, 5);
            bool changed = next != _currentLevel;
            _currentLevel = next;
            if (_usesRealModel && changed)
            {
                RebuildRealModelForCurrentLevel();
            }
            RefreshRoofAndUpgradeVisibility();
        }

        private void RebuildRealModelForCurrentLevel()
        {
            if (_realModelRoot == null || _sourceDefinition == null) return;
            if (_activeRealModelInstance != null)
            {
                if (Application.isPlaying) Destroy(_activeRealModelInstance);
                else DestroyImmediate(_activeRealModelInstance);
                _activeRealModelInstance = null;
            }

            var prefab = _sourceDefinition.GetModelPrefabForLevel(_currentLevel);
            if (prefab == null) return;

            float totalYaw = _modelRotationYaw + _sourceDefinition.ModelYawOffset;
            _activeRealModelInstance = ModelAutoFitUtility.InstantiateFitToFootprint(
                prefab,
                _realModelRoot.transform,
                $"Model_Lv{_currentLevel}",
                targetWidth: _width * 0.96f,
                targetDepth: _depth * 0.96f,
                baseY: 0.30f,
                yawDegrees: totalYaw,
                heightScale: _sourceDefinition.ModelHeightScale,
                autoAlignLongAxis: true);
        }

        public void SetConstructionProgress(float progress01, bool isCompleted)
        {
            _constructionProgress01 = Mathf.Clamp01(progress01);
            EnsureStatusBadgeBuilt();
            if (!isCompleted)
            {
                _beaconState = BuildingStatusBeaconState.ConstructionProgress;
                UpdateStatusBadgeVisuals();
            }
            else if (_beaconState == BuildingStatusBeaconState.ConstructionProgress)
            {
                _beaconState = BuildingStatusBeaconState.None;
                UpdateStatusBadgeVisuals();
            }
        }

        public void SetStatusBeacon(BuildingStatusBeaconState state)
        {
            if (_currentStage != ConstructionStage.Completed) return;
            EnsureStatusBadgeBuilt();
            if (_beaconState == state) return;
            _beaconState = state;
            UpdateStatusBadgeVisuals();
        }

        private void EnsureStatusBadgeBuilt()
        {
            if (_statusRoot != null) return;

            _statusBaseY = _height + 1.55f;
            _statusRoot = new GameObject("StatusBadge3D").transform;
            _statusRoot.SetParent(transform, false);
            _statusRoot.localPosition = new Vector3(0f, _statusBaseY, 0f);

            // 1. World-space 3D Construction Progress Bar
            _progressBarGroup = new GameObject("ProgressBar3D");
            _progressBarGroup.transform.SetParent(_statusRoot, false);
            CreatePart(_progressBarGroup.transform, "Bg", Vector3.zero, new Vector3(2.4f, 0.34f, 0.14f), _anthraciteMat);
            var fillGo = CreatePart(_progressBarGroup.transform, "Fill", new Vector3(0f, 0f, -0.04f), new Vector3(2.24f, 0.22f, 0.14f), _safetyYellowMat);
            _progressFillTransform = fillGo.transform;

            // 2. Floating 3D Status Beacon (diamond / package indicator)
            _beaconGroup = new GameObject("Beacon3D");
            _beaconGroup.transform.SetParent(_statusRoot, false);
            var core = CreatePart(_beaconGroup.transform, "BeaconCore", Vector3.zero, new Vector3(0.72f, 0.72f, 0.72f), _safetyYellowMat);
            core.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            _beaconRenderer = core.GetComponent<Renderer>();
            if (_beaconRenderer != null && _safetyYellowMat != null && Application.isPlaying)
            {
                _beaconRuntimeMat = IndustrialTextureFactory.CreateEmissiveClone(_safetyYellowMat, Color.white);
                _beaconRenderer.sharedMaterial = _beaconRuntimeMat;
            }

            UpdateStatusBadgeVisuals();
        }

        private void UpdateStatusBadgeVisuals()
        {
            if (_statusRoot == null) return;

            bool showProgress = _beaconState == BuildingStatusBeaconState.ConstructionProgress && !IsRoofOpen;
            bool showBeacon = _beaconState != BuildingStatusBeaconState.None
                && _beaconState != BuildingStatusBeaconState.ConstructionProgress
                && !IsRoofOpen;

            if (_progressBarGroup != null)
            {
                _progressBarGroup.SetActive(showProgress);
                if (showProgress && _progressFillTransform != null)
                {
                    float w = Mathf.Max(0.08f, 2.24f * _constructionProgress01);
                    _progressFillTransform.localScale = new Vector3(w, 0.22f, 0.14f);
                    _progressFillTransform.localPosition = new Vector3(-1.12f + w * 0.5f, 0f, -0.04f);
                }
            }

            if (_beaconGroup != null)
            {
                _beaconGroup.SetActive(showBeacon);
                if (showBeacon && _beaconRuntimeMat != null)
                {
                    Color col = _beaconState switch
                    {
                        BuildingStatusBeaconState.ProductionRunning => new Color(0.32f, 0.88f, 0.42f),
                        BuildingStatusBeaconState.MissingRawMaterials => new Color(1.00f, 0.56f, 0.14f),
                        BuildingStatusBeaconState.ReadyToDeliver => new Color(1.00f, 0.84f, 0.22f),
                        BuildingStatusBeaconState.StrikeAlert => new Color(0.95f, 0.22f, 0.20f),
                        _ => Color.white
                    };
                    _beaconRuntimeMat.color = col;
                    IndustrialTextureFactory.SetEmission(_beaconRuntimeMat, col * 1.45f);
                }
            }
        }

        private void LateUpdate()
        {
            if (_statusRoot == null) return;
            bool active = _beaconState != BuildingStatusBeaconState.None && !IsRoofOpen;
            if (!active) return;

            float t = Time.unscaledTime;
            float extraHeight = _currentLevel >= 2 && DefinitionId == "production" ? 1.15f : 0f;
            float bob = _beaconState == BuildingStatusBeaconState.ConstructionProgress ? 0f : Mathf.Sin(t * 3.1f) * 0.18f;
            _statusRoot.localPosition = new Vector3(0f, _statusBaseY + extraHeight + bob, 0f);

            var cam = UnityEngine.Camera.main;
            if (cam != null && _progressBarGroup != null && _progressBarGroup.activeSelf)
            {
                _progressBarGroup.transform.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
            }

            if (_beaconGroup != null && _beaconGroup.activeSelf)
            {
                _beaconGroup.transform.Rotate(Vector3.up, 72f * Time.unscaledDeltaTime, Space.World);
                float pulse = _beaconState == BuildingStatusBeaconState.StrikeAlert || _beaconState == BuildingStatusBeaconState.MissingRawMaterials
                    ? 1f + Mathf.Sin(t * 6.5f) * 0.14f
                    : 1f;
                _beaconGroup.transform.localScale = Vector3.one * pulse;
            }
        }

        private void OnDestroy()
        {
            if (_beaconRuntimeMat != null)
            {
                Destroy(_beaconRuntimeMat);
            }
        }

        public void SetRoofOpen(bool open)
        {
            if (!SupportsRoofCutaway) open = false;
            IsRoofOpen = open;
            RefreshRoofAndUpgradeVisibility();
        }

        public void SyncInteriorMachines(int machineCount, int activeStaffedCount)
        {
            if (_interiorMachineSlots.Count == 0) return;
            for (int i = 0; i < _interiorMachineSlots.Count; i++)
            {
                bool show = i < machineCount;
                _interiorMachineSlots[i].SetActive(show);
                if (show && i < _machineStatusRenderers.Count && _machineStatusRenderers[i] != null)
                {
                    _machineStatusRenderers[i].sharedMaterial = i < activeStaffedCount ? _foliageGreenMat : _safetyYellowMat;
                }
            }
        }

        private void RefreshRoofAndUpgradeVisibility()
        {
            int s = (int)_currentStage;
            bool completed = _currentStage == ConstructionStage.Completed;

            if (_usesRealModel && _realModelRoot != null)
            {
                bool showModel = s >= (int)ConstructionStage.Walls && !IsRoofOpen;
                _realModelRoot.SetActive(showModel);
                if (showModel)
                {
                    float yRise = _currentStage switch
                    {
                        ConstructionStage.Walls => 0.48f,
                        ConstructionStage.RoofAndWindows => 0.78f,
                        ConstructionStage.IndustrialDetails => 0.94f,
                        _ => 1.0f
                    };
                    _realModelRoot.transform.localScale = new Vector3(1f, yRise, 1f);
                }

                if (_columnsGroup != null)
                {
                    // Hide steel framing once real 3D building stands completed
                    _columnsGroup.SetActive(s >= (int)ConstructionStage.SteelColumns && !completed);
                }
                if (_interiorGroup != null) _interiorGroup.SetActive(completed && IsRoofOpen);
                UpdateStatusBadgeVisuals();
                return;
            }

            bool showRoof = s >= (int)ConstructionStage.RoofAndWindows && !IsRoofOpen;
            bool showDetails = s >= (int)ConstructionStage.IndustrialDetails && !IsRoofOpen;

            if (_roofWindowsGroup != null) _roofWindowsGroup.SetActive(showRoof);
            if (_detailsGroup != null) _detailsGroup.SetActive(showDetails);
            if (_interiorGroup != null) _interiorGroup.SetActive(completed && IsRoofOpen);
            UpdateStatusBadgeVisuals();

            foreach (var kvp in _levelUpgradeGroups)
            {
                if (kvp.Value != null)
                {
                    kvp.Value.SetActive(completed && _currentLevel >= kvp.Key && !IsRoofOpen);
                }
            }
        }

        private GameObject CreateGroup(string groupName)
        {
            var go = new GameObject(groupName);
            go.transform.SetParent(transform, false);
            return go;
        }

        private static GameObject CreatePart(Transform parent, string partName, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;

            if (go.TryGetComponent<Collider>(out var col))
            {
                Destroy(col);
            }

            if (go.TryGetComponent<Renderer>(out var rend) && mat != null)
            {
                rend.sharedMaterial = mat;
            }
            return go;
        }
    }
}
