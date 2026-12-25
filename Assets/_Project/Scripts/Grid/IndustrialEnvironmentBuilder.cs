using System.Collections.Generic;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Procedural low-poly Organized Industrial Zone (OSB) surrounding the player's factory parcels.
    /// Uses shared URP palette materials (SRP Batcher friendly) and keeps all player expansion areas
    /// (Factory #1 4x4 + 2x4 expansions and independent Factory #2/#3/#4 4x4 plots) completely clear.
    /// </summary>
    public sealed class IndustrialEnvironmentBuilder : MonoBehaviour
    {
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

        [ContextMenu("Rebuild Industrial Environment")]
        public void RebuildEnvironment()
        {
            if (_envRoot != null)
            {
                if (Application.isPlaying) Destroy(_envRoot.gameObject);
                else DestroyImmediate(_envRoot.gameObject);
            }

            _streetLampLights.Clear();
            _treeSpawnCounter = 0;
            _neighborSpawnCounter = 0;
            _runtimeAsphaltMat = IndustrialTextureFactory.GetTexturedAsphalt(_asphaltMaterial);
            _runtimeConcreteMat = IndustrialTextureFactory.GetTexturedConcrete(_concreteMaterial);
            _runtimeGrassMat = IndustrialTextureFactory.GetTexturedGrass(_grassMaterial);
            _runtimeSteelMat = IndustrialTextureFactory.GetTexturedCorrugatedWall(_steelBlueMaterial);
            _runtimeOrangeMat = IndustrialTextureFactory.GetTexturedCorrugatedWall(_accentOrangeMaterial);

            if (Application.isPlaying)
            {
                _lampEmissiveMat = IndustrialTextureFactory.CreateEmissiveClone(_safetyYellowMaterial, new Color(0.95f, 0.80f, 0.35f, 1f));
                _runtimeWindowMat = IndustrialTextureFactory.CreateEmissiveClone(_glassMaterial, new Color(0.62f, 0.82f, 0.90f, 1f));
            }
            else
            {
                _lampEmissiveMat = _safetyYellowMaterial;
                _runtimeWindowMat = _glassMaterial;
            }

            _envRoot = new GameObject("IndustrialZoneEnvironment").transform;
            _envRoot.SetParent(transform, false);

            // 1. Wide surrounding terrain floor (clean light concrete/earth below everything)
            CreateBox("WorldBasePlane", new Vector3(28f, -0.18f, 24f), new Vector3(240f, 0.2f, 220f), _runtimeConcreteMat);

            // 2. Green grass parkway apron around the main player industrial strip (X: [-2..60], Z: [-2..52])
            // Player parcels occupy:
            //   Row 1 (Factory #1 + expansions + Factory #2): X=[0..56], Z=[0..16]
            //   Row 2 (Factory #3 + Factory #4):              X=[0..56], Z=[32..48]
            // Grass border strips sit strictly OUTSIDE Z=[0..16] and Z=[32..48] and X=[0..56]:
            CreateBox("Grass_SouthVerge", new Vector3(28f, -0.07f, -1.25f), new Vector3(61f, 0.08f, 2.5f), _runtimeGrassMat);
            CreateBox("Grass_MidVergeSouth", new Vector3(28f, -0.07f, 17.65f), new Vector3(61f, 0.08f, 3.3f), _runtimeGrassMat);
            CreateBox("Grass_MidVergeNorth", new Vector3(28f, -0.07f, 30.1f), new Vector3(61f, 0.08f, 3.8f), _runtimeGrassMat);
            CreateBox("Grass_NorthVerge", new Vector3(28f, -0.07f, 49.5f), new Vector3(61f, 0.08f, 3.0f), _runtimeGrassMat);
            CreateBox("Grass_WestVerge", new Vector3(-1.25f, -0.07f, 24f), new Vector3(2.5f, 0.08f, 53f), _runtimeGrassMat);
            CreateBox("Grass_EastVerge", new Vector3(57.5f, -0.07f, 24f), new Vector3(3.0f, 0.08f, 53f), _runtimeGrassMat);

            // Subtle unpaved concrete reserve pads for unpurchased expansion slots in Row 1 (visual industrial lots!)
            BuildEmptyLotOutline("ReserveLot_Exp1", new Vector3(20f, -0.06f, 8f), 8f, 16f);
            BuildEmptyLotOutline("ReserveLot_Exp2", new Vector3(28f, -0.06f, 8f), 8f, 16f);
            BuildEmptyLotOutline("ReserveLot_Exp3", new Vector3(36f, -0.06f, 8f), 8f, 16f);
            BuildEmptyLotOutline("ReserveLot_F2", new Vector3(48f, -0.06f, 8f), 16f, 16f);
            BuildEmptyLotOutline("ReserveLot_F3", new Vector3(8f, -0.06f, 40f), 16f, 16f);
            BuildEmptyLotOutline("ReserveLot_F4", new Vector3(48f, -0.06f, 40f), 16f, 16f);

            // 3. Main Asphalt Avenues (East-West & North-South OSB road grid)
            // South Ave: Z = -6 (width 7m), Mid Ave: Z = 23.75 (width 7.5m), North Ave: Z = 55 (width 7m)
            BuildHorizontalRoad("Road_SouthMain", zCenter: -6f, xMin: -58f, xMax: 112f, roadWidth: 7f);
            BuildHorizontalRoad("Road_MidBoulevard", zCenter: 23.75f, xMin: -58f, xMax: 112f, roadWidth: 7.5f);
            BuildHorizontalRoad("Road_NorthOuter", zCenter: 55f, xMin: -58f, xMax: 112f, roadWidth: 7f);

            // West Ave: X = -6 (width 7m), East Ave: X = 62.5 (width 7m), Far West: X = -42, Far East: X = 98
            BuildVerticalRoad("Road_WestMain", xCenter: -6f, zMin: -46f, zMax: 94f, roadWidth: 7f);
            BuildVerticalRoad("Road_EastMain", xCenter: 62.5f, zMin: -46f, zMax: 94f, roadWidth: 7f);

            // Intersections & crisp white zebra crosswalks
            BuildCrosswalkPair(-6f, -6f, 7f);
            BuildCrosswalkPair(-6f, 23.75f, 7f);
            BuildCrosswalkPair(-6f, 55f, 7f);
            BuildCrosswalkPair(62.5f, -6f, 7f);
            BuildCrosswalkPair(62.5f, 23.75f, 7f);
            BuildCrosswalkPair(62.5f, 55f, 7f);

            // 4. Stylized Low-Poly Trees & Streetlamps cleanly centered inside green grass verges (staggered 4.5m clear of every lamp!)
            float[] southTreeX = { 4.5f, 9.5f, 18.5f, 23.5f, 32.5f, 37.5f, 46.5f, 51.5f };
            for (int i = 0; i < southTreeX.Length; i++)
            {
                float x = southTreeX[i];
                BuildLowPolyTree(new Vector3(x, 0f, -1.08f), 0.90f + (i % 3) * 0.08f);
            }

            float[] midSouthTreeX = { 2.5f, 11.5f, 16.5f, 25.5f, 30.5f, 39.5f, 44.5f, 53.5f };
            for (int i = 0; i < midSouthTreeX.Length; i++)
            {
                float x = midSouthTreeX[i];
                BuildLowPolyTree(new Vector3(x, 0f, 17.85f), 0.90f + (i % 2) * 0.10f);
            }

            for (float x = 4f; x <= 52f; x += 8f)
            {
                BuildLowPolyTree(new Vector3(x, 0f, 30.0f), 0.96f);
                BuildLowPolyTree(new Vector3(x + 2f, 0f, 49.6f), 0.94f);
            }

            float[] sideTreeZ = { 0.8f, 8.0f, 15.2f };
            for (int i = 0; i < sideTreeZ.Length; i++)
            {
                BuildLowPolyTree(new Vector3(-1.12f, 0f, sideTreeZ[i]), 0.94f);
                BuildLowPolyTree(new Vector3(57.55f, 0f, sideTreeZ[i]), 0.94f);
            }

            // Streetlamps squarely on sidewalk curbs, curved arm arching OUT over the asphalt road
            for (float x = 0f; x <= 56f; x += 14f)
            {
                BuildStreetLamp(new Vector3(x, 0f, -2.15f), facingZ: -1f, withPointLight: x <= 30f);
                BuildStreetLamp(new Vector3(x + 7f, 0f, 19.65f), facingZ: 1f, withPointLight: x <= 20f);
            }
            BuildStreetLamp(new Vector3(-2.15f, 0f, 4.0f), facingX: -1f, withPointLight: true);
            BuildStreetLamp(new Vector3(-2.15f, 0f, 12.0f), facingX: -1f, withPointLight: true);

            // 5. Neighboring Industrial Zone Blocks across the streets (gives real city-scale depth!)
            BuildNeighborIndustrialBlock("Neighbor_West1", new Vector3(-24f, 0f, 8f), 24f, 16f, withBuildings: true, styleVariant: 0);
            BuildNeighborIndustrialBlock("Neighbor_West2", new Vector3(-24f, 0f, 40f), 24f, 16f, withBuildings: true, styleVariant: 1);
            BuildNeighborIndustrialBlock("Neighbor_South1", new Vector3(10f, 0f, -24f), 22f, 20f, withBuildings: true, styleVariant: 2);
            BuildNeighborIndustrialBlock("Neighbor_South2", new Vector3(38f, 0f, -24f), 24f, 20f, withBuildings: false, styleVariant: 0);
            BuildNeighborIndustrialBlock("Neighbor_North1", new Vector3(12f, 0f, 72f), 24f, 18f, withBuildings: true, styleVariant: 1);
            BuildNeighborIndustrialBlock("Neighbor_North2", new Vector3(42f, 0f, 72f), 22f, 18f, withBuildings: false, styleVariant: 0);
            BuildNeighborIndustrialBlock("Neighbor_East1", new Vector3(80f, 0f, 8f), 22f, 16f, withBuildings: true, styleVariant: 2);
            BuildNeighborIndustrialBlock("Neighbor_East2", new Vector3(80f, 0f, 40f), 22f, 16f, withBuildings: false, styleVariant: 0);
        }

        private void BuildHorizontalRoad(string roadName, float zCenter, float xMin, float xMax, float roadWidth)
        {
            float length = xMax - xMin;
            float xCenter = (xMin + xMax) * 0.5f;
            CreateBox(roadName, new Vector3(xCenter, -0.05f, zCenter), new Vector3(length, 0.08f, roadWidth), _runtimeAsphaltMat);

            // Segmented sidewalk curbs stopping cleanly at vertical intersections (X=-6 ±3.5, X=62.5 ±3.5)
            float curbNZ = zCenter + roadWidth * 0.5f + 0.35f;
            float curbSZ = zCenter - roadWidth * 0.5f - 0.35f;
            var xSpans = new (float a, float b)[] { (xMin, -9.5f), (-2.5f, 59.0f), (66.0f, xMax) };
            for (int i = 0; i < xSpans.Length; i++)
            {
                float segLen = xSpans[i].b - xSpans[i].a;
                if (segLen <= 0.1f) continue;
                float segCenter = (xSpans[i].a + xSpans[i].b) * 0.5f;
                CreateBox($"{roadName}_CurbN_{i}", new Vector3(segCenter, -0.02f, curbNZ), new Vector3(segLen, 0.10f, 0.7f), _runtimeConcreteMat);
                CreateBox($"{roadName}_CurbS_{i}", new Vector3(segCenter, -0.02f, curbSZ), new Vector3(segLen, 0.10f, 0.7f), _runtimeConcreteMat);
            }

            // Dashed center lane lines (kept cleanly clear of intersections and zebra crosswalks)
            for (float x = xMin + 3f; x < xMax - 3f; x += 5.5f)
            {
                if (Mathf.Abs(x - (-6f)) < 7.2f || Mathf.Abs(x - 62.5f) < 7.2f) continue;
                CreateBox($"{roadName}_Dash", new Vector3(x, -0.005f, zCenter), new Vector3(2.4f, 0.02f, 0.22f), _roadWhiteMaterial);
            }
        }

        private void BuildVerticalRoad(string roadName, float xCenter, float zMin, float zMax, float roadWidth)
        {
            float length = zMax - zMin;
            float zCenter = (zMin + zMax) * 0.5f;
            CreateBox(roadName, new Vector3(xCenter, -0.052f, zCenter), new Vector3(roadWidth, 0.08f, length), _runtimeAsphaltMat);

            // Segmented sidewalk curbs stopping flush against horizontal curbs (zero corner overlap/Z-fighting)
            float curbEX = xCenter + roadWidth * 0.5f + 0.35f;
            float curbWX = xCenter - roadWidth * 0.5f - 0.35f;
            var zSpans = new (float a, float b)[] { (zMin, -10.2f), (-1.8f, 19.3f), (28.2f, 50.8f), (59.2f, zMax) };
            for (int i = 0; i < zSpans.Length; i++)
            {
                float segLen = zSpans[i].b - zSpans[i].a;
                if (segLen <= 0.1f) continue;
                float segCenter = (zSpans[i].a + zSpans[i].b) * 0.5f;
                CreateBox($"{roadName}_CurbE_{i}", new Vector3(curbEX, -0.02f, segCenter), new Vector3(0.7f, 0.10f, segLen), _runtimeConcreteMat);
                CreateBox($"{roadName}_CurbW_{i}", new Vector3(curbWX, -0.02f, segCenter), new Vector3(0.7f, 0.10f, segLen), _runtimeConcreteMat);
            }

            for (float z = zMin + 3f; z < zMax - 3f; z += 5.5f)
            {
                if (Mathf.Abs(z - (-6f)) < 7.2f || Mathf.Abs(z - 23.75f) < 7.5f || Mathf.Abs(z - 55f) < 7.2f) continue;
                CreateBox($"{roadName}_Dash", new Vector3(xCenter, -0.005f, z), new Vector3(0.22f, 0.02f, 2.4f), _roadWhiteMaterial);
            }
        }

        private void BuildCrosswalkPair(float ix, float iz, float roadWidth)
        {
            // Zebra stripes on East & North sides of intersection
            for (int i = -2; i <= 2; i++)
            {
                float offset = i * 1.05f;
                CreateBox("Crosswalk_E", new Vector3(ix + roadWidth * 0.5f + 1.1f, -0.003f, iz + offset), new Vector3(1.6f, 0.02f, 0.5f), _roadWhiteMaterial);
                CreateBox("Crosswalk_N", new Vector3(ix + offset, -0.003f, iz + roadWidth * 0.5f + 1.1f), new Vector3(0.5f, 0.02f, 1.6f), _roadWhiteMaterial);
            }
        }

        private void BuildEmptyLotOutline(string lotName, Vector3 center, float width, float depth)
        {
            // Subtle muted lot outline showing available industrial expansion space
            float t = 0.16f;
            CreateBox($"{lotName}_N", new Vector3(center.x, -0.055f, center.z + depth * 0.5f), new Vector3(width, 0.03f, t), _anthraciteMaterial);
            CreateBox($"{lotName}_S", new Vector3(center.x, -0.055f, center.z - depth * 0.5f), new Vector3(width, 0.03f, t), _anthraciteMaterial);
            CreateBox($"{lotName}_E", new Vector3(center.x + width * 0.5f, -0.055f, center.z), new Vector3(t, 0.03f, depth), _anthraciteMaterial);
            CreateBox($"{lotName}_W", new Vector3(center.x - width * 0.5f, -0.055f, center.z), new Vector3(t, 0.03f, depth), _anthraciteMaterial);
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

        private void BuildLowPolyTree(Vector3 pos, float scale)
        {
            if (_treePrefabs != null && _treePrefabs.Length > 0)
            {
                var prefab = _treePrefabs[_treeSpawnCounter++ % _treePrefabs.Length];
                if (prefab != null)
                {
                    float yaw = (_treeSpawnCounter * 53f) % 360f;
                    ModelAutoFitUtility.InstantiateUniformHeight(prefab, _envRoot, "KenneyTree", pos, targetHeight: 2.65f * scale, yawDegrees: yaw);
                    return;
                }
            }

            var tree = new GameObject("LowPolyTree").transform;
            tree.SetParent(_envRoot, false);
            tree.localPosition = pos;
            tree.localScale = Vector3.one * scale;

            CreateBoxOn(tree, "Trunk", new Vector3(0f, 0.65f, 0f), new Vector3(0.35f, 1.3f, 0.35f), _woodTrunkMaterial);
            CreateBoxOn(tree, "Crown1", new Vector3(0f, 1.85f, 0f), new Vector3(1.65f, 1.25f, 1.65f), _grassMaterial);
            CreateBoxOn(tree, "Crown2", new Vector3(0.15f, 2.7f, -0.1f), new Vector3(1.15f, 0.95f, 1.15f), _grassMaterial);
        }

        private void BuildStreetLamp(Vector3 pos, float facingX = 0f, float facingZ = 0f, bool withPointLight = false)
        {
            var lamp = new GameObject("StreetLamp").transform;
            lamp.SetParent(_envRoot, false);
            lamp.localPosition = pos;

            Vector3 armDir = new Vector3(facingX, 0f, facingZ).normalized;

            if (_streetLampPrefab != null)
            {
                // Kenney light-curved.fbx arm overhangs along local -Z, so add 180° to aim the arm OUT over the asphalt road
                float yaw = Mathf.Atan2(armDir.x, armDir.z) * Mathf.Rad2Deg + 180f;
                ModelAutoFitUtility.InstantiateGroundedAtOrigin(_streetLampPrefab, lamp, "KenneyLamp", Vector3.zero, targetHeight: 4.5f, yawDegrees: yaw);
                // Glowing warm fixture tucked directly beneath the curved arm tip (~1.2m out along armDir)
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

        private void BuildNeighborIndustrialBlock(string blockName, Vector3 center, float width, float depth, bool withBuildings, int styleVariant)
        {
            var blk = new GameObject(blockName).transform;
            blk.SetParent(_envRoot, false);
            blk.localPosition = center;

            // Grass frame + concrete yard + yellow safety frame
            CreateBoxOn(blk, "GrassFrame", new Vector3(0f, -0.075f, 0f), new Vector3(width + 3.6f, 0.08f, depth + 3.6f), _runtimeGrassMat);
            CreateBoxOn(blk, "ConcreteYard", new Vector3(0f, -0.04f, 0f), new Vector3(width, 0.08f, depth), _runtimeConcreteMat);

            float borderW = 0.45f;
            CreateBoxOn(blk, "BorderN", new Vector3(0f, -0.01f, depth * 0.5f), new Vector3(width + borderW, 0.06f, borderW), _safetyYellowMaterial);
            CreateBoxOn(blk, "BorderS", new Vector3(0f, -0.01f, -depth * 0.5f), new Vector3(width + borderW, 0.06f, borderW), _safetyYellowMaterial);
            CreateBoxOn(blk, "BorderE", new Vector3(width * 0.5f, -0.01f, 0f), new Vector3(borderW, 0.06f, depth), _safetyYellowMaterial);
            CreateBoxOn(blk, "BorderW", new Vector3(-width * 0.5f, -0.01f, 0f), new Vector3(borderW, 0.06f, depth), _safetyYellowMaterial);

            if (!withBuildings)
            {
                // Open industrial utility yard: neatly arranged containers / solar panels strictly inside concrete yard
                if (_scenicPropPrefabs != null && _scenicPropPrefabs.Length > 0)
                {
                    PlaceScenicProp(blk, new Vector3(-width * 0.25f, 0f, depth * 0.18f), 4.4f, 4.6f, 4.4f, 0f);
                    PlaceScenicProp(blk, new Vector3(width * 0.24f, 0f, -depth * 0.16f), 4.4f, 4.6f, 4.4f, 90f);
                }
                return;
            }

            // Stylized neighbor industrial buildings + dedicated non-overlapping prop pad strictly inside yard bounds
            if (styleVariant == 0)
            {
                BuildScenicFactory(blk, new Vector3(-4.5f, 0f, 1.5f), 9.2f, 8.0f, 4.4f, _runtimeSteelMat, _anthraciteMaterial);
                BuildScenicFactory(blk, new Vector3(5.6f, 0f, -2.6f), 6.5f, 6.4f, 3.4f, _runtimeConcreteMat, _runtimeOrangeMat);
                PlaceScenicProp(blk, new Vector3(5.6f, 0f, 4.2f), 4.0f, 4.8f, 4.0f, 0f);
            }
            else if (styleVariant == 1)
            {
                BuildScenicFactory(blk, new Vector3(-2.6f, 0f, 0f), 11.8f, 9.0f, 5.0f, _runtimeSteelMat, _runtimeOrangeMat);
                PlaceScenicProp(blk, new Vector3(6.6f, 0f, -2.8f), 4.0f, 4.8f, 4.0f, 90f);
                PlaceScenicProp(blk, new Vector3(6.6f, 0f, 3.0f), 4.0f, 4.8f, 4.0f, 0f);
            }
            else
            {
                BuildScenicFactory(blk, new Vector3(-4.8f, 0f, -0.6f), 8.2f, 10.0f, 4.2f, _runtimeConcreteMat, _runtimeSteelMat);
                BuildScenicFactory(blk, new Vector3(4.8f, 0f, 2.5f), 6.8f, 6.8f, 3.8f, _runtimeSteelMat, _anthraciteMaterial);
                PlaceScenicProp(blk, new Vector3(4.8f, 0f, -5.0f), 4.0f, 4.8f, 4.0f, 0f);
            }
        }

        private void PlaceScenicProp(Transform parent, Vector3 localPos, float maxW, float maxH, float maxD, float yaw)
        {
            if (_scenicPropPrefabs == null || _scenicPropPrefabs.Length == 0) return;
            var prop = _scenicPropPrefabs[_neighborSpawnCounter++ % _scenicPropPrefabs.Length];
            if (prop != null)
            {
                ModelAutoFitUtility.InstantiateFitWithinBox(prop, parent, "KenneyProp", localPos, maxW, maxH, maxD, yaw);
            }
        }

        private void BuildScenicFactory(Transform parent, Vector3 localPos, float w, float d, float h, Material wallMat, Material accentMat)
        {
            var f = new GameObject("ScenicBuilding").transform;
            f.SetParent(parent, false);
            f.localPosition = localPos;

            if (_neighborBuildingPrefabs != null && _neighborBuildingPrefabs.Length > 0)
            {
                var prefab = _neighborBuildingPrefabs[_neighborSpawnCounter++ % _neighborBuildingPrefabs.Length];
                if (prefab != null)
                {
                    ModelAutoFitUtility.InstantiateFitToFootprint(prefab, f, "KenneyNeighbor", w * 0.90f, d * 0.90f, baseY: 0f, yawDegrees: (_neighborSpawnCounter % 4) * 90f, heightScale: 1.0f);
                    return;
                }
            }

            CreateBoxOn(f, "Body", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), wallMat);
            CreateBoxOn(f, "Roof", new Vector3(0f, h + 0.15f, 0f), new Vector3(w + 0.3f, 0.3f, d + 0.3f), _anthraciteMaterial);
            CreateBoxOn(f, "Skylight", new Vector3(0f, h + 0.34f, 0f), new Vector3(w * 0.45f, 0.14f, d * 0.35f), _runtimeWindowMat);
            CreateBoxOn(f, "AccentStrip", new Vector3(0f, h * 0.78f, d * 0.5f + 0.04f), new Vector3(w * 0.92f, 0.42f, 0.12f), accentMat);
            CreateBoxOn(f, "HVAC", new Vector3(-w * 0.25f, h + 0.58f, -d * 0.2f), new Vector3(1.1f, 0.65f, 1.1f), _anthraciteMaterial);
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
