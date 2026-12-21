using System;

namespace FactoryTycoon.Grid
{
    [Serializable]
    public readonly struct GridCoord : IEquatable<GridCoord>
    {
        public int X { get; }
        public int Z { get; }

        public GridCoord(int x, int z)
        {
            X = x;
            Z = z;
        }

        public static GridCoord operator +(GridCoord a, GridCoord b) => new GridCoord(a.X + b.X, a.Z + b.Z);
        public static GridCoord operator -(GridCoord a, GridCoord b) => new GridCoord(a.X - b.X, a.Z - b.Z);
        public static bool operator ==(GridCoord a, GridCoord b) => a.Equals(b);
        public static bool operator !=(GridCoord a, GridCoord b) => !a.Equals(b);

        public bool Equals(GridCoord other) => X == other.X && Z == other.Z;
        public override bool Equals(object obj) => obj is GridCoord other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Z);
        public override string ToString() => $"({X}, {Z})";
    }
}
