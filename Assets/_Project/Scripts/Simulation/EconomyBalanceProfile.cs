using UnityEngine;

namespace FactoryTycoon.Simulation
{
    /// <summary>
    /// Designer-editable ScriptableObject holding all economy, production, tax, and warehouse balance knobs.
    /// Duplicate this asset in Assets/_Project/Data/Economy/ to create difficulty presets (e.g. Hard, Sandbox).
    /// Read-only at runtime via ToConfig().
    /// </summary>
    [CreateAssetMenu(fileName = "EconomyBalance_Default", menuName = "Factory Tycoon/Data/Economy Balance Profile")]
    public sealed class EconomyBalanceProfile : ScriptableObject
    {
        [Header("Starting Capital & Onboarding")]
        [SerializeField, Min(0)] private int _startingCash = 150_000;
        [SerializeField, Min(0)] private int _recommendedMachineReserve = 15_000;
        [SerializeField, Min(1)] private int _starterKettleInquiryQty = 140;
        [SerializeField, Min(1)] private int _starterTableInquiryQty = 70;
        [SerializeField, Min(1)] private int _starterInquiryDeadlineDays = 7;
        [SerializeField, Range(1, 100)] private int _starterInquiryMinQuality = 65;
        [SerializeField, Min(1)] private int _starterInquiryPatience = 4;

        [Header("Warehouses & Logistics")]
        [SerializeField, Min(10)] private int _rawWarehouseBaseCapacity = 1_200;
        [SerializeField, Min(10)] private int _shippingWarehouseBaseCapacity = 600;
        [SerializeField, Min(10)] private int _deliveryVehicleCapacity = 200;

        [Header("Product Quality Formula Weights")]
        [SerializeField, Range(0f, 1f)] private float _partQualityWeight = 0.40f;
        [SerializeField, Range(0f, 1f)] private float _operatorQualityWeight = 0.30f;
        [SerializeField, Range(0f, 1f)] private float _machineQualityWeight = 0.30f;

        [Header("Shift & Electricity")]
        [SerializeField, Range(1, 24)] private int _shiftHoursPerDay = 10;
        [SerializeField, Min(0)] private int _hourlyElectricityPerOperatorSlot = 1;

        [Header("Period Expenses & Tax")]
        [SerializeField, Min(0)] private int _defaultStarterPayroll = 11_200;
        [SerializeField, Min(0)] private int _baseOtherFixedExpenses = 1_800;
        [SerializeField, Range(0f, 0.5f)] private float _baseGameTaxRate = 0.10f;
        [SerializeField, Range(0f, 0.9f)] private float _maxTaxIncentiveDiscount = 0.50f;

        [Header("Negotiation & Market")]
        [SerializeField, Range(0f, 0.5f)] private float _maxSalesSkillPriceStretch = 0.08f;
        [SerializeField, Range(1.05f, 2.5f)] private float _excessiveOfferRatio = 1.25f;
        [SerializeField, Range(0f, 0.5f)] private float _seasonalDemandSwing = 0.15f;

        public void ConfigureFromConfig(EconomyBalanceConfig cfg)
        {
            if (cfg == null) return;
            _startingCash = cfg.StartingCash;
            _recommendedMachineReserve = cfg.RecommendedMachineReserve;
            _starterKettleInquiryQty = cfg.StarterKettleInquiryQty;
            _starterTableInquiryQty = cfg.StarterTableInquiryQty;
            _starterInquiryDeadlineDays = cfg.StarterInquiryDeadlineDays;
            _starterInquiryMinQuality = cfg.StarterInquiryMinQuality;
            _starterInquiryPatience = cfg.StarterInquiryPatience;
            _rawWarehouseBaseCapacity = cfg.RawWarehouseBaseCapacity;
            _shippingWarehouseBaseCapacity = cfg.ShippingWarehouseBaseCapacity;
            _deliveryVehicleCapacity = cfg.DeliveryVehicleCapacity;
            _partQualityWeight = (float)cfg.PartQualityWeight;
            _operatorQualityWeight = (float)cfg.OperatorQualityWeight;
            _machineQualityWeight = (float)cfg.MachineQualityWeight;
            _shiftHoursPerDay = cfg.ShiftHoursPerDay;
            _hourlyElectricityPerOperatorSlot = cfg.HourlyElectricityPerOperatorSlot;
            _defaultStarterPayroll = cfg.DefaultStarterPayroll;
            _baseOtherFixedExpenses = cfg.BaseOtherFixedExpenses;
            _baseGameTaxRate = (float)cfg.BaseGameTaxRate;
            _maxTaxIncentiveDiscount = (float)cfg.MaxTaxIncentiveDiscount;
            _maxSalesSkillPriceStretch = (float)cfg.MaxSalesSkillPriceStretch;
            _excessiveOfferRatio = (float)cfg.ExcessiveOfferRatio;
            _seasonalDemandSwing = (float)cfg.SeasonalDemandSwing;
        }

        public EconomyBalanceConfig ToConfig()
        {
            return new EconomyBalanceConfig
            {
                StartingCash = _startingCash,
                RecommendedMachineReserve = _recommendedMachineReserve,
                StarterKettleInquiryQty = _starterKettleInquiryQty,
                StarterTableInquiryQty = _starterTableInquiryQty,
                StarterInquiryDeadlineDays = _starterInquiryDeadlineDays,
                StarterInquiryMinQuality = _starterInquiryMinQuality,
                StarterInquiryPatience = _starterInquiryPatience,
                RawWarehouseBaseCapacity = _rawWarehouseBaseCapacity,
                ShippingWarehouseBaseCapacity = _shippingWarehouseBaseCapacity,
                DeliveryVehicleCapacity = _deliveryVehicleCapacity,
                PartQualityWeight = _partQualityWeight,
                OperatorQualityWeight = _operatorQualityWeight,
                MachineQualityWeight = _machineQualityWeight,
                ShiftHoursPerDay = _shiftHoursPerDay,
                HourlyElectricityPerOperatorSlot = _hourlyElectricityPerOperatorSlot,
                DefaultStarterPayroll = _defaultStarterPayroll,
                BaseOtherFixedExpenses = _baseOtherFixedExpenses,
                BaseGameTaxRate = _baseGameTaxRate,
                MaxTaxIncentiveDiscount = _maxTaxIncentiveDiscount,
                MaxSalesSkillPriceStretch = _maxSalesSkillPriceStretch,
                ExcessiveOfferRatio = _excessiveOfferRatio,
                SeasonalDemandSwing = _seasonalDemandSwing
            };
        }
    }
}
