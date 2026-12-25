using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Procedural 5x-scale organic Organized Industrial Zone (OSB) metropolis surrounding the player's parcels.
    /// Features natural un-tinted Kenney industrial buildings, landscaped circular roundabouts,
    /// a sweeping curved elevated ring expressway with sloped ramps and piers, a meandering curved industrial canal
    /// with arched bridges, rolling low-poly pine-forested hills with hilltop wind turbines,
    /// and wooded green unpurchased player reserve meadows with juicy clearing animations upon purchase.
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

        // Core & expanded avenues — note Road_E2 (X=130.5) is replaced by the sweeping Curved Industrial Canal!
        private static readonly RoadSpec[] HorizontalAvenues =
        {
            new RoadSpec("Road_S4", -130f, 7f),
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

        private static readonly RoadSpec[] VerticalAvenues =
        {
            new RoadSpec("Road_W4", -142f, 7f),
            new RoadSpec("Road_W3", -108f, 7f),
            new RoadSpec("Road_W2", -74f, 7f),
            new RoadSpec("Road_W1", -40f, 7f),
            new RoadSpec("Road_WestMain", -6f, 7f),
            new RoadSpec("Road_EastMain", 62.5f, 7f),
            new RoadSpec("Road_E1", 96.5f, 7f),
            // X ~ 130.5 is the sweeping Curved Industrial Canal!
            new RoadSpec("Road_E3", 164.5f, 7f),
            new RoadSpec("Road_E4", 198.5f, 7f)
        };

        // 6 Landscaped Circular Roundabouts framing the player's industrial hub
        private static readonly Vector2[] RoundaboutCenters =
        {
            new Vector2(-40f, -6f),
            new Vector2(-40f, 23.75f),
            new Vector2(-40f, 55f),
            new Vector2(96.5f, -6f),
            new Vector2(96.5f, 23.75f),
            new Vector2(96.5f, 55f)
        };

        // Rolling low-poly green hills & scenic wind-turbine ridges framing the 5x industrial valley
        private static readonly HillSpec[] ValleyHills =
        {
            // North-West Wind Energy Ridge
            new HillSpec(new Vector3(-165f, 0f, 175f), 58f, 52f, 17f, 11, withWindTurbines: true),
            new HillSpec(new Vector3(-92f, 0f, 188f), 56f, 44f, 15f, 19, withWindTurbines: true),
            new HillSpec(new Vector3(-195f, 0f, 92f), 46f, 54f, 13.5f, 23, withWindTurbines: true),

            // North & North-East Forested Ridges
            new HillSpec(new Vector3(12f, 0f, 198f), 64f, 42f, 14f, 31, withWindTurbines: true),
            new HillSpec(new Vector3(115f, 0f, 202f), 54f, 44f, 12.5f, 37, withWindTurbines: false),
            new HillSpec(new Vector3(215f, 0f, 178f), 58f, 52f, 16.5f, 43, withWindTurbines: true),

            // Far-East & South-East Rolling Valley Hills
            new HillSpec(new Vector3(235f, 0f, 65f), 46f, 56f, 13f, 53, withWindTurbines: false),
            new HillSpec(new Vector3(232f, 0f, -52f), 48f, 54f, 12f, 59, withWindTurbines: true),
            new HillSpec(new Vector3(198f, 0f, -152f), 56f, 48f, 14.5f, 67, withWindTurbines: false),

            // South & South-West Pine Hills
            new HillSpec(new Vector3(58f, 0f, -168f), 62f, 42f, 12.5f, 71, withWindTurbines: false),
            new HillSpec(new Vector3(-62f, 0f, -165f), 60f, 44f, 13.5f, 79, withWindTurbines: false),
            new HillSpec(new Vector3(-188f, 0f, -142f), 56f, 52f, 16f, 83, withWindTurbines: true),
            new HillSpec(new Vector3(-198f, 0f, -22f), 44f, 58f, 12.5f, 89, withWindTurbines: false),

            // Gentle Mid-City Landscaped Green Park Berms (adds organic elevation right next to the canal!)
            new HillSpec(new Vector3(110f, 0f, 70f), 11f, 9f, 2.4f, 97, withWindTurbines: false),
            new HillSpec(new Vector3(150f, 0f, -22f), 11f, 9f, 2.6f, 103, withWindTurbines: false)
        };

        private const float RoadXMin = -182f;
        private const float RoadXMax = 228f;
        private const float RoadZMin = -162f;
        private const float RoadZMax = 180f;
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
        private readonly List<Vector3[]> _curvedTrafficRoutes = new List<Vector3[]>();
        private readonly List<Vector3[]> _roundaboutTrafficLoops = new List<Vector3[]>();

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
        public IReadOnlyList<Vector3[]> CurvedTrafficRoutes => _curvedTrafficRoutes;
        public IReadOnlyList<Vector3[]> RoundaboutTrafficLoops => _roundaboutTrafficLoops;

        public static float SampleCanalCenterX(float z) => 130.5f + Mathf.Sin(z * 0.022f) * 13.5f;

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
            _curvedTrafficRoutes.Clear();
            _roundaboutTrafficLoops.Clear();
            _treeSpawnCounter = 0;
            _neighborSpawnCounter = 0;

            SetupMaterials();

            _envRoot = new GameObject("IndustrialZoneEnvironment").transform;
            _envRoot.SetParent(transform, false);

            // 1. 5x-Expanded Lush Grass Valley Floor (540m x 500m = 270,000 m², top at Y = -0.06)
            CreateBox("WorldBaseGrassPlane", new Vector3(28f, -0.16f, 24.5f), new Vector3(540f, 0.2f, 500f), _runtimeGrassMat);

            // 2. Rolling Low-Poly Hills & Scenic Wind-Turbine Ridges framing the industrial valley
            BuildRollingHillsAndForests();

            // 3. Sweeping Curved Industrial Canal (S-curve through East corridor)
            BuildIndustrialCanal();

            // 4. Primary Avenue Grid (with clean roundabout gaps & arched bridges over the canal!)
            for (int i = 0; i < HorizontalAvenues.Length; i++)
            {
                BuildHorizontalRoadWithBridges(HorizontalAvenues[i]);
            }

            for (int i = 0; i < VerticalAvenues.Length; i++)
            {
                BuildVerticalRoad(VerticalAvenues[i]);
            }

            // 5. Six Landscaped Circular Roundabouts + Orbiting Traffic Loops
            BuildRoundabouts();

            // 6. Sweeping Curved Elevated Ring Expressway (sloped ramps -> 6.4m curved viaduct -> piers -> double lamps!)
            BuildElevatedRingExpressway();

            // 7. Smooth Curved Southern Bypass Parkway
            BuildCurvedSouthernBypass();

            // 8. Zebra Crosswalks & Realistic Traffic Lights at core junctions
            BuildCrosswalksAndTrafficLights();

            // 9. Core Player Strip Boulevard Landscaping (trees, bushes, curved & double streetlamps)
            BuildCoreBoulevardLandscaping();

            // 10. Wooded Green Unpurchased Player Reserve Meadows (Exp1..3, F2, F3, F4, central park)
            BuildWoodedPlayerReserveMeadows();

            // 11. Populate ALL surrounding non-hill, non-canal industrial city blocks with crisp ORIGINAL Kenney buildings!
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

            // Rich emerald meadow green for sculpted rolling hills so slopes contrast crisply against valley floor
            _runtimeHillGrassMat = new Material(_grassMaterial != null ? _grassMaterial : _runtimeGrassMat);
            _runtimeHillGrassMat.name = "M_RuntimeHillGrass";
            _runtimeHillGrassMat.enableInstancing = true;
            if (_runtimeHillGrassMat.HasProperty("_BaseColor"))
            {
                _runtimeHillGrassMat.SetColor("_BaseColor", new Color(0.42f, 0.72f, 0.30f, 1f));
            }

            // Vivid deep blue-teal industrial canal water with glossy sunlight reflections
            _runtimeWaterMat = new Material(_steelBlueMaterial != null ? _steelBlueMaterial : _glassMaterial);
            _runtimeWaterMat.name = "M_RuntimeCanalWater";
            _runtimeWaterMat.enableInstancing = true;
            if (_runtimeWaterMat.HasProperty("_BaseMap")) _runtimeWaterMat.SetTexture("_BaseMap", null);
            if (_runtimeWaterMat.HasProperty("_BaseColor"))
            {
                _runtimeWaterMat.SetColor("_BaseColor", new Color(0.10f, 0.52f, 0.76f, 1f));
            }
            if (_runtimeWaterMat.HasProperty("_Smoothness"))
            {
                _runtimeWaterMat.SetFloat("_Smoothness", 0.90f);
            }
            if (_runtimeWaterMat.HasProperty("_Metallic"))
            {
                _runtimeWaterMat.SetFloat("_Metallic", 0.08f);
            }

            // Warm sandy earth dust material for parcel purchase clearing animations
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

            // Unpurchased expansion plots & Factory #2/#3/#4 lots start as lush green wooded meadows!
            // Starter 4x4 [0..16, 0..16] is left clear because GridSystemView paves it immediately.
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
                var rect = reserveZones[zIdx];
                PopulateWoodedMeadowRect(rect, zIdx);
            }
        }

        private void PopulateWoodedMeadowRect(Rect rect, int zoneSeed)
        {
            // Subtle wooden corner stakes marking purchasable industrial meadow boundary
            float inset = 0.65f;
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

            // Organic clustered trees & bushes inside the green meadow
            int cols = Mathf.Max(2, Mathf.RoundToInt(rect.width / 4.2f));
            int rows = Mathf.Max(3, Mathf.RoundToInt(rect.height / 4.2f));
            float stepX = (rect.width - 2.4f) / cols;
            float stepZ = (rect.height - 2.4f) / rows;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int h = ComputeBlockHash(zoneSeed * 17 + c, r * 13 + zoneSeed);
                    if (h % 5 == 0) continue; // natural grassy clearing patches!

                    float jitterX = ((h % 100) / 100f - 0.5f) * stepX * 0.55f;
                    float jitterZ = (((h / 100) % 100) / 100f - 0.5f) * stepZ * 0.55f;
                    float wx = Mathf.Clamp(rect.xMin + 1.4f + (c + 0.5f) * stepX + jitterX, rect.xMin + 1.1f, rect.xMax - 1.1f);
                    float wz = Mathf.Clamp(rect.yMin + 1.4f + (r + 0.5f) * stepZ + jitterZ, rect.yMin + 1.1f, rect.yMax - 1.1f);
                    Vector3 pos = new Vector3(wx, -0.06f, wz);

                    GameObject itemGo;
                    if (h % 3 == 0 && _bushPrefabs != null && _bushPrefabs.Length > 0)
                    {
                        itemGo = SpawnBush(_reserveNatureRoot, pos, 0.85f + (h % 4) * 0.14f, (h * 37f) % 360f);
                    }
                    else
                    {
                        itemGo = SpawnTree(_reserveNatureRoot, pos, 0.85f + (h % 5) * 0.10f);
                    }

                    if (itemGo != null)
                    {
                        _reserveNatureItems.Add(new ReserveNatureItem { Transform = itemGo.transform, WorldPos = pos });
                    }
                }
            }
        }

        /// <summary>
        /// Clears wooded trees, bushes, and boundary stakes inside a newly purchased player parcel.
        /// Plays a lively clearing animation with wobble/shrink + rising dust & leaf puffs when animate == true.
        /// </summary>
        public void ClearReserveParcel(Rect worldRect, bool animate)
        {
            var toClear = new List<ReserveNatureItem>();
            float pad = 0.55f;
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
                // Stagger wave sweep across the parcel from West to East
                float nx = Mathf.InverseLerp(worldRect.xMin, worldRect.xMax, items[i].WorldPos.x);
                delays[i] = nx * 0.35f + (i % 4) * 0.04f;
            }

            // Spawn earthy dust & green foliage puffs as trees clear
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

                // Shrink & pop each tree/bush cleanly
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

                    // Tiny upward pop at t=0.18 then snappy shrink to 0 with slight tilt
                    float scaleFactor = localT < 0.22f
                        ? Mathf.Lerp(1f, 1.14f, localT / 0.22f)
                        : Mathf.Lerp(1.14f, 0f, Mathf.SmoothStep(0f, 1f, (localT - 0.22f) / 0.78f));
                    tf.localScale = startScales[i] * scaleFactor;
                    tf.localRotation = startRots[i] * Quaternion.Euler(localT * 18f, 0f, localT * 12f);
                }

                // Animate dust & leaf puffs drifting upward and shrinking out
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
                    float puffSize = Mathf.Sin(localT * Mathf.PI) * pf.startScale;
                    pf.tf.localScale = Vector3.one * puffSize;
                }

                yield return null;
            }

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Transform != null) Destroy(items[i].Transform.gameObject);
            }
            if (puffHolder != null) Destroy(puffHolder.gameObject);
        }

        // ==================== ORGANIC HILLS, CANAL, CURVED EXPRESSWAY & ROUNDABOUTS ====================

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

                // Scatter natural pine & oak groves grounded flush onto the hill slope
                int treeCount = h.PeakHeight > 8f ? 18 : 5;
                for (int t = 0; t < treeCount; t++)
                {
                    int th = ComputeBlockHash(i * 31 + t, h.Seed + t * 7);
                    float ang = (th % 360) * Mathf.Deg2Rad;
                    float radial = 0.22f + ((th / 360) % 58) / 100f; // 0.22..0.80 of hill radius
                    float wx = h.Center.x + Mathf.Cos(ang) * h.RadiusX * radial;
                    float wz = h.Center.z + Mathf.Sin(ang) * h.RadiusZ * radial;
                    if (IsNearAnyRoadOrCanal(wx, wz, 7.5f)) continue;

                    float wy = ProceduralRoadMeshBuilder.SampleHillHeight(h.Center, h.RadiusX, h.RadiusZ, h.PeakHeight, h.Seed, wx, wz);
                    SpawnTree(hillsRoot, new Vector3(wx, wy - 0.12f, wz), 1.05f + (th % 4) * 0.18f);
                }

                // Scenic wind turbines perched dramatically along tall valley ridge crests!
                if (h.WithWindTurbines && _windTurbinePrefab != null)
                {
                    int turbineCount = h.PeakHeight >= 15f ? 3 : 2;
                    for (int w = 0; w < turbineCount; w++)
                    {
                        float offsetX = (w - (turbineCount - 1) * 0.5f) * 18f;
                        float offsetZ = ((w % 2) - 0.5f) * 10f;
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
            for (float z = RoadZMin - 24f; z <= RoadZMax + 24f; z += 10f)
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

            // Scenic waterside trees along both embankments clear of crossing bridges
            for (float z = -125f; z <= 145f; z += 16f)
            {
                if (IsNearAnyHorizontalRoad(z, 9.5f)) continue;
                float cx = SampleCanalCenterX(z);
                float bankDist = CanalWaterWidth * 0.5f + 3.2f;
                SpawnTree(_envRoot, new Vector3(cx - bankDist, -0.06f, z), 0.96f);
                SpawnTree(_envRoot, new Vector3(cx + bankDist, -0.06f, z + 6f), 0.94f);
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

                // Lush green center island with central oak tree, bushes, and double streetlamp!
                SpawnTree(rb, new Vector3(0.7f, 0.05f, 0.5f), 0.95f);
                SpawnBush(rb, new Vector3(-1.1f, 0.05f, -0.8f), 1.0f, 35f);
                SpawnBush(rb, new Vector3(0.9f, 0.05f, -1.0f), 0.85f, 140f);
                if (_doubleLampPrefab != null)
                {
                    var dl = ModelAutoFitUtility.InstantiateGroundedAtOrigin(_doubleLampPrefab, rb, "CenterLamp", new Vector3(-0.6f, 0.05f, 0.4f), targetHeight: 4.8f, yawDegrees: 45f);
                    ModelAutoFitUtility.EnableInstancingRecursive(dl);
                }

                // Register circular roundabout lane loop so vehicles actually orbit smoothly!
                var loopPts = ProceduralRoadMeshBuilder.BuildCirclePoints(new Vector3(rc.x, 0.02f, rc.y), (RoundaboutInnerRadius + RoundaboutOuterRadius) * 0.5f, 24);
                _roundaboutTrafficLoops.Add(loopPts);
            }
        }

        private void BuildElevatedRingExpressway()
        {
            // Sweeping 3D curved elevated expressway framing the player's horizon:
            // Climbs 6.4m viaduct along West -> grand sweeping 90° curve across NW & North (over canal!) -> descends East
            var controlPoints = new[]
            {
                new Vector3(-74f, 0.02f, -138f),
                new Vector3(-76f, 0.02f, -108f),
                new Vector3(-78f, 3.2f,  -68f),
                new Vector3(-78f, 6.4f,  -22f),
                new Vector3(-76f, 6.4f,   28f),
                new Vector3(-70f, 6.4f,   68f),
                new Vector3(-48f, 6.4f,   94f),   // Sweeping NW curved viaduct bend visible right in panorama!
                new Vector3(-8f,  6.4f,  102f),
                new Vector3( 42f, 6.4f,   96f),   // Gentle North skyline S-curve
                new Vector3( 94f, 6.4f,  104f),
                new Vector3(138f, 6.4f,  100f),   // Spans cleanly OVER the glistening blue Curved Industrial Canal!
                new Vector3(174f, 3.2f,   82f),
                new Vector3(192f, 0.02f,  48f),
                new Vector3(198f, 0.02f,  20f)
            };

            Vector3[] sampled = ProceduralRoadMeshBuilder.SampleCatmullRom(controlPoints, samplesPerSegment: 10);

            var expressway = ProceduralRoadMeshBuilder.BuildCurvedRoad(
                _envRoot,
                "ElevatedRingExpressway",
                sampled,
                roadWidth: 10.2f,
                asphaltMat: _runtimeAsphaltMat,
                concreteMat: _runtimeConcreteMat,
                roadWhiteMat: _roadWhiteMaterial,
                pierMat: _anthraciteMaterial,
                isElevatedViaduct: true,
                buildPiers: true,
                pierSpacing: 22f,
                shouldSkipPierAt: p => IsNearAnyRoadOrCanal(p.x, p.z, 6.2f));

            // Double-arm highway streetlamps along the elevated deck median
            if (expressway != null && _doubleLampPrefab != null)
            {
                float accum = 0f;
                float nextLamp = 18f;
                for (int i = 1; i < sampled.Length - 1; i++)
                {
                    accum += Vector3.Distance(sampled[i - 1], sampled[i]);
                    if (accum < nextLamp) continue;
                    nextLamp += 26f;

                    Vector3 p = sampled[i];
                    if (p.y < 1.5f) continue;
                    Vector3 tan = ProceduralRoadMeshBuilder.ComputeTangentXZ(sampled, i);
                    float yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg + 90f;
                    var dl = ModelAutoFitUtility.InstantiateGroundedAtOrigin(_doubleLampPrefab, expressway, $"HighwayLamp_{i}", p + Vector3.up * 0.02f, targetHeight: 5.0f, yawDegrees: yaw);
                    ModelAutoFitUtility.EnableInstancingRecursive(dl);
                }
            }

            // Register BOTH directional highway lanes (forward & reverse) for live 3D curved/sloped vehicle traffic!
            _curvedTrafficRoutes.Add(ProceduralRoadMeshBuilder.OffsetPathLateral(sampled, +2.45f, yOffset: 0.02f, reverse: false));
            _curvedTrafficRoutes.Add(ProceduralRoadMeshBuilder.OffsetPathLateral(sampled, -2.45f, yOffset: 0.02f, reverse: true));
        }

        private void BuildCurvedSouthernBypass()
        {
            // Scenic sweeping curved arterial road across the Southern valley, rising smoothly over the canal!
            var controlPoints = new[]
            {
                new Vector3(-142f, 0.02f, -112f),
                new Vector3(-92f,  0.02f, -118f),
                new Vector3(-36f,  0.02f, -114f),
                new Vector3( 24f,  0.02f, -108f),
                new Vector3( 76f,  0.02f, -114f),
                new Vector3(114f,  0.02f, -118f),
                new Vector3(SampleCanalCenterX(-118f), 1.85f, -118f), // Arched bridge crest over the canal!
                new Vector3(148f,  0.02f, -116f),
                new Vector3(198f,  0.02f, -102f)
            };

            Vector3[] sampled = ProceduralRoadMeshBuilder.SampleCatmullRom(controlPoints, samplesPerSegment: 9);

            ProceduralRoadMeshBuilder.BuildCurvedRoad(
                _envRoot,
                "CurvedSouthernBypass",
                sampled,
                roadWidth: 7.4f,
                asphaltMat: _runtimeAsphaltMat,
                concreteMat: _runtimeConcreteMat,
                roadWhiteMat: _roadWhiteMaterial,
                pierMat: _runtimeConcreteMat,
                isElevatedViaduct: false,
                buildPiers: true,
                pierSpacing: 12f,
                shouldSkipPierAt: p => p.y < 0.7f);

            _curvedTrafficRoutes.Add(ProceduralRoadMeshBuilder.OffsetPathLateral(sampled, +1.75f, yOffset: 0.02f, reverse: false));
            _curvedTrafficRoutes.Add(ProceduralRoadMeshBuilder.OffsetPathLateral(sampled, -1.75f, yOffset: 0.02f, reverse: true));
        }

        // ==================== AVENUES WITH ARCHED CANAL BRIDGES & ROUNDABOUT BLENDING ====================

        private void BuildHorizontalRoadWithBridges(RoadSpec road)
        {
            float canalX = SampleCanalCenterX(road.Center);
            const float bridgeHalfSpan = 13.5f;
            float bridgeLeft = canalX - bridgeHalfSpan;
            float bridgeRight = canalX + bridgeHalfSpan;

            // Split flat asphalt around the canal so the shimmering water flows cleanly UNDER the arched bridge!
            BuildFlatHorizontalRoadSegment($"{road.Name}_West", road.Center, RoadXMin, bridgeLeft, road.Width);
            BuildFlatHorizontalRoadSegment($"{road.Name}_East", road.Center, bridgeRight, RoadXMax, road.Width);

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
                shouldSkipPierAt: p => Mathf.Abs(p.x - canalX) < 4.5f || p.y < 0.85f);
        }

        private void BuildFlatHorizontalRoadSegment(string segName, float zCenter, float xStart, float xEnd, float roadWidth)
        {
            float len = xEnd - xStart;
            if (len <= 0.5f) return;
            CreateBox(segName, new Vector3((xStart + xEnd) * 0.5f, -0.05f, zCenter), new Vector3(len, 0.08f, roadWidth), _runtimeAsphaltMat);

            float curbNZ = zCenter + roadWidth * 0.5f + 0.35f;
            float curbSZ = zCenter - roadWidth * 0.5f - 0.35f;

            float cursor = xStart;
            for (int v = 0; v < VerticalAvenues.Length; v++)
            {
                float vx = VerticalAvenues[v].Center;
                if (vx < xStart - 8f || vx > xEnd + 8f) continue;

                float clearance = IsRoundaboutAt(vx, zCenter) ? RoundaboutOuterRadius + 0.5f : VerticalAvenues[v].Width * 0.5f;
                float cutStart = Mathf.Clamp(vx - clearance, xStart, xEnd);
                float cutEnd = Mathf.Clamp(vx + clearance, xStart, xEnd);

                CreateHorizontalCurbSegment(segName, v, cursor, cutStart, curbNZ, curbSZ);
                cursor = Mathf.Max(cursor, cutEnd);
            }
            CreateHorizontalCurbSegment(segName, VerticalAvenues.Length, cursor, xEnd, curbNZ, curbSZ);

            bool isDetailedZone = zCenter >= -75f && zCenter <= 95f;
            float dashStep = isDetailedZone ? 5.5f : 11f;
            for (float x = xStart + 4f; x < xEnd - 4f; x += dashStep)
            {
                if (IsNearAnyVerticalIntersection(x, zCenter, 7.6f)) continue;
                CreateBox($"{segName}_Dash", new Vector3(x, -0.004f, zCenter), new Vector3(2.4f, 0.014f, 0.22f), _roadWhiteMaterial);
            }
        }

        private void CreateHorizontalCurbSegment(string roadName, int idx, float a, float b, float curbNZ, float curbSZ)
        {
            float segLen = b - a;
            if (segLen <= 0.25f) return;
            float segCenter = (a + b) * 0.5f;
            CreateBox($"{roadName}_CurbN_{idx}", new Vector3(segCenter, -0.02f, curbNZ), new Vector3(segLen, 0.10f, 0.7f), _runtimeConcreteMat);
            CreateBox($"{roadName}_CurbS_{idx}", new Vector3(segCenter, -0.02f, curbSZ), new Vector3(segLen, 0.10f, 0.7f), _runtimeConcreteMat);
        }

        private void BuildVerticalRoad(RoadSpec road)
        {
            float length = RoadZMax - RoadZMin;
            float zCenter = (RoadZMin + RoadZMax) * 0.5f;
            CreateBox(road.Name, new Vector3(road.Center, -0.052f, zCenter), new Vector3(road.Width, 0.08f, length), _runtimeAsphaltMat);

            float curbEX = road.Center + road.Width * 0.5f + 0.35f;
            float curbWX = road.Center - road.Width * 0.5f - 0.35f;

            float cursor = RoadZMin;
            for (int h = 0; h < HorizontalAvenues.Length; h++)
            {
                float hz = HorizontalAvenues[h].Center;
                float clearance = IsRoundaboutAt(road.Center, hz)
                    ? RoundaboutOuterRadius + 0.5f
                    : HorizontalAvenues[h].Width * 0.5f + 0.7f;
                float cutStart = hz - clearance;
                float cutEnd = hz + clearance;
                CreateVerticalCurbSegment(road.Name, h, cursor, cutStart, curbEX, curbWX);
                cursor = Mathf.Max(cursor, cutEnd);
            }
            CreateVerticalCurbSegment(road.Name, HorizontalAvenues.Length, cursor, RoadZMax, curbEX, curbWX);

            bool isDetailedZone = road.Center >= -80f && road.Center <= 105f;
            float dashStep = isDetailedZone ? 5.5f : 11f;
            for (float z = RoadZMin + 4f; z < RoadZMax - 4f; z += dashStep)
            {
                if (IsNearAnyHorizontalIntersection(road.Center, z, 7.8f)) continue;
                CreateBox($"{road.Name}_Dash", new Vector3(road.Center, -0.004f, z), new Vector3(0.22f, 0.014f, 2.4f), _roadWhiteMaterial);
            }
        }

        private void CreateVerticalCurbSegment(string roadName, int idx, float a, float b, float curbEX, float curbWX)
        {
            float segLen = b - a;
            if (segLen <= 0.25f) return;
            float segCenter = (a + b) * 0.5f;
            CreateBox($"{roadName}_CurbE_{idx}", new Vector3(curbEX, -0.02f, segCenter), new Vector3(0.7f, 0.10f, segLen), _runtimeConcreteMat);
            CreateBox($"{roadName}_CurbW_{idx}", new Vector3(curbWX, -0.02f, segCenter), new Vector3(0.7f, 0.10f, segLen), _runtimeConcreteMat);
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
                    if (ix < -50f || ix > 105f) continue;
                    if (IsRoundaboutAt(ix, iz)) continue;

                    BuildCrosswalkPair(ix, iz, HorizontalAvenues[h].Width);

                    // Real Kenney traffic lights on the 4 core intersections framing the player's factories!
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
            // Core player strip trees & bushes cleanly centered in green grass verges (staggered 4.5m clear of every lamp!)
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

            // Curved streetlamps squarely on curbs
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

        // ==================== SURROUNDING INDUSTRIAL CITY BLOCKS (ORIGINAL KENNEY COLORS!) ====================

        private void PopulateMetropolisBlocks()
        {
            var xBands = new List<(float min, float max, bool isCoreCol)>();
            xBands.Add((RoadXMin + 2.5f, VerticalAvenues[0].Center - VerticalAvenues[0].Width * 0.5f, false));
            for (int v = 0; v < VerticalAvenues.Length - 1; v++)
            {
                float left = VerticalAvenues[v].Center + VerticalAvenues[v].Width * 0.5f;
                float right = VerticalAvenues[v + 1].Center - VerticalAvenues[v + 1].Width * 0.5f;
                bool isCore = Mathf.Abs(VerticalAvenues[v].Center - (-6f)) < 0.5f;
                xBands.Add((left, right, isCore));
            }
            xBands.Add((VerticalAvenues[VerticalAvenues.Length - 1].Center + VerticalAvenues[VerticalAvenues.Length - 1].Width * 0.5f, RoadXMax - 2.5f, false));

            var zBands = new List<(float min, float max, bool isPlayerRow)>();
            zBands.Add((RoadZMin + 2.5f, HorizontalAvenues[0].Center - HorizontalAvenues[0].Width * 0.5f, false));
            for (int h = 0; h < HorizontalAvenues.Length - 1; h++)
            {
                float bottom = HorizontalAvenues[h].Center + HorizontalAvenues[h].Width * 0.5f;
                float top = HorizontalAvenues[h + 1].Center - HorizontalAvenues[h + 1].Width * 0.5f;
                bool isPlayerRow =
                    Mathf.Abs(HorizontalAvenues[h].Center - (-6f)) < 0.5f ||
                    Mathf.Abs(HorizontalAvenues[h].Center - 23.75f) < 0.5f;
                zBands.Add((bottom, top, isPlayerRow));
            }
            zBands.Add((HorizontalAvenues[HorizontalAvenues.Length - 1].Center + HorizontalAvenues[HorizontalAvenues.Length - 1].Width * 0.5f, RoadZMax - 2.5f, false));

            for (int r = 0; r < zBands.Count; r++)
            {
                var zb = zBands[r];
                float rawDepth = zb.max - zb.min;
                float yardDepth = Mathf.Clamp(rawDepth - 4.4f, 16.0f, 20.4f);
                float centerZ = (zb.min + zb.max) * 0.5f;

                for (int c = 0; c < xBands.Count; c++)
                {
                    var xb = xBands[c];

                    // Keep the player's own 2 factory strip rows dedicated to player parcels & wooded expansion meadows!
                    if (xb.isCoreCol && zb.isPlayerRow) continue;

                    if (xb.isCoreCol)
                    {
                        float leftCenterX = xb.min + 15.2f;
                        float rightCenterX = xb.max - 15.2f;
                        TryPlaceIndustrialBlock($"Block_{r}_{c}A", new Vector3(leftCenterX, 0f, centerZ), 22.8f, yardDepth, ComputeBlockHash(c * 2, r));
                        TryPlaceIndustrialBlock($"Block_{r}_{c}B", new Vector3(rightCenterX, 0f, centerZ), 22.8f, yardDepth, ComputeBlockHash(c * 2 + 1, r));

                        if (Mathf.Abs(centerZ - 24f) < 110f && !IsInsideAnyHill(28.25f, centerZ, 0.9f))
                        {
                            SpawnTree(_envRoot, new Vector3(28.25f, -0.06f, centerZ - 4.8f), 0.95f);
                            SpawnTree(_envRoot, new Vector3(28.25f, -0.06f, centerZ + 4.8f), 0.92f);
                        }
                    }
                    else
                    {
                        float rawWidth = xb.max - xb.min;
                        // Wide canal corridor band ([100..161]): leave canal water clear and add waterside green parks or docks!
                        if (rawWidth > 40f)
                        {
                            float canalX = SampleCanalCenterX(centerZ);
                            // Place compact riverside shipping/industrial yard on whichever bank has more room
                            float westSpace = (canalX - CanalWaterWidth * 0.5f - 2.5f) - xb.min;
                            float eastSpace = xb.max - (canalX + CanalWaterWidth * 0.5f + 2.5f);
                            if (westSpace >= 15.5f)
                            {
                                float wx = (xb.min + (canalX - CanalWaterWidth * 0.5f - 2.5f)) * 0.5f;
                                TryPlaceIndustrialBlock($"CanalDockW_{r}", new Vector3(wx, 0f, centerZ), Mathf.Min(19.5f, westSpace - 2.4f), yardDepth, ComputeBlockHash(c * 3 + 1, r));
                            }
                            if (eastSpace >= 15.5f)
                            {
                                float ex = ((canalX + CanalWaterWidth * 0.5f + 2.5f) + xb.max) * 0.5f;
                                TryPlaceIndustrialBlock($"CanalDockE_{r}", new Vector3(ex, 0f, centerZ), Mathf.Min(19.5f, eastSpace - 2.4f), yardDepth, ComputeBlockHash(c * 3 + 2, r));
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
            // Keep hills, elevated expressway ramp touchdowns, and curved southern bypass completely unobstructed!
            if (IsInsideAnyHill(center.x, center.z, 0.88f)) return;
            if (Mathf.Abs(center.x - SampleCanalCenterX(center.z)) < CanalWaterWidth * 0.5f + width * 0.5f + 2.5f) return;
            if (center.z < -104f && center.z > -126f) return; // Southern Curved Bypass greenway corridor
            if (center.x < -76f && center.x > -104f && center.z < -75f) return; // SW Expressway ramp touchdown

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
                case 0: // Dense Heavy Manufacturing Plant (3 buildings + 1 utility prop)
                    BuildScenicFactory(blk, new Vector3(-5.2f * sx, yardTopY, 2.2f * sz), 9.0f * sx, 9.2f * sz, 4.7f, blockHash);
                    BuildScenicFactory(blk, new Vector3(4.8f * sx, yardTopY, 3.0f * sz), 8.2f * sx, 7.6f * sz, 4.0f, blockHash + 5);
                    BuildScenicFactory(blk, new Vector3(-4.8f * sx, yardTopY, -5.4f * sz), 9.4f * sx, 5.2f * sz, 3.6f, blockHash + 11);
                    PlaceScenicProp(blk, new Vector3(5.2f * sx, yardTopY, -4.8f * sz), 4.2f, 5.6f, 4.2f, 0f, blockHash + 2);
                    break;

                case 1: // Dense Logistics & Distribution Hub (3 buildings + 2 containers)
                    BuildScenicFactory(blk, new Vector3(-4.0f * sx, yardTopY, 2.6f * sz), 11.4f * sx, 8.6f * sz, 4.8f, blockHash + 1);
                    BuildScenicFactory(blk, new Vector3(6.2f * sx, yardTopY, 2.8f * sz), 6.8f * sx, 8.2f * sz, 3.8f, blockHash + 7);
                    BuildScenicFactory(blk, new Vector3(5.0f * sx, yardTopY, -5.0f * sz), 8.6f * sx, 5.6f * sz, 3.5f, blockHash + 13);
                    PlaceScenicProp(blk, new Vector3(-6.4f * sx, yardTopY, -5.2f * sz), 4.2f, 4.2f, 3.8f, 90f, blockHash + 3);
                    PlaceScenicProp(blk, new Vector3(-1.8f * sx, yardTopY, -5.2f * sz), 4.2f, 4.2f, 3.8f, 0f, blockHash + 4);
                    break;

                case 2: // Dense Clean Energy & Industrial Tech Complex (3 plants + solar & wind pad)
                    BuildScenicFactory(blk, new Vector3(-5.0f * sx, yardTopY, 2.4f * sz), 9.2f * sx, 8.8f * sz, 4.6f, blockHash + 2);
                    BuildScenicFactory(blk, new Vector3(-5.0f * sx, yardTopY, -5.2f * sz), 9.2f * sx, 5.6f * sz, 3.8f, blockHash + 8);
                    BuildScenicFactory(blk, new Vector3(5.2f * sx, yardTopY, 3.4f * sz), 8.0f * sx, 7.2f * sz, 4.2f, blockHash + 14);
                    PlaceScenicProp(blk, new Vector3(3.4f * sx, yardTopY, -4.6f * sz), 4.0f, 4.2f, 4.0f, 0f, blockHash + 6);
                    PlaceScenicProp(blk, new Vector3(7.6f * sx, yardTopY, -4.6f * sz), 3.4f, 6.8f, 3.6f, 90f, blockHash + 9);
                    break;

                case 3: // Quad-Zone Industrial Complex (3 factories + 2 silos)
                    BuildScenicFactory(blk, new Vector3(-5.0f * sx, yardTopY, 2.8f * sz), 8.8f * sx, 8.2f * sz, 4.5f, blockHash + 3);
                    BuildScenicFactory(blk, new Vector3(5.0f * sx, yardTopY, -2.6f * sz), 8.8f * sx, 8.4f * sz, 4.3f, blockHash + 9);
                    BuildScenicFactory(blk, new Vector3(-5.0f * sx, yardTopY, -5.0f * sz), 8.6f * sx, 5.4f * sz, 3.7f, blockHash + 15);
                    PlaceScenicProp(blk, new Vector3(3.6f * sx, yardTopY, 5.2f * sz), 3.8f, 5.4f, 3.8f, 0f, blockHash + 1);
                    PlaceScenicProp(blk, new Vector3(7.6f * sx, yardTopY, 5.2f * sz), 3.6f, 5.4f, 3.6f, 90f, blockHash + 5);
                    break;

                case 4: // High-Density 4-Factory City Block
                    BuildScenicFactory(blk, new Vector3(-5.4f * sx, yardTopY, 3.8f * sz), 8.4f * sx, 7.2f * sz, 4.2f, blockHash + 4);
                    BuildScenicFactory(blk, new Vector3(4.8f * sx, yardTopY, 3.8f * sz), 9.0f * sx, 7.2f * sz, 4.6f, blockHash + 8);
                    BuildScenicFactory(blk, new Vector3(-5.4f * sx, yardTopY, -4.0f * sz), 8.4f * sx, 6.8f * sz, 3.9f, blockHash + 12);
                    BuildScenicFactory(blk, new Vector3(4.8f * sx, yardTopY, -4.0f * sz), 9.0f * sx, 6.8f * sz, 4.1f, blockHash + 16);
                    break;

                default: // Style 5: Refinery, Processing Hall & Silo Row
                    BuildScenicFactory(blk, new Vector3(-4.6f * sx, yardTopY, 2.2f * sz), 10.0f * sx, 9.2f * sz, 5.0f, blockHash + 5);
                    BuildScenicFactory(blk, new Vector3(-4.6f * sx, yardTopY, -5.4f * sz), 10.0f * sx, 5.2f * sz, 3.8f, blockHash + 10);
                    PlaceScenicProp(blk, new Vector3(5.6f * sx, yardTopY, 5.0f * sz), 4.2f, 6.2f, 3.8f, 0f, blockHash + 1);
                    PlaceScenicProp(blk, new Vector3(5.6f * sx, yardTopY, 0.2f * sz), 4.2f, 5.6f, 3.8f, 90f, blockHash + 3);
                    PlaceScenicProp(blk, new Vector3(5.6f * sx, yardTopY, -4.8f * sz), 4.0f, 7.4f, 3.8f, 0f, blockHash + 4);
                    break;
            }

            // Boulevard greenery tucked cleanly in the green verge outside yellow trim (keeping clear of roundabouts!)
            float distSqFromCenter = (center.x - 28f) * (center.x - 28f) + (center.z - 24f) * (center.z - 24f);
            if (distSqFromCenter < 160f * 160f)
            {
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
        }

        private void TrySpawnVergeTree(Vector3 pos, float scale)
        {
            if (IsNearAnyRoundabout(pos.x, pos.z, RoundaboutOuterRadius + 2.0f)) return;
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

        // ==================== GEOMETRIC HELPERS ====================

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

        private static bool IsInsideAnyHill(float x, float z, float radiusFactor)
        {
            for (int i = 0; i < ValleyHills.Length; i++)
            {
                var h = ValleyHills[i];
                float dx = (x - h.Center.x) / (h.RadiusX * radiusFactor);
                float dz = (z - h.Center.z) / (h.RadiusZ * radiusFactor);
                if (dx * dx + dz * dz < 1f) return true;
            }
            return false;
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

        private static bool IsNearAnyRoadOrCanal(float x, float z, float margin)
        {
            if (Mathf.Abs(x - SampleCanalCenterX(z)) < CanalWaterWidth * 0.5f + margin) return true;
            for (int i = 0; i < VerticalAvenues.Length; i++)
            {
                if (Mathf.Abs(x - VerticalAvenues[i].Center) < margin) return true;
            }
            for (int i = 0; i < HorizontalAvenues.Length; i++)
            {
                if (Mathf.Abs(z - HorizontalAvenues[i].Center) < margin) return true;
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
