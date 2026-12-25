using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Procedural 5x-scale organic Organized Industrial Zone (OSB) metropolis surrounding the player's parcels.
    /// Strict zero-overlap architectural guarantees:
    /// - Zero roads or bridges ever pass over or through any building.
    /// - Zero buildings ever touch or sit buried inside any hill slope.
    /// - Zero chopped-off dead-end road stubs at map edges (all avenues terminate cleanly at perimeter boulevards).
    /// - Closed 360-degree curved outer Ring Parkway in its own green corridor + 8 landscaped roundabouts
    ///   + meandering curved industrial canal with arched bridges + pine-forested valley hills with hilltop wind turbines.
    /// - Natural un-tinted Kenney building materials & wooded green player reserve lots with purchase clearing animation.
    /// </summary>
    public sealed class IndustrialEnvironmentBuilder : MonoBehaviour
    {
        private readonly struct RoadSpec
        {
            public readonly string Name;
            public readonly float Center;
            public readonly float Width;

            public RoadSpec(string name, float center, float width)
            {
                Name = name;
                Center = center;
                Width = width;
            }
        }

        private readonly struct HillSpec
        {
            public readonly Vector3 Center;
            public readonly float RadiusX;
            public readonly float RadiusZ;
            public readonly float PeakHeight;
            public readonly int Seed;
            public readonly bool WithWindTurbines;

            public HillSpec(Vector3 center, float rx, float rz, float h, int seed, bool withWindTurbines = false)
            {
                Center = center;
                RadiusX = rx;
                RadiusZ = rz;
                PeakHeight = h;
                Seed = seed;
                WithWindTurbines = withWindTurbines;
            }
        }

        private sealed class ReserveNatureItem
        {
            public Transform Transform;
            public Vector3 WorldPos;
            public bool Cleared;
        }

        // Clean bounded avenue grid (no dangling outer stubs!)
        // Horizontal avenues span strictly from Road_W3 (-108) to Road_E3 (+164.5)
        private static readonly RoadSpec[] HorizontalAvenues =
        {
            new RoadSpec("Road_S3", -99f, 7f),
            new RoadSpec("Road_S2", -68f, 7f),
            new RoadSpec("Road_S1", -37f, 7f),
            new RoadSpec("Road_SouthMain", -6f, 7f),
            new RoadSpec("Road_MidBoulevard", 23.75f, 7.5f),
            new RoadSpec("Road_NorthOuter", 55f, 7f),
            new RoadSpec("Road_N1", 86f, 7f),
            new RoadSpec("Road_N2", 117f, 7f),
            new RoadSpec("Road_N3", 148f, 7f)
        };

        // Vertical avenues span strictly from Road_S3 (-99) to Road_N3 (+148)
        // Wide gap [100..161] is the meandering Curved Industrial Canal & Waterfront Parkway!
        private static readonly RoadSpec[] VerticalAvenues =
        {
            new RoadSpec("Road_W3", -108f, 7f),
            new RoadSpec("Road_W2", -74f, 7f),
            new RoadSpec("Road_W1", -40f, 7f),
            new RoadSpec("Road_WestMain", -6f, 7f),
            new RoadSpec("Road_EastMain", 62.5f, 7f),
            new RoadSpec("Road_E1", 96.5f, 7f),
            new RoadSpec("Road_E3", 164.5f, 7f)
        };

        // 8 Landscaped Circular Roundabouts at major interior junctions
        private static readonly Vector2[] RoundaboutCenters =
        {
            new Vector2(-40f, -6f),
            new Vector2(-40f, 23.75f),
            new Vector2(-40f, 55f),
            new Vector2(96.5f, -6f),
            new Vector2(96.5f, 23.75f),
            new Vector2(96.5f, 55f),
            new Vector2(-74f, -37f),
            new Vector2(-74f, 86f)
        };

        // Rolling pine-forested valley rim hills positioned STRICTLY OUTSIDE the Ring Parkway (zero overlap with roads/buildings/canal!)
        private static readonly HillSpec[] ValleyHills =
        {
            // West Valley Rim (max skirt reaches X ~ -158, 17m clear of Ring Parkway at X = -136)
            new HillSpec(new Vector3(-212f, 0f,  155f), 44f, 48f, 16.5f, 11, withWindTurbines: true),
            new HillSpec(new Vector3(-214f, 0f,   56f), 44f, 52f, 14.5f, 19, withWindTurbines: true),
            new HillSpec(new Vector3(-212f, 0f,  -44f), 44f, 50f, 15.0f, 23, withWindTurbines: false),
            new HillSpec(new Vector3(-208f, 0f, -142f), 44f, 48f, 16.0f, 29, withWindTurbines: true),

            // North Valley Rim (max skirt reaches Z ~ +193, 13m clear of Ring Parkway at Z = +175; leaves X=[108..154] Canal Gap open!)
            new HillSpec(new Vector3(-134f, 0f, 242f), 46f, 40f, 15.5f, 31, withWindTurbines: true),
            new HillSpec(new Vector3( -44f, 0f, 244f), 48f, 40f, 14.0f, 37, withWindTurbines: true),
            new HillSpec(new Vector3(  44f, 0f, 242f), 46f, 40f, 15.0f, 41, withWindTurbines: false),
            new HillSpec(new Vector3( 212f, 0f, 240f), 46f, 42f, 16.0f, 43, withWindTurbines: true),

            // East Valley Rim (max skirt reaches X ~ +214, 16m clear of Ring Parkway at X = +194)
            new HillSpec(new Vector3( 268f, 0f,  144f), 44f, 48f, 15.5f, 53, withWindTurbines: true),
            new HillSpec(new Vector3( 270f, 0f,   46f), 44f, 52f, 13.5f, 59, withWindTurbines: false),
            new HillSpec(new Vector3( 268f, 0f,  -52f), 44f, 50f, 14.5f, 61, withWindTurbines: true),
            new HillSpec(new Vector3( 264f, 0f, -148f), 44f, 48f, 15.0f, 67, withWindTurbines: false),

            // South Valley Rim (max skirt reaches Z ~ -147, 15m clear of Ring Parkway at Z = -127; leaves Canal Gap open!)
            new HillSpec(new Vector3(-130f, 0f, -196f), 46f, 40f, 14.5f, 71, withWindTurbines: false),
            new HillSpec(new Vector3( -40f, 0f, -198f), 48f, 40f, 13.5f, 79, withWindTurbines: false),
            new HillSpec(new Vector3(  48f, 0f, -196f), 44f, 40f, 14.0f, 83, withWindTurbines: true),
            new HillSpec(new Vector3( 206f, 0f, -194f), 44f, 42f, 15.5f, 89, withWindTurbines: false),

            // Two small, strictly-bounded Waterfront Park Berms nestled inside the wide Canal greenbelt
            new HillSpec(new Vector3(110f, 0f,  70.5f), 6.5f, 6.0f, 2.0f, 97, withWindTurbines: false),
            new HillSpec(new Vector3(150f, 0f, -21.5f), 6.5f, 6.0f, 2.0f, 103, withWindTurbines: false)
        };

        private const float GridXMin = -108f;
        private const float GridXMax = 164.5f;
        private const float GridZMin = -99f;
        private const float GridZMax = 148f;
        private const float GridHalfRoad = 3.5f;

        private const float RoundaboutOuterRadius = 7.4f;
        private const float RoundaboutInnerRadius = 3.2f;
        private const float CanalWaterWidth = 14.5f;

        [Header("Zone Layout")]
        [SerializeField] private float _cellSize = 4f;
        [SerializeField] private bool _buildOnAwake = true;

        [Header("Shared URP Palette Materials")]
        [SerializeField] private Material _asphaltMaterial;
        [SerializeField] private Material _roadWhiteMaterial;
        [SerializeField] private Material _grassMaterial;
        [SerializeField] private Material _concreteMaterial;
        [SerializeField] private Material _safetyYellowMaterial;
        [SerializeField] private Material _anthraciteMaterial;
        [SerializeField] private Material _steelBlueMaterial;
        [SerializeField] private Material _accentOrangeMaterial;
        [SerializeField] private Material _woodTrunkMaterial;
        [SerializeField] private Material _glassMaterial;

        [Header("Real 3D Environment Prefabs (Kenney — Optional Fallback)")]
        [SerializeField] private GameObject[] _treePrefabs;
        [SerializeField] private GameObject[] _bushPrefabs;
        [SerializeField] private GameObject _streetLampPrefab;
        [SerializeField] private GameObject _doubleLampPrefab;
        [SerializeField] private GameObject _trafficLightPrefab;
        [SerializeField] private GameObject _windTurbinePrefab;
        [SerializeField] private GameObject[] _neighborBuildingPrefabs;
        [SerializeField] private GameObject[] _scenicPropPrefabs;

        private int _treeSpawnCounter;
        private int _neighborSpawnCounter;

        private Transform _envRoot;
        private Transform _reserveNatureRoot;
        private readonly List<Light> _streetLampLights = new List<Light>();
        private readonly List<ReserveNatureItem> _reserveNatureItems = new List<ReserveNatureItem>();
        private readonly List<Vector3[]> _closedRingHighwayLanes = new List<Vector3[]>();
        private readonly List<Vector3[]> _roundaboutTrafficLoops = new List<Vector3[]>();
        private Vector3[] _ringParkwayCenterline;

        private Material _lampEmissiveMat;
        private Material _runtimeWindowMat;
        private Material _runtimeAsphaltMat;
        private Material _runtimeConcreteMat;
        private Material _runtimeGrassMat;
        private Material _runtimeHillGrassMat;
        private Material _runtimeWaterMat;
        private Material _runtimeSteelMat;
        private Material _runtimeOrangeMat;
        private Material _runtimeDustMat;

        public IReadOnlyList<Light> StreetLampLights => _streetLampLights;
        public Material StreetLampEmissiveMaterial => _lampEmissiveMat;
        public Material RuntimeWindowMaterial => _runtimeWindowMat;
        public IReadOnlyList<Vector3[]> ClosedRingHighwayLanes => _closedRingHighwayLanes;
        public IReadOnlyList<Vector3[]> RoundaboutTrafficLoops => _roundaboutTrafficLoops;
        public static IReadOnlyList<Vector2> GetRoundaboutCenters() => RoundaboutCenters;

        public static float SampleCanalCenterX(float z) => 130.5f + Mathf.Sin(z * 0.022f) * 12.5f;

        private void Awake()
        {
            if (_buildOnAwake)
            {
                RebuildEnvironment();
            }
        }

        public void ConfigureMaterials(
            Material asphalt,
            Material roadWhite,
            Material grass,
            Material concrete,
            Material safetyYellow,
            Material anthracite,
            Material steelBlue,
            Material accentOrange,
            Material woodTrunk,
            Material glass)
        {
            _asphaltMaterial = asphalt;
            _roadWhiteMaterial = roadWhite;
            _grassMaterial = grass;
            _concreteMaterial = concrete;
            _safetyYellowMaterial = safetyYellow;
            _anthraciteMaterial = anthracite;
            _steelBlueMaterial = steelBlue;
            _accentOrangeMaterial = accentOrange;
            _woodTrunkMaterial = woodTrunk;
            _glassMaterial = glass;
        }

        public void ConfigurePrefabs(
            GameObject[] treePrefabs,
            GameObject streetLampPrefab,
            GameObject[] neighborBuildingPrefabs,
            GameObject[] scenicPropPrefabs,
            GameObject[] bushPrefabs = null,
            GameObject doubleLampPrefab = null,
            GameObject trafficLightPrefab = null,
            GameObject windTurbinePrefab = null)
        {
            _treePrefabs = treePrefabs;
            _streetLampPrefab = streetLampPrefab;
            _neighborBuildingPrefabs = neighborBuildingPrefabs;
            _scenicPropPrefabs = scenicPropPrefabs;
            if (bushPrefabs != null) _bushPrefabs = bushPrefabs;
            if (doubleLampPrefab != null) _doubleLampPrefab = doubleLampPrefab;
            if (trafficLightPrefab != null) _trafficLightPrefab = trafficLightPrefab;
            if (windTurbinePrefab != null) _windTurbinePrefab = windTurbinePrefab;
        }

        [ContextMenu("Rebuild Industrial Environment")]
        public void RebuildEnvironment()
        {
            if (_envRoot != null)
            {
                if (Application.isPlaying) Destroy(_envRoot.gameObject);
                else DestroyImmediate(_envRoot.gameObject);
            }

            _streetLampLights.Clear();
            _reserveNatureItems.Clear();
            _closedRingHighwayLanes.Clear();
            _roundaboutTrafficLoops.Clear();
            _ringParkwayCenterline = null;
            _treeSpawnCounter = 0;
            _neighborSpawnCounter = 0;

            SetupMaterials();

            _envRoot = new GameObject("IndustrialZoneEnvironment").transform;
            _envRoot.SetParent(transform, false);

            // 1. 5.5x-Expanded Lush Grass Valley Floor (560m x 520m = 291,200 m², top at Y = -0.06)
            CreateBox("WorldBaseGrassPlane", new Vector3(28f, -0.16f, 24.5f), new Vector3(560f, 0.2f, 520f), _runtimeGrassMat);

            // 2. Rolling Low-Poly Valley Rim Hills & Hilltop Wind Turbines (strictly outside all roads & buildings!)
            BuildRollingHillsAndForests();

            // 3. Meandering Curved Industrial Canal flowing naturally between the North & South Valley Hills
            BuildIndustrialCanal();

            // 4. Clean Bounded Avenue Grid (zero dangling outer stubs, clean arched bridges over the canal!)
            for (int i = 0; i < HorizontalAvenues.Length; i++)
            {
                bool isOuterSouth = i == 0;
                bool isOuterNorth = i == HorizontalAvenues.Length - 1;
                BuildHorizontalRoadWithBridges(HorizontalAvenues[i], isOuterSouth, isOuterNorth);
            }

            for (int i = 0; i < VerticalAvenues.Length; i++)
            {
                bool isOuterWest = i == 0;
                bool isOuterEast = i == VerticalAvenues.Length - 1;
                BuildVerticalRoad(VerticalAvenues[i], isOuterWest, isOuterEast);
            }

            // 5. Eight Landscaped Circular Roundabouts + Orbiting Traffic Loops
            BuildRoundabouts();

            // 6. Closed 360° Curved Outer Ring Parkway (dedicated tree-lined green corridor, arched bridges over canal, ZERO buildings underneath!)
            BuildClosedCurvedRingParkway();

            // 7. Zebra Crosswalks & Realistic Traffic Lights at core junctions
            BuildCrosswalksAndTrafficLights();

            // 8. Core Player Strip Boulevard Landscaping (trees, bushes, curved streetlamps)
            BuildCoreBoulevardLandscaping();

            // 9. Wooded Green Unpurchased Player Reserve Meadows (Exp1..3, F2, F3, F4, central greenbelt)
            BuildWoodedPlayerReserveMeadows();

            // 10. Populate ALL valid industrial city blocks (strictly validated clear of hills, canal, roundabouts & Ring Parkway!)
            PopulateMetropolisBlocks();
        }

        private void SetupMaterials()
        {
            _runtimeAsphaltMat = IndustrialTextureFactory.GetTexturedAsphalt(_asphaltMaterial);
            _runtimeConcreteMat = IndustrialTextureFactory.GetTexturedConcrete(_concreteMaterial);
            _runtimeGrassMat = IndustrialTextureFactory.GetTexturedGrass(_grassMaterial);
            _runtimeSteelMat = IndustrialTextureFactory.GetTexturedCorrugatedWall(_steelBlueMaterial);
            _runtimeOrangeMat = IndustrialTextureFactory.GetTexturedCorrugatedWall(_accentOrangeMaterial);

            EnableInstancing(_runtimeAsphaltMat);
            EnableInstancing(_runtimeConcreteMat);
            EnableInstancing(_runtimeGrassMat);
            EnableInstancing(_runtimeSteelMat);
            EnableInstancing(_runtimeOrangeMat);
            EnableInstancing(_safetyYellowMaterial);
            EnableInstancing(_roadWhiteMaterial);
            EnableInstancing(_anthraciteMaterial);

            _runtimeHillGrassMat = new Material(_grassMaterial != null ? _grassMaterial : _runtimeGrassMat);
            _runtimeHillGrassMat.name = "M_RuntimeHillGrass";
            _runtimeHillGrassMat.enableInstancing = true;
            if (_runtimeHillGrassMat.HasProperty("_BaseColor"))
            {
                _runtimeHillGrassMat.SetColor("_BaseColor", new Color(0.42f, 0.72f, 0.30f, 1f));
            }

            _runtimeWaterMat = new Material(_steelBlueMaterial != null ? _steelBlueMaterial : _glassMaterial);
            _runtimeWaterMat.name = "M_RuntimeCanalWater";
            _runtimeWaterMat.enableInstancing = true;
            if (_runtimeWaterMat.HasProperty("_BaseMap")) _runtimeWaterMat.SetTexture("_BaseMap", null);
            if (_runtimeWaterMat.HasProperty("_BaseColor"))
            {
                _runtimeWaterMat.SetColor("_BaseColor", new Color(0.10f, 0.52f, 0.76f, 1f));
            }
            if (_runtimeWaterMat.HasProperty("_Smoothness")) _runtimeWaterMat.SetFloat("_Smoothness", 0.90f);
            if (_runtimeWaterMat.HasProperty("_Metallic")) _runtimeWaterMat.SetFloat("_Metallic", 0.08f);

            _runtimeDustMat = new Material(_concreteMaterial != null ? _concreteMaterial : _woodTrunkMaterial);
            _runtimeDustMat.name = "M_RuntimeClearingDust";
            _runtimeDustMat.enableInstancing = true;
            if (_runtimeDustMat.HasProperty("_BaseColor"))
            {
                _runtimeDustMat.SetColor("_BaseColor", new Color(0.84f, 0.77f, 0.64f, 1f));
            }

            if (Application.isPlaying)
            {
                _lampEmissiveMat = IndustrialTextureFactory.CreateEmissiveClone(_safetyYellowMaterial, new Color(0.95f, 0.80f, 0.35f, 1f));
                _runtimeWindowMat = IndustrialTextureFactory.CreateEmissiveClone(_glassMaterial, new Color(0.62f, 0.82f, 0.90f, 1f));
                EnableInstancing(_lampEmissiveMat);
                EnableInstancing(_runtimeWindowMat);
            }
            else
            {
                _lampEmissiveMat = _safetyYellowMaterial;
                _runtimeWindowMat = _glassMaterial;
            }
        }

        // ==================== WOODED RESERVE PARCELS & LAND CLEARING ANIMATION ====================

        private void BuildWoodedPlayerReserveMeadows()
        {
            _reserveNatureRoot = new GameObject("WoodedPlayerReserveMeadows").transform;
            _reserveNatureRoot.SetParent(_envRoot, false);

            var reserveZones = new Rect[]
            {
                new Rect(16f, 0f, 8f, 16f),    // Exp1 (2x4)
                new Rect(24f, 0f, 8f, 16f),    // Exp2 (2x4)
                new Rect(32f, 0f, 8f, 16f),    // Exp3 (2x4)
                new Rect(40f, 0f, 16f, 16f),   // Factory #2 (4x4)
                new Rect(0f, 32f, 16f, 16f),   // Factory #3 (4x4)
                new Rect(16f, 32f, 24f, 16f),  // Row 2 Central Greenbelt Park
                new Rect(40f, 32f, 16f, 16f)   // Factory #4 (4x4)
            };

            for (int zIdx = 0; zIdx < reserveZones.Length; zIdx++)
            {
                PopulateWoodedMeadowRect(reserveZones[zIdx], zIdx);
            }
        }

        private void PopulateWoodedMeadowRect(Rect rect, int zoneSeed)
        {
            float inset = 1.0f;
            Vector3[] corners =
            {
                new Vector3(rect.xMin + inset, 0.25f, rect.yMin + inset),
                new Vector3(rect.xMax - inset, 0.25f, rect.yMin + inset),
                new Vector3(rect.xMin + inset, 0.25f, rect.yMax - inset),
                new Vector3(rect.xMax - inset, 0.25f, rect.yMax - inset)
            };
            for (int c = 0; c < corners.Length; c++)
            {
                var stake = CreateBoxReturn(_reserveNatureRoot, $"LotStake_{zoneSeed}_{c}", corners[c], new Vector3(0.22f, 0.65f, 0.22f), _woodTrunkMaterial);
                _reserveNatureItems.Add(new ReserveNatureItem { Transform = stake.transform, WorldPos = corners[c] });
            }

            int cols = Mathf.Max(2, Mathf.RoundToInt(rect.width / 4.2f));
            int rows = Mathf.Max(3, Mathf.RoundToInt(rect.height / 4.2f));
            float stepX = (rect.width - 2.4f) / cols;
            float stepZ = (rect.height - 2.4f) / rows;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int h = ComputeBlockHash(zoneSeed * 17 + c, r * 13 + zoneSeed);
                    if (h % 5 == 0) continue;

                    float jitterX = ((h % 100) / 100f - 0.5f) * stepX * 0.55f;
                    float jitterZ = (((h / 100) % 100) / 100f - 0.5f) * stepZ * 0.55f;
                    float wx = Mathf.Clamp(rect.xMin + 1.4f + (c + 0.5f) * stepX + jitterX, rect.xMin + 1.1f, rect.xMax - 1.1f);
                    float wz = Mathf.Clamp(rect.yMin + 1.4f + (r + 0.5f) * stepZ + jitterZ, rect.yMin + 1.1f, rect.yMax - 1.1f);
                    Vector3 pos = new Vector3(wx, -0.06f, wz);

                    GameObject itemGo = (h % 3 == 0 && _bushPrefabs != null && _bushPrefabs.Length > 0)
                        ? SpawnBush(_reserveNatureRoot, pos, 0.85f + (h % 4) * 0.14f, (h * 37f) % 360f)
                        : SpawnTree(_reserveNatureRoot, pos, 0.85f + (h % 5) * 0.10f);

                    if (itemGo != null)
                    {
                        _reserveNatureItems.Add(new ReserveNatureItem { Transform = itemGo.transform, WorldPos = pos });
                    }
                }
            }
        }

        public void ClearReserveParcel(Rect worldRect, bool animate)
        {
            var toClear = new List<ReserveNatureItem>();
            float pad = 0.45f;
            for (int i = 0; i < _reserveNatureItems.Count; i++)
            {
                var item = _reserveNatureItems[i];
                if (item.Cleared || item.Transform == null) continue;
                if (item.WorldPos.x >= worldRect.xMin - pad && item.WorldPos.x <= worldRect.xMax + pad &&
                    item.WorldPos.z >= worldRect.yMin - pad && item.WorldPos.z <= worldRect.yMax + pad)
                {
                    item.Cleared = true;
                    toClear.Add(item);
                }
            }

            if (toClear.Count == 0) return;

            if (!animate || !Application.isPlaying)
            {
                for (int i = 0; i < toClear.Count; i++)
                {
                    if (toClear[i].Transform != null)
                    {
                        if (Application.isPlaying) Destroy(toClear[i].Transform.gameObject);
                        else DestroyImmediate(toClear[i].Transform.gameObject);
                    }
                }
                return;
            }

            StartCoroutine(AnimateReserveClearingCoroutine(toClear, worldRect));
        }

        private IEnumerator AnimateReserveClearingCoroutine(List<ReserveNatureItem> items, Rect worldRect)
        {
            var startScales = new Vector3[items.Count];
            var startRots = new Quaternion[items.Count];
            var delays = new float[items.Count];

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Transform != null)
                {
                    startScales[i] = items[i].Transform.localScale;
                    startRots[i] = items[i].Transform.localRotation;
                }
                float nx = Mathf.InverseLerp(worldRect.xMin, worldRect.xMax, items[i].WorldPos.x);
                delays[i] = nx * 0.35f + (i % 4) * 0.04f;
            }

            var puffs = new List<(Transform tf, Vector3 vel, float delay, float startScale)>();
            var puffHolder = new GameObject("ParcelClearingDustFX").transform;
            puffHolder.SetParent(_envRoot, false);

            for (int i = 0; i < items.Count; i += 2)
            {
                Vector3 basePos = items[i].WorldPos + Vector3.up * 0.35f;
                for (int p = 0; p < 2; p++)
                {
                    Material mat = (p == 0) ? _runtimeDustMat : _runtimeGrassMat;
                    var go = CreateBoxReturn(puffHolder, "ClearPuff", basePos + new Vector3((p - 0.5f) * 0.7f, 0f, (i % 3 - 1) * 0.4f), Vector3.zero, mat);
                    Vector3 vel = new Vector3(((i + p) % 3 - 1) * 1.1f, 2.2f + p * 0.9f, ((i * 2 + p) % 3 - 1) * 1.1f);
                    puffs.Add((go.transform, vel, delays[i] + 0.12f, 0.55f + p * 0.25f));
                }
            }

            float elapsed = 0f;
            const float totalDuration = 1.25f;

            while (elapsed < totalDuration)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;

                for (int i = 0; i < items.Count; i++)
                {
                    var tf = items[i].Transform;
                    if (tf == null) continue;
                    float localT = (elapsed - delays[i]) / 0.42f;
                    if (localT <= 0f) continue;

                    if (localT >= 1f)
                    {
                        tf.gameObject.SetActive(false);
                        continue;
                    }

                    float scaleFactor = localT < 0.22f
                        ? Mathf.Lerp(1f, 1.14f, localT / 0.22f)
                        : Mathf.Lerp(1.14f, 0f, Mathf.SmoothStep(0f, 1f, (localT - 0.22f) / 0.78f));
                    tf.localScale = startScales[i] * scaleFactor;
                    tf.localRotation = startRots[i] * Quaternion.Euler(localT * 18f, 0f, localT * 12f);
                }

                for (int i = 0; i < puffs.Count; i++)
                {
                    var pf = puffs[i];
                    if (pf.tf == null) continue;
                    float localT = (elapsed - pf.delay) / 0.68f;
                    if (localT <= 0f || localT >= 1f)
                    {
                        pf.tf.localScale = Vector3.zero;
                        continue;
                    }
                    pf.tf.position += pf.vel * dt * (1f - localT * 0.55f);
                    pf.tf.Rotate(65f * dt, 95f * dt, 45f * dt);
                    pf.tf.localScale = Vector3.one * (Mathf.Sin(localT * Mathf.PI) * pf.startScale);
                }

                yield return null;
            }

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Transform != null) Destroy(items[i].Transform.gameObject);
            }
            if (puffHolder != null) Destroy(puffHolder.gameObject);
        }

        // ==================== ORGANIC VALLEY HILLS, CANAL, CURVED RING PARKWAY & ROUNDABOUTS ====================

        private void BuildRollingHillsAndForests()
        {
            var hillsRoot = new GameObject("ValleyHillsAndForests").transform;
            hillsRoot.SetParent(_envRoot, false);

            for (int i = 0; i < ValleyHills.Length; i++)
            {
                var h = ValleyHills[i];
                ProceduralRoadMeshBuilder.BuildSculptedHill(
                    hillsRoot,
                    $"Hill_{i}",
                    h.Center,
                    h.RadiusX,
                    h.RadiusZ,
                    h.PeakHeight,
                    h.Seed,
                    _runtimeHillGrassMat);

                int treeCount = h.PeakHeight > 8f ? 18 : 4;
                for (int t = 0; t < treeCount; t++)
                {
                    int th = ComputeBlockHash(i * 31 + t, h.Seed + t * 7);
                    float ang = (th % 360) * Mathf.Deg2Rad;
                    float radial = 0.18f + ((th / 360) % 58) / 100f;
                    float wx = h.Center.x + Mathf.Cos(ang) * h.RadiusX * radial;
                    float wz = h.Center.z + Mathf.Sin(ang) * h.RadiusZ * radial;
                    if (IsNearCanal(wx, wz, 5.5f)) continue;

                    float wy = ProceduralRoadMeshBuilder.SampleHillHeight(h.Center, h.RadiusX, h.RadiusZ, h.PeakHeight, h.Seed, wx, wz);
                    SpawnTree(hillsRoot, new Vector3(wx, wy - 0.12f, wz), 1.05f + (th % 4) * 0.18f);
                }

                if (h.WithWindTurbines && _windTurbinePrefab != null)
                {
                    int turbineCount = h.PeakHeight >= 15.5f ? 3 : 2;
                    for (int w = 0; w < turbineCount; w++)
                    {
                        float offsetX = (w - (turbineCount - 1) * 0.5f) * 16f;
                        float offsetZ = ((w % 2) - 0.5f) * 9f;
                        float wx = h.Center.x + offsetX;
                        float wz = h.Center.z + offsetZ;
                        float wy = ProceduralRoadMeshBuilder.SampleHillHeight(h.Center, h.RadiusX, h.RadiusZ, h.PeakHeight, h.Seed, wx, wz);
                        var wt = ModelAutoFitUtility.InstantiateUniformHeight(
                            _windTurbinePrefab,
                            hillsRoot,
                            $"RidgeWindTurbine_{i}_{w}",
                            new Vector3(wx, wy - 0.15f, wz),
                            targetHeight: 15.5f,
                            yawDegrees: -45f + (w * 15f));
                        ModelAutoFitUtility.EnableInstancingRecursive(wt);
                    }
                }
            }
        }

        private void BuildIndustrialCanal()
        {
            var pts = new List<Vector3>();
            for (float z = -234f; z <= 284f; z += 10f)
            {
                pts.Add(new Vector3(SampleCanalCenterX(z), 0f, z));
            }

            ProceduralRoadMeshBuilder.BuildCurvedCanal(
                _envRoot,
                "CurvedIndustrialCanal",
                pts.ToArray(),
                CanalWaterWidth,
                _runtimeWaterMat,
                _runtimeConcreteMat);

            // Waterside trees lining the curved green embankments cleanly clear of every bridge!
            for (float z = -145f; z <= 195f; z += 15f)
            {
                if (IsNearAnyHorizontalRoad(z, 9.5f)) continue;
                if (Mathf.Abs(z - 175f) < 11f || Mathf.Abs(z - (-126f)) < 11f) continue; // clear of Ring Parkway bridges
                float cx = SampleCanalCenterX(z);
                float bankDist = CanalWaterWidth * 0.5f + 3.2f;
                SpawnTree(_envRoot, new Vector3(cx - bankDist, -0.06f, z), 0.96f);
                SpawnTree(_envRoot, new Vector3(cx + bankDist, -0.06f, z + 5.5f), 0.94f);
            }
        }

        private void BuildRoundabouts()
        {
            for (int i = 0; i < RoundaboutCenters.Length; i++)
            {
                Vector2 rc = RoundaboutCenters[i];
                var rb = ProceduralRoadMeshBuilder.BuildRoundabout(
                    _envRoot,
                    $"Roundabout_{i}",
                    new Vector3(rc.x, 0f, rc.y),
                    RoundaboutInnerRadius,
                    RoundaboutOuterRadius,
                    _runtimeAsphaltMat,
                    _runtimeConcreteMat,
                    _roadWhiteMaterial,
                    _runtimeGrassMat);

                SpawnTree(rb, new Vector3(0.7f, 0.05f, 0.5f), 0.95f);
                SpawnBush(rb, new Vector3(-1.1f, 0.05f, -0.8f), 1.0f, 35f);
                SpawnBush(rb, new Vector3(0.9f, 0.05f, -1.0f), 0.85f, 140f);
                if (_doubleLampPrefab != null)
                {
                    var dl = ModelAutoFitUtility.InstantiateGroundedAtOrigin(_doubleLampPrefab, rb, "CenterLamp", new Vector3(-0.6f, 0.05f, 0.4f), targetHeight: 4.8f, yawDegrees: 45f);
                    ModelAutoFitUtility.EnableInstancingRecursive(dl);
                }

                var loopPts = ProceduralRoadMeshBuilder.BuildCirclePoints(new Vector3(rc.x, 0.02f, rc.y), (RoundaboutInnerRadius + RoundaboutOuterRadius) * 0.5f, 24);
                _roundaboutTrafficLoops.Add(loopPts);
            }
        }

        private void BuildClosedCurvedRingParkway()
        {
            // Seamless CLOSED 360° Curved Outer Ring Parkway running strictly in its own lush greenbelt
            // OUTSIDE the bounded avenue grid ([-108..+164.5, -99..+148]) and INSIDE the Valley Rim Hills!
            // Zero buildings ever underneath or touching it; smoothly arches OVER the Curved Canal at North & South!
            float northCanalX = SampleCanalCenterX(175f);
            float southCanalX = SampleCanalCenterX(-127f);

            var controlPoints = new[]
            {
                // West gentle scenic curve (X ~ -136)
                new Vector3(-135f, 0.02f, -86f),
                new Vector3(-139f, 0.02f,  -8f),
                new Vector3(-136f, 0.02f,  68f),
                new Vector3(-133f, 0.02f, 142f),

                // Sweeping NW rounded curve into North Parkway (Z ~ +175)
                new Vector3(-106f, 0.02f, 173f),
                new Vector3( -36f, 0.02f, 176f),
                new Vector3(  44f, 0.02f, 174f),
                new Vector3(northCanalX - 24f, 0.02f, 175f),
                new Vector3(northCanalX,       2.65f, 175f), // Smooth arched concrete bridge over North Canal!
                new Vector3(northCanalX + 24f, 0.02f, 175f),

                // Sweeping NE rounded curve into East Parkway (X ~ +194)
                new Vector3( 186f, 0.02f, 152f),
                new Vector3( 195f, 0.02f,  84f),
                new Vector3( 193f, 0.02f,   6f),
                new Vector3( 194f, 0.02f, -74f),

                // Sweeping SE rounded curve into South Parkway (Z ~ -127)
                new Vector3( 182f, 0.02f, -118f),
                new Vector3(southCanalX + 24f, 0.02f, -127f),
                new Vector3(southCanalX,       2.65f, -127f), // Smooth arched concrete bridge over South Canal!
                new Vector3(southCanalX - 24f, 0.02f, -127f),
                new Vector3(  46f, 0.02f, -126f),
                new Vector3( -36f, 0.02f, -128f),

                // Sweeping SW rounded curve back to West Parkway
                new Vector3(-106f, 0.02f, -122f)
            };

            Vector3[] sampled = ProceduralRoadMeshBuilder.SampleCatmullRom(controlPoints, samplesPerSegment: 9, closed: true);
            // Clamp tiny Catmull-Rom vertical undershoot near bridge ramp touchdowns to ground level (>= 0.02f)
            for (int i = 0; i < sampled.Length; i++)
            {
                if (sampled[i].y < 0.02f) sampled[i].y = 0.02f;
            }
            _ringParkwayCenterline = sampled;

            var parkway = ProceduralRoadMeshBuilder.BuildCurvedRoad(
                _envRoot,
                "ClosedCurvedRingParkway",
                sampled,
                roadWidth: 9.2f,
                asphaltMat: _runtimeAsphaltMat,
                concreteMat: _runtimeConcreteMat,
                roadWhiteMat: _roadWhiteMaterial,
                pierMat: _anthraciteMaterial,
                isElevatedViaduct: false,
                buildPiers: true,
                pierSpacing: 12f,
                shouldSkipPierAt: p => p.y < 1.1f || Mathf.Abs(p.x - SampleCanalCenterX(p.z)) < 5.5f,
                closed: true);

            // Lush greenbelt pine & oak forest clusters flanking both sides of the curved Ring Parkway!
            float accum = 0f;
            float nextTree = 10f;
            for (int i = 1; i < sampled.Length - 1; i++)
            {
                accum += Vector3.Distance(sampled[i - 1], sampled[i]);
                if (accum < nextTree) continue;
                nextTree += 13f;

                Vector3 p = sampled[i];
                if (p.y > 0.35f || IsNearCanal(p.x, p.z, 6f)) continue;
                Vector3 tan = ProceduralRoadMeshBuilder.ComputeTangentXZ(sampled, i);
                Vector3 right = new Vector3(tan.z, 0f, -tan.x);

                // Dense natural forest belt outside the Ring Parkway toward the valley hills
                Vector3 outerNear = p - right * (9.5f + (i % 3) * 1.4f);
                SpawnTree(_envRoot, new Vector3(outerNear.x, -0.06f, outerNear.z), 1.12f + (i % 3) * 0.14f);
                Vector3 outerMid = p - right * (17.5f + ((i + 1) % 3) * 2.2f);
                if (!IsNearCanal(outerMid.x, outerMid.z, 6f))
                {
                    SpawnTree(_envRoot, new Vector3(outerMid.x, -0.06f, outerMid.z), 1.25f + (i % 4) * 0.12f);
                }
                if (i % 2 == 0)
                {
                    Vector3 bushPos = p - right * 7.2f;
                    SpawnBush(_envRoot, new Vector3(bushPos.x, -0.06f, bushPos.z), 1.05f, i * 47f);
                }

                // Scenic greenbelt trees & bushes between the outer city perimeter and Ring Parkway
                Vector3 innerPos = p + right * 8.4f;
                if (innerPos.x < GridXMin - 5.5f || innerPos.x > GridXMax + 5.5f || innerPos.z < GridZMin - 5.5f || innerPos.z > GridZMax + 5.5f)
                {
                    SpawnTree(_envRoot, new Vector3(innerPos.x, -0.06f, innerPos.z), 1.0f + (i % 2) * 0.14f);
                    if (i % 2 == 1)
                    {
                        Vector3 innerBush = p + right * 11.4f;
                        if (innerBush.x < GridXMin - 5.5f || innerBush.x > GridXMax + 5.5f || innerBush.z < GridZMin - 5.5f || innerBush.z > GridZMax + 5.5f)
                            SpawnBush(_envRoot, new Vector3(innerBush.x, -0.06f, innerBush.z), 0.95f, i * 63f);
                    }
                }

                // Highway double-arm lamps every ~52m along the outer shoulder
                if (_doubleLampPrefab != null && (i % 4 == 0))
                {
                    Vector3 lampPos = p - right * 5.2f;
                    float yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg + 90f;
                    var dl = ModelAutoFitUtility.InstantiateGroundedAtOrigin(_doubleLampPrefab, parkway, $"ParkwayLamp_{i}", new Vector3(lampPos.x, 0f, lampPos.z), targetHeight: 4.8f, yawDegrees: yaw);
                    ModelAutoFitUtility.EnableInstancingRecursive(dl);
                }
            }

            // Register BOTH continuous closed 360° lanes for live non-stop highway traffic!
            _closedRingHighwayLanes.Add(ProceduralRoadMeshBuilder.OffsetPathLateral(sampled, +2.25f, yOffset: 0.02f, reverse: false, closed: true));
            _closedRingHighwayLanes.Add(ProceduralRoadMeshBuilder.OffsetPathLateral(sampled, -2.25f, yOffset: 0.02f, reverse: true, closed: true));
        }

        // ==================== BOUNDED AVENUES WITH ARCHED CANAL BRIDGES ====================

        private void BuildHorizontalRoadWithBridges(RoadSpec road, bool isOuterSouth, bool isOuterNorth)
        {
            float xMin = GridXMin - GridHalfRoad;
            float xMax = GridXMax + GridHalfRoad;

            float canalX = SampleCanalCenterX(road.Center);
            const float bridgeHalfSpan = 13.5f;
            float bridgeLeft = canalX - bridgeHalfSpan;
            float bridgeRight = canalX + bridgeHalfSpan;

            BuildFlatHorizontalRoadSegment($"{road.Name}_West", road.Center, xMin, bridgeLeft, road.Width, isOuterSouth, isOuterNorth, wrapWestCorner: true, wrapEastCorner: false);
            BuildFlatHorizontalRoadSegment($"{road.Name}_East", road.Center, bridgeRight, xMax, road.Width, isOuterSouth, isOuterNorth, wrapWestCorner: false, wrapEastCorner: true);

            // Smooth arched concrete bridge crossing cleanly OVER the blue canal water (peak +2.15m!)
            var bridgePts = new Vector3[13];
            for (int i = 0; i < bridgePts.Length; i++)
            {
                float t = i / (float)(bridgePts.Length - 1);
                float bx = Mathf.Lerp(bridgeLeft - 0.5f, bridgeRight + 0.5f, t);
                float archY = Mathf.Sin(t * Mathf.PI) * 2.15f;
                bridgePts[i] = new Vector3(bx, archY, road.Center);
            }

            ProceduralRoadMeshBuilder.BuildCurvedRoad(
                _envRoot,
                $"{road.Name}_CanalBridge",
                bridgePts,
                roadWidth: road.Width,
                asphaltMat: _runtimeAsphaltMat,
                concreteMat: _runtimeConcreteMat,
                roadWhiteMat: _roadWhiteMaterial,
                pierMat: _anthraciteMaterial,
                isElevatedViaduct: true,
                buildPiers: true,
                pierSpacing: 10f,
                shouldSkipPierAt: p => Mathf.Abs(p.x - canalX) < 4.5f || p.y < 0.90f);
        }

        private void BuildFlatHorizontalRoadSegment(
            string segName,
            float zCenter,
            float xStart,
            float xEnd,
            float roadWidth,
            bool isOuterSouth,
            bool isOuterNorth,
            bool wrapWestCorner,
            bool wrapEastCorner)
        {
            float len = xEnd - xStart;
            if (len <= 0.5f) return;
            CreateBox(segName, new Vector3((xStart + xEnd) * 0.5f, -0.05f, zCenter), new Vector3(len, 0.08f, roadWidth), _runtimeAsphaltMat);

            float curbNZ = zCenter + roadWidth * 0.5f + 0.35f;
            float curbSZ = zCenter - roadWidth * 0.5f - 0.35f;

            float outerStart = wrapWestCorner ? xStart - 0.7f : xStart;
            float outerEnd = wrapEastCorner ? xEnd + 0.7f : xEnd;

            // Outer perimeter edge gets ONE crisp unbroken curb wrapping cleanly around the city corner!
            if (isOuterNorth)
            {
                CreateSingleHorizontalCurb($"{segName}_OuterCurbN", outerStart, outerEnd, curbNZ);
            }
            if (isOuterSouth)
            {
                CreateSingleHorizontalCurb($"{segName}_OuterCurbS", outerStart, outerEnd, curbSZ);
            }

            // Interior curbs split cleanly at every vertical avenue & roundabout!
            float cursor = xStart;
            for (int v = 0; v < VerticalAvenues.Length; v++)
            {
                float vx = VerticalAvenues[v].Center;
                if (vx < xStart - 8f || vx > xEnd + 8f) continue;

                float clearance = IsRoundaboutAt(vx, zCenter) ? RoundaboutOuterRadius + 0.5f : VerticalAvenues[v].Width * 0.5f;
                float cutStart = Mathf.Clamp(vx - clearance, xStart, xEnd);
                float cutEnd = Mathf.Clamp(vx + clearance, xStart, xEnd);

                if (!isOuterNorth) CreateSingleHorizontalCurb($"{segName}_CurbN_{v}", cursor, cutStart, curbNZ);
                if (!isOuterSouth) CreateSingleHorizontalCurb($"{segName}_CurbS_{v}", cursor, cutStart, curbSZ);
                cursor = Mathf.Max(cursor, cutEnd);
            }
            if (!isOuterNorth) CreateSingleHorizontalCurb($"{segName}_CurbN_End", cursor, xEnd, curbNZ);
            if (!isOuterSouth) CreateSingleHorizontalCurb($"{segName}_CurbS_End", cursor, xEnd, curbSZ);

            float dashStep = (zCenter >= -75f && zCenter <= 95f) ? 5.5f : 8.5f;
            for (float x = xStart + 4f; x < xEnd - 4f; x += dashStep)
            {
                if (IsNearAnyVerticalIntersection(x, zCenter, 7.6f)) continue;
                CreateBox($"{segName}_Dash", new Vector3(x, -0.004f, zCenter), new Vector3(2.4f, 0.014f, 0.22f), _roadWhiteMaterial);
            }
        }

        private void CreateSingleHorizontalCurb(string name, float a, float b, float zPos)
        {
            float segLen = b - a;
            if (segLen <= 0.25f) return;
            CreateBox(name, new Vector3((a + b) * 0.5f, -0.02f, zPos), new Vector3(segLen, 0.10f, 0.7f), _runtimeConcreteMat);
        }

        private void BuildVerticalRoad(RoadSpec road, bool isOuterWest, bool isOuterEast)
        {
            float zMin = GridZMin - GridHalfRoad;
            float zMax = GridZMax + GridHalfRoad;
            float length = zMax - zMin;
            float zCenter = (zMin + zMax) * 0.5f;
            CreateBox(road.Name, new Vector3(road.Center, -0.052f, zCenter), new Vector3(road.Width, 0.08f, length), _runtimeAsphaltMat);

            float curbEX = road.Center + road.Width * 0.5f + 0.35f;
            float curbWX = road.Center - road.Width * 0.5f - 0.35f;

            // Outer West/East perimeter avenue gets a crisp unbroken outer curb flush with North/South outer curbs!
            if (isOuterWest)
            {
                CreateSingleVerticalCurb($"{road.Name}_OuterCurbW", zMin, zMax, curbWX);
            }
            if (isOuterEast)
            {
                CreateSingleVerticalCurb($"{road.Name}_OuterCurbE", zMin, zMax, curbEX);
            }

            float cursor = zMin;
            for (int h = 0; h < HorizontalAvenues.Length; h++)
            {
                float hz = HorizontalAvenues[h].Center;
                float clearance = IsRoundaboutAt(road.Center, hz)
                    ? RoundaboutOuterRadius + 0.5f
                    : HorizontalAvenues[h].Width * 0.5f + 0.7f;
                float cutStart = Mathf.Clamp(hz - clearance, zMin, zMax);
                float cutEnd = Mathf.Clamp(hz + clearance, zMin, zMax);

                if (!isOuterEast) CreateSingleVerticalCurb($"{road.Name}_CurbE_{h}", cursor, cutStart, curbEX);
                if (!isOuterWest) CreateSingleVerticalCurb($"{road.Name}_CurbW_{h}", cursor, cutStart, curbWX);
                cursor = Mathf.Max(cursor, cutEnd);
            }
            if (!isOuterEast) CreateSingleVerticalCurb($"{road.Name}_CurbE_End", cursor, zMax, curbEX);
            if (!isOuterWest) CreateSingleVerticalCurb($"{road.Name}_CurbW_End", cursor, zMax, curbWX);

            float dashStep = (road.Center >= -80f && road.Center <= 105f) ? 5.5f : 8.5f;
            for (float z = zMin + 4f; z < zMax - 4f; z += dashStep)
            {
                if (IsNearAnyHorizontalIntersection(road.Center, z, 7.8f)) continue;
                CreateBox($"{road.Name}_Dash", new Vector3(road.Center, -0.004f, z), new Vector3(0.22f, 0.014f, 2.4f), _roadWhiteMaterial);
            }
        }

        private void CreateSingleVerticalCurb(string name, float a, float b, float xPos)
        {
            float segLen = b - a;
            if (segLen <= 0.25f) return;
            CreateBox(name, new Vector3(xPos, -0.02f, (a + b) * 0.5f), new Vector3(0.7f, 0.10f, segLen), _runtimeConcreteMat);
        }

        private void BuildCrosswalksAndTrafficLights()
        {
            for (int h = 0; h < HorizontalAvenues.Length; h++)
            {
                float iz = HorizontalAvenues[h].Center;
                if (iz < -45f || iz > 95f) continue;
                for (int v = 0; v < VerticalAvenues.Length; v++)
                {
                    float ix = VerticalAvenues[v].Center;
                    if (ix < -80f || ix > 105f) continue;
                    if (IsRoundaboutAt(ix, iz)) continue;

                    BuildCrosswalkPair(ix, iz, HorizontalAvenues[h].Width);

                    if (_trafficLightPrefab != null && (Mathf.Abs(ix - (-6f)) < 1f || Mathf.Abs(ix - 62.5f) < 1f) &&
                        (Mathf.Abs(iz - (-6f)) < 1f || Mathf.Abs(iz - 23.75f) < 1f || Mathf.Abs(iz - 55f) < 1f))
                    {
                        float off = HorizontalAvenues[h].Width * 0.5f + 0.45f;
                        var tl1 = ModelAutoFitUtility.InstantiateGroundedAtOrigin(_trafficLightPrefab, _envRoot, "TrafficLight", new Vector3(ix + off, 0f, iz + off), targetHeight: 3.6f, yawDegrees: 180f);
                        var tl2 = ModelAutoFitUtility.InstantiateGroundedAtOrigin(_trafficLightPrefab, _envRoot, "TrafficLight", new Vector3(ix - off, 0f, iz - off), targetHeight: 3.6f, yawDegrees: 0f);
                        ModelAutoFitUtility.EnableInstancingRecursive(tl1);
                        ModelAutoFitUtility.EnableInstancingRecursive(tl2);
                    }
                }
            }
        }

        private void BuildCrosswalkPair(float ix, float iz, float roadWidth)
        {
            for (int i = -2; i <= 2; i++)
            {
                float offset = i * 1.05f;
                CreateBox("Crosswalk_E", new Vector3(ix + roadWidth * 0.5f + 1.1f, -0.003f, iz + offset), new Vector3(1.6f, 0.014f, 0.5f), _roadWhiteMaterial);
                CreateBox("Crosswalk_N", new Vector3(ix + offset, -0.003f, iz + roadWidth * 0.5f + 1.1f), new Vector3(0.5f, 0.014f, 1.6f), _roadWhiteMaterial);
            }
        }

        private void BuildCoreBoulevardLandscaping()
        {
            float[] southTreeX = { 4.5f, 9.5f, 18.5f, 23.5f, 32.5f, 37.5f, 46.5f, 51.5f };
            for (int i = 0; i < southTreeX.Length; i++)
            {
                SpawnTree(_envRoot, new Vector3(southTreeX[i], -0.06f, -1.08f), 0.90f + (i % 3) * 0.08f);
                if (i % 2 == 0) SpawnBush(_envRoot, new Vector3(southTreeX[i] + 2.4f, -0.06f, -1.08f), 0.85f, i * 45f);
            }

            float[] midSouthTreeX = { 2.5f, 11.5f, 16.5f, 25.5f, 30.5f, 39.5f, 44.5f, 53.5f };
            for (int i = 0; i < midSouthTreeX.Length; i++)
            {
                SpawnTree(_envRoot, new Vector3(midSouthTreeX[i], -0.06f, 17.85f), 0.90f + (i % 2) * 0.10f);
            }

            for (float x = 4f; x <= 52f; x += 8f)
            {
                SpawnTree(_envRoot, new Vector3(x, -0.06f, 30.0f), 0.96f);
                SpawnTree(_envRoot, new Vector3(x + 2f, -0.06f, 49.6f), 0.94f);
            }

            float[] sideTreeZ = { 0.8f, 8.0f, 15.2f, 33.5f, 40.5f, 47.0f };
            for (int i = 0; i < sideTreeZ.Length; i++)
            {
                SpawnTree(_envRoot, new Vector3(-1.12f, -0.06f, sideTreeZ[i]), 0.94f);
                SpawnTree(_envRoot, new Vector3(57.55f, -0.06f, sideTreeZ[i]), 0.94f);
            }

            for (float x = 0f; x <= 56f; x += 14f)
            {
                BuildStreetLamp(new Vector3(x, 0f, -2.15f), facingZ: -1f, withPointLight: x <= 30f);
                BuildStreetLamp(new Vector3(x + 7f, 0f, 19.65f), facingZ: 1f, withPointLight: x <= 20f);
                BuildStreetLamp(new Vector3(x, 0f, 51.15f), facingZ: 1f, withPointLight: false);
            }

            BuildStreetLamp(new Vector3(-2.15f, 0f, 4.0f), facingX: -1f, withPointLight: true);
            BuildStreetLamp(new Vector3(-2.15f, 0f, 12.0f), facingX: -1f, withPointLight: true);
            BuildStreetLamp(new Vector3(-2.15f, 0f, 35.5f), facingX: -1f, withPointLight: false);
            BuildStreetLamp(new Vector3(-2.15f, 0f, 44.5f), facingX: -1f, withPointLight: false);
            BuildStreetLamp(new Vector3(58.65f, 0f, 4.0f), facingX: 1f, withPointLight: false);
            BuildStreetLamp(new Vector3(58.65f, 0f, 12.0f), facingX: 1f, withPointLight: false);
        }

        // ==================== INDUSTRIAL CITY BLOCKS (STRICT ZERO-OVERLAP VALIDATION!) ====================

        private void PopulateMetropolisBlocks()
        {
            // Only populate interior blocks cleanly bounded between VerticalAvenues and HorizontalAvenues!
            // (Everything outside the bounded avenue grid is lush landscaped greenbelt, Ring Parkway, and Valley Rim Hills!)
            var xBands = new List<(float min, float max, bool isCoreCol)>();
            for (int v = 0; v < VerticalAvenues.Length - 1; v++)
            {
                float left = VerticalAvenues[v].Center + VerticalAvenues[v].Width * 0.5f;
                float right = VerticalAvenues[v + 1].Center - VerticalAvenues[v + 1].Width * 0.5f;
                bool isCore = Mathf.Abs(VerticalAvenues[v].Center - (-6f)) < 0.5f;
                xBands.Add((left, right, isCore));
            }

            var zBands = new List<(float min, float max, bool isPlayerRow)>();
            for (int h = 0; h < HorizontalAvenues.Length - 1; h++)
            {
                float bottom = HorizontalAvenues[h].Center + HorizontalAvenues[h].Width * 0.5f;
                float top = HorizontalAvenues[h + 1].Center - HorizontalAvenues[h + 1].Width * 0.5f;
                bool isPlayerRow =
                    Mathf.Abs(HorizontalAvenues[h].Center - (-6f)) < 0.5f ||
                    Mathf.Abs(HorizontalAvenues[h].Center - 23.75f) < 0.5f;
                zBands.Add((bottom, top, isPlayerRow));
            }

            for (int r = 0; r < zBands.Count; r++)
            {
                var zb = zBands[r];
                float rawDepth = zb.max - zb.min;
                float yardDepth = Mathf.Clamp(rawDepth - 4.4f, 16.0f, 20.4f);
                float centerZ = (zb.min + zb.max) * 0.5f;

                for (int c = 0; c < xBands.Count; c++)
                {
                    var xb = xBands[c];
                    if (xb.isCoreCol && zb.isPlayerRow) continue;

                    if (xb.isCoreCol)
                    {
                        float leftCenterX = xb.min + 15.2f;
                        float rightCenterX = xb.max - 15.2f;
                        TryPlaceIndustrialBlock($"Block_{r}_{c}A", new Vector3(leftCenterX, 0f, centerZ), 22.8f, yardDepth, ComputeBlockHash(c * 2, r));
                        TryPlaceIndustrialBlock($"Block_{r}_{c}B", new Vector3(rightCenterX, 0f, centerZ), 22.8f, yardDepth, ComputeBlockHash(c * 2 + 1, r));

                        SpawnTree(_envRoot, new Vector3(28.25f, -0.06f, centerZ - 4.8f), 0.95f);
                        SpawnTree(_envRoot, new Vector3(28.25f, -0.06f, centerZ + 4.8f), 0.92f);
                    }
                    else
                    {
                        float rawWidth = xb.max - xb.min;
                        // Wide canal corridor band ([100..161]): add riverside industrial yards ONLY where wide & 100% clear!
                        if (rawWidth > 40f)
                        {
                            float canalX = SampleCanalCenterX(centerZ);
                            float canalHalfClear = CanalWaterWidth * 0.5f + 4.2f;
                            float westSpace = (canalX - canalHalfClear) - xb.min;
                            float eastSpace = xb.max - (canalX + canalHalfClear);

                            if (westSpace >= 17.5f)
                            {
                                float wWidth = Mathf.Min(19.0f, westSpace - 3.6f);
                                float wx = (xb.min + (canalX - canalHalfClear)) * 0.5f;
                                TryPlaceIndustrialBlock($"CanalDockW_{r}", new Vector3(wx, 0f, centerZ), wWidth, yardDepth, ComputeBlockHash(c * 3 + 1, r));
                            }
                            if (eastSpace >= 17.5f)
                            {
                                float eWidth = Mathf.Min(19.0f, eastSpace - 3.6f);
                                float ex = ((canalX + canalHalfClear) + xb.max) * 0.5f;
                                TryPlaceIndustrialBlock($"CanalDockE_{r}", new Vector3(ex, 0f, centerZ), eWidth, yardDepth, ComputeBlockHash(c * 3 + 2, r));
                            }
                            continue;
                        }

                        float yardWidth = Mathf.Clamp(rawWidth - 4.4f, 17.5f, 23.4f);
                        float centerX = (xb.min + xb.max) * 0.5f;
                        TryPlaceIndustrialBlock($"Block_{r}_{c}", new Vector3(centerX, 0f, centerZ), yardWidth, yardDepth, ComputeBlockHash(c * 2, r));
                    }
                }
            }
        }

        private void TryPlaceIndustrialBlock(string blockName, Vector3 center, float width, float depth, int blockHash)
        {
            // If this block borders a circular roundabout corner, tuck its yard slightly inward (2.8m) so its
            // yellow corners stay cleanly outside the roundabout's curved outer curb while STILL filling the block with factories!
            bool touchesRoundaboutCorner = false;
            float probeW = width * 0.5f + 1.0f;
            float probeD = depth * 0.5f + 1.0f;
            Vector2[] cornerProbes =
            {
                new Vector2(center.x - probeW, center.z - probeD),
                new Vector2(center.x + probeW, center.z - probeD),
                new Vector2(center.x - probeW, center.z + probeD),
                new Vector2(center.x + probeW, center.z + probeD)
            };
            for (int i = 0; i < cornerProbes.Length; i++)
            {
                if (IsNearAnyRoundabout(cornerProbes[i].x, cornerProbes[i].y, RoundaboutOuterRadius + 1.2f))
                {
                    touchesRoundaboutCorner = true;
                    break;
                }
            }

            if (touchesRoundaboutCorner)
            {
                width = Mathf.Max(14.5f, width - 2.8f);
                depth = Mathf.Max(13.5f, depth - 2.6f);
            }

            // STRICT FULL-FOOTPRINT BOUNDING CHECK: check center, 4 corners, and 4 edge midpoints with safety margin!
            float hw = width * 0.5f + 1.0f;
            float hd = depth * 0.5f + 1.0f;
            Vector2[] samplePts =
            {
                new Vector2(center.x, center.z),
                new Vector2(center.x - hw, center.z - hd),
                new Vector2(center.x + hw, center.z - hd),
                new Vector2(center.x - hw, center.z + hd),
                new Vector2(center.x + hw, center.z + hd),
                new Vector2(center.x, center.z - hd),
                new Vector2(center.x, center.z + hd),
                new Vector2(center.x - hw, center.z),
                new Vector2(center.x + hw, center.z)
            };

            for (int i = 0; i < samplePts.Length; i++)
            {
                float px = samplePts[i].x;
                float pz = samplePts[i].y;

                // 1. Reject if ANY corner/edge touches ANY hill slope (zero buried buildings!)
                if (IsTouchingAnyHill(px, pz, extraBuffer: 3.5f)) return;

                // 2. Reject if ANY corner/edge gets near the Curved Industrial Canal
                if (IsNearCanal(px, pz, extraMargin: 3.0f)) return;

                // 3. Reject if ANY corner/edge gets near the Closed Curved Ring Parkway (zero roads over buildings!)
                if (IsNearRingParkway(px, pz, clearance: 10.0f)) return;
            }

            BuildNeighborIndustrialBlock(blockName, center, width, depth, blockHash);
        }

        private void BuildNeighborIndustrialBlock(string blockName, Vector3 center, float width, float depth, int blockHash)
        {
            var blk = new GameObject(blockName).transform;
            blk.SetParent(_envRoot, false);
            blk.localPosition = center;

            CreateBoxOn(blk, "YellowTrim", new Vector3(0f, -0.045f, 0f), new Vector3(width + 0.85f, 0.06f, depth + 0.85f), _safetyYellowMaterial);
            CreateBoxOn(blk, "ConcreteYard", new Vector3(0f, -0.03f, 0f), new Vector3(width, 0.07f, depth), _runtimeConcreteMat);

            float sx = width / 22.4f;
            float sz = depth / 18.4f;
            int style = blockHash % 6;
            const float yardTopY = 0.005f;

            switch (style)
            {
                case 0:
                    BuildScenicFactory(blk, new Vector3(-5.2f * sx, yardTopY, 2.2f * sz), 9.0f * sx, 9.2f * sz, 4.7f, blockHash);
                    BuildScenicFactory(blk, new Vector3(4.8f * sx, yardTopY, 3.0f * sz), 8.2f * sx, 7.6f * sz, 4.0f, blockHash + 5);
                    BuildScenicFactory(blk, new Vector3(-4.8f * sx, yardTopY, -5.4f * sz), 9.4f * sx, 5.2f * sz, 3.6f, blockHash + 11);
                    PlaceScenicProp(blk, new Vector3(5.2f * sx, yardTopY, -4.8f * sz), 4.2f, 5.6f, 4.2f, 0f, blockHash + 2);
                    break;

                case 1:
                    BuildScenicFactory(blk, new Vector3(-4.0f * sx, yardTopY, 2.6f * sz), 11.4f * sx, 8.6f * sz, 4.8f, blockHash + 1);
                    BuildScenicFactory(blk, new Vector3(6.2f * sx, yardTopY, 2.8f * sz), 6.8f * sx, 8.2f * sz, 3.8f, blockHash + 7);
                    BuildScenicFactory(blk, new Vector3(5.0f * sx, yardTopY, -5.0f * sz), 8.6f * sx, 5.6f * sz, 3.5f, blockHash + 13);
                    PlaceScenicProp(blk, new Vector3(-6.4f * sx, yardTopY, -5.2f * sz), 4.2f, 4.2f, 3.8f, 90f, blockHash + 3);
                    PlaceScenicProp(blk, new Vector3(-1.8f * sx, yardTopY, -5.2f * sz), 4.2f, 4.2f, 3.8f, 0f, blockHash + 4);
                    break;

                case 2:
                    BuildScenicFactory(blk, new Vector3(-5.0f * sx, yardTopY, 2.4f * sz), 9.2f * sx, 8.8f * sz, 4.6f, blockHash + 2);
                    BuildScenicFactory(blk, new Vector3(-5.0f * sx, yardTopY, -5.2f * sz), 9.2f * sx, 5.6f * sz, 3.8f, blockHash + 8);
                    BuildScenicFactory(blk, new Vector3(5.2f * sx, yardTopY, 3.4f * sz), 8.0f * sx, 7.2f * sz, 4.2f, blockHash + 14);
                    PlaceScenicProp(blk, new Vector3(3.4f * sx, yardTopY, -4.6f * sz), 4.0f, 4.2f, 4.0f, 0f, blockHash + 6);
                    PlaceScenicProp(blk, new Vector3(7.6f * sx, yardTopY, -4.6f * sz), 3.4f, 6.8f, 3.6f, 90f, blockHash + 9);
                    break;

                case 3:
                    BuildScenicFactory(blk, new Vector3(-5.0f * sx, yardTopY, 2.8f * sz), 8.8f * sx, 8.2f * sz, 4.5f, blockHash + 3);
                    BuildScenicFactory(blk, new Vector3(5.0f * sx, yardTopY, -2.6f * sz), 8.8f * sx, 8.4f * sz, 4.3f, blockHash + 9);
                    BuildScenicFactory(blk, new Vector3(-5.0f * sx, yardTopY, -5.0f * sz), 8.6f * sx, 5.4f * sz, 3.7f, blockHash + 15);
                    PlaceScenicProp(blk, new Vector3(3.6f * sx, yardTopY, 5.2f * sz), 3.8f, 5.4f, 3.8f, 0f, blockHash + 1);
                    PlaceScenicProp(blk, new Vector3(7.6f * sx, yardTopY, 5.2f * sz), 3.6f, 5.4f, 3.6f, 90f, blockHash + 5);
                    break;

                case 4:
                    BuildScenicFactory(blk, new Vector3(-5.4f * sx, yardTopY, 3.8f * sz), 8.4f * sx, 7.2f * sz, 4.2f, blockHash + 4);
                    BuildScenicFactory(blk, new Vector3(4.8f * sx, yardTopY, 3.8f * sz), 9.0f * sx, 7.2f * sz, 4.6f, blockHash + 8);
                    BuildScenicFactory(blk, new Vector3(-5.4f * sx, yardTopY, -4.0f * sz), 8.4f * sx, 6.8f * sz, 3.9f, blockHash + 12);
                    BuildScenicFactory(blk, new Vector3(4.8f * sx, yardTopY, -4.0f * sz), 9.0f * sx, 6.8f * sz, 4.1f, blockHash + 16);
                    break;

                default:
                    BuildScenicFactory(blk, new Vector3(-4.6f * sx, yardTopY, 2.2f * sz), 10.0f * sx, 9.2f * sz, 5.0f, blockHash + 5);
                    BuildScenicFactory(blk, new Vector3(-4.6f * sx, yardTopY, -5.4f * sz), 10.0f * sx, 5.2f * sz, 3.8f, blockHash + 10);
                    PlaceScenicProp(blk, new Vector3(5.6f * sx, yardTopY, 5.0f * sz), 4.2f, 6.2f, 3.8f, 0f, blockHash + 1);
                    PlaceScenicProp(blk, new Vector3(5.6f * sx, yardTopY, 0.2f * sz), 4.2f, 5.6f, 3.8f, 90f, blockHash + 3);
                    PlaceScenicProp(blk, new Vector3(5.6f * sx, yardTopY, -4.8f * sz), 4.0f, 7.4f, 3.8f, 0f, blockHash + 4);
                    break;
            }

            float vergeZ = depth * 0.5f + 0.96f;
            float vergeX = width * 0.5f + 0.96f;
            int pick = blockHash % 4;
            if (pick == 0 || pick == 2)
            {
                TrySpawnVergeTree(new Vector3(center.x - width * 0.26f, -0.06f, center.z + vergeZ), 0.90f);
                TrySpawnVergeTree(new Vector3(center.x + width * 0.26f, -0.06f, center.z - vergeZ), 0.94f);
            }
            else
            {
                TrySpawnVergeTree(new Vector3(center.x + vergeX, -0.06f, center.z + depth * 0.24f), 0.92f);
                TrySpawnVergeTree(new Vector3(center.x - vergeX, -0.06f, center.z - depth * 0.24f), 0.88f);
            }
        }

        private void TrySpawnVergeTree(Vector3 pos, float scale)
        {
            if (IsNearAnyRoundabout(pos.x, pos.z, RoundaboutOuterRadius + 2.2f)) return;
            if (IsNearCanal(pos.x, pos.z, 2.5f)) return;
            SpawnTree(_envRoot, pos, scale);
        }

        private void PlaceScenicProp(Transform parent, Vector3 localPos, float maxW, float maxH, float maxD, float yaw, int seed)
        {
            if (_scenicPropPrefabs == null || _scenicPropPrefabs.Length == 0) return;
            int idx = Mathf.Abs(seed + _neighborSpawnCounter++) % _scenicPropPrefabs.Length;
            var prop = _scenicPropPrefabs[idx];
            if (prop != null)
            {
                var go = ModelAutoFitUtility.InstantiateFitWithinBox(prop, parent, "KenneyProp", localPos, maxW, maxH, maxD, yaw);
                ModelAutoFitUtility.EnableInstancingRecursive(go);
            }
        }

        private void BuildScenicFactory(Transform parent, Vector3 localPos, float w, float d, float h, int seed)
        {
            var f = new GameObject("ScenicBuilding").transform;
            f.SetParent(parent, false);
            f.localPosition = localPos;

            if (_neighborBuildingPrefabs != null && _neighborBuildingPrefabs.Length > 0)
            {
                int idx = Mathf.Abs(seed + _neighborSpawnCounter++) % _neighborBuildingPrefabs.Length;
                var prefab = _neighborBuildingPrefabs[idx];
                if (prefab != null)
                {
                    float yaw = (Mathf.Abs(seed) % 4) * 90f;
                    float hScale = 0.88f + (Mathf.Abs(seed * 7) % 5) * 0.09f;
                    var go = ModelAutoFitUtility.InstantiateFitToFootprint(
                        prefab,
                        f,
                        "KenneyNeighbor",
                        w * 0.90f,
                        d * 0.90f,
                        baseY: 0f,
                        yawDegrees: yaw,
                        heightScale: hScale);
                    ModelAutoFitUtility.EnableInstancingRecursive(go);
                    return;
                }
            }

            CreateBoxOn(f, "Body", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), _runtimeSteelMat);
            CreateBoxOn(f, "Roof", new Vector3(0f, h + 0.15f, 0f), new Vector3(w + 0.3f, 0.3f, d + 0.3f), _anthraciteMaterial);
        }

        private GameObject SpawnTree(Transform parent, Vector3 pos, float scale)
        {
            if (_treePrefabs != null && _treePrefabs.Length > 0)
            {
                var prefab = _treePrefabs[_treeSpawnCounter++ % _treePrefabs.Length];
                if (prefab != null)
                {
                    float yaw = (_treeSpawnCounter * 53f) % 360f;
                    var go = ModelAutoFitUtility.InstantiateUniformHeight(prefab, parent, "Tree", pos, targetHeight: 2.65f * scale, yawDegrees: yaw);
                    ModelAutoFitUtility.EnableInstancingRecursive(go);
                    return go;
                }
            }

            var tree = new GameObject("Tree").transform;
            tree.SetParent(parent, false);
            tree.localPosition = pos;
            tree.localScale = Vector3.one * scale;
            CreateBoxOn(tree, "Trunk", new Vector3(0f, 0.55f, 0f), new Vector3(0.26f, 1.1f, 0.26f), _woodTrunkMaterial);
            CreateBoxOn(tree, "Canopy", new Vector3(0f, 1.65f, 0f), new Vector3(1.5f, 1.4f, 1.5f), _runtimeGrassMat);
            return tree.gameObject;
        }

        private GameObject SpawnBush(Transform parent, Vector3 pos, float scale, float yaw)
        {
            if (_bushPrefabs != null && _bushPrefabs.Length > 0)
            {
                var prefab = _bushPrefabs[_treeSpawnCounter++ % _bushPrefabs.Length];
                if (prefab != null)
                {
                    var go = ModelAutoFitUtility.InstantiateUniformHeight(prefab, parent, "Bush", pos, targetHeight: 0.95f * scale, yawDegrees: yaw);
                    ModelAutoFitUtility.EnableInstancingRecursive(go);
                    return go;
                }
            }
            return CreateBoxReturn(parent, "Bush", pos + Vector3.up * 0.35f, Vector3.one * (0.8f * scale), _runtimeHillGrassMat);
        }

        private void BuildStreetLamp(Vector3 pos, float facingZ = 0f, float facingX = 0f, bool withPointLight = false)
        {
            var lamp = new GameObject("StreetLamp").transform;
            lamp.SetParent(_envRoot, false);
            lamp.localPosition = pos;

            Vector3 armDir = new Vector3(facingX, 0f, facingZ).normalized;
            if (armDir.sqrMagnitude < 0.01f) armDir = Vector3.back;

            if (_streetLampPrefab != null)
            {
                float yaw = Mathf.Atan2(armDir.x, armDir.z) * Mathf.Rad2Deg + 180f;
                var go = ModelAutoFitUtility.InstantiateGroundedAtOrigin(_streetLampPrefab, lamp, "KenneyLamp", Vector3.zero, targetHeight: 4.5f, yawDegrees: yaw);
                ModelAutoFitUtility.EnableInstancingRecursive(go);
                CreateBoxOn(lamp, "LampGlowBulb", new Vector3(armDir.x * 1.18f, 4.18f, armDir.z * 1.18f), new Vector3(0.30f, 0.11f, 0.30f), _lampEmissiveMat);
            }
            else
            {
                CreateBoxOn(lamp, "Pole", new Vector3(0f, 2.2f, 0f), new Vector3(0.16f, 4.4f, 0.16f), _anthraciteMaterial);
                CreateBoxOn(lamp, "LampHead", new Vector3(armDir.x * 1.05f, 4.24f, armDir.z * 1.05f), new Vector3(0.42f, 0.14f, 0.42f), _lampEmissiveMat);
            }

            if (withPointLight && Application.isPlaying)
            {
                var lightGo = new GameObject("LampLight");
                lightGo.transform.SetParent(lamp, false);
                lightGo.transform.localPosition = new Vector3(armDir.x * 1.18f, 3.85f, armDir.z * 1.18f);
                var pt = lightGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.76f, 0.38f);
                pt.range = 15f;
                pt.intensity = 0f;
                pt.shadows = LightShadows.None;
                pt.enabled = false;
                _streetLampLights.Add(pt);
            }
        }

        // ==================== STRICT GEOMETRIC EXCLUSION HELPERS ====================

        private static bool IsRoundaboutAt(float x, float z)
        {
            for (int i = 0; i < RoundaboutCenters.Length; i++)
            {
                if (Mathf.Abs(RoundaboutCenters[i].x - x) < 1.5f && Mathf.Abs(RoundaboutCenters[i].y - z) < 1.5f)
                    return true;
            }
            return false;
        }

        private static bool IsNearAnyRoundabout(float x, float z, float radius)
        {
            float r2 = radius * radius;
            for (int i = 0; i < RoundaboutCenters.Length; i++)
            {
                float dx = x - RoundaboutCenters[i].x;
                float dz = z - RoundaboutCenters[i].y;
                if (dx * dx + dz * dz < r2) return true;
            }
            return false;
        }

        private static bool IsTouchingAnyHill(float x, float z, float extraBuffer)
        {
            for (int i = 0; i < ValleyHills.Length; i++)
            {
                var h = ValleyHills[i];
                // Account for the hill's maximum radial noise factor (1.22x) PLUS extraBuffer so NO building ever clips a slope!
                float maxRx = h.RadiusX * 1.24f + extraBuffer;
                float maxRz = h.RadiusZ * 1.24f + extraBuffer;
                float dx = (x - h.Center.x) / maxRx;
                float dz = (z - h.Center.z) / maxRz;
                if (dx * dx + dz * dz < 1f) return true;
            }
            return false;
        }

        private bool IsNearRingParkway(float x, float z, float clearance)
        {
            if (_ringParkwayCenterline == null) return false;
            float c2 = clearance * clearance;
            for (int i = 0; i < _ringParkwayCenterline.Length; i++)
            {
                float dx = x - _ringParkwayCenterline[i].x;
                float dz = z - _ringParkwayCenterline[i].z;
                if (dx * dx + dz * dz < c2) return true;
            }
            return false;
        }

        private static bool IsNearCanal(float x, float z, float extraMargin)
        {
            return Mathf.Abs(x - SampleCanalCenterX(z)) < CanalWaterWidth * 0.5f + extraMargin;
        }

        private static bool IsNearAnyHorizontalRoad(float z, float margin)
        {
            for (int i = 0; i < HorizontalAvenues.Length; i++)
            {
                if (Mathf.Abs(z - HorizontalAvenues[i].Center) < margin) return true;
            }
            return false;
        }

        private static bool IsNearAnyVerticalIntersection(float x, float z, float margin)
        {
            for (int i = 0; i < VerticalAvenues.Length; i++)
            {
                float m = IsRoundaboutAt(VerticalAvenues[i].Center, z) ? RoundaboutOuterRadius + 1.8f : margin;
                if (Mathf.Abs(x - VerticalAvenues[i].Center) < m) return true;
            }
            return false;
        }

        private static bool IsNearAnyHorizontalIntersection(float x, float z, float margin)
        {
            for (int i = 0; i < HorizontalAvenues.Length; i++)
            {
                float m = IsRoundaboutAt(x, HorizontalAvenues[i].Center) ? RoundaboutOuterRadius + 1.8f : margin;
                if (Mathf.Abs(z - HorizontalAvenues[i].Center) < m) return true;
            }
            return false;
        }

        private static int ComputeBlockHash(int col, int row)
        {
            unchecked
            {
                int h = col * 73856093 ^ row * 19349663 ^ 0x5A3C91;
                h = (h ^ (h >> 13)) * 1274126177;
                return Mathf.Abs(h ^ (h >> 16));
            }
        }

        private static void EnableInstancing(Material mat)
        {
            if (mat != null) mat.enableInstancing = true;
        }

        private void CreateBox(string name, Vector3 pos, Vector3 scale, Material mat) =>
            CreateBoxOn(_envRoot, name, pos, scale, mat);

        private static void CreateBoxOn(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat) =>
            CreateBoxReturn(parent, name, localPos, scale, mat);

        private static GameObject CreateBoxReturn(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (go.TryGetComponent<Collider>(out var col))
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            if (go.TryGetComponent<Renderer>(out var rend) && mat != null)
            {
                rend.sharedMaterial = mat;
            }
            return go;
        }
    }
}
