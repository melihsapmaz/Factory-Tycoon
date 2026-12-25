using System.Collections.Generic;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Procedural 5x-scale Organized Industrial Zone (OSB) metropolis surrounding the player's factory parcels.
    /// Generates a dense, fully developed multi-avenue industrial city with varied architectural color palettes,
    /// zero empty lots outside player expansion reserves, clean segmented curbs, crosswalks, boulevard greenery,
    /// and SRP-Batcher / GPU-Instancing friendly shared URP materials.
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

        // Exact 5x-area (~540m x 500m = 270,000 m²) OSB avenue grid preserving the player's core strip
        // (Row 1: X=[0..56], Z=[0..16]; Row 2: X=[0..56], Z=[32..48])
        private static readonly RoadSpec[] HorizontalAvenues =
        {
            new RoadSpec("Road_S5", -161f, 7f),
            new RoadSpec("Road_S4", -130f, 7f),
            new RoadSpec("Road_S3", -99f, 7f),
            new RoadSpec("Road_S2", -68f, 7f),
            new RoadSpec("Road_S1", -37f, 7f),
            new RoadSpec("Road_SouthMain", -6f, 7f),
            new RoadSpec("Road_MidBoulevard", 23.75f, 7.5f),
            new RoadSpec("Road_NorthOuter", 55f, 7f),
            new RoadSpec("Road_N1", 86f, 7f),
            new RoadSpec("Road_N2", 117f, 7f),
            new RoadSpec("Road_N3", 148f, 7f),
            new RoadSpec("Road_N4", 179f, 7f),
            new RoadSpec("Road_N5", 210f, 7f)
        };

        private static readonly RoadSpec[] VerticalAvenues =
        {
            new RoadSpec("Road_W5", -176f, 7f),
            new RoadSpec("Road_W4", -142f, 7f),
            new RoadSpec("Road_W3", -108f, 7f),
            new RoadSpec("Road_W2", -74f, 7f),
            new RoadSpec("Road_W1", -40f, 7f),
            new RoadSpec("Road_WestMain", -6f, 7f),
            new RoadSpec("Road_EastMain", 62.5f, 7f),
            new RoadSpec("Road_E1", 96.5f, 7f),
            new RoadSpec("Road_E2", 130.5f, 7f),
            new RoadSpec("Road_E3", 164.5f, 7f),
            new RoadSpec("Road_E4", 198.5f, 7f),
            new RoadSpec("Road_E5", 232.5f, 7f)
        };

        // 9 vibrant, sunlit architectural facade palettes (boosted channels counter dark Kenney gray base texels without triggering Bloom!)
        private static readonly Color[] BuildingColorPalettes =
        {
            new Color(1.12f, 1.14f, 1.18f, 1f),      // 0: Crisp Bright Industrial Steel
            new Color(1.38f, 0.86f, 0.68f, 1f),      // 1: Warm Terracotta / Brick Factory
            new Color(0.74f, 1.08f, 1.40f, 1f),      // 2: Maritime Cobalt Steel Blue
            new Color(1.38f, 1.18f, 0.66f, 1f),      // 3: Sunny Industrial Ochre / Gold
            new Color(0.78f, 1.26f, 0.84f, 1f),      // 4: Fresh Industrial Sage Green
            new Color(1.34f, 0.78f, 0.80f, 1f),      // 5: Red-Oxide / Copper Foundry
            new Color(0.70f, 1.24f, 1.22f, 1f),      // 6: Clean Energy Teal
            new Color(1.32f, 1.28f, 1.18f, 1f),      // 7: Bright Modern Cream / Concrete
            new Color(1.16f, 0.96f, 1.38f, 1f)       // 8: High-Tech Slate Indigo
        };

        private const float RoadXMin = -212f;
        private const float RoadXMax = 268f;
        private const float RoadZMin = -194f;
        private const float RoadZMax = 243f;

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
        [SerializeField] private GameObject _streetLampPrefab;
        [SerializeField] private GameObject[] _neighborBuildingPrefabs;
        [SerializeField] private GameObject[] _scenicPropPrefabs;

        private int _treeSpawnCounter;
        private int _neighborSpawnCounter;

        private Transform _envRoot;
        private readonly List<Light> _streetLampLights = new List<Light>();
        private readonly Dictionary<(Material source, int paletteId), Material> _tintedMaterialCache =
            new Dictionary<(Material source, int paletteId), Material>();
        private Material _lampEmissiveMat;
        private Material _runtimeWindowMat;
        private Material _runtimeAsphaltMat;
        private Material _runtimeConcreteMat;
        private Material _runtimeGrassMat;
        private Material _runtimeSteelMat;
        private Material _runtimeOrangeMat;

        public IReadOnlyList<Light> StreetLampLights => _streetLampLights;
        public Material StreetLampEmissiveMaterial => _lampEmissiveMat;
        public Material RuntimeWindowMaterial => _runtimeWindowMat;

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
            GameObject[] scenicPropPrefabs)
        {
            _treePrefabs = treePrefabs;
            _streetLampPrefab = streetLampPrefab;
            _neighborBuildingPrefabs = neighborBuildingPrefabs;
            _scenicPropPrefabs = scenicPropPrefabs;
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
            _tintedMaterialCache.Clear();
            _treeSpawnCounter = 0;
            _neighborSpawnCounter = 0;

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

            _envRoot = new GameObject("IndustrialZoneEnvironment").transform;
            _envRoot.SetParent(transform, false);

            // 1. 5x-Expanded Lush Grass Base Plane (540m x 500m = 270,000 m² — top at Y = -0.06)
            // Every city block & avenue sits cleanly atop this green parkway base with zero bare-concrete desert!
            CreateBox("WorldBaseGrassPlane", new Vector3(28f, -0.16f, 24.5f), new Vector3(540f, 0.2f, 500f), _runtimeGrassMat);

            // 2. Player Expansion Reserve Concrete Pads (Row 1: X=[0..56], Z=[0..16]; Row 2: X=[0..56], Z=[32..48])
            CreateBox("PlayerReservePad_Row1", new Vector3(28f, -0.055f, 8f), new Vector3(56f, 0.05f, 16f), _runtimeConcreteMat);
            CreateBox("PlayerReservePad_Row2", new Vector3(28f, -0.055f, 40f), new Vector3(56f, 0.05f, 16f), _runtimeConcreteMat);

            BuildEmptyLotOutline("ReserveLot_Exp1", new Vector3(20f, -0.025f, 8f), 8f, 16f);
            BuildEmptyLotOutline("ReserveLot_Exp2", new Vector3(28f, -0.025f, 8f), 8f, 16f);
            BuildEmptyLotOutline("ReserveLot_Exp3", new Vector3(36f, -0.025f, 8f), 8f, 16f);
            BuildEmptyLotOutline("ReserveLot_F2", new Vector3(48f, -0.025f, 8f), 16f, 16f);
            BuildEmptyLotOutline("ReserveLot_F3", new Vector3(8f, -0.025f, 40f), 16f, 16f);
            BuildEmptyLotOutline("ReserveLot_F4", new Vector3(48f, -0.025f, 40f), 16f, 16f);

            // 3. Full 5x OSB Asphalt Avenue Grid (13 East-West + 12 North-South avenues with clean segmented curbs)
            for (int i = 0; i < HorizontalAvenues.Length; i++)
            {
                BuildHorizontalRoad(HorizontalAvenues[i]);
            }

            for (int i = 0; i < VerticalAvenues.Length; i++)
            {
                BuildVerticalRoad(VerticalAvenues[i]);
            }

            // Crisp zebra crosswalks across the visible inner/mid city intersections
            for (int h = 0; h < HorizontalAvenues.Length; h++)
            {
                float iz = HorizontalAvenues[h].Center;
                if (iz < -75f || iz > 125f) continue;
                for (int v = 0; v < VerticalAvenues.Length; v++)
                {
                    float ix = VerticalAvenues[v].Center;
                    if (ix < -80f || ix > 138f) continue;
                    BuildCrosswalkPair(ix, iz, HorizontalAvenues[h].Width);
                }
            }

            // 4. Core Player Strip Boulevard Trees & Curved Streetlamps (exact 4.5m stagger, zero overlap)
            BuildCoreBoulevardLandscaping();

            // 5. Populate EVERY single city block across the 5x metropolis — ZERO empty lots!
            PopulateMetropolisBlocks();
        }

        private void BuildCoreBoulevardLandscaping()
        {
            // Core player strip grass verges
            float[] southTreeX = { 4.5f, 9.5f, 18.5f, 23.5f, 32.5f, 37.5f, 46.5f, 51.5f };
            for (int i = 0; i < southTreeX.Length; i++)
            {
                BuildLowPolyTree(new Vector3(southTreeX[i], -0.06f, -1.08f), 0.90f + (i % 3) * 0.08f);
            }

            float[] midSouthTreeX = { 2.5f, 11.5f, 16.5f, 25.5f, 30.5f, 39.5f, 44.5f, 53.5f };
            for (int i = 0; i < midSouthTreeX.Length; i++)
            {
                BuildLowPolyTree(new Vector3(midSouthTreeX[i], -0.06f, 17.85f), 0.90f + (i % 2) * 0.10f);
            }

            for (float x = 4f; x <= 52f; x += 8f)
            {
                BuildLowPolyTree(new Vector3(x, -0.06f, 30.0f), 0.96f);
                BuildLowPolyTree(new Vector3(x + 2f, -0.06f, 49.6f), 0.94f);
            }

            float[] sideTreeZ = { 0.8f, 8.0f, 15.2f, 33.5f, 40.5f, 47.0f };
            for (int i = 0; i < sideTreeZ.Length; i++)
            {
                BuildLowPolyTree(new Vector3(-1.12f, -0.06f, sideTreeZ[i]), 0.94f);
                BuildLowPolyTree(new Vector3(57.55f, -0.06f, sideTreeZ[i]), 0.94f);
            }

            // Streetlamps squarely on curbs along the core & nearby avenues
            for (float x = 0f; x <= 56f; x += 14f)
            {
                BuildStreetLamp(new Vector3(x, 0f, -2.15f), facingZ: -1f, withPointLight: x <= 30f);
                BuildStreetLamp(new Vector3(x + 7f, 0f, 19.65f), facingZ: 1f, withPointLight: x <= 20f);
                BuildStreetLamp(new Vector3(x, 0f, 51.15f), facingZ: 1f, withPointLight: false);
            }

            // Outer core avenue lamps (emissive glow without real-time PointLight overhead for 60+ FPS night skyline)
            for (float x = -66f; x <= 122f; x += 34f)
            {
                if (x >= -10f && x <= 66f) continue;
                BuildStreetLamp(new Vector3(x, 0f, -2.15f), facingZ: -1f, withPointLight: false);
                BuildStreetLamp(new Vector3(x + 8f, 0f, 19.65f), facingZ: 1f, withPointLight: false);
                BuildStreetLamp(new Vector3(x, 0f, -33.15f), facingZ: -1f, withPointLight: false);
                BuildStreetLamp(new Vector3(x, 0f, 58.85f), facingZ: -1f, withPointLight: false);
            }

            BuildStreetLamp(new Vector3(-2.15f, 0f, 4.0f), facingX: -1f, withPointLight: true);
            BuildStreetLamp(new Vector3(-2.15f, 0f, 12.0f), facingX: -1f, withPointLight: true);
            BuildStreetLamp(new Vector3(-2.15f, 0f, 35.5f), facingX: -1f, withPointLight: false);
            BuildStreetLamp(new Vector3(-2.15f, 0f, 44.5f), facingX: -1f, withPointLight: false);
            BuildStreetLamp(new Vector3(58.65f, 0f, 4.0f), facingX: 1f, withPointLight: false);
            BuildStreetLamp(new Vector3(58.65f, 0f, 12.0f), facingX: 1f, withPointLight: false);
            BuildStreetLamp(new Vector3(58.65f, 0f, 35.5f), facingX: 1f, withPointLight: false);
            BuildStreetLamp(new Vector3(58.65f, 0f, 44.5f), facingX: 1f, withPointLight: false);
        }

        private void PopulateMetropolisBlocks()
        {
            // Build interval lists for X columns (between vertical roads + West/East outer bands)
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

            // Build interval lists for Z rows (between horizontal roads + South/North outer bands)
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

                    // Leave ONLY the player's own 2 factory strip rows clear inside the core column!
                    if (xb.isCoreCol && zb.isPlayerRow)
                    {
                        continue;
                    }

                    if (xb.isCoreCol)
                    {
                        // Core column is 61.5m wide -> split cleanly into TWO vibrant industrial blocks side-by-side!
                        float leftCenterX = xb.min + 15.2f;
                        float rightCenterX = xb.max - 15.2f;
                        float subWidth = 22.8f;

                        int hashL = ComputeBlockHash(c * 2, r);
                        int hashR = ComputeBlockHash(c * 2 + 1, r);

                        BuildNeighborIndustrialBlock($"Block_{r}_{c}A", new Vector3(leftCenterX, 0f, centerZ), subWidth, yardDepth, hashL);
                        BuildNeighborIndustrialBlock($"Block_{r}_{c}B", new Vector3(rightCenterX, 0f, centerZ), subWidth, yardDepth, hashR);

                        // Green parkway tree divider between the two core-column blocks
                        if (Mathf.Abs(centerZ - 24f) < 110f)
                        {
                            float midX = (xb.min + xb.max) * 0.5f;
                            BuildLowPolyTree(new Vector3(midX, -0.06f, centerZ - 4.8f), 0.95f);
                            BuildLowPolyTree(new Vector3(midX, -0.06f, centerZ + 4.8f), 0.92f);
                        }
                    }
                    else
                    {
                        float rawWidth = xb.max - xb.min;
                        float yardWidth = Mathf.Clamp(rawWidth - 4.4f, 18.0f, 23.4f);
                        float centerX = (xb.min + xb.max) * 0.5f;
                        int hash = ComputeBlockHash(c * 2, r);

                        BuildNeighborIndustrialBlock($"Block_{r}_{c}", new Vector3(centerX, 0f, centerZ), yardWidth, yardDepth, hash);
                    }
                }
            }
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

        private void BuildHorizontalRoad(RoadSpec road)
        {
            float length = RoadXMax - RoadXMin;
            float xCenter = (RoadXMin + RoadXMax) * 0.5f;
            CreateBox(road.Name, new Vector3(xCenter, -0.05f, road.Center), new Vector3(length, 0.08f, road.Width), _runtimeAsphaltMat);

            // Segmented sidewalk curbs stopping cleanly at EVERY vertical avenue intersection
            float curbNZ = road.Center + road.Width * 0.5f + 0.35f;
            float curbSZ = road.Center - road.Width * 0.5f - 0.35f;

            float cursor = RoadXMin;
            for (int v = 0; v < VerticalAvenues.Length; v++)
            {
                float roadStart = VerticalAvenues[v].Center - VerticalAvenues[v].Width * 0.5f;
                float roadEnd = VerticalAvenues[v].Center + VerticalAvenues[v].Width * 0.5f;
                CreateHorizontalCurbSegment(road.Name, v, cursor, roadStart, curbNZ, curbSZ);
                cursor = roadEnd;
            }
            CreateHorizontalCurbSegment(road.Name, VerticalAvenues.Length, cursor, RoadXMax, curbNZ, curbSZ);

            // Dashed center lane lines across visible core & mid city zones (clear of intersections & crosswalks)
            bool isDetailedZone = road.Center >= -105f && road.Center <= 155f;
            float dashStep = isDetailedZone ? 5.5f : 11f;
            for (float x = RoadXMin + 4f; x < RoadXMax - 4f; x += dashStep)
            {
                if (!isDetailedZone && (x < -140f || x > 195f)) continue;
                if (IsNearAnyVerticalIntersection(x, 7.2f)) continue;
                CreateBox($"{road.Name}_Dash", new Vector3(x, -0.004f, road.Center), new Vector3(2.4f, 0.014f, 0.22f), _roadWhiteMaterial);
            }
        }

        private void CreateHorizontalCurbSegment(string roadName, int idx, float a, float b, float curbNZ, float curbSZ)
        {
            float segLen = b - a;
            if (segLen <= 0.2f) return;
            float segCenter = (a + b) * 0.5f;
            CreateBox($"{roadName}_CurbN_{idx}", new Vector3(segCenter, -0.02f, curbNZ), new Vector3(segLen, 0.10f, 0.7f), _runtimeConcreteMat);
            CreateBox($"{roadName}_CurbS_{idx}", new Vector3(segCenter, -0.02f, curbSZ), new Vector3(segLen, 0.10f, 0.7f), _runtimeConcreteMat);
        }

        private void BuildVerticalRoad(RoadSpec road)
        {
            float length = RoadZMax - RoadZMin;
            float zCenter = (RoadZMin + RoadZMax) * 0.5f;
            CreateBox(road.Name, new Vector3(road.Center, -0.052f, zCenter), new Vector3(road.Width, 0.08f, length), _runtimeAsphaltMat);

            // Segmented sidewalk curbs stopping flush against horizontal curbs (zero corner overlap / Z-fighting)
            float curbEX = road.Center + road.Width * 0.5f + 0.35f;
            float curbWX = road.Center - road.Width * 0.5f - 0.35f;

            float cursor = RoadZMin;
            for (int h = 0; h < HorizontalAvenues.Length; h++)
            {
                float halfOuter = HorizontalAvenues[h].Width * 0.5f + 0.7f;
                float curbStart = HorizontalAvenues[h].Center - halfOuter;
                float curbEnd = HorizontalAvenues[h].Center + halfOuter;
                CreateVerticalCurbSegment(road.Name, h, cursor, curbStart, curbEX, curbWX);
                cursor = curbEnd;
            }
            CreateVerticalCurbSegment(road.Name, HorizontalAvenues.Length, cursor, RoadZMax, curbEX, curbWX);

            bool isDetailedZone = road.Center >= -112f && road.Center <= 168f;
            float dashStep = isDetailedZone ? 5.5f : 11f;
            for (float z = RoadZMin + 4f; z < RoadZMax - 4f; z += dashStep)
            {
                if (!isDetailedZone && (z < -130f || z > 180f)) continue;
                if (IsNearAnyHorizontalIntersection(z, 7.5f)) continue;
                CreateBox($"{road.Name}_Dash", new Vector3(road.Center, -0.004f, z), new Vector3(0.22f, 0.014f, 2.4f), _roadWhiteMaterial);
            }
        }

        private void CreateVerticalCurbSegment(string roadName, int idx, float a, float b, float curbEX, float curbWX)
        {
            float segLen = b - a;
            if (segLen <= 0.2f) return;
            float segCenter = (a + b) * 0.5f;
            CreateBox($"{roadName}_CurbE_{idx}", new Vector3(curbEX, -0.02f, segCenter), new Vector3(0.7f, 0.10f, segLen), _runtimeConcreteMat);
            CreateBox($"{roadName}_CurbW_{idx}", new Vector3(curbWX, -0.02f, segCenter), new Vector3(0.7f, 0.10f, segLen), _runtimeConcreteMat);
        }

        private static bool IsNearAnyVerticalIntersection(float x, float margin)
        {
            for (int i = 0; i < VerticalAvenues.Length; i++)
            {
                if (Mathf.Abs(x - VerticalAvenues[i].Center) < margin) return true;
            }
            return false;
        }

        private static bool IsNearAnyHorizontalIntersection(float z, float margin)
        {
            for (int i = 0; i < HorizontalAvenues.Length; i++)
            {
                if (Mathf.Abs(z - HorizontalAvenues[i].Center) < margin) return true;
            }
            return false;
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

        private void BuildEmptyLotOutline(string lotName, Vector3 center, float width, float depth)
        {
            float t = 0.16f;
            CreateBox($"{lotName}_N", new Vector3(center.x, center.y, center.z + depth * 0.5f), new Vector3(width, 0.03f, t), _anthraciteMaterial);
            CreateBox($"{lotName}_S", new Vector3(center.x, center.y, center.z - depth * 0.5f), new Vector3(width, 0.03f, t), _anthraciteMaterial);
            CreateBox($"{lotName}_E", new Vector3(center.x + width * 0.5f, center.y, center.z), new Vector3(t, 0.03f, depth), _anthraciteMaterial);
            CreateBox($"{lotName}_W", new Vector3(center.x - width * 0.5f, center.y, center.z), new Vector3(t, 0.03f, depth), _anthraciteMaterial);
        }

        private void BuildLowPolyTree(Vector3 pos, float scale)
        {
            if (_treePrefabs != null && _treePrefabs.Length > 0)
            {
                var prefab = _treePrefabs[_treeSpawnCounter++ % _treePrefabs.Length];
                if (prefab != null)
                {
                    float yaw = (_treeSpawnCounter * 53f) % 360f;
                    var go = ModelAutoFitUtility.InstantiateUniformHeight(prefab, _envRoot, "Tree", pos, targetHeight: 2.65f * scale, yawDegrees: yaw);
                    if (go != null)
                    {
                        ModelAutoFitUtility.ApplyCachedColorTint(go, Color.white, -1, _tintedMaterialCache);
                    }
                    return;
                }
            }

            var tree = new GameObject("Tree").transform;
            tree.SetParent(_envRoot, false);
            tree.localPosition = pos;
            tree.localScale = Vector3.one * scale;

            CreateBoxOn(tree, "Trunk", new Vector3(0f, 0.55f, 0f), new Vector3(0.26f, 1.1f, 0.26f), _woodTrunkMaterial);
            CreateBoxOn(tree, "CanopyLower", new Vector3(0f, 1.55f, 0f), new Vector3(1.55f, 1.25f, 1.55f), _runtimeGrassMat);
            CreateBoxOn(tree, "CanopyUpper", new Vector3(0f, 2.35f, 0f), new Vector3(1.05f, 0.85f, 1.05f), _runtimeGrassMat);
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
                // Kenney light-curved.fbx pole sits at local (0,0) and curved arm overhangs local -Z -> +180° aligns arm with armDir
                float yaw = Mathf.Atan2(armDir.x, armDir.z) * Mathf.Rad2Deg + 180f;
                ModelAutoFitUtility.InstantiateGroundedAtOrigin(_streetLampPrefab, lamp, "KenneyLamp", Vector3.zero, targetHeight: 4.5f, yawDegrees: yaw);
                CreateBoxOn(lamp, "LampGlowBulb", new Vector3(armDir.x * 1.18f, 4.18f, armDir.z * 1.18f), new Vector3(0.30f, 0.11f, 0.30f), _lampEmissiveMat);
            }
            else
            {
                CreateBoxOn(lamp, "Pole", new Vector3(0f, 2.2f, 0f), new Vector3(0.16f, 4.4f, 0.16f), _anthraciteMaterial);
                CreateBoxOn(lamp, "Arm", new Vector3(armDir.x * 0.55f, 4.35f, armDir.z * 0.55f),
                    new Vector3(Mathf.Abs(armDir.x) > 0.1f ? 1.2f : 0.14f, 0.14f, Mathf.Abs(armDir.z) > 0.1f ? 1.2f : 0.14f), _anthraciteMaterial);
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

        private void BuildNeighborIndustrialBlock(string blockName, Vector3 center, float width, float depth, int blockHash)
        {
            var blk = new GameObject(blockName).transform;
            blk.SetParent(_envRoot, false);
            blk.localPosition = center;

            // Clean 2-box industrial concrete yard + crisp yellow safety trim (zero Z-fighting, 4x fewer objects)
            CreateBoxOn(blk, "YellowTrim", new Vector3(0f, -0.045f, 0f), new Vector3(width + 0.85f, 0.06f, depth + 0.85f), _safetyYellowMaterial);
            CreateBoxOn(blk, "ConcreteYard", new Vector3(0f, -0.03f, 0f), new Vector3(width, 0.07f, depth), _runtimeConcreteMat);

            // Scale layout coordinates cleanly to yard size (base design is 22.4m x 18.4m)
            float sx = width / 22.4f;
            float sz = depth / 18.4f;
            int style = blockHash % 6;

            // Distinct vibrant color palette indices for buildings within each block
            int palA = blockHash % BuildingColorPalettes.Length;
            int palB = (blockHash / 7 + 2) % BuildingColorPalettes.Length;
            int palC = (blockHash / 13 + 5) % BuildingColorPalettes.Length;
            int palD = (blockHash / 17 + 7) % BuildingColorPalettes.Length;
            int palProp = (blockHash / 19 + 3) % BuildingColorPalettes.Length;

            const float yardTopY = 0.005f;

            switch (style)
            {
                case 0: // Dense Heavy Manufacturing Plant (3 buildings + 1 utility prop)
                    BuildScenicFactory(blk, new Vector3(-5.2f * sx, yardTopY, 2.2f * sz), 9.0f * sx, 9.2f * sz, 4.7f, palA, blockHash);
                    BuildScenicFactory(blk, new Vector3(4.8f * sx, yardTopY, 3.0f * sz), 8.2f * sx, 7.6f * sz, 4.0f, palB, blockHash + 5);
                    BuildScenicFactory(blk, new Vector3(-4.8f * sx, yardTopY, -5.4f * sz), 9.4f * sx, 5.2f * sz, 3.6f, palC, blockHash + 11);
                    PlaceScenicProp(blk, new Vector3(5.2f * sx, yardTopY, -4.8f * sz), 4.2f, 5.6f, 4.2f, 0f, palProp, blockHash + 2);
                    break;

                case 1: // Dense Logistics & Distribution Hub (3 buildings + 2 shipping containers)
                    BuildScenicFactory(blk, new Vector3(-4.0f * sx, yardTopY, 2.6f * sz), 11.4f * sx, 8.6f * sz, 4.8f, palA, blockHash + 1);
                    BuildScenicFactory(blk, new Vector3(6.2f * sx, yardTopY, 2.8f * sz), 6.8f * sx, 8.2f * sz, 3.8f, palB, blockHash + 7);
                    BuildScenicFactory(blk, new Vector3(5.0f * sx, yardTopY, -5.0f * sz), 8.6f * sx, 5.6f * sz, 3.5f, palC, blockHash + 13);
                    PlaceScenicProp(blk, new Vector3(-6.4f * sx, yardTopY, -5.2f * sz), 4.2f, 4.2f, 3.8f, 90f, palProp, blockHash + 3);
                    PlaceScenicProp(blk, new Vector3(-1.8f * sx, yardTopY, -5.2f * sz), 4.2f, 4.2f, 3.8f, 0f, palD, blockHash + 4);
                    break;

                case 2: // Dense Clean Energy & Tech Complex (2 big plants + solar & wind pad)
                    BuildScenicFactory(blk, new Vector3(-5.0f * sx, yardTopY, 2.4f * sz), 9.2f * sx, 8.8f * sz, 4.6f, palA, blockHash + 2);
                    BuildScenicFactory(blk, new Vector3(-5.0f * sx, yardTopY, -5.2f * sz), 9.2f * sx, 5.6f * sz, 3.8f, palB, blockHash + 8);
                    BuildScenicFactory(blk, new Vector3(5.2f * sx, yardTopY, 3.4f * sz), 8.0f * sx, 7.2f * sz, 4.2f, palC, blockHash + 14);
                    PlaceScenicProp(blk, new Vector3(3.4f * sx, yardTopY, -4.6f * sz), 4.0f, 4.2f, 4.0f, 0f, -1, blockHash + 6);
                    PlaceScenicProp(blk, new Vector3(7.6f * sx, yardTopY, -4.6f * sz), 3.4f, 6.8f, 3.6f, 90f, palProp, blockHash + 9);
                    break;

                case 3: // Quad-Zone Industrial Complex (3 factories + 2 corner silos)
                    BuildScenicFactory(blk, new Vector3(-5.0f * sx, yardTopY, 2.8f * sz), 8.8f * sx, 8.2f * sz, 4.5f, palA, blockHash + 3);
                    BuildScenicFactory(blk, new Vector3(5.0f * sx, yardTopY, -2.6f * sz), 8.8f * sx, 8.4f * sz, 4.3f, palB, blockHash + 9);
                    BuildScenicFactory(blk, new Vector3(-5.0f * sx, yardTopY, -5.0f * sz), 8.6f * sx, 5.4f * sz, 3.7f, palC, blockHash + 15);
                    PlaceScenicProp(blk, new Vector3(3.6f * sx, yardTopY, 5.2f * sz), 3.8f, 5.4f, 3.8f, 0f, palProp, blockHash + 1);
                    PlaceScenicProp(blk, new Vector3(7.6f * sx, yardTopY, 5.2f * sz), 3.6f, 5.4f, 3.6f, 90f, palD, blockHash + 5);
                    break;

                case 4: // High-Density 4-Factory City Block (packed urban industrial skyline!)
                    BuildScenicFactory(blk, new Vector3(-5.4f * sx, yardTopY, 3.8f * sz), 8.4f * sx, 7.2f * sz, 4.2f, palA, blockHash + 4);
                    BuildScenicFactory(blk, new Vector3(4.8f * sx, yardTopY, 3.8f * sz), 9.0f * sx, 7.2f * sz, 4.6f, palB, blockHash + 8);
                    BuildScenicFactory(blk, new Vector3(-5.4f * sx, yardTopY, -4.0f * sz), 8.4f * sx, 6.8f * sz, 3.9f, palC, blockHash + 12);
                    BuildScenicFactory(blk, new Vector3(4.8f * sx, yardTopY, -4.0f * sz), 9.0f * sx, 6.8f * sz, 4.1f, palD, blockHash + 16);
                    break;

                default: // Style 5: Refinery, Processing Hall & Silo Row (2 plants + 3 silos/chimneys)
                    BuildScenicFactory(blk, new Vector3(-4.6f * sx, yardTopY, 2.2f * sz), 10.0f * sx, 9.2f * sz, 5.0f, palA, blockHash + 5);
                    BuildScenicFactory(blk, new Vector3(-4.6f * sx, yardTopY, -5.4f * sz), 10.0f * sx, 5.2f * sz, 3.8f, palB, blockHash + 10);
                    PlaceScenicProp(blk, new Vector3(5.6f * sx, yardTopY, 5.0f * sz), 4.2f, 6.2f, 3.8f, 0f, palProp, blockHash + 1);
                    PlaceScenicProp(blk, new Vector3(5.6f * sx, yardTopY, 0.2f * sz), 4.2f, 5.6f, 3.8f, 90f, palC, blockHash + 3);
                    PlaceScenicProp(blk, new Vector3(5.6f * sx, yardTopY, -4.8f * sz), 4.0f, 7.4f, 3.8f, 0f, palD, blockHash + 4);
                    break;
            }

            // Boulevard greenery tucked neatly in the green grass verge outside the yellow border (mid & inner rings)
            float distSqFromCenter = (center.x - 28f) * (center.x - 28f) + (center.z - 24f) * (center.z - 24f);
            if (distSqFromCenter < 175f * 175f)
            {
                float vergeOffsetZ = depth * 0.5f + 0.96f;
                float vergeOffsetX = width * 0.5f + 0.96f;
                int treePick = blockHash % 4;
                if (treePick == 0 || treePick == 2)
                {
                    BuildLowPolyTree(new Vector3(center.x - width * 0.28f, -0.06f, center.z + vergeOffsetZ), 0.90f);
                    BuildLowPolyTree(new Vector3(center.x + width * 0.28f, -0.06f, center.z - vergeOffsetZ), 0.94f);
                }
                else
                {
                    BuildLowPolyTree(new Vector3(center.x + vergeOffsetX, -0.06f, center.z + depth * 0.25f), 0.92f);
                    BuildLowPolyTree(new Vector3(center.x - vergeOffsetX, -0.06f, center.z - depth * 0.25f), 0.88f);
                }
            }
        }

        private void PlaceScenicProp(
            Transform parent,
            Vector3 localPos,
            float maxW,
            float maxH,
            float maxD,
            float yaw,
            int paletteId,
            int seed)
        {
            if (_scenicPropPrefabs == null || _scenicPropPrefabs.Length == 0) return;
            int idx = Mathf.Abs(seed + _neighborSpawnCounter++) % _scenicPropPrefabs.Length;
            var prop = _scenicPropPrefabs[idx];
            if (prop != null)
            {
                var go = ModelAutoFitUtility.InstantiateFitWithinBox(prop, parent, "KenneyProp", localPos, maxW, maxH, maxD, yaw);
                if (go != null)
                {
                    Color tint = paletteId >= 0 ? BuildingColorPalettes[paletteId % BuildingColorPalettes.Length] : Color.white;
                    ModelAutoFitUtility.ApplyCachedColorTint(go, tint, paletteId, _tintedMaterialCache);
                }
            }
        }

        private void BuildScenicFactory(
            Transform parent,
            Vector3 localPos,
            float w,
            float d,
            float h,
            int paletteId,
            int seed)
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
                    float hScale = 0.88f + (Mathf.Abs(seed * 7) % 5) * 0.09f; // 0.88x .. 1.24x varied skyline heights!
                    var go = ModelAutoFitUtility.InstantiateFitToFootprint(
                        prefab,
                        f,
                        "KenneyNeighbor",
                        w * 0.90f,
                        d * 0.90f,
                        baseY: 0f,
                        yawDegrees: yaw,
                        heightScale: hScale);
                    if (go != null)
                    {
                        Color tint = paletteId >= 0 ? BuildingColorPalettes[paletteId % BuildingColorPalettes.Length] : Color.white;
                        ModelAutoFitUtility.ApplyCachedColorTint(go, tint, paletteId, _tintedMaterialCache);
                    }
                    return;
                }
            }

            CreateBoxOn(f, "Body", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), _runtimeSteelMat);
            CreateBoxOn(f, "Roof", new Vector3(0f, h + 0.15f, 0f), new Vector3(w + 0.3f, 0.3f, d + 0.3f), _anthraciteMaterial);
            CreateBoxOn(f, "Skylight", new Vector3(0f, h + 0.34f, 0f), new Vector3(w * 0.45f, 0.14f, d * 0.35f), _runtimeWindowMat);
            CreateBoxOn(f, "AccentStrip", new Vector3(0f, h * 0.78f, d * 0.5f + 0.04f), new Vector3(w * 0.92f, 0.42f, 0.12f), _runtimeOrangeMat);
        }

        private static void EnableInstancing(Material mat)
        {
            if (mat != null)
            {
                mat.enableInstancing = true;
            }
        }

        private void CreateBox(string name, Vector3 pos, Vector3 scale, Material mat) =>
            CreateBoxOn(_envRoot, name, pos, scale, mat);

        private static void CreateBoxOn(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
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
        }
    }
}
