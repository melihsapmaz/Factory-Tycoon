using System;
using System.Collections.Generic;

namespace FactoryTycoon.Simulation
{
    public enum SectorType
    {
        HomeAppliances = 0,     // Beyaz eşya (İlk sürüm)
        Furniture = 1,          // Mobilya ve dekorasyon (İlk sürüm)
        GlassCeramics = 2,      // Cam, seramik ve porselen
        ChemicalsPlastics = 3,  // Kimya ve plastik
        MetalMachinery = 4,     // Metal eşya ve makine
        Automotive = 5,         // Otomotiv
        Textiles = 6,           // Tekstil, giyim ve deri
        Defense = 7             // Savunma
    }

    public enum MachineTier
    {
        Economic = 0,
        Standard = 1,
        Advanced = 2
    }

    [Serializable]
    public sealed class PartSpec
    {
        public string Id { get; }
        public string DisplayName { get; }
        public int BaseUnitCost { get; }
        public int VolumePerUnit { get; }
        public int DefaultQuality { get; }

        public PartSpec(string id, string displayName, int baseUnitCost, int volumePerUnit = 1, int defaultQuality = 75)
        {
            Id = id;
            DisplayName = displayName;
            BaseUnitCost = baseUnitCost;
            VolumePerUnit = Math.Max(1, volumePerUnit);
            DefaultQuality = Math.Clamp(defaultQuality, 1, 100);
        }
    }

    [Serializable]
    public readonly struct RecipeIngredient
    {
        public string PartId { get; }
        public int Quantity { get; }

        public RecipeIngredient(string partId, int quantity)
        {
            PartId = partId;
            Quantity = Math.Max(1, quantity);
        }
    }

    [Serializable]
    public sealed class ProductSpec
    {
        public string Id { get; }
        public string DisplayName { get; }
        public SectorType Sector { get; }
        public bool RequiresRnd { get; }
        public IReadOnlyList<RecipeIngredient> Ingredients { get; }
        public int ReferenceSellPrice { get; }
        public int ShippingCostPerUnit { get; }
        public int VolumePerUnit { get; }

        public ProductSpec(
            string id,
            string displayName,
            SectorType sector,
            bool requiresRnd,
            IReadOnlyList<RecipeIngredient> ingredients,
            int referenceSellPrice,
            int shippingCostPerUnit,
            int volumePerUnit)
        {
            Id = id;
            DisplayName = displayName;
            Sector = sector;
            RequiresRnd = requiresRnd;
            Ingredients = ingredients;
            ReferenceSellPrice = referenceSellPrice;
            ShippingCostPerUnit = shippingCostPerUnit;
            VolumePerUnit = Math.Max(1, volumePerUnit);
        }

        public int CalculateBasePartsCost(IReadOnlyDictionary<string, PartSpec> partCatalog)
        {
            int sum = 0;
            for (int i = 0; i < Ingredients.Count; i++)
            {
                var ing = Ingredients[i];
                if (partCatalog.TryGetValue(ing.PartId, out var part))
                {
                    sum += part.BaseUnitCost * ing.Quantity;
                }
            }
            return sum;
        }
    }

    [Serializable]
    public sealed class MachineSpec
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string ProductId { get; }
        public MachineTier Tier { get; }
        public int PurchaseCost { get; }
        public int RequiredOperators { get; }
        public int DailyOutputAtFullStaff { get; }
        public int QualityScore { get; }
        public float DefectRate { get; }
        public int HourlyElectricityCostPerSlot { get; }

        /// <summary>
        /// Exact Balance.md formula: RequiredOperators * $1/hour when running.
        /// </summary>
        public int HourlyElectricityCost => RequiredOperators * HourlyElectricityCostPerSlot;

        /// <summary>
        /// Full 10-hour single shift daily electricity cost.
        /// </summary>
        public int DailyElectricityCost => HourlyElectricityCost * 10;

        public MachineSpec(
            string id,
            string displayName,
            string productId,
            MachineTier tier,
            int purchaseCost,
            int requiredOperators,
            int dailyOutputAtFullStaff,
            int qualityScore,
            float defectRate,
            int hourlyElectricityCostPerSlot = 1)
        {
            Id = id;
            DisplayName = displayName;
            ProductId = productId;
            Tier = tier;
            PurchaseCost = purchaseCost;
            RequiredOperators = Math.Max(1, requiredOperators);
            DailyOutputAtFullStaff = Math.Max(1, dailyOutputAtFullStaff);
            QualityScore = Math.Clamp(qualityScore, 1, 100);
            DefectRate = Math.Clamp(defectRate, 0f, 1f);
            HourlyElectricityCostPerSlot = Math.Max(0, hourlyElectricityCostPerSlot);
        }
    }

    /// <summary>
    /// Built-in starter catalog matching Docs/Balance.md (Home Appliances & Furniture).
    /// Data-driven ScriptableObject assets can override or extend this catalog cleanly.
    /// </summary>
    public sealed class SimulationCatalog
    {
        public const string PartElectronic = "part_electronic";
        public const string PartMechanical = "part_mechanical";
        public const string PartWoodPanel = "part_wood_panel";
        public const string PartFastenerSet = "part_fastener_set";

        public const string ProductKettle = "prod_kettle";
        public const string ProductTable = "prod_table";

        private readonly Dictionary<string, PartSpec> _parts = new Dictionary<string, PartSpec>();
        private readonly Dictionary<string, ProductSpec> _products = new Dictionary<string, ProductSpec>();
        private readonly Dictionary<string, MachineSpec> _machines = new Dictionary<string, MachineSpec>();

        public IReadOnlyDictionary<string, PartSpec> Parts => _parts;
        public IReadOnlyDictionary<string, ProductSpec> Products => _products;
        public IReadOnlyDictionary<string, MachineSpec> Machines => _machines;

        public void RegisterPart(PartSpec part) => _parts[part.Id] = part;
        public void RegisterProduct(ProductSpec product) => _products[product.Id] = product;
        public void RegisterMachine(MachineSpec machine) => _machines[machine.Id] = machine;

        public static SimulationCatalog CreateDefaultStarterCatalog()
        {
            var cat = new SimulationCatalog();

            // Parts (Balance.md Section 4.2)
            cat.RegisterPart(new PartSpec(PartElectronic, "Elektronik Parça", 24, 1, 75));
            cat.RegisterPart(new PartSpec(PartMechanical, "Mekanik Parça", 12, 1, 75));
            cat.RegisterPart(new PartSpec(PartWoodPanel, "Ahşap Panel", 32, 1, 75));
            cat.RegisterPart(new PartSpec(PartFastenerSet, "Bağlantı Seti", 8, 1, 75));

            // Starter Products (Balance.md Section 4.2)
            cat.RegisterProduct(new ProductSpec(
                ProductKettle,
                "Su Isıtıcısı",
                SectorType.HomeAppliances,
                requiresRnd: false,
                new[]
                {
                    new RecipeIngredient(PartElectronic, 1),
                    new RecipeIngredient(PartMechanical, 2)
                },
                referenceSellPrice: 100,
                shippingCostPerUnit: 6,
                volumePerUnit: 1));

            cat.RegisterProduct(new ProductSpec(
                ProductTable,
                "Masa",
                SectorType.Furniture,
                requiresRnd: false,
                new[]
                {
                    new RecipeIngredient(PartWoodPanel, 2),
                    new RecipeIngredient(PartFastenerSet, 4)
                },
                referenceSellPrice: 200,
                shippingCostPerUnit: 12,
                volumePerUnit: 2));

            // Kettle Machines (Economic / Standard / Advanced)
            cat.RegisterMachine(new MachineSpec("mach_kettle_eco", "Ekonomik Su Isıtıcısı Makinesi", ProductKettle, MachineTier.Economic, 18_000, 3, 32, 60, 0.04f));
            cat.RegisterMachine(new MachineSpec("mach_kettle_std", "Standart Su Isıtıcısı Makinesi", ProductKettle, MachineTier.Standard, 30_000, 2, 40, 75, 0.02f));
            cat.RegisterMachine(new MachineSpec("mach_kettle_adv", "Gelişmiş Su Isıtıcısı Makinesi", ProductKettle, MachineTier.Advanced, 48_000, 1, 52, 90, 0.01f));

            // Table Machines (Economic / Standard / Advanced)
            cat.RegisterMachine(new MachineSpec("mach_table_eco", "Ekonomik Masa Makinesi", ProductTable, MachineTier.Economic, 18_000, 3, 16, 60, 0.04f));
            cat.RegisterMachine(new MachineSpec("mach_table_std", "Standart Masa Makinesi", ProductTable, MachineTier.Standard, 30_000, 2, 20, 75, 0.02f));
            cat.RegisterMachine(new MachineSpec("mach_table_adv", "Gelişmiş Masa Makinesi", ProductTable, MachineTier.Advanced, 48_000, 1, 26, 90, 0.01f));

            return cat;
        }
    }
}
