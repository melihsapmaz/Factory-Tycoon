using UnityEngine;

namespace FactoryTycoon.Simulation
{
    [CreateAssetMenu(fileName = "Part_New", menuName = "Factory Tycoon/Data/Part Definition")]
    public sealed class PartDefinitionAsset : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField, Min(1)] private int _baseUnitCost = 10;
        [SerializeField, Min(1)] private int _volumePerUnit = 1;
        [SerializeField, Range(1, 100)] private int _defaultQuality = 75;

        public string Id => _id;
        public string DisplayName => _displayName;

        public void Configure(string id, string displayName, int baseUnitCost, int volumePerUnit = 1, int defaultQuality = 75)
        {
            _id = id;
            _displayName = displayName;
            _baseUnitCost = Mathf.Max(1, baseUnitCost);
            _volumePerUnit = Mathf.Max(1, volumePerUnit);
            _defaultQuality = Mathf.Clamp(defaultQuality, 1, 100);
        }

        public PartSpec ToSpec() => new PartSpec(_id, _displayName, _baseUnitCost, _volumePerUnit, _defaultQuality);
    }
}
