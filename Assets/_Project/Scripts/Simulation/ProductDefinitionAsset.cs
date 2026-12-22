using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryTycoon.Simulation
{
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
}
