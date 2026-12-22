using System;
using UnityEngine;

namespace FactoryTycoon.Simulation
{
    /// <summary>
    /// Pure-C# data-driven configuration for Phase 5 (Strike Mechanic & Rare Unusual Events).
    /// Populated by EventsAndStrikeBalanceProfile ScriptableObject.
    /// Rules per Docs/GDD.md Sections 8.4 & 9.5 and Docs/Balance.md Section 7.2.
    /// </summary>
    [Serializable]
    public sealed class EventsAndStrikeBalanceConfig
    {
        [Header("Global Event Protection Windows")]
        public int InitialGracePeriodDays = 28;       // First 4 weeks: 0 random negative events & 0 strikes
        public int MinDaysBetweenRandomEvents = 14;   // Minimum 14-day cooldown between any two random events
        public double DailyRandomEventBaseChance = 0.045;

        [Header("Unusual Event Base Costs & Mitigations")]
        public int MachineBreakdownRepairCost = 2_500;
        public int WorkplaceAccidentCost = 3_500;
        public int WorkplaceAccidentHappinessDelta = -6;
        public double OshaAccidentMitigationFactor = 0.65;
        public int PowerOutageGeneratorFuelCost = 1_800;
        public int TheftBaseLoss = 3_000;
        public int SecurityPreventionMinInstinct = 55;
        public int NaturalDisasterBaseDamage = 9_000;
        public double InsuranceCoverageRate = 0.80;

        [Header("Factory-Wide Strike Mechanic")]
        public int StrikeTriggerHappinessThreshold = 25;
        public int StrikeTriggerConsecutiveLowDays = 3;
        public int StrikeNaturalEndHappinessThreshold = 45;
        public int StrikeDeadlineDays = 14;
        public double StrikeDemandRaisePercent = 4.0;
        public int StrikeAcceptHappinessBoost = 12;
        public int StrikeFulfillHappinessBoost = 8;
        public int StrikeRejectHappinessPenalty = -8;
        public int StrikeBreachHappinessPenalty = -15;
        public int StrikePostResolutionCooldownDays = 21;

        public static EventsAndStrikeBalanceConfig CreateDefault() => new EventsAndStrikeBalanceConfig();
    }
}
