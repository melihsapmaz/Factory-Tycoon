using System;
using System.Collections.Generic;
using FactoryTycoon.Core;

namespace FactoryTycoon.Simulation
{
    public enum ResearchKind
    {
        RndNewProduct = 0,       // AR-GE: unlocks a new product family
        ProductLevelUpgrade = 1  // ÜR-GE: upgrades an unlocked product family (Level 1 -> 5)
    }

    public sealed class ResearchProject
    {
        public string ProjectId { get; }
        public ResearchKind Kind { get; }
        public string TargetProductId { get; }
        public int TargetLevel { get; }
        public int TotalTicksRequired { get; }
        public int ElapsedTicks { get; private set; }

        public bool IsCompleted => ElapsedTicks >= TotalTicksRequired;
        public float Progress01 => TotalTicksRequired <= 0 ? 1f : Math.Clamp((float)ElapsedTicks / TotalTicksRequired, 0f, 1f);
        public int ProgressPercent => (int)Math.Floor(Progress01 * 100f);

        public ResearchProject(string projectId, ResearchKind kind, string targetProductId, int targetLevel, int durationDays)
        {
            ProjectId = projectId;
            Kind = kind;
            TargetProductId = targetProductId;
            TargetLevel = targetLevel;
            TotalTicksRequired = Math.Max(1, durationDays) * SimulationClock.TicksPerDay;
        }

        public bool AdvanceTick(int speedMultiplierTicks = 1)
        {
            if (IsCompleted) return false;
            ElapsedTicks = Math.Min(TotalTicksRequired, ElapsedTicks + Math.Max(1, speedMultiplierTicks));
            return IsCompleted;
        }
    }

    /// <summary>
    /// Company-wide shared AR-GE (new product discovery) and ÜR-GE (product level 1..5 upgrade) system.
    /// Rules per Docs/GDD.md Section 9.1:
    /// - Shared across all company factories; never researched twice.
    /// - Multiple labs can run distinct projects in parallel.
    /// - Selling/removing a lab never loses completed research.
    /// </summary>
    public sealed class ResearchSystem
    {
        private readonly HrAndResearchBalanceConfig _balance;
        private readonly HashSet<string> _unlockedProducts = new HashSet<string>();
        private readonly Dictionary<string, int> _productLevels = new Dictionary<string, int>();
        private readonly List<ResearchProject> _activeProjects = new List<ResearchProject>();

        public event Action<string> OnProductUnlocked;          // productId
        public event Action<string, int> OnProductLevelUpgraded; // (productId, newLevel)
        public event Action<ResearchProject> OnProjectStarted;

        public IReadOnlyCollection<string> UnlockedProducts => _unlockedProducts;
        public IReadOnlyList<ResearchProject> ActiveProjects => _activeProjects;

        public ResearchSystem(HrAndResearchBalanceConfig balance = null)
        {
            _balance = balance ?? HrAndResearchBalanceConfig.CreateDefault();
            // Starter pre-R&D products per FactoryBaskı.pdf & GDD.md
            UnlockStarterProduct(SimulationCatalog.ProductKettle);
            UnlockStarterProduct("prod_iron");
            UnlockStarterProduct(SimulationCatalog.ProductTable);
            UnlockStarterProduct("prod_chair");
        }

        public void UnlockStarterProduct(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return;
            _unlockedProducts.Add(productId);
            if (!_productLevels.ContainsKey(productId))
            {
                _productLevels[productId] = 1;
            }
        }

        public bool IsProductUnlocked(string productId) => _unlockedProducts.Contains(productId);

        public int GetProductLevel(string productId)
        {
            return _productLevels.TryGetValue(productId, out int lvl) ? lvl : 0;
        }

        public bool IsProductBeingResearched(string productId, ResearchKind kind)
        {
            for (int i = 0; i < _activeProjects.Count; i++)
            {
                if (_activeProjects[i].TargetProductId == productId && _activeProjects[i].Kind == kind)
                {
                    return true;
                }
            }
            return false;
        }

        public bool TryStartRndProject(
            string newProductId,
            CompanyFinances finances,
            int activeRndLabCount,
            out ResearchProject project,
            int? customDurationDays = null,
            int? customCost = null)
        {
            project = null;
            if (activeRndLabCount <= 0 || string.IsNullOrEmpty(newProductId)) return false;
            if (IsProductUnlocked(newProductId)) return false; // Never research same product twice!
            if (IsProductBeingResearched(newProductId, ResearchKind.RndNewProduct)) return false;
            if (CountActiveProjects(ResearchKind.RndNewProduct) >= activeRndLabCount) return false;

            int cost = customCost ?? _balance.DefaultRndProjectCost;
            if (!finances.TrySpend(cost, $"RndStart:{newProductId}")) return false;

            int days = customDurationDays ?? _balance.DefaultRndDurationDays;
            project = new ResearchProject($"rnd_{newProductId}", ResearchKind.RndNewProduct, newProductId, 1, days);
            _activeProjects.Add(project);
            OnProjectStarted?.Invoke(project);
            return true;
        }

        public bool TryStartProductUpgrade(
            string productId,
            CompanyFinances finances,
            int activeProductLabCount,
            out ResearchProject project,
            int? customDurationDays = null,
            int? customCost = null)
        {
            project = null;
            if (activeProductLabCount <= 0 || !IsProductUnlocked(productId)) return false;

            int currentLevel = GetProductLevel(productId);
            if (currentLevel >= _balance.MaxProductLevel) return false;
            if (IsProductBeingResearched(productId, ResearchKind.ProductLevelUpgrade)) return false;
            if (CountActiveProjects(ResearchKind.ProductLevelUpgrade) >= activeProductLabCount) return false;

            int cost = customCost ?? _balance.DefaultProductUpgradeCost;
            if (!finances.TrySpend(cost, $"UrgeStart:{productId}_Lv{currentLevel + 1}")) return false;

            int days = customDurationDays ?? _balance.DefaultProductUpgradeDurationDays;
            project = new ResearchProject($"urge_{productId}_v{currentLevel + 1}", ResearchKind.ProductLevelUpgrade, productId, currentLevel + 1, days);
            _activeProjects.Add(project);
            OnProjectStarted?.Invoke(project);
            return true;
        }

        public void AdvanceTick()
        {
            for (int i = _activeProjects.Count - 1; i >= 0; i--)
            {
                var proj = _activeProjects[i];
                if (proj.AdvanceTick())
                {
                    _activeProjects.RemoveAt(i);
                    if (proj.Kind == ResearchKind.RndNewProduct)
                    {
                        _unlockedProducts.Add(proj.TargetProductId);
                        _productLevels[proj.TargetProductId] = 1;
                        OnProductUnlocked?.Invoke(proj.TargetProductId);
                    }
                    else
                    {
                        _productLevels[proj.TargetProductId] = proj.TargetLevel;
                        OnProductLevelUpgraded?.Invoke(proj.TargetProductId, proj.TargetLevel);
                    }
                }
            }
        }

        private int CountActiveProjects(ResearchKind kind)
        {
            int count = 0;
            for (int i = 0; i < _activeProjects.Count; i++)
            {
                if (_activeProjects[i].Kind == kind) count++;
            }
            return count;
        }

        public void RestoreState(IEnumerable<string> unlockedProducts, Dictionary<string, int> productLevels)
        {
            _unlockedProducts.Clear();
            _productLevels.Clear();
            _activeProjects.Clear();

            if (unlockedProducts != null)
            {
                foreach (var p in unlockedProducts)
                {
                    if (!string.IsNullOrEmpty(p))
                    {
                        _unlockedProducts.Add(p);
                        _productLevels[p] = 1;
                    }
                }
            }

            if (productLevels != null)
            {
                foreach (var kvp in productLevels)
                {
                    if (!string.IsNullOrEmpty(kvp.Key))
                    {
                        _unlockedProducts.Add(kvp.Key);
                        _productLevels[kvp.Key] = Math.Clamp(kvp.Value, 1, _balance.MaxProductLevel);
                    }
                }
            }
        }
    }
}
