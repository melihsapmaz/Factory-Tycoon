using System;
using System.Collections.Generic;
using FactoryTycoon.Core;

namespace FactoryTycoon.Simulation
{
    public sealed class BuildingUpgradeTask
    {
        public string BuildingInstanceId { get; }
        public int FromLevel { get; }
        public int TargetLevel { get; }
        public int TotalTicksRequired { get; }
        public int ElapsedTicks { get; private set; }

        public bool IsCompleted => ElapsedTicks >= TotalTicksRequired;
        public float Progress01 => TotalTicksRequired <= 0 ? 1f : Math.Clamp((float)ElapsedTicks / TotalTicksRequired, 0f, 1f);
        public int ProgressPercent => (int)Math.Floor(Progress01 * 100f);

        public BuildingUpgradeTask(string buildingInstanceId, int fromLevel, int targetLevel, int durationDays, int elapsedTicks = 0)
        {
            BuildingInstanceId = buildingInstanceId;
            FromLevel = fromLevel;
            TargetLevel = targetLevel;
            TotalTicksRequired = Math.Max(1, durationDays) * SimulationClock.TicksPerDay;
            ElapsedTicks = Math.Clamp(elapsedTicks, 0, TotalTicksRequired);
        }

        public bool AdvanceTick()
        {
            if (IsCompleted) return false;
            ElapsedTicks = Math.Min(TotalTicksRequired, ElapsedTicks + 1);
            return IsCompleted;
        }
    }

    /// <summary>
    /// Tracks Level 1-5 upgrades for Production Buildings (2x4 footprint stays fixed).
    /// Rules per Docs/Balance.md Section 1.3:
    /// - Each level takes 3 calendar days (weekends included).
    /// - Existing machines continue producing uninterrupted during upgrades.
    /// - Machine slots scale: Lv1=2, Lv2=4, Lv3=6, Lv4=8, Lv5=10.
    /// </summary>
    public sealed class ProductionBuildingUpgradeSystem
    {
        private readonly ScalingAndLifecycleBalanceConfig _balance;
        private readonly Dictionary<string, int> _buildingLevels = new Dictionary<string, int>();
        private readonly Dictionary<string, BuildingUpgradeTask> _activeUpgrades = new Dictionary<string, BuildingUpgradeTask>();

        public event Action<BuildingUpgradeTask> OnUpgradeStarted;
        public event Action<string, int> OnUpgradeCompleted; // (buildingInstanceId, newLevel)

        public IReadOnlyDictionary<string, int> BuildingLevels => _buildingLevels;
        public IReadOnlyDictionary<string, BuildingUpgradeTask> ActiveUpgrades => _activeUpgrades;

        public ProductionBuildingUpgradeSystem(ScalingAndLifecycleBalanceConfig balance = null)
        {
            _balance = balance ?? ScalingAndLifecycleBalanceConfig.CreateDefault();
        }

        public int GetLevel(string buildingInstanceId)
        {
            if (string.IsNullOrEmpty(buildingInstanceId)) return 1;
            return _buildingLevels.TryGetValue(buildingInstanceId, out int lvl) ? lvl : 1;
        }

        public int GetMachineSlotCapacity(string buildingInstanceId)
        {
            return _balance.GetSlotsForLevel(GetLevel(buildingInstanceId));
        }

        public int GetTotalMachineSlotCapacity(IEnumerable<string> completedProductionBuildingIds)
        {
            int sum = 0;
            if (completedProductionBuildingIds == null) return 0;
            foreach (var id in completedProductionBuildingIds)
            {
                sum += GetMachineSlotCapacity(id);
            }
            return sum;
        }

        public bool IsUpgrading(string buildingInstanceId) =>
            !string.IsNullOrEmpty(buildingInstanceId) && _activeUpgrades.ContainsKey(buildingInstanceId);

        public bool TryGetActiveUpgrade(string buildingInstanceId, out BuildingUpgradeTask task) =>
            _activeUpgrades.TryGetValue(buildingInstanceId ?? string.Empty, out task);

        public int GetNextUpgradeCost(string buildingInstanceId, double priceIndex = 1.0)
        {
            int nextLvl = GetLevel(buildingInstanceId) + 1;
            if (nextLvl > _balance.MaxProductionBuildingLevel) return 0;
            int baseCost = _balance.GetUpgradeCostToLevel(nextLvl);
            return (int)Math.Round(baseCost * Math.Max(0.5, priceIndex));
        }

        public bool TryStartUpgrade(string buildingInstanceId, CompanyFinances finances, double priceIndex, out string reason)
        {
            reason = null;
            if (string.IsNullOrEmpty(buildingInstanceId))
            {
                reason = Loc.Bi("Geçersiz bina kimliği.", "Invalid building ID.");
                return false;
            }

            int current = GetLevel(buildingInstanceId);
            if (current >= _balance.MaxProductionBuildingLevel)
            {
                reason = Loc.Bi(
                    $"Üretim binası zaten maksimum seviyede (Seviye {_balance.MaxProductionBuildingLevel}).",
                    $"Production Hall is already at max level (Lv.{_balance.MaxProductionBuildingLevel}).");
                return false;
            }

            if (_activeUpgrades.ContainsKey(buildingInstanceId))
            {
                reason = Loc.Bi("Bu binada zaten devam eden bir seviye yükseltmesi var.", "An upgrade is already in progress on this building.");
                return false;
            }

            int target = current + 1;
            int cost = GetNextUpgradeCost(buildingInstanceId, priceIndex);
            if (finances != null && !finances.TrySpend(cost, $"UpgradeBuilding:{buildingInstanceId}:Lv{target}"))
            {
                reason = Loc.Bi(
                    $"Yükseltme için yetersiz nakit ({Loc.FormatCash(cost)} gerekli).",
                    $"Insufficient funds for upgrade ({Loc.FormatCash(cost)} required).");
                return false;
            }

            var task = new BuildingUpgradeTask(buildingInstanceId, current, target, _balance.UpgradeDurationDays);
            _activeUpgrades[buildingInstanceId] = task;
            OnUpgradeStarted?.Invoke(task);
            return true;
        }

        public void AdvanceTick()
        {
            if (_activeUpgrades.Count == 0) return;

            List<BuildingUpgradeTask> completed = null;
            foreach (var kvp in _activeUpgrades)
            {
                if (kvp.Value.AdvanceTick())
                {
                    completed ??= new List<BuildingUpgradeTask>();
                    completed.Add(kvp.Value);
                }
            }

            if (completed == null) return;
            for (int i = 0; i < completed.Count; i++)
            {
                var t = completed[i];
                _activeUpgrades.Remove(t.BuildingInstanceId);
                _buildingLevels[t.BuildingInstanceId] = t.TargetLevel;
                OnUpgradeCompleted?.Invoke(t.BuildingInstanceId, t.TargetLevel);
            }
        }

        public void RemoveBuilding(string buildingInstanceId)
        {
            if (string.IsNullOrEmpty(buildingInstanceId)) return;
            _buildingLevels.Remove(buildingInstanceId);
            _activeUpgrades.Remove(buildingInstanceId);
        }

        public void RestoreState(Dictionary<string, int> levels, List<BuildingUpgradeTask> activeTasks)
        {
            _buildingLevels.Clear();
            _activeUpgrades.Clear();
            if (levels != null)
            {
                foreach (var kvp in levels)
                {
                    _buildingLevels[kvp.Key] = Math.Clamp(kvp.Value, 1, _balance.MaxProductionBuildingLevel);
                }
            }

            if (activeTasks != null)
            {
                for (int i = 0; i < activeTasks.Count; i++)
                {
                    var t = activeTasks[i];
                    if (t != null && !t.IsCompleted) _activeUpgrades[t.BuildingInstanceId] = t;
                }
            }
        }

        public static string GetLevelArchitectureNameTr(int level)
        {
            return level switch
            {
                1 => Loc.Bi("Küçük Sanayi Atölyesi", "Small Industrial Workshop"),
                2 => Loc.Bi("Modern Üretim Atölyesi", "Modern Production Workshop"),
                3 => Loc.Bi("Orta Ölçekli Fabrika", "Mid-Scale Factory"),
                4 => Loc.Bi("Büyük Endüstriyel Tesis", "Large Industrial Plant"),
                _ => Loc.Bi("Gelişmiş Üretim Kompleksi", "Advanced Manufacturing Complex")
            };
        }
    }
}
