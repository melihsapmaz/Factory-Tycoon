using System.Collections;
using System.Collections.Generic;
using FactoryTycoon.Simulation;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Procedural 1-to-1 3D implementation of the approved v6 Organik OSB Master Plan:
    /// - 2+2 divided 4-lane outer Ring Highway with central concrete+green median barrier and arched canal bridges.
    /// - 4 grade-separated 3D diamond bridge interchanges (KK1–KK4) with elevated overpass decks (+6.0m clearance)
    ///   and 4 independent non-overlapping curved quadrant slip ramps + inner/outer bridgehead roundabouts.
    /// - 9 organic curved internal OSB boulevards/collectors + 4 inner roundabouts (R1–R4) + cul-de-sac turnaround.
    /// - Road-conforming triangulated organic polygon industrial super-blocks (B1–B13, B5A, B5B) with ZERO 3x3 blocks,
    ///   ZERO direct highway entrances, ZERO solid yellow borders (subtle concrete curbs only), and un-tinted Kenney factories.
    /// - 12 fixed-size purchasable wooded plots (S0–S11, 3..7 cells per side, min 12 cells) matching MultiFactoryAndRetailSystem,
    ///   with animated tree-clearing & dust FX on purchase; Starter P1 is fixed 7x7 (49 cells) at X=[0..28], Z=[0..28].
    /// - PK1 landscaped East park (stone trails, reflective blue pond, tree groves) + acoustic highway green tree buffer.
    /// - Meandering blue industrial canal + 12 valley rim hills & hilltop wind turbines strictly outside the 2+2 Ring Highway.
    /// </summary>
    public sealed class IndustrialEnvironmentBuilder : MonoBehaviour
    {
        private readonly struct HillSpec
        {
            public readonly Vector3 Center;
            public readonly float RadiusX;
            public readonly float RadiusZ;
            public readonly float PeakHeight;
            public readonly int Seed;
            public readonly int TurbineCount;

            public HillSpec(Vector3 center, float rx, float rz, float h, int seed, int turbines)
            {
                Center = center;
                RadiusX = rx;
                RadiusZ = rz;
                PeakHeight = h;
                Seed = seed;
                TurbineCount = turbines;
            }
        }

        private readonly struct RoundaboutSpec
        {
            public readonly string Id;
            public readonly Vector2 Center;
            public readonly float OuterR;
            public readonly float InnerR;

            public RoundaboutSpec(string id, float x, float z, float rOut, float rIn)
            {
                Id = id;
                Center = new Vector2(x, z);
                OuterR = rOut;
                InnerR = rIn;
            }
        }

        private enum BlockLayoutMode
        {
            TwoRowNS = 0,
            OneRowN = 1,
            OneRowS = 2,
            OneColE = 3,
            OneColW = 4
        }

        private readonly struct OrganicBlockSpec
        {
            public readonly string Id;
            public readonly Vector2[] Poly;
            public readonly BlockLayoutMode Layout;
            public readonly int Cols;
            public readonly int Rows;
            public readonly float MainYawDeg;

            public OrganicBlockSpec(string id, Vector2[] poly, BlockLayoutMode layout, int cols, int rows, float mainYawRad)
            {
                Id = id;
                Poly = poly;
                Layout = layout;
                Cols = cols;
                Rows = rows;
                MainYawDeg = mainYawRad * Mathf.Rad2Deg;
            }
        }

        private sealed class ReserveNatureItem
        {
            public Transform Transform;
            public Vector3 WorldPos;
            public bool Cleared;
        }

        private sealed class InterchangeData
        {
            public string Id;
            public Vector3 Center;
            public Vector3 TangentXZ;
            public Vector3 InwardNormalXZ;
            public Vector3 InnerNode;
            public Vector3 OuterNode;
            public Vector3[] BridgeDeck3D;
            public Vector3[][] Ramps;
        }

        // ==================== EXACT v6 MASTER PLAN CONTROL GEOMETRY ====================

        private static readonly Vector3[] CanalControlPoints =
        {
            new Vector3(130f, 0f,  305f),
            new Vector3(122f, 0f,  225f),
            new Vector3(134f, 0f,  134f),
            new Vector3(124f, 0f,   52f),
            new Vector3(136f, 0f,  -24f),
            new Vector3(122f, 0f, -104f),
            new Vector3(134f, 0f, -190f),
            new Vector3(126f, 0f, -262f)
        };

        private static readonly Vector3[] RingHighwayControlPoints =
        {
            new Vector3(-186f, 0f, -102f),
            new Vector3(-192f, 0f,    6f),
            new Vector3(-178f, 0f,  120f),
            new Vector3(-128f, 0f,  192f),
            new Vector3( -28f, 0f,  208f),
            new Vector3(  64f, 0f,  202f),
            new Vector3( 130f, 0f,  196f),
            new Vector3( 220f, 0f,  174f),
            new Vector3( 254f, 0f,   76f),
            new Vector3( 250f, 0f,  -48f),
            new Vector3( 226f, 0f, -142f),
            new Vector3( 132f, 0f, -164f),
            new Vector3(  38f, 0f, -168f),
            new Vector3( -74f, 0f, -164f),
            new Vector3(-154f, 0f, -146f)
        };

        // 12 Valley Rim Hills strictly OUTSIDE the 2+2 Ring Highway
        private static readonly HillSpec[] ValleyHills =
        {
            new HillSpec(new Vector3(-262f, 0f,  178f), 46f, 50f, 17.5f, 11, 3),
            new HillSpec(new Vector3(-268f, 0f,   45f), 44f, 58f, 15.5f, 19, 2),
            new HillSpec(new Vector3(-260f, 0f,  -94f), 46f, 56f, 16.0f, 23, 2),
            new HillSpec(new Vector3(-190f, 0f, -222f), 56f, 40f, 15.0f, 29, 2),
            new HillSpec(new Vector3( -48f, 0f, -228f), 62f, 38f, 14.0f, 31, 0),
            new HillSpec(new Vector3(  64f, 0f, -224f), 42f, 38f, 15.0f, 37, 2),
            new HillSpec(new Vector3( 260f, 0f, -200f), 52f, 44f, 16.5f, 41, 2),
            new HillSpec(new Vector3( 322f, 0f,  -52f), 44f, 64f, 15.0f, 43, 2),
            new HillSpec(new Vector3( 320f, 0f,   86f), 46f, 60f, 17.0f, 53, 3),
            new HillSpec(new Vector3( 278f, 0f,  226f), 52f, 46f, 16.5f, 59, 3),
            new HillSpec(new Vector3(  42f, 0f,  270f), 56f, 38f, 15.5f, 61, 2),
            new HillSpec(new Vector3(-102f, 0f,  266f), 62f, 40f, 16.0f, 67, 3)
        };

        private static readonly RoundaboutSpec[] InnerRoundabouts =
        {
            new RoundaboutSpec("R1", -48f,  36f, 9.0f, 4.0f),
            new RoundaboutSpec("R2", -92f, -82f, 8.8f, 3.9f),
            new RoundaboutSpec("R3", 198f,  26f, 9.0f, 4.0f),
            new RoundaboutSpec("R4", 202f, 122f, 8.4f, 3.7f)
        };

        private static readonly Vector2[] ParkPK1Polygon =
        {
            new Vector2(210f,  58f),
            new Vector2(228f,  68f),
            new Vector2(240f,  88f),
            new Vector2(226f, 140f),
            new Vector2(212f, 152f),
            new Vector2(210f, 122f)
        };

        private static readonly OrganicBlockSpec[] IndustrialBlocks =
        {
            new OrganicBlockSpec("B1", new[] {
                new Vector2(-48f,-15f), new Vector2(56f,-15f), new Vector2(90f,-12f), new Vector2(112f,-20f),
                new Vector2(108f,-66f), new Vector2(48f,-79f), new Vector2(-22f,-83f), new Vector2(-74f,-74f)
            }, BlockLayoutMode.TwoRowNS, 5, 2, 0.0f),

            new OrganicBlockSpec("B2", new[] {
                new Vector2(-152f,-32f), new Vector2(-108f,-24f), new Vector2(-70f,-30f), new Vector2(-92f,-64f), new Vector2(-128f,-54f)
            }, BlockLayoutMode.OneRowN, 4, 1, -0.14f),

            new OrganicBlockSpec("B3", new[] {
                new Vector2(-146f,-4f), new Vector2(-110f,-2f), new Vector2(-68f,0f), new Vector2(-58f,28f),
                new Vector2(-104f,52f), new Vector2(-142f,64f), new Vector2(-147f,24f)
            }, BlockLayoutMode.TwoRowNS, 4, 2, -0.10f),

            new OrganicBlockSpec("B4", new[] {
                new Vector2(-140f,84f), new Vector2(-104f,70f), new Vector2(-56f,50f), new Vector2(-44f,100f),
                new Vector2(-34f,140f), new Vector2(-64f,154f), new Vector2(-114f,148f), new Vector2(-136f,116f)
            }, BlockLayoutMode.TwoRowNS, 4, 2, 0.14f),

            new OrganicBlockSpec("B5A", new[] {
                new Vector2(4f,68f), new Vector2(52f,68f), new Vector2(76f,66f), new Vector2(94f,86f),
                new Vector2(110f,108f), new Vector2(106f,124f), new Vector2(18f,116f)
            }, BlockLayoutMode.OneRowN, 4, 1, -0.05f),

            new OrganicBlockSpec("B5B", new[] {
                new Vector2(24f,136f), new Vector2(98f,144f), new Vector2(106f,166f), new Vector2(64f,166f), new Vector2(34f,150f)
            }, BlockLayoutMode.OneRowS, 3, 1, 0.05f),

            new OrganicBlockSpec("B6", new[] {
                new Vector2(148f,120f), new Vector2(194f,130f), new Vector2(198f,150f), new Vector2(146f,146f)
            }, BlockLayoutMode.OneRowS, 3, 1, 0.12f),

            new OrganicBlockSpec("B7", new[] {
                new Vector2(142f,24f), new Vector2(188f,34f), new Vector2(190f,112f), new Vector2(144f,98f), new Vector2(138f,54f)
            }, BlockLayoutMode.TwoRowNS, 3, 2, -0.05f),

            new OrganicBlockSpec("B8", new[] {
                new Vector2(148f,6f), new Vector2(190f,16f), new Vector2(192f,-54f), new Vector2(144f,-58f), new Vector2(150f,-22f)
            }, BlockLayoutMode.TwoRowNS, 3, 2, 0.03f),

            new OrganicBlockSpec("B9", new[] {
                new Vector2(-80f,-94f), new Vector2(-22f,-102f), new Vector2(48f,-98f), new Vector2(102f,-88f),
                new Vector2(104f,-120f), new Vector2(42f,-128f), new Vector2(-26f,-130f), new Vector2(-84f,-120f)
            }, BlockLayoutMode.OneRowN, 5, 1, -0.02f),

            new OrganicBlockSpec("B10", new[] {
                new Vector2(142f,-76f), new Vector2(192f,-74f), new Vector2(190f,-104f), new Vector2(144f,-108f)
            }, BlockLayoutMode.OneRowN, 3, 1, -0.04f),

            new OrganicBlockSpec("B11", new[] {
                new Vector2(-38f,48f), new Vector2(-14f,46f), new Vector2(-12f,64f), new Vector2(1f,112f),
                new Vector2(12f,152f), new Vector2(-12f,144f), new Vector2(-26f,98f)
            }, BlockLayoutMode.OneColE, 1, 4, -0.22f),

            new OrganicBlockSpec("B12", new[] {
                new Vector2(-176f,26f), new Vector2(-162f,26f), new Vector2(-158f,74f), new Vector2(-172f,74f)
            }, BlockLayoutMode.OneColE, 1, 3, -0.08f),

            new OrganicBlockSpec("B13", new[] {
                new Vector2(210f,-10f), new Vector2(232f,-14f), new Vector2(232f,-50f), new Vector2(222f,-116f),
                new Vector2(208f,-122f), new Vector2(210f,-64f)
            }, BlockLayoutMode.OneColW, 1, 5, 0.06f)
        };

        private const float CanalWaterWidth = 15.5f;
        private static Vector3[] _cachedCanalSamples;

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
        private readonly List<Vector3[]> _internalTrafficRoutes = new List<Vector3[]>();
        private readonly List<Vector3[]> _interchangeTrafficRoutes = new List<Vector3[]>();
        private readonly List<InterchangeData> _interchanges = new List<InterchangeData>();
        private readonly List<Rect> _purchasableWorldRects = new List<Rect>();
        private readonly List<Vector3> _roadCurbExclusions = new List<Vector3>();

        private Vector3[] _ringHighwaySamples;
        private Vector3[] _mainSpinalSamples;
        private Vector3[] _northArcSamples;
        private Vector3[] _westDiagSamples;
        private Vector3[] _southWfSamples;
        private Vector3[] _eastBankSamples;
        private Vector3[] _nwServiceSamples;

        private Material _lampEmissiveMat;
        private Material _runtimeWindowMat;
        private Material _runtimeAsphaltMat;
        private Material _runtimeConcreteMat;
        private Material _runtimeGrassMat;
        private Material _runtimeHillGrassMat;
        private Material _runtimeParkGrassMat;
        private Material _runtimeParkPathMat;
        private Material _runtimeWaterMat;
        private Material _runtimeSteelMat;
        private Material _runtimeOrangeMat;
        private Material _runtimeDustMat;

        public IReadOnlyList<Light> StreetLampLights => _streetLampLights;
        public Material StreetLampEmissiveMaterial => _lampEmissiveMat;
        public Material RuntimeWindowMaterial => _runtimeWindowMat;
        public IReadOnlyList<Vector3[]> ClosedRingHighwayLanes => _closedRingHighwayLanes;
        public IReadOnlyList<Vector3[]> RoundaboutTrafficLoops => _roundaboutTrafficLoops;
        public IReadOnlyList<Vector3[]> InternalTrafficRoutes => _internalTrafficRoutes;
        public IReadOnlyList<Vector3[]> InterchangeTrafficRoutes => _interchangeTrafficRoutes;
        public Vector3[] MainSpinalRoadPath => _mainSpinalSamples;

        public static float SampleCanalCenterX(float z)
        {
            if (_cachedCanalSamples == null || _cachedCanalSamples.Length < 2)
            {
                _cachedCanalSamples = ProceduralRoadMeshBuilder.SampleCatmullRom(CanalControlPoints, 14, closed: false);
            }

            // Canal runs North (+305) -> South (-262) monotonically in Z
            if (z >= _cachedCanalSamples[0].z) return _cachedCanalSamples[0].x;
            int last = _cachedCanalSamples.Length - 1;
            if (z <= _cachedCanalSamples[last].z) return _cachedCanalSamples[last].x;

            for (int i = 0; i < last; i++)
            {
                Vector3 a = _cachedCanalSamples[i];
                Vector3 b = _cachedCanalSamples[i + 1];
                if (z <= a.z && z >= b.z)
                {
                    float t = Mathf.InverseLerp(a.z, b.z, z);
                    return Mathf.Lerp(a.x, b.x, t);
                }
            }
            return 128f;
        }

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
            _internalTrafficRoutes.Clear();
            _interchangeTrafficRoutes.Clear();
            _interchanges.Clear();
            _purchasableWorldRects.Clear();
            _roadCurbExclusions.Clear();
            _treeSpawnCounter = 0;
            _neighborSpawnCounter = 0;

            SetupMaterials();
            CachePurchasablePlotRects();

            _envRoot = new GameObject("IndustrialZoneEnvironment").transform;
            _envRoot.SetParent(transform, false);

            // 1. Lush Valley Grass Floor (720m x 660m, top at Y = -0.06)
            CreateBox("WorldBaseGrassPlane", new Vector3(24f, -0.16f, 20f), new Vector3(720f, 0.2f, 660f), _runtimeGrassMat);

            // 2. Meandering Curved Industrial Canal
            BuildIndustrialCanal();

            // 3. 12 Rolling Valley Rim Hills + Pine Forests + Wind Turbines (strictly outside 2+2 Ring Highway!)
            BuildRollingHillsAndForests();

            // 4. 2+2 Divided Outer Ring Highway (4 lanes + central concrete/green median + arched canal bridges)
            BuildDividedOuterRingHighway();

            // 5. 4 Grade-Separated 3D Bridge Interchanges (KK1–KK4)
            BuildAllBridgeInterchanges();

            // 6. 9 Organic Curved Internal OSB Roads + 4 Inner Roundabouts (R1–R4) + Cul-De-Sac
            BuildInternalOrganicRoadNetwork();

            // 7. Organic Road-Conforming Industrial Super-Blocks (B1–B13, B5A, B5B) — ZERO yellow borders, ZERO 3x3!
            BuildAllOrganicIndustrialBlocks();

            // 8. PK1 Large Landscaped Park (East of B7 — pond, curved stone trails, lush forest)
            BuildParkPK1();

            // 9. Acoustic Highway Green Tree Buffer lining inside of 2+2 Ring Highway
            BuildHighwayAcousticTreeBuffer();

            // 10. Core Central Campus Boulevard Landscaping (Streetlamps & verge trees along Ana Bulvar / Kuzey Yay)
            BuildCoreBoulevardLandscaping();

            // 11. 12 Fixed-Size Wooded Purchasable OSB Plots (S0–S11, 3..7 per side, min 12 cells)
            BuildWoodedPurchasablePlots();

            // 12. Export smooth right-hand internal & interchange traffic routes for IndustrialLifeController
            BuildTrafficRoutes();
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

            _runtimeHillGrassMat = CloneTinted(_grassMaterial ?? _runtimeGrassMat, "M_RuntimeHillGrass", new Color(0.36f, 0.66f, 0.27f, 1f));
            _runtimeParkGrassMat = CloneTinted(_grassMaterial ?? _runtimeGrassMat, "M_RuntimeParkGrass", new Color(0.32f, 0.72f, 0.30f, 1f));
            _runtimeParkPathMat = CloneTinted(_concreteMaterial ?? _runtimeConcreteMat, "M_RuntimeParkPath", new Color(0.84f, 0.80f, 0.70f, 1f));
            _runtimeDustMat = CloneTinted(_concreteMaterial ?? _woodTrunkMaterial, "M_RuntimeClearingDust", new Color(0.84f, 0.77f, 0.64f, 1f));

            _runtimeWaterMat = new Material(_steelBlueMaterial != null ? _steelBlueMaterial : _glassMaterial);
            _runtimeWaterMat.name = "M_RuntimeCanalWater";
            _runtimeWaterMat.enableInstancing = true;
            if (_runtimeWaterMat.HasProperty("_BaseMap")) _runtimeWaterMat.SetTexture("_BaseMap", null);
            if (_runtimeWaterMat.HasProperty("_BaseColor")) _runtimeWaterMat.SetColor("_BaseColor", new Color(0.11f, 0.53f, 0.77f, 1f));
            if (_runtimeWaterMat.HasProperty("_Smoothness")) _runtimeWaterMat.SetFloat("_Smoothness", 0.90f);
            if (_runtimeWaterMat.HasProperty("_Metallic")) _runtimeWaterMat.SetFloat("_Metallic", 0.08f);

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

        private static Material CloneTinted(Material source, string matName, Color tint)
        {
            var m = new Material(source) { name = matName, enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            return m;
        }

        private void CachePurchasablePlotRects()
        {
            var plots = MultiFactoryAndRetailSystem.DefaultPurchasablePlots;
            for (int i = 0; i < plots.Length; i++)
            {
                var p = plots[i];
                _purchasableWorldRects.Add(new Rect(p.OriginX * _cellSize, p.OriginZ * _cellSize, p.Width * _cellSize, p.Depth * _cellSize));
            }
        }

        // ==================== 1. CANAL & VALLEY RIM HILLS ====================

        private void BuildIndustrialCanal()
        {
            _cachedCanalSamples = ProceduralRoadMeshBuilder.SampleCatmullRom(CanalControlPoints, 14, closed: false);
            ProceduralRoadMeshBuilder.BuildCurvedCanal(
                _envRoot,
                "MeanderingIndustrialCanal",
                _cachedCanalSamples,
                CanalWaterWidth,
                _runtimeWaterMat,
                _runtimeConcreteMat);
        }

        private void BuildRollingHillsAndForests()
        {
            var hillsRoot = new GameObject("ValleyHillsAndForests").transform;
            hillsRoot.SetParent(_envRoot, false);

            for (int i = 0; i < ValleyHills.Length; i++)
            {
                var h = ValleyHills[i];
                ProceduralRoadMeshBuilder.BuildSculptedHill(
                    hillsRoot,
                    $"ValleyHill_{i}",
                    h.Center,
                    h.RadiusX,
                    h.RadiusZ,
                    h.PeakHeight,
                    h.Seed,
                    _runtimeHillGrassMat);

                for (int t = 0; t < 18; t++)
                {
                    int th = ComputeBlockHash(i * 31 + t, h.Seed + t * 7);
                    float ang = (th % 360) * Mathf.Deg2Rad;
                    float radial = 0.16f + ((th / 360) % 56) / 100f;
                    float wx = h.Center.x + Mathf.Cos(ang) * h.RadiusX * radial;
                    float wz = h.Center.z + Mathf.Sin(ang) * h.RadiusZ * radial;
                    if (IsNearCanal(wx, wz, 6f)) continue;
                    float wy = ProceduralRoadMeshBuilder.SampleHillHeight(h.Center, h.RadiusX, h.RadiusZ, h.PeakHeight, h.Seed, wx, wz);
                    SpawnTree(hillsRoot, new Vector3(wx, wy - 0.14f, wz), 1.05f + (th % 4) * 0.18f);
                }

                if (h.TurbineCount > 0 && _windTurbinePrefab != null)
                {
                    for (int w = 0; w < h.TurbineCount; w++)
                    {
                        float ox = (w - (h.TurbineCount - 1) * 0.5f) * 16f;
                        float oz = ((w % 2) - 0.5f) * 9f;
                        float wx = h.Center.x + ox;
                        float wz = h.Center.z + oz;
                        float wy = ProceduralRoadMeshBuilder.SampleHillHeight(h.Center, h.RadiusX, h.RadiusZ, h.PeakHeight, h.Seed, wx, wz);
                        var wt = ModelAutoFitUtility.InstantiateUniformHeight(
                            _windTurbinePrefab,
                            hillsRoot,
                            $"HillTurbine_{i}_{w}",
                            new Vector3(wx, wy - 0.16f, wz),
                            targetHeight: 16.5f,
                            yawDegrees: -45f + w * 18f);
                        ModelAutoFitUtility.EnableInstancingRecursive(wt);
                    }
                }
            }
        }

        // ==================== 2. 2+2 DIVIDED OUTER RING HIGHWAY ====================

        private void BuildDividedOuterRingHighway()
        {
            _ringHighwaySamples = ProceduralRoadMeshBuilder.SampleCatmullRom(RingHighwayControlPoints, 14, closed: true);
            ApplyCanalBridgeArch(_ringHighwaySamples, archHalfSpan: 17.5f, peakY: 2.95f);

            ProceduralRoadMeshBuilder.BuildDividedFourLaneHighway(
                _envRoot,
                "DividedRingHighway_2Plus2",
                _ringHighwaySamples,
                _runtimeAsphaltMat,
                _runtimeConcreteMat,
                _roadWhiteMaterial,
                _runtimeParkGrassMat,
                _anthraciteMaterial,
                closed: true);

            // Export ALL 4 right-hand closed lanes for smooth zero-vanishing highway traffic!
            // Inner carriageway (+3.3 fast, +6.5 slow) travels forward; Outer carriageway (-3.3 fast, -6.5 slow) reversed!
            _closedRingHighwayLanes.Add(ProceduralRoadMeshBuilder.OffsetPathLateral(_ringHighwaySamples, +3.3f, yOffset: 0.04f, reverse: false, closed: true));
            _closedRingHighwayLanes.Add(ProceduralRoadMeshBuilder.OffsetPathLateral(_ringHighwaySamples, +6.5f, yOffset: 0.04f, reverse: false, closed: true));
            _closedRingHighwayLanes.Add(ProceduralRoadMeshBuilder.OffsetPathLateral(_ringHighwaySamples, -3.3f, yOffset: 0.04f, reverse: true, closed: true));
            _closedRingHighwayLanes.Add(ProceduralRoadMeshBuilder.OffsetPathLateral(_ringHighwaySamples, -6.5f, yOffset: 0.04f, reverse: true, closed: true));
        }

        // ==================== 3. FOUR 3D DIAMOND BRIDGE INTERCHANGES (KK1–KK4) ====================

        private void BuildAllBridgeInterchanges()
        {
            var specs = new (string id, float approxX, float approxZ)[]
            {
                ("KK1_West",      -190f,  -24f),
                ("KK2_North",       30f,  204f),
                ("KK3_East",       252f,   30f),
                ("KK4_SouthWest", -136f, -152f)
            };

            var kkRoot = new GameObject("BridgeInterchanges_KK1_KK4").transform;
            kkRoot.SetParent(_envRoot, false);

            for (int s = 0; s < specs.Length; s++)
            {
                var data = ComputeInterchangeData(specs[s].id, specs[s].approxX, specs[s].approxZ);
                _interchanges.Add(data);

                ProceduralRoadMeshBuilder.BuildDiamondBridgeInterchange(
                    kkRoot,
                    data.Id,
                    data.Center,
                    data.TangentXZ,
                    data.InwardNormalXZ,
                    data.InnerNode,
                    data.OuterNode,
                    data.BridgeDeck3D,
                    data.Ramps,
                    _runtimeAsphaltMat,
                    _runtimeConcreteMat,
                    _roadWhiteMaterial,
                    _runtimeParkGrassMat,
                    _anthraciteMaterial);

                // Orbiting traffic loops around inner bridgehead roundabouts (counter-clockwise right-hand!)
                _roundaboutTrafficLoops.Add(BuildCounterClockwiseRoundaboutLoop(data.InnerNode, radius: 5.2f));
            }
        }

        private InterchangeData ComputeInterchangeData(string id, float approxX, float approxZ)
        {
            int n = _ringHighwaySamples.Length - 1;
            int bestI = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                float d = Mathf.Sqrt((_ringHighwaySamples[i].x - approxX) * (_ringHighwaySamples[i].x - approxX) +
                                     (_ringHighwaySamples[i].z - approxZ) * (_ringHighwaySamples[i].z - approxZ));
                if (d < bestD) { bestD = d; bestI = i; }
            }

            Vector3 center = new Vector3(_ringHighwaySamples[bestI].x, 0f, _ringHighwaySamples[bestI].z);
            Vector3 prev = _ringHighwaySamples[(bestI - 2 + n) % n];
            Vector3 next = _ringHighwaySamples[(bestI + 2) % n];
            Vector3 tan = new Vector3(next.x - prev.x, 0f, next.z - prev.z).normalized;
            Vector3 inNorm = new Vector3(tan.z, 0f, -tan.x);
            if (Vector3.Dot(inNorm, new Vector3(20f - center.x, 0f, 20f - center.z)) < 0f)
            {
                inNorm = -inNorm;
            }

            Vector3 W(float along, float inDist, float y = 0f) =>
                new Vector3(center.x + tan.x * along + inNorm.x * inDist, y, center.z + tan.z * along + inNorm.z * inDist);

            Vector3 innerNode = W(0f, 30f);
            Vector3 outerNode = W(0f, -29f);

            // Smooth 27-point elevated 3D overpass deck spanning cleanly between outerNode rim (-22.8m) and innerNode rim (+22.8m):
            // NEVER enters the roundabout asphalt rings! Flat Y=+5.8m over the full 17.4m 2+2 highway with smooth cosine ramps!
            const int deckPts = 26;
            var bridgeDeck3D = new Vector3[deckPts + 1];
            for (int i = 0; i <= deckPts; i++)
            {
                float t = i / (float)deckPts;
                float inDist = Mathf.Lerp(-23.0f, 23.0f, t);
                float absD = Mathf.Abs(inDist);
                float elev;
                if (absD <= 9.6f)
                {
                    elev = 5.8f;
                }
                else if (absD < 22.6f)
                {
                    float u = (absD - 9.6f) / (22.6f - 9.6f);
                    elev = 5.8f * 0.5f * (1f + Mathf.Cos(u * Mathf.PI));
                }
                else
                {
                    elev = 0.005f;
                }
                bridgeDeck3D[i] = W(0f, inDist, elev);
            }

            // Four independent non-overlapping smooth curved quadrant slip ramps
            var ramps = new Vector3[4][];
            ramps[0] = ProceduralRoadMeshBuilder.SampleCatmullRom(new[] { W(6.8f, 30f), W(20f, 26f), W(36f, 15f), W(54f, 8.2f) }, 8, false);
            ramps[1] = ProceduralRoadMeshBuilder.SampleCatmullRom(new[] { W(-54f, 8.2f), W(-36f, 15f), W(-20f, 26f), W(-6.8f, 30f) }, 8, false);
            ramps[2] = ProceduralRoadMeshBuilder.SampleCatmullRom(new[] { W(54f, -8.2f), W(36f, -15f), W(20f, -25f), W(6.4f, -29f) }, 8, false);
            ramps[3] = ProceduralRoadMeshBuilder.SampleCatmullRom(new[] { W(-6.4f, -29f), W(-20f, -25f), W(-36f, -15f), W(-54f, -8.2f) }, 8, false);

            return new InterchangeData
            {
                Id = id,
                Center = center,
                TangentXZ = tan,
                InwardNormalXZ = inNorm,
                InnerNode = innerNode,
                OuterNode = outerNode,
                BridgeDeck3D = bridgeDeck3D,
                Ramps = ramps
            };
        }

        // ==================== 4. INTERNAL ORGANIC CURVED OSB ROAD NETWORK ====================

        private void BuildInternalOrganicRoadNetwork()
        {
            var roadsRoot = new GameObject("InternalOrganicRoads").transform;
            roadsRoot.SetParent(_envRoot, false);

            Vector3 kk1In = _interchanges[0].InnerNode;
            Vector3 kk2In = _interchanges[1].InnerNode;
            Vector3 kk3In = _interchanges[2].InnerNode;
            Vector3 kk4In = _interchanges[3].InnerNode;

            // Exact v6 internal curved boulevards (mainSpinal straight along Z=-6 for X=[-48..72] to frame P1 7x7 + S0/S1/S2 cleanly!)
            _mainSpinalSamples = BuildAndApplyCanalArch(new[]
            {
                kk1In, new Vector3(-112f, 0f, -14f), new Vector3(-48f, 0f, -6f), new Vector3(0f, 0f, -6f),
                new Vector3(72f, 0f, -6f), new Vector3(96f, 0f, -1f), new Vector3(132f, 0f, 12f), new Vector3(198f, 0f, 26f), kk3In
            }, 12, crossCanal: true);

            _northArcSamples = BuildAndApplyCanalArch(new[]
            {
                new Vector3(-150f, 0f, 76f), new Vector3(-106f, 0f, 62f), new Vector3(-48f, 0f, 36f),
                new Vector3(-6f, 0f, 34f), new Vector3(66f, 0f, 34f), new Vector3(92f, 0f, 46f),
                new Vector3(104f, 0f, 82f), new Vector3(132f, 0f, 106f), new Vector3(202f, 0f, 122f)
            }, 12, crossCanal: true);

            _westDiagSamples = BuildAndApplyCanalArch(new[]
            {
                kk4In, new Vector3(-92f, 0f, -82f), new Vector3(-62f, 0f, -26f), new Vector3(-48f, 0f, 36f),
                new Vector3(-34f, 0f, 98f), new Vector3(-20f, 0f, 150f), new Vector3(22f, 0f, 156f)
            }, 10, crossCanal: false);

            var westEdgeSamples = BuildAndApplyCanalArch(new[]
            {
                new Vector3(-150f, 0f, 76f), new Vector3(-155f, 0f, 26f), new Vector3(-154f, 0f, -6f), new Vector3(-146f, 0f, -20f)
            }, 8, crossCanal: false);

            _southWfSamples = BuildAndApplyCanalArch(new[]
            {
                new Vector3(-92f, 0f, -82f), new Vector3(-22f, 0f, -92f), new Vector3(48f, 0f, -88f),
                new Vector3(100f, 0f, -78f), new Vector3(130f, 0f, -68f), new Vector3(202f, 0f, -64f)
            }, 10, crossCanal: true);

            _eastBankSamples = BuildAndApplyCanalArch(new[]
            {
                new Vector3(202f, 0f, 122f), new Vector3(198f, 0f, 26f), new Vector3(202f, 0f, -64f), new Vector3(198f, 0f, -126f)
            }, 10, crossCanal: false);

            var northSpurSamples = BuildAndApplyCanalArch(new[]
            {
                new Vector3(-6f, 0f, 34f), new Vector3(-6f, 0f, 64f), new Vector3(8f, 0f, 114f), new Vector3(22f, 0f, 156f), kk2In
            }, 10, crossCanal: false);

            _nwServiceSamples = BuildAndApplyCanalArch(new[]
            {
                new Vector3(-150f, 0f, 76f), new Vector3(-146f, 0f, 120f), new Vector3(-116f, 0f, 160f),
                new Vector3(-58f, 0f, 166f), new Vector3(-20f, 0f, 150f)
            }, 10, crossCanal: false);

            var b5SpineSamples = BuildAndApplyCanalArch(new[]
            {
                new Vector3(10f, 0f, 122f), new Vector3(58f, 0f, 128f), new Vector3(96f, 0f, 134f)
            }, 6, crossCanal: false);

            // Populate curb & centerline exclusion circles for ALL roundabouts, cul-de-sac, and T-junctions so ZERO curbs cross asphalt!
            for (int i = 0; i < InnerRoundabouts.Length; i++)
                _roadCurbExclusions.Add(new Vector3(InnerRoundabouts[i].Center.x, InnerRoundabouts[i].OuterR + 1.0f, InnerRoundabouts[i].Center.y));
            for (int i = 0; i < _interchanges.Count; i++)
            {
                _roadCurbExclusions.Add(new Vector3(_interchanges[i].InnerNode.x, 8.4f, _interchanges[i].InnerNode.z));
                _roadCurbExclusions.Add(new Vector3(_interchanges[i].OuterNode.x, 7.4f, _interchanges[i].OuterNode.z));
            }
            // Major T-junctions & cul-de-sac turnaround
            _roadCurbExclusions.Add(new Vector3(-6f, 5.2f, 34f));     // northSpur -> northArc
            _roadCurbExclusions.Add(new Vector3(-57f, 5.2f, -7f));    // westDiag -> mainSpinal
            _roadCurbExclusions.Add(new Vector3(-150f, 5.0f, 76f));   // westEdge -> northArc / nwService
            _roadCurbExclusions.Add(new Vector3(-146f, 5.2f, -20f));  // westEdge -> mainSpinal (clean of KK1 ramps!)
            _roadCurbExclusions.Add(new Vector3(-20f, 5.0f, 150f));   // nwService -> westDiag
            _roadCurbExclusions.Add(new Vector3(22f, 5.2f, 156f));    // westDiag -> northSpur
            _roadCurbExclusions.Add(new Vector3(10f, 4.8f, 122f));    // b5Spine -> northSpur
            _roadCurbExclusions.Add(new Vector3(202f, 5.2f, -64f));   // southWf -> eastBank
            _roadCurbExclusions.Add(new Vector3(96f, 7.6f, 134f));    // b5Spine cul-de-sac cap

            // Build all 9 curved internal roads (elevated parapets + piers automatically appear on canal bridge arches!)
            BuildInternalRoadMesh(roadsRoot, "AnaSanayiBulvari",     _mainSpinalSamples, 8.2f, hasCanalBridge: true);
            BuildInternalRoadMesh(roadsRoot, "KuzeyYayBulvari",      _northArcSamples,   7.6f, hasCanalBridge: true);
            BuildInternalRoadMesh(roadsRoot, "BatiCaprazCaddesi",    _westDiagSamples,   7.4f, hasCanalBridge: false);
            BuildInternalRoadMesh(roadsRoot, "BatiYanToplayici",     westEdgeSamples,    6.8f, hasCanalBridge: false);
            BuildInternalRoadMesh(roadsRoot, "GuneyKiyiBulvari",     _southWfSamples,    7.4f, hasCanalBridge: true);
            BuildInternalRoadMesh(roadsRoot, "DoguRihtimCaddesi",    _eastBankSamples,   7.2f, hasCanalBridge: false);
            BuildInternalRoadMesh(roadsRoot, "KuzeyBaglantiYolu",    northSpurSamples,   7.4f, hasCanalBridge: false);
            BuildInternalRoadMesh(roadsRoot, "KB_IcServisCaddesi",   _nwServiceSamples,  6.2f, hasCanalBridge: false);
            BuildInternalRoadMesh(roadsRoot, "KuzeySanayiSokagi",    b5SpineSamples,     6.0f, hasCanalBridge: false);

            // Cul-de-sac circular turnaround at the East end of Kuzey Sanayi Sokagi
            ProceduralRoadMeshBuilder.BuildCulDeSacCap(
                roadsRoot,
                "KuzeySanayi_CulDeSac",
                b5SpineSamples[b5SpineSamples.Length - 1],
                outerRadius: 7.4f,
                islandRadius: 2.4f,
                _runtimeAsphaltMat,
                _runtimeConcreteMat,
                _runtimeParkGrassMat);

            // Four landscaped inner roundabouts (R1–R4)
            for (int i = 0; i < InnerRoundabouts.Length; i++)
            {
                var rb = InnerRoundabouts[i];
                var center3D = new Vector3(rb.Center.x, 0f, rb.Center.y);
                ProceduralRoadMeshBuilder.BuildRoundabout(
                    roadsRoot,
                    $"Roundabout_{rb.Id}",
                    center3D,
                    rb.InnerR,
                    rb.OuterR,
                    _runtimeAsphaltMat,
                    _runtimeConcreteMat,
                    _roadWhiteMaterial,
                    _runtimeParkGrassMat);

                // Plant ornamental center tree in each roundabout island
                SpawnTree(roadsRoot, center3D + new Vector3(0f, 0.08f, 0f), 0.92f);
                _roundaboutTrafficLoops.Add(BuildCounterClockwiseRoundaboutLoop(center3D, (rb.InnerR + rb.OuterR) * 0.5f));
            }
        }

        private Vector3[] BuildAndApplyCanalArch(Vector3[] ctrl, int samplesPerSeg, bool crossCanal)
        {
            var pts = ProceduralRoadMeshBuilder.SampleCatmullRom(ctrl, samplesPerSeg, closed: false);
            if (crossCanal)
            {
                ApplyCanalBridgeArch(pts, archHalfSpan: 16.5f, peakY: 2.75f);
            }
            return pts;
        }

        private void BuildInternalRoadMesh(Transform parent, string name, Vector3[] path, float width, bool hasCanalBridge)
        {
            ProceduralRoadMeshBuilder.BuildCurvedRoad(
                parent,
                name,
                path,
                width,
                _runtimeAsphaltMat,
                _runtimeConcreteMat,
                _roadWhiteMaterial,
                _anthraciteMaterial,
                isElevatedViaduct: false,
                buildPiers: hasCanalBridge,
                pierSpacing: 13f,
                shouldSkipPierAt: p => Mathf.Abs(p.x - SampleCanalCenterX(p.z)) < 5.5f,
                closed: false,
                curbExclusions: _roadCurbExclusions);

            // Add clean concrete side bridge railings ONLY across the raised canal crossing span (zero duplicate asphalt!)
            if (hasCanalBridge)
            {
                var archPts = new List<Vector3>();
                for (int i = 0; i < path.Length; i++)
                {
                    if (path[i].y > 0.30f) archPts.Add(path[i]);
                }
                if (archPts.Count >= 3)
                {
                    ProceduralRoadMeshBuilder.BuildBridgeParapets(parent, $"{name}_CanalParapets", archPts.ToArray(), width, _runtimeConcreteMat);
                }
            }
        }

        private static void ApplyCanalBridgeArch(Vector3[] path, float archHalfSpan, float peakY)
        {
            for (int i = 0; i < path.Length; i++)
            {
                float canalX = SampleCanalCenterX(path[i].z);
                float dist = Mathf.Abs(path[i].x - canalX);
                if (dist < archHalfSpan)
                {
                    float u = dist / archHalfSpan;
                    float arch = 0.5f * (1f + Mathf.Cos(u * Mathf.PI)) * peakY;
                    if (arch > path[i].y)
                    {
                        path[i].y = arch;
                    }
                }
            }
        }

        // ==================== 5. ORGANIC POLYGON INDUSTRIAL SUPER-BLOCKS (ZERO YELLOW LINES!) ====================

        private void BuildAllOrganicIndustrialBlocks()
        {
            var blocksRoot = new GameObject("OrganicIndustrialBlocks").transform;
            blocksRoot.SetParent(_envRoot, false);

            for (int bIdx = 0; bIdx < IndustrialBlocks.Length; bIdx++)
            {
                var spec = IndustrialBlocks[bIdx];

                // Clean triangulated 3D concrete polygon slab + subtle dark-gray concrete curb (ZERO solid yellow borders!)
                var blockTf = ProceduralRoadMeshBuilder.BuildOrganicPolygonSlab(
                    blocksRoot,
                    $"Block_{spec.Id}",
                    spec.Poly,
                    topY: 0.0f,
                    thickness: 0.24f,
                    surfaceMat: _runtimeConcreteMat,
                    curbMat: _anthraciteMaterial,
                    curbWidth: 0.45f,
                    uvScale: 0.14f);

                PopulateOrganicBlockParcels(blockTf, spec, bIdx);
            }
        }

        private void PopulateOrganicBlockParcels(Transform blockTf, OrganicBlockSpec spec, int blockIndex)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < spec.Poly.Length; i++)
            {
                if (spec.Poly[i].x < minX) minX = spec.Poly[i].x;
                if (spec.Poly[i].x > maxX) maxX = spec.Poly[i].x;
                if (spec.Poly[i].y < minZ) minZ = spec.Poly[i].y;
                if (spec.Poly[i].y > maxZ) maxZ = spec.Poly[i].y;
            }

            int slotSeed = blockIndex * 37;

            if (spec.Layout == BlockLayoutMode.OneColE || spec.Layout == BlockLayoutMode.OneColW)
            {
                float sliceH = (maxZ - minZ) / spec.Rows;
                float faceYaw = spec.Layout == BlockLayoutMode.OneColE ? 90f : -90f;
                for (int r = 0; r < spec.Rows; r++)
                {
                    float pz = minZ + (r + 0.5f) * sliceH;
                    if (!TrySpanInsideX(spec.Poly, minX, maxX, pz, out float xLo, out float xHi)) continue;
                    float sw = xHi - xLo;
                    if (sw < 8f) continue;
                    TryPlaceNeighborParcelBuilding(blockTf, spec.Poly, (xLo + xHi) * 0.5f, pz, sw, sliceH, faceYaw + spec.MainYawDeg, slotSeed + r * 5);
                }
            }
            else if (spec.Layout == BlockLayoutMode.OneRowN || spec.Layout == BlockLayoutMode.OneRowS)
            {
                float sliceW = (maxX - minX) / spec.Cols;
                float faceYaw = spec.Layout == BlockLayoutMode.OneRowN ? 0f : 180f;
                for (int c = 0; c < spec.Cols; c++)
                {
                    float px = minX + (c + 0.5f) * sliceW;
                    if (!TrySpanInsideZ(spec.Poly, minZ, maxZ, px, out float zLo, out float zHi)) continue;
                    float sh = zHi - zLo;
                    if (sh < 9f) continue;
                    TryPlaceNeighborParcelBuilding(blockTf, spec.Poly, px, (zLo + zHi) * 0.5f, sliceW, sh, faceYaw + spec.MainYawDeg, slotSeed + c * 7);
                }
            }
            else
            {
                // TwoRowNS: South row fronts South internal avenue (180°), North row fronts North internal avenue (0°)
                float sliceW = (maxX - minX) / spec.Cols;
                for (int c = 0; c < spec.Cols; c++)
                {
                    float px = minX + (c + 0.5f) * sliceW;
                    if (!TrySpanInsideZ(spec.Poly, minZ, maxZ, px, out float zLo, out float zHi)) continue;
                    if (zHi - zLo < 16f) continue;
                    float zMid = (zLo + zHi) * 0.5f;
                    float southH = zMid - zLo;
                    float northH = zHi - zMid;

                    if (southH >= 8f)
                    {
                        TryPlaceNeighborParcelBuilding(blockTf, spec.Poly, px, (zLo + zMid) * 0.5f, sliceW, southH, 180f + spec.MainYawDeg, slotSeed + c * 11 + 1);
                    }
                    if (northH >= 8f)
                    {
                        TryPlaceNeighborParcelBuilding(blockTf, spec.Poly, px, (zMid + zHi) * 0.5f, sliceW, northH, 0f + spec.MainYawDeg, slotSeed + c * 11 + 3);
                    }
                }
            }
        }

        private void TryPlaceNeighborParcelBuilding(Transform parent, Vector2[] poly, float cx, float cz, float slotW, float slotD, float yawDeg, int seed)
        {
            // Never place neighbor buildings inside any purchasable OSB plot!
            if (IsOverlappingAnyPurchasablePlot(cx, cz, slotW * 0.36f, slotD * 0.36f)) return;

            bool CanPlaceHere(float px, float pz, float hw, float hd)
            {
                return IsBoxStrictlyInsidePoly(poly, px, pz, hw + 1.2f, hd + 1.2f)
                    && !IsOverlappingAnyPurchasablePlot(px, pz, hw + 0.5f, hd + 0.5f);
            }

            // Fill larger industrial parcels with cohesive multi-building factory compounds so blocks look rich & alive!
            if (slotW >= 22f && slotD >= 20f)
            {
                float w1 = Mathf.Clamp(slotW * 0.42f, 8.5f, 14.0f);
                float d1 = Mathf.Clamp(slotD * 0.44f, 8.0f, 12.5f);
                float w2 = Mathf.Clamp(slotW * 0.36f, 7.5f, 12.0f);
                float d2 = Mathf.Clamp(slotD * 0.38f, 7.0f, 11.0f);
                float ox = Mathf.Clamp(slotW * 0.23f, 5.5f, 8.5f);
                float oz = Mathf.Clamp(slotD * 0.21f, 4.5f, 6.8f);

                if (CanPlaceHere(cx - ox, cz + oz * 0.55f, w1 * 0.5f, d1 * 0.5f))
                    BuildScenicFactory(parent, new Vector3(cx - ox, 0.01f, cz + oz * 0.55f), w1, d1, 5.0f, yawDeg, seed);
                if (CanPlaceHere(cx + ox, cz - oz * 0.45f, w2 * 0.5f, d2 * 0.5f))
                    BuildScenicFactory(parent, new Vector3(cx + ox, 0.01f, cz - oz * 0.45f), w2, d2, 4.2f, yawDeg + 90f, seed + 5);
                if (CanPlaceHere(cx + ox * 0.85f, cz + oz * 0.85f, 2.3f, 2.3f))
                    PlaceScenicProp(parent, new Vector3(cx + ox * 0.85f, 0.01f, cz + oz * 0.85f), 4.0f, 4.6f, 4.0f, yawDeg, seed + 2);
                if (CanPlaceHere(cx - ox * 0.85f, cz - oz * 0.85f, 2.3f, 2.3f))
                    PlaceScenicProp(parent, new Vector3(cx - ox * 0.85f, 0.01f, cz - oz * 0.85f), 3.8f, 4.4f, 3.8f, yawDeg + 90f, seed + 9);
                return;
            }

            if (slotW >= 18f || slotD >= 20f)
            {
                bool splitX = slotW >= slotD;
                float subW = splitX ? Mathf.Clamp(slotW * 0.41f, 7.0f, 12.5f) : Mathf.Clamp(slotW * 0.62f, 7.0f, 13.0f);
                float subD = splitX ? Mathf.Clamp(slotD * 0.62f, 7.0f, 12.5f) : Mathf.Clamp(slotD * 0.40f, 7.0f, 11.5f);
                float off = splitX ? Mathf.Clamp(slotW * 0.22f, 4.8f, 7.6f) : Mathf.Clamp(slotD * 0.22f, 4.8f, 7.4f);

                float ax = splitX ? cx - off : cx;
                float az = splitX ? cz : cz - off;
                float bx = splitX ? cx + off : cx;
                float bz = splitX ? cz : cz + off;

                bool placedAny = false;
                if (CanPlaceHere(ax, az, subW * 0.5f, subD * 0.5f))
                {
                    BuildScenicFactory(parent, new Vector3(ax, 0.01f, az), subW, subD, 4.8f, yawDeg, seed);
                    placedAny = true;
                }
                if (CanPlaceHere(bx, bz, subW * 0.45f, subD * 0.45f))
                {
                    BuildScenicFactory(parent, new Vector3(bx, 0.01f, bz), subW * 0.90f, subD * 0.90f, 4.0f, yawDeg + (seed % 2 == 0 ? 90f : 0f), seed + 7);
                    placedAny = true;
                }
                if (placedAny) return;
            }

            // Compact parcel fallback (e.g. B12 3x4, tight polygon tips)
            float maxSafeW = Mathf.Clamp(slotW * 0.64f, 6.2f, 14.0f);
            float maxSafeD = Mathf.Clamp(slotD * 0.62f, 6.2f, 12.6f);
            while ((maxSafeW > 5.2f || maxSafeD > 5.2f) && !CanPlaceHere(cx, cz, maxSafeW * 0.5f, maxSafeD * 0.5f))
            {
                maxSafeW *= 0.86f;
                maxSafeD *= 0.86f;
            }
            if (!CanPlaceHere(cx, cz, maxSafeW * 0.5f, maxSafeD * 0.5f)) return;
            BuildScenicFactory(parent, new Vector3(cx, 0.01f, cz), maxSafeW, maxSafeD, 4.5f, yawDeg, seed);
        }

        private bool IsOverlappingAnyPurchasablePlot(float cx, float cz, float halfW, float halfD)
        {
            const float pad = 1.6f;
            for (int i = 0; i < _purchasableWorldRects.Count; i++)
            {
                Rect r = _purchasableWorldRects[i];
                if (cx + halfW > r.xMin - pad && cx - halfW < r.xMax + pad &&
                    cz + halfD > r.yMin - pad && cz - halfD < r.yMax + pad)
                {
                    return true;
                }
            }
            return false;
        }

        // ==================== 6. PK1 LARGE LANDSCAPED PARK & ACOUSTIC HIGHWAY TREE BUFFER ====================

        private void BuildParkPK1()
        {
            var parkRoot = new GameObject("Park_PK1").transform;
            parkRoot.SetParent(_envRoot, false);

            // Lush verdant grass polygon pad with subtle stone trim
            ProceduralRoadMeshBuilder.BuildOrganicPolygonSlab(
                parkRoot,
                "PK1_GrassGround",
                ParkPK1Polygon,
                topY: 0.01f,
                thickness: 0.16f,
                surfaceMat: _runtimeParkGrassMat,
                curbMat: _runtimeParkPathMat,
                curbWidth: 0.55f,
                uvScale: 0.10f);

            // Reflective sunken blue pond centered cleanly in the widest belly of PK1
            Vector3 pondCenter = new Vector3(224.0f, 0.02f, 102.0f);
            ProceduralRoadMeshBuilder.BuildParkPond(parkRoot, "PK1_Pond", pondCenter, radiusX: 6.2f, radiusZ: 10.5f, yawDeg: -10f, _runtimeWaterMat, _runtimeConcreteMat);

            // Pure stone walking trails curving gracefully AROUND the pond (NEVER crossing the water, ZERO road dashes!)
            var westTrail = ProceduralRoadMeshBuilder.SampleCatmullRom(new[]
            {
                new Vector3(212.5f, 0.025f,  68f),
                new Vector3(215.5f, 0.025f,  86f),
                new Vector3(214.0f, 0.025f, 104f),
                new Vector3(215.0f, 0.025f, 122f),
                new Vector3(213.5f, 0.025f, 140f)
            }, 8, false);
            var eastLoopTrail = ProceduralRoadMeshBuilder.SampleCatmullRom(new[]
            {
                new Vector3(215.5f, 0.025f,  86f),
                new Vector3(226.0f, 0.025f,  84f),
                new Vector3(234.5f, 0.025f,  96f),
                new Vector3(232.0f, 0.025f, 114f),
                new Vector3(224.0f, 0.025f, 121f),
                new Vector3(215.0f, 0.025f, 122f)
            }, 8, false);

            ProceduralRoadMeshBuilder.BuildStoneParkTrail(parkRoot, "PK1_WestTrail", westTrail, 2.0f, _runtimeParkPathMat);
            ProceduralRoadMeshBuilder.BuildStoneParkTrail(parkRoot, "PK1_EastLoopTrail", eastLoopTrail, 1.8f, _runtimeParkPathMat);

            // Dense natural tree & bush groves strictly inside PK1 and clear of the pond & stone trails
            for (float z = 62f; z <= 148f; z += 6.2f)
            {
                for (float x = 212f; x <= 238f; x += 6.2f)
                {
                    int h = ComputeBlockHash(Mathf.RoundToInt(x), Mathf.RoundToInt(z));
                    float jx = x + ((h % 5) - 2) * 0.75f;
                    float jz = z + (((h / 5) % 5) - 2) * 0.75f;
                    if (!PointInPolygon(jx, jz, ParkPK1Polygon) || DistToPolyEdges(jx, jz, ParkPK1Polygon) < 2.0f) continue;
                    // Elliptical clearance check around the pond
                    float pnx = (jx - pondCenter.x) / 8.8f;
                    float pnz = (jz - pondCenter.z) / 13.0f;
                    if (pnx * pnx + pnz * pnz < 1.0f) continue;
                    if (IsNearPolylineXZ(jx, jz, westTrail, 2.2f) || IsNearPolylineXZ(jx, jz, eastLoopTrail, 2.2f)) continue;

                    if (h % 4 == 0)
                        SpawnBush(parkRoot, new Vector3(jx, 0.01f, jz), 1.05f + (h % 3) * 0.16f, (h * 41f) % 360f);
                    else
                        SpawnTree(parkRoot, new Vector3(jx, 0.01f, jz), 1.05f + (h % 4) * 0.16f);
                }
            }
        }

        private void BuildHighwayAcousticTreeBuffer()
        {
            var bufRoot = new GameObject("HighwayAcousticTreeBuffer").transform;
            bufRoot.SetParent(_envRoot, false);

            // Line the INSIDE shoulder of the 2+2 Ring Highway (+14.8m inward) separating every outer block from the highway!
            var innerLine = ProceduralRoadMeshBuilder.OffsetPathLateral(_ringHighwaySamples, +14.8f, yOffset: -0.06f, reverse: false, closed: true);
            for (int i = 0; i < innerLine.Length - 1; i += 2)
            {
                Vector3 p = innerLine[i];
                if (IsNearCanal(p.x, p.z, 7.5f)) continue;

                bool skip = false;
                for (int k = 0; k < _interchanges.Count; k++)
                {
                    if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(_interchanges[k].Center.x, _interchanges[k].Center.z)) < 44f)
                    {
                        skip = true;
                        break;
                    }
                }
                if (skip) continue;

                for (int b = 0; b < IndustrialBlocks.Length; b++)
                {
                    if (PointInPolygon(p.x, p.z, IndustrialBlocks[b].Poly) || DistToPolyEdges(p.x, p.z, IndustrialBlocks[b].Poly) < 3.5f)
                    {
                        skip = true;
                        break;
                    }
                }
                if (skip) continue;
                if (PointInPolygon(p.x, p.z, ParkPK1Polygon)) continue;

                SpawnTree(bufRoot, new Vector3(p.x, -0.06f, p.z), 0.96f + (i % 3) * 0.16f);
            }
        }

        private void BuildCoreBoulevardLandscaping()
        {
            // Warm glowing streetlamps strictly on the narrow sidewalk verges along Ana Sanayi Bulvari (Z=-1.55) and Kuzey Yay (Z=29.65)
            float[] southLampXs = { -26f, -10f, 4f, 16f, 26f, 38f, 50f, 64f };
            for (int i = 0; i < southLampXs.Length; i++)
            {
                BuildStreetLamp(new Vector3(southLampXs[i], -0.02f, -1.55f), facingZ: -1f, facingX: 0f, withPointLight: (i >= 2 && i <= 5));
            }

            float[] northLampXs = { 4f, 18f, 36f, 52f, 66f };
            for (int i = 0; i < northLampXs.Length; i++)
            {
                BuildStreetLamp(new Vector3(northLampXs[i], -0.02f, 29.65f), facingZ: 1f, facingX: 0f, withPointLight: (i <= 2));
            }

            // Small decorative boulevard trees in the 4m green alleys separating central plots (never inside any plot!)
            SpawnTree(_envRoot, new Vector3(-2.0f, -0.06f, 6f), 0.88f);
            SpawnTree(_envRoot, new Vector3(-2.0f, -0.06f, 18f), 0.92f);
            SpawnTree(_envRoot, new Vector3(30.0f, -0.06f, 7f), 0.90f);
            SpawnTree(_envRoot, new Vector3(30.0f, -0.06f, 20f), 0.86f);
            SpawnTree(_envRoot, new Vector3(58.0f, -0.06f, 8f), 0.88f);
            SpawnTree(_envRoot, new Vector3(58.0f, -0.06f, 22f), 0.92f);
        }

        // ==================== 7. WOODED PURCHASABLE FIXED-SIZE PLOTS (S0–S11) & CLEARING ANIMATION ====================

        private void BuildWoodedPurchasablePlots()
        {
            _reserveNatureRoot = new GameObject("WoodedPurchasablePlots").transform;
            _reserveNatureRoot.SetParent(_envRoot, false);

            var plots = MultiFactoryAndRetailSystem.DefaultPurchasablePlots;
            for (int i = 0; i < plots.Length; i++)
            {
                var p = plots[i];
                var rect = new Rect(p.OriginX * _cellSize, p.OriginZ * _cellSize, p.Width * _cellSize, p.Depth * _cellSize);

                // For plots embedded inside concrete industrial blocks (S8..S11), add a removable green turf pad so they look unmistakably wooded & for-sale!
                bool insideConcreteBlock = p.SlotId == "S8" || p.SlotId == "S9" || p.SlotId == "S10" || p.SlotId == "S11";
                if (insideConcreteBlock)
                {
                    Vector3 padPos = new Vector3(rect.center.x, 0.015f, rect.center.y);
                    var turf = CreateBoxReturn(_reserveNatureRoot, $"ForSaleTurf_{p.SlotId}", padPos, new Vector3(rect.width - 0.3f, 0.06f, rect.height - 0.3f), _runtimeParkGrassMat);
                    _reserveNatureItems.Add(new ReserveNatureItem { Transform = turf.transform, WorldPos = padPos });
                }

                PopulateWoodedMeadowRect(rect, i + 1);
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

            int cols = Mathf.Max(2, Mathf.RoundToInt(rect.width / 4.4f));
            int rows = Mathf.Max(2, Mathf.RoundToInt(rect.height / 4.4f));
            float stepX = (rect.width - 2.4f) / cols;
            float stepZ = (rect.height - 2.4f) / rows;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int h = ComputeBlockHash(zoneSeed * 17 + c, r * 13 + zoneSeed);
                    if (h % 5 == 0) continue;

                    float jitterX = ((h % 100) / 100f - 0.5f) * stepX * 0.52f;
                    float jitterZ = (((h / 100) % 100) / 100f - 0.5f) * stepZ * 0.52f;
                    float wx = Mathf.Clamp(rect.xMin + 1.4f + (c + 0.5f) * stepX + jitterX, rect.xMin + 1.1f, rect.xMax - 1.1f);
                    float wz = Mathf.Clamp(rect.yMin + 1.4f + (r + 0.5f) * stepZ + jitterZ, rect.yMin + 1.1f, rect.yMax - 1.1f);
                    Vector3 pos = new Vector3(wx, 0.0f, wz);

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

        // ==================== 8. SEAMLESS CLOSED RIGHT-HAND TRAFFIC ROUTES ====================

        private void BuildTrafficRoutes()
        {
            // Build true closed round-trip right-hand loops along major internal avenues (turn smoothly around endpoint roundabouts — ZERO teleport/vanish!)
            _internalTrafficRoutes.Add(BuildTwoWayClosedAvenueLoop(_mainSpinalSamples, laneOffset: 1.9f, turnRadius: 5.2f));
            _internalTrafficRoutes.Add(BuildTwoWayClosedAvenueLoop(_northArcSamples,   laneOffset: 1.8f, turnRadius: 4.8f));
            _internalTrafficRoutes.Add(BuildTwoWayClosedAvenueLoop(_southWfSamples,    laneOffset: 1.8f, turnRadius: 4.8f));
            _internalTrafficRoutes.Add(BuildTwoWayClosedAvenueLoop(_westDiagSamples,   laneOffset: 1.8f, turnRadius: 4.8f));
            _internalTrafficRoutes.Add(BuildTwoWayClosedAvenueLoop(_eastBankSamples,   laneOffset: 1.7f, turnRadius: 4.6f));
            _internalTrafficRoutes.Add(BuildTwoWayClosedAvenueLoop(_nwServiceSamples,  laneOffset: 1.5f, turnRadius: 4.2f));

            // Elevated 3D Bridge Overpass round-trip loops for KK1–KK4 (vehicles smoothly orbit outer & inner bridgehead roundabouts and cross the +5.8m bridge!)
            for (int i = 0; i < _interchanges.Count; i++)
            {
                var kk = _interchanges[i];
                var fwd = ProceduralRoadMeshBuilder.OffsetPathLateral(kk.BridgeDeck3D, +1.85f, yOffset: 0.04f, reverse: false, closed: false);
                var rev = ProceduralRoadMeshBuilder.OffsetPathLateral(kk.BridgeDeck3D, -1.85f, yOffset: 0.04f, reverse: true, closed: false);
                var loop = new List<Vector3>(fwd.Length + rev.Length + 20);
                loop.AddRange(fwd);
                AppendSmoothUTurnArc(loop, kk.InnerNode, fwd[fwd.Length - 1], rev[0], 5.1f);
                loop.AddRange(rev);
                AppendSmoothUTurnArc(loop, kk.OuterNode, rev[rev.Length - 1], fwd[0], 4.4f);
                loop.Add(loop[0]);
                _interchangeTrafficRoutes.Add(loop.ToArray());
            }
        }

        private static Vector3[] BuildTwoWayClosedAvenueLoop(Vector3[] centerline, float laneOffset, float turnRadius)
        {
            var fwd = ProceduralRoadMeshBuilder.OffsetPathLateral(centerline, +laneOffset, yOffset: 0.04f, reverse: false, closed: false);
            var rev = ProceduralRoadMeshBuilder.OffsetPathLateral(centerline, -laneOffset, yOffset: 0.04f, reverse: true, closed: false);

            var loop = new List<Vector3>(fwd.Length + rev.Length + 18);
            loop.AddRange(fwd);

            // Smooth counter-clockwise U-turn arc around the far endpoint
            AppendSmoothUTurnArc(loop, centerline[centerline.Length - 1], fwd[fwd.Length - 1], rev[0], turnRadius);
            loop.AddRange(rev);
            // Smooth counter-clockwise U-turn arc around the start endpoint
            AppendSmoothUTurnArc(loop, centerline[0], rev[rev.Length - 1], fwd[0], turnRadius);
            loop.Add(loop[0]);
            return loop.ToArray();
        }

        private static void AppendSmoothUTurnArc(List<Vector3> pts, Vector3 pivot, Vector3 fromPt, Vector3 toPt, float radius)
        {
            float a0 = Mathf.Atan2(fromPt.z - pivot.z, fromPt.x - pivot.x);
            float a1 = Mathf.Atan2(toPt.z - pivot.z, toPt.x - pivot.x);
            float delta = a1 - a0;
            while (delta <= 0.1f) delta += Mathf.PI * 2f; // Counter-clockwise right-hand U-turn!
            const int steps = 7;
            for (int s = 1; s < steps; s++)
            {
                float t = s / (float)steps;
                float a = a0 + delta * t;
                float y = Mathf.Lerp(fromPt.y, toPt.y, t);
                pts.Add(new Vector3(pivot.x + Mathf.Cos(a) * radius, y, pivot.z + Mathf.Sin(a) * radius));
            }
        }

        private static Vector3[] BuildCounterClockwiseRoundaboutLoop(Vector3 center, float radius)
        {
            const int segs = 24;
            var pts = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f; // Increasing angle = CCW in XZ (right-hand traffic!)
                pts[i] = new Vector3(center.x + Mathf.Cos(a) * radius, 0.04f, center.z + Mathf.Sin(a) * radius);
            }
            return pts;
        }

        // ==================== 9. PREFAB SPAWNERS (UN-TINTED ORIGINAL KENNEY MATERIALS) ====================

        private void BuildScenicFactory(Transform parent, Vector3 localPos, float w, float d, float h, float yawDeg, int seed)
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
                    float hScale = 0.88f + (Mathf.Abs(seed * 7) % 5) * 0.09f;
                    var go = ModelAutoFitUtility.InstantiateFitToFootprint(
                        prefab,
                        f,
                        "KenneyNeighbor",
                        w * 0.90f,
                        d * 0.90f,
                        baseY: 0f,
                        yawDegrees: yawDeg,
                        heightScale: hScale);
                    ModelAutoFitUtility.EnableInstancingRecursive(go);
                    return;
                }
            }

            CreateBoxOn(f, "Body", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), _runtimeSteelMat);
            CreateBoxOn(f, "Roof", new Vector3(0f, h + 0.15f, 0f), new Vector3(w + 0.3f, 0.3f, d + 0.3f), _anthraciteMaterial);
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

        // ==================== 10. POLYGON & GEOMETRIC HELPERS ====================

        private static bool PointInPolygon(float px, float pz, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                float xi = poly[i].x, zi = poly[i].y;
                float xj = poly[j].x, zj = poly[j].y;
                if (((zi > pz) != (zj > pz)) && (px < (xj - xi) * (pz - zi) / ((zj - zi) == 0f ? 1e-6f : (zj - zi)) + xi))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        private static float DistToPolyEdges(float px, float pz, Vector2[] poly)
        {
            float best = float.MaxValue;
            for (int i = 0; i < poly.Length; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Length];
                float dx = b.x - a.x, dz = b.y - a.y;
                float l2 = dx * dx + dz * dz;
                float t = l2 > 1e-6f ? Mathf.Clamp01(((px - a.x) * dx + (pz - a.y) * dz) / l2) : 0f;
                float d = Mathf.Sqrt((px - (a.x + t * dx)) * (px - (a.x + t * dx)) + (pz - (a.y + t * dz)) * (pz - (a.y + t * dz)));
                if (d < best) best = d;
            }
            return best;
        }

        private static bool IsBoxStrictlyInsidePoly(Vector2[] poly, float cx, float cz, float halfW, float halfD)
        {
            return PointInPolygon(cx, cz, poly)
                && PointInPolygon(cx - halfW, cz - halfD, poly)
                && PointInPolygon(cx + halfW, cz - halfD, poly)
                && PointInPolygon(cx + halfW, cz + halfD, poly)
                && PointInPolygon(cx - halfW, cz + halfD, poly);
        }

        private static bool TrySpanInsideX(Vector2[] poly, float minX, float maxX, float pz, out float lo, out float hi)
        {
            lo = float.MaxValue;
            hi = float.MinValue;
            bool found = false;
            for (float x = minX; x <= maxX; x += 1.0f)
            {
                if (PointInPolygon(x, pz, poly))
                {
                    if (!found) { lo = x; found = true; }
                    hi = x;
                }
            }
            return found;
        }

        private static bool TrySpanInsideZ(Vector2[] poly, float minZ, float maxZ, float px, out float lo, out float hi)
        {
            lo = float.MaxValue;
            hi = float.MinValue;
            bool found = false;
            for (float z = minZ; z <= maxZ; z += 1.0f)
            {
                if (PointInPolygon(px, z, poly))
                {
                    if (!found) { lo = z; found = true; }
                    hi = z;
                }
            }
            return found;
        }

        private static Vector2 ComputePolyCentroid(Vector2[] poly)
        {
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < poly.Length; i++) sum += poly[i];
            return sum / Mathf.Max(1, poly.Length);
        }

        private static bool IsNearPolylineXZ(float px, float pz, Vector3[] pts, float dist)
        {
            float d2 = dist * dist;
            for (int i = 0; i < pts.Length; i++)
            {
                float dx = px - pts[i].x;
                float dz = pz - pts[i].z;
                if (dx * dx + dz * dz < d2) return true;
            }
            return false;
        }

        private static bool IsNearCanal(float x, float z, float extraMargin)
        {
            return Mathf.Abs(x - SampleCanalCenterX(z)) < CanalWaterWidth * 0.5f + extraMargin;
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
