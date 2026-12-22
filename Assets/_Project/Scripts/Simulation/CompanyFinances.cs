using System;

namespace FactoryTycoon.Simulation
{
    /// <summary>
    /// Tracks company-wide cash balance and financial transactions.
    /// Starting capital matches GDD v0.4 ($150,000).
    /// </summary>
    public sealed class CompanyFinances
    {
        public const int DefaultStartingCash = 150_000;

        private int _cash;

        public event Action<int, int, string> OnCashChanged; // (newBalance, delta, reason)

        public int Cash => _cash;
        public bool IsNegative => _cash < 0;

        public CompanyFinances(int startingCash = DefaultStartingCash)
        {
            _cash = startingCash;
        }

        public bool CanAfford(int amount) => amount <= 0 || _cash >= amount;

        public bool TrySpend(int amount, string reason = null)
        {
            if (amount < 0)
            {
                return false;
            }

            if (amount == 0)
            {
                return true;
            }

            if (_cash < amount)
            {
                return false;
            }

            _cash -= amount;
            OnCashChanged?.Invoke(_cash, -amount, reason ?? "Expense");
            return true;
        }

        /// <summary>
        /// Forces a mandatory expense (e.g. payroll, severance, loan installment) that can push cash negative.
        /// </summary>
        public void DeductMandatory(int amount, string reason = null)
        {
            if (amount <= 0)
            {
                return;
            }

            _cash -= amount;
            OnCashChanged?.Invoke(_cash, -amount, reason ?? "MandatoryExpense");
        }

        public void Credit(int amount, string reason = null)
        {
            if (amount <= 0)
            {
                return;
            }

            _cash += amount;
            OnCashChanged?.Invoke(_cash, amount, reason ?? "Income");
        }

        public void RestoreCash(int savedCash)
        {
            int delta = savedCash - _cash;
            _cash = savedCash;
            OnCashChanged?.Invoke(_cash, delta, "SaveRestore");
        }
    }
}
