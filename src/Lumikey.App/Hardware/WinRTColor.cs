using System.Runtime.InteropServices;

// CsWinRT erzeugt Windows.UI.Color nur zusammen mit dem ganzen Namespace Windows.UI.
// Die Farbe ist ein einfacher Wert aus vier Bytes (A, R, G, B) und wird hier mit identischem Speicherlayout definiert.
namespace Windows.UI
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Color : IEquatable<Color>
    {
        public byte A;
        public byte R;
        public byte G;
        public byte B;

        public static Color FromArgb(byte a, byte r, byte g, byte b) => new() { A = a, R = r, G = g, B = b };

        public readonly bool Equals(Color other) => A == other.A && R == other.R && G == other.G && B == other.B;

        public override readonly bool Equals(object? obj) => obj is Color other && Equals(other);

        public override readonly int GetHashCode() => (A << 24) | (R << 16) | (G << 8) | B;

        public static bool operator ==(Color left, Color right) => left.Equals(right);

        public static bool operator !=(Color left, Color right) => !left.Equals(right);
    }
}
