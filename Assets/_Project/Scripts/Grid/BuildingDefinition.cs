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

        public string Id => _id;
        public string DisplayName => _displayName;
        public bool IsRequiredStarter => _isRequiredStarter;
        public BuildingFootprint Footprint => _footprint;
        public int Cost => _cost;
        public int BuildDurationDays => _buildDurationDays;
        public Material PlaceholderMaterial => _placeholderMaterial;
        public float PlaceholderHeight => _placeholderHeight;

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
