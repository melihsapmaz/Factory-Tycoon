using FactoryTycoon.Simulation;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public sealed class ScenarioAndAchievementsTests
    {
        [Test]
        public void ScenarioCatalog_ProvidesAll4DistinctScenarios_WithValidRules()
        {
            Assert.AreEqual(4, ScenarioCatalog.All.Count);
            Assert.IsFalse(ScenarioCatalog.Get(GameScenarioId.Sandbox).StartsWithDebtLoan);
            Assert.IsTrue(ScenarioCatalog.Get(GameScenarioId.DebtTurnaround).StartsWithDebtLoan);
            Assert.AreEqual(364, ScenarioCatalog.Get(GameScenarioId.SpeedToHalfMillion).DeadlineDays);
            Assert.AreEqual(728, ScenarioCatalog.Get(GameScenarioId.ZeroDefectMaster).DeadlineDays);
        }

        [Test]
        public void ScenarioEndgameEvaluator_DetectsVictory_ScenarioDeadline_AndBankruptcyAccurately()
        {
            // Sandbox Rank #1 Victory
            Assert.AreEqual(EndgameOutcome.VictorySandboxLeader, ScenarioEndgameEvaluator.Evaluate(new ScenarioEvaluationInput
            {
                ScenarioId = GameScenarioId.Sandbox,
                PlayerRank = 1,
                TotalDeliveries = 2,
                Cash = 200_000,
                CompanyValue = 900_000
            }));

            // Endless Mode suppresses repeat victory
            Assert.AreEqual(EndgameOutcome.None, ScenarioEndgameEvaluator.Evaluate(new ScenarioEvaluationInput
            {
                ScenarioId = GameScenarioId.Sandbox,
                PlayerRank = 1,
                TotalDeliveries = 2,
                Cash = 200_000,
                CompanyValue = 900_000,
                AlreadyWonEndless = true
            }));

            // Debt Turnaround Victory (debt cleared + $250k valuation)
            Assert.AreEqual(EndgameOutcome.VictoryScenarioComplete, ScenarioEndgameEvaluator.Evaluate(new ScenarioEvaluationInput
            {
                ScenarioId = GameScenarioId.DebtTurnaround,
                CurrentDay = 400,
                Cash = 180_000,
                CompanyValue = 260_000,
                HasActiveLoan = false,
                ClosedLoanCount = 1
            }));

            // Race to $500k Deadline Expired -> Defeat
            Assert.AreEqual(EndgameOutcome.DefeatScenarioDeadline, ScenarioEndgameEvaluator.Evaluate(new ScenarioEvaluationInput
            {
                ScenarioId = GameScenarioId.SpeedToHalfMillion,
                CurrentDay = 364,
                Cash = 200_000,
                CompanyValue = 410_000
            }));

            // Sustained Bankruptcy -> Defeat
            Assert.AreEqual(EndgameOutcome.DefeatBankruptcy, ScenarioEndgameEvaluator.Evaluate(new ScenarioEvaluationInput
            {
                ScenarioId = GameScenarioId.Sandbox,
                CurrentDay = 120,
                Cash = -52_000,
                CompanyValue = 10_000,
                HasActiveLoan = true,
                ConsecutiveInsolventDays = ScenarioEndgameEvaluator.BankruptcyRequiredConsecutiveDays
            }));
        }

        [Test]
        public void AchievementTracker_UnlocksAll12Achievements_OncePerTrigger()
        {
            var tracker = new AchievementTracker(usePlayerPrefs: false);
            Assert.AreEqual(12, tracker.TotalCount);
            Assert.AreEqual(0, tracker.UnlockedCount);

            int eventsFired = 0;
            tracker.OnAchievementUnlocked += _ => eventsFired++;

            var snap = new AchievementEvaluationSnapshot
            {
                AllStarterBuildingsCompleted = true,
                TotalDeliveries = 1,
                TotalStaffCount = 16,
                TotalUnitsProduced = 1_200,
                HasDiscoveredRndProduct = true,
                MaxProductLevel = 5,
                CompanyValue = 550_000,
                ClosedLoanCount = 1,
                FactorySiteCount = 2,
                TotalRetailRevenue = 30_000,
                TotalStrikesResolved = 1,
                PlayerRank = 1
            };

            var first = tracker.Evaluate(snap);
            Assert.AreEqual(12, first.Count);
            Assert.AreEqual(12, tracker.UnlockedCount);
            Assert.AreEqual(12, eventsFired);

            // Re-evaluating does NOT duplicate unlock events
            var second = tracker.Evaluate(snap);
            Assert.AreEqual(0, second.Count);
            Assert.AreEqual(12, eventsFired);
        }
    }
}
