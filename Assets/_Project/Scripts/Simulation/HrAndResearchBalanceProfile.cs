using UnityEngine;

namespace FactoryTycoon.Simulation
{
    /// <summary>
    /// Designer-editable ScriptableObject for all Phase 3 HR, morale, severance, retirement,
    /// annual inflation, raise cap, business services, and R&D/ÜR-GE balance values.
    /// </summary>
    [CreateAssetMenu(fileName = "HrBalance_Default", menuName = "Factory Tycoon/Data/HR & Research Balance Profile")]
    public sealed class HrAndResearchBalanceProfile : ScriptableObject
    {
        [Header("Resignation & 5-Year Severance Guard")]
        [SerializeField, Min(1)] private int _resignationProtectionYears = 5;
        [SerializeField, Range(0, 100)] private int _resignationHappinessThreshold = 20;
        [SerializeField, Range(0, 100)] private int _resignationLoyaltyThreshold = 30;
        [SerializeField, Min(1)] private int _resignationConsecutiveDays = 14;
        [SerializeField, Range(0f, 1f)] private float _weeklyResignationChance = 0.10f;

        [Header("Retirement")]
        [SerializeField, Min(16)] private int _minHireAge = 18;
        [SerializeField, Min(50)] private int _retirementNoticeAge = 60;
        [SerializeField, Min(55)] private int _retirementOneYearWarningAge = 64;
        [SerializeField, Min(55)] private int _mandatoryRetirementAge = 65;

        [Header("Annual Inflation & Raise Cap")]
        [SerializeField] private int[] _inflationWeightsPercent = { 10, 30, 35, 20, 5 };
        [SerializeField, Range(1f, 20f)] private float _maxAnnualRaisePercent = 5f;

        [Header("Department Capacities (Per Staff)")]
        [SerializeField, Min(1)] private int _hrCapacityPerStaff = 50;
        [SerializeField, Min(1)] private int _accountingCapacityPerStaff = 60;
        [SerializeField, Min(1)] private int _purchasingWeeklyOpsPerStaff = 8;
        [SerializeField, Min(1)] private int _salesWeeklyContractsPerStaff = 5;
        [SerializeField, Min(10)] private int _warehouseDailyVolumePerStaff = 180;

        [Header("Business Services (Per 28-Day Period)")]
        [SerializeField, Min(0)] private int _foodTruckPeriodCostPerStaff = 40;
        [SerializeField, Min(0)] private int _cafeteriaPeriodCostPerStaff = 110;
        [SerializeField, Min(0)] private int _cleaningServicePeriodCost = 600;
        [SerializeField, Min(0)] private int _oshaServicePeriodCost = 500;
        [SerializeField, Min(0)] private int _staffTrainingPeriodCost = 900;
        [SerializeField, Min(0)] private int _disasterInsurancePeriodCost = 750;

        [Header("AR-GE & ÜR-GE Defaults")]
        [SerializeField, Min(1)] private int _defaultRndDurationDays = 28;
        [SerializeField, Min(0)] private int _defaultRndProjectCost = 2_000;
        [SerializeField, Min(1)] private int _defaultProductUpgradeDurationDays = 21;
        [SerializeField, Min(0)] private int _defaultProductUpgradeCost = 2_500;
        [SerializeField, Range(2, 10)] private int _maxProductLevel = 5;

        public HrAndResearchBalanceConfig ToConfig()
        {
            return new HrAndResearchBalanceConfig
            {
                ResignationProtectionYears = _resignationProtectionYears,
                ResignationHappinessThreshold = _resignationHappinessThreshold,
                ResignationLoyaltyThreshold = _resignationLoyaltyThreshold,
                ResignationConsecutiveDays = _resignationConsecutiveDays,
                WeeklyResignationChance = _weeklyResignationChance,
                MinHireAge = _minHireAge,
                RetirementNoticeAge = _retirementNoticeAge,
                RetirementOneYearWarningAge = _retirementOneYearWarningAge,
                MandatoryRetirementAge = _mandatoryRetirementAge,
                InflationWeightsPercent = _inflationWeightsPercent != null && _inflationWeightsPercent.Length == 5
                    ? (int[])_inflationWeightsPercent.Clone()
                    : new[] { 10, 30, 35, 20, 5 },
                MaxAnnualRaisePercent = _maxAnnualRaisePercent,
                HrCapacityPerStaff = _hrCapacityPerStaff,
                AccountingCapacityPerStaff = _accountingCapacityPerStaff,
                PurchasingWeeklyOpsPerStaff = _purchasingWeeklyOpsPerStaff,
                SalesWeeklyContractsPerStaff = _salesWeeklyContractsPerStaff,
                WarehouseDailyVolumePerStaff = _warehouseDailyVolumePerStaff,
                FoodTruckPeriodCostPerStaff = _foodTruckPeriodCostPerStaff,
                CafeteriaPeriodCostPerStaff = _cafeteriaPeriodCostPerStaff,
                CleaningServicePeriodCost = _cleaningServicePeriodCost,
                OshaServicePeriodCost = _oshaServicePeriodCost,
                StaffTrainingPeriodCost = _staffTrainingPeriodCost,
                DisasterInsurancePeriodCost = _disasterInsurancePeriodCost,
                DefaultRndDurationDays = _defaultRndDurationDays,
                DefaultRndProjectCost = _defaultRndProjectCost,
                DefaultProductUpgradeDurationDays = _defaultProductUpgradeDurationDays,
                DefaultProductUpgradeCost = _defaultProductUpgradeCost,
                MaxProductLevel = _maxProductLevel
            };
        }
    }
}
