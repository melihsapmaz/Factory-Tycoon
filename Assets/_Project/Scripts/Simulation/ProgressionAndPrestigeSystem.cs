using System;
using System.Collections.Generic;
using FactoryTycoon.Core;

namespace FactoryTycoon.Simulation
{
    public enum MilestoneTriggerType
    {
        Prestige = 0,
        StaffCount = 1,
        TotalRevenueEarned = 2,
        ShipmentsCompleted = 3,
        TotalUnitsProduced = 4
    }

    public sealed class MilestoneDefinition
    {
        private readonly string _titleTr;
        private readonly string _titleEn;

        public string Id { get; }
        public string Title => Loc.Bi(_titleTr, _titleEn);
        public MilestoneTriggerType TriggerType { get; }
        public int TargetValue { get; }
        public int CashReward { get; }
        public string UnlockTag { get; }

        public MilestoneDefinition(string id, string titleTr, string titleEn, MilestoneTriggerType triggerType, int targetValue, int cashReward, string unlockTag = null)
        {
            Id = id;
            _titleTr = titleTr;
            _titleEn = string.IsNullOrEmpty(titleEn) ? titleTr : titleEn;
            TriggerType = triggerType;
            TargetValue = targetValue;
            CashReward = cashReward;
            UnlockTag = unlockTag;
        }
    }

    public struct PrestigeBreakdown
    {
        public int OnTimeScore;
        public int QualityScore;
        public int CustomerScore;
        public int FinancialScore;
        public int EmployeeScore;
        public int InfrastructureScore;
        public int TotalPrestige;
    }

    public sealed class CompetitorEntry
    {
        public string Id { get; }
        public string CompanyName { get; }
        public int CompanyValue { get; private set; }
        public int Prestige { get; private set; }
        public bool IsPlayer { get; }

        public CompetitorEntry(string id, string companyName, int companyValue, int prestige, bool isPlayer = false)
        {
            Id = id;
            CompanyName = companyName;
            CompanyValue = companyValue;
            Prestige = Math.Clamp(prestige, 0, 100);
            IsPlayer = isPlayer;
        }

        public void UpdateMetrics(int companyValue, int prestige)
        {
            CompanyValue = companyValue;
            Prestige = Math.Clamp(prestige, 0, 100);
        }
    }

    /// <summary>
    /// Tracks Prestige (0-100 across 6 weighted factors), Investment Unlock Roadmap,
    /// 5-trigger Milestones (with cash & mechanic rewards), and Competitor Leaderboard.
    /// </summary>
    public sealed class ProgressionAndPrestigeSystem
    {
        private readonly ScalingAndLifecycleBalanceConfig _balance;
        private readonly List<MilestoneDefinition> _milestones = new List<MilestoneDefinition>();
        private readonly HashSet<string> _completedMilestoneIds = new HashSet<string>();
        private readonly List<CompetitorEntry> _rivals = new List<CompetitorEntry>();

        public event Action<MilestoneDefinition> OnMilestoneCompleted;

        public int TotalDeliveries { get; private set; }
        public int OnTimeDeliveries { get; private set; }
        public int TotalUnitsProduced { get; private set; }
        public long TotalQualitySum { get; private set; }
        public int TotalRevenueEarned { get; private set; }
        public int CustomerSatisfactionScore { get; private set; } = 65;

        public bool IsRndAndProductLabUnlocked { get; private set; }
        public bool HasDiscoveredFirstNewProduct { get; private set; }
        public bool IsStaffTrainingUnlocked { get; private set; }

        public event Action OnRndLabsUnlocked;

        public PrestigeBreakdown LastPrestige { get; private set; }
        public int Prestige => LastPrestige.TotalPrestige;

        public IReadOnlyList<MilestoneDefinition> Milestones => _milestones;
        public IReadOnlyCollection<string> CompletedMilestoneIds => _completedMilestoneIds;
        public IReadOnlyList<CompetitorEntry> Rivals => _rivals;

        // Investment Unlock Roadmap checks
        public bool IsFastStockSaleUnlocked => TotalDeliveries >= 1;
        public bool IsRndBuildingUnlocked => IsRndAndProductLabUnlocked;
        public bool IsProductLabUnlocked => IsRndAndProductLabUnlocked;
        public int RndUnlockMinPrestige => _balance.UnlockRndMinPrestige;
        public int RndUnlockMinCash => _balance.UnlockRndMinCash;
        public bool IsSecondFactoryUnlocked =>
            Prestige >= _balance.UnlockSecondFactoryMinPrestige && TotalDeliveries >= _balance.UnlockSecondFactoryMinDeliveries;

        public ProgressionAndPrestigeSystem(ScalingAndLifecycleBalanceConfig balance = null)
        {
            _balance = balance ?? ScalingAndLifecycleBalanceConfig.CreateDefault();
            SeedDefaultMilestones();
            SeedDefaultRivals();
        }

        private void SeedDefaultMilestones()
        {
            _milestones.Clear();
            _milestones.Add(new MilestoneDefinition("ms_first_ship", "İlk Teslimat", "First Delivery", MilestoneTriggerType.ShipmentsCompleted, 1, 2_500, "fast_stock"));
            _milestones.Add(new MilestoneDefinition("ms_prod_500", "500 Ürün Üretimi", "500 Units Produced", MilestoneTriggerType.TotalUnitsProduced, 500, 4_000));
            _milestones.Add(new MilestoneDefinition("ms_staff_15", "Büyüyen Ekip (15 Personel)", "Growing Team (15 Staff)", MilestoneTriggerType.StaffCount, 15, 5_000, "staff_training"));
            _milestones.Add(new MilestoneDefinition("ms_rev_250k", "250.000 $ Toplam Gelir", "$250,000 Total Revenue", MilestoneTriggerType.TotalRevenueEarned, 250_000, 10_000));
            _milestones.Add(new MilestoneDefinition("ms_prestige_35", "Saygın Marka (Prestij 35)", "Trusted Brand (Prestige 35)", MilestoneTriggerType.Prestige, _balance.UnlockSecondFactoryMinPrestige, 12_000, "second_factory"));
            _milestones.Add(new MilestoneDefinition("ms_ship_10", "10 Başarılı Sevkiyat", "10 Successful Shipments", MilestoneTriggerType.ShipmentsCompleted, _balance.UnlockSecondFactoryMinDeliveries, 8_000));
            _milestones.Add(new MilestoneDefinition("ms_prestige_70", "Sektör Liderliği (Prestij 70)", "Industry Leader (Prestige 70)", MilestoneTriggerType.Prestige, 70, 25_000));
        }

        private void SeedDefaultRivals()
        {
            _rivals.Clear();
            _rivals.Add(new CompetitorEntry("rival_1", "Ege Atölye Ltd.", 165_000, 22));
            _rivals.Add(new CompetitorEntry("rival_2", "Anadolu Makina A.Ş.", 260_000, 38));
            _rivals.Add(new CompetitorEntry("rival_3", "Marmara Endüstri", 440_000, 56));
            _rivals.Add(new CompetitorEntry("rival_4", "Bosphorus Holding", 820_000, 76));
        }

        public void RecordUnitProduced(int quality)
        {
            TotalUnitsProduced++;
            TotalQualitySum += Math.Clamp(quality, 1, 100);
        }

        public void RecordDelivery(bool onTime, int revenueEarned, int deliveredQuality)
        {
            TotalDeliveries++;
            if (onTime) OnTimeDeliveries++;
            TotalRevenueEarned += Math.Max(0, revenueEarned);

            int delta = onTime ? 4 : -8;
            if (deliveredQuality >= 75) delta += 2;
            CustomerSatisfactionScore = Math.Clamp(CustomerSatisfactionScore + delta, 10, 100);
        }

        public void RecordRetailSaleRevenue(int revenueEarned)
        {
            TotalRevenueEarned += Math.Max(0, revenueEarned);
        }

        public void MarkNewProductDiscovered() => HasDiscoveredFirstNewProduct = true;

        /// <summary>
        /// Permanently unlocks R&D and Product Research labs once Prestige >= 70 AND Cash >= $200,000.
        /// Latches permanently so spending cash afterward does not re-lock the labs.
        /// </summary>
        public bool CheckAndLatchRndUnlock(int currentCash)
        {
            if (IsRndAndProductLabUnlocked) return true;
            if (Prestige >= _balance.UnlockRndMinPrestige && currentCash >= _balance.UnlockRndMinCash)
            {
                IsRndAndProductLabUnlocked = true;
                OnRndLabsUnlocked?.Invoke();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Exact Balance.md Section 7.2 6-axis weighted Prestige calculation (0-100).
        /// </summary>
        public PrestigeBreakdown RecalculatePrestige(
            int cash,
            int remainingDebt,
            int averageEmployeeHappiness,
            bool hasSecurity,
            bool hasRetailStore,
            int completedLabCount)
        {
            int onTimeScore = TotalDeliveries == 0
                ? 50
                : (int)Math.Round(100.0 * OnTimeDeliveries / TotalDeliveries);

            int qualityScore = TotalUnitsProduced == 0
                ? 55
                : (int)Math.Clamp(Math.Round((double)TotalQualitySum / TotalUnitsProduced), 0, 100);

            int customerScore = Math.Clamp(CustomerSatisfactionScore, 0, 100);

            int financialScore;
            if (cash < 0) financialScore = 20;
            else if (remainingDebt <= 0 && cash >= 50_000) financialScore = 95;
            else if (remainingDebt <= 0) financialScore = 80;
            else financialScore = cash >= remainingDebt ? 70 : 50;

            int employeeScore = Math.Clamp(averageEmployeeHappiness, 0, 100);

            int infraScore = 25;
            if (hasSecurity) infraScore += 25;
            if (hasRetailStore) infraScore += 30;
            infraScore += Math.Min(20, completedLabCount * 10);
            infraScore = Math.Clamp(infraScore, 0, 100);

            double weighted =
                onTimeScore * _balance.WeightOnTimeDelivery +
                qualityScore * _balance.WeightQuality +
                customerScore * _balance.WeightCustomerSatisfaction +
                financialScore * _balance.WeightFinancialStability +
                employeeScore * _balance.WeightEmployeeHappiness +
                infraScore * _balance.WeightInfrastructure;

            var result = new PrestigeBreakdown
            {
                OnTimeScore = onTimeScore,
                QualityScore = qualityScore,
                CustomerScore = customerScore,
                FinancialScore = financialScore,
                EmployeeScore = employeeScore,
                InfrastructureScore = infraScore,
                TotalPrestige = Math.Clamp((int)Math.Round(weighted, MidpointRounding.AwayFromZero), 0, 100)
            };

            LastPrestige = result;
            CheckAndLatchRndUnlock(cash);
            return result;
        }

        public List<MilestoneDefinition> EvaluateMilestones(int currentStaffCount, CompanyFinances finances)
        {
            var newlyCompleted = new List<MilestoneDefinition>();
            for (int i = 0; i < _milestones.Count; i++)
            {
                var m = _milestones[i];
                if (_completedMilestoneIds.Contains(m.Id)) continue;

                int currentValue = m.TriggerType switch
                {
                    MilestoneTriggerType.Prestige => Prestige,
                    MilestoneTriggerType.StaffCount => currentStaffCount,
                    MilestoneTriggerType.TotalRevenueEarned => TotalRevenueEarned,
                    MilestoneTriggerType.ShipmentsCompleted => TotalDeliveries,
                    MilestoneTriggerType.TotalUnitsProduced => TotalUnitsProduced,
                    _ => 0
                };

                if (currentValue >= m.TargetValue)
                {
                    _completedMilestoneIds.Add(m.Id);
                    if (m.UnlockTag == "staff_training")
                    {
                        IsStaffTrainingUnlocked = true;
                    }

                    if (m.CashReward > 0)
                    {
                        finances?.Credit(m.CashReward, $"MilestoneReward:{m.Id}");
                    }

                    newlyCompleted.Add(m);
                    OnMilestoneCompleted?.Invoke(m);
                }
            }

            return newlyCompleted;
        }

        public void AdvanceCompetitorsOnePeriod(double annualPriceIndex = 1.0)
        {
            double growthFactor = 1.018 * Math.Max(0.95, Math.Min(1.05, 1.0 + (annualPriceIndex - 1.0) * 0.1));
            for (int i = 0; i < _rivals.Count; i++)
            {
                var r = _rivals[i];
                int nextVal = (int)Math.Round(r.CompanyValue * growthFactor);
                int nextPrestige = Math.Min(98, r.Prestige + (i % 2 == 0 ? 1 : 0));
                r.UpdateMetrics(nextVal, nextPrestige);
            }
        }

        public List<CompetitorEntry> BuildLeaderboard(string playerCompanyName, int playerCompanyValue)
        {
            var list = new List<CompetitorEntry>(_rivals.Count + 1);
            list.Add(new CompetitorEntry("player", string.IsNullOrWhiteSpace(playerCompanyName) ? Loc.Bi("Şirketim", "My Company") : playerCompanyName, playerCompanyValue, Prestige, isPlayer: true));
            for (int i = 0; i < _rivals.Count; i++)
            {
                list.Add(_rivals[i]);
            }

            list.Sort((a, b) =>
            {
                int cmp = b.CompanyValue.CompareTo(a.CompanyValue);
                return cmp != 0 ? cmp : b.Prestige.CompareTo(a.Prestige);
            });
            return list;
        }

        public int GetPlayerRank(string playerCompanyName, int playerCompanyValue)
        {
            var board = BuildLeaderboard(playerCompanyName, playerCompanyValue);
            for (int i = 0; i < board.Count; i++)
            {
                if (board[i].IsPlayer) return i + 1;
            }
            return board.Count;
        }

        public void RestoreState(
            int totalDeliveries,
            int onTimeDeliveries,
            int totalUnitsProduced,
            long totalQualitySum,
            int totalRevenueEarned,
            int customerSatisfaction,
            bool isRndUnlocked,
            bool hasNewProduct,
            bool trainingUnlocked,
            IEnumerable<string> completedMilestoneIds)
        {
            TotalDeliveries = Math.Max(0, totalDeliveries);
            OnTimeDeliveries = Math.Clamp(onTimeDeliveries, 0, TotalDeliveries);
            TotalUnitsProduced = Math.Max(0, totalUnitsProduced);
            TotalQualitySum = Math.Max(0, totalQualitySum);
            TotalRevenueEarned = Math.Max(0, totalRevenueEarned);
            CustomerSatisfactionScore = Math.Clamp(customerSatisfaction, 10, 100);
            IsRndAndProductLabUnlocked = isRndUnlocked;
            HasDiscoveredFirstNewProduct = hasNewProduct;
            IsStaffTrainingUnlocked = trainingUnlocked;

            _completedMilestoneIds.Clear();
            if (completedMilestoneIds != null)
            {
                foreach (var id in completedMilestoneIds)
                {
                    if (!string.IsNullOrEmpty(id)) _completedMilestoneIds.Add(id);
                }
            }
        }
    }
}
