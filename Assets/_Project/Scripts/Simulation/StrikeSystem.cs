using System;
using FactoryTycoon.Core;

namespace FactoryTycoon.Simulation
{
    public enum StrikeState
    {
        None = 0,
        ActiveStrike = 1,          // Production halted, picket banner active, negotiation modal available
        PromiseDeadlineActive = 2  // Player accepted demands; production resumed; must fulfill before DeadlineDay
    }

    public sealed class StrikeDemand
    {
        public double RequiredRaisePercent { get; }
        public bool RequiresCleaningService { get; }
        public bool RequiresOshaService { get; }
        public bool RequiresCafeteriaService { get; }
        public int StartedDay { get; }
        public int DeadlineDay { get; }
        public string ReasonSummary { get; }

        public StrikeDemand(
            double requiredRaisePercent,
            bool requiresCleaningService,
            bool requiresOshaService,
            bool requiresCafeteriaService,
            int startedDay,
            int deadlineDay,
            string reasonSummary)
        {
            RequiredRaisePercent = requiredRaisePercent;
            RequiresCleaningService = requiresCleaningService;
            RequiresOshaService = requiresOshaService;
            RequiresCafeteriaService = requiresCafeteriaService;
            StartedDay = startedDay;
            DeadlineDay = deadlineDay;
            ReasonSummary = reasonSummary;
        }

        public string BuildDemandSummaryTr()
        {
            string text = Loc.Bi(
                $"• Tüm kadroya en az %{RequiredRaisePercent:0.#} yıllık zam",
                $"• Give all staff at least a {RequiredRaisePercent:0.#}% annual raise");
            if (RequiresCleaningService) text += Loc.Bi("\n• Temizlik hizmetini aktif et", "\n• Activate Cleaning service");
            if (RequiresOshaService) text += Loc.Bi("\n• İSG (İş Sağlığı & Güvenliği) hizmetini aktif et", "\n• Activate OSHA Safety service");
            if (RequiresCafeteriaService) text += Loc.Bi("\n• Yemekhane hizmetini aktif et", "\n• Activate Cafeteria service");
            return text;
        }
    }

    /// <summary>
    /// Phase 5 Factory-Wide Strike Mechanic per Docs/GDD.md Section 8.4:
    /// - Disabled during the initial 28-day grace period.
    /// - Triggers when factory average happiness stays below critical threshold for consecutive days.
    /// - Halts all production while active; employees show picket banner and fixed demand + deadline.
    /// - Player accepts or rejects (demand amount is non-negotiable).
    /// - Accepting resumes production under a binding deadline; failing the deadline re-triggers strike.
    /// </summary>
    public sealed class StrikeSystem
    {
        private readonly EventsAndStrikeBalanceConfig _balance;

        public event Action<StrikeDemand> OnStrikeStarted;
        public event Action<StrikeDemand> OnStrikeAccepted;
        public event Action<StrikeDemand> OnStrikeRejected;
        public event Action OnStrikeFulfilled;
        public event Action<StrikeDemand> OnStrikePromiseBreached;
        public event Action OnStrikeEndedNaturally;

        public StrikeState State { get; private set; } = StrikeState.None;
        public StrikeDemand CurrentDemand { get; private set; }
        public int ConsecutiveLowMoraleDays { get; private set; }
        public int CooldownUntilDay { get; private set; }
        public int TotalStrikesTriggered { get; private set; }
        public int TotalStrikesResolved { get; private set; }

        public bool IsProductionHalted => State == StrikeState.ActiveStrike;

        public StrikeSystem(EventsAndStrikeBalanceConfig balance = null)
        {
            _balance = balance ?? EventsAndStrikeBalanceConfig.CreateDefault();
        }

        public void EvaluateDaily(int currentGameDay, HrSystem hr, bool isCashNegative, int currentYear)
        {
            if (hr == null || hr.Employees.Count == 0) return;

            int avgHappiness = hr.GetAverageHappiness();

            if (State == StrikeState.ActiveStrike)
            {
                if (avgHappiness >= _balance.StrikeNaturalEndHappinessThreshold)
                {
                    State = StrikeState.None;
                    CurrentDemand = null;
                    ConsecutiveLowMoraleDays = 0;
                    CooldownUntilDay = currentGameDay + _balance.StrikePostResolutionCooldownDays;
                    TotalStrikesResolved++;
                    OnStrikeEndedNaturally?.Invoke();
                }
                return;
            }

            if (State == StrikeState.PromiseDeadlineActive && CurrentDemand != null)
            {
                if (AreDemandsFulfilled(CurrentDemand, hr, currentYear))
                {
                    ApplyHappinessDeltaToAll(hr, _balance.StrikeFulfillHappinessBoost);
                    State = StrikeState.None;
                    CurrentDemand = null;
                    ConsecutiveLowMoraleDays = 0;
                    CooldownUntilDay = currentGameDay + _balance.StrikePostResolutionCooldownDays;
                    TotalStrikesResolved++;
                    OnStrikeFulfilled?.Invoke();
                }
                else if (currentGameDay >= CurrentDemand.DeadlineDay)
                {
                    ApplyHappinessDeltaToAll(hr, _balance.StrikeBreachHappinessPenalty);
                    var breached = CurrentDemand;
                    State = StrikeState.ActiveStrike;
                    CurrentDemand = BuildDemand(currentGameDay, hr, Loc.Bi(
                        "Taahhüt edilen termin tarihinde talepler yerine getirilmedi!",
                        "Promised strike demands were not fulfilled by the deadline!"));
                    TotalStrikesTriggered++;
                    OnStrikePromiseBreached?.Invoke(breached);
                    OnStrikeStarted?.Invoke(CurrentDemand);
                }
                return;
            }

            // Grace period & post-resolution cooldown guard
            if (currentGameDay < _balance.InitialGracePeriodDays || currentGameDay < CooldownUntilDay)
            {
                ConsecutiveLowMoraleDays = 0;
                return;
            }

            bool criticalCondition = avgHappiness < _balance.StrikeTriggerHappinessThreshold
                || (isCashNegative && avgHappiness < _balance.StrikeTriggerHappinessThreshold + 10);

            if (criticalCondition)
            {
                ConsecutiveLowMoraleDays++;
                if (ConsecutiveLowMoraleDays >= _balance.StrikeTriggerConsecutiveLowDays)
                {
                    TriggerStrikeNow(currentGameDay, hr, isCashNegative
                        ? Loc.Bi(
                            "Nakit sıkıntısı ve düşük çalışan morali nedeniyle fabrika genelinde grev başladı!",
                            "Factory-wide strike began due to cash shortage and low staff morale!")
                        : Loc.Bi(
                            "Kritik derecede düşen çalışan memnuniyeti nedeniyle fabrika genelinde grev başladı!",
                            "Factory-wide strike began due to critically low employee morale!"));
                }
            }
            else
            {
                ConsecutiveLowMoraleDays = 0;
            }
        }

        public void TriggerStrikeNow(int currentGameDay, HrSystem hr, string reason)
        {
            if (State == StrikeState.ActiveStrike || hr == null) return;
            State = StrikeState.ActiveStrike;
            ConsecutiveLowMoraleDays = 0;
            CurrentDemand = BuildDemand(currentGameDay, hr, reason);
            TotalStrikesTriggered++;
            OnStrikeStarted?.Invoke(CurrentDemand);
        }

        public bool AcceptDemands(int currentGameDay, HrSystem hr)
        {
            if (State != StrikeState.ActiveStrike || CurrentDemand == null) return false;

            ApplyHappinessDeltaToAll(hr, _balance.StrikeAcceptHappinessBoost);
            CurrentDemand = new StrikeDemand(
                CurrentDemand.RequiredRaisePercent,
                CurrentDemand.RequiresCleaningService,
                CurrentDemand.RequiresOshaService,
                CurrentDemand.RequiresCafeteriaService,
                currentGameDay,
                currentGameDay + _balance.StrikeDeadlineDays,
                CurrentDemand.ReasonSummary);

            State = StrikeState.PromiseDeadlineActive;
            OnStrikeAccepted?.Invoke(CurrentDemand);
            return true;
        }

        public bool RejectDemands(HrSystem hr)
        {
            if (State != StrikeState.ActiveStrike || CurrentDemand == null) return false;

            ApplyHappinessDeltaToAll(hr, _balance.StrikeRejectHappinessPenalty);
            OnStrikeRejected?.Invoke(CurrentDemand);
            return true;
        }

        public bool AreDemandsFulfilled(StrikeDemand demand, HrSystem hr, int currentYear)
        {
            if (demand == null || hr == null) return true;
            if (demand.RequiresCleaningService && !hr.IsServiceActive(BusinessServiceType.Cleaning)) return false;
            if (demand.RequiresOshaService && !hr.IsServiceActive(BusinessServiceType.Osha)) return false;
            if (demand.RequiresCafeteriaService && !hr.IsServiceActive(BusinessServiceType.Cafeteria)) return false;

            if (demand.RequiredRaisePercent > 0.0)
            {
                for (int i = 0; i < hr.Employees.Count; i++)
                {
                    var emp = hr.Employees[i];
                    if (emp.LastRaiseYear < currentYear || emp.RaisedPercentThisYear + 1e-6 < demand.RequiredRaisePercent)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private StrikeDemand BuildDemand(int currentGameDay, HrSystem hr, string reason)
        {
            bool needCleaning = !hr.IsServiceActive(BusinessServiceType.Cleaning);
            bool needOsha = !hr.IsServiceActive(BusinessServiceType.Osha);
            bool needCafeteria = !needCleaning && !needOsha && !hr.IsServiceActive(BusinessServiceType.Cafeteria);
            double reqRaise = Math.Min(_balance.StrikeDemandRaisePercent, hr.Balance.MaxAnnualRaisePercent);

            return new StrikeDemand(
                requiredRaisePercent: reqRaise,
                requiresCleaningService: needCleaning,
                requiresOshaService: needOsha,
                requiresCafeteriaService: needCafeteria,
                startedDay: currentGameDay,
                deadlineDay: currentGameDay + _balance.StrikeDeadlineDays,
                reasonSummary: reason);
        }

        private static void ApplyHappinessDeltaToAll(HrSystem hr, int delta)
        {
            if (hr == null || delta == 0) return;
            for (int i = 0; i < hr.Employees.Count; i++)
            {
                hr.Employees[i].AdjustHappiness(delta);
            }
        }
    }
}
