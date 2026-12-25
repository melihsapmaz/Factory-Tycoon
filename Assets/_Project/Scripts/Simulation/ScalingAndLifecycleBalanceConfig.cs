using System;
using FactoryTycoon.Core;
using UnityEngine;

namespace FactoryTycoon.Simulation
{
    public enum LoanPackageTier
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    [Serializable]
    public struct LoanPackageSpec
    {
        public LoanPackageTier Tier;
        public string DisplayName;
        public int Principal;
        public int TermPeriods;
        public int TotalRepayment;
        public int MinCompanyValue;
        public int MinClosedLoans;
    }

    /// <summary>
    /// Pure-C# data-driven configuration for Phase 4 (Scaling & Lifecycle):
    /// Bank loans, Level 1-5 production upgrades, Prestige weights, Investment unlock milestones,
    /// Multi-factory distance & 201+ automation, Factory Retail Store, and Competitor leaderboard.
    /// Populated by ScalingAndLifecycleBalanceProfile ScriptableObject.
    /// </summary>
    [Serializable]
    public sealed class ScalingAndLifecycleBalanceConfig
    {
        [Header("Bank Loans (Single Active)")]
        public int SmallLoanPrincipal = 10_000;
        public int SmallLoanTermPeriods = 6;
        public int SmallLoanTotalRepayment = 11_000;

        public int MediumLoanPrincipal = 30_000;
        public int MediumLoanTermPeriods = 12;
        public int MediumLoanTotalRepayment = 34_500;
        public int MediumLoanMinCompanyValue = 75_000;

        public int LargeLoanPrincipal = 100_000;
        public int LargeLoanTermPeriods = 24;
        public int LargeLoanTotalRepayment = 120_000;
        public int LargeLoanMinCompanyValue = 250_000;
        public int LargeLoanMinClosedLoans = 1;

        [Header("Production Building Level 1-5 Upgrades")]
        public int MaxProductionBuildingLevel = 5;
        public int UpgradeDurationDays = 3;
        public int[] LevelMachineSlots = { 2, 4, 6, 8, 10 };
        public int[] LevelUpgradeCosts = { 38_000, 30_000, 45_000, 65_000, 90_000 };

        [Header("Prestige Weights (Sum = 1.0)")]
        public double WeightOnTimeDelivery = 0.30;
        public double WeightQuality = 0.25;
        public double WeightCustomerSatisfaction = 0.20;
        public double WeightFinancialStability = 0.10;
        public double WeightEmployeeHappiness = 0.10;
        public double WeightInfrastructure = 0.05;

        [Header("Investment Unlock Roadmap Thresholds")]
        public int UnlockRndMinPrestige = 70;
        public int UnlockRndMinCash = 200_000;
        public int UnlockSecondFactoryMinPrestige = 35;
        public int UnlockSecondFactoryMinDeliveries = 10;
        public int SecondFactoryBaseLandCost = 45_000;
        public int AutomationPermanentStaffThreshold = 201;

        [Header("Multi-Factory & Retail Store")]
        public double DistanceShippingCostFactorPer10Km = 0.08;
        public double DistanceLandDiscountPer10Km = 0.05;
        public double MaxDistanceLandDiscount = 0.35;
        public int RetailStoreBuildCost = 17_000;
        public int RetailStoreDailyBaseDemandUnits = 12;
        public double RetailStorePriceMarkup = 1.12;
        public int DefaultFactoryAutomationSpendCap = 25_000;

        [Header("Valuation & Asset Resale")]
        public double BuildingResaleFactor = 0.65;
        public double MachineResaleFactor = 0.60;

        [Header("Optional Facility Building Bonuses")]
        public int CafeteriaBuildingMoraleBonus = 4;
        public int HousingBuildingMoraleBonus = 6;
        public double VehicleGarageShippingDiscount = 0.35;
        public double SecurityPostTheftMitigation = 0.65;

        public static ScalingAndLifecycleBalanceConfig CreateDefault() => new ScalingAndLifecycleBalanceConfig();

        public LoanPackageSpec GetLoanPackage(LoanPackageTier tier)
        {
            return tier switch
            {
                LoanPackageTier.Small => new LoanPackageSpec
                {
                    Tier = LoanPackageTier.Small,
                    DisplayName = Loc.Bi("Küçük Kredi (Kurtarma)", "Small Loan (Rescue)"),
                    Principal = SmallLoanPrincipal,
                    TermPeriods = Math.Max(1, SmallLoanTermPeriods),
                    TotalRepayment = SmallLoanTotalRepayment,
                    MinCompanyValue = 0,
                    MinClosedLoans = 0
                },
                LoanPackageTier.Medium => new LoanPackageSpec
                {
                    Tier = LoanPackageTier.Medium,
                    DisplayName = Loc.Bi("Orta Kredi (Büyüme)", "Medium Loan (Growth)"),
                    Principal = MediumLoanPrincipal,
                    TermPeriods = Math.Max(1, MediumLoanTermPeriods),
                    TotalRepayment = MediumLoanTotalRepayment,
                    MinCompanyValue = MediumLoanMinCompanyValue,
                    MinClosedLoans = 0
                },
                _ => new LoanPackageSpec
                {
                    Tier = LoanPackageTier.Large,
                    DisplayName = Loc.Bi("Büyük Kredi (Yatırım)", "Large Loan (Expansion)"),
                    Principal = LargeLoanPrincipal,
                    TermPeriods = Math.Max(1, LargeLoanTermPeriods),
                    TotalRepayment = LargeLoanTotalRepayment,
                    MinCompanyValue = LargeLoanMinCompanyValue,
                    MinClosedLoans = LargeLoanMinClosedLoans
                }
            };
        }

        public int GetSlotsForLevel(int level)
        {
            int idx = Math.Clamp(level - 1, 0, LevelMachineSlots.Length - 1);
            return LevelMachineSlots[idx];
        }

        public int GetUpgradeCostToLevel(int targetLevel)
        {
            int idx = Math.Clamp(targetLevel - 1, 0, LevelUpgradeCosts.Length - 1);
            return LevelUpgradeCosts[idx];
        }
    }
}
