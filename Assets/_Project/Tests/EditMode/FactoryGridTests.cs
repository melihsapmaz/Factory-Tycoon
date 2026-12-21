using System.Collections.Generic;
using FactoryTycoon.Grid;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public sealed class FactoryGridTests
    {
        [Test]
        public void StarterGrid_Has16OwnedCells_AndZeroOccupied()
        {
            var grid = new FactoryGrid(4, 4);

            Assert.That(grid.OwnedCellCount, Is.EqualTo(16));
            Assert.That(grid.OccupiedCellCount, Is.EqualTo(0));
            Assert.That(grid.IsCellOwned(new GridCoord(0, 0)), Is.True);
            Assert.That(grid.IsCellOwned(new GridCoord(3, 3)), Is.True);
            Assert.That(grid.IsCellOwned(new GridCoord(4, 0)), Is.False);
        }

        [Test]
        public void StarterFourBuildings_FitExactlyInto4x4Parcel()
        {
            var grid = new FactoryGrid(4, 4);

            // Production 2x4 at (0,0), Admin 2x2 at (2,2), Raw 2x1 at (2,1), Shipping 2x1 at (2,0)
            Assert.That(grid.TryPlace("production", new GridCoord(0, 0), new BuildingFootprint(2, 4), BuildingRotation.Deg0, out _), Is.True);
            Assert.That(grid.TryPlace("admin_office", new GridCoord(2, 2), new BuildingFootprint(2, 2), BuildingRotation.Deg0, out _), Is.True);
            Assert.That(grid.TryPlace("raw_warehouse", new GridCoord(2, 1), new BuildingFootprint(2, 1), BuildingRotation.Deg0, out _), Is.True);
            Assert.That(grid.TryPlace("shipping_warehouse", new GridCoord(2, 0), new BuildingFootprint(2, 1), BuildingRotation.Deg0, out _), Is.True);

            Assert.That(grid.OccupiedCellCount, Is.EqualTo(16));
            Assert.That(grid.Buildings.Count, Is.EqualTo(4));
        }

        [Test]
        public void Rotation90_FlipsFootprint_AndRejectsOverlapOrOutOfBounds()
        {
            var grid = new FactoryGrid(4, 4);

            // 2x4 rotated 90 deg becomes 4x2 -> fits at (0,0)
            Assert.That(grid.TryPlace("production", new GridCoord(0, 0), new BuildingFootprint(2, 4), BuildingRotation.Deg90, out _), Is.True);

            // Overlapping cell (3,1) must fail
            Assert.That(grid.CanPlace(new GridCoord(3, 1), new BuildingFootprint(1, 1), BuildingRotation.Deg0), Is.False);

            // Out of bounds at (1,2) with 4x2 must fail
            Assert.That(grid.CanPlace(new GridCoord(1, 2), new BuildingFootprint(2, 4), BuildingRotation.Deg90), Is.False);
        }

        [Test]
        public void CanFitAfterPlacement_DetectsSoftLockOnStarter4x4()
        {
            var grid = new FactoryGrid(4, 4);
            var remaining = new List<BuildingFootprint>
            {
                new BuildingFootprint(2, 2), // Admin Office
                new BuildingFootprint(2, 1), // Raw Warehouse
                new BuildingFootprint(2, 1)  // Shipping Warehouse
            };

            // Placing 2x4 right down the middle at x=1 leaves two 1x4 strips -> 2x2 Admin Office CANNOT fit!
            bool badPlacementAllowed = grid.CanFitAfterPlacement(
                new GridCoord(1, 0),
                new BuildingFootprint(2, 4),
                BuildingRotation.Deg0,
                remaining);

            // Placing 2x4 on the left edge at x=0 leaves a 2x4 area -> all 3 remaining buildings fit!
            bool goodPlacementAllowed = grid.CanFitAfterPlacement(
                new GridCoord(0, 0),
                new BuildingFootprint(2, 4),
                BuildingRotation.Deg0,
                remaining);

            Assert.That(badPlacementAllowed, Is.False);
            Assert.That(goodPlacementAllowed, Is.True);
        }

        [Test]
        public void UnlockParcel_ExpandsGridByAdjacent2x4()
        {
            var grid = new FactoryGrid(4, 4);
            int added = grid.UnlockParcel(new GridCoord(4, 0), 2, 4);

            Assert.That(added, Is.EqualTo(8));
            Assert.That(grid.OwnedCellCount, Is.EqualTo(24));
            Assert.That(grid.CanPlace(new GridCoord(4, 0), new BuildingFootprint(2, 2), BuildingRotation.Deg0), Is.True);
        }
    }
}
