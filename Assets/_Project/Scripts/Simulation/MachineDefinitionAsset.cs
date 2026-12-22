using UnityEngine;

namespace FactoryTycoon.Simulation
{
    [CreateAssetMenu(fileName = "Machine_New", menuName = "Factory Tycoon/Data/Machine Definition")]
    public sealed class MachineDefinitionAsset : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField] private ProductDefinitionAsset _product;
        [SerializeField] private MachineTier _tier = MachineTier.Standard;
        [SerializeField, Min(0)] private int _purchaseCost = 30_000;
        [SerializeField, Min(1)] private int _requiredOperators = 2;
        [SerializeField, Min(1)] private int _dailyOutputAtFullStaff = 40;
        [SerializeField, Range(1, 100)] private int _qualityScore = 75;
        [SerializeField, Range(0f, 1f)] private float _defectRate = 0.02f;

        public string Id => _id;

        public void Configure(
            string id,
            string displayName,
            ProductDefinitionAsset product,
            MachineTier tier,
            int purchaseCost,
            int requiredOperators,
            int dailyOutputAtFullStaff,
            int qualityScore,
            float defectRate)
        {
            _id = id;
            _displayName = displayName;
            _product = product;
            _tier = tier;
            _purchaseCost = Mathf.Max(0, purchaseCost);
            _requiredOperators = Mathf.Max(1, requiredOperators);
            _dailyOutputAtFullStaff = Mathf.Max(1, dailyOutputAtFullStaff);
            _qualityScore = Mathf.Clamp(qualityScore, 1, 100);
            _defectRate = Mathf.Clamp01(defectRate);
        }

        public MachineSpec ToSpec(int hourlyElectricityPerSlot)
        {
            string productId = _product != null ? _product.Id : string.Empty;
            return new MachineSpec(
                _id,
                _displayName,
                productId,
                _tier,
                _purchaseCost,
                _requiredOperators,
                _dailyOutputAtFullStaff,
                _qualityScore,
                _defectRate,
                hourlyElectricityPerSlot);
        }
    }
}
