using System;
using System.Collections.Generic;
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

    [Serializable]
    public struct RecipeIngredientEntry
    {
        public PartDefinitionAsset Part;
        [Min(1)] public int Quantity;
    }

    [CreateAssetMenu(fileName = "Product_New", menuName = "Factory Tycoon/Data/Product Definition")]
    public sealed class ProductDefinitionAsset : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField] private SectorType _sector = SectorType.HomeAppliances;
        [SerializeField] private bool _requiresRnd;
        [SerializeField] private RecipeIngredientEntry[] _ingredients;
        [SerializeField, Min(1)] private int _referenceSellPrice = 100;
        [SerializeField, Min(0)] private int _shippingCostPerUnit = 6;
        [SerializeField, Min(1)] private int _volumePerUnit = 1;

        public string Id => _id;
        public string DisplayName => _displayName;

        public void Configure(
            string id,
            string displayName,
            SectorType sector,
            bool requiresRnd,
            RecipeIngredientEntry[] ingredients,
            int referenceSellPrice,
            int shippingCostPerUnit,
            int volumePerUnit)
        {
            _id = id;
            _displayName = displayName;
            _sector = sector;
            _requiresRnd = requiresRnd;
            _ingredients = ingredients;
            _referenceSellPrice = Mathf.Max(1, referenceSellPrice);
            _shippingCostPerUnit = Mathf.Max(0, shippingCostPerUnit);
            _volumePerUnit = Mathf.Max(1, volumePerUnit);
        }

        public ProductSpec ToSpec()
        {
            var list = new List<RecipeIngredient>();
            if (_ingredients != null)
            {
                for (int i = 0; i < _ingredients.Length; i++)
                {
                    if (_ingredients[i].Part != null)
                    {
                        list.Add(new RecipeIngredient(_ingredients[i].Part.Id, _ingredients[i].Quantity));
                    }
                }
            }

            return new ProductSpec(
                _id,
                _displayName,
                _sector,
                _requiresRnd,
                list,
                _referenceSellPrice,
                _shippingCostPerUnit,
                _volumePerUnit);
        }
    }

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

    /// <summary>
    /// Root data container wiring all Parts, Products, Machines, and an EconomyBalanceProfile together.
    /// Swap this asset (or its EconomyBalanceProfile) to rebalance the game or add new difficulty modes.
    /// </summary>
    [CreateAssetMenu(fileName = "Catalog_Default", menuName = "Factory Tycoon/Data/Simulation Catalog")]
    public sealed class SimulationCatalogAsset : ScriptableObject
    {
        [SerializeField] private EconomyBalanceProfile _balanceProfile;
        [SerializeField] private PartDefinitionAsset[] _parts;
        [SerializeField] private ProductDefinitionAsset[] _products;
        [SerializeField] private MachineDefinitionAsset[] _machines;

        public EconomyBalanceProfile BalanceProfile => _balanceProfile;

        public void Configure(
            EconomyBalanceProfile balanceProfile,
            PartDefinitionAsset[] parts,
            ProductDefinitionAsset[] products,
            MachineDefinitionAsset[] machines)
        {
            _balanceProfile = balanceProfile;
            _parts = parts;
            _products = products;
            _machines = machines;
        }

        public EconomyBalanceConfig BuildBalanceConfig()
        {
            return _balanceProfile != null ? _balanceProfile.ToConfig() : EconomyBalanceConfig.CreateDefault();
        }

        public SimulationCatalog BuildRuntimeCatalog()
        {
            var balance = BuildBalanceConfig();
            var catalog = new SimulationCatalog();

            if (_parts != null)
            {
                for (int i = 0; i < _parts.Length; i++)
                {
                    if (_parts[i] != null) catalog.RegisterPart(_parts[i].ToSpec());
                }
            }

            if (_products != null)
            {
                for (int i = 0; i < _products.Length; i++)
                {
                    if (_products[i] != null) catalog.RegisterProduct(_products[i].ToSpec());
                }
            }

            if (_machines != null)
            {
                for (int i = 0; i < _machines.Length; i++)
                {
                    if (_machines[i] != null) catalog.RegisterMachine(_machines[i].ToSpec(balance.HourlyElectricityPerOperatorSlot));
                }
            }

            return catalog;
        }
    }
}
