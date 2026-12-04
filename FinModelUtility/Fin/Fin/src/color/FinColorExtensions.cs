using System.Numerics;
using System.Runtime.CompilerServices;

namespace fin.color;

public static class FinColorExtensions {
  extension<TColor>(TColor color) where TColor : IColor {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ToBgraInt()
      => FinColor.MergeBgra(color.Rb, color.Gb, color.Bb, color.Ab);

    public Vector4 AsVector4() => new(color.Rf, color.Gf, color.Bf, color.Af);
  }
}