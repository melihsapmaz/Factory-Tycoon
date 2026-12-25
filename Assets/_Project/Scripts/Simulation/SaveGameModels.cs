using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FactoryTycoon.Simulation
{
    /// <summary>
    /// Versioned Save/Load snapshot root (SchemaVersion = 1) per Docs/Architecture.md Section 3.4.
    /// Uses flat JsonUtility-friendly DTO lists so manual and automatic saves are portable and deterministic.
    /// </summary>
    [Serializable]
    public sealed class SaveGameSnapshot
    {
        public int SchemaVersion = 1;
        public string SavedAtUtc;
        public string CompanyName;
        public int ActiveSector;
        public int ActiveDifficulty = 1;
        public int ActiveScenario;
        public bool IsEndlessMode;
        public int ConsecutiveInsolventDays;
        public bool IsSessionStarted;

        // Clock & Finances
        public int TotalDaysElapsed;
        public int CurrentHour;
        public int CurrentMinute;
        public int Cash;
        public int ParcelExpansionCount;

        // Bank Loan
        public bool HasActiveLoan;
        public int ActiveLoanTier;
        public int ActiveLoanPeriodsPaid;
        public int ActiveLoanTotalPaid;
        public int ActiveLoanRemainingPrincipal;
        public int ClosedLoanCount;
        public int TotalInterestPaid;

        // Progression & Prestige
        public int TotalDeliveries;
        public int OnTimeDeliveries;
        public int TotalUnitsProduced;
        public long TotalQualitySum;
        public int TotalRevenueEarned;
        public int CustomerSatisfactionScore;
        public bool HasExtraParcel;
        public bool IsRndUnlocked;
        public bool HasDiscoveredNewProduct;
        public bool IsStaffTrainingUnlocked;
        public List<string> CompletedMilestones = new List<string>();

        // Multi-Factory & Retail
        public bool IsAutomationPermanentlyUnlocked;
        public int TotalRetailUnitsSold;
        public int TotalRetailRevenue;
        public List<SavedFactorySite> Factories = new List<SavedFactorySite>();

        // Buildings & Upgrades
        public List<SavedBuildingRecord> Buildings = new List<SavedBuildingRecord>();

        // Machines & Contracts / Production Queue
        public List<SavedMachineRecord> Machines = new List<SavedMachineRecord>();
        public List<SavedContractRecord> Contracts = new List<SavedContractRecord>();
        public List<SavedStockOrderRecord> StockOrders = new List<SavedStockOrderRecord>();

        // HR & Services
        public double AnnualPriceIndex = 1.0;
        public List<SavedEmployeeRecord> Employees = new List<SavedEmployeeRecord>();
        public List<int> ActiveServices = new List<int>();

        // Research
        public List<string> UnlockedProducts = new List<string>();
        public List<SavedProductLevel> ProductLevels = new List<SavedProductLevel>();

        // Warehouses (available unreserved stock)
        public List<SavedInventoryItem> RawStock = new List<SavedInventoryItem>();
        public List<SavedInventoryItem> ShippingStock = new List<SavedInventoryItem>();

        // Analytics History (Charts)
        public List<DailyHistorySample> DailyHistory = new List<DailyHistorySample>();
        public List<PeriodHistorySample> PeriodHistory = new List<PeriodHistorySample>();
    }

    [Serializable]
    public sealed class SavedFactorySite
    {
        public string FactoryId;
        public string Name;
        public int DistanceFromCenterKm;
        public int LandPurchasePrice;
        public bool IsAutomated;
        public int AutomationSpendCap;
        public int PlotOriginX;
        public int PlotOriginZ;
        public int PlotWidth;
        public int PlotDepth;
        public string PlotSlotId;
    }

    [Serializable]
    public sealed class SavedMachineRecord
    {
        public string InstanceId;
        public string SpecId;
        public bool IsPausedByPlayer;
    }

    [Serializable]
    public sealed class SavedContractRecord
    {
        public string ContractId;
        public string CustomerName;
        public string ProductId;
        public int ProductLevel;
        public int Quantity;
        public int MinQuality;
        public int UnitSellPrice;
        public int DeadlineDay;
        public bool IsDelivered;
        public string OrderId;
        public int ProducedGoodCount;
        public int DefectiveCount;
        public int QualitySum;
    }

    [Serializable]
    public sealed class SavedStockOrderRecord
    {
        public string OrderId;
        public string ProductId;
        public int ProductLevel;
        public int TargetGoodQuantity;
        public int ProducedGoodCount;
        public int DefectiveCount;
        public int QualitySum;
    }

    [Serializable]
    public sealed class SavedBuildingRecord
    {
        public string InstanceId;
        public string DefinitionId;
        public int OriginX;
        public int OriginZ;
        public int RotationDeg;
        public bool IsCompleted;
        public int Level = 1;
    }

    [Serializable]
    public sealed class SavedEmployeeRecord
    {
        public string Id;
        public string FullName;
        public int Role;
        public string FactoryId;
        public int AgeYears;
        public int ServiceDays;
        public double ActiveWorkedHours;
        public int PeriodSalary;
        public int Happiness;
        public int Loyalty;
        public int Resilience;
        public int Intelligence;
        public int PrimarySkill;
        public int SecondarySkill;
        public int TertiarySkill;
    }

    [Serializable]
    public sealed class SavedProductLevel
    {
        public string ProductId;
        public int Level;
    }

    [Serializable]
    public sealed class SavedInventoryItem
    {
        public string ItemId;
        public int Quantity;
        public int UnitVolume;
        public int UnitCost;
    }

    [Serializable]
    public sealed class SaveSlotSummary
    {
        public string SlotId;
        public bool Exists;
        public bool IsReadOnlySave;
        public string CompanyName;
        public int DayNumber;
        public int Cash;
        public int DifficultyTier;
        public string SavedAtUtc;
    }

    public static class SaveGameSerializer
    {
        public const int CurrentSchemaVersion = 1;
        public static readonly string[] AllSaveSlots = { "autosave", "quicksave", "slot1", "slot2", "slot3" };

        public static string ToJson(SaveGameSnapshot snapshot, bool prettyPrint = true)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            snapshot.SchemaVersion = CurrentSchemaVersion;
            if (string.IsNullOrEmpty(snapshot.SavedAtUtc))
            {
                snapshot.SavedAtUtc = DateTime.UtcNow.ToString("O");
            }
            return JsonUtility.ToJson(snapshot, prettyPrint);
        }

        public static SaveGameSnapshot FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            var data = JsonUtility.FromJson<SaveGameSnapshot>(json);
            if (data == null || data.SchemaVersion <= 0) return null;
            return data;
        }

        public static string GetDefaultSavePath(string slotName = "quicksave")
        {
            string safeSlot = string.IsNullOrWhiteSpace(slotName) ? "quicksave" : slotName.Trim();
            string dir = Path.Combine(Application.persistentDataPath, "Saves");
            return Path.Combine(dir, $"{safeSlot}.json");
        }

        public static bool SaveToFile(SaveGameSnapshot snapshot, string filePath)
        {
            try
            {
                string dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = ToJson(snapshot, prettyPrint: true);
                File.WriteAllText(filePath, json);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool TryLoadFromFile(string filePath, out SaveGameSnapshot snapshot)
        {
            snapshot = null;
            try
            {
                if (!File.Exists(filePath)) return false;
                string json = File.ReadAllText(filePath);
                snapshot = FromJson(json);
                return snapshot != null;
            }
            catch
            {
                snapshot = null;
                return false;
            }
        }

        public static bool DeleteSaveFile(string filePath)
        {
            try
            {
                if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return false;
                File.Delete(filePath);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static List<SaveSlotSummary> ListAllSlotSummaries()
        {
            var list = new List<SaveSlotSummary>(AllSaveSlots.Length);
            for (int i = 0; i < AllSaveSlots.Length; i++)
            {
                string slotId = AllSaveSlots[i];
                string path = GetDefaultSavePath(slotId);
                bool exists = TryLoadFromFile(path, out var snap);
                list.Add(new SaveSlotSummary
                {
                    SlotId = slotId,
                    Exists = exists,
                    IsReadOnlySave = slotId == "autosave",
                    CompanyName = exists ? snap.CompanyName : string.Empty,
                    DayNumber = exists ? snap.TotalDaysElapsed + 1 : 0,
                    Cash = exists ? snap.Cash : 0,
                    DifficultyTier = exists ? snap.ActiveDifficulty : 1,
                    SavedAtUtc = exists ? snap.SavedAtUtc : string.Empty
                });
            }
            return list;
        }
    }
}
