using System;

namespace FactoryTycoon.Simulation
{
    public enum TutorialStepId
    {
        PlaceStarterBuildings = 0,
        CompleteConstruction = 1,
        HireStarterCrew = 2,
        BuyFirstMachine = 3,
        BuyRawParts = 4,
        SignFirstContract = 5,
        DeliverFirstContract = 6,
        Completed = 7
    }

    public readonly struct TutorialSnapshot
    {
        public readonly int PlacedStarterCount;
        public readonly int CompletedStarterCount;
        public readonly int StaffCount;
        public readonly int MachineCount;
        public readonly int RawWarehouseUsedVolume;
        public readonly int ActiveContractCount;
        public readonly int CompletedDeliveriesCount;

        public TutorialSnapshot(
            int placedStarterCount,
            int completedStarterCount,
            int staffCount,
            int machineCount,
            int rawWarehouseUsedVolume,
            int activeContractCount,
            int completedDeliveriesCount)
        {
            PlacedStarterCount = placedStarterCount;
            CompletedStarterCount = completedStarterCount;
            StaffCount = staffCount;
            MachineCount = machineCount;
            RawWarehouseUsedVolume = rawWarehouseUsedVolume;
            ActiveContractCount = activeContractCount;
            CompletedDeliveriesCount = completedDeliveriesCount;
        }
    }

    /// <summary>
    /// Pure-C# interactive 7-step onboarding tutorial state machine.
    /// Automatically advances based on real gameplay state (never soft-locks if player acts early),
    /// supports collapse/skip, and fires clean step-completion events for UI &amp; audio feedback.
    /// </summary>
    public sealed class OnboardingTutorialTracker
    {
        public const int TotalSteps = 7;

        public event Action<TutorialStepId> OnStepCompleted;
        public event Action OnTutorialCompleted;

        public TutorialStepId CurrentStep { get; private set; } = TutorialStepId.PlaceStarterBuildings;
        public bool IsSkipped { get; private set; }
        public bool IsCollapsed { get; private set; }

        public bool IsActive => !IsSkipped && CurrentStep != TutorialStepId.Completed;
        public int CurrentStepNumber => Math.Min(TotalSteps, (int)CurrentStep + 1);
        public int CompletedStepCount => CurrentStep == TutorialStepId.Completed ? TotalSteps : (int)CurrentStep;
        public int ProgressPercent => (int)Math.Round(100.0 * CompletedStepCount / TotalSteps);

        public void ResetForNewGame()
        {
            CurrentStep = TutorialStepId.PlaceStarterBuildings;
            IsSkipped = false;
            IsCollapsed = false;
        }

        public void Skip()
        {
            IsSkipped = true;
        }

        public void SetCollapsed(bool collapsed)
        {
            IsCollapsed = collapsed;
        }

        public void SyncFromLoadedGame(TutorialSnapshot snapshot)
        {
            if (snapshot.CompletedDeliveriesCount >= 1)
            {
                CurrentStep = TutorialStepId.Completed;
                return;
            }

            CurrentStep = TutorialStepId.PlaceStarterBuildings;
            Evaluate(snapshot, fireEvents: false);
        }

        public bool Evaluate(TutorialSnapshot s, bool fireEvents = true)
        {
            if (IsSkipped || CurrentStep == TutorialStepId.Completed) return false;

            bool advancedAny = false;
            while (CurrentStep != TutorialStepId.Completed && IsStepSatisfied(CurrentStep, s))
            {
                var finished = CurrentStep;
                CurrentStep = (TutorialStepId)((int)CurrentStep + 1);
                advancedAny = true;

                if (fireEvents)
                {
                    OnStepCompleted?.Invoke(finished);
                    if (CurrentStep == TutorialStepId.Completed)
                    {
                        OnTutorialCompleted?.Invoke();
                    }
                }
            }

            return advancedAny;
        }

        public static bool IsStepSatisfied(TutorialStepId step, TutorialSnapshot s)
        {
            return step switch
            {
                TutorialStepId.PlaceStarterBuildings => s.PlacedStarterCount >= 4,
                TutorialStepId.CompleteConstruction => s.CompletedStarterCount >= 4,
                TutorialStepId.HireStarterCrew => s.StaffCount >= 8,
                TutorialStepId.BuyFirstMachine => s.MachineCount >= 1,
                TutorialStepId.BuyRawParts => s.RawWarehouseUsedVolume > 0 || s.CompletedDeliveriesCount >= 1,
                TutorialStepId.SignFirstContract => s.ActiveContractCount >= 1 || s.CompletedDeliveriesCount >= 1,
                TutorialStepId.DeliverFirstContract => s.CompletedDeliveriesCount >= 1,
                _ => true
            };
        }
    }
}
