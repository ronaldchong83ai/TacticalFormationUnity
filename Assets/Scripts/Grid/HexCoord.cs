using System.Collections.Generic;
using UnityEngine;

namespace TacticalFormation.Grid
{
    /// <summary>
    /// Axial coordinate system for hex grid (flat-top hexes).
    /// q = column, r = row
    /// </summary>
    [System.Serializable]
    public struct HexCoord : System.IEquatable<HexCoord>
    {
        public int q;
        public int r;

        public HexCoord(int q, int r) { this.q = q; this.r = r; }

        public static HexCoord zero => new HexCoord(0, 0);

        public static HexCoord operator +(HexCoord a, HexCoord b) => new HexCoord(a.q + b.q, a.r + b.r);
        public static HexCoord operator -(HexCoord a, HexCoord b) => new HexCoord(a.q - b.q, a.r - b.r);

        public static bool operator ==(HexCoord a, HexCoord b) => a.Equals(b);
        public static bool operator !=(HexCoord a, HexCoord b) => !a.Equals(b);

        public override bool Equals(object obj) => obj is HexCoord other && Equals(other);
        public bool Equals(HexCoord other) => q == other.q && r == other.r;
        public override int GetHashCode() => q * 73856093 ^ r * 19349663;
        public override string ToString() => $"({q},{r})";

        /// <summary>
        /// Manhattan distance for square grid.
        /// </summary>
        public static int Distance(HexCoord a, HexCoord b)
        {
            return Mathf.Abs(a.q - b.q) + Mathf.Abs(a.r - b.r);
        }
    }
}
