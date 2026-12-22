using System;

namespace FactoryTycoon.Simulation
{
    /// <summary>
    /// Pure-C# data-driven balance configuration for HR, morale, severance, retirement,
    /// annual inflation, raises, services, and R&D/Product Research.
    /// Built from HrAndResearchBalanceProfile (ScriptableObject) for easy tuning & difficulty presets.
    /// </summary>
    [Serializable]
    public sealed class HrAndResearchBalanceConfig
    {
        // Resignation & 5-year severance guard
        public int ResignationProtectionYears = 5;
        public int ResignationHappinessThreshold = 20;
        public int ResignationLoyaltyThreshold = 30;
        public int ResignationConsecutiveDays = 14;
        public double WeeklyResignationChance = 0.10;

        // Retirement
        public int MinHireAge = 18;
        public int RetirementNoticeAge = 60;
        public int RetirementOneYearWarningAge = 64;
        public int MandatoryRetirementAge = 65;

        // Operator title active-hour thresholds
        public int TitleOperatorHours = 200;
        public int TitleSeniorOperatorHours = 1_000;
        public int TitleForemanHours = 2_500;
        public int TitleProductionChiefHours = 5_000;

        // Annual inflation & raises (probabilities for 1%, 2%, 3%, 4%, 5%)
        public int[] InflationWeightsPercent = { 10, 30, 35, 20, 5 };
        public double MaxAnnualRaisePercent = 5.0;

        // Department capacities per staff member
        public int HrCapacityPerStaff = 50;
        public int AccountingCapacityPerStaff = 60;
        public int PurchasingWeeklyOpsPerStaff = 8;
        public int SalesWeeklyContractsPerStaff = 5;
        public int WarehouseDailyVolumePerStaff = 180;

        // Business services (period costs & morale impact)
        public int FoodTruckPeriodCostPerStaff = 40;
        public int CafeteriaPeriodCostPerStaff = 110;
        public int CleaningServicePeriodCost = 600;
        public int OshaServicePeriodCost = 500;
        public int StaffTrainingPeriodCost = 900;
        public int DisasterInsurancePeriodCost = 750;

        // Research defaults (Balance.md: first R&D 4 weeks, $2,000 project cost)
        public int DefaultRndDurationDays = 28;
        public int DefaultRndProjectCost = 2_000;
        public int DefaultProductUpgradeDurationDays = 21;
        public int DefaultProductUpgradeCost = 2_500;
        public int MaxProductLevel = 5;

        public static HrAndResearchBalanceConfig CreateDefault() => new HrAndResearchBalanceConfig();

        public static double GetEfficiencyMultiplierForHappiness(int happiness)
        {
            if (happiness >= 90) return 1.10;
            if (happiness >= 75) return 1.05;
            if (happiness >= 60) return 1.00;
            if (happiness >= 40) return 0.95;
            if (happiness >= 20) return 0.90;
            return 0.85;
        }
    }
}
