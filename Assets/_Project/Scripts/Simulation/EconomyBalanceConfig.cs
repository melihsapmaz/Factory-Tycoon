using System;

namespace FactoryTycoon.Simulation
{
    /// <summary>
    /// Pure-C# immutable/read-only runtime balance configuration built from EconomyBalanceProfile (ScriptableObject).
    /// Allows swapping balance presets or difficulty modes (Easy/Normal/Hard/Sandbox) without changing any C# code.
    /// </summary>
    [Serializable]
    public sealed class EconomyBalanceConfig
    {
        // Starting & Onboarding
        public int StartingCash = 150_000;
        public int RecommendedMachineReserve = 15_000;
        public int StarterKettleInquiryQty = 140;
        public int StarterTableInquiryQty = 70;
        public int StarterInquiryDeadlineDays = 7;
        public int StarterInquiryMinQuality = 65;
        public int StarterInquiryPatience = 4;

        // Warehouses & Logistics
        public int RawWarehouseBaseCapacity = 1_200;
        public int ShippingWarehouseBaseCapacity = 600;
        public int DeliveryVehicleCapacity = 200;

        // Quality Formula Weights (must sum to 1.0)
        public double PartQualityWeight = 0.40;
        public double OperatorQualityWeight = 0.30;
        public double MachineQualityWeight = 0.30;

        // Electricity & Shift
        public int ShiftHoursPerDay = 10;
        public int HourlyElectricityPerOperatorSlot = 1;

        // Period Finance & Tax
        public int DefaultStarterPayroll = 11_200;
        public int BaseOtherFixedExpenses = 1_800;
        public double BaseGameTaxRate = 0.10;
        public double MaxTaxIncentiveDiscount = 0.50;

        // Negotiation & Market
        public double MaxSalesSkillPriceStretch = 0.08;
        public double ExcessiveOfferRatio = 1.25;
        public double SeasonalDemandSwing = 0.15;

        public static EconomyBalanceConfig CreateDefault() => new EconomyBalanceConfig();
    }
}
