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
        public const string ProductIron = "prod_iron";
        public const string ProductFan = "prod_fan";
        public const string ProductHairDryer = "prod_hairdryer";
        public const string ProductVacuum = "prod_vacuum";
        public const string ProductMicrowave = "prod_microwave";
        public const string ProductCooktop = "prod_cooktop";
        public const string ProductOven = "prod_oven";
        public const string ProductDishwasher = "prod_dishwasher";
        public const string ProductWasher = "prod_washer";
        public const string ProductDryer = "prod_dryer";
        public const string ProductFreezer = "prod_freezer";
        public const string ProductFridge = "prod_fridge";
        public const string ProductAc = "prod_ac";

        public const string ProductTable = "prod_table";
        public const string ProductChair = "prod_chair";
        public const string ProductBookshelf = "prod_bookshelf";
        public const string ProductWardrobe = "prod_wardrobe";
        public const string ProductBed = "prod_bed";
        public const string ProductSofa = "prod_sofa";

        private readonly Dictionary<string, PartSpec> _parts = new Dictionary<string, PartSpec>();
        private readonly Dictionary<string, ProductSpec> _products = new Dictionary<string, ProductSpec>();
        private readonly Dictionary<string, MachineSpec> _machines = new Dictionary<string, MachineSpec>();

        public IReadOnlyDictionary<string, PartSpec> Parts => _parts;
        public IReadOnlyDictionary<string, ProductSpec> Products => _products;
        public IReadOnlyDictionary<string, MachineSpec> Machines => _machines;

        public void RegisterPart(PartSpec part) => _parts[part.Id] = part;
        public void RegisterProduct(ProductSpec product) => _products[product.Id] = product;
        public void RegisterMachine(MachineSpec machine) => _machines[machine.Id] = machine;

        public List<ProductSpec> GetProductsBySector(SectorType sector)
        {
            var list = new List<ProductSpec>();
            foreach (var prod in _products.Values)
            {
                if (prod.Sector == sector) list.Add(prod);
            }
            return list;
        }

        public MachineSpec FindMachineSpec(string productId, MachineTier tier)
        {
            if (string.IsNullOrEmpty(productId)) return null;
            foreach (var m in _machines.Values)
            {
                if (m.ProductId == productId && m.Tier == tier) return m;
            }
            return null;
        }

        public static SimulationCatalog CreateDefaultStarterCatalog()
        {
            var cat = new SimulationCatalog();

            // Parts (Balance.md Section 4.2)
            cat.RegisterPart(new PartSpec(PartElectronic, "Elektronik Parça", 24, 1, 75));
            cat.RegisterPart(new PartSpec(PartMechanical, "Mekanik Parça", 12, 1, 75));
            cat.RegisterPart(new PartSpec(PartWoodPanel, "Ahşap Panel", 32, 1, 75));
            cat.RegisterPart(new PartSpec(PartFastenerSet, "Bağlantı Seti", 8, 1, 75));

            // ==================== HOME APPLIANCES (14 PRODUCTS per GDD v0.4) ====================
            // Pre-R&D (2): Kettle (exact Balance.md) & Iron
            RegisterProductWithTiers(cat, ProductKettle, "Su Isıtıcısı", SectorType.HomeAppliances, false,
                new[] { new RecipeIngredient(PartElectronic, 1), new RecipeIngredient(PartMechanical, 2) },
                refPrice: 100, shipping: 6, vol: 1,
                machPrefix: "mach_kettle", ecoCost: 18_000, stdCost: 30_000, advCost: 48_000,
                ecoOut: 32, stdOut: 40, advOut: 52);

            RegisterProductWithTiers(cat, ProductIron, "Ütü", SectorType.HomeAppliances, false,
                new[] { new RecipeIngredient(PartElectronic, 1), new RecipeIngredient(PartMechanical, 3) },
                refPrice: 118, shipping: 6, vol: 1,
                machPrefix: "mach_iron", ecoCost: 20_000, stdCost: 33_000, advCost: 52_000,
                ecoOut: 28, stdOut: 36, advOut: 46);

            // R&D Unlockables (12)
            RegisterProductWithTiers(cat, ProductFan, "Vantilatör", SectorType.HomeAppliances, true,
                new[] { new RecipeIngredient(PartElectronic, 2), new RecipeIngredient(PartMechanical, 2) },
                refPrice: 145, shipping: 8, vol: 1,
                machPrefix: "mach_fan", ecoCost: 22_000, stdCost: 36_000, advCost: 56_000,
                ecoOut: 26, stdOut: 34, advOut: 44);

            RegisterProductWithTiers(cat, ProductHairDryer, "Saç Kurutma Makinesi", SectorType.HomeAppliances, true,
                new[] { new RecipeIngredient(PartElectronic, 2), new RecipeIngredient(PartMechanical, 2) },
                refPrice: 152, shipping: 7, vol: 1,
                machPrefix: "mach_hairdryer", ecoCost: 22_000, stdCost: 36_000, advCost: 56_000,
                ecoOut: 26, stdOut: 34, advOut: 44);

            RegisterProductWithTiers(cat, ProductVacuum, "Elektrikli Süpürge", SectorType.HomeAppliances, true,
                new[] { new RecipeIngredient(PartElectronic, 2), new RecipeIngredient(PartMechanical, 4) },
                refPrice: 205, shipping: 11, vol: 2,
                machPrefix: "mach_vacuum", ecoCost: 26_000, stdCost: 42_000, advCost: 64_000,
                ecoOut: 20, stdOut: 26, advOut: 34);

            RegisterProductWithTiers(cat, ProductMicrowave, "Mikrodalga Fırın", SectorType.HomeAppliances, true,
                new[] { new RecipeIngredient(PartElectronic, 3), new RecipeIngredient(PartMechanical, 3) },
                refPrice: 235, shipping: 12, vol: 2,
                machPrefix: "mach_microwave", ecoCost: 28_000, stdCost: 45_000, advCost: 68_000,
                ecoOut: 18, stdOut: 24, advOut: 32);

            RegisterProductWithTiers(cat, ProductCooktop, "Ocak", SectorType.HomeAppliances, true,
                new[] { new RecipeIngredient(PartElectronic, 2), new RecipeIngredient(PartMechanical, 5) },
                refPrice: 245, shipping: 13, vol: 2,
                machPrefix: "mach_cooktop", ecoCost: 28_000, stdCost: 45_000, advCost: 70_000,
                ecoOut: 18, stdOut: 23, advOut: 30);

            RegisterProductWithTiers(cat, ProductOven, "Fırın", SectorType.HomeAppliances, true,
                new[] { new RecipeIngredient(PartElectronic, 3), new RecipeIngredient(PartMechanical, 5) },
                refPrice: 295, shipping: 15, vol: 2,
                machPrefix: "mach_oven", ecoCost: 32_000, stdCost: 50_000, advCost: 76_000,
                ecoOut: 15, stdOut: 20, advOut: 26);

            RegisterProductWithTiers(cat, ProductDishwasher, "Bulaşık Makinesi", SectorType.HomeAppliances, true,
                new[] { new RecipeIngredient(PartElectronic, 4), new RecipeIngredient(PartMechanical, 5) },
                refPrice: 355, shipping: 18, vol: 3,
                machPrefix: "mach_dishwasher", ecoCost: 36_000, stdCost: 56_000, advCost: 84_000,
                ecoOut: 13, stdOut: 17, advOut: 22);

            RegisterProductWithTiers(cat, ProductWasher, "Çamaşır Makinesi", SectorType.HomeAppliances, true,
                new[] { new RecipeIngredient(PartElectronic, 4), new RecipeIngredient(PartMechanical, 6) },
                refPrice: 380, shipping: 19, vol: 3,
                machPrefix: "mach_washer", ecoCost: 38_000, stdCost: 60_000, advCost: 90_000,
                ecoOut: 12, stdOut: 16, advOut: 21);

            RegisterProductWithTiers(cat, ProductDryer, "Kurutma Makinesi", SectorType.HomeAppliances, true,
                new[] { new RecipeIngredient(PartElectronic, 4), new RecipeIngredient(PartMechanical, 6) },
                refPrice: 395, shipping: 19, vol: 3,
                machPrefix: "mach_dryer", ecoCost: 38_000, stdCost: 60_000, advCost: 92_000,
                ecoOut: 12, stdOut: 16, advOut: 21);

            RegisterProductWithTiers(cat, ProductFreezer, "Derin Dondurucu", SectorType.HomeAppliances, true,
                new[] { new RecipeIngredient(PartElectronic, 5), new RecipeIngredient(PartMechanical, 6) },
                refPrice: 430, shipping: 21, vol: 3,
                machPrefix: "mach_freezer", ecoCost: 42_000, stdCost: 66_000, advCost: 98_000,
                ecoOut: 11, stdOut: 14, advOut: 19);

            RegisterProductWithTiers(cat, ProductFridge, "Buzdolabı", SectorType.HomeAppliances, true,
                new[] { new RecipeIngredient(PartElectronic, 5), new RecipeIngredient(PartMechanical, 7) },
                refPrice: 475, shipping: 24, vol: 4,
                machPrefix: "mach_fridge", ecoCost: 46_000, stdCost: 72_000, advCost: 108_000,
                ecoOut: 10, stdOut: 13, advOut: 18);

            RegisterProductWithTiers(cat, ProductAc, "Klima", SectorType.HomeAppliances, true,
                new[] { new RecipeIngredient(PartElectronic, 6), new RecipeIngredient(PartMechanical, 6) },
                refPrice: 520, shipping: 22, vol: 3,
                machPrefix: "mach_ac", ecoCost: 50_000, stdCost: 78_000, advCost: 116_000,
                ecoOut: 10, stdOut: 13, advOut: 17);

            // ==================== FURNITURE & DECOR (6 FAMILIES per GDD v0.4) ====================
            // Pre-R&D (2): Table (exact Balance.md) & Chair
            RegisterProductWithTiers(cat, ProductTable, "Masa", SectorType.Furniture, false,
                new[] { new RecipeIngredient(PartWoodPanel, 2), new RecipeIngredient(PartFastenerSet, 4) },
                refPrice: 200, shipping: 12, vol: 2,
                machPrefix: "mach_table", ecoCost: 18_000, stdCost: 30_000, advCost: 48_000,
                ecoOut: 16, stdOut: 20, advOut: 26);

            RegisterProductWithTiers(cat, ProductChair, "Sandalye", SectorType.Furniture, false,
                new[] { new RecipeIngredient(PartWoodPanel, 1), new RecipeIngredient(PartFastenerSet, 3) },
                refPrice: 120, shipping: 7, vol: 1,
                machPrefix: "mach_chair", ecoCost: 18_000, stdCost: 29_000, advCost: 46_000,
                ecoOut: 26, stdOut: 34, advOut: 44);

            // R&D Unlockables (4)
            RegisterProductWithTiers(cat, ProductBookshelf, "Kitaplık", SectorType.Furniture, true,
                new[] { new RecipeIngredient(PartWoodPanel, 3), new RecipeIngredient(PartFastenerSet, 5) },
                refPrice: 270, shipping: 14, vol: 2,
                machPrefix: "mach_bookshelf", ecoCost: 26_000, stdCost: 42_000, advCost: 64_000,
                ecoOut: 14, stdOut: 18, advOut: 24);

            RegisterProductWithTiers(cat, ProductWardrobe, "Dolap", SectorType.Furniture, true,
                new[] { new RecipeIngredient(PartWoodPanel, 4), new RecipeIngredient(PartFastenerSet, 6) },
                refPrice: 365, shipping: 19, vol: 3,
                machPrefix: "mach_wardrobe", ecoCost: 34_000, stdCost: 54_000, advCost: 82_000,
                ecoOut: 11, stdOut: 15, advOut: 20);

            RegisterProductWithTiers(cat, ProductBed, "Yatak", SectorType.Furniture, true,
                new[] { new RecipeIngredient(PartWoodPanel, 5), new RecipeIngredient(PartFastenerSet, 7) },
                refPrice: 435, shipping: 22, vol: 4,
                machPrefix: "mach_bed", ecoCost: 40_000, stdCost: 64_000, advCost: 96_000,
                ecoOut: 10, stdOut: 13, advOut: 17);

            RegisterProductWithTiers(cat, ProductSofa, "Koltuk", SectorType.Furniture, true,
                new[] { new RecipeIngredient(PartWoodPanel, 5), new RecipeIngredient(PartFastenerSet, 9) },
                refPrice: 495, shipping: 24, vol: 4,
                machPrefix: "mach_sofa", ecoCost: 46_000, stdCost: 72_000, advCost: 108_000,
                ecoOut: 9, stdOut: 12, advOut: 16);

            return cat;
        }

        private static void RegisterProductWithTiers(
            SimulationCatalog cat,
            string productId,
            string displayName,
            SectorType sector,
            bool requiresRnd,
            RecipeIngredient[] ingredients,
            int refPrice,
            int shipping,
            int vol,
            string machPrefix,
            int ecoCost,
            int stdCost,
            int advCost,
            int ecoOut,
            int stdOut,
            int advOut)
        {
            cat.RegisterProduct(new ProductSpec(productId, displayName, sector, requiresRnd, ingredients, refPrice, shipping, vol));
            cat.RegisterMachine(new MachineSpec($"{machPrefix}_eco", $"Ekonomik {displayName} Makinesi", productId, MachineTier.Economic, ecoCost, 3, ecoOut, 60, 0.04f));
            cat.RegisterMachine(new MachineSpec($"{machPrefix}_std", $"Standart {displayName} Makinesi", productId, MachineTier.Standard, stdCost, 2, stdOut, 75, 0.02f));
            cat.RegisterMachine(new MachineSpec($"{machPrefix}_adv", $"Gelişmiş {displayName} Makinesi", productId, MachineTier.Advanced, advCost, 1, advOut, 90, 0.01f));
        }
    }
}
