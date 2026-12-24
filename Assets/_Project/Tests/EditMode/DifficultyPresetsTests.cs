using FactoryTycoon.Simulation;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public sealed class DifficultyPresetsTests
    {
        [Test]
        public void DifficultyFallbacks_DifferCorrectly_AcrossEasyNormalHard()
        {
            var easyEco = GameDifficultyPreset.CreateFallbackEconomyConfig(DifficultyTier.Easy);
            var normEco = GameDifficultyPreset.CreateFallbackEconomyConfig(DifficultyTier.Normal);
            var hardEco = GameDifficultyPreset.CreateFallbackEconomyConfig(DifficultyTier.Hard);

            Assert.Greater(easyEco.StartingCash, normEco.StartingCash);
            Assert.Greater(normEco.StartingCash, hardEco.StartingCash);
            Assert.AreEqual(150_000, normEco.StartingCash);

            Assert.Less(easyEco.BaseGameTaxRate, normEco.BaseGameTaxRate);
            Assert.Less(normEco.BaseGameTaxRate, hardEco.BaseGameTaxRate);
            Assert.AreEqual(0.10, normEco.BaseGameTaxRate, 0.0001);

            var easyEv = GameDifficultyPreset.CreateFallbackEventsConfig(DifficultyTier.Easy);
            var normEv = GameDifficultyPreset.CreateFallbackEventsConfig(DifficultyTier.Normal);
            var hardEv = GameDifficultyPreset.CreateFallbackEventsConfig(DifficultyTier.Hard);

            Assert.Greater(easyEv.InitialGracePeriodDays, normEv.InitialGracePeriodDays);
            Assert.Greater(normEv.InitialGracePeriodDays, hardEv.InitialGracePeriodDays);
            Assert.Less(easyEv.StrikeTriggerHappinessThreshold, hardEv.StrikeTriggerHappinessThreshold);
        }

        [Test]
        public void SaveGameSnapshot_PreservesActiveDifficulty_RoundTrip()
        {
            var snap = new SaveGameSnapshot
            {
                CompanyName = "Zorlu Sanayi A.Ş.",
                ActiveSector = (int)SectorType.Furniture,
                ActiveDifficulty = (int)DifficultyTier.Hard,
                Cash = 120_000,
                IsSessionStarted = true
            };

            string json = SaveGameSerializer.ToJson(snap);
            var restored = SaveGameSerializer.FromJson(json);

            Assert.IsNotNull(restored);
            Assert.AreEqual((int)DifficultyTier.Hard, restored.ActiveDifficulty);
            Assert.AreEqual("Zorlu Sanayi A.Ş.", restored.CompanyName);
            Assert.AreEqual(120_000, restored.Cash);
        }
    }
}
