using System;
using System.Collections.Generic;
using FactoryTycoon.Core;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// 7-stage construction visual progression matching Docs/ArtStyle.md:
    /// 0-15% Barriers -> 15-30% Foundation -> 30-50% SteelColumns -> 50-70% Walls ->
    /// 70-85% RoofAndWindows -> 85-95% IndustrialDetails -> 95-100% ScaffoldingRemoval -> Completed.
    /// </summary>
    public enum ConstructionStage
    {
        Barriers = 0,
        Foundation = 1,
        SteelColumns = 2,
        Walls = 3,
        RoofAndWindows = 4,
        IndustrialDetails = 5,
        ScaffoldingRemoval = 6,
        Completed = 7
    }

    public sealed class ConstructionRecord
    {
        public string InstanceId { get; }
        public string DefinitionId { get; }
        public int TotalTicksRequired { get; }
        public int ElapsedTicks { get; private set; }
        public ConstructionStage Stage { get; private set; }

        public bool IsCompleted => Stage == ConstructionStage.Completed;
        public float Progress01 => TotalTicksRequired <= 0 ? 1f : Math.Clamp((float)ElapsedTicks / TotalTicksRequired, 0f, 1f);
        public int ProgressPercent => (int)Math.Floor(Progress01 * 100f);
        public double RemainingDays => TotalTicksRequired <= 0
            ? 0.0
            : Math.Max(0.0, (double)(TotalTicksRequired - ElapsedTicks) / SimulationClock.TicksPerDay);

        public ConstructionRecord(string instanceId, string definitionId, int buildDurationDays)
        {
            InstanceId = instanceId;
            DefinitionId = definitionId;
            TotalTicksRequired = Math.Max(1, buildDurationDays) * SimulationClock.TicksPerDay;
            ElapsedTicks = 0;
            Stage = ConstructionStage.Barriers;
        }

        public bool AdvanceOneTick(out ConstructionStage previousStage)
        {
            previousStage = Stage;
            if (IsCompleted)
            {
                return false;
            }

            ElapsedTicks++;
            if (ElapsedTicks >= TotalTicksRequired)
            {
                ElapsedTicks = TotalTicksRequired;
                Stage = ConstructionStage.Completed;
                return Stage != previousStage;
            }

            Stage = EvaluateStage(Progress01);
            return Stage != previousStage;
        }

        public static ConstructionStage EvaluateStage(float progress01)
        {
            if (progress01 >= 1f) return ConstructionStage.Completed;
            if (progress01 >= 0.95f) return ConstructionStage.ScaffoldingRemoval;
            if (progress01 >= 0.85f) return ConstructionStage.IndustrialDetails;
            if (progress01 >= 0.70f) return ConstructionStage.RoofAndWindows;
            if (progress01 >= 0.50f) return ConstructionStage.Walls;
            if (progress01 >= 0.30f) return ConstructionStage.SteelColumns;
            if (progress01 >= 0.15f) return ConstructionStage.Foundation;
            return ConstructionStage.Barriers;
        }

        public static string GetStageDisplayNameTr(ConstructionStage stage)
        {
            return stage switch
            {
                ConstructionStage.Barriers => Loc.Bi("Şantiye Bariyerleri", "Site Barriers"),
                ConstructionStage.Foundation => Loc.Bi("Zemin ve Temel", "Foundation"),
                ConstructionStage.SteelColumns => Loc.Bi("Çelik Kolonlar", "Steel Columns"),
                ConstructionStage.Walls => Loc.Bi("Dış Duvarlar", "Exterior Walls"),
                ConstructionStage.RoofAndWindows => Loc.Bi("Çatı ve Camlar", "Roof & Windows"),
                ConstructionStage.IndustrialDetails => Loc.Bi("Havalandırma ve Detaylar", "Industrial Details"),
                ConstructionStage.ScaffoldingRemoval => Loc.Bi("İskele Sökümü", "Scaffolding Removal"),
                ConstructionStage.Completed => Loc.Bi("Faaliyette", "Operational"),
                _ => string.Empty
            };
        }
    }

    /// <summary>
    /// Tracks parallel calendar-day construction for all placed buildings.
    /// Driven strictly by SimulationClock.OnSimulationTick (calendar days, weekends included).
    /// </summary>
    public sealed class BuildingConstructionTracker
    {
        private readonly Dictionary<string, ConstructionRecord> _records = new Dictionary<string, ConstructionRecord>();
        private readonly List<string> _activeIds = new List<string>();

        public event Action<ConstructionRecord> OnStageChanged;
        public event Action<ConstructionRecord> OnCompleted;
        public event Action OnTickProgressed;

        public int ActiveCount => _activeIds.Count;
        public IReadOnlyDictionary<string, ConstructionRecord> Records => _records;

        public ConstructionRecord Register(string instanceId, string definitionId, int buildDurationDays)
        {
            var record = new ConstructionRecord(instanceId, definitionId, buildDurationDays);
            _records[instanceId] = record;
            _activeIds.Add(instanceId);
            return record;
        }

        public bool Unregister(string instanceId)
        {
            _activeIds.Remove(instanceId);
            return _records.Remove(instanceId);
        }

        public bool TryGetRecord(string instanceId, out ConstructionRecord record)
        {
            return _records.TryGetValue(instanceId, out record);
        }

        /// <summary>
        /// Advances all in-progress buildings by 1 calendar tick (10 game minutes).
        /// </summary>
        public void AdvanceTick()
        {
            if (_activeIds.Count == 0)
            {
                return;
            }

            for (int i = _activeIds.Count - 1; i >= 0; i--)
            {
                string id = _activeIds[i];
                if (!_records.TryGetValue(id, out var record))
                {
                    _activeIds.RemoveAt(i);
                    continue;
                }

                bool stageChanged = record.AdvanceOneTick(out _);
                if (stageChanged)
                {
                    OnStageChanged?.Invoke(record);
                }

                if (record.IsCompleted)
                {
                    _activeIds.RemoveAt(i);
                    OnCompleted?.Invoke(record);
                }
            }

            OnTickProgressed?.Invoke();
        }
    }
}
