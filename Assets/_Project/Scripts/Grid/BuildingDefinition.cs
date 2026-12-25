using UnityEngine;

namespace FactoryTycoon.Grid
{
    [CreateAssetMenu(fileName = "Building_New", menuName = "Factory Tycoon/Data/Building Definition")]
    public sealed class BuildingDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField] private bool _isRequiredStarter;

        [Header("Grid & Construction")]
        [SerializeField] private BuildingFootprint _footprint = new BuildingFootprint(2, 2);
        [SerializeField, Min(0)] private int _cost;
        [SerializeField, Min(1)] private int _buildDurationDays = 2;

        [Header("Visuals")]
        [SerializeField] private Material _placeholderMaterial;
        [SerializeField, Min(1f)] private float _placeholderHeight = 3.5f;

        [Header("Real 3D Model Prefabs (Optional — Falls Back to Procedural)")]
        [SerializeField] private GameObject _completedModelPrefab;
        [SerializeField] private GameObject[] _levelModelPrefabs;
        [SerializeField] private float _modelYawOffset;
        [SerializeField, Range(0.5f, 2.0f)] private float _modelHeightScale = 1f;

        public string Id => _id;
        public string DisplayName => _displayName;
        public bool IsRequiredStarter => _isRequiredStarter;
        public BuildingFootprint Footprint => _footprint;
        public int Cost => _cost;
        public int BuildDurationDays => _buildDurationDays;
        public Material PlaceholderMaterial => _placeholderMaterial;
        public float PlaceholderHeight => _placeholderHeight;
        public GameObject CompletedModelPrefab => _completedModelPrefab;
        public GameObject[] LevelModelPrefabs => _levelModelPrefabs;
        public float ModelYawOffset => _modelYawOffset;
        public float ModelHeightScale => _modelHeightScale;

        public GameObject GetModelPrefabForLevel(int level)
        {
            if (_levelModelPrefabs != null && _levelModelPrefabs.Length > 0)
            {
                int idx = Mathf.Clamp(level - 1, 0, _levelModelPrefabs.Length - 1);
                if (_levelModelPrefabs[idx] != null) return _levelModelPrefabs[idx];
            }
            return _completedModelPrefab;
        }

        public void ConfigureModels(GameObject completedPrefab, GameObject[] levelPrefabs = null, float yawOffset = 0f, float heightScale = 1f)
        {
            _completedModelPrefab = completedPrefab;
            _levelModelPrefabs = levelPrefabs;
            _modelYawOffset = yawOffset;
            _modelHeightScale = Mathf.Clamp(heightScale, 0.5f, 2.0f);
        }

        public void Configure(
            string id,
            string displayName,
            bool isRequiredStarter,
            BuildingFootprint footprint,
            int cost,
            int buildDurationDays,
            Material placeholderMaterial,
            float placeholderHeight)
        {
            _id = id;
            _displayName = displayName;
            _isRequiredStarter = isRequiredStarter;
            _footprint = footprint;
            _cost = cost;
            _buildDurationDays = buildDurationDays;
            _placeholderMaterial = placeholderMaterial;
            _placeholderHeight = placeholderHeight;
        }
    }
}
