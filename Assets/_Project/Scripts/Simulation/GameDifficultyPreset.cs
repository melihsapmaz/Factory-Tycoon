using UnityEngine;

namespace FactoryTycoon.Simulation
{
    public enum DifficultyTier
    {
        Easy = 0,
        Normal = 1,
        Hard = 2
    }

    /// <summary>
    /// Data-driven Difficulty Preset bundling Economy and Events/Strike ScriptableObject profiles.
    /// Never mutated at runtime; produces clean read-only config snapshots.
    /// </summary>
    [CreateAssetMenu(fileName = "Difficulty_Normal", menuName = "Factory Tycoon/Data/Game Difficulty Preset")]
    public sealed class GameDifficultyPreset : ScriptableObject
    {
        [SerializeField] private DifficultyTier _tier = DifficultyTier.Normal;
        [SerializeField] private string _displayName = "Normal (Standart)";
        [SerializeField, TextArea(2, 4)] private string _summaryText = "150.000 $ sermaye · %10 vergi · 28 gün koruma";
        [SerializeField] private EconomyBalanceProfile _economyProfile;
        [SerializeField] private EventsAndStrikeBalanceProfile _eventsProfile;

        public DifficultyTier Tier => _tier;
        public string DisplayName => _displayName;
        public string SummaryText => _summaryText;
        public EconomyBalanceProfile EconomyProfile => _economyProfile;
        public EventsAndStrikeBalanceProfile EventsProfile => _eventsProfile;

        public void Configure(
            DifficultyTier tier,
            string displayName,
            string summaryText,
            EconomyBalanceProfile economyProfile,
            EventsAndStrikeBalanceProfile eventsProfile)
        {
            _tier = tier;
            _displayName = displayName;
            _summaryText = summaryText;
            _economyProfile = economyProfile;
            _eventsProfile = eventsProfile;
        }

        public EconomyBalanceConfig BuildEconomyConfig()
        {
            return _economyProfile != null ? _economyProfile.ToConfig() : CreateFallbackEconomyConfig(_tier);
        }

        public EventsAndStrikeBalanceConfig BuildEventsConfig()
        {
            return _eventsProfile != null ? _eventsProfile.ToConfig() : CreateFallbackEventsConfig(_tier);
        }

        public static EconomyBalanceConfig CreateFallbackEconomyConfig(DifficultyTier tier)
        {
            var cfg = EconomyBalanceConfig.CreateDefault();
            switch (tier)
            {
                case DifficultyTier.Easy:
                    cfg.StartingCash = 220_000;
                    cfg.BaseGameTaxRate = 0.07;
                    cfg.MaxSalesSkillPriceStretch = 0.12;
                    cfg.StarterInquiryPatience = 5;
                    cfg.BaseOtherFixedExpenses = 1_400;
                    break;
                case DifficultyTier.Hard:
                    cfg.StartingCash = 120_000;
                    cfg.BaseGameTaxRate = 0.14;
                    cfg.MaxSalesSkillPriceStretch = 0.05;
                    cfg.StarterInquiryPatience = 3;
                    cfg.BaseOtherFixedExpenses = 2_200;
                    break;
            }
            return cfg;
        }

        public static EventsAndStrikeBalanceConfig CreateFallbackEventsConfig(DifficultyTier tier)
        {
            var cfg = EventsAndStrikeBalanceConfig.CreateDefault();
            switch (tier)
            {
                case DifficultyTier.Easy:
                    cfg.InitialGracePeriodDays = 42;
                    cfg.MinDaysBetweenRandomEvents = 21;
                    cfg.DailyRandomEventBaseChance = 0.025;
                    cfg.StrikeTriggerHappinessThreshold = 20;
                    cfg.StrikeTriggerConsecutiveLowDays = 5;
                    break;
                case DifficultyTier.Hard:
                    cfg.InitialGracePeriodDays = 14;
                    cfg.MinDaysBetweenRandomEvents = 10;
                    cfg.DailyRandomEventBaseChance = 0.070;
                    cfg.StrikeTriggerHappinessThreshold = 32;
                    cfg.StrikeTriggerConsecutiveLowDays = 2;
                    break;
            }
            return cfg;
        }
    }
}
