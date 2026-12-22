using UnityEngine;

namespace FactoryTycoon.Simulation
{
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
