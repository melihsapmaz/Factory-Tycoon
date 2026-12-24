using UnityEngine;

namespace FactoryTycoon.Simulation
{
    /// <summary>
    /// Data-driven ScriptableObject profile for Phase 5 unusual events and strike mechanic.
    /// Never mutated at runtime; creates a clean EventsAndStrikeBalanceConfig copy.
    /// </summary>
    [CreateAssetMenu(fileName = "EventsBalance_Default", menuName = "Factory Tycoon/Data/Events & Strike Balance Profile")]
    public sealed class EventsAndStrikeBalanceProfile : ScriptableObject
    {
        [Header("Profile Identity")]
        [SerializeField] private string _profileId = "default";
        [SerializeField] private string _displayName = "Standart Olaylar & Grev (Docs v0.4)";

        [Header("Global Event Protection Windows")]
        [SerializeField, Min(0)] private int _initialGracePeriodDays = 28;
        [SerializeField, Min(1)] private int _minDaysBetweenRandomEvents = 14;
        [SerializeField, Range(0f, 0.25f)] private float _dailyRandomEventBaseChance = 0.045f;

        [Header("Unusual Event Base Costs & Mitigations")]
        [SerializeField, Min(0)] private int _machineBreakdownRepairCost = 2_500;
        [SerializeField, Min(0)] private int _workplaceAccidentCost = 3_500;
        [SerializeField, Range(-30, 0)] private int _workplaceAccidentHappinessDelta = -6;
        [SerializeField, Range(0f, 0.95f)] private float _oshaAccidentMitigationFactor = 0.65f;
        [SerializeField, Min(0)] private int _powerOutageGeneratorFuelCost = 1_800;
        [SerializeField, Min(0)] private int _theftBaseLoss = 3_000;
        [SerializeField, Range(1, 100)] private int _securityPreventionMinInstinct = 55;
        [SerializeField, Min(0)] private int _naturalDisasterBaseDamage = 9_000;
        [SerializeField, Range(0f, 0.95f)] private float _insuranceCoverageRate = 0.80f;

        [Header("Factory-Wide Strike Mechanic")]
        [SerializeField, Range(5, 50)] private int _strikeTriggerHappinessThreshold = 25;
        [SerializeField, Min(1)] private int _strikeTriggerConsecutiveLowDays = 3;
        [SerializeField, Range(30, 80)] private int _strikeNaturalEndHappinessThreshold = 45;
        [SerializeField, Min(3)] private int _strikeDeadlineDays = 14;
        [SerializeField, Range(1f, 5f)] private float _strikeDemandRaisePercent = 4.0f;
        [SerializeField, Range(0, 30)] private int _strikeAcceptHappinessBoost = 12;
        [SerializeField, Range(0, 30)] private int _strikeFulfillHappinessBoost = 8;
        [SerializeField, Range(-30, 0)] private int _strikeRejectHappinessPenalty = -8;
        [SerializeField, Range(-40, 0)] private int _strikeBreachHappinessPenalty = -15;
        [SerializeField, Min(1)] private int _strikePostResolutionCooldownDays = 21;

        public string ProfileId => _profileId;
        public string DisplayName => _displayName;

        public void ConfigureFromConfig(string profileId, string displayName, EventsAndStrikeBalanceConfig cfg)
        {
            if (cfg == null) return;
            _profileId = profileId;
            _displayName = displayName;
            _initialGracePeriodDays = cfg.InitialGracePeriodDays;
            _minDaysBetweenRandomEvents = cfg.MinDaysBetweenRandomEvents;
            _dailyRandomEventBaseChance = (float)cfg.DailyRandomEventBaseChance;
            _machineBreakdownRepairCost = cfg.MachineBreakdownRepairCost;
            _workplaceAccidentCost = cfg.WorkplaceAccidentCost;
            _workplaceAccidentHappinessDelta = cfg.WorkplaceAccidentHappinessDelta;
            _oshaAccidentMitigationFactor = (float)cfg.OshaAccidentMitigationFactor;
            _powerOutageGeneratorFuelCost = cfg.PowerOutageGeneratorFuelCost;
            _theftBaseLoss = cfg.TheftBaseLoss;
            _securityPreventionMinInstinct = cfg.SecurityPreventionMinInstinct;
            _naturalDisasterBaseDamage = cfg.NaturalDisasterBaseDamage;
            _insuranceCoverageRate = (float)cfg.InsuranceCoverageRate;
            _strikeTriggerHappinessThreshold = cfg.StrikeTriggerHappinessThreshold;
            _strikeTriggerConsecutiveLowDays = cfg.StrikeTriggerConsecutiveLowDays;
            _strikeNaturalEndHappinessThreshold = cfg.StrikeNaturalEndHappinessThreshold;
            _strikeDeadlineDays = cfg.StrikeDeadlineDays;
            _strikeDemandRaisePercent = (float)cfg.StrikeDemandRaisePercent;
            _strikeAcceptHappinessBoost = cfg.StrikeAcceptHappinessBoost;
            _strikeFulfillHappinessBoost = cfg.StrikeFulfillHappinessBoost;
            _strikeRejectHappinessPenalty = cfg.StrikeRejectHappinessPenalty;
            _strikeBreachHappinessPenalty = cfg.StrikeBreachHappinessPenalty;
            _strikePostResolutionCooldownDays = cfg.StrikePostResolutionCooldownDays;
        }

        public EventsAndStrikeBalanceConfig ToConfig()
        {
            return new EventsAndStrikeBalanceConfig
            {
                InitialGracePeriodDays = _initialGracePeriodDays,
                MinDaysBetweenRandomEvents = _minDaysBetweenRandomEvents,
                DailyRandomEventBaseChance = _dailyRandomEventBaseChance,
                MachineBreakdownRepairCost = _machineBreakdownRepairCost,
                WorkplaceAccidentCost = _workplaceAccidentCost,
                WorkplaceAccidentHappinessDelta = _workplaceAccidentHappinessDelta,
                OshaAccidentMitigationFactor = _oshaAccidentMitigationFactor,
                PowerOutageGeneratorFuelCost = _powerOutageGeneratorFuelCost,
                TheftBaseLoss = _theftBaseLoss,
                SecurityPreventionMinInstinct = _securityPreventionMinInstinct,
                NaturalDisasterBaseDamage = _naturalDisasterBaseDamage,
                InsuranceCoverageRate = _insuranceCoverageRate,
                StrikeTriggerHappinessThreshold = _strikeTriggerHappinessThreshold,
                StrikeTriggerConsecutiveLowDays = _strikeTriggerConsecutiveLowDays,
                StrikeNaturalEndHappinessThreshold = _strikeNaturalEndHappinessThreshold,
                StrikeDeadlineDays = _strikeDeadlineDays,
                StrikeDemandRaisePercent = _strikeDemandRaisePercent,
                StrikeAcceptHappinessBoost = _strikeAcceptHappinessBoost,
                StrikeFulfillHappinessBoost = _strikeFulfillHappinessBoost,
                StrikeRejectHappinessPenalty = _strikeRejectHappinessPenalty,
                StrikeBreachHappinessPenalty = _strikeBreachHappinessPenalty,
                StrikePostResolutionCooldownDays = _strikePostResolutionCooldownDays
            };
        }
    }
}
