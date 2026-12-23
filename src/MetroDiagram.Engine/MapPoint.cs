using System;

namespace MetroDiagram.Engine
{
    /// <summary>A position on the map sheet, shared by the layout passes both renderers use.</summary>
    public readonly struct MapPoint : IEquatable<MapPoint>
    {
        public MapPoint(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double X { get; }

        public double Y { get; }

        public bool Equals(MapPoint other) => X.Equals(other.X) && Y.Equals(other.Y);

        public override bool Equals(object? obj) => obj is MapPoint other && Equals(other);

        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Y.GetHashCode();
    }
}
