using System;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    public enum BuildingRotation
    {
        Deg0 = 0,
        Deg90 = 90,
        Deg180 = 180,
        Deg270 = 270
    }

    [Serializable]
    public struct BuildingFootprint : IEquatable<BuildingFootprint>
    {
        [Min(1)] public int Width;
        [Min(1)] public int Depth;

        public BuildingFootprint(int width, int depth)
        {
            Width = Mathf.Max(1, width);
            Depth = Mathf.Max(1, depth);
        }

        public int CellCount => Width * Depth;

        public BuildingFootprint GetRotated(BuildingRotation rotation)
        {
            return rotation == BuildingRotation.Deg90 || rotation == BuildingRotation.Deg270
                ? new BuildingFootprint(Depth, Width)
                : new BuildingFootprint(Width, Depth);
        }

        public static BuildingRotation RotateClockwise(BuildingRotation current)
        {
            return current switch
            {
                BuildingRotation.Deg0 => BuildingRotation.Deg90,
                BuildingRotation.Deg90 => BuildingRotation.Deg180,
                BuildingRotation.Deg180 => BuildingRotation.Deg270,
                _ => BuildingRotation.Deg0
            };
        }

        public bool Equals(BuildingFootprint other) => Width == other.Width && Depth == other.Depth;
        public override bool Equals(object obj) => obj is BuildingFootprint other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Width, Depth);
        public override string ToString() => $"{Width}x{Depth}";
    }
}
