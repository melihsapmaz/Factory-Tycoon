using System;
using FactoryTycoon.Core;

namespace FactoryTycoon.Simulation
{
    public sealed class ActiveBankLoan
    {
        public LoanPackageTier Tier { get; }
        public string DisplayName { get; }
        public int Principal { get; }
        public int TermPeriods { get; }
        public int TotalRepayment { get; }
        public int PeriodsPaid { get; private set; }
        public int TotalPaidSoFar { get; private set; }
        public int RemainingPrincipal { get; private set; }

        public int RemainingPeriods => Math.Max(0, TermPeriods - PeriodsPaid);
        public int RemainingTotalRepayment => Math.Max(0, TotalRepayment - TotalPaidSoFar);
        public bool IsClosed => PeriodsPaid >= TermPeriods || RemainingTotalRepayment <= 0;

        public ActiveBankLoan(LoanPackageSpec spec, int periodsPaid = 0, int totalPaidSoFar = 0, int? remainingPrincipal = null)
        {
            Tier = spec.Tier;
            DisplayName = spec.DisplayName;
            Principal = spec.Principal;
            TermPeriods = Math.Max(1, spec.TermPeriods);
            TotalRepayment = spec.TotalRepayment;
            PeriodsPaid = Math.Clamp(periodsPaid, 0, TermPeriods);
            TotalPaidSoFar = Math.Clamp(totalPaidSoFar, 0, TotalRepayment);
            RemainingPrincipal = remainingPrincipal.HasValue
                ? Math.Clamp(remainingPrincipal.Value, 0, Principal)
                : Math.Max(0, Principal - (int)Math.Round((double)Principal * PeriodsPaid / TermPeriods));
        }

        public int GetNextInstallmentAmount()
        {
            if (IsClosed) return 0;
            if (RemainingPeriods <= 1) return RemainingTotalRepayment;

            // Exact Balance.md schedule: fixed base installment, final period absorbs rounding remainder
            double raw = (double)TotalRepayment / TermPeriods;
            int baseInstallment = (int)Math.Floor(raw);
            return Math.Min(RemainingTotalRepayment, Math.Max(1, baseInstallment));
        }

        public int ApplyPeriodInstallment()
        {
            if (IsClosed) return 0;

            int due = GetNextInstallmentAmount();
            PeriodsPaid++;
            TotalPaidSoFar += due;

            if (PeriodsPaid >= TermPeriods)
            {
                RemainingPrincipal = 0;
            }
            else
            {
                int principalStep = (int)Math.Round((double)Principal / TermPeriods, MidpointRounding.AwayFromZero);
                RemainingPrincipal = Math.Max(0, RemainingPrincipal - principalStep);
            }

            return due;
        }
    }

    /// <summary>
    /// Single-active Bank Loan manager & Company Valuation engine per Docs/Balance.md Section 7.
    /// - At most 1 active loan at a time.
    /// - Existing loan installments are fixed and unaffected by annual inflation.
    /// - Taking a loan does NOT inflate company valuation (Cash +P, RemainingPrincipal +P -> net 0).
    /// - Negative cash is NOT double-deducted as debt.
    /// </summary>
    public sealed class BankLoanSystem
    {
        private readonly ScalingAndLifecycleBalanceConfig _balance;

        public event Action<ActiveBankLoan> OnLoanTaken;
        public event Action<ActiveBankLoan, int> OnInstallmentPaid;
        public event Action<ActiveBankLoan> OnLoanClosed;

        public ActiveBankLoan ActiveLoan { get; private set; }
        public int ClosedLoanCount { get; private set; }
        public int TotalInterestPaid { get; private set; }

        public bool HasActiveLoan => ActiveLoan != null && !ActiveLoan.IsClosed;
        public int RemainingLoanPrincipal => HasActiveLoan ? ActiveLoan.RemainingPrincipal : 0;
        public int RemainingLoanTotalRepayment => HasActiveLoan ? ActiveLoan.RemainingTotalRepayment : 0;

        public BankLoanSystem(ScalingAndLifecycleBalanceConfig balance = null)
        {
            _balance = balance ?? ScalingAndLifecycleBalanceConfig.CreateDefault();
        }

        public bool CanTakeLoan(LoanPackageTier tier, int currentCompanyValue, out string reason)
        {
            reason = null;
            if (HasActiveLoan)
            {
                reason = Loc.Bi(
                    "Aynı anda en fazla 1 aktif banka kredisi kullanılabilir.",
                    "At most 1 active bank loan is allowed at a time.");
                return false;
            }

            var spec = _balance.GetLoanPackage(tier);
            if (currentCompanyValue < spec.MinCompanyValue)
            {
                reason = Loc.Bi(
                    $"{spec.DisplayName} için en az {Loc.FormatCash(spec.MinCompanyValue)} şirket değeri gerekir.",
                    $"{spec.DisplayName} requires at least {Loc.FormatCash(spec.MinCompanyValue)} company valuation.");
                return false;
            }

            if (ClosedLoanCount < spec.MinClosedLoans)
            {
                reason = Loc.Bi(
                    $"{spec.DisplayName} için en az {spec.MinClosedLoans} adet kapatılmış kredi geçmişi gerekir.",
                    $"{spec.DisplayName} requires at least {spec.MinClosedLoans} closed loan(s) in history.");
                return false;
            }

            return true;
        }

        public bool TryTakeLoan(LoanPackageTier tier, int currentCompanyValue, CompanyFinances finances, out string reason)
        {
            if (!CanTakeLoan(tier, currentCompanyValue, out reason))
            {
                return false;
            }

            var spec = _balance.GetLoanPackage(tier);
            ActiveLoan = new ActiveBankLoan(spec);
            finances?.Credit(spec.Principal, $"BankLoan:{tier}");
            OnLoanTaken?.Invoke(ActiveLoan);
            return true;
        }

        /// <summary>
        /// Called at the end of each 28-day period to deduct the scheduled installment.
        /// </summary>
        public int ProcessPeriodInstallment(CompanyFinances finances)
        {
            if (!HasActiveLoan) return 0;

            var loan = ActiveLoan;
            int paid = loan.ApplyPeriodInstallment();
            if (paid > 0)
            {
                finances?.DeductMandatory(paid, $"LoanInstallment:{loan.Tier}");
                OnInstallmentPaid?.Invoke(loan, paid);
            }

            if (loan.IsClosed)
            {
                ClosedLoanCount++;
                TotalInterestPaid += Math.Max(0, loan.TotalPaidSoFar - loan.Principal);
                ActiveLoan = null;
                OnLoanClosed?.Invoke(loan);
            }

            return paid;
        }

        /// <summary>
        /// Exact Balance.md Section 7.2 formula:
        /// CompanyValue = Cash + AssetResaleValue + InventoryAtCost - RemainingLoanPrincipal - OtherUnpaidDebts.
        /// Note: Cash may be negative (overdraft), which already reduces CompanyValue once; never double-deduct negative cash.
        /// </summary>
        public int CalculateCompanyValue(int cash, int buildingResaleValue, int machineResaleValue, int inventoryCostValue, int otherUnpaidDebts = 0)
        {
            long val = (long)cash
                + Math.Max(0, buildingResaleValue)
                + Math.Max(0, machineResaleValue)
                + Math.Max(0, inventoryCostValue)
                - RemainingLoanPrincipal
                - Math.Max(0, otherUnpaidDebts);

            return (int)Math.Clamp(val, int.MinValue, int.MaxValue);
        }

        public void RestoreState(ActiveBankLoan activeLoan, int closedLoanCount, int totalInterestPaid)
        {
            ActiveLoan = activeLoan;
            ClosedLoanCount = Math.Max(0, closedLoanCount);
            TotalInterestPaid = Math.Max(0, totalInterestPaid);
        }
    }
}
