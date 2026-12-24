using System.Collections.Generic;
using FactoryTycoon.Simulation;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public sealed class OnboardingTutorialTests
    {
        [Test]
        public void Tutorial_AdvancesThroughAll7Steps_AndCompletesCleanly()
        {
            var tut = new OnboardingTutorialTracker();
            var completedSteps = new List<TutorialStepId>();
            bool finishedAll = false;

            tut.OnStepCompleted += s => completedSteps.Add(s);
            tut.OnTutorialCompleted += () => finishedAll = true;

            Assert.IsTrue(tut.IsActive);
            Assert.AreEqual(TutorialStepId.PlaceStarterBuildings, tut.CurrentStep);
            Assert.AreEqual(0, tut.ProgressPercent);

            // Step 0 -> 1: Place all 4 starter buildings
            Assert.IsTrue(tut.Evaluate(new TutorialSnapshot(4, 0, 1, 0, 0, 0, 0)));
            Assert.AreEqual(TutorialStepId.CompleteConstruction, tut.CurrentStep);

            // Step 1 -> 2: Finish construction
            Assert.IsTrue(tut.Evaluate(new TutorialSnapshot(4, 4, 1, 0, 0, 0, 0)));
            Assert.AreEqual(TutorialStepId.HireStarterCrew, tut.CurrentStep);

            // Step 2 -> 4 (multi-step skip when player hires crew AND buys machine together!)
            Assert.IsTrue(tut.Evaluate(new TutorialSnapshot(4, 4, 8, 1, 0, 0, 0)));
            Assert.AreEqual(TutorialStepId.BuyRawParts, tut.CurrentStep);

            // Step 4 -> 5: Buy raw parts
            Assert.IsTrue(tut.Evaluate(new TutorialSnapshot(4, 4, 8, 1, 300, 0, 0)));
            Assert.AreEqual(TutorialStepId.SignFirstContract, tut.CurrentStep);

            // Step 5 -> 6: Sign contract
            Assert.IsTrue(tut.Evaluate(new TutorialSnapshot(4, 4, 8, 1, 300, 1, 0)));
            Assert.AreEqual(TutorialStepId.DeliverFirstContract, tut.CurrentStep);

            // Step 6 -> Completed: Deliver contract
            Assert.IsTrue(tut.Evaluate(new TutorialSnapshot(4, 4, 8, 1, 300, 1, 1)));
            Assert.AreEqual(TutorialStepId.Completed, tut.CurrentStep);
            Assert.IsFalse(tut.IsActive);
            Assert.IsTrue(finishedAll);
            Assert.AreEqual(7, completedSteps.Count);
            Assert.AreEqual(100, tut.ProgressPercent);
        }

        [Test]
        public void Tutorial_AutoCompletesOnAdvancedLoadedSave_AndSupportsSkipCollapse()
        {
            var tut = new OnboardingTutorialTracker();
            tut.SyncFromLoadedGame(new TutorialSnapshot(4, 4, 12, 2, 100, 1, 3));
            Assert.IsFalse(tut.IsActive);
            Assert.AreEqual(TutorialStepId.Completed, tut.CurrentStep);

            tut.ResetForNewGame();
            Assert.IsTrue(tut.IsActive);
            tut.SetCollapsed(true);
            Assert.IsTrue(tut.IsCollapsed);
            tut.Skip();
            Assert.IsFalse(tut.IsActive);
        }
    }
}
