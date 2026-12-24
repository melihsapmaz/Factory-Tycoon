using System;
using System.Collections.Generic;
using FactoryTycoon.Core;
using UnityEngine;

namespace FactoryTycoon.Simulation
{
    public enum GameScenarioId
    {
        Sandbox = 0,
        DebtTurnaround = 1,
        SpeedToHalfMillion = 2,
        ZeroDefectMaster = 3
    }

    public enum EndgameOutcome
    {
        None = 0,
        VictorySandboxLeader = 1,
        VictoryScenarioComplete = 2,
        DefeatBankruptcy = 3,
        DefeatScenarioDeadline = 4
    }

    public sealed class ScenarioSpec
    {
        public GameScenarioId Id { get; }
        public string TitleTr { get; }
        public string TitleEn { get; }
        public string ShortDescTr { get; }
        public string ShortDescEn { get; }
        public string GoalSummaryTr { get; }
        public string GoalSummaryEn { get; }
        public int? StartingCashOverride { get; }
        public bool StartsWithDebtLoan { get; }
        public int StartingMoraleOverride { get; }
        public int DeadlineDays { get; } // 0 = no deadline

        public string Title => Loc.Bi(TitleTr, TitleEn);
        public string ShortDesc => Loc.Bi(ShortDescTr, ShortDescEn);
        public string GoalSummary => Loc.Bi(GoalSummaryTr, GoalSummaryEn);

        public ScenarioSpec(
            GameScenarioId id,
            string titleTr,
            string titleEn,
            string shortDescTr,
            string shortDescEn,
            string goalSummaryTr,
            string goalSummaryEn,
            int? startingCashOverride = null,
            bool startsWithDebtLoan = false,
            int startingMoraleOverride = 80,
            int deadlineDays = 0)
        {
            Id = id;
            TitleTr = titleTr;
            TitleEn = titleEn;
            ShortDescTr = shortDescTr;
            ShortDescEn = shortDescEn;
            GoalSummaryTr = goalSummaryTr;
            GoalSummaryEn = goalSummaryEn;
            StartingCashOverride = startingCashOverride;
            StartsWithDebtLoan = startsWithDebtLoan;
            StartingMoraleOverride = startingMoraleOverride;
            DeadlineDays = deadlineDays;
        }
    }

    public static class ScenarioCatalog
    {
        private static readonly ScenarioSpec[] Specs =
        {
            new ScenarioSpec(
                GameScenarioId.Sandbox,
                "Serbest Mod", "Free Play",
                "Klasik sanayi imparatorluğu kurulumu.", "Classic industrial empire sandbox.",
                "Rakip liderlik tablosunda #1 ol.", "Reach Rank #1 on the Rival Leaderboard.",
                startingCashOverride: null, startsWithDebtLoan: false, startingMoraleOverride: 80, deadlineDays: 0),

            new ScenarioSpec(
                GameScenarioId.DebtTurnaround,
                "Krizden Kurtuluş", "Debt Turnaround",
                "Aktif kredi borcu ve düşük moralle başla.", "Start with active bank debt & tense morale.",
                "2 yılda borcu kapat ve 250.000 $ değere ulaş.", "Clear all debt & reach $250,000 valuation within 2 years.",
                startingCashOverride: 130_000, startsWithDebtLoan: true, startingMoraleOverride: 68, deadlineDays: 728),

            new ScenarioSpec(
                GameScenarioId.SpeedToHalfMillion,
                "1 Yılda 500k $", "Race to $500k",
                "Hızlı ölçekleme ve agresif büyüme yarışı.", "Fast-paced industrial growth challenge.",
                "Yıl 1 bitmeden 500.000 $ şirket değerine ulaş.", "Reach $500,000 company valuation before Year 1 ends.",
                startingCashOverride: 165_000, startsWithDebtLoan: false, startingMoraleOverride: 82, deadlineDays: 364),

            new ScenarioSpec(
                GameScenarioId.ZeroDefectMaster,
                "Kusursuz Kalite", "Quality Master",
                "Yüksek kalite ve prestij odaklı üretim.", "Precision manufacturing & brand prestige.",
                "2 yılda 12 teslimat, 80+ ort. kalite ve 65+ prestij.", "12 deliveries, 80+ avg quality & 65+ prestige in 2 years.",
                startingCashOverride: null, startsWithDebtLoan: false, startingMoraleOverride: 80, deadlineDays: 728)
        };

        public static IReadOnlyList<ScenarioSpec> All => Specs;

        public static ScenarioSpec Get(GameScenarioId id)
        {
            int idx = Math.Clamp((int)id, 0, Specs.Length - 1);
            return Specs[idx];
        }
    }

    public struct ScenarioEvaluationInput
    {
        public GameScenarioId ScenarioId;
        public int CurrentDay;
        public int Cash;
        public int CompanyValue;
        public int Prestige;
        public int PlayerRank;
        public int TotalDeliveries;
        public int AverageQuality;
        public bool HasActiveLoan;
        public int ClosedLoanCount;
        public int ConsecutiveInsolventDays;
        public bool AlreadyWonEndless;
    }

    public static class ScenarioEndgameEvaluator
    {
        public const int BankruptcyCashThreshold = -45_000;
        public const int BankruptcyRequiredConsecutiveDays = 14;

        public static EndgameOutcome Evaluate(ScenarioEvaluationInput input)
        {
            // 1. Check Bankruptcy (fair: requires deep negative cash with active loan for 14 consecutive days, OR extreme collapse <= -85k)
            bool deepCollapse = input.Cash <= -85_000 && input.CompanyValue < 0;
            bool sustainedInsolvency = input.ConsecutiveInsolventDays >= BankruptcyRequiredConsecutiveDays
                && input.Cash <= BankruptcyCashThreshold
                && input.HasActiveLoan;

            if (deepCollapse || sustainedInsolvency)
            {
                return EndgameOutcome.DefeatBankruptcy;
            }

            if (input.AlreadyWonEndless)
            {
                return EndgameOutcome.None;
            }

            var spec = ScenarioCatalog.Get(input.ScenarioId);

            // 2. Check Victory Conditions
            switch (input.ScenarioId)
            {
                case GameScenarioId.Sandbox:
                    if (input.PlayerRank == 1 && input.TotalDeliveries >= 1)
                    {
                        return EndgameOutcome.VictorySandboxLeader;
                    }
                    return EndgameOutcome.None;

                case GameScenarioId.DebtTurnaround:
                    if (!input.HasActiveLoan && input.ClosedLoanCount >= 1 && input.CompanyValue >= 250_000)
                    {
                        return EndgameOutcome.VictoryScenarioComplete;
                    }
                    break;

                case GameScenarioId.SpeedToHalfMillion:
                    if (input.CompanyValue >= 500_000)
                    {
                        return EndgameOutcome.VictoryScenarioComplete;
                    }
                    break;

                case GameScenarioId.ZeroDefectMaster:
                    if (input.TotalDeliveries >= 12 && input.AverageQuality >= 80 && input.Prestige >= 65)
                    {
                        return EndgameOutcome.VictoryScenarioComplete;
                    }
                    break;
            }

            // 3. Check Scenario Deadline Expiration
            if (spec.DeadlineDays > 0 && input.CurrentDay >= spec.DeadlineDays)
            {
                return EndgameOutcome.DefeatScenarioDeadline;
            }

            return EndgameOutcome.None;
        }

        public static string BuildLiveProgressText(ScenarioEvaluationInput input)
        {
            var spec = ScenarioCatalog.Get(input.ScenarioId);
            if (input.AlreadyWonEndless)
            {
                return Loc.Bi("Sonsuz Mod Aktif · Hedef tamamlandı!", "Endless Mode Active · Goal achieved!");
            }

            int daysLeft = spec.DeadlineDays > 0 ? Math.Max(0, spec.DeadlineDays - input.CurrentDay) : 0;
            return input.ScenarioId switch
            {
                GameScenarioId.Sandbox => Loc.Bi(
                    $"Hedef: Liderlik Sırası #1 (Şu an #{input.PlayerRank})",
                    $"Goal: Reach Rank #1 (Currently #{input.PlayerRank})"),
                GameScenarioId.DebtTurnaround => Loc.Bi(
                    $"Borç: {(input.HasActiveLoan ? "Aktif" : "Kapalı")} · Değer: {Loc.FormatCash(input.CompanyValue)} / {Loc.FormatCash(250_000)} · {daysLeft} gün kaldı",
                    $"Debt: {(input.HasActiveLoan ? "Active" : "Cleared")} · Value: {Loc.FormatCash(input.CompanyValue)} / {Loc.FormatCash(250_000)} · {daysLeft}d left"),
                GameScenarioId.SpeedToHalfMillion => Loc.Bi(
                    $"Şirket Değeri: {Loc.FormatCash(input.CompanyValue)} / {Loc.FormatCash(500_000)} · {daysLeft} gün kaldı",
                    $"Valuation: {Loc.FormatCash(input.CompanyValue)} / {Loc.FormatCash(500_000)} · {daysLeft}d left"),
                GameScenarioId.ZeroDefectMaster => Loc.Bi(
                    $"Teslimat: {input.TotalDeliveries}/12 · Kalite: {input.AverageQuality}/80 · Prestij: {input.Prestige}/65 · {daysLeft}g",
                    $"Deliveries: {input.TotalDeliveries}/12 · Quality: {input.AverageQuality}/80 · Prestige: {input.Prestige}/65 · {daysLeft}d"),
                _ => spec.GoalSummary
            };
        }
    }

    // ==================== STEAM-READY ACHIEVEMENTS ====================

    public sealed class AchievementDefinition
    {
        public string Id { get; }
        public string TitleTr { get; }
        public string TitleEn { get; }
        public string DescTr { get; }
        public string DescEn { get; }

        public string Title => Loc.Bi(TitleTr, TitleEn);
        public string Description => Loc.Bi(DescTr, DescEn);

        public AchievementDefinition(string id, string titleTr, string titleEn, string descTr, string descEn)
        {
            Id = id;
            TitleTr = titleTr;
            TitleEn = titleEn;
            DescTr = descTr;
            DescEn = descEn;
        }
    }

    public struct AchievementEvaluationSnapshot
    {
        public bool AllStarterBuildingsCompleted;
        public int TotalDeliveries;
        public int TotalStaffCount;
        public int TotalUnitsProduced;
        public bool HasDiscoveredRndProduct;
        public int MaxProductLevel;
        public int CompanyValue;
        public int ClosedLoanCount;
        public int FactorySiteCount;
        public int TotalRetailRevenue;
        public int TotalStrikesResolved;
        public int PlayerRank;
    }

    /// <summary>
    /// Tracks 12 Steam-ready achievements with optional PlayerPrefs persistence.
    /// Uses Steam-compatible ACH_* IDs so SteamUserStats.SetAchievement(id) plugs in cleanly later.
    /// </summary>
    public sealed class AchievementTracker
    {
        private const string PrefPrefix = "FT_Ach_";

        private static readonly AchievementDefinition[] CatalogDefs =
        {
            new AchievementDefinition("ACH_FIRST_FACTORY", "İlk Tesis", "First Plant", "4 başlangıç binasının inşaatını tamamla.", "Finish building all 4 starter buildings."),
            new AchievementDefinition("ACH_FIRST_DELIVERY", "İlk Sevkiyat", "First Shipment", "İlk müşteri sözleşmeni başarıyla teslim et.", "Successfully deliver your first contract."),
            new AchievementDefinition("ACH_FULL_CREW", "Büyüyen Ekip", "Growing Team", "Aynı anda 15 veya daha fazla personel çalıştır.", "Employ 15 or more staff simultaneously."),
            new AchievementDefinition("ACH_MASS_PRODUCTION", "Seri Üretim", "Mass Production", "Toplam 1.000 adet sağlam ürün üret.", "Produce 1,000 good units in total."),
            new AchievementDefinition("ACH_INNOVATOR", "Yenilikçi", "Innovator", "AR-GE ile yeni bir ürün keşfet.", "Discover a new product via R&D."),
            new AchievementDefinition("ACH_PERFECTIONIST", "Mükemmeliyetçi", "Perfectionist", "Bir ürünü ÜR-GE ile Seviye 5'e yükselt.", "Upgrade any product to Level 5."),
            new AchievementDefinition("ACH_HALF_MILLION", "Yarım Milyonluk Dev", "Half-Million Giant", "500.000 $ şirket değerine ulaş.", "Reach $500,000 company valuation."),
            new AchievementDefinition("ACH_DEBT_FREE", "Temiz Sicil", "Debt Free", "Bir banka kredisini tamamen ödeyip kapat.", "Pay off a bank loan in full."),
            new AchievementDefinition("ACH_MULTI_SITE", "Sanayi Zinciri", "Industrial Chain", "2. bağımsız fabrikayı aç.", "Open a 2nd independent factory."),
            new AchievementDefinition("ACH_RETAIL_SUCCESS", "Mağaza Başarısı", "Showroom Success", "Fabrika Mağazasından 25.000 $+ gelir elde et.", "Earn $25,000+ from your Factory Retail Store."),
            new AchievementDefinition("ACH_STRIKE_SURVIVOR", "Kriz Yöneticisi", "Crisis Negotiator", "Fabrika genelinde bir grevi başarıyla çöz.", "Resolve a factory-wide strike."),
            new AchievementDefinition("ACH_MARKET_LEADER", "Sektör Lideri", "Industry #1", "Rakip liderlik tablosunda #1 sıraya yüksel.", "Reach Rank #1 on the Competitor Leaderboard.")
        };

        private readonly bool _usePlayerPrefs;
        private readonly HashSet<string> _unlockedIds = new HashSet<string>();

        public event Action<AchievementDefinition> OnAchievementUnlocked;

        public IReadOnlyList<AchievementDefinition> All => CatalogDefs;
        public int UnlockedCount => _unlockedIds.Count;
        public int TotalCount => CatalogDefs.Length;

        public AchievementTracker(bool usePlayerPrefs = true)
        {
            _usePlayerPrefs = usePlayerPrefs;
            if (_usePlayerPrefs)
            {
                LoadFromPlayerPrefs();
            }
        }

        public bool IsUnlocked(string achievementId) => !string.IsNullOrEmpty(achievementId) && _unlockedIds.Contains(achievementId);

        public void LoadFromPlayerPrefs()
        {
            _unlockedIds.Clear();
            for (int i = 0; i < CatalogDefs.Length; i++)
            {
                string id = CatalogDefs[i].Id;
                if (PlayerPrefs.GetInt(PrefPrefix + id, 0) == 1)
                {
                    _unlockedIds.Add(id);
                }
            }
        }

        public List<AchievementDefinition> Evaluate(AchievementEvaluationSnapshot s)
        {
            var newly = new List<AchievementDefinition>();
            TryUnlock("ACH_FIRST_FACTORY", s.AllStarterBuildingsCompleted, newly);
            TryUnlock("ACH_FIRST_DELIVERY", s.TotalDeliveries >= 1, newly);
            TryUnlock("ACH_FULL_CREW", s.TotalStaffCount >= 15, newly);
            TryUnlock("ACH_MASS_PRODUCTION", s.TotalUnitsProduced >= 1_000, newly);
            TryUnlock("ACH_INNOVATOR", s.HasDiscoveredRndProduct, newly);
            TryUnlock("ACH_PERFECTIONIST", s.MaxProductLevel >= 5, newly);
            TryUnlock("ACH_HALF_MILLION", s.CompanyValue >= 500_000, newly);
            TryUnlock("ACH_DEBT_FREE", s.ClosedLoanCount >= 1, newly);
            TryUnlock("ACH_MULTI_SITE", s.FactorySiteCount >= 2, newly);
            TryUnlock("ACH_RETAIL_SUCCESS", s.TotalRetailRevenue >= 25_000, newly);
            TryUnlock("ACH_STRIKE_SURVIVOR", s.TotalStrikesResolved >= 1, newly);
            TryUnlock("ACH_MARKET_LEADER", s.PlayerRank == 1 && s.TotalDeliveries >= 1, newly);
            return newly;
        }

        private void TryUnlock(string id, bool condition, List<AchievementDefinition> newlyUnlocked)
        {
            if (!condition || _unlockedIds.Contains(id)) return;
            _unlockedIds.Add(id);

            if (_usePlayerPrefs)
            {
                PlayerPrefs.SetInt(PrefPrefix + id, 1);
                PlayerPrefs.Save();
            }

            for (int i = 0; i < CatalogDefs.Length; i++)
            {
                if (CatalogDefs[i].Id == id)
                {
                    newlyUnlocked.Add(CatalogDefs[i]);
                    OnAchievementUnlocked?.Invoke(CatalogDefs[i]);
                    break;
                }
            }
        }
    }
}
