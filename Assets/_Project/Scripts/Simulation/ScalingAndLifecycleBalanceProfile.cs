using UnityEngine;

namespace FactoryTycoon.Simulation
{
    /// <summary>
    /// Data-driven ScriptableObject profile for Phase 4 scaling, bank loans, prestige,
    /// building upgrades, multi-factory distance, retail store, and automation thresholds.
    /// Never mutated at runtime; produces a clean ScalingAndLifecycleBalanceConfig copy.
    /// </summary>
    [CreateAssetMenu(fileName = "ScalingBalance_Default", menuName = "Factory Tycoon/Data/Scaling & Lifecycle Balance Profile")]
    public sealed class ScalingAndLifecycleBalanceProfile : ScriptableObject
    {
        [Header("Profile Identity")]
        [SerializeField] private string _profileId = "default";
        [SerializeField] private string _displayName = "Standart Ölçekleme (Docs v0.4)";

        [Header("Bank Loans (Single Active)")]
        [SerializeField, Min(1000)] private int _smallLoanPrincipal = 10_000;
        [SerializeField, Min(1)] private int _smallLoanTermPeriods = 6;
        [SerializeField, Min(1000)] private int _smallLoanTotalRepayment = 11_000;

        [SerializeField, Min(1000)] private int _mediumLoanPrincipal = 30_000;
        [SerializeField, Min(1)] private int _mediumLoanTermPeriods = 12;
        [SerializeField, Min(1000)] private int _mediumLoanTotalRepayment = 34_500;
        [SerializeField, Min(0)] private int _mediumLoanMinCompanyValue = 75_000;

        [SerializeField, Min(1000)] private int _largeLoanPrincipal = 100_000;
        [SerializeField, Min(1)] private int _largeLoanTermPeriods = 24;
        [SerializeField, Min(1000)] private int _largeLoanTotalRepayment = 120_000;
        [SerializeField, Min(0)] private int _largeLoanMinCompanyValue = 250_000;
        [SerializeField, Min(0)] private int _largeLoanMinClosedLoans = 1;

        [Header("Production Building Upgrades (Lv 1-5)")]
        [SerializeField, Range(2, 10)] private int _maxProductionBuildingLevel = 5;
        [SerializeField, Min(1)] private int _upgradeDurationDays = 3;
        [SerializeField] private int[] _levelMachineSlots = { 2, 4, 6, 8, 10 };
        [SerializeField] private int[] _levelUpgradeCosts = { 38_000, 30_000, 45_000, 65_000, 90_000 };

        [Header("Prestige Weights")]
        [SerializeField, Range(0f, 1f)] private float _weightOnTimeDelivery = 0.30f;
        [SerializeField, Range(0f, 1f)] private float _weightQuality = 0.25f;
        [SerializeField, Range(0f, 1f)] private float _weightCustomerSatisfaction = 0.20f;
        [SerializeField, Range(0f, 1f)] private float _weightFinancialStability = 0.10f;
        [SerializeField, Range(0f, 1f)] private float _weightEmployeeHappiness = 0.10f;
        [SerializeField, Range(0f, 1f)] private float _weightInfrastructure = 0.05f;

        [Header("Investment Unlocks & Automation")]
        [SerializeField, Range(0, 100)] private int _unlockRndMinPrestige = 70;
        [SerializeField, Min(0)] private int _unlockRndMinCash = 200_000;
        [SerializeField, Range(0, 100)] private int _unlockSecondFactoryMinPrestige = 35;
        [SerializeField, Min(1)] private int _unlockSecondFactoryMinDeliveries = 10;
        [SerializeField, Min(5000)] private int _secondFactoryBaseLandCost = 45_000;
        [SerializeField, Min(10)] private int _automationPermanentStaffThreshold = 201;

        [Header("Multi-Factory & Retail Store")]
        [SerializeField, Range(0f, 0.5f)] private float _distanceShippingCostFactorPer10Km = 0.08f;
        [SerializeField, Range(0f, 0.3f)] private float _distanceLandDiscountPer10Km = 0.05f;
        [SerializeField, Range(0f, 0.6f)] private float _maxDistanceLandDiscount = 0.35f;
        [SerializeField, Min(1000)] private int _retailStoreBuildCost = 17_000;
        [SerializeField, Min(1)] private int _retailStoreDailyBaseDemandUnits = 12;
        [SerializeField, Range(1f, 2f)] private float _retailStorePriceMarkup = 1.12f;
        [SerializeField, Min(1000)] private int _defaultFactoryAutomationSpendCap = 25_000;

        [Header("Company Valuation Resale Factors")]
        [SerializeField, Range(0.1f, 1f)] private float _buildingResaleFactor = 0.65f;
        [SerializeField, Range(0.1f, 1f)] private float _machineResaleFactor = 0.60f;

        [Header("Optional Facility Building Bonuses")]
        [SerializeField, Range(0, 15)] private int _cafeteriaBuildingMoraleBonus = 4;
        [SerializeField, Range(0, 20)] private int _housingBuildingMoraleBonus = 6;
        [SerializeField, Range(0f, 0.8f)] private float _vehicleGarageShippingDiscount = 0.35f;
        [SerializeField, Range(0f, 1f)] private float _securityPostTheftMitigation = 0.65f;

        public string ProfileId => _profileId;
        public string DisplayName => _displayName;

        public ScalingAndLifecycleBalanceConfig ToConfig()
        {
            return new ScalingAndLifecycleBalanceConfig
            {
                SmallLoanPrincipal = _smallLoanPrincipal,
                SmallLoanTermPeriods = _smallLoanTermPeriods,
                SmallLoanTotalRepayment = _smallLoanTotalRepayment,
                MediumLoanPrincipal = _mediumLoanPrincipal,
                MediumLoanTermPeriods = _mediumLoanTermPeriods,
                MediumLoanTotalRepayment = _mediumLoanTotalRepayment,
                MediumLoanMinCompanyValue = _mediumLoanMinCompanyValue,
                LargeLoanPrincipal = _largeLoanPrincipal,
                LargeLoanTermPeriods = _largeLoanTermPeriods,
                LargeLoanTotalRepayment = _largeLoanTotalRepayment,
                LargeLoanMinCompanyValue = _largeLoanMinCompanyValue,
                LargeLoanMinClosedLoans = _largeLoanMinClosedLoans,
                MaxProductionBuildingLevel = _maxProductionBuildingLevel,
                UpgradeDurationDays = _upgradeDurationDays,
                LevelMachineSlots = (int[])_levelMachineSlots.Clone(),
                LevelUpgradeCosts = (int[])_levelUpgradeCosts.Clone(),
                WeightOnTimeDelivery = _weightOnTimeDelivery,
                WeightQuality = _weightQuality,
                WeightCustomerSatisfaction = _weightCustomerSatisfaction,
                WeightFinancialStability = _weightFinancialStability,
                WeightEmployeeHappiness = _weightEmployeeHappiness,
                WeightInfrastructure = _weightInfrastructure,
                UnlockRndMinPrestige = _unlockRndMinPrestige > 0 ? _unlockRndMinPrestige : 70,
                UnlockRndMinCash = _unlockRndMinCash > 0 ? _unlockRndMinCash : 200_000,
                UnlockSecondFactoryMinPrestige = _unlockSecondFactoryMinPrestige,
                UnlockSecondFactoryMinDeliveries = _unlockSecondFactoryMinDeliveries,
                SecondFactoryBaseLandCost = _secondFactoryBaseLandCost,
                AutomationPermanentStaffThreshold = _automationPermanentStaffThreshold,
                DistanceShippingCostFactorPer10Km = _distanceShippingCostFactorPer10Km,
                DistanceLandDiscountPer10Km = _distanceLandDiscountPer10Km,
                MaxDistanceLandDiscount = _maxDistanceLandDiscount,
                RetailStoreBuildCost = _retailStoreBuildCost,
                RetailStoreDailyBaseDemandUnits = _retailStoreDailyBaseDemandUnits,
                RetailStorePriceMarkup = _retailStorePriceMarkup,
                DefaultFactoryAutomationSpendCap = _defaultFactoryAutomationSpendCap,
                BuildingResaleFactor = _buildingResaleFactor,
                MachineResaleFactor = _machineResaleFactor,
                CafeteriaBuildingMoraleBonus = _cafeteriaBuildingMoraleBonus,
                HousingBuildingMoraleBonus = _housingBuildingMoraleBonus,
                VehicleGarageShippingDiscount = _vehicleGarageShippingDiscount,
                SecurityPostTheftMitigation = _securityPostTheftMitigation
            };
        }
    }
}
