using System;
using System.Collections.Generic;

namespace FactoryTycoon.Grid
{
    public sealed class PlacedBuilding
    {
        public string InstanceId { get; }
        public string DefinitionId { get; }
        public GridCoord Origin { get; }
        public BuildingRotation Rotation { get; }
        public BuildingFootprint BaseFootprint { get; }
        public BuildingFootprint RotatedFootprint { get; }

        public PlacedBuilding(
            string instanceId,
            string definitionId,
            GridCoord origin,
            BuildingRotation rotation,
            BuildingFootprint baseFootprint)
        {
            InstanceId = instanceId;
            DefinitionId = definitionId;
            Origin = origin;
            Rotation = rotation;
            BaseFootprint = baseFootprint;
            RotatedFootprint = baseFootprint.GetRotated(rotation);
        }

        public IEnumerable<GridCoord> GetOccupiedCells()
        {
            for (int x = 0; x < RotatedFootprint.Width; x++)
            {
                for (int z = 0; z < RotatedFootprint.Depth; z++)
                {
                    yield return new GridCoord(Origin.X + x, Origin.Z + z);
                }
            }
        }
    }

    public sealed class FactoryGrid
    {
        private readonly HashSet<GridCoord> _ownedCells = new HashSet<GridCoord>();
        private readonly Dictionary<GridCoord, string> _occupiedCells = new Dictionary<GridCoord, string>();
        private readonly Dictionary<string, PlacedBuilding> _buildings = new Dictionary<string, PlacedBuilding>();
        private int _nextInstanceCounter = 1;

        public event Action<GridCoord> OnCellUnlocked;
        public event Action<PlacedBuilding> OnBuildingPlaced;
        public event Action<PlacedBuilding> OnBuildingRemoved;

        public int OwnedCellCount => _ownedCells.Count;
        public int OccupiedCellCount => _occupiedCells.Count;
        public IReadOnlyCollection<GridCoord> OwnedCells => _ownedCells;
        public IReadOnlyDictionary<string, PlacedBuilding> Buildings => _buildings;

        public FactoryGrid(int starterWidth = 7, int starterDepth = 7)
        {
            UnlockParcel(new GridCoord(0, 0), starterWidth, starterDepth);
        }

        public int UnlockParcel(GridCoord origin, int width, int depth)
        {
            int added = 0;
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < depth; z++)
                {
                    var coord = new GridCoord(origin.X + x, origin.Z + z);
                    if (_ownedCells.Add(coord))
                    {
                        added++;
                        OnCellUnlocked?.Invoke(coord);
                    }
                }
            }
            return added;
        }

        public bool IsCellOwned(GridCoord coord) => _ownedCells.Contains(coord);
        public bool IsCellOccupied(GridCoord coord) => _occupiedCells.ContainsKey(coord);

        public bool CanPlace(GridCoord origin, BuildingFootprint footprint, BuildingRotation rotation)
        {
            var rotated = footprint.GetRotated(rotation);
            for (int x = 0; x < rotated.Width; x++)
            {
                for (int z = 0; z < rotated.Depth; z++)
                {
                    var cell = new GridCoord(origin.X + x, origin.Z + z);
                    if (!_ownedCells.Contains(cell) || _occupiedCells.ContainsKey(cell))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        public bool TryPlace(
            string definitionId,
            GridCoord origin,
            BuildingFootprint footprint,
            BuildingRotation rotation,
            out PlacedBuilding placed)
        {
            if (!CanPlace(origin, footprint, rotation))
            {
                placed = null;
                return false;
            }

            string instanceId = $"b_{_nextInstanceCounter++:D4}";
            placed = new PlacedBuilding(instanceId, definitionId, origin, rotation, footprint);
            _buildings[instanceId] = placed;

            foreach (var cell in placed.GetOccupiedCells())
            {
                _occupiedCells[cell] = instanceId;
            }

            OnBuildingPlaced?.Invoke(placed);
            return true;
        }

        public bool TryRemove(string instanceId, out PlacedBuilding removed)
        {
            if (!_buildings.TryGetValue(instanceId, out removed))
            {
                return false;
            }

            foreach (var cell in removed.GetOccupiedCells())
            {
                _occupiedCells.Remove(cell);
            }

            _buildings.Remove(instanceId);
            OnBuildingRemoved?.Invoke(removed);
            return true;
        }

        public bool TryMove(string instanceId, GridCoord newOrigin, BuildingRotation newRotation)
        {
            if (!_buildings.TryGetValue(instanceId, out var existing))
            {
                return false;
            }

            foreach (var cell in existing.GetOccupiedCells())
            {
                _occupiedCells.Remove(cell);
            }

            bool canPlace = CanPlace(newOrigin, existing.BaseFootprint, newRotation);
            if (!canPlace)
            {
                foreach (var cell in existing.GetOccupiedCells())
                {
                    _occupiedCells[cell] = instanceId;
                }
                return false;
            }

            var moved = new PlacedBuilding(
                instanceId,
                existing.DefinitionId,
                newOrigin,
                newRotation,
                existing.BaseFootprint);

            _buildings[instanceId] = moved;
            foreach (var cell in moved.GetOccupiedCells())
            {
                _occupiedCells[cell] = instanceId;
            }

            OnBuildingRemoved?.Invoke(existing);
            OnBuildingPlaced?.Invoke(moved);
            return true;
        }

        /// <summary>
        /// Checks whether placing a candidate building still leaves enough contiguous space
        /// for all remaining required starter buildings (prevents soft-locking the 4x4 starter parcel).
        /// </summary>
        public bool CanFitAfterPlacement(
            GridCoord candidateOrigin,
            BuildingFootprint candidateFootprint,
            BuildingRotation candidateRotation,
            IReadOnlyList<BuildingFootprint> remainingRequired)
        {
            if (!CanPlace(candidateOrigin, candidateFootprint, candidateRotation))
            {
                return false;
            }

            if (remainingRequired == null || remainingRequired.Count == 0)
            {
                return true;
            }

            var freeCells = new HashSet<GridCoord>();
            foreach (var cell in _ownedCells)
            {
                if (!_occupiedCells.ContainsKey(cell))
                {
                    freeCells.Add(cell);
                }
            }

            var rotatedCandidate = candidateFootprint.GetRotated(candidateRotation);
            for (int x = 0; x < rotatedCandidate.Width; x++)
            {
                for (int z = 0; z < rotatedCandidate.Depth; z++)
                {
                    freeCells.Remove(new GridCoord(candidateOrigin.X + x, candidateOrigin.Z + z));
                }
            }

            int neededCells = 0;
            for (int i = 0; i < remainingRequired.Count; i++)
            {
                neededCells += remainingRequired[i].CellCount;
            }

            if (freeCells.Count < neededCells)
            {
                return false;
            }

            return SolvePacking(freeCells, remainingRequired, 0);
        }

        private static bool SolvePacking(
            HashSet<GridCoord> freeCells,
            IReadOnlyList<BuildingFootprint> shapes,
            int index)
        {
            if (index >= shapes.Count)
            {
                return true;
            }

            var shape = shapes[index];
            var orientations = shape.Width == shape.Depth
                ? new[] { BuildingRotation.Deg0 }
                : new[] { BuildingRotation.Deg0, BuildingRotation.Deg90 };

            var snapshot = new List<GridCoord>(freeCells);
            foreach (var origin in snapshot)
            {
                foreach (var rot in orientations)
                {
                    var rotated = shape.GetRotated(rot);
                    if (!CanFitInSet(freeCells, origin, rotated))
                    {
                        continue;
                    }

                    SetCells(freeCells, origin, rotated, remove: true);
                    if (SolvePacking(freeCells, shapes, index + 1))
                    {
                        return true;
                    }
                    SetCells(freeCells, origin, rotated, remove: false);
                }
            }

            return false;
        }

        private static bool CanFitInSet(HashSet<GridCoord> freeCells, GridCoord origin, BuildingFootprint rotated)
        {
            for (int x = 0; x < rotated.Width; x++)
            {
                for (int z = 0; z < rotated.Depth; z++)
                {
                    if (!freeCells.Contains(new GridCoord(origin.X + x, origin.Z + z)))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static void SetCells(HashSet<GridCoord> freeCells, GridCoord origin, BuildingFootprint rotated, bool remove)
        {
            for (int x = 0; x < rotated.Width; x++)
            {
                for (int z = 0; z < rotated.Depth; z++)
                {
                    var cell = new GridCoord(origin.X + x, origin.Z + z);
                    if (remove)
                    {
                        freeCells.Remove(cell);
                    }
                    else
                    {
                        freeCells.Add(cell);
                    }
                }
            }
        }
    }
}
